using System.Text;
using AnoMech.Core;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.FFXIV.Client.Sound;
using Host = AnoMech.Plugin;

namespace Starlit.Stage;

// API 13 ClientStructs omits BgObject.Create/Dtor and SoundManager.PlaySystemSound.
// These wrappers call the matching functions on the verified TC executable.
internal static unsafe class TcScene
{
    private const string CreateCall = "E8 ?? ?? ?? ?? 48 89 43 30 48 8B D7";
    private const string PlaySystemSoundCall = "E8 ?? ?? ?? ?? 48 0F BE 46 ?? 41 B1";
    private const int ObjectFlagsOffset = 0x38;
    private const byte TransformChangedBit = 0x02;
    private static nint create;
    private static nint playSystemSound;
    private static bool createResolved, soundResolved;

    internal static BgObject* CreateBgObject(string modelPath, string poolName)
    {
        var fn = Resolve(ref create, ref createResolved, CreateCall);
        if (fn == 0) return null;
        var path = Encoding.UTF8.GetBytes(modelPath + "\0");
        var pool = Encoding.UTF8.GetBytes(poolName + "\0");
        fixed (byte* pathPtr = path)
        fixed (byte* poolPtr = pool)
            return ((delegate* unmanaged<byte*, byte*, BgObject*, BgObject*>)fn)(pathPtr, poolPtr, null);
    }

    internal static void NotifyTransformChanged(BgObject* obj)
    {
        if (obj == null) return;
        *((byte*)obj + ObjectFlagsOffset) |= TransformChangedBit;
    }

    internal static void FreeBgObject(BgObject* obj)
    {
        if (obj == null) return;
        if (obj->GetObjectType() != ObjectType.BgObject) return;
        var table = *(nint**)obj;
        if (table == null) return;
        ((delegate* unmanaged<BgObject*, void>)table[1])(obj);
        ((delegate* unmanaged<BgObject*, byte, void*>)table[0])(obj, 1);
    }

    internal static void PlaySystemSound(SoundManager* mixer, string bank, float volume, uint soundNumber)
    {
        if (mixer == null) return;
        var fn = Resolve(ref playSystemSound, ref soundResolved, PlaySystemSoundCall);
        if (fn == 0) return;
        var path = Encoding.UTF8.GetBytes(bank + "\0");
        fixed (byte* pathPtr = path)
            ((delegate* unmanaged<SoundManager*, byte*, float, uint, uint, byte, int, void*>)fn)(
                mixer, pathPtr, volume, soundNumber, 0, 1, 0);
    }

    private static nint Resolve(ref nint cached, ref bool resolved, string callSignature)
    {
        if (resolved) return cached;
        resolved = true;
        try
        {
            if (!Host.SigScanner.TryScanText(callSignature, out var call) || call == IntPtr.Zero) return 0;
            var bytes = (byte*)call;
            if (bytes[0] != 0xE8) return 0;
            cached = call + 5 + *(int*)(bytes + 1);
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[GameHall] TC signature unavailable ({e.GetType().Name})");
            cached = 0;
        }
        return cached;
    }
}

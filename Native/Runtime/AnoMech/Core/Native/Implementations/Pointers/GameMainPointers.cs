using Dalamud.Utility.Signatures;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.Native.Implementations.Pointers;

internal unsafe class GameMainPointers
{
    [Signature("40 55 41 54 41 55 41 56 41 57 48 83 EC 60 4C 8B F1", UseFlags = SignatureUseFlags.Pointer, ScanType = ScanType.Text)]
    public static LoadZoneDelegate LoadZone = null!;

    // TC LoadZone at RVA 0x5D2FE0 reads five arguments. Native callers pass a5=0; this port still calls a5=1.
    public delegate void LoadZoneDelegate(GameMain* thisPtr, uint territoryTypeId, uint transitionTerritoryFilterKey, byte a4, byte a5);

    public static void Initialize()
    {
        Plugin.GameInterop.InitializeFromAttributes(new GameMainPointers());
    }
}

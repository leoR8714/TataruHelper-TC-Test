using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace AnoMech.Cn;

internal static class CnBuildBinding
{
    internal static string VerifiedFramework { get; private set; } = "";
    internal enum Mismatch { Game, Framework, Structs, Plugin }
    private static readonly object MismatchKey = new();
    internal static Mismatch? FailureOf(Exception error) => error.Data[MismatchKey] as Mismatch?;
    private static InvalidOperationException Rejected(Mismatch component, string message)
    {
        var error = new InvalidOperationException(message);
        error.Data[MismatchKey] = component;
        return error;
    }

    internal static string Validate(string executableName, string executableHash, string ffcsHash, string dalamudHash,
        Version? hostVersion = null, Version? structsVersion = null)
    {
        var build = CnClientRelease.Current;
        if (!string.Equals(executableName, "ffxiv_dx11.exe", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(executableHash, build.ExecutableSha256, StringComparison.OrdinalIgnoreCase))
            throw Rejected(Mismatch.Game, $"繁中遊戲客戶端與塔塔露幫手驗證的 {build.GameVersion} 遊戲檔案不匹配。");

        // The public API level alone does not identify a compatible native layout.
        // A DLL from one release must never be accepted with structs from the other.
        static bool Matches(string actual, string expected) => expected is { Length: 64 } &&
            string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
        if (Matches(dalamudHash, build.DalamudSha256) && Matches(ffcsHash, build.FfcsSha256)) return "blue";
        var knownFramework = Matches(dalamudHash, build.DalamudSha256);
        foreach (var soil in build.SoilBuilds)
        {
            if (!Matches(dalamudHash, soil.DalamudSha256)) continue;
            if (Matches(ffcsHash, soil.FfcsSha256)) return "soil";
            knownFramework = true;
        }
        var mismatch = knownFramework ? "FFXIVClientStructs.dll 與當前衛月不配套" : "當前衛月的 Dalamud.dll 未通過檔案校驗";
        var target = typeof(CnBuildBinding).Assembly.GetReferencedAssemblies().Single(a => a.Name == "Dalamud").Version;
        var expected = build.Soil is { } orange && target?.ToString() == orange.DalamudVersion
            ? $"橙月 {string.Join("、", build.SoilBuilds.Select(b => b.Release))}（Dalamud {target}，FFXIVClientStructs {orange.FfcsVersion}）"
            : $"藍月（Dalamud {target}，FFXIVClientStructs {build.FfcsVersion}）";
        throw Rejected(knownFramework ? Mismatch.Structs : Mismatch.Framework,
            $"{mismatch}。已載入 Dalamud {hostVersion}，FFXIVClientStructs {structsVersion}。此外掛適配{expected}。請在幫手選擇對應登入入口更新，重啟遊戲。");
    }

    internal static string VerifyCurrentProcess()
    {
        var framework = typeof(Dalamud.Plugin.Services.IClientState).Assembly;
        using var dalamud = File.OpenRead(framework.Location);
        using var process = Process.GetCurrentProcess();
        var executable = process.MainModule?.FileName ?? throw new InvalidOperationException("Game executable path unavailable.");
        var ffcs = typeof(FFXIVClientStructs.FFXIV.Client.Game.Character.Character).Assembly;
        using var executableStream = File.OpenRead(executable);
        using var ffcsStream = File.OpenRead(ffcs.Location);
        var executableHash = Convert.ToHexString(SHA256.HashData(executableStream));
        var channel = Validate(Path.GetFileName(executable), executableHash, Convert.ToHexString(SHA256.HashData(ffcsStream)),
            Convert.ToHexString(SHA256.HashData(dalamud)), framework.GetName().Version, ffcs.GetName().Version);
        // The two supported frameworks reference different versions of Lumina. A correctly
        // paired installation still needs the plugin compiled for this particular host.
        ValidatePluginTarget(channel, framework.GetName().Version);
        VerifiedFramework = channel;
        return executableHash;
    }

    internal static void ValidatePluginTarget(string channel, Version? host)
    {
        var reference = typeof(CnBuildBinding).Assembly.GetReferencedAssemblies().Single(a => a.Name == "Dalamud");
        if (host != null && reference.Version == host) return;
        var name = channel == "soil" ? "橙月" : "藍月";
        throw Rejected(Mismatch.Plugin, $"當前外掛與{name}衛月不配套。請從幫手選擇「{name}登入」重新安裝對應外掛。");
    }
}

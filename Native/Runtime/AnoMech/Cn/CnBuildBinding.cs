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

        // TC launchers ship several 13.0.0.16 Dalamud builds. The assembly version and
        // the structs version identify a compatible host; one file hash does not.
        _ = ffcsHash;
        _ = dalamudHash;
        var supportedDalamud = new Version(13, 0, 0, 16);
        var supportedStructs = Version.Parse(build.FfcsVersion);
        if (hostVersion != supportedDalamud)
            throw Rejected(Mismatch.Framework,
                $"已載入的衛月版本不受支援。已載入 Dalamud {hostVersion}，FFXIVClientStructs {structsVersion}。此外掛需要 Dalamud {supportedDalamud} 與 FFXIVClientStructs {supportedStructs}。請更新繁中啟動器的衛月並重啟遊戲。");
        if (structsVersion != supportedStructs)
            throw Rejected(Mismatch.Structs,
                $"已載入的 FFXIVClientStructs 版本不受支援。已載入 Dalamud {hostVersion}，FFXIVClientStructs {structsVersion}。此外掛需要 Dalamud {supportedDalamud} 與 FFXIVClientStructs {supportedStructs}。請更新繁中啟動器的衛月並重啟遊戲。");
        return "tc";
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
        throw Rejected(Mismatch.Plugin, $"當前外掛與已載入的衛月版本不配套。已載入 Dalamud {host}，此外掛需要 Dalamud {reference.Version}。請更新繁中啟動器的衛月並重啟遊戲。");
    }
}

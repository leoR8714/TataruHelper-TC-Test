#nullable enable
using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace AnoMech.Cn;

[DataContract]
internal sealed class CnClientRelease
{
    internal static readonly CnClientRelease Current = Read();

    [DataMember(IsRequired = true)] public string GameVersion { get; private set; } = string.Empty;
    [DataMember(IsRequired = true)] public string ExecutableSha256 { get; private set; } = string.Empty;
    [DataMember(IsRequired = true)] public string FfcsSha256 { get; private set; } = string.Empty;
    [DataMember(IsRequired = true)] public string FfcsVersion { get; private set; } = string.Empty;
    [DataMember(IsRequired = true)] public string DalamudSha256 { get; private set; } = string.Empty;

    [DataContract]
    internal sealed class SoilBuild
    {
        [DataMember(IsRequired = true)] public string Release { get; private set; } = string.Empty;
        [DataMember] public long ArchiveAssetId { get; private set; }
        [DataMember(IsRequired = true)] public string DalamudVersion { get; private set; } = string.Empty;
        [DataMember(IsRequired = true)] public string DalamudSha256 { get; private set; } = string.Empty;
        [DataMember(IsRequired = true)] public string FfcsVersion { get; private set; } = string.Empty;
        [DataMember(IsRequired = true)] public string FfcsSha256 { get; private set; } = string.Empty;
        [DataMember(IsRequired = true)] public string ArchiveSha256 { get; private set; } = string.Empty;
        [DataMember(IsRequired = true)] public string HashListSha256 { get; private set; } = string.Empty;
    }

    [DataMember] public SoilBuild? Soil { get; private set; }
    [DataMember] public SoilBuild[]? CompatibleSoil { get; private set; }

    // A plugin may run against multiple verified builds of the same host ABI.
    // Keep the complete file pairs together even when their version strings match.
    internal System.Collections.Generic.IEnumerable<SoilBuild> SoilBuilds
    {
        get
        {
            if (Soil == null) yield break;
            yield return Soil;
            if (CompatibleSoil == null) yield break;
            foreach (var build in CompatibleSoil)
                if (build.DalamudVersion == Soil.DalamudVersion && build.FfcsVersion == Soil.FfcsVersion)
                    yield return build;
        }
    }

    [DataContract]
    internal sealed class KeepaliveProfile
    {
        [DataMember(IsRequired = true)] public string GameVersion { get; private set; } = string.Empty;
        [DataMember(IsRequired = true)] public string ExecutableSha256 { get; private set; } = string.Empty;
        [DataMember(IsRequired = true)] public ushort Opcode { get; private set; }
        [DataMember] public string PacketContract { get; private set; } = string.Empty;
    }

    [DataMember(IsRequired = true)] public KeepaliveProfile KeepaliveReference { get; private set; } = null!;

    internal string? LegacyZoneUnavailableReason(string runningExecutableSha256)
    {
        if (KeepaliveReference == null || KeepaliveReference.Opcode == 0 || KeepaliveReference.PacketContract != "cn-zoneup-48-v1")
            return $"塔塔露幫手缺少客戶端 {GameVersion} 的練習場心跳配置。";
        if (!string.Equals(KeepaliveReference.ExecutableSha256, runningExecutableSha256, StringComparison.OrdinalIgnoreCase))
            return $"當前客戶端無法使用塔塔露幫手的舊版場地服務（參考版本 {KeepaliveReference.GameVersion}）。";
        return null;
    }

    internal static string DescribeCompatibilityFailure(string reason)
    {
        if (reason.StartsWith("Moniqi has no verified keepalive profile for CN client ", StringComparison.Ordinal))
            return "塔塔露幫手尚未適配此繁中客戶端，練習暫不可用。";
        if (reason == "The CN keepalive opcode did not match the pinned packet contract.")
            return "繁中客戶端的心跳訊息編號與練習外掛儲存的版本不符。";
        return reason;
    }

    private static CnClientRelease Read()
    {
        using var stream = typeof(CnClientRelease).Assembly.GetManifestResourceStream("Moniqi.CnClientBuild.json")
            ?? throw new InvalidDataException("Missing embedded CN client build.");
        return new DataContractJsonSerializer(typeof(CnClientRelease)).ReadObject(stream) as CnClientRelease
            ?? throw new InvalidDataException("Invalid embedded CN client build.");
    }
}

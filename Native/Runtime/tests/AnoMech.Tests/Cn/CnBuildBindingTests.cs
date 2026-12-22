using System;
using System.Linq;
using AnoMech.Cn;
using NUnit.Framework;

namespace AnoMech.Tests.Cn;

[TestFixture]
public sealed class CnBuildBindingTests
{
    private static readonly CnClientRelease Build = CnClientRelease.Current;
    private static readonly Version SupportedDalamud = new(13, 0, 0, 16);
    private static readonly Version SupportedStructs = Version.Parse(Build.FfcsVersion);

    [Test]
    public void InitializationCanDistinguishBindingFailuresWithoutCopyingExceptionText()
    {
        var bad = new string('0', 64);
        static CnBuildBinding.Mismatch? Failure(TestDelegate validate) =>
            CnBuildBinding.FailureOf(Assert.Throws<InvalidOperationException>(validate)!);
        Assert.That(Failure(() => CnBuildBinding.Validate("ffxiv_dx11.exe", bad, Build.FfcsSha256, Build.DalamudSha256, SupportedDalamud, SupportedStructs)),
            Is.EqualTo(CnBuildBinding.Mismatch.Game));
        Assert.That(Failure(() => CnBuildBinding.Validate("ffxiv_dx11.exe", Build.ExecutableSha256, Build.FfcsSha256, Build.DalamudSha256, new Version(12, 0, 0, 0), SupportedStructs)),
            Is.EqualTo(CnBuildBinding.Mismatch.Framework));
        Assert.That(Failure(() => CnBuildBinding.Validate("ffxiv_dx11.exe", Build.ExecutableSha256, Build.FfcsSha256, Build.DalamudSha256, SupportedDalamud, new Version(0, 0, 0, 1))),
            Is.EqualTo(CnBuildBinding.Mismatch.Structs));
        Assert.That(Failure(() => CnBuildBinding.ValidatePluginTarget("tc", null)), Is.EqualTo(CnBuildBinding.Mismatch.Plugin));
        Assert.That(CnBuildBinding.FailureOf(new InvalidOperationException("Other failure")), Is.Null);
    }

    [Test]
    public void SameDalamudVersionPassesWhenTheFileHashDiffers()
    {
        var otherHash = "21F41A37829D4CE70ED51CAC0217789532DE3FBF2424CBAC1BA68E18163BBAD5";
        Assert.That(CnBuildBinding.Validate("ffxiv_dx11.exe", Build.ExecutableSha256, otherHash, otherHash, SupportedDalamud, SupportedStructs), Is.EqualTo("tc"));
        Assert.That(CnBuildBinding.Validate("FFXIV_DX11.EXE", Build.ExecutableSha256, Build.FfcsSha256, Build.DalamudSha256, SupportedDalamud, SupportedStructs), Is.EqualTo("tc"));
    }

    [Test]
    public void WrongDalamudVersionFails()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => CnBuildBinding.Validate("ffxiv_dx11.exe",
            Build.ExecutableSha256, Build.FfcsSha256, Build.DalamudSha256, new Version(13, 0, 0, 15), SupportedStructs));
        Assert.That(failure!.Message, Does.Contain("衛月版本不受支援").And.Contain("繁中啟動器").And.Not.Contain("藍月").And.Not.Contain("橙月"));
    }

    [Test]
    public void WrongStructsVersionFails()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => CnBuildBinding.Validate("ffxiv_dx11.exe",
            Build.ExecutableSha256, Build.FfcsSha256, Build.DalamudSha256, SupportedDalamud, new Version(0, 0, 1, 0)));
        Assert.That(failure!.Message, Does.Contain("FFXIVClientStructs 版本不受支援").And.Not.Contain("藍月").And.Not.Contain("橙月"));
    }

    [Test]
    public void RejectsAPluginBuiltForAnotherDalamudVersion()
    {
        var target = typeof(CnBuildBinding).Assembly.GetReferencedAssemblies().Single(a => a.Name == "Dalamud").Version!;
        Assert.DoesNotThrow(() => CnBuildBinding.ValidatePluginTarget("tc", target));
        Assert.Throws<InvalidOperationException>(() => CnBuildBinding.ValidatePluginTarget("tc", new Version(0, 0, 0, 0)));
        Assert.Throws<InvalidOperationException>(() => CnBuildBinding.ValidatePluginTarget("tc", null));
    }
}

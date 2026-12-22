using System;
using AnoMech.Cn;
using NUnit.Framework;

namespace AnoMech.Tests.Cn;

[TestFixture]
public sealed class CnTerritorySyncTests
{
    private sealed class Service
    {
        public uint TerritoryType { get; private set; } = 962;
    }

    private sealed class Scoped
    {
        private readonly Service clientStateService = new();
        public uint TerritoryType => clientStateService.TerritoryType;
    }

    private sealed class Detached
    {
        private readonly Service clientStateService = new();
        public uint TerritoryType => 962;
    }

    private sealed class ReadOnly
    {
        public uint TerritoryType => 962;
    }

    private sealed class NarrowService
    {
        public ushort TerritoryType { get; set; } = 962;
    }

    private sealed class NarrowScoped
    {
        private readonly NarrowService clientStateService = new();
        public ushort TerritoryType => clientStateService.TerritoryType;
    }

    private sealed class WrongWidth
    {
        public int TerritoryType { get; set; }
    }

    [Test]
    public void BindingDoesNotWriteAndDirectSetterUsesUInt32()
    {
        var service = new Service();
        var sync = CnTerritorySync.Bind(service);
        Assert.That(service.TerritoryType, Is.EqualTo(962));
        sync(733);
        Assert.That(service.TerritoryType, Is.EqualTo(733));
    }

    [Test]
    public void ScopedServiceReadsTheUnderlyingUpdateAndRestores()
    {
        var scoped = new Scoped();
        var sync = CnTerritorySync.Bind(scoped);
        sync(733);
        Assert.That(scoped.TerritoryType, Is.EqualTo(733));
        sync(962);
        Assert.That(scoped.TerritoryType, Is.EqualTo(962));
    }

    [Test]
    public void MissingWritableServiceIsRejectedBeforeUse()
        => Assert.Throws<InvalidOperationException>(() => CnTerritorySync.Bind(new ReadOnly()));

    [Test]
    public void NarrowTerritoryPropertyWritesTheSameNumericId()
    {
        var service = new NarrowService();
        var sync = CnTerritorySync.Bind(service);
        sync(733);
        Assert.That(service.TerritoryType, Is.EqualTo((ushort)733));
    }

    [Test]
    public void ScopedNarrowTerritoryReadsTheUnderlyingUpdate()
    {
        var scoped = new NarrowScoped();
        var sync = CnTerritorySync.Bind(scoped);
        sync(733);
        Assert.That(scoped.TerritoryType, Is.EqualTo((ushort)733));
        sync(962);
        Assert.That(scoped.TerritoryType, Is.EqualTo((ushort)962));
    }

    [Test]
    public void UnexpectedTerritoryWidthIsRejected()
        => Assert.Throws<InvalidOperationException>(() => CnTerritorySync.Bind(new WrongWidth()));

    [Test]
    public void DetachedScopedReadbackCannotReportSuccess()
        => Assert.Throws<InvalidOperationException>(() => CnTerritorySync.Bind(new Detached())(733));
}

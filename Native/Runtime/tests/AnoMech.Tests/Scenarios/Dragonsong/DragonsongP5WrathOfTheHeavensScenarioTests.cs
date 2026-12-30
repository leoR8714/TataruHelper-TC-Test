using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Dragonsong.P5WrathOfTheHeavens;
using static AnoMech.Scenarios.Dragonsong.DragonsongConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Dive from the north with Ser Grinnaux there (pocket 9y north). Blue marker D1; tethers H1 (to 5:15)
// and caster (to 6:45); Thunderstruck off tank and ranged; green marker main tank; Liquid Heaven
// shield healer; Altar Flare H1. The idle five spread 2 to 4 o'clock in party order: MT, OT, H2, D2,
// ranged. Protean spokes: MT 6 (green), H2 4:30 (liquid), H1 7:30 (altar), OT 12, D1 1:30, D2 3,
// ranged 9, caster 10:30.
public class DragonsongP5WrathOfTheHeavensScenarioTests
{
    // The block opens with the rewind's last IntroLead seconds; the times below are P5 log time.
    private const float Lead = DragonsongP5WrathOfTheHeavensScenario.IntroLead;

    private static void Fixed(DragonsongP5WrathOfTheHeavensStateOverrides o)
    {
        o.DiveCardinal = 0;
        o.GrinnauxOnDiveSide = true;
        o.LeapTarget = PartyRole.MeleeDpsA;
        o.SpiralTargets = [PartyRole.RegenHealer, PartyRole.CasterDps];
        o.Thunderstruck = [PartyRole.OffTank, PartyRole.PhysRangedDps];
        o.GreenTarget = PartyRole.MainTank;
        o.LiquidTarget = PartyRole.ShieldHealer;
        o.AltarTarget = PartyRole.RegenHealer;
    }

    [Test]
    public void BothFlameBaitsExcludeLightningButGreenCanTakeEitherLightningOrAltar()
    {
        var greenAltar = false;
        var greenLightning = false;
        for (var i = 0; i < 512; i++)
        {
            var state = new DragonsongP5WrathOfTheHeavensState(new Rng(i));
            Assert.That(state.Thunderstruck, Has.Count.EqualTo(2));
            Assert.That(state.Thunderstruck, Does.Not.Contain(state.AltarTarget));
            Assert.That(state.Thunderstruck, Does.Not.Contain(state.LiquidTarget));
            Assert.That(state.Vulnerable(state.LiquidTarget) || state.LiquidTarget == state.GreenTarget, Is.False);
            Assert.That(state.Vulnerable(state.AltarTarget) || state.AltarTarget == state.GreenTarget, Is.True);
            greenAltar |= state.AltarTarget == state.GreenTarget;
            greenLightning |= state.Thunderstruck.Contains(state.GreenTarget);
        }
        Assert.That(greenAltar && greenLightning, Is.True);
    }

    [Test]
    public void GreenAltarBaitLocksBothDivesBeforeTakingTheWestRoute([Range(0, 3)] int cardinal, [Values] bool sameSide)
    {
        var south = Bearing(cardinal * 90f + (sameSide ? 180f : 0f), 18f);
        var checkedLock = false;
        var run = ScenarioRun.Execute(typeof(DragonsongP5WrathOfTheHeavensScenario), 0, 2026, new()
        {
            PlayerRole = PartyRole.MainTank, StopAt = Lead + 57f,
            Overrides = settings =>
            {
                var o = (DragonsongP5WrathOfTheHeavensStateOverrides)settings;
                Fixed(o);
                o.DiveCardinal = cardinal;
                o.GrinnauxOnDiveSide = sameSide;
                o.AltarTarget = o.GreenTarget;
            },
            Probe = p =>
            {
                if (!p.Crossed(Lead + DragonsongP5WrathOfTheHeavensState.CauterizeCastAt)) return;
                Assert.That(Vector3.Distance(p.Member(PartyRole.MainTank)!.Position, south), Is.LessThan(.6f));
                checkedLock = true;
            },
        });
        Assert.That(run.Passed && checkedLock, Is.True, run.ToString);
    }

    [TestCase(false, false, 2)]
    [TestCase(false, true, 1)]
    [TestCase(true, false, 0)]
    public void OnlyConfirmedExpiringThunderstruckMarksExplode(bool reject, bool remove, int explosions)
    {
        var checkedMarks = false;
        var run = ScenarioRun.Execute(typeof(DragonsongP5WrathOfTheHeavensScenario), 0, 2026, new()
        {
            PlayerRole = PartyRole.OffTank, StopAt = Lead + 55.4f,
            Overrides = o => Fixed((DragonsongP5WrathOfTheHeavensStateOverrides)o),
            Probe = p =>
            {
                if (reject && p.Crossed(Lead + 37.9f))
                    foreach (var dragon in p.World.Children.OfType<SimEnemy>().Where(e => e.BNpcBaseId == BNpcBaseId.Darkscale))
                        ((FakeBattleChara)dragon.Proxy!).ActionEffectReceiptOverride = e => e.ActionId == ActionId.ChainLightning ? 0u : null;
                if (p.Crossed(Lead + 38.9f))
                    Assert.That(p.World.Party.ActiveMembers().Any(m => m.ActiveStatuses.Any(s => s.StatusId == StatusId.Thunderstruck)), Is.False);
                if (!p.Crossed(Lead + 39.6f)) return;
                var marked = Enum.GetValues<PartyRole>()
                    .Where(r => p.Member(r)!.ActiveStatuses.Any(s => s.StatusId == StatusId.Thunderstruck)).ToArray();
                Assert.That(marked, Is.EquivalentTo(reject ? Array.Empty<PartyRole>() : new[] { PartyRole.OffTank, PartyRole.PhysRangedDps }));
                if (remove)
                {
                    var status = p.Member(PartyRole.OffTank)!.ActiveStatuses.Single(s => s.StatusId == StatusId.Thunderstruck);
                    p.Member(PartyRole.OffTank)!.RemoveStatus(StatusId.Thunderstruck, status.SourceObject);
                }
                checkedMarks = true;
            },
        });
        Assert.That(run.Passed && checkedMarks, Is.True, run.ToString);
        var effects = ((FakeBattleCharas)Natives.BattleCharas).ActionEffects;
        Assert.That(effects.Count(e => e.Effect.ActionId == ActionId.ChainLightningAoe), Is.EqualTo(explosions));
    }

    [TestCase(PartyRole.ShieldHealer)]
    [TestCase(PartyRole.RegenHealer)]
    public void KillingAFireBaitDoesNotCancelRemainingDrops(PartyRole bait)
    {
        var checkedDrops = false;
        var run = ScenarioRun.Execute(typeof(DragonsongP5WrathOfTheHeavensScenario), 0, 2026, new()
        {
            PlayerRole = PartyRole.MainTank, StopAt = Lead + 51.9f, WriteArtifactsOnFailure = false,
            Overrides = o => Fixed((DragonsongP5WrathOfTheHeavensStateOverrides)o),
            Probe = p =>
            {
                if (p.Crossed(Lead + 47.6f)) p.Member(bait)!.ApplyDamage(uint.MaxValue, 7);
                if (!p.Crossed(Lead + 51.85f)) return;
                Assert.That(p.Member(bait)!.Dead, Is.True);
                Assert.That(p.World.Children.OfType<SimEnemy>().Count(e => e.IsCasting && e.Casting.ActionId == ActionId.AltarFlareAoe), Is.EqualTo(3));
                checkedDrops = true;
            },
        });
        Assert.That(run.Failure, Is.Null, run.ToString);
        Assert.That(checkedDrops, Is.True, run.ToString);
        var effects = ((FakeBattleCharas)Natives.BattleCharas).ActionEffects;
        Assert.That(effects.Count(e => e.Effect.ActionId == ActionId.LiquidHeaven), Is.EqualTo(5));
    }

    // The blue marker joins the east group: the 24y leap takes all five and H1 at 5:15 (19y off).
    [Test]
    public void SkywardLeapInTheGroupKillsIt()
        => Negative<DragonsongP5WrathOfTheHeavensScenario>(PartyRole.MeleeDpsA)
            .Overrides<DragonsongP5WrathOfTheHeavensStateOverrides>(Fixed)
            .TeleportAt(Lead + 39.5f, to: new Vector2(15, 0))
            .ShouldKill(ActionId.SkywardLeapP5, PartyRole.MainTank, PartyRole.OffTank, PartyRole.ShieldHealer, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps,
                PartyRole.RegenHealer);

    [Test]
    public void StayingWhereTheTwisterFormsDies()
        => Negative<DragonsongP5WrathOfTheHeavensScenario>(PartyRole.OffTank)
            .Overrides<DragonsongP5WrathOfTheHeavensStateOverrides>(Fixed)
            .FreezeAt(Lead + 40.9f)
            .ShouldKill(ActionId.Twister, PartyRole.OffTank);

    // The ranged shares D2's spoke: both take two cones.
    [Test]
    public void SharingAProteanSpokeKillsBoth()
        => Negative<DragonsongP5WrathOfTheHeavensScenario>(PartyRole.PhysRangedDps)
            .Overrides<DragonsongP5WrathOfTheHeavensStateOverrides>(Fixed)
            .TeleportAt(Lead + 46.6f, to: new Vector2(14, 0))
            .ShouldKill(ActionId.AscalonsMercyRevealedAoe, PartyRole.PhysRangedDps, PartyRole.MeleeDpsB);

    // D2 waits at the centre, 9y from Ser Grinnaux, clear of every lane and puddle.
    [Test]
    public void StayingOutOfGrinnauxsPocketDiesToEmptyDimension()
        => Negative<DragonsongP5WrathOfTheHeavensScenario>(PartyRole.MeleeDpsB)
            .Overrides<DragonsongP5WrathOfTheHeavensStateOverrides>(Fixed)
            .TeleportAt(Lead + 50f, to: Vector2.Zero)
            .ShouldKill(ActionId.EmptyDimension, PartyRole.MeleeDpsB);

    // The Thunderstruck off tank stands in the group: Chain Lightning takes the six beside it.
    [Test]
    public void ChainLightningInTheGroupKillsIt()
        => Negative<DragonsongP5WrathOfTheHeavensScenario>(PartyRole.OffTank)
            .Overrides<DragonsongP5WrathOfTheHeavensStateOverrides>(Fixed)
            .TeleportAt(Lead + 53.5f, to: new Vector2(0, -5))
            .ShouldKill(ActionId.ChainLightningAoe, PartyRole.MainTank, PartyRole.RegenHealer, PartyRole.ShieldHealer,
                PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.CasterDps);

    // The green-marked main tank stays where the dragons aimed.
    [Test]
    public void GreenMarkerStayingInTheLanesDies()
        => Negative<DragonsongP5WrathOfTheHeavensScenario>(PartyRole.MainTank)
            .Overrides<DragonsongP5WrathOfTheHeavensStateOverrides>(Fixed)
            .FreezeAt(Lead + 47.5f)
            .ShouldKillSomeone(ActionId.CauterizeDarkscale);

    private static readonly uint[] LaterActors =
    [
        BNpcBaseId.Vedrfolnir, BNpcBaseId.Darkscale, BNpcBaseId.Vidofnir, BNpcBaseId.SerVellguine,
        BNpcBaseId.SerIgnasse, BNpcBaseId.SerPaulecrain, BNpcBaseId.SerGrinnaux, BNpcBaseId.SerCharibert,
        BNpcBaseId.DarkscaleFallen, BNpcBaseId.VidofnirFallen,
    ];

    private static readonly uint[] DamageActions =
    [
        ActionId.TwistingDive, ActionId.ChainLightning, ActionId.SkywardLeapP5, ActionId.SpiralPierce,
        ActionId.AscalonsMercyRevealed, ActionId.LiquidHeaven, ActionId.AltarFlare, ActionId.CauterizeDarkscale,
        ActionId.CauterizeVidofnir, ActionId.EmptyDimension,
    ];

    [Test]
    public void FullPhaseStartStillLaysTheFallenDragons()
    {
        var seen = false;
        var run = ScenarioRun.Execute(typeof(DragonsongP5WrathOfTheHeavensScenario), 0, 2026, new()
        {
            StopAt = .3f,
            Probe = p =>
            {
                if (!p.Crossed(.1f)) return;
                var fallen = p.World.Children.OfType<SimEnemy>().Where(e => e.IsActive
                    && e.BNpcBaseId is BNpcBaseId.DarkscaleFallen or BNpcBaseId.VidofnirFallen).ToArray();
                Assert.That(fallen, Has.Length.EqualTo(2));
                seen = true;
            },
        });
        Assert.That(run.Passed && seen, Is.True, run.ToString());
    }

    [Test]
    public void MechanicPracticeStartWaitsToSpawnKnightsAndKeepsTheCastTimeline()
    {
        var skip = DragonsongP5WrathOfTheHeavensState.WrathCastAt;
        var firstOmen = DragonsongP5WrathOfTheHeavensState.TwistingDiveCastAt - skip;
        var firstDamage = DragonsongP5WrathOfTheHeavensState.SkywardLeapAt - skip;
        var start = false;
        var hidden = false;
        var appeared = false;
        var omen = false;
        var run = ScenarioRun.Execute(typeof(DragonsongP5WrathOfTheHeavensScenario), 0, 2026, new()
        {
            CreateScenario = () => new DragonsongP5WrathOfTheHeavensScenario { MechanicCastStart = true },
            StopAt = firstOmen + .2f,
            Overrides = o => Fixed((DragonsongP5WrathOfTheHeavensStateOverrides)o),
            Probe = p =>
            {
                ReadyModels(p);
                var later = p.World.Children.OfType<SimEnemy>().Where(e => e.IsActive && LaterActors.Contains(e.BNpcBaseId)).ToArray();
                if (p.Time < .2f)
                {
                    Assert.That(later, Is.Empty);
                    Assert.That(p.World.Children.OfType<SimEnemy>().Any(e => e.IsActive && e.BNpcBaseId == BNpcBaseId.KingThordanP5), Is.True);
                    start = true;
                }
                if (p.Time >= DragonsongP5WrathOfTheHeavensScenario.MechanicActorsAt
                    && p.Time < DragonsongP5WrathOfTheHeavensScenario.MechanicAppearAt)
                {
                    Assert.That(later.Select(e => e.BNpcBaseId), Is.EquivalentTo(LaterActors.Where(id => id is not (BNpcBaseId.DarkscaleFallen or BNpcBaseId.VidofnirFallen))));
                    Assert.That(later, Has.All.Matches<SimEnemy>(e => e.SpawnConfig.Visibility == SpawnVisibility.HiddenUntilShown));
                    Assert.That(later.Any(Visible), Is.False);
                    hidden = true;
                }
                if (p.Crossed(DragonsongP5WrathOfTheHeavensScenario.MechanicAppearAt + .25f))
                {
                    Assert.That(later.Count(e => Shown(e)), Is.GreaterThanOrEqualTo(5));
                    Assert.That(later.Where(e => e.BNpcBaseId is BNpcBaseId.Vedrfolnir or BNpcBaseId.SerVellguine or BNpcBaseId.SerIgnasse).Any(Shown), Is.False);
                    appeared = true;
                }
                if (p.Time + 1e-3f < firstOmen)
                {
                    Assert.That(later.Where(e => e.IsCasting && DamageActions.Contains(e.CastActionId)), Is.Empty);
                    Assert.That(Fake.ActionEffects.Where(e => DamageActions.Contains(e.Effect.ActionId)), Is.Empty);
                    Assert.That(Casts(DamageActions), Is.Empty);
                }
                if (p.Time + 1e-3f < firstDamage)
                    Assert.That(Fake.ActionEffects.Where(e => e.Effect.ActionId is ActionId.SkywardLeapP5 or ActionId.SpiralPierce or ActionId.TwistingDive), Is.Empty);
                if (p.Crossed(firstOmen))
                {
                    Assert.That(later.Any(e => e.IsCasting && e.CastActionId == ActionId.TwistingDive)
                        || Fake.ActionEffects.Any(e => e.Effect.ActionId == ActionId.TwistingDive)
                        || Casts([ActionId.TwistingDive]).Any(), Is.True);
                    omen = true;
                }
            },
        });
        Assert.That(run.Failure, Is.Null, run.ToString());
        Assert.That(start && hidden && appeared && omen, Is.True, run.ToString());
    }

    private static FakeBattleCharas Fake => (FakeBattleCharas)Natives.BattleCharas;
    private static void ReadyModels(ScenarioProbe p)
    {
        foreach (var enemy in p.World.Children.OfType<SimEnemy>())
            if (enemy.Proxy is { } proxy && Fake.ActorAt(proxy.Slot) is { } native)
                native.IsModelReady = true;
    }
    private static bool Visible(SimEnemy actor)
        => actor.Proxy is { } proxy && Fake.ActorAt(proxy.Slot) is { IsDrawObjectVisible: true };
    private static bool Shown(SimEnemy actor)
        => Fake.Timeline.Rows.Any(row => row["actor"] == actor.EntityId.ToString("X8") && row["kind"] == "ac"
            && row["id"] == "0x197" && (row["p"] == SimTimeline.Params(ActionTimelineId.WarpEnd)
                || row["p"] == SimTimeline.Params(ActionTimelineId.WarpEnd2)));
    private static Dictionary<string, string>[] Casts(IEnumerable<uint> actions)
        => Fake.Timeline.Rows.Where(row => row["kind"] == "cast" && actions.Select(id => id.ToString()).Contains(row["id"])).ToArray();
}

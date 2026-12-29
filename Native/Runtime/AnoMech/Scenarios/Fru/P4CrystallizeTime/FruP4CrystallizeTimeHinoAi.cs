using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Fru.P4CrystallizeTime;

using AnoMech.Scenarios.Fru;
using static FruConstants;
using static FruP4CrystallizeTimeState;

public sealed class FruP4CrystallizeTimeHinoAi : FruP4CrystallizeTimeAi
{
    public override string Name => "日野 · 安置基準";
    public override string Group => "日野";

    internal const float ResistAt = 50.8f;
    internal const float ResistUntil = 56.8f;

    public override void Run(FruP4CrystallizeTimeState stateParam, SimWorld worldParam)
        => Run(stateParam, worldParam, encounterReturn: true);

    public override void Run(FruP4CrystallizeTimeState stateParam, SimWorld worldParam, bool encounterReturn)
    {
        state = stateParam;
        world = worldParam;
        base.Run(stateParam, worldParam, encounterReturn: true);
        worldParam.Events.Add(DebuffsAt + .05f, MarkBluePuddles);
        worldParam.Events.Add(CleanseBy + .1f, ClearBluePuddleMarks);
        worldParam.Events.Add(68.45f, () => HoldSolo(worldParam, PartyRole.OffTank, FruHinoAkhMornPositions.SoloOffTank, 3.7f));
        worldParam.Events.Add(72.25f, () => ReturnSolo(worldParam));
        worldParam.Events.Add(ResistAt, () => ResistFirstWing(worldParam));
        worldParam.Events.Add(56.9f, () => ClearPracticeWingVulnerability(worldParam));
    }

    private FruP4CrystallizeTimeState state = null!;
    private SimWorld world = null!;

    private protected override PartyRole CatcherOf(PartyRole soaker, CrystallizeTimeAssignment source)
    {
        if (SoakOrderOf(soaker) is not { } sign) return base.CatcherOf(soaker, source);
        var ranked = state.DragonPuddles.OrderByDescending(pair => pair.Value.X).ThenBy(pair => pair.Value.Z).ToArray();
        var index = sign - Sign.Attack1;
        return ranked.Length == 4 && index is >= 0 and < 4 ? ranked[index].Key : base.CatcherOf(soaker, source);
    }

    private void MarkBluePuddles()
    {
        foreach (var role in System.Enum.GetValues<PartyRole>())
        {
            if (AttackOf(role) is not { } sign || world.Party.Get(role) is not { } member) continue;
            world.Party.TryMarkUnassigned(sign, member, state);
        }
    }

    private void ClearBluePuddleMarks() => world.Party.ClearOwnedMarks(state);

    private Sign? AttackOf(PartyRole role) => state.Debuff(role) switch
    {
        CrystallizeDebuff.BlueDarkness => Sign.Attack1,
        CrystallizeDebuff.BlueWater => Sign.Attack2,
        CrystallizeDebuff.BlueIce => Sign.Attack3,
        CrystallizeDebuff.BlueEruption => Sign.Attack4,
        _ => null,
    };

    private Sign? SoakOrderOf(PartyRole role) => state.Debuff(role) switch
    {
        CrystallizeDebuff.BlueDarkness => Sign.Attack1,
        CrystallizeDebuff.BlueWater => Sign.Attack2,
        CrystallizeDebuff.BlueIce => Sign.Attack3,
        CrystallizeDebuff.BlueEruption => Sign.Attack4,
        _ => null,
    };

    protected override bool ResistFirstKnockback(bool encounterReturn) => true;

    protected override string RewindInstruction(PartyRole role, bool resistFirst) =>
        base.RewindInstruction(role, resistFirst) + "回返前 2 秒開防擊退，擋第一下，吃第二下。";

    protected override System.Numerics.Vector3 AkhMornSpot(PartyRole role) => FruHinoAkhMornPositions.CrystallizeAkhMorn(role);

    protected override string AkhMornTeachingForRole(PartyRole role, bool resistFirst) =>
        role == PartyRole.OffTank
            ? "ST 去 D 點單吃，第四次判定後立刻回場中分攤無盡頓悟。單吃前把留下的減傷全開。"
            : "去場正中與其餘六人重疊分攤。";

    private static void ReturnSolo(SimWorld world)
    {
        if (world.Party.Get(PartyRole.OffTank) is not { } tank || !tank.IsAlive()) return;
        if (world.Teaching.Enabled && tank is SimPlayer) world.Teaching.Point(PartyRole.OffTank, FruHinoAkhMornPositions.CenterStack);
        if (world.Party.IsBotDriven(tank)) tank.MovePreciselyTo(FruHinoAkhMornPositions.CenterStack);
    }

    private static void HoldSolo(SimWorld world, PartyRole role, System.Numerics.Vector3 spot, float seconds)
    {
        var until = world.Events.Elapsed + seconds;
        void Tick()
        {
            if (world.Events.Elapsed >= until) return;
            if (world.Party.Get(role) is { } tank && tank.IsAlive() && world.Party.IsBotDriven(tank))
            {
                tank.SetPosition(spot);
                tank.MovePreciselyTo(spot);
            }
            world.Events.Add(.05f, Tick);
        }
        Tick();
    }

    private static void ResistFirstWing(SimWorld world)
    {
        var context = world.DamageContext;
        var token = new object();
        foreach (var member in world.Party.ActiveMembers().Where(world.Party.IsBotDriven))
            member.RegisterKnockbackImmunity(token, () => world.DamageContext == context && member.IsAlive() &&
                world.Party.IsBotDriven(member) && world.Events.Elapsed < ResistUntil);
    }

    private static void ClearPracticeWingVulnerability(SimWorld world)
    {
        if (world.Numbers != null) return;
        foreach (var member in world.Party.ActiveMembers())
            if (member.HasStatus(StatusId.MagicVulnerabilityUp))
                member.RemoveStatus(StatusId.MagicVulnerabilityUp);
    }
}

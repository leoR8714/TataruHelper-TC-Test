using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P4CrystallizeTime.FruP4CrystallizeTimeRoutes;
using static AnoMech.Scenarios.Fru.P4CrystallizeTime.FruP4CrystallizeTimeState;

using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.Fru.P4CrystallizeTime;

internal enum CrystallizeTimeAssignment { AeroWest, IceWest, Eruption, Ice, Darkness, Water, AeroEast, IceEast }

public class FruP4CrystallizeTimeAi : IFruCrystallizeAi
{
    public virtual string Name => "國服 · 17Y（Y 字擊退、死亡輪迴一七）";
    public virtual string Group => "CN";

    private const float RunSpeed = 6f;
    private const float AeroKnockbackEndsAt = 27.45f;
    private const float StopCleansingAt = 41.1f;
    private const float ArrivalMargin = 0.25f;

    private static readonly PartyRole[] Priority =
        [PartyRole.RegenHealer, PartyRole.ShieldHealer, PartyRole.MainTank, PartyRole.OffTank,
         PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps];

    private FruP4CrystallizeTimeState state = null!;
    private SimWorld world = null!;
    private readonly Dictionary<PartyRole, CrystallizeTimeAssignment> assignments = new();
    private protected readonly Dictionary<PartyRole, CrystallizeTimeAssignment> puddleTargets = new();
    private readonly HashSet<PartyRole> knockedByAero = [];
    private readonly HashSet<PartyRole> holdingClaw = [];
    private readonly HashSet<PartyRole> holdingFang = [];
    private readonly Dictionary<PartyRole, int> moveOrders = new();
    private float elapsed;
    private CrystallizeTimeAssignment? teachingPuddle;

    public virtual void Run(FruP4CrystallizeTimeState stateParam, SimWorld worldParam)
        => Run(stateParam, worldParam, encounterReturn: false);

    public virtual void Run(FruP4CrystallizeTimeState stateParam, SimWorld worldParam, bool encounterReturn)
    {
        state = stateParam;
        world = worldParam;
        elapsed = 0f;
        teachingPuddle = null;
        puddleTargets.Clear();
        knockedByAero.Clear();
        holdingClaw.Clear();
        holdingFang.Clear();
        moveOrders.Clear();
        AssignSidesByPriority();
        world.Teaching.Explain(DebuffsAt, 15.5f - DebuffsAt, "時間結晶", "紅風、紅冰、藍火、藍冰、藍暗或藍水。", role => assignments[role] switch
        {
            CrystallizeTimeAssignment.AeroWest or CrystallizeTimeAssignment.AeroEast => RedPair(role, "紅風"),
            CrystallizeTimeAssignment.IceWest or CrystallizeTimeAssignment.IceEast => RedPair(role, "紅冰"),
            CrystallizeTimeAssignment.Eruption => "藍火要單獨放地火，等北側慢沙漏連線。",
            CrystallizeTimeAssignment.Ice => "藍冰是月環，和藍水、藍暗抱團分攤，等慢沙漏連線。",
            CrystallizeTimeAssignment.Darkness => "藍暗要先分攤水，再帶隊分攤暗，等慢沙漏連線。",
            _ => "藍水要和藍暗、藍冰分攤，等慢沙漏連線。"
        });
        world.Teaching.Explain(15.5f, StopCleansingAt - 15.5f, "時間結晶 · 龍頭與沙漏",
            "紅色接龍頭消爪，藍色踩龍頭留下的圈消牙。", DragonInstruction);

        world.Events.Add(15.5f, () => FollowRoute(state.SlowNorthwest ? PRE_HG_1_NW : PRE_HG_1_NE, arriveBy: 22.7f));
        world.Events.Add(23.3f, () => FollowRoute(state.SlowNorthwest ? POST_HG_1_NW : POST_HG_1_NE, arriveBy: 25.9f));
        world.Events.Add(25.9f, RememberWhoAeroKnocksBack);
        world.Events.Add(26f, () => FollowRoute(PUDDLE_DODGE));
        world.Events.Add(26.7f, () => FollowRoute(state.SlowNorthwest ? POST_KB_NW : POST_KB_NE, arriveBy: 28.2f));
        world.Events.Add(28.5f, () => FollowRoute(state.SlowNorthwest ? POST_HG_2_NW : POST_HG_2_NE, arriveBy: 28.8f));
        world.Events.Add(29.8f, () => FollowRoute(state.East ? POST_UD_E : POST_UD_W, arriveBy: 31.5f));
        world.Events.Add(31.5f, () => FollowRoute(state.East ? POST_EARLY_SOAK_E : POST_EARLY_SOAK_W, arriveBy: 32f));
        world.Events.Add(33.6f, () => FollowRoute(state.East ? POST_HG_3_E : POST_HG_3_W, arriveBy: 34.1f));
        world.Events.Add(34.6f, () => FollowRoute(state.East ? POST_EXA_2_E : POST_EXA_2_W, arriveBy: 36.1f));
        world.Events.Add(36.5f, () => FollowRoute(state.Corner switch
        {
            CrystallizeCorner.NW => POST_EXA_3_NW,
            CrystallizeCorner.NE => POST_EXA_3_NE,
            CrystallizeCorner.SE => POST_EXA_3_SE,
            _ => POST_EXA_3_SW,
        }, arriveBy: 38.1f));
        world.Events.Add(38.9f, () => FollowRoute(state.Corner switch
        {
            CrystallizeCorner.NW => POST_EXA_4_NW,
            CrystallizeCorner.NE => POST_EXA_4_NE,
            CrystallizeCorner.SE => POST_EXA_4_SE,
            _ => POST_EXA_4_SW,
        }, arriveBy: 40.5f));
        var resistFirst = ResistFirstKnockback(encounterReturn);
        world.Teaching.Explain(StopCleansingAt, ReturnSavedAt - StopCleansingAt, "時間結晶 · Y 字回返",
            $"以第二組地火起點{(state.North ? " A" : " C")}為 12 點。", role =>
            $"第二組地火從 {(state.North ? "A" : "C")} 起，把它當 12 點。" +
            RewindInstruction(role, resistFirst));
        world.Teaching.Explain(ReturnSavedAt, StunAt - ReturnSavedAt, "時間結晶 · 碎靈一擊",
            "碎靈一擊點一人，所有人按相對方向分散。", role => "避免重疊，" + (role switch
            {
                PartyRole.MainTank => "沿左前方去場邊。",
                PartyRole.OffTank => "沿右前方去場邊。",
                PartyRole.PhysRangedDps => "去左上。",
                PartyRole.CasterDps => "去右上。",
                PartyRole.RegenHealer => "去正左。",
                PartyRole.ShieldHealer => "去正右。",
                PartyRole.MeleeDpsA => "去左下。",
                _ => "去右下。"
            }) + (resistFirst ? "回返前 2 秒開防擊退，擋第一下，吃第二下。" : "回返後吃兩次擊退。"));
        world.Teaching.Explain(StunEndsAt, 11.5f, "死亡輪迴 · 一七分攤", "回中後再分組，四次判定結束再集合。", role =>
            AkhMornTeachingForRole(role, resistFirst));
        world.Events.Add(StopCleansingAt, () => MoveEveryBot(role => RewindSpot(role, resistFirst), arriveBy: 42.5f));
        world.Events.Add(ReturnSavedAt + .05f, () => MoveEveryBot(SpiritTakerSpread, arriveBy: 48.5f));
        if (encounterReturn)
        {
            // Return as Stun ends. On 6MaK/6 the tanks and melee are already in range at +148.367 to +148.990.
            world.Events.Add(StunEndsAt + .15f, () => MoveEveryBot(_ => Vector3.Zero, arriveBy: 63.6f));
            world.Events.Add(65.3f, () => MoveEveryBot(AkhMornSpot, arriveBy: 68.45f));
        }
        else world.Events.Add(61.7f, () => MoveEveryBot(AkhMornSpot, arriveBy: 68.9f));
    }

    public virtual void Tick(FruP4CrystallizeTimeState stateParam, SimWorld worldParam, float delta)
    {
        elapsed += delta;
        foreach (var bot in world.Party.ActiveMembers().Where(b => world.Party.IsBotDriven(b) || b is SimPlayer && world.Teaching.Enabled))
        {
            var role = ((ISimPartyMember)bot).Role;
            ReactToClawCaught(bot, role);
            ReactToFangCleansed(bot, role);
        }
        if (world.Teaching.Enabled && teachingPuddle is { } source
            && state.DragonPuddles.TryGetValue(CatcherOf(world.Party.PlayerRole, source), out var puddle))
            world.Teaching.Point(world.Party.PlayerRole, puddle);
        ChasePuddles();
    }

    private protected virtual PartyRole CatcherOf(PartyRole soaker, CrystallizeTimeAssignment source) => RoleOf(source);

    private void AssignSidesByPriority()
    {
        assignments.Clear();
        foreach (var role in Enum.GetValues<PartyRole>())
            assignments[role] = state.Debuff(role) switch
            {
                CrystallizeDebuff.RedAero => IsWestOfPair(role) ? CrystallizeTimeAssignment.AeroWest : CrystallizeTimeAssignment.AeroEast,
                CrystallizeDebuff.RedIce => IsWestOfPair(role) ? CrystallizeTimeAssignment.IceWest : CrystallizeTimeAssignment.IceEast,
                CrystallizeDebuff.BlueEruption => CrystallizeTimeAssignment.Eruption,
                CrystallizeDebuff.BlueIce => CrystallizeTimeAssignment.Ice,
                CrystallizeDebuff.BlueDarkness => CrystallizeTimeAssignment.Darkness,
                _ => CrystallizeTimeAssignment.Water,
            };
    }

    private string RedPair(PartyRole role, string debuff)
    {
        var other = Priority.First(r => r != role && state.Debuff(r) == state.Debuff(role));
        return $"你和 {SeatName(other)} 都是{debuff}。按 H1、H2、MT、ST、D1 至 D4 排序，你{(IsWestOfPair(role) ? "在前，去西側" : "在後，去東側")}。";
    }

    protected virtual string DragonInstruction(PartyRole role)
    {
        var slow = state.SlowNorthwest ? "西北" : "東北";
        var opposite = state.SlowNorthwest ? "東南" : "西南";
        var assignment = assignments[role];
        if (assignment is CrystallizeTimeAssignment.IceWest or CrystallizeTimeAssignment.IceEast)
            return $"紅冰的爪先到期，去{(assignment == CrystallizeTimeAssignment.IceWest ? "西" : "東")}側接第一次龍頭，同時放冰，隨後讓出地面圈。";
        if (assignment is CrystallizeTimeAssignment.AeroWest or CrystallizeTimeAssignment.AeroEast)
        {
            bool west = assignment == CrystallizeTimeAssignment.AeroWest;
            string water = west != state.SlowNorthwest ? "和藍水組分攤" : "和藍水組拉開";
            return $"紅風去{(west ? "西南" : "東南")}，{water}。讓紅冰先消爪，放風後接第二次龍頭消爪。";
        }
        var side = assignment is CrystallizeTimeAssignment.Eruption or CrystallizeTimeAssignment.Ice ? "西" : "東";
        var source = assignment is CrystallizeTimeAssignment.Eruption or CrystallizeTimeAssignment.Darkness ? "紅冰" : "紅風";
        var duty = assignment switch
        {
            CrystallizeTimeAssignment.Eruption => $"藍火去{slow}慢沙漏單獨放地火",
            CrystallizeTimeAssignment.Ice => $"藍冰去{opposite}慢沙漏，分攤水後和隊友貼緊躲月環",
            CrystallizeTimeAssignment.Darkness => $"藍暗去{opposite}慢沙漏，先分攤水，擊退後再分攤暗",
            _ => $"藍水去{opposite}慢沙漏，和藍暗、藍冰、同側紅風四人分攤"
        };
        return $"{duty}。隨後踩{side}側{source}留下的圈消牙。";
    }

    private bool IsWestOfPair(PartyRole role) => Priority.First(r => state.Debuff(r) == state.Debuff(role)) == role;

    private PartyRole RoleOf(CrystallizeTimeAssignment assignment) => assignments.First(a => a.Value == assignment).Key;

    private IEnumerable<SimCharacter> Bots() => world.Party.ActiveMembers().Where(world.Party.IsBotDriven).ToList();

    private void FollowRoute(IReadOnlyDictionary<CrystallizeTimeAssignment, CrystallizeTimeDestination> route, float? arriveBy = null)
    {
        foreach (var (assignment, destination) in route)
        {
            var role = RoleOf(assignment);
            puddleTargets.Remove(role);
            if (role == world.Party.PlayerRole)
            {
                teachingPuddle = destination.Puddle;
                if (teachingPuddle == null) world.Teaching.Point(role, destination.Position);
                else world.Teaching.ClearPoint();
            }
            if (world.Party.Get(role) is not { } bot || !bot.IsAlive() || !world.Party.IsBotDriven(bot)) continue;
            if (destination.Puddle is { } source)
            {
                CancelPendingMove(role);
                puddleTargets[role] = source;
            }
            else
            {
                var leaveNoSoonerThan = knockedByAero.Contains(role) ? AeroKnockbackEndsAt : 0f;
                MoveLeavingAsLateAsPossible(bot, role, destination.Position, arriveBy, leaveNoSoonerThan);
            }
        }
    }

    private void MoveEveryBot(Func<PartyRole, Vector3> spot, float arriveBy)
    {
        teachingPuddle = null;
        if (world.Teaching.Enabled && world.Party.Player is { } player) world.Teaching.Point(player.Role, spot(player.Role));
        puddleTargets.Clear();
        foreach (var bot in Bots())
        {
            var role = ((ISimPartyMember)bot).Role;
            MoveLeavingAsLateAsPossible(bot, role, spot(role), arriveBy);
        }
    }

    private void MoveLeavingAsLateAsPossible(SimCharacter bot, PartyRole role, Vector3 destination, float? arriveBy, float leaveNoSoonerThan = 0f)
    {
        // Aero projects small errors in the pre-knockback bait into a different landing point.
        var walk = Vector2.Distance(new Vector2(bot.Position.X, bot.Position.Z), new Vector2(destination.X, destination.Z)) / RunSpeed;
        var leaveAt = MathF.Max(leaveNoSoonerThan, arriveBy is { } deadline ? deadline - ArrivalMargin - walk : 0f);
        var order = CancelPendingMove(role);
        if (leaveAt <= elapsed)
        {
            bot.MovePreciselyTo(destination, RunSpeed);
            return;
        }
        world.Events.Add(leaveAt - elapsed, () =>
        {
            if (moveOrders[role] == order && bot.IsAlive()) bot.MovePreciselyTo(destination, RunSpeed);
        });
    }

    private void MoveNow(SimCharacter bot, PartyRole role, Vector3 destination)
    {
        if (bot is SimPlayer)
        {
            teachingPuddle = null;
            world.Teaching.Point(role, destination);
            if (!world.Party.IsBotDriven(bot)) return;
        }
        CancelPendingMove(role);
        bot.MoveTo(destination, RunSpeed);
    }

    private int CancelPendingMove(PartyRole role) => moveOrders[role] = moveOrders.GetValueOrDefault(role) + 1;

    private void RememberWhoAeroKnocksBack()
    {
        var aeros = state.Holders(CrystallizeDebuff.RedAero).Select(world.Party.Get).OfType<SimCharacter>().ToList();
        foreach (var member in world.Party.ActiveMembers())
            if (member is ISimPartyMember slot && aeros.Any(a => a != member && Vector3.Distance(a.Position, member.Position) <= 15f))
                knockedByAero.Add(slot.Role);
    }

    private void ReactToClawCaught(SimCharacter bot, PartyRole role)
    {
        var holds = bot.HasStatus(StatusId.Wyrmclaw);
        if (holds) { holdingClaw.Add(role); return; }
        if (!holdingClaw.Remove(role) || state.Debuff(role) != CrystallizeDebuff.RedAero) return;
        var escape = state.East ? POST_EARLY_SOAK_E : POST_EARLY_SOAK_W;
        MoveNow(bot, role, escape[assignments[role]].Position);
    }

    private void ReactToFangCleansed(SimCharacter bot, PartyRole role)
    {
        var holds = bot.HasStatus(StatusId.Wyrmfang);
        if (holds) { holdingFang.Add(role); return; }
        if (!holdingFang.Remove(role) || elapsed >= StopCleansingAt) return;
        puddleTargets.Remove(role);
        if (AfterCleanse.TryGetValue(assignments[role], out var next)) MoveNow(bot, role, next.Position);
    }

    private IReadOnlyDictionary<CrystallizeTimeAssignment, CrystallizeTimeDestination> AfterCleanse => state.Corner switch
    {
        CrystallizeCorner.NW => POST_SOAK_TARGET_NW,
        CrystallizeCorner.NE => POST_SOAK_TARGET_NE,
        CrystallizeCorner.SE => POST_SOAK_TARGET_SE,
        _ => POST_SOAK_TARGET_SW,
    };

    private protected virtual void ChasePuddles()
    {
        foreach (var (role, source) in puddleTargets)
            if (world.Party.Get(role) is { } bot && bot.IsAlive()
                && state.DragonPuddles.TryGetValue(CatcherOf(role, source), out var puddle))
                bot.MoveTo(puddle, RunSpeed);
    }

    protected virtual bool ResistFirstKnockback(bool encounterReturn) =>
        encounterReturn && world.PrepareEnemyDamageAbsorption != null;

    protected Vector3 Relative(float right, float forward) => new Vector3(right, 0, -forward) * (state.North ? 1 : -1);

    protected int FirstWaveSide => state.East == state.North ? 1 : -1;

    protected virtual string RewindInstruction(PartyRole role, bool resistFirst)
    {
        if (resistFirst)
            return role switch
            {
                PartyRole.MainTank => "雙坦在前引聖翼，你在左前記錄，開大減傷。",
                PartyRole.OffTank => "雙坦在前引聖翼，你在右前記錄，開大減傷。",
                _ => "雙坦在前引聖翼，你在人群中線、雙坦身後記錄回返。"
            };

        var first = FirstWaveSide;
        return $"沒有職業防擊退，向第一組地火起點{(state.East ? " B" : " D")} 偏移，留出兩次擊退的距離。" +
            (!role.IsTank() ? "在兩坦之間抱團記錄。" :
                (role == PartyRole.MainTank ? -1 : 1) == first ? "你靠第一組地火起點記錄，引聖翼。" :
                "你靠第二組地火起點記錄，引聖翼。");
    }

    protected virtual Vector3 RewindSpot(PartyRole role, bool resistFirst)
    {
        var side = (int)role % 2 == 0 ? -1 : 1;
        var first = FirstWaveSide;
        var nearFirst = side == first;
        if (resistFirst)
            return Relative(side * (role.IsTank() ? 6 : .3f), (role.IsTank() ? 8.5f : 3.5f) + (nearFirst ? -.25f : .25f));

        if (role.IsTank()) return nearFirst ? Relative(first * 11.5f, 5.8f) : Relative(first * 7.5f, 13.5f);
        return Relative(first * 8.5f + side * .3f, nearFirst ? 7.85f : 9.15f);
    }

    private Vector3 SpiritTakerSpread(PartyRole role)
    {
        var side = (int)role % 2 == 0 ? -1 : 1;
        return role switch
        {
            PartyRole.MainTank or PartyRole.OffTank => Relative(side * 9.5f, 15.6f),
            PartyRole.PhysRangedDps or PartyRole.CasterDps => Relative(side * 11.5f, 8),
            PartyRole.RegenHealer or PartyRole.ShieldHealer => Relative(side * 5.6f, 2),
            _ => Relative(side * 7.5f, -5),
        };
    }

    protected virtual Vector3 AkhMornSpot(PartyRole role) => new(role == PartyRole.MainTank ? -4.6f : 4.6f, 0, 0);

    protected virtual string AkhMornTeachingForRole(PartyRole role, bool resistFirst) =>
        role != PartyRole.MainTank ? "去東側與 ST 七人分攤。" :
            resistFirst ? "MT 去西側單吃，提前安排減傷。" : "MT 去西側單吃，和東組保持距離。";
}

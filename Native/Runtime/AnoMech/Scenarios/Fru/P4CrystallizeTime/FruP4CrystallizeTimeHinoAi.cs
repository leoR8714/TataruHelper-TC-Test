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

public sealed class FruP4CrystallizeTimeHinoAi : IFruCrystallizeAi
{
    public string Name => "日野 · 安置基準";
    public string Group => "日野";

    private const float RunSpeed = 6f;
    private const float AeroKnockbackEndsAt = 27.45f;
    private const float StopCleansingAt = 41.1f;
    private const float ArrivalMargin = 0.25f;

    private static readonly PartyRole[] Priority =
        [PartyRole.RegenHealer, PartyRole.MainTank, PartyRole.OffTank, PartyRole.MeleeDpsA,
         PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps, PartyRole.ShieldHealer];

    private FruP4CrystallizeTimeState state = null!;
    private SimWorld world = null!;
    private readonly Dictionary<PartyRole, CrystallizeTimeAssignment> assignments = new();
    private readonly Dictionary<PartyRole, CrystallizeTimeAssignment> puddleTargets = new();
    private readonly HashSet<PartyRole> knockedByAero = [];
    private readonly HashSet<PartyRole> holdingClaw = [];
    private readonly HashSet<PartyRole> holdingFang = [];
    private readonly Dictionary<PartyRole, int> moveOrders = new();
    private float elapsed;
    private CrystallizeTimeAssignment? teachingPuddle;

    public void Run(FruP4CrystallizeTimeState stateParam, SimWorld worldParam)
        => Run(stateParam, worldParam, encounterReturn: false);

    public void Run(FruP4CrystallizeTimeState stateParam, SimWorld worldParam, bool encounterReturn)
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
        // Nukemaru after the opening: red ice stays east/west until the head hits, then the ice nearer the steel joins the stack and the other sprints north.
        world.Events.Add(23.3f, () => MoveEveryBot(HoldIceOrSouth, arriveBy: 25.6f));
        world.Events.Add(25.9f, RememberWhoAeroKnocksBack);
        world.Events.Add(26.15f, () => MoveEveryBot(AfterIce, arriveBy: 27.6f));
        world.Events.Add(27.4f, () => MoveEveryBot(AfterSecondHourglass, arriveBy: 28.7f));
        world.Events.Add(29.1f, () => MoveEveryBot(WindIntercept, arriveBy: 30.4f));
        world.Events.Add(31.7f, BeginPuddleCleanse);
        world.Events.Add(34.3f, () => MoveEveryBot(FirstLineSafe, arriveBy: 35.6f));
        world.Events.Add(36.4f, () => MoveEveryBot(SecondLineSafe, arriveBy: 38.6f));
        world.Events.Add(39.1f, () => MoveEveryBot(_ => Vector3.Zero, arriveBy: 40.6f));
        var resistFirst = encounterReturn && world.PrepareEnemyDamageAbsorption != null;
        world.Teaching.Explain(StopCleansingAt, ReturnSavedAt - StopCleansingAt, "時間結晶 · Y 字回返",
            $"以第二組地火起點{(state.North ? " A" : " C")}為 12 點。", role =>
            $"第二組地火從 {(state.North ? "A" : "C")} 起，把它當 12 點。" +
            RewindInstruction(role, resistFirst));
        world.Teaching.Explain(ReturnSavedAt, StunAt - ReturnSavedAt, "時間結晶 · 碎靈一擊",
            "碎靈一擊點一人，所有人按相對方向分散。", role => "避免重疊，" + (role switch
            {
                PartyRole.MainTank => "去相對左前。",
                PartyRole.OffTank => "去相對右前。",
                PartyRole.PhysRangedDps => "去相對左上。",
                PartyRole.CasterDps => "去相對右上。",
                PartyRole.RegenHealer => "去相對正左。",
                PartyRole.ShieldHealer => "去相對正右。",
                PartyRole.MeleeDpsA => "去相對左下。",
                _ => "去相對右下。"
            }) + (resistFirst ? "碎靈一擊後開防擊退，擋第一下，吃第二下。" : "回返後吃兩次擊退。"));
        world.Teaching.Explain(StunEndsAt, 11.5f, "死亡輪迴 · 一七分攤", "回中後再分組，四次判定結束再集合。", role =>
            role == PartyRole.OffTank ? (resistFirst ? "ST 去西側單吃，提前安排減傷。" : "ST 去西側單吃，和東組保持距離。") :
                "去東側中央與其餘七人分攤。");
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

    public void Tick(FruP4CrystallizeTimeState stateParam, SimWorld worldParam, float delta)
    {
        elapsed += delta;
        foreach (var bot in world.Party.ActiveMembers().Where(b => world.Party.IsBotDriven(b) || b is SimPlayer && world.Teaching.Enabled))
        {
            var role = ((ISimPartyMember)bot).Role;
            ReactToClawCaught(bot, role);
            ReactToFangCleansed(bot, role);
        }
        if (world.Teaching.Enabled && teachingPuddle is { } source && state.DragonPuddles.TryGetValue(RoleOf(source), out var puddle))
            world.Teaching.Point(world.Party.PlayerRole, puddle);
        ChasePuddles();
    }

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
        return $"你和 {SeatName(other)} 都是{debuff}。按 H1、MT、ST、D1 至 D4、H2 排序，你{(IsWestOfPair(role) ? "在前，去西側" : "在後，去東側")}。";
    }

    private string DragonInstruction(PartyRole role)
    {
        var slow = state.SlowNorthwest ? "西北" : "東北";
        var opposite = state.SlowNorthwest ? "東南" : "西南";
        var assignment = assignments[role];
        if (assignment is CrystallizeTimeAssignment.IceWest or CrystallizeTimeAssignment.IceEast)
        {
            bool steel = assignment == CrystallizeTimeAssignment.IceWest == state.SlowNorthwest;
            return $"紅冰先在{(assignment == CrystallizeTimeAssignment.IceWest ? "西" : "東")}側等龍頭。冰炸開後，{(steel ? "你靠近藍火，北上加入分攤" : "你衝刺去北側，避開沙漏")}。";
        }
        if (assignment is CrystallizeTimeAssignment.AeroWest or CrystallizeTimeAssignment.AeroEast)
        {
            bool west = assignment == CrystallizeTimeAssignment.AeroWest;
            return $"紅風去{(west ? "西南" : "東南")}。讓紅冰先消爪，第二次沙漏後先讓龍頭打到自己，再離開交叉點。";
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
        MoveNow(bot, role, assignments[role] == CrystallizeTimeAssignment.AeroWest ? new Vector3(-8f, 0f, 12f) : new Vector3(8f, 0f, 12f));
    }

    private void ReactToFangCleansed(SimCharacter bot, PartyRole role)
    {
        var holds = bot.HasStatus(StatusId.Wyrmfang);
        if (holds) { holdingFang.Add(role); return; }
        if (!holdingFang.Remove(role) || elapsed >= StopCleansingAt) return;
        puddleTargets.Remove(role);
        MoveNow(bot, role, SecondLineSafe(role));
    }

    private void ChasePuddles()
    {
        foreach (var (role, source) in puddleTargets)
            if (world.Party.Get(role) is { } bot && bot.IsAlive()
                && state.DragonPuddles.TryGetValue(RoleOf(source), out var puddle))
                bot.MoveTo(puddle, RunSpeed);
    }

    private bool SteelIceWest => state.SlowNorthwest;

    private Vector3 HoldIceOrSouth(PartyRole role) => assignments[role] switch
    {
        CrystallizeTimeAssignment.IceWest => new Vector3(-12.6f, 0f, 0f),
        CrystallizeTimeAssignment.IceEast => new Vector3(12.6f, 0f, 0f),
        CrystallizeTimeAssignment.AeroWest => new Vector3(-12f, 0f, 14f),
        CrystallizeTimeAssignment.AeroEast => new Vector3(12f, 0f, 14f),
        CrystallizeTimeAssignment.Eruption => new Vector3(state.SlowNorthwest ? -8f : 8f, 0f, -11f),
        _ => new Vector3(state.SlowNorthwest ? 6f : -6f, 0f, 13f),
    };

    private Vector3 AfterIce(PartyRole role)
    {
        var assignment = assignments[role];
        if (assignment == CrystallizeTimeAssignment.IceWest && SteelIceWest) return new Vector3(-4f, 0f, -8f);
        if (assignment == CrystallizeTimeAssignment.IceEast && !SteelIceWest) return new Vector3(4f, 0f, -8f);
        if (assignment is CrystallizeTimeAssignment.IceWest or CrystallizeTimeAssignment.IceEast)
            return new Vector3(assignment == CrystallizeTimeAssignment.IceWest ? -10f : 10f, 0f, -6f);
        if (assignment == CrystallizeTimeAssignment.Eruption) return new Vector3(state.SlowNorthwest ? -6f : 6f, 0f, -9f);
        return HoldIceOrSouth(role);
    }

    private Vector3 AfterSecondHourglass(PartyRole role)
    {
        var assignment = assignments[role];
        if (assignment is CrystallizeTimeAssignment.AeroWest) return new Vector3(-9f, 0f, 9f);
        if (assignment is CrystallizeTimeAssignment.AeroEast) return new Vector3(9f, 0f, 9f);
        if (assignment is CrystallizeTimeAssignment.IceWest or CrystallizeTimeAssignment.IceEast)
            return new Vector3(assignment == CrystallizeTimeAssignment.IceWest ? -8f : 8f, 0f, -8f);
        return new Vector3(0f, 0f, -6f);
    }

    private Vector3 WindIntercept(PartyRole role)
    {
        var assignment = assignments[role];
        var holdsClaw = world.Party.Get(role)?.HasStatus(StatusId.Wyrmclaw) == true;
        if (assignment == CrystallizeTimeAssignment.AeroWest && holdsClaw) return new Vector3(-8.9f, 0f, 8.9f);
        if (assignment == CrystallizeTimeAssignment.AeroEast && holdsClaw) return new Vector3(8.9f, 0f, 8.9f);
        if (assignment is CrystallizeTimeAssignment.AeroWest) return new Vector3(-8f, 0f, 12f);
        if (assignment is CrystallizeTimeAssignment.AeroEast) return new Vector3(8f, 0f, 12f);
        return AfterSecondHourglass(role);
    }

    private void BeginPuddleCleanse()
    {
        puddleTargets.Clear();
        var sources = new[]
        {
            CrystallizeTimeAssignment.IceWest, CrystallizeTimeAssignment.IceEast,
            CrystallizeTimeAssignment.AeroWest, CrystallizeTimeAssignment.AeroEast,
        };
        var blues = new[]
        {
            CrystallizeTimeAssignment.Water, CrystallizeTimeAssignment.Ice,
            CrystallizeTimeAssignment.Darkness, CrystallizeTimeAssignment.Eruption,
        };
        for (var i = 0; i < blues.Length; i++)
        {
            var role = RoleOf(blues[i]);
            puddleTargets[role] = sources[i];
            if (role == world.Party.PlayerRole) world.Teaching.Point(role, state.DragonPuddles.GetValueOrDefault(RoleOf(sources[i])));
        }
    }

    private Vector3 FirstLineSafe(PartyRole role)
    {
        var x = state.East ? 8f : -8f;
        return new Vector3(x, 0f, role.IsTank() ? -1f : 1f);
    }

    private Vector3 SecondLineSafe(PartyRole role)
    {
        var z = state.North ? -8f : 8f;
        return new Vector3(role.IsTank() ? -1.2f : 1.2f, 0f, z);
    }

    private Vector3 Relative(float right, float forward) => new Vector3(right, 0, -forward) * (state.North ? 1 : -1);

    private string RewindInstruction(PartyRole role, bool resistFirst)
    {
        var spot = role switch
        {
            PartyRole.MainTank => "你在左前記錄。",
            PartyRole.OffTank => "你在右前記錄。",
            _ => "你在中前、雙坦身後記錄。"
        };
        return "面向第二組地火起點，MT 左前、ST 右前，其他人中前。" + spot +
            (resistFirst ? "開大減傷。" : "");
    }

    private Vector3 RewindSpot(PartyRole role, bool resistFirst)
    {
        var side = (int)role % 2 == 0 ? -1 : 1;
        // Nukemaru Y: MT front-left, ST front-right, everyone else center-front, all toward the second line origin.
        if (role == PartyRole.MainTank) return Relative(-5f, 7f);
        if (role == PartyRole.OffTank) return Relative(5f, 7f);
        return Relative(side * 1.1f, 3.2f);
    }

    private Vector3 SpiritTakerSpread(PartyRole role) => role switch
    {
        PartyRole.MainTank => Relative(-12f, 12f),
        PartyRole.OffTank => Relative(12f, 12f),
        PartyRole.RegenHealer => Relative(-11f, 0f),
        PartyRole.ShieldHealer => Relative(11f, 0f),
        PartyRole.MeleeDpsA => Relative(-9f, -9f),
        PartyRole.MeleeDpsB => Relative(9f, -9f),
        PartyRole.PhysRangedDps => Relative(-9f, 8f),
        _ => Relative(9f, 8f),
    };

    // 第二次死亡輪迴：ST 西側單吃，其餘七人東側。沿用既有 ±4.6，補丁座標是 ±5、南偏 3。
    private static Vector3 AkhMornSpot(PartyRole role) => new(role == PartyRole.OffTank ? -4.6f : 4.6f, 0, 0);
}

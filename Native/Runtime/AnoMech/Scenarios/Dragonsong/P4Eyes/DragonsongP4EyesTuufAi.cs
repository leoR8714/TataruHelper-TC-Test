using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Dragonsong.DragonsongConstants;
using static AnoMech.Scenarios.Dragonsong.P4Eyes.DragonsongP4EyesState;

namespace AnoMech.Scenarios.Dragonsong.P4Eyes;

public sealed class DragonsongP4EyesTuufAi : IScenarioAi<DragonsongP4EyesState>
{
    public string Name => "TUUF";
    public string Group => "TUUF";

    private static readonly PartyRole[] InitialSlots = [PartyRole.MeleeDpsA, PartyRole.CasterDps, PartyRole.PhysRangedDps, PartyRole.MeleeDpsB];

    // North: D1 D4. Then MT ST. Then H1 H2. South: D2 D3.
    private static readonly Dictionary<PartyRole, Vector3> Wait = new()
    {
        [PartyRole.MeleeDpsA] = new(-8, 0, -12), [PartyRole.CasterDps] = new(8, 0, -12),
        [PartyRole.MainTank] = new(-4, 0, -4), [PartyRole.OffTank] = new(4, 0, -4),
        [PartyRole.RegenHealer] = new(-4, 0, 4), [PartyRole.ShieldHealer] = new(4, 0, 4),
        [PartyRole.MeleeDpsB] = new(-8, 0, 12), [PartyRole.PhysRangedDps] = new(8, 0, 12),
    };
    private static readonly Dictionary<PartyRole, Vector3> YellowPop = new()
    {
        [PartyRole.MainTank] = new(-16, 0, -.7f), [PartyRole.RegenHealer] = new(-16, 0, .7f),
        [PartyRole.OffTank] = new(16, 0, -.7f), [PartyRole.ShieldHealer] = new(16, 0, .7f),
    };
    private static readonly Dictionary<PartyRole, PartyRole> Partner = new()
    {
        [PartyRole.MeleeDpsA] = PartyRole.MainTank, [PartyRole.MeleeDpsB] = PartyRole.RegenHealer,
        [PartyRole.PhysRangedDps] = PartyRole.OffTank, [PartyRole.CasterDps] = PartyRole.ShieldHealer,
    };
    private static readonly Dictionary<PartyRole, Vector3> BluePop = new()
    {
        [PartyRole.MeleeDpsA] = new(-9.3f, 0, -6.3f), [PartyRole.CasterDps] = new(9.3f, 0, -6.3f),
        [PartyRole.MeleeDpsB] = new(-9.3f, 0, 6.3f), [PartyRole.PhysRangedDps] = new(9.3f, 0, 6.3f),
    };
    // Around the blue eye: 1 north-west, 2 north-east, 3 south-east, 4 south-west.
    private static readonly Vector3[] Slots = [new(-14.5f, 0, -4.5f), new(-5.5f, 0, -4.5f), new(-5.5f, 0, 4.5f), new(-14.5f, 0, 4.5f)];

    private DragonsongP4EyesState state = null!;
    private SimWorld world = null!;

    public void Run(DragonsongP4EyesState stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        var ai = new AiManager(world);
        var phaseStart = world.Events.Elapsed;
        world.Teaching.Explain(0, DragonsongEyeSouls.ReleaseAt, "雙龍眼 · 集合", "承接盟友的增益。", _ => "全員在 C 點集合。");
        world.Teaching.Explain(DragonsongEyeSouls.ReleaseAt + .3f, ColorsAt - DragonsongEyeSouls.ReleaseAt - .3f,
            "雙龍眼 · 兩列站位", "面向北方，按從北到南的順序排隊。",
            role => "北側 D1、D4，其下 MT、ST，再下 H1、H2，南側 D2、D3。坦克治療要紅線，DPS 要藍線。", role => Wait[role]);
        ai.Move(0f, () => ByRole(_ => DragonsongEyeSouls.Stack), sprint: true);
        ai.Move(DragonsongEyeSouls.ReleaseAt + .3f, () => ByRole(role => Wait[role]), jitter: 0, precise: true);
        ScheduleOrbs(ai, phaseStart);
        world.Teaching.Explain(BlueBurstAt, DiveAt[0] - BlueBurstAt, "幻象衝 · 站位", "以藍眼為中心，左上起順時針為 1 到 4 號位。",
            role => role.IsDps() ? $"紅線去藍眼 {Array.IndexOf(InitialSlots, role) + 1} 號位。" : "藍線在藍眼中心集合，等第一輪幻象衝落地。",
            role => role.IsDps() ? Slots[Array.IndexOf(InitialSlots, role)] : DragonsongP4EyesScenario.BlueEye);
        for (var wave = 0; wave < 3; wave++)
        {
            var w = wave;
            world.Events.Add(DiveAt[w] + .25f, () => StartDiveSwap(ai, w, phaseStart));
        }

        // Once the fourth dive has landed, a surviving eye can still finish its raidwide.
        // Stack on the inner edge of the lower-HP eye so melee can help end its cast.
        ai.Move(DiveAt[^1] + 1.25f, () =>
        {
            var eye = FocusEye();
            return ByRole(_ => eye == null ? null : InnerEyePosition(eye));
        });
        ai.Move(SteepInRageAt - 4f, () =>
        {
            var eye = FocusEye();
            return ByRole(_ => eye == null ? new Vector3(0, 0, 2) : InnerEyePosition(eye));
        });
        ai.Move(SteepInRageAt + 1.5f, () =>
        {
            var eye = FocusEye();
            return ByRole(_ => eye == null ? null : InnerEyePosition(eye));
        });
    }

    private SimEnemy? FocusEye() => DragonsongFight.Of(world) is { Phase: "P4", SourceOwnsActions: true,
            SourceOwnsP1Support: true, Progression.IsCurrent: true }
        ? world.Children.OfType<SimEnemy>().Where(eye => eye.IsAlive() && eye.Targetable && DragonsongPhaseActors.Owns(world, eye) &&
            eye.BNpcBaseId is BNpcBaseId.LeftEye or BNpcBaseId.RightEye).OrderBy(eye => eye.Health).FirstOrDefault()
        : null;

    internal static Vector3 InnerEyePosition(SimEnemy eye)
    {
        var towardCenter = -Vector3.Normalize(eye.Position);
        return eye.Position + towardCenter * Math.Min(eye.Position.Length(), eye.HitboxRadius + 1.5f);
    }

    private bool IsRed(PartyRole role) => world.Party.Get(role)?.HasStatus(StatusId.Clawbound) == true;

    private bool IsBlue(PartyRole role) => world.Party.Get(role)?.HasStatus(StatusId.Fangbound) == true;

    private void ScheduleOrbs(AiManager ai, float phaseStart)
    {
        const float approachYellowAt = ColorsAt + 2.5f;
        var destinations = new Dictionary<PartyRole, Vector3>(Wait);
        var departed = new HashSet<PartyRole>();
        bool WrongColour(PartyRole role) => role.IsDps() ? IsRed(role) : IsBlue(role);
        bool YellowPopped(PartyRole role) => state.PoppedYellowOrbs.Contains(YellowOrbX[Wait[role].X < 0 ? 0 : 1]);
        bool SideCleared(int slot) => state.PoppedBlueOrbs.Contains(BlueOrbs[slot]) &&
            state.PoppedBlueOrbs.Contains(BlueOrbs[slot ^ 2]);
        world.Teaching.Explain(ColorsAt, approachYellowAt - ColorsAt, "雙龍眼 · 初始連線", "坦克和治療拿紅線，DPS 拿藍線。",
            role => WrongColour(role) ? "去場中換色，確認顏色改變後回到原位。" : "顏色正確，在原位等待。",
            role => WrongColour(role) ? Vector3.Zero : Wait[role]);
        world.Teaching.Explain(approachYellowAt, YellowReadyAt - approachYellowAt, "雙龍眼 · 黃球", "黃球變大兩次後，坦克和治療一起撞球。",
            role => WrongColour(role) ? "先在場中完成換色。" : role.IsDps() ? "原位等本側黃球炸開，再去接紅線。" :
                Wait[role].X < 0 ? "西側坦克和治療一起分攤西側黃球。" : "東側坦克和治療一起分攤東側黃球。", role => destinations[role]);
        world.Teaching.Explain(YellowReadyAt, BlueBurstAt - YellowReadyAt, "雙龍眼 · 交接與藍球", "黃球炸開後，DPS 去坦克和治療處換色，再各自撞藍球。",
            role =>
            {
                if (!YellowPopped(role)) return role.IsDps() ? "等本側黃球炸開。" : "坦克和治療一起撞黃球。";
                if (!role.IsDps()) return IsRed(role) ? "留在黃球處，等 DPS 來換色。" : "拿到藍線，去藍眼集合。";
                if (departed.Contains(role)) return $"去藍眼 {Array.IndexOf(InitialSlots, role) + 1} 號位。";
                if (IsRed(role)) return "單獨撞自己的藍球。";
                return "去搭檔的黃球處接紅線。";
            }, role => destinations[role]);

        void Observe()
        {
            var elapsed = world.Events.Elapsed - phaseStart;
            var changes = new Dictionary<PartyRole, Vector3>();
            void Go(PartyRole role, Vector3 target)
            {
                if (destinations[role] == target) return;
                destinations[role] = changes[role] = target;
            }
            foreach (var (dps, support) in Partner)
            {
                if (!YellowPopped(support))
                {
                    Go(dps, WrongColour(dps) ? Vector3.Zero : Wait[dps]);
                    Go(support, WrongColour(support) ? Vector3.Zero : elapsed < approachYellowAt ? Wait[support] : YellowPop[support]);
                    continue;
                }
                var slot = Array.IndexOf(InitialSlots, dps);
                if (state.PoppedBlueOrbs.Contains(BlueOrbs[slot]) && elapsed >= BlueReadyAt + 1.1f)
                {
                    departed.Add(dps);
                    Go(dps, Slots[slot]);
                    if (IsBlue(support) && SideCleared(slot)) Go(support, DragonsongP4EyesScenario.BlueEye);
                }
                else
                {
                    Go(dps, IsRed(dps) ? BluePop[dps] : YellowPop[support]);
                    Go(support, IsBlue(support) ? DragonsongP4EyesScenario.BlueEye : YellowPop[support]);
                }
            }
            if (changes.Count > 0)
                ai.Move(0, () => ByRole(role => changes.TryGetValue(role, out var at) ? at : null),
                    jitter: 0, sprint: elapsed < approachYellowAt, precise: true);
            if (departed.Count < InitialSlots.Length && elapsed < BlueBurstAt)
                world.Events.Add(.125f, Observe);
        }
        world.Events.Add(ColorsAt + .15f, Observe);
    }

    private static int DiveSlot(Vector3 position) =>
        Enumerable.Range(0, Slots.Length).MinBy(i => Vector3.DistanceSquared(Slots[i], position));

    private static int DivePriority(int slot) => slot == 0 ? 0 : 4 - slot;

    private void StartDiveSwap(AiManager ai, int wave, float phaseStart)
    {
        var incoming = wave switch
        {
            0 => [PartyRole.RegenHealer, PartyRole.ShieldHealer],
            1 => [PartyRole.MainTank, PartyRole.OffTank],
            _ => state.Dived[0].Select(hit => hit.Role).OrderBy(role => role).ToArray(),
        };
        var hits = state.Dived[wave].OrderBy(hit => DivePriority(DiveSlot(hit.Position))).ToArray();
        var slots = hits.Select(hit => DiveSlot(hit.Position)).ToArray();
        if (incoming.Length != 2 || slots.Length != 2 || slots[0] == slots[1]) return;
        var outgoing = hits.Select(hit => hit.Role).ToArray();
        var exchanged = new HashSet<PartyRole>();
        Vector3? Destination(PartyRole role)
        {
            var index = Array.IndexOf(incoming, role);
            if (index >= 0) return hits[index].Position;
            if (exchanged.Contains(role) || IsBlue(role)) return DragonsongP4EyesScenario.BlueEye;
            var holder = Array.IndexOf(outgoing, role);
            return holder >= 0 ? hits[holder].Position : null;
        }
        world.Teaching.Explain(0, phaseStart + DiveAt[wave + 1] - world.Events.Elapsed, $"幻象衝 · 第 {wave + 1} 輪換位",
            "被衝的人留在原位，確認換成藍線後回藍眼。", role =>
            {
                var i = Array.IndexOf(incoming, role);
                if (i >= 0) return IsRed(role) ? $"留在 {slots[i] + 1} 號位。" :
                    $"從北側{(i == 0 ? "逆時針" : "順時針")}數，去 {slots[i] + 1} 號位接紅線。";
                if (outgoing.Contains(role) && IsRed(role)) return "留在原位等人接紅線，換成藍線後回藍眼。";
                return IsRed(role) ? "保持外圈位置。" : "在藍眼中心集合。";
            }, Destination);
        ai.Move(0, () => ByRole(role => incoming.Contains(role) ? Destination(role) : null),
            jitter: 0f, sprint: true, precise: true);

        // A predicted arrival can precede the actual swap. A still-red holder returning to the blue eye
        // can pass red to a pierced player in the stack. Release each pair only after both colours change.
        void CheckHandoff()
        {
            var returning = new List<PartyRole>(2);
            for (var i = 0; i < slots.Length; i++)
            {
                if (exchanged.Contains(outgoing[i]) || !IsRed(incoming[i]) ||
                    !IsBlue(outgoing[i])) continue;
                exchanged.Add(outgoing[i]);
                returning.Add(outgoing[i]);
            }
            if (returning.Count > 0)
                ai.Move(0, () => ByRole(role => returning.Contains(role) ? DragonsongP4EyesScenario.BlueEye : null), jitter: .2f);
            if (exchanged.Count < 2 &&
                world.Events.Elapsed + .125f < phaseStart + DiveAt[wave + 1])
                world.Events.Add(.125f, CheckHandoff);
        }
        world.Events.Add(.125f, CheckHandoff);
    }

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}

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

public sealed class DragonsongP4EyesMoguAi : IScenarioAi<DragonsongP4EyesState>
{
    public string Name => "國服 · 莫古力";
    public string Group => "CN";

    private static readonly PartyRole[] InitialSlots = [PartyRole.MainTank, PartyRole.OffTank, PartyRole.RegenHealer, PartyRole.ShieldHealer];

    private static readonly Dictionary<PartyRole, Vector3> Wait = new()
    {
        [PartyRole.MainTank] = new(-5, 0, -5), [PartyRole.OffTank] = new(5, 0, -5),
        [PartyRole.RegenHealer] = new(-5, 0, 5), [PartyRole.ShieldHealer] = new(5, 0, 5),
        [PartyRole.MeleeDpsA] = new(-5, 0, -1.5f), [PartyRole.MeleeDpsB] = new(-5, 0, 1.5f),
        [PartyRole.PhysRangedDps] = new(5, 0, -1.5f), [PartyRole.CasterDps] = new(5, 0, 1.5f),
    };
    private static readonly Dictionary<PartyRole, Vector3> YellowPop = new()
    {
        [PartyRole.MeleeDpsA] = new(-16, 0, -.7f), [PartyRole.MeleeDpsB] = new(-16, 0, .7f),
        [PartyRole.PhysRangedDps] = new(16, 0, -.7f), [PartyRole.CasterDps] = new(16, 0, .7f),
    };
    private static readonly Dictionary<PartyRole, PartyRole> Partner = new()
    {
        [PartyRole.MeleeDpsA] = PartyRole.MainTank, [PartyRole.MeleeDpsB] = PartyRole.RegenHealer,
        [PartyRole.PhysRangedDps] = PartyRole.OffTank, [PartyRole.CasterDps] = PartyRole.ShieldHealer,
    };
    private static readonly Dictionary<PartyRole, Vector3> BluePop = new()
    {
        [PartyRole.MainTank] = new(-9.3f, 0, -6.3f), [PartyRole.OffTank] = new(9.3f, 0, -6.3f),
        [PartyRole.RegenHealer] = new(-9.3f, 0, 6.3f), [PartyRole.ShieldHealer] = new(9.3f, 0, 6.3f),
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
            role => Wait[role].X < 0 ? "西列從北到南為 MT、D1、D2、H1。" : "東列從北到南為 ST、D3、D4、H2。", role => Wait[role]);
        ai.Move(0f, () => ByRole(_ => DragonsongEyeSouls.Stack), sprint: true);
        ai.Move(DragonsongEyeSouls.ReleaseAt + .3f, () => ByRole(role => Wait[role]), jitter: 0, precise: true);
        ScheduleOrbs(ai, phaseStart);
        world.Teaching.Explain(BlueBurstAt, DiveAt[0] - BlueBurstAt, "幻象衝 · 站位", "以藍眼為中心，左上起順時針為 1 到 4 號位。",
            role => role.IsDps() ? "藍線在藍眼中心集合，等第一輪幻象衝落地。" : $"紅線去藍眼 {Array.IndexOf(InitialSlots, role) + 1} 號位。",
            role => role.IsDps() ? DragonsongP4EyesScenario.BlueEye : Slots[Array.IndexOf(InitialSlots, role)]);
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
        bool WrongColour(PartyRole role) => role.IsDps() ? IsBlue(role) : IsRed(role);
        bool YellowPopped(PartyRole role) => state.PoppedYellowOrbs.Contains(YellowOrbX[Wait[role].X < 0 ? 0 : 1]);
        bool SideCleared(int slot) => state.PoppedBlueOrbs.Contains(BlueOrbs[slot]) &&
            state.PoppedBlueOrbs.Contains(BlueOrbs[slot ^ 2]);
        world.Teaching.Explain(ColorsAt, approachYellowAt - ColorsAt, "雙龍眼 · 初始連線", "DPS 拿紅線，坦克和治療拿藍線。",
            role => WrongColour(role) ? "去場中換色，確認顏色改變後回到原位。" : "顏色正確，在本列原位等待。",
            role => WrongColour(role) ? Vector3.Zero : Wait[role]);
        world.Teaching.Explain(approachYellowAt, YellowReadyAt - approachYellowAt, "雙龍眼 · 黃球", "黃球變大兩次後，兩名紅線 DPS 一起撞球。",
            role => WrongColour(role) ? "先在場中完成換色。" : !role.IsDps() ? "原位等本組黃球炸開，再去接紅線。" :
                Wait[role].X < 0 ? "D1、D2 一起分攤西側黃球。" : "D3、D4 一起分攤東側黃球。", role => destinations[role]);
        world.Teaching.Explain(YellowReadyAt, BlueBurstAt - YellowReadyAt, "雙龍眼 · 交接與藍球", "DPS 在黃球處等本組坦克和治療接線。北坦南奶，各撞一個藍球。",
            role =>
            {
                if (!YellowPopped(role)) return role.IsDps() ? "兩名紅線 DPS 一起撞黃球。" : "等本組黃球炸開。";
                if (role.IsDps()) return IsRed(role) ? "留在黃球處，等本組坦克和治療來換色。" : "拿到藍線，避開藍球爆炸後去藍眼集合。";
                if (departed.Contains(role)) return $"去藍眼 {Array.IndexOf(InitialSlots, role) + 1} 號位。";
                if (IsBlue(role)) return "去本組黃球處找 DPS 接紅線。";
                return role.IsTank() ? "單獨撞本側北方藍球。" : "單獨撞本側南方藍球。";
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
                if (!YellowPopped(dps))
                {
                    Go(support, WrongColour(support) ? Vector3.Zero : Wait[support]);
                    Go(dps, WrongColour(dps) ? Vector3.Zero : elapsed < approachYellowAt ? Wait[dps] : YellowPop[dps]);
                    continue;
                }
                var slot = Array.IndexOf(InitialSlots, support);
                if (state.PoppedBlueOrbs.Contains(BlueOrbs[slot]) && elapsed >= BlueReadyAt + 1.1f)
                {
                    departed.Add(support);
                    Go(support, Slots[slot]);
                    if (IsBlue(dps) && SideCleared(slot)) Go(dps, DragonsongP4EyesScenario.BlueEye);
                }
                else Go(support, IsRed(support) ? BluePop[support] : YellowPop[dps]);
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

    private void StartDiveSwap(AiManager ai, int wave, float phaseStart)
    {
        var incoming = wave switch
        {
            0 => [PartyRole.MeleeDpsA, PartyRole.MeleeDpsB],
            1 => [PartyRole.PhysRangedDps, PartyRole.CasterDps],
            _ => state.Dived[0].OrderBy(hit => DiveSlot(hit.Position)).Select(hit => hit.Role).ToArray(),
        };
        var hits = state.Dived[wave].OrderBy(hit => DiveSlot(hit.Position)).ToArray();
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
                    $"從{(i == 0 ? " 1 號位順時針" : " 4 號位逆時針")}數，去 {slots[i] + 1} 號位接紅線。";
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

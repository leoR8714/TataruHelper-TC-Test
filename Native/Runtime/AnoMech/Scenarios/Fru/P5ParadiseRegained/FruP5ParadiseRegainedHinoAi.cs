using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.Encounter;
using static AnoMech.Scenarios.Fru.P5ParadiseRegained.FruP5ParadiseRegainedState;

using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

public sealed class FruP5ParadiseRegainedHinoAi : IFruParadiseAi
{
    public string Name => "日野 · 安置基準";
    public string Group => "日野";

    private FruP5ParadiseRegainedState state = null!;

    public void Run(FruP5ParadiseRegainedState stateParam, SimWorld world) => Run(stateParam, world, 0f, null, TowerHitAt(0));

    public void Run(FruP5ParadiseRegainedState stateParam, SimWorld world, float lineShift, Func<PartyRole?>? firstTank, float firstCleaveAt)
    {
        state = stateParam;
        var ai = new AiManager(world);
        bool encounter = firstTank != null;
        PartyRole WingSlot(PartyRole role) => firstTank?.Invoke() == PartyRole.OffTank && role.IsTank()
            ? role == PartyRole.MainTank ? PartyRole.OffTank : PartyRole.MainTank : role;
        world.Teaching.Explain(TowerShowAt(0), 2.5f, "樂園再生 · 踩塔", "以首塔為 6 點。雙奶踩首塔，近戰與遠端分踩後續兩塔。", role =>
            $"首塔在{TowerDirection()}，以首塔為 6 點，每塔兩人。" + (role switch
            {
                PartyRole.MainTank or PartyRole.OffTank => "雙坦要單獨引雙翼，暫時靠首塔等讀條。",
                PartyRole.RegenHealer or PartyRole.ShieldHealer => "雙奶踩首塔。",
                PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => "D1 D2 在第一次半場刀後再穿進去踩另一座塔。",
                _ => "D3 D4 踩第一次半場刀時位在安全區的那座塔。"
            }));
        world.Teaching.Explain(8.5f, TowerHitAt(2) - 8.5f, "樂園再生 · 雙翼與踩塔",
            "暗翼點最近的人，光翼點最遠的人。", role =>
            $"以{TowerDirection()}的首塔為 6 點。" + (state.DarkFirst ? "暗先點最近，光後點最遠。" : "光先點最遠，暗後點最近。") + (WingSlot(role) switch
            {
                PartyRole.MainTank => "站在首塔對面的 12 點引第一刀，隨後" + (state.DarkFirst ? "遠離處理光線。" : "到首領腳下處理暗線。"),
                PartyRole.OffTank => state.DarkFirst ? "偏向 8 點貼近引第一刀，換坦後引第二刀。" : "去 4 點方向遠離引光線，換坦後引第二刀。",
                PartyRole.RegenHealer or PartyRole.ShieldHealer => state.DarkFirst ? "雙奶站首塔西側安全邊，結算後去 12 點。" : "雙奶站首塔東側安全邊，結算後去 12 點。",
                PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => "第一次半場刀後再穿進去踩另一座塔。",
                _ => "去第一次半場刀時位在安全區的那座塔。"
            }));
        world.Teaching.Explain(30f + lineShift, EchoAt(3) - 29f, "極化打擊 · 直線與迴響", "兩組各四人，坦、近、遠、奶依次站前排。", role =>
            $"從{(StartsWest(role) ? "西南" : "東南")}組起步。第 {BaitOrder(role) + 1} 輪站前排吃易傷，分攤後換邊。" +
            "其他輪留在本側後排，向內躲原地迴響。");
        void MoveWithCastWindow(float opens, Func<IAiMove> positions, float deadline, bool dodgeEcho = false, bool polarizing = false)
            => ai.Move(opens, positions, jitter: 0f, arrivalTime: deadline,
                useArrivalTime: member => !dodgeEcho || member is not SimPlayer,
                castWindowEnd: member => encounter && (FruPositioning.CanTimeRecordedCast(world, member) ||
                    polarizing && FruPositioning.CanTimePartyCast(world, member)) ? deadline : null);
        MoveWithCastWindow(2f, () => ByRole(_ => Vector3.Zero), TowerShowAt(0));
        MoveWithCastWindow(TowerShowAt(0), () => ByRole(role => state.Rotate(role.IsTank() ? new(0, 0, 7) : FirstWingSpot(role))), 8.3f);
        ai.Move(10f, () => ByRole(role => role.IsTank() ? state.Rotate(FirstWingSpot(WingSlot(role))) : null), jitter: 0f, arrivalTime: firstCleaveAt, precise: true);
        ai.Move(TowerShowAt(SafeLaterTower()), () => ByRole(role => role is PartyRole.PhysRangedDps or PartyRole.CasterDps
            ? state.Rotate(FirstCleaveTowerSoak(SafeLaterTower())) : null), jitter: 0f, precise: true, arrivalTime: firstCleaveAt);
        ai.Move(SecondWingMoveAt, () => ByRole(role => state.Rotate(SecondWingSpot(WingSlot(role)))), jitter: 0f, precise: true, arrivalTime: TowerHitAt(1));
        MoveWithCastWindow(LineSetupAt(lineShift), () => ByRole(PolarizingPreposition), 30f + lineShift);
        MoveWithCastWindow(30f + lineShift, () => ByRole(role => LineSpot(role, 0, dodged: false)), LinesAimedAt(0) + lineShift, polarizing: true);
        for (var round = 0; round < 4; round++)
        {
            var r = round;
            if (r > 0) MoveWithCastWindow(LinesAt(r) - (encounter ? 1.8f : 1.4f) + lineShift,
                () => ByRole(role => LineSpot(role, r, dodged: false)), LinesAimedAt(r) + lineShift, polarizing: true);
            MoveWithCastWindow(LinesAt(r) + (encounter ? .68f : 1.2f) + lineShift,
                () => ByRole(role => LineSpot(role, r, dodged: true)), EchoAt(r) + lineShift, dodgeEcho: true, polarizing: true);
        }
    }

    private static float LinesAimedAt(int round) => LinesAt(round) - 0.1f;

    private string TowerDirection() => state.TowerPosition(0).X switch { < 0 => "西北", > 0 => "東北", _ => "正南" };

    private Vector3 FirstWingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new(0f, 0f, -8.5f),
        PartyRole.OffTank => state.DarkFirst ? new(-2.2f, 0f, 2.2f) : new(10.4f, 0f, 6f),
        PartyRole.RegenHealer => state.DarkFirst ? new(-.4f, 0f, 6.8f) : new(.8f, 0f, 6.85f),
        PartyRole.ShieldHealer => state.DarkFirst ? new(-1f, 0f, 6.85f) : new(1.5f, 0f, 6.4f),
        PartyRole.MeleeDpsA => state.DarkFirst ? new(-7f, 0f, 1.2f) : new(7f, 0f, 1.2f),
        PartyRole.MeleeDpsB => state.DarkFirst ? new(-6.6f, 0f, 3.4f) : new(5.2f, 0f, 1.6f),
        PartyRole.PhysRangedDps => state.DarkFirst ? new(-7.4f, 0f, 2.8f) : new(6.8f, 0f, .2f),
        _ => state.DarkFirst ? new(-7.2f, 0f, 2f) : new(5.6f, 0f, .6f),
    };

    private Vector3 SecondWingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new(0f, 0f, state.DarkFirst ? -10f : -1.5f),
        PartyRole.OffTank => new(state.DarkFirst ? -6.0622f : 6.0622f, 0f, 3.5f),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => new(0f, 0f, state.DarkFirst ? -1.8f : -8.3f),
        PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => TowerSoak(SafeLaterTower() == 1 ? 2 : 1),
        _ => TowerSoak(SafeLaterTower()),
    };

    private int SafeLaterTower()
    {
        var safeWest = state.DarkFirst;
        var tower1West = !state.EastSecond;
        return safeWest == tower1West ? 1 : 2;
    }

    private Vector3 TowerSoak(int tower)
    {
        var towerAt = UnrotatedTower(tower);
        if (towerAt.Z > 3f) return new(0f, 0f, 6.2f);
        return towerAt.X < 0f ? new(-5.2f, 0f, -4.7f) : new(5.2f, 0f, -4.7f);
    }

    private Vector3 FirstCleaveTowerSoak(int tower)
    {
        var towerAt = UnrotatedTower(tower);
        return towerAt.X < 0f ? new(-8.19f, 0f, -4.61f) : new(8.19f, 0f, -4.61f);
    }

    private Vector3 UnrotatedTower(int tower)
    {
        var rotated = state.TowerPosition(tower);
        var angle = state.Rotation * 2f * MathF.PI / 3f;
        var sin = MathF.Sin(angle);
        var cos = MathF.Cos(angle);
        return new(rotated.X * cos + rotated.Z * sin, 0f, rotated.Z * cos - rotated.X * sin);
    }

    private static int BaitOrder(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => 0,
        PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => 1,
        PartyRole.PhysRangedDps or PartyRole.CasterDps => 2,
        _ => 3,
    };

    private static bool StartsWest(PartyRole role) => FruPositioning.FirstLightParty(role);

    private static Vector3? PolarizingPreposition(PartyRole role)
        => BaitOrder(role) == 0 ? new Vector3(0f, 0f, -3.5f) : LineSpot(role, 0, dodged: false);

    private static Vector3? LineSpot(PartyRole role, int round, bool dodged)
    {
        var order = BaitOrder(role);
        int resolved = dodged ? round + 1 : round;
        bool crossed = order < resolved;
        var sign = StartsWest(role) != crossed ? -1f : 1f;
        if (!dodged)
        {
            var depth = order == round ? 4f : 6f;
            return new Vector3(sign * depth, 0f, depth);
        }
        var next = order == round + 1;
        return new Vector3(sign * (next ? 0.6f : 1.8f), 0f, next ? 6.2f : 8.5f);
    }

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}

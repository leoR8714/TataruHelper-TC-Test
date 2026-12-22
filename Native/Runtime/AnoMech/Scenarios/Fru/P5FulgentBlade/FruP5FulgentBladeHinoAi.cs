using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.Encounter;

namespace AnoMech.Scenarios.Fru.P5FulgentBlade;

public sealed class FruP5FulgentBladeHinoAi : IScenarioAi<FruP5FulgentBladeState>
{
    public string Name => "日野 · 安置基準";
    public string Group => "日野";

    private const float FruSimUnitsToYalms = 5f / 11.855f;

    private FruP5FulgentBladeState state = null!;

    public void Run(FruP5FulgentBladeState stateParam, SimWorld world)
    {
        state = stateParam;
        var ai = new AiManager(world);
        var pocket = state.Origin switch { { X: > 0 } => "東", { X: < 0 } => "西", { Z: > 0 } => "南", _ => "北" };
        world.Teaching.Explain(13.2f, 18.7f, "光塵之劍 · 連續直線", "八人一起躲避，隨後分成兩組。", role =>
            $"先在場中偏{pocket}集合。先躲進菱形，再往先發光的{(state.FirstGlowOnRight ? "右" : "左")}側躲。" +
            (role == PartyRole.MainTank ? "MT 留在菱形靠場中的內角，避免把首領轉歪。" : "跟著菱形與先發光的一側移動。"));
        world.Teaching.Explain(31.9f, 4f, "死亡輪迴 · 四四分攤", "首領左右各點一人。", role =>
            "Nukemaru：面向首領，左組 MT、H1、D1、D3，右組 ST、H2、D2、D4。" + (FruPositioning.FirstLightParty(role)
                ? "你在左組，靠左四人分攤。"
                : "你在右組，靠右四人分攤。"), LightPartyStack);
        ai.Move(0f, () =>
        {
            var tank = (FruP5FulgentBladeScenario.ActiveTank(world) as ISimPartyMember)?.Role;
            return ByRole(role => role == tank ? TankNorthOfBoss : null);
        });
        ai.Move(13.2f, () => ByRole(_ => Dodge(0, PartyRole.CasterDps)), jitter: 0f, arrivalTime: 17.2f);
        for (var step = 0; step < 6; step++)
        {
            var dodge = step;
            // The first group is the last to snapshot each wave. Move inside the pocket only
            // after it passes. A hardcaster may use the slack before the next group's snapshot.
            var opens = FruP5FulgentBladeState.HitAt(0, dodge) + .08f;
            ai.Move(opens, () => ByRole(role => Dodge(dodge, role)), jitter: 0f, arrivalTime: BeforeStripsRoll(dodge),
                castWindowEnd: member => FruPositioning.CanTimePartyCast(world, member)
                    ? FirstStripSnapshot(dodge + 1) : null);
        }
        ai.Move(31.9f, () => ByRole(LightPartyStack), arrivalTime: 34f);
    }

    private static float BeforeStripsRoll(int dodge) => FruP5FulgentBladeState.HitAt(0, dodge + 1) - 0.2f;

    private static float FirstStripSnapshot(int wave)
    {
        // Groups two and three open with a 6.70s bar; their first hit snapshots at bar end.
        // The later hits are instant, with each pair of incoming waves offset by 0.10s.
        if (wave == 2) return 15.6f + 6.7f;
        if (wave == 4) return 19.55f + 6.7f;
        var group = Math.Min(wave / 2, FruP5FulgentBladeState.GroupCount - 1);
        return FruP5FulgentBladeState.HitAt(group, wave - 2 * group);
    }

    private static readonly Vector3 TankNorthOfBoss = new(0f, 0f, -6f);

    private Vector3 Dodge(int step, PartyRole role)
    {
        var outward = state.Pocket.LengthSquared() > 0.01f ? Vector3.Normalize(state.Pocket) : Vector3.UnitZ;
        var right = new Vector3(-outward.Z, 0f, outward.X);
        var glow = state.FirstGlowOnRight ? 1f : -1f;
        // Into the diamond on even steps, then toward the side that glowed first. The last diamond needs no side dodge.
        var intoDiamond = step % 2 == 0 || step >= 4;
        var layout = state.Pocket;
        if (role == PartyRole.MainTank && step < 4)
            layout -= outward * 2.1f;
        else if (!intoDiamond)
            layout += right * (glow * 2.2f);
        return state.Place(Vector3.Transform(layout, Quaternion.CreateFromAxisAngle(Vector3.UnitY, state.Rotation)));
    }

    private Vector3? LightPartyStack(PartyRole role)
    {
        var outward = Vector3.Normalize(state.Origin);
        var bossLeft = new Vector3(outward.Z, 0f, -outward.X);
        var side = FruPositioning.FirstLightParty(role) ? -1f : 1f;
        return outward * (14.6f * FruSimUnitsToYalms) + bossLeft * (side * 9.6f * FruSimUnitsToYalms);
    }

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}

using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.Encounter;
using static AnoMech.Scenarios.Fru.P3UltimateRelativity.FruP3UltimateRelativityState;

namespace AnoMech.Scenarios.Fru.P3UltimateRelativity;

public sealed class FruP3UltimateRelativityHinoAi : IScenarioAi<FruP3UltimateRelativityState>
{
    public string Name => "日野 · 安置基準";
    public string Group => "日野";

    private const float S = 1f / 2.358f;

    private static readonly PartyRole[] DpsPriority = [PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps];
    private static readonly PartyRole[] SupportPriority = [PartyRole.RegenHealer, PartyRole.ShieldHealer, PartyRole.MainTank, PartyRole.OffTank];

    private FruP3UltimateRelativityState state = null!;

    public void Run(FruP3UltimateRelativityState stateParam, SimWorld world)
    {
        state = stateParam;
        var ai = new AiManager(world);
        world.Teaching.Explain(AssignAt, 15f - AssignAt, "時間壓縮 · 絕", "跡部王國改：短火上空沙漏，中火上紫線，長火上黃線。", role =>
            role == state.IceHolder ? "你有冰點名，不用出人群放火。等沙漏連線確定方向。" :
            $"你是第 {FireWave(state.Debuff(role)) + 1} 輪火，計時結束前要離開人群。先看沙漏連線。");
        const float returnToCenter = 49.1f;
        world.Teaching.Explain(15f, returnToCenter - 15f, "時間壓縮 · 沙漏", "黃線沙漏當北。短火站空沙漏，中火站紫線，長火站黃線。", role =>
        {
            int clock = Clock(role);
            int wave = FireWave(state.Debuff(role));
            string timer = wave switch { 0 => "短", 1 => "中", _ => "長" };
            string duty = role == state.IceHolder ? $"你是冰點名，按{timer}火位處理" : $"你是{timer}火，第 {wave + 1} 輪向外放火";
            var save = state.DarkEruption(role) ? "短火與坦奶中火在沙漏內側記錄分散圈" :
                state.DarkWater(role) ? "輸出中火在場中偏自己的沙漏記錄水分攤" : "長火在場中偏自己的沙漏記錄眼睛";
            return $"黃線在{FruConstants.OctantName(state.North + 4)}當北。{duty}，站{FruConstants.OctantName(clock + state.North)}。" +
                $"第 {Wave(clock) + 1} 輪貼沙漏引雷射。{save}。回返前朝外。";
        });
        world.Teaching.Explain(returnToCenter, StunAt - returnToCenter, "時間壓縮 · 回中背對",
            "第三輪雷射鎖定後回中，眩暈前朝外。", role =>
                $"回中後面向{FruConstants.OctantName(Clock(role) + state.North)}，保持朝外，等待回返。");
        // A distinct lesson retires the center waypoint during Return. A live marker here
        // would direct the four spread holders back into the party before their circles hit.
        world.Teaching.Explain(StunAt, StunEndAt - StunAt, "時間壓縮 · 回返判定",
            "回到各自記錄點後，四人分散，另四人分攤水。", role =>
                state.DarkEruption(role) ? "回到外側記錄點單獨放分散圈，炸完再集合。" :
                state.DarkWater(role) ? "回到場中記錄點，和三個眼睛點名一起分攤水。" :
                "回到場中記錄點，保持朝外，和水點名一起分攤。");
        ai.Move(1f, () => ByRole(CenterSpot), arrivalTime: AssignAt,
            useArrivalTime: member => FruPositioning.CanTimeRecordedCast(world, member),
            castWindowEnd: member => FruPositioning.CanTimeRecordedCast(world, member) ? AssignAt : null);
        ai.Move(19.2f, () => ByRole(role => FireSpot(role, 0)), arrivalTime: FireAt(0));
        MoveAfterFire(ai, 0, 23.9f, ReturnAt(earlyReturn: true));
        LeaveLaserNowOthersArriveBy(ai, 28.6f, 0, role => FireSpot(role, 1, intermediate: true), arrivalTime: 30.6f);
        ai.Move(30.6f, () => ByRole(role => FireSpot(role, 1)), jitter: 0f, arrivalTime: FireAt(1));
        MoveAfterFire(ai, 1, 34f, ReturnAt(earlyReturn: false));
        LeaveLaserNowOthersArriveBy(ai, 38.7f, 1, role => FireSpot(role, 2), arrivalTime: FireAt(2));
        MoveAfterFire(ai, 2, 45f, LaserHitAt(2, 0));
        LeaveLaserNowOthersArriveBy(ai, returnToCenter, 2, CenterSpot, arrivalTime: 51f);
        const float faceAt = 51f;
        const float turnLead = 1f;
        world.Events.Add(faceAt - turnLead, () =>
        {
            foreach (var (role, member) in world.Party.FilledSlots())
            {
                if (!world.Party.IsBotDriven(member) || !member.IsAlive()) continue;
                var outward = Direction(role);
                var rotation = MathF.Atan2(outward.X, outward.Z);
                if (member is SimPlayer player) player.PrepareAiFacing(rotation, turnLead, StunAt - faceAt + .25f);
                else member.SimulatedWalk?.AssignFacing(rotation, world.Events.Elapsed + turnLead, StunAt - faceAt + .25f);
            }
        });
        world.Events.Add(faceAt, () => FaceOutwardForShadoweye(world));
        world.Events.Add(StunAt - .15f, () =>
        {
            if (world.Party.Player is { } player && world.Party.IsBotDriven(player))
                TurnPlayerOutward(player, .4f);
        });
        world.Events.Add(StunAt, () =>
        {
            if (world.Party.Player is { } player && world.Party.IsBotDriven(player))
                TurnPlayerOutward(player, .25f);
        });
        ai.Move(StunEndAt + 0.1f, () => ByRole(role => Direction(role) * 0.5f), arrivalTime: 59.2f);
    }

    private void MoveAfterFire(AiManager ai, int wave, float setupAt, float arriveBy)
    {
        bool ReturnNow(PartyRole role) => state.HasFire(role, wave) &&
            (role.IsTank() || role is PartyRole.MeleeDpsA or PartyRole.MeleeDpsB);
        ai.Move(FireAt(wave) + .8f, () => ByRole(role => ReturnNow(role) ? BaitSpot(role, wave) : null), jitter: 0f, precise: true);
        ai.Move(setupAt, () => ByRole(role => ReturnNow(role) ? null : BaitSpot(role, wave)), jitter: 0f, precise: true, arrivalTime: arriveBy);
    }

    private void LeaveLaserNowOthersArriveBy(AiManager ai, float othersAt, int laserWave, Func<PartyRole, Vector3?> at, float arrivalTime)
    {
        // The first shot locks its direction and victims before damage is applied.
        // Give the baiter the full escape window, including the round trip for a remote seat.
        ai.Move(LaserHitAt(laserWave, 0) + .1f, () => ByRole(role => BaitedLaser(role, laserWave) ? at(role) : null), jitter: 0f, precise: true);
        ai.Move(othersAt, () => ByRole(role => BaitedLaser(role, laserWave) ? null : at(role)), jitter: 0f, precise: true, arrivalTime: arrivalTime);
    }

    private bool BaitedLaser(PartyRole role, int wave) => Wave(Clock(role)) == wave;

    private void FaceOutwardForShadoweye(SimWorld world)
    {
        foreach (var role in Enum.GetValues<PartyRole>())
            if (world.Party.Get(role) is { } member && member.IsAlive() && world.Party.IsBotDriven(member))
            {
                member.StopMoving();
                if (member is SimPlayer player) TurnPlayerOutward(player, StunAt - 51f + .25f);
                else member.Face(member.Position + Direction(role) * 100f);
            }
    }

    private void TurnPlayerOutward(SimPlayer player, float remaining)
    {
        if (!player.IsAlive() || player.MovementLocked || player.IsForcedMoving || player.ActorControl.Confused) return;
        var outward = Direction(player.Role);
        float rotation = MathF.Atan2(outward.X, outward.Z);
        player.PrepareAiFacing(rotation, 0f, remaining);
        if (player.HoldingAiFacing && MathF.Abs(MathF.IEEERemainder(player.Rotation - rotation, MathF.Tau)) > .01f)
            player.TurnTo(rotation);
    }

    // Yellow north is local clock 4. Empty hourglasses are wave 1, purple/slow are wave 2, yellow/haste are wave 0.
    // Atec: short on empty, mid on purple, long on yellow. Long DPS takes the remaining yellow.
    private int Clock(PartyRole role)
    {
        var debuff = state.Debuff(role);
        int clock = debuff switch
        {
            RelativityDebuff.ShortDps => IsWestOfPair(role, DpsPriority) ? 3 : 5,
            RelativityDebuff.ShortSupport => 0,
            RelativityDebuff.MediumSupport => 2,
            RelativityDebuff.MediumDps => 6,
            RelativityDebuff.LongSupport => IsWestOfPair(role, SupportPriority) ? 1 : 7,
            _ => 4,
        };
        int wave = Wave(clock);
        bool fits = debuff is RelativityDebuff.ShortDps or RelativityDebuff.ShortSupport ? wave == 1
            : debuff is RelativityDebuff.MediumDps or RelativityDebuff.MediumSupport ? wave == 2
            : wave == 0;
        return fits ? clock : 4;
    }

    private bool IsWestOfPair(PartyRole role, PartyRole[] priority)
        => priority.First(r => state.Debuff(r) == state.Debuff(role)) == role;

    private Vector3 Direction(PartyRole role) => state.Direction(Clock(role));
    private Vector3 At(PartyRole role, float radius) => Direction(role) * radius;

    private Vector3 Bait(PartyRole role)
    {
        var direction = Direction(role);
        var tangent = new Vector3(-direction.Z, 0f, direction.X);
        return direction * (24.2f * S) + tangent * (state.Clockwise(Clock(role)) ? -1f : 1f) * (4.1f * S);
    }

    private Vector3? FireSpot(PartyRole role, int wave, bool intermediate = false)
    {
        return At(role, state.HasFire(role, wave) ? (intermediate ? 20.5f : 32.5f) * S : 3f * S);
    }

    private Vector3? BaitSpot(PartyRole role, int wave)
    {
        if (BaitedLaser(role, wave)) return Bait(role);
        // Short fires and the tank/healer mid fire record just behind the hourglass on wave 0.
        // Long fires and the DPS mid fire record one step off center toward their hourglass.
        if (wave == 0 && state.DarkEruption(role)) return At(role, 8.6f);
        return At(role, 2.4f);
    }

    private Vector3? CenterSpot(PartyRole role) => At(role, 3f * S);

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}

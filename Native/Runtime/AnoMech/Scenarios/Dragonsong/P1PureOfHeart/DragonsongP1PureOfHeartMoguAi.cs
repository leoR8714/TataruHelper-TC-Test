using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Dragonsong.DragonsongConstants;
using static AnoMech.Scenarios.Dragonsong.P1PureOfHeart.DragonsongP1PureOfHeartState;

namespace AnoMech.Scenarios.Dragonsong.P1PureOfHeart;

public sealed class DragonsongP1PureOfHeartMoguAi(Vector3? finalGatheringSpot = null, bool tuuf = false) : IScenarioAi<DragonsongP1PureOfHeartState>
{
    public string Name => tuuf ? "TUUF" : "國服 · 莫古力";
    public string Group => tuuf ? "TUUF" : "CN";

    private static readonly Vector3[] Behind = [Charibert + Bearing(248f, 2f), Charibert + Bearing(292f, 2f)];
    private static readonly Vector3[] InFront = [Charibert + Bearing(112f, 2f), Charibert + Bearing(68f, 2f)];
    private static readonly Vector3[] Drop =
    [
        PrisonCenter + new Vector3(-6.2f, 0, -2.3f), PrisonCenter + new Vector3(6.2f, 0, -2.3f),
        Charibert + new Vector3(-4.8f, 0, .3f), Charibert + new Vector3(4.8f, 0, .3f)
    ];
    private static readonly string[] DropNames = ["人群右側", "人群左側", "沙裡貝爾背後", "沙裡貝爾正面"];
    // Chinese TUUF diagrams: party stacks on the north side of the prison, baits stand south of
    // Charibert, and puddles alternate east, west, east, west. The last tank puddle is west.
    private static readonly Vector3[] TuufBait = [Charibert + new Vector3(1.4f, 0, 2.3f), Charibert + new Vector3(-1.4f, 0, 2.3f)];
    private static readonly Vector3[] TuufEast = [Charibert + new Vector3(5.2f, 0, -0.4f), Charibert + new Vector3(6.0f, 0, 0.6f)];
    private static readonly Vector3[] TuufWest = [Charibert + new Vector3(-5.2f, 0, -0.4f), Charibert + new Vector3(-6.0f, 0, 0.6f)];
    private static readonly string[] TuufDropNames = ["沙里貝爾東側", "沙里貝爾西側", "沙里貝爾東側", "沙里貝爾西側"];
    private static readonly Vector3 TuufStack = PrisonCenter + new Vector3(0f, 0, -2.4f);

    private static Vector3[] TuufDrop(int wave) => wave % 2 == 0 ? TuufEast : TuufWest;

    private DragonsongP1PureOfHeartState state = null!;

    public void Run(DragonsongP1PureOfHeartState stateParam, SimWorld world)
    {
        state = stateParam;
        var ai = new AiManager(world);
        var fight = DragonsongFight.Of(world);
        var firstPrison = fight is { Phase: "P1.5", SourceOwnsActions: true, SourceOwnsP1Support: true };
        var waiting = tuuf ? TuufStack : firstPrison || state.Rescue && fight != null ? Charibert - Vector3.UnitZ * 3.5f : PrisonCenter;
        const float gatherBy = 8f;
        bool CanFinishSuccor(SimCharacter member) => firstPrison &&
            member is SimPartyNpc { ClassJob: 28, Casting.ActionId: 186 } &&
            world.Party.CastRemainingForNavigation(member) > 0 &&
            Vector3.Distance(DragonsongHelpers.Flat(member.Position), PrisonCenter) < PrisonRadius;
        ai.Move(PrisonAt + 1.5f, () => All(waiting), arrivalTime: gatherBy,
            useArrivalTime: CanFinishSuccor, castWindowEnd: _ => gatherBy);
        for (var wave = 0; wave < BrightwingWaves; wave++)
        {
            var w = wave;
            var at = state.WingAt(w);
            var bait = tuuf ? TuufBait : w % 2 == 0 ? Behind : InFront;
            var returnSpot = w == BrightwingWaves - 1 ? finalGatheringSpot ?? waiting : waiting;
            var dropSpots = tuuf ? TuufDrop(w) : new[] { Drop[w], Drop[w] };
            var drop = dropSpots[0];
            var dropName = tuuf ? TuufDropNames[w] : DropNames[w];
            var previousDropName = w > 0 ? (tuuf ? TuufDropNames[w - 1] : DropNames[w - 1]) : "";
            var release = world.Events.Elapsed + at;
            var (first, second) = state.BaitPairs[w];
            bool DroppingPrevious(PartyRole role) => w > 0 &&
                (role == state.BaitPairs[w - 1].Item1 || role == state.BaitPairs[w - 1].Item2) &&
                world.Party.Get(role)?.HasStatus(StatusId.Skyblind) == true;
            var until = w + 1 < BrightwingWaves ? state.WingAt(w + 1) - 3.5f : at + 5.65f;
            world.Teaching.Explain(at - 3.5f, until - at + 3.5f, $"光翼閃 · 第 {w + 1} 輪", "面向沙裡貝爾，最近的兩人分開誘導扇形，判定後疊放刻印。",
                role =>
                {
                    if (DroppingPrevious(role)) return $"在{previousDropName}疊放刻印，黃圈出現後回人群。";
                    if (role != first && role != second) return "在牢獄內集合，給誘導組讓出近身位置。";
                    if (world.Events.Elapsed < release) return tuuf ? "靠近沙里貝爾南側，兩人拉開誘導。" : $"靠近沙裡貝爾{(w % 2 == 0 ? "背後" : "正面")}，兩人拉開誘導。";
                    return $"去{dropName}疊放刻印，黃圈出現後回人群。";
                },
                role => DroppingPrevious(role) ? (tuuf ? TuufDrop(w - 1) : [Drop[w - 1], Drop[w - 1]])[role == state.BaitPairs[w - 1].Item1 ? 0 : 1] : role != first && role != second ? waiting :
                    world.Events.Elapsed >= release ? dropSpots[role == first ? 0 : 1] : bait[role == first ? 0 : 1]);
            ai.Move(at - 3.5f, () => Pair(w, bait), jitter: 0, arrivalTime: at - 1.8f, precise: true);
            ai.Move(at + .2f, () => Pair(w, dropSpots), jitter: 0, precise: true, casterArrivalTime: at + 4f);
            bool ReadyToReturn(PartyRole role) => (role == first || role == second) &&
                world.Party.Get(role)?.HasStatus(StatusId.Skyblind) == false;
            ai.Move(at + 5.65f, () => ByRole(role => ReadyToReturn(role) ? returnSpot : null), jitter: 0, precise: true);
            world.Events.Add(at + 5.65f, () =>
            {
                foreach (var role in new[] { first, second })
                {
                    if (world.Party.Get(role) is not { } member || member.FindStatus(StatusId.Skyblind) is not { } mark) continue;
                    var life = member.LifeRevision;
                    void WaitForDrop()
                    {
                        if (member.LifeRevision != life || !member.IsAlive() || !ReferenceEquals(world.Party.Get(role), member)) return;
                        if (ReferenceEquals(member.FindStatus(StatusId.Skyblind), mark))
                            world.Events.Add(Math.Clamp(mark.RemainingTime, .05f, .25f), WaitForDrop);
                        else if (ReadyToReturn(role))
                            ai.Move(0, () => AiMove.Single(role, new Vector2(returnSpot.X, returnSpot.Z)), jitter: 0, precise: true);
                    }
                    WaitForDrop();
                }
            });
        }
        if (finalGatheringSpot is { } gather)
            ai.Move(40.5f, () => ByRole(role => world.Party.Get(role)?.HasStatus(StatusId.Skyblind) == true ? null : gather),
                jitter: .1f, casterArrivalTime: 44f);
    }

    private IAiMove Pair(int wave, Vector3[] spots)
    {
        var (first, second) = state.BaitPairs[wave];
        return ByRole(role => role == first ? spots[0] : role == second ? spots[1] : null);
    }

    private static IAiMove All(Vector3 at) => ByRole(_ => at);

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}

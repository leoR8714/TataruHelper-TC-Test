using System.Collections.Generic;
using System.Linq;
using System.Numerics;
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
        lockedCatchers = null;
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
    private PartyRole[]? lockedCatchers;

    internal static readonly Vector3[] DiagramSlots =
    [
        new(10f, 0f, 0f),
        new(7.071f, 0f, 7.071f),
        new(-7.071f, 0f, 7.071f),
        new(-10f, 0f, 0f),
    ];

    private protected override PartyRole CatcherOf(PartyRole soaker, CrystallizeTimeAssignment source)
    {
        if (AttackOf(soaker) is not { } sign) return base.CatcherOf(soaker, source);
        var index = sign - Sign.Attack1;
        if (index is < 0 or > 3) return base.CatcherOf(soaker, source);
        if (lockedCatchers == null && state.DragonPuddles.Count == 4)
            lockedCatchers = AssignCatchers(state.DragonPuddles);
        return lockedCatchers is { } locked ? locked[index] : base.CatcherOf(soaker, source);
    }

    internal static PartyRole[] AssignCatchers(IReadOnlyDictionary<PartyRole, Vector3> puddles)
    {
        var entries = puddles.ToArray();
        var best = new PartyRole[4];
        var bestCost = float.PositiveInfinity;
        foreach (var order in Permutations(entries.Length))
        {
            var cost = 0f;
            for (var slot = 0; slot < 4; slot++)
                cost += Vector3.DistanceSquared(entries[order[slot]].Value, DiagramSlots[slot]);
            if (cost >= bestCost) continue;
            bestCost = cost;
            for (var slot = 0; slot < 4; slot++)
                best[slot] = entries[order[slot]].Key;
        }
        return best;
    }

    private static IEnumerable<int[]> Permutations(int count)
    {
        var order = Enumerable.Range(0, count).ToArray();
        return Permute(order, 0);

        static IEnumerable<int[]> Permute(int[] order, int start)
        {
            if (start == order.Length)
            {
                yield return (int[])order.Clone();
                yield break;
            }
            for (var i = start; i < order.Length; i++)
            {
                (order[start], order[i]) = (order[i], order[start]);
                foreach (var next in Permute(order, start + 1)) yield return next;
                (order[start], order[i]) = (order[i], order[start]);
            }
        }
    }

    public override void Tick(FruP4CrystallizeTimeState stateParam, SimWorld worldParam, float delta)
    {
        base.Tick(stateParam, worldParam, delta);
        DriveBlueSoaks();
        GuidePlayerSoak();
    }

    private protected override void ChasePuddles() => DriveBlueSoaks();

    private void DriveBlueSoaks()
    {
        if (world.Events.Elapsed >= 41.1f) return;
        foreach (var (role, source) in puddleTargets)
        {
            if (AttackOf(role) is Sign.Attack2 or Sign.Attack3) continue;
            if (world.Party.Get(role) is not { } bot || !bot.IsAlive() || !world.Party.IsBotDriven(bot)) continue;
            if (state.DragonPuddles.TryGetValue(CatcherOf(role, source), out var puddle))
                bot.MoveTo(puddle, 6f);
        }
        if (world.Events.Elapsed < 33.6f) return;
        foreach (var role in System.Enum.GetValues<PartyRole>())
        {
            if (AttackOf(role) is not (Sign.Attack2 or Sign.Attack3)) continue;
            if (world.Party.Get(role) is not { } bot || !bot.IsAlive() || !bot.HasStatus(StatusId.Wyrmfang)) continue;
            if (!world.Party.IsBotDriven(bot)) continue;
            if (AssignedPuddle(role) is not { } puddle) continue;
            var step = SafeSoakStep(bot.Position, puddle, world.Events.Elapsed);
            if (Vector3.DistanceSquared(step, puddle) < 0.01f) bot.MovePreciselyTo(puddle, 6f);
            else bot.MoveTo(step, 6f);
        }
        KeepOthersOffOpenPuddles();
        LeaveCleansedBlues();
    }

    private void KeepOthersOffOpenPuddles()
    {
        if (world.Events.Elapsed >= 40.3f || lockedCatchers is not { } locked) return;
        foreach (var puddle in state.DragonPuddles.Values)
        {
            PartyRole? owner = null;
            for (var slot = 0; slot < 4; slot++)
                if (state.DragonPuddles.TryGetValue(locked[slot], out var spot) && Vector3.DistanceSquared(spot, puddle) < 0.01f)
                    owner = System.Enum.GetValues<PartyRole>().FirstOrDefault(role => AttackOf(role) == Sign.Attack1 + slot);
            foreach (var role in System.Enum.GetValues<PartyRole>())
            {
                if (role == owner) continue;
                if (world.Party.Get(role) is not { } member || !member.IsAlive() || !world.Party.IsBotDriven(member)) continue;
                if (member.HasStatus(StatusId.Wyrmfang)) continue;
                var offset = member.Position - puddle;
                offset.Y = 0f;
                if (offset.LengthSquared() > 2.4f * 2.4f) continue;
                Vector3? dest = null;
                var best = float.PositiveInfinity;
                foreach (var candidate in StagePoints(puddle))
                {
                    if (Vector3.DistanceSquared(candidate, puddle) < 2.8f * 2.8f) continue;
                    if (!PathSurvives(member.Position, candidate, world.Events.Elapsed)) continue;
                    if (!StandSurvives(candidate, world.Events.Elapsed, 1.2f)) continue;
                    var score = Vector3.DistanceSquared(member.Position, candidate);
                    if (score >= best) continue;
                    best = score;
                    dest = candidate;
                }
                if (dest is { } safe) member.MoveTo(safe, 6f);
            }
        }
    }

    private void LeaveCleansedBlues()
    {
        if (world.Events.Elapsed is < 38.52f or >= 40.7f) return;
        foreach (var role in System.Enum.GetValues<PartyRole>())
        {
            if (AttackOf(role) is null) continue;
            if (world.Party.Get(role) is not { } bot || !bot.IsAlive() || !world.Party.IsBotDriven(bot)) continue;
            if (bot.HasStatus(StatusId.Wyrmfang)) continue;
            if (StandSurvives(bot.Position, world.Events.Elapsed, 40.63f - world.Events.Elapsed)) continue;
            if (ExitPocket(bot.Position) is not { } exit) continue;
            if (PathTouchesOpenPuddle(bot.Position, exit)) continue;
            if (!PathSurvives(bot.Position, exit, world.Events.Elapsed)) continue;
            bot.MoveTo(exit, 6f);
        }
    }

    private Vector3? ExitPocket(Vector3 from)
    {
        var horizon = System.Math.Max(0.35f, 40.63f - world.Events.Elapsed);
        if (StandSurvives(from, world.Events.Elapsed, horizon) && !NearOpenPuddle(from)) return from;
        Vector3? best = null;
        var bestDistance = float.PositiveInfinity;
        foreach (var z in new[] { -11.8f, 11.8f })
        {
            var spot = new Vector3(System.Math.Clamp(from.X, -14f, 14f), 0f, z);
            foreach (var puddle in state.DragonPuddles.Values)
            {
                if (Vector3.DistanceSquared(spot, puddle) >= 2.2f * 2.2f) continue;
                spot.X = System.Math.Clamp(spot.X + (spot.X >= 0f ? 2.5f : -2.5f), -14f, 14f);
            }
            if (!StandSurvives(spot, world.Events.Elapsed, horizon)) continue;
            var distance = Vector3.DistanceSquared(from, spot);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = spot;
        }
        return best;
    }

    private bool NearOpenPuddle(Vector3 position)
    {
        foreach (var puddle in state.DragonPuddles.Values)
            if (Vector3.DistanceSquared(position, puddle) < 1.4f * 1.4f) return true;
        return false;
    }

    private bool PathTouchesOpenPuddle(Vector3 from, Vector3 to)
    {
        foreach (var puddle in state.DragonPuddles.Values)
        {
            var span = to - from;
            span.Y = 0f;
            var length = span.LengthSquared();
            var t = length < 0.0001f ? 0f : System.Math.Clamp(Vector3.Dot(puddle - from, span) / length, 0f, 1f);
            var closest = from + span * t;
            if (Vector3.DistanceSquared(closest, puddle) < 1.25f * 1.25f) return true;
        }
        return false;
    }

    private void GuidePlayerSoak()
    {
        if (!world.Teaching.Enabled || world.Events.Elapsed is < 33.6f or >= 41.1f) return;
        var role = world.Party.PlayerRole;
        if (AttackOf(role) is not (Sign.Attack2 or Sign.Attack3)) return;
        if (world.Party.Get(role) is not { } player || !player.HasStatus(StatusId.Wyrmfang)) return;
        if (AssignedPuddle(role) is not { } puddle) return;
        world.Teaching.Point(role, SafeSoakStep(player.Position, puddle, world.Events.Elapsed));
    }

    private Vector3? AssignedPuddle(PartyRole role)
    {
        if (AttackOf(role) is not { } sign) return null;
        if (lockedCatchers == null && state.DragonPuddles.Count == 4)
            lockedCatchers = AssignCatchers(state.DragonPuddles);
        if (lockedCatchers is not { } locked) return null;
        return state.DragonPuddles.TryGetValue(locked[sign - Sign.Attack1], out var puddle) ? puddle : null;
    }

    private Vector3 SafeSoakStep(Vector3 from, Vector3 puddle, float now)
    {
        if (PathSurvives(from, puddle, now) && StandSurvives(puddle, now + Vector3.Distance(from, puddle) / 6f, 0.45f))
            return puddle;
        var beside = BesidePuddle(puddle);
        if (Vector3.DistanceSquared(from, beside) > 0.36f && PathSurvives(from, beside, now) && StandSurvives(beside, now, 0.8f))
            return beside;
        var best = from;
        var bestScore = float.PositiveInfinity;
        foreach (var hold in StagePoints(puddle))
        {
            if (!PathSurvives(from, hold, now) || !StandSurvives(hold, now, 0.8f)) continue;
            var score = Vector3.DistanceSquared(hold, puddle) + 0.15f * Vector3.DistanceSquared(from, hold);
            if (score >= bestScore) continue;
            bestScore = score;
            best = hold;
        }
        if (bestScore < float.PositiveInfinity) return best;
        foreach (var flee in StagePoints(from))
        {
            if (!StandSurvives(flee, now + Vector3.Distance(from, flee) / 6f, 0.4f)) continue;
            if (!PathSurvives(from, flee, now)) continue;
            var score = Vector3.DistanceSquared(from, flee);
            if (score >= bestScore) continue;
            bestScore = score;
            best = flee;
        }
        return best;
    }

    private static Vector3 BesidePuddle(Vector3 puddle)
    {
        var outward = new Vector3(puddle.X, 0f, puddle.Z);
        if (outward.LengthSquared() < 0.01f) return puddle;
        outward = Vector3.Normalize(outward);
        var beside = puddle + outward * 3.2f;
        beside.X = System.Math.Clamp(beside.X, -16f, 16f);
        beside.Z = System.Math.Clamp(beside.Z, -16f, 16f);
        return beside;
    }

    private static IEnumerable<Vector3> StagePoints(Vector3 anchor)
    {
        for (var radius = 3f; radius <= 9f; radius += 2f)
        for (var i = 0; i < 12; i++)
        {
            var angle = i * System.MathF.PI / 6f;
            var point = new Vector3(anchor.X + radius * System.MathF.Sin(angle), 0f, anchor.Z + radius * System.MathF.Cos(angle));
            if (System.MathF.Abs(point.X) <= 16f && System.MathF.Abs(point.Z) <= 16f) yield return point;
        }
    }

    private bool PathSurvives(Vector3 from, Vector3 to, float now)
    {
        var distance = Vector3.Distance(from, to);
        var travel = distance / 6f;
        var steps = System.Math.Max(1, (int)System.MathF.Ceiling(travel / 0.05f));
        for (var i = 0; i <= steps; i++)
        {
            var t = now + travel * i / steps;
            var position = Vector3.Lerp(from, to, steps == 0 ? 1f : (float)i / steps);
            if (HitsSnapshot(position, t)) return false;
        }
        return StandSurvives(to, now + travel, 0.35f);
    }

    private bool StandSurvives(Vector3 position, float now, float horizon)
    {
        for (var t = now; t <= now + horizon; t += 0.05f)
            if (HitsSnapshot(position, t)) return false;
        return true;
    }

    private bool HitsSnapshot(Vector3 position, float time)
    {
        for (var step = 0; step < 4; step++)
        {
            if (NearResolve(time, step == 0 ? 32.03f : 34.15f + 2f * (step - 1)) && InStrip(position, false, step)) return true;
            if (NearResolve(time, step == 0 ? 38.43f : 40.55f + 2f * (step - 1)) && InStrip(position, true, step)) return true;
        }
        return false;
    }

    private static bool NearResolve(float time, float resolve) => time >= resolve - 0.08f && time <= resolve + 0.08f;

    private bool InStrip(Vector3 position, bool second, int step)
    {
        var origin = state.WaveOrigin(second, step);
        var direction = state.WaveDirection(second);
        var local = position - origin;
        var forward = local.X * direction.X + local.Z * direction.Z;
        var side = local.X * direction.Z - local.Z * direction.X;
        return forward >= -0.6f && forward <= 10.6f && System.MathF.Abs(side) <= 20.6f;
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

    private Sign? AttackOf(PartyRole role)
    {
        if (world.Party.Get(role) is { } member)
        {
            for (var sign = Sign.Attack1; sign <= Sign.Attack4; sign++)
                if (world.Party.HasMark(sign, member)) return sign;
        }
        return state.Debuff(role) switch
        {
            CrystallizeDebuff.BlueDarkness => Sign.Attack1,
            CrystallizeDebuff.BlueIce => Sign.Attack2,
            CrystallizeDebuff.BlueWater => Sign.Attack3,
            CrystallizeDebuff.BlueEruption => Sign.Attack4,
            _ => null,
        };
    }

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

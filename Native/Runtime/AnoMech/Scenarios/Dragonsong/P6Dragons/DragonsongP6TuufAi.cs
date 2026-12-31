using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Dragonsong.P6Dragons.DragonsongP6State;

namespace AnoMech.Scenarios.Dragonsong.P6Dragons;

// CN party-finder Mogu (莫古力) P6 (frames P6 01m52s-25m22s) on the logged spots:
// - Wyrmsbreath I: anchors D1 inside C, H1 and H2 to either side near the south edge, each joined by the D2/D3/D4 of the other
//   colour ("每组一冰一火"); tanks share the orbs in the middle, or the solo buster tank goes north-east
//   (north-west) while the other takes the cone in the middle;
// - Mortal Vow: poisoned DPS → MT → ST → D1/D2 → D2/D1, each pair meeting alone ("传毒顺序");
// - Akh Afah: H1's group north, H2's south; Hallowed Wings: the safe quarter, tanks near/far (BossMod);
// - Wroth Flames: Mogu 14:07–17:12. Run out to the corner, turn after the first cross and return
//   to the centre. Spreads take the left and pairs the right as seen on the way in.
// - Wyrmsbreath II: fixed points, MT north-west and ST south-east unless both mouths glow. For the double Cauterize each tank
//   leads a lane, the burnt (Boiling) behind Hraesvelgr, the frozen behind Nidhogg; Touchdown on the
//   north edge.
public sealed class DragonsongP6TuufAi(float offset) : IScenarioAi<DragonsongP6State>
{
    public string Name => "TUUF";
    public string Group => "TUUF";

    private DragonsongP6State state = null!;
    private AiManager ai = null!;
    private SimWorld world = null!;
    private bool interludeGathered;
    private float nextApproach;
    private float[] handoffs = [];

    private static readonly PartyRole[] All = Enum.GetValues<PartyRole>();
    private static readonly string[] SeatNames = ["MT", "ST", "H1", "H2", "D1", "D2", "D3", "D4"];

    public void Run(DragonsongP6State stateParam, SimWorld world)
    {
        state = stateParam;
        this.world = world;
        ai = new AiManager(world);
        interludeGathered = false;
        nextApproach = 0;
        handoffs = [.. PassAt];
        if (state.Vows.CarriedPassAt is { } due)
        {
            var first = PassAt.Count(at => at <= offset);
            for (var i = first; i < handoffs.Length; ++i)
                handoffs[i] = due + (i - first) * VowSeconds;
        }
        if (offset < 62f) PlanWyrmsbreath();
        else if (offset < 107f) PlanWrothFlames();
        else PlanTouchdown();
    }

    public void Tick(DragonsongP6State state, SimWorld world, float delta)
    {
        if (SourceMeleeUptime && world.Events.Elapsed >= nextApproach && DragonsongFight.Of(world)?.LogTime(world) is { } now &&
            (now < Tethers1At || now > AkhAfah1At + .3f && now < Wings1CastAt ||
             now > AkhAfah2At + .3f && now < Wings2CastAt || now > handoffs[3] + .5f && now < HraesvelgrFallsAt))
        {
            nextApproach = world.Events.Elapsed + .2f;
            foreach (var member in world.Party.ActiveMembers())
                if (MeleeApproach.CloseRange(member) && !member.NeedsCastTravel &&
                    DragonsongPartyCombat.Target(world, member) is { } dragon)
                    MeleeApproach.Recover(world, member, dragon);
        }
        if (interludeGathered || offset < 107f || DragonsongFight.Of(world)?.Progression is not { Defeated: true }) return;
        interludeGathered = true;
        ai.Move(0, () => ByRole(role => new Vector3(((int)role - 3.5f) * 1.2f, 0, 9f)));
    }

    private void Move(float p6Time, Func<PartyRole, Vector3?> at, float? arrival = null, bool sprint = false, float jitter = 0.3f, bool precise = false)
        => ai.Move(MathF.Max(0f, p6Time - offset), () => ByRole(at), jitter: jitter,
            arrivalTime: arrival is { } a ? a - offset : null, sprint: sprint, precise: precise);

    // Straight out from `centre` to `r` from wherever the player stands, so nobody walks through it.
    private Vector3 AwayFrom(PartyRole role, Vector3 centre, float r)
    {
        var at = world.Party.Get(role) is { } m ? DragonsongHelpers.Flat(m.Position) : centre;
        var away = at - centre;
        var to = away.Length() < 1f ? Ring(role, centre, r) : centre + Vector3.Normalize(away) * MathF.Max(r, away.Length());
        return new Vector3(Math.Clamp(to.X, -20f, 20f), 0, Math.Clamp(to.Z, -20f, 20f));
    }

    // Everyone on a ring around a point, by role.
    private static Vector3 Ring(PartyRole role, Vector3 centre, float r) => centre + DragonsongConstants.Bearing((int)role * 45f, r);

    private bool StagesSecondBreath(PartyRole role) => SourceMeleeUptime &&
        world.Party.SwapJobSeat(role) is PartyRole.MeleeDpsA or PartyRole.MeleeDpsB && world.Party.Get(role) is SimPlayer player && world.Party.IsBotDriven(player);

    private Vector3 VowFlank(PartyRole role, Vector3 meet, float radius)
    {
        var flat = DragonsongHelpers.Flat(world.Party.Get(role)!.Position) - meet;
        return flat.LengthSquared() < 1f ? Ring(role, meet, radius) : meet + Vector3.Normalize(flat) * radius;
    }

    private Vector3 FirstVowFlank(PartyRole role)
    {
        // After the first plume, regroup off the handoff axis. Staying at
        // x=20 can put even the ranged jobs out of reach of the returning dragon.
        var dragons = world.Children.OfType<SimEnemy>().Where(e => e.IsActive && e.IsAlive());
        var dark = dragons.FirstOrDefault(e => e.BNpcBaseId == DragonsongConstants.BNpcBaseId.NidhoggP6);
        var light = dragons.FirstOrDefault(e => e.BNpcBaseId == DragonsongConstants.BNpcBaseId.HraesvelgrP6);
        var east = dark == null || light == null || DragonsongPartyCombat.BuildLightLead(dark, light);
        var side = MathF.Sign(Wings1Spot(role).Z);
        return new Vector3(east ? 4 : -4, 0, side * 10f);
    }

    private void TeachVow(int pass, Vector3 meet, float at)
    {
        var holder = state.VowChain[pass];
        var next = state.VowChain[pass + 1];
        var pair = $"{SeatNames[(int)holder]} → {SeatNames[(int)next]}";
        var place = pass == 3 ? "A 點場邊" : "場中";
        world.Teaching.Explain(at - offset, handoffs[pass] - at, $"第 {pass + 1} 次傳毒 · {pair}",
            "只留交接兩人，其他人遠離持毒者 5 米以上。",
            role => role == holder ? $"你帶毒，在{place}傳給 {SeatNames[(int)next]}。" :
                role == next ? $"去{place}接 {SeatNames[(int)holder]} 的毒。" : $"讓出{place}，等 {pair} 交接完再靠近。",
            role => role == holder || role == next ? meet : null);
    }

    private void VowPass(int pass, Vector3 meet, float? clearAt = null, float? pairAt = null)
    {
        var holder = state.VowChain[pass];
        var next = state.VowChain[pass + 1];
        var due = handoffs[pass];
        // From the far edge of Hot Tail the off-tank has up to 26y to run.
        // Open the movement window just after the bait snapshots, allowing a
        // full return at normal speed even if Sprint is still on cooldown.
        var open = MathF.Max(pass == 2 ? Wings2At + .35f : Wings1At + .35f, due - 7f);
        TeachVow(pass, meet, pairAt ?? open);
        Move(clearAt ?? open, role => role == holder || role == next ? null :
            pass == 0 && SourceMeleeUptime ? FirstVowFlank(role) :
            pass == 1 && SourceMeleeUptime ? VowFlank(role, meet, 7f) :
            pass == 2 && StagesSecondBreath(role) ? VowFlank(role, meet, 10f) : AwayFrom(role, meet, 10f),
            sprint: pass != 0 || !SourceMeleeUptime);
        Move(pairAt ?? open, role => role == holder || role == next ? meet : null,
            arrival: pairAt is null ? due - 0.8f : null, jitter: 0, precise: true);
    }

    // -- Block A --

    private bool SourceMeleeUptime => DragonsongFight.Of(world) is { SourceOwnsActions: true, SourceOwnsP6Healing: true };

    internal static Vector3 WyrmsbreathHoldingSpot(PartyRole role, bool sourceMeleeUptime) => role switch
    {
        PartyRole.MainTank => new Vector3(-11.5f, 0, -12.3f),
        PartyRole.OffTank => new Vector3(13.1f, 0, -12.9f),
        PartyRole.CasterDps or PartyRole.PhysRangedDps => new Vector3(0, 0, 7.6f),
        PartyRole.RegenHealer or PartyRole.MeleeDpsA => new Vector3(-6.8f, 0, 18.2f),
        _ => new Vector3(6.8f, 0, 18.2f),
    };

    internal static Vector3 MortalVowSpreadSpot(PartyRole role, bool sourceMeleeUptime)
        => DragonsongConstants.Bearing((int)role * 45f + (sourceMeleeUptime ? 22.5f : 0f), 8f);

    internal static Vector3 AkhAfahSpot(PartyRole role, bool selected, PartyRole? jobSeat = null, bool second = false)
    {
        var north = role is PartyRole.MainTank or PartyRole.RegenHealer or PartyRole.MeleeDpsA or PartyRole.PhysRangedDps;
        // Both dragons stay at home during the second stack. Their 19y hitboxes sit 44y apart.
        // Stack on the centreline so the current HP target remains in melee reach on either side.
        if (selected && second) return new Vector3(0, 0, north ? -2.8f : 2.8f);
        var centre = new Vector3(0, 0, north ? -5 : 5);
        // Nidhogg leaves after the first stack. The eastern edge of each healer's circle still reaches Hraesvelgr.
        return selected && (jobSeat ?? role) is PartyRole.MainTank or PartyRole.OffTank or PartyRole.MeleeDpsA or PartyRole.MeleeDpsB
            ? centre + new Vector3(2, 0, 0) : Ring(role, centre, 1f);
    }

    private void PlanWyrmsbreath()
    {
        world.Teaching.Explain(Breaths1At + .3f - offset, VowApplyAt - Breaths1At - .3f,
            "雙龍 · 首毒", "隨機點名一位 DPS。", _ => "八人分散，避開首毒目標 5 米範圍。");
        world.Teaching.Explain(VowApplyAt - offset, 4f, $"首毒 · {SeatNames[(int)state.VowFirst]}",
            "首毒 DPS → MT → ST → D1/D2 → D3。", role => role == state.VowFirst ? "你帶首毒，第一次遠近死刑後到場中傳給 MT。" : "留意持毒者，交接時避開傳毒範圍。");
        world.Teaching.Explain(Tethers1At - offset, Breaths1At - Tethers1At, "雙龍 · 第一次冰火線",
            "中央 D3/D4，左下 H1/D1，右下 H2/D2。H1、H2、D4 不動；同色時由 D1、D2、D3 換位。",
            role => role.IsTank() ? BreathTankHint(role, state.Glow1) :
                $"和 {SeatNames[(int)FirstBreathPartner(role, state.Tethers1)]} 重合，一冰一火抵消。", role => Wyrmsbreath1Spot(role));
        Move(0f, role => WyrmsbreathHoldingSpot(role, SourceMeleeUptime));
        ai.Move(MathF.Max(0f, Tethers1At + .2f - offset), () => ByRole(role => Wyrmsbreath1Spot(role)),
            arrivalTime: Breaths1At - 2f - offset, jitter: 0, precise: true,
            useArrivalTime: member => !(SourceMeleeUptime && member is SimPlayer));
        ai.Move(MathF.Max(0f, Breaths1At + 0.3f - offset),
            () => ByRole(role => MortalVowSpreadSpot(role, SourceMeleeUptime)),
            arrivalTime: VowApplyAt - 0.8f - offset, useArrivalTime: _ => !SourceMeleeUptime);
        bool EarlyScholar(PartyRole role) => SourceMeleeUptime && role == PartyRole.ShieldHealer &&
            world.Party.Get(role) is SimPartyNpc { ClassJob: 28 } scholar && world.Party.IsBotDriven(scholar);
        Move(VowApplyAt + .7f, role => EarlyScholar(role) ? AkhAfahSpot(role, true, world.Party.SwapJobSeat(role)) : null);
        Move(AkhAfah1CastAt + .2f, role => EarlyScholar(role) ? null : AkhAfahSpot(role, SourceMeleeUptime, world.Party.SwapJobSeat(role)), arrival: AkhAfah1At - 2f);
        var firstWingsImpact = world.Events.Elapsed + Wings1At - offset;
        ExplainPlumes(Wings1CastAt, Wings1At, state.Wings1Far, Wings1Spot);
        ai.Move(MathF.Max(0, Wings1CastAt + .2f - offset), () => ByRole(role => Wings1Spot(role)),
            arrivalTime: Wings1At - 1.5f - offset, useArrivalTime: member =>
                !SourceMeleeUptime || member is not SimPlayer || !world.Party.IsBotDriven(member) ||
                !CanWalkToFirstWings(member.Position, Wings1Spot(world.Party.PlayerRole), firstWingsImpact - world.Events.Elapsed));
        VowPass(0, Vector3.Zero);
    }

    internal static bool CanWalkToFirstWings(Vector3 position, Vector3 target, float untilHit) =>
        Vector3.Distance(DragonsongHelpers.Flat(position), target) + .3f <= AiManager.SteeredRunSpeed * (untilHit - .9f);

    internal static bool JumpDisplacesMechanic(uint action, float clock, Vector3 position, Vector3 dragon, float radius)
    {
        // Even inside a dragon's hitbox the dive animation briefly stops native steering.
        // Keep steering through the return turn, independently of ground effect timing.
        if (action is 96 or 7506 or 16478 or 16480 && clock >= AkhMornAt[0] - 1.5f &&
            clock <= AkhMornAt[^1] + 1.4f) return true;
        if (action is not (96 or 7506 or 16480 or 36951)) return false;
        // Actual client gap closers stop at the target's hitbox. An accepted dive after
        // the steering destination was reached will leave the seat at that new position.
        var delta = position - dragon;
        delta.Y = 0;
        if (delta.Length() <= radius + .25f) return false;
        bool Holds(float start, float snapshot) => clock >= start && clock <= snapshot + .2f;
        return Holds(Tethers1At, Breaths1At) || Holds(VowApplyAt - 6f, VowApplyAt) ||
            Holds(AkhAfah1CastAt, AkhAfah1At) || Holds(Wings1CastAt, Wings1At) ||
            Holds(AkhMornCastAt, FlamesResolveAt) || Holds(PassAt[1] + .4f, AkhAfah2At) ||
            Holds(Wings2CastAt, Wings2At) || Holds(PassAt[2] - 7f, Breaths2At) ||
            Holds(LanesMoveAt, TouchdownAoeAt) || PassAt.Any(at => Holds(at - 4f, at));
    }

    private Vector3 Wyrmsbreath1Spot(PartyRole role)
    {
        if (role is PartyRole.MainTank or PartyRole.OffTank) return TankSpot(role, state.Glow1);
        return FirstBreathTetherSpot(role, state.Tethers1);
    }

    private static string BreathTankHint(PartyRole role, DragonGlow glow) => glow == DragonGlow.Both
        ? "雙龍發光，雙坦在場中重合分攤。"
        : (role == PartyRole.MainTank) == (glow == DragonGlow.Nidhogg)
            ? "留在北側接發光龍的吐息。" : "留在北側單吃死刑，遠離隊友。";

    // Mogu 03:46–04:37. There are three of each colour. Either all home
    // pairs cancel or exactly two pairs need to exchange their flex players.
    // TUUF: D3 D4 centre, H1 D1 south-west, H2 D2 south-east. H1 H2 D4 stay; D1 D2 D3 swap.
    private static readonly (PartyRole Anchor, PartyRole Flex, Vector3 Spot)[] FirstPairs =
    [
        (PartyRole.CasterDps, PartyRole.PhysRangedDps, new(0, 0, 7.6f)),
        (PartyRole.RegenHealer, PartyRole.MeleeDpsA, new(-6.8f, 0, 18.2f)),
        (PartyRole.ShieldHealer, PartyRole.MeleeDpsB, new(6.8f, 0, 18.2f)),
    ];

    private static PartyRole FirstBreathPartner(PartyRole role, IReadOnlyDictionary<PartyRole, bool> tethers)
    {
        var home = FirstPairs.Single(pair => pair.Anchor == role || pair.Flex == role);
        if (tethers[home.Anchor] != tethers[home.Flex]) return role == home.Anchor ? home.Flex : home.Anchor;
        var other = FirstPairs.Single(pair => pair.Anchor != home.Anchor && tethers[pair.Anchor] == tethers[pair.Flex]);
        return role == home.Anchor ? other.Flex : other.Anchor;
    }

    internal static Vector3 FirstBreathTetherSpot(PartyRole role, IReadOnlyDictionary<PartyRole, bool> tethers)
    {
        var partner = FirstBreathPartner(role, tethers);
        var anchor = FirstPairs.Any(pair => pair.Anchor == role) ? role : partner;
        return FirstPairs.Single(pair => pair.Anchor == anchor).Spot;
    }

    // Guide image: both glowing, tanks stack just north of centre. One glowing, MT stays north-west
    // and ST north-east, matching the solo-buster example. Both corners stay outside the south pairs.
    private static Vector3 TankSpot(PartyRole role, DragonGlow glow)
    {
        if (glow == DragonGlow.Both) return new Vector3(role == PartyRole.MainTank ? -0.5f : 0.5f, 0, -3.2f);
        return role == PartyRole.MainTank ? new Vector3(-11.5f, 0, -12.3f) : new Vector3(13.1f, 0, -12.9f);
    }

    private void ExplainPlumes(float cast, float hit, bool far, Func<PartyRole, Vector3> spot) =>
        world.Teaching.Explain(cast - offset, hit - cast, "雙龍 · 遠近死刑",
            far ? "聖龍抬頭，雙坦引導最遠兩人。" : "聖龍低頭，雙坦引導最近兩人。",
            role => role switch
            {
                PartyRole.MainTank => "靠場外側引導，和 ST 拉開。",
                PartyRole.OffTank => "靠場中引導，和 MT 拉開。",
                _ => far ? "人群靠近聖龍。" : "人群遠離聖龍。",
            }, role => spot(role));

    private Vector3 Wings1Spot(PartyRole role) => Wings1Spot(role, state.CauterizeLane, state.Wings1Left, state.Wings1Far);

    internal static Vector3 Wings1Spot(PartyRole role, int lane, bool left, bool far)
    {
        var x = -11f * lane + (role.IsTank() == far ? -9f : 9f);
        var depth = role switch { PartyRole.MainTank => 20f, PartyRole.OffTank => 2f, _ => 11f };
        return new Vector3(x, 0, MathF.CopySign(depth, -DragonsongP6ScenarioBase.WingsZ(left)));
    }

    // -- Block B: Wroth Flames --

    private void PlanWrothFlames()
    {
        world.Teaching.Explain(FlamesAt - offset, FlamesResolveAt - FlamesAt, "邪念之炎", "分散、雙人分攤或無標記。", role => state.Spreading.Contains(role)
            ? "你有分散標記。跟隊躲完火球，再去獨立標點。" : state.Entangled.Contains(role) ? "你帶雙人分攤，等無標記搭檔集合。" : "你無標記，與分配的雙人分攤搭檔集合。");
        var leadThird = SourceMeleeUptime && world.Party.PlayerRole != state.AkhMornTarget;
        PartyRole? local = SourceMeleeUptime ? world.Party.PlayerRole : null;
        var plan = PlanAkhMorn(state, local, leadThird);
        var stack = plan.Path;
        world.Teaching.Explain(OrbBirthAt[1] - offset, AkhMornAt[0] - OrbBirthAt[1], "十字火 · 起跑點",
            "避開白龍俯衝和二火所在的半場。", _ => "白龍衝中選黑龍側。到安全象限集合，不要貼牆，等第一噴再起跑。", _ => stack[0]);
        world.Teaching.Explain(AkhMornAt[0] - offset, AkhMornAt[3] - AkhMornAt[0], "十字火 · 死亡輪迴",
            "八人一起跑，連續分攤四次。", _ => "先沿東西直線走到場中軸線，第一個十字火判定後穿入，第四噴後轉彎回場中。");
        world.Teaching.Explain(Tail1CastAt - offset, FlamesResolveAt - Tail1CastAt, "十字火 · 分散分攤",
            state.Tail1 ? "辣尾，去對側外道。" : "辣翅，留在中間安全帶。",
            role => state.Spreading.Contains(role) ? "分散靠近尼德霍格，由左到右依攻擊標記站開。" :
                state.Entangled.Contains(role) ? $"分攤靠近赫拉斯瓦爾格，與 {SeatNames[(int)All.Single(r => r != role && plan.Flames[r] == plan.Flames[role])]} 重合。" :
                $"無標記，靠近赫拉斯瓦爾格與 {SeatNames[(int)All.Single(r => r != role && plan.Flames[r] == plan.Flames[role])]} 重合。");
        DragonsongFight.Of(world)?.BindP6SupportPath(world, stack.Take(4).ToArray());
        Move(62f, role => Ring(role, Vector3.Zero, 2f));
        var localRole = world.Party.PlayerRole;
        bool LocalLead(PartyRole role) => SourceMeleeUptime && role == localRole;
        // The approach has over five seconds. Save the local ten-second Sprint for the four pool exits.
        var firstApproach = leadThird ? FirstStackExitSide(stack[0], stack[1]) : stack[0];
        Move(OrbBirthAt[1] + .1f, role => LocalLead(role) ? firstApproach : null, jitter: 0, precise: true);
        Move(OrbBirthAt[1] + .1f, role => LocalLead(role) ? null : stack[0], jitter: 0, precise: true);
        if (local == state.AkhMornTarget)
            world.Events.Add(AkhMornAt[0] - 2f - offset, () =>
            {
                if (world.Party.Get(localRole) is { } member && DragonsongFight.Of(world) is { } fight)
                    fight.NavigationSpeed(world, member, Vector3.Distance(stack[0], stack[1]), requestSprint: true);
            });
        for (var k = 1; k < stack.Count; k++)
        {
            var at = stack[k];
            // Start together on the opening animation. Only subsequent turns need steering lead.
            var lead = localRole == state.AkhMornTarget ? .075f : .35f;
            var departure = k switch
            {
                2 => AkhMornAt[1] - lead,
                4 when localRole != state.AkhMornTarget => AkhMornAt[3] - lead,
                3 when localRole != state.AkhMornTarget => MathF.Max(AkhMornAt[2] - lead, plan.FirstCrossAt + .05f),
                _ => plan.Departures[k - 1],
            };
            if (k == 3 && localRole != state.AkhMornTarget && departure > AkhMornAt[2] - lead)
                Move(AkhMornAt[2] - lead, role => LocalLead(role) && world.Party.Get(role) is { } player
                    ? ThirdPoolExitBeforeCross(player.Position, stack[2], at, state.Orbs[0]) : null,
                    sprint: true, jitter: 0, precise: true);
            var localSpot = k switch
            {
                2 when plan.ThirdApproach is { } approach => approach,
                3 when localRole != state.AkhMornTarget => FourthStackExitSide(stack, state.Orbs[1]),
                _ => at,
            };
            Move(departure, role => LocalLead(role) ? localSpot : null, sprint: true, jitter: 0, precise: true);
            Move(plan.Departures[k - 1], role => LocalLead(role) ? null : at, sprint: true, jitter: .2f);
        }
        var spots = plan.Flames;
        world.Events.Add(MathF.Max(0f, OrbCastAt[2] + OrbCast + 0.05f - offset), () => ApplyManualFlameMark(world, state, spots));
        Move(OrbCastAt[2] + OrbCast + 0.1f, role => LocalLead(role) ? spots[role] : null, sprint: true, jitter: 0, precise: true);
        Move(OrbCastAt[2] + OrbCast + 0.1f, role => LocalLead(role) ? null : spots[role], jitter: 0.2f);
        // The flames snapshot at expiry. Retrace the clear lane immediately so
        // healers can stop outside the 5y handoff and cast before the last claw.
        var returnAt = FlamesResolveAt + .1f;
        VowPass(1, Vector3.Zero, clearAt: SourceMeleeUptime ? returnAt : AkhMornPoolsEndAt + .1f, pairAt: returnAt);
        Vector3 StackSpot(PartyRole role) => AkhAfahSpot(role, SourceMeleeUptime, world.Party.SwapJobSeat(role), second: true);
        Move(handoffs[1] + .4f, role => SourceMeleeUptime ? StackSpot(role) : null, jitter: 0, precise: true);
        Move(AkhAfah2CastAt + .2f, role => SourceMeleeUptime ? null : StackSpot(role), arrival: AkhAfah2At - 2f);
    }

    internal sealed record WrothPlan(List<Vector3> Path, List<float> Departures, Dictionary<PartyRole, Vector3> Flames, float FirstCrossAt, Vector3? ThirdApproach = null);

    internal const float FirstStackDepartureDelay = .95f;

    internal static Vector3 FirstStackExitSide(Vector3 first, Vector3 next)
    {
        var step = next - first;
        if (step.LengthSquared() < 9f) return first;
        var spot = first + Vector3.Normalize(step) * 3f;
        // The first stack snapshots with the central dive. Keep room for steering before the hit.
        if (MathF.Sign(spot.X) != MathF.Sign(first.X) || MathF.Abs(first.X) < 13.5f) return first;
        spot.X = MathF.CopySign(MathF.Max(13.5f, MathF.Abs(spot.X)), first.X);
        return spot;
    }

    internal static Vector3 FourthStackExitSide(IReadOnlyList<Vector3> path, IReadOnlyList<Vector3> secondCross)
    {
        var fourth = path[3];
        var exit = path[4] - fourth;
        if (exit.LengthSquared() < 6.25f) return fourth;
        var spot = fourth + Vector3.Normalize(exit) * 2.5f;
        if (Vector3.Dot(spot - fourth, fourth - path[2]) < 0 ||
            path.Take(2).Any(pool => SegmentDistance(pool, path[2], spot) < 6.6f) ||
            path.Take(3).Any(pool => SegmentDistance(pool, spot, path[4]) < 6.6f)) return fourth;
        static bool Clear(float from, float to, float axis) => MathF.Max(from, to) < axis - 3.5f || MathF.Min(from, to) > axis + 3.5f;
        return secondCross.All(orb => Clear(spot.X, path[4].X, orb.X) && Clear(spot.Z, path[4].Z, orb.Z)) ? spot : fourth;
    }

    internal static Vector3? ThirdPoolExitBeforeCross(Vector3 current, Vector3 stack, Vector3 next, IReadOnlyList<Vector3> orbs, float crossClearance = 4.5f)
    {
        var step = next - stack;
        if (step.LengthSquared() < 4f) return null;
        var end = stack + Vector3.Normalize(step) * 2f;
        bool Clear(float from, float to, float axis) => MathF.Max(from, to) < axis - crossClearance || MathF.Min(from, to) > axis + crossClearance;
        return orbs.All(orb => Clear(current.X, end.X, orb.X) && Clear(current.Z, end.Z, orb.Z)) ? end : null;
    }

    internal static Vector3? ThirdStackApproach(Vector3 first, Vector3 second, Vector3 third, Vector3 fourth,
        IReadOnlyList<Vector3> firstCross)
    {
        // The third stack and the first cross snapshot together. A local non-bait can already
        // stand on the exit side while sharing damage. The pool stays at the bait's feet.
        var lead = ThirdPoolExitBeforeCross(third, third, fourth, firstCross, crossClearance: 4f);
        if (lead is not { } point || MathF.Abs(point.X) > 20f || MathF.Abs(point.Z) > 20f ||
            Vector3.Distance(second, point) > 8.1f || SegmentDistance(first, point, fourth) < 6.6f ||
            SegmentDistance(second, point, fourth) < 6.6f) return null;
        return point;
    }

    internal static WrothPlan PlanAkhMorn(DragonsongP6State state, PartyRole? local, bool requireThirdExit)
    {
        var blast = DragonsongActions.FlameBlast;
        var sheet = Natives.Data.Action(blast.ActionId) ?? throw new InvalidOperationException("Flame Blast action data is unavailable.");
        var snapshot = (blast.Cast.CastSecondsOverride ?? MathF.Max(0, sheet.CastSeconds - CastSpec.ActionEffectOffset))
            + blast.Timing.ResolveSnapshotOffset;
        var firstCross = OrbCastAt[0] + snapshot;
        var safeHalf = state.WrothLane < 0 ? 1 : -1;
        var emptySide = -Math.Sign(state.Orbs[1][0].Z);
        Vector3 Point(float alongDragons, float alongEdge) => new(safeHalf * alongDragons, 0, emptySide * alongEdge);
        List<Vector3> path = [Point(18.5f, 15.0f), Point(14.0f, 15.0f), Point(10.5f, 15.0f), Point(1.5f, 15.0f), Vector3.Zero];
        var departures = AkhMornAt.Select(t => t + .05f).ToList();
        departures[0] = AkhMornAt[0] + FirstStackDepartureDelay;
        departures[2] = MathF.Max(departures[2], firstCross + .05f);
        var approach = requireThirdExit ? ThirdStackApproach(path[0], path[1], path[2], path[3], state.Orbs[0]) : null;
        return new(path, departures, FlamesSpots(state, local, emptySide), firstCross, approach);
    }

    internal static void MarkFlames(SimWorld world, DragonsongP6State state, object owner)
    {
        var local = DragonsongFight.Of(world) is { SourceOwnsActions: true, SourceOwnsP6Healing: true }
            ? world.Party.PlayerRole : (PartyRole?)null;
        var spots = FlamesSpots(state, local, -Math.Sign(state.Orbs[1][0].Z));
        void Mark(IEnumerable<PartyRole> roles, Sign first)
        {
            var index = 0;
            foreach (var role in roles.OrderBy(r => spots[r].X))
            {
                var sign = first + index++;
                if (world.Party.Get(role) is { } member) world.Party.TryMarkUnassignedForAi(sign, member, owner);
            }
        }
        Mark(state.Spreading, Sign.Attack1);
        var stacks = state.Entangled.OrderBy(r => spots[r].X).ToArray();
        for (var i = 0; i < stacks.Length; i++)
        {
            if (world.Party.Get(stacks[i]) is { } holder) world.Party.TryMarkUnassignedForAi(Sign.Bind1 + i, holder, owner);
            var partner = All.First(r => state.Unmarked(r) && spots[r] == spots[stacks[i]]);
            if (world.Party.Get(partner) is { } mate) world.Party.TryMarkUnassignedForAi(Sign.Ignore1 + i, mate, owner);
        }
    }

    internal static void ApplyManualFlameMark(SimWorld world, DragonsongP6State state, Dictionary<PartyRole, Vector3> spots)
    {
        if (SimParty.AutomaticMarksEnabled) return;
        var playerRole = world.Party.PlayerRole;
        if (world.Party.Get(playerRole) is not { } player || world.Party.IsBotDriven(player)) return;
        if (world.Party.CurrentMarkOf(player) is not { } mark) return;
        Func<PartyRole, bool> sameType;
        int slot;
        if (state.Spreading.Contains(playerRole))
        {
            slot = mark switch { Sign.Attack1 => 0, Sign.Attack2 => 1, Sign.Attack3 => 2, Sign.Attack4 => 3, _ => -1 };
            sameType = state.Spreading.Contains;
        }
        else if (state.Entangled.Contains(playerRole))
        {
            slot = mark switch { Sign.Bind1 => 0, Sign.Bind2 => 1, _ => -1 };
            sameType = state.Entangled.Contains;
        }
        else
        {
            slot = mark switch { Sign.Ignore1 => 0, Sign.Ignore2 => 1, _ => -1 };
            sameType = state.Unmarked;
        }
        if (slot < 0) return;
        var ordered = spots.Where(p => sameType(p.Key)).OrderBy(p => p.Value.X).ToArray();
        if (slot >= ordered.Length) return;
        var otherRole = ordered[slot].Key;
        if (otherRole == playerRole) return;
        (spots[playerRole], spots[otherRole]) = (spots[otherRole], spots[playerRole]);
    }

    private static Dictionary<PartyRole, Vector3> FlamesSpots(DragonsongP6State state, PartyRole? local, int emptySide)
    {
        var spots = new Dictionary<PartyRole, Vector3>();
        float Lane(float stagger) => emptySide * ((state.Tail1 ? -12f : 0) + stagger);
        var spreads = state.Spreading.OrderBy(FlameRank).ToArray();
        var entangled = state.Entangled.OrderBy(FlameRank).ToArray();
        var unmarked = All.Where(state.Unmarked).OrderBy(FlameRank).ToArray();
        for (var i = 0; i < spreads.Length; i++)
            spots[spreads[i]] = new Vector3(-18.5f + i * 6f, 0, Lane(i % 2 == 0 ? -1.2f : 1.2f));
        for (var i = 0; i < entangled.Length; i++)
            spots[entangled[i]] = spots[unmarked[i]] = new Vector3(i == 0 ? 9f : 16.5f, 0, Lane(0));
        if (local is { } seat) AssignReachableFlameSlot(spots, state.Spreading, seat, Vector3.Zero, state.Tail1);
        return spots;
    }

    private static int FlameRank(PartyRole role) => role switch
    {
        PartyRole.MainTank => 0, PartyRole.OffTank => 1, PartyRole.RegenHealer => 2, PartyRole.ShieldHealer => 3,
        PartyRole.MeleeDpsA => 4, PartyRole.MeleeDpsB => 5, PartyRole.PhysRangedDps => 6, _ => 7,
    };

    // full277-seed2026-b: native steering covered about 3.5y/s on the diagonal even with Sprint.
    // Keep the original assignments if reachable. Otherwise exchange complete slots of the same type.
    internal static bool AssignReachableFlameSlot(Dictionary<PartyRole, Vector3> spots, IReadOnlyList<PartyRole> spreads,
        PartyRole local, Vector3 from, bool tail)
    {
        var original = spots[local];
        if (Reachable(original)) return true;
        var spread = spreads.Contains(local);
        var choices = spots.Where(pair => spreads.Contains(pair.Key) == spread && Reachable(pair.Value))
            .OrderBy(pair => Vector3.DistanceSquared(from, pair.Value)).ToArray();
        if (choices.Length == 0) return false;
        var replacement = choices[0].Value;
        foreach (var role in All)
        {
            var current = spots[role];
            if (current == original) spots[role] = replacement;
            else if (current == replacement) spots[role] = original;
        }
        return true;

        bool Reachable(Vector3 goal)
        {
            // Allow 0.5s for steering, frame alignment and the previous cross. Leave a yalm
            // inside the safe strip at the snapshot and reach the assigned spot before debuffs expire.
            const float speed = AiManager.SteeredRunSpeed;
            var leave = OrbCastAt[2] + OrbCast + .1f + .5f;
            var distance = Vector3.Distance(from, goal);
            if (distance > (FlamesResolveAt - leave) * speed) return false;
            var travel = (Tail1CastAt + TailAoeCast - leave) * speed;
            var atHit = distance <= travel ? goal : Vector3.Lerp(from, goal, travel / distance);
            return tail ? MathF.Abs(atHit.Z) >= 9f : MathF.Abs(atHit.Z) <= 3f;
        }
    }

    private static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        var len = ab.LengthSquared();
        var t = len < 1e-4f ? 0f : Math.Clamp(Vector3.Dot(p - a, ab) / len, 0f, 1f);
        return Vector3.Distance(p, a + ab * t);
    }

    // -- Block C --

    private void PlanTouchdown()
    {
        Move(107f, role => Ring(role, Vector3.Zero, 6f));
        // Hraesvelgr shows the safe half and near/far first. Both Nidhogg rolls
        // share this approach until his own cast reveals the final lane.
        ExplainPlumes(Wings2CastAt, Tail2CastAt, state.Wings2Far, Wings2Approach);
        Move(Wings2CastAt + .2f, role => Wings2Approach(role), jitter: 0, precise: true);
        ExplainPlumes(Tail2CastAt, Wings2At, state.Wings2Far, Wings2Spot);
        Move(Tail2CastAt + .15f, role => Wings2Spot(role), jitter: 0, precise: true);
        VowPass(2, Vector3.Zero);
        // The non-tanks can leave for their fixed positions before line colours
        // appear. Wait for the mouth cue before committing either tank.
        Move(handoffs[2] + .4f, role => StagesSecondBreath(role) ? Vector3.Zero :
            role.IsTank() ? null : SecondBreathTetherSpot(role), jitter: 0, precise: true);
        world.Teaching.Explain(Tethers2At - offset, Breaths2At - Tethers2At, "雙龍 · 第二次冰火線",
            "固定站位，不看連線顏色或龍嘴發光。",
            role => role switch
            {
                PartyRole.MainTank => state.Glow2 == DragonGlow.Both ? "雙龍都發光，去場中和 ST 重合。" : "留在西北固定點。",
                PartyRole.OffTank => state.Glow2 == DragonGlow.Both ? "雙龍都發光，去場中和 MT 重合。" : "留在東南固定點。",
                _ => "留在自己的固定點，不因連線或發光換位。",
            }, role => Wyrmsbreath2Spot(role));
        Move(Tethers2At + 0.2f, role => Wyrmsbreath2Spot(role), arrival: Breaths2At - 2f, sprint: true, jitter: 0, precise: true);
        float reveal = BothTakeOffAt + TakeOffShows;
        Move(Breaths2At + .3f, role => role is PartyRole.MainTank or PartyRole.OffTank
            ? LaneSpot(role) : LaneSpot(role) with { X = 0 }, arrival: reveal - .2f);
        Move(reveal + .1f, role => role is PartyRole.MainTank or PartyRole.OffTank ? null : LaneSpot(role),
            arrival: PyreticAt - 1f, jitter: 0, precise: true);
        // Still under Pyretic until 152.1s.
        // Leave together once the temperatures clear. This gives the healers
        // a stationary group at the north edge for Succor and the two landings.
        Move(PyreticEndAt + .2f, role => TouchdownSpot(role), jitter: 0, precise: true);
        var holder = state.VowChain[3];
        var next = state.VowChain[4];
        TeachVow(3, FinalVowSpot, TouchdownAoeAt + .1f);
        bool LastPair(PartyRole role) => role == holder || role == next;
        Vector3? BurnSpot(PartyRole role) => DragonsongFight.Of(world)?.Progression?.Defeated == true
            ? null : new Vector3(MathF.CopySign(7f, LaneSpot(role).X), 0, 8f);
        bool HoldNorth(PartyRole role) => LastPair(role) || SourceMeleeUptime &&
            world.Party.SwapJobSeat(role) is PartyRole.RegenHealer or PartyRole.ShieldHealer;
        Move(TouchdownAoeAt + .2f, role => HoldNorth(role) ? null : BurnSpot(role), jitter: 0, precise: true);
        Move(handoffs[3] + .2f, role => HoldNorth(role) ? BurnSpot(role) : null, jitter: 0, precise: true);
        // Once the dragons fall, the party waits through the interlude where P7 opens (its formation
        // around 9y south), so a full run doesn't start P7 from the Touchdown spots at the north edge.
        if (DragonsongFight.Of(world)?.Progression is not { IsCurrent: true })
            Move(HraesvelgrFallsAt + 3f, role => new Vector3(((int)role - 3.5f) * 1.2f, 0, 9f));
    }

    // BossMod P6HallowedPlume2: the strip left by the wings and the tail/wing; tanks in the middle and
    // 20y toward or away from Hraesvelgr, the rest 20y the other way.
    private Vector3 Wings2Approach(PartyRole role) => Wings2Spot(role, false, state.Wings2Left, state.Wings2Far, SourceMeleeUptime)
        with { Z = MathF.CopySign(8.875f, -DragonsongP6ScenarioBase.WingsZ(state.Wings2Left)) };

    private Vector3 Wings2Spot(PartyRole role) => Wings2Spot(role, state.Tail2, state.Wings2Left, state.Wings2Far, SourceMeleeUptime);

    internal static Vector3 Wings2Spot(PartyRole role, bool tail, bool left, bool far, bool selected)
    {
        var z = -(tail ? 15.75f : 2f) * MathF.Sign(DragonsongP6ScenarioBase.WingsZ(left));
        if (role == PartyRole.MainTank) return new Vector3(far ? -12f : 12f, 0, z);
        if (role == PartyRole.OffTank) return new Vector3(0, 0, z);
        // Guide diagrams put the party on the far edge from the tanks, outside the 10y plumes.
        var x = far ? 16.4f : -16.4f;
        return new Vector3(x + ((int)role - 4) * 0.12f, 0, z);
    }

    private Vector3 Wyrmsbreath2Spot(PartyRole role)
    {
        if (!role.IsTank()) return SecondBreathTetherSpot(role);
        if (state.Glow2 == DragonGlow.Both) return Vector3.Zero;
        return role == PartyRole.MainTank ? new Vector3(-14.8f, 0, -12.7f) : new Vector3(14.8f, 0, 12.7f);
    }

    // Fixed strat: non-tanks keep these points regardless of tether colour or mouth glow.
    internal static Vector3 SecondBreathTetherSpot(PartyRole role) => role switch
    {
        PartyRole.RegenHealer => new(-1.4f, 0, -19.6f),
        PartyRole.ShieldHealer => new(1.4f, 0, 19.6f),
        PartyRole.MeleeDpsA => new(-1.2f, 0, 11f),
        PartyRole.MeleeDpsB => new(1.2f, 0, -11f),
        PartyRole.PhysRangedDps => new(-5.6f, 0, 18.6f),
        PartyRole.CasterDps => new(5.6f, 0, -18.6f),
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };

    // Tanks lead their assigned sides. Each debuffed player reads which dragon is in that lane.
    private Vector3 LaneSpot(PartyRole role)
    {
        if (role == PartyRole.MainTank) return new Vector3(-9, 0, -18);
        if (role == PartyRole.OffTank) return new Vector3(9, 0, -18);
        var fire = state.Tethers2[role];
        var index = state.Tethers2.Where(p => p.Value == fire).Select(p => p.Key).OrderBy(r => r).ToList().IndexOf(role);
        return new Vector3((fire ? -8f : 8f) * state.FinalNidhoggSide, 0, -13f + index * 4f);
    }

    // The north edge, far from both landings.
    private static readonly Vector3 FinalVowSpot = new(0, 0, -19.5f);
    private Vector3 TouchdownSpot(PartyRole role) => role == state.VowChain[3] || role == state.VowChain[4]
        ? FinalVowSpot : new Vector3(MathF.CopySign(6.8f, LaneSpot(role).X), 0, -19.5f);

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(All.Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}

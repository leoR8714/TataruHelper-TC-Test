#nullable enable
using System;
using System.Collections.Generic;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Combat;

// A practice adjustment to the rolled amount. Never change potency, hit
// flags, random streams, target eligibility or the number of applications.
internal readonly record struct CombatAiBonus(int DamagePercent, int HealingPercent)
{
    internal uint Damage(uint amount) => Scale(amount, DamagePercent);
    internal uint Healing(uint amount) => Scale(amount, HealingPercent);

    private static uint Scale(uint amount, int percent)
    {
        if (percent == 0 || amount == 0) return amount;
        var value = (ulong)amount * (uint)(100 + percent) / 100;
        if (value > 0xFFFFFF) throw new InvalidOperationException("AI bonus exceeds the native effect amount.");
        return (uint)value;
    }

    internal CombatHitResult Apply(CombatHitResult hit, bool healing = false)
    {
        var (amount, steps) = Apply(hit.Amount, healing, hit.Steps);
        return ReferenceEquals(steps, hit.Steps) ? hit : hit with { Amount = amount, Steps = steps! };
    }

    internal (uint Amount, IReadOnlyDictionary<string, decimal>? Steps) Apply(uint amount, bool healing,
        IReadOnlyDictionary<string, decimal>? original = null)
    {
        var percent = healing ? HealingPercent : DamagePercent;
        if (percent == 0 || amount == 0) return (amount, original);
        var adjusted = Scale(amount, percent);
        var steps = original == null ? new Dictionary<string, decimal>() : new Dictionary<string, decimal>(original);
        steps["beforeAiBonus"] = amount;
        steps["finalAmount"] = adjusted;
        steps[healing ? "aiHealingBonusPercent" : "aiDamageBonusPercent"] = percent;
        return (adjusted, steps);
    }
}

// TC published defaults remain +2% damage and +15% healing. Console persistence is owned elsewhere.
internal static class CombatAiBonusRuntime
{
    internal const int DefaultDamagePercent = 2;
    internal const int DefaultHealingPercent = 15;
    internal const int DefaultHealingPriority = 0;
    internal const bool DefaultAutoStop = false;

    internal static int DamagePercent { get; private set; } = DefaultDamagePercent;
    internal static int HealingPercent { get; private set; } = DefaultHealingPercent;
    internal static int HealingPriority { get; private set; } = DefaultHealingPriority;
    internal static bool AutoStop { get; private set; } = DefaultAutoStop;

    internal static void Apply(int damagePercent, int healingPercent, int healingPriority = DefaultHealingPriority,
        bool autoStop = DefaultAutoStop)
    {
        if (damagePercent is < 0 or > 100 || healingPercent is < 0 or > 100 || healingPriority is < 0 or > 4)
            throw new ArgumentOutOfRangeException(nameof(damagePercent), "AI bonus settings are outside the published range.");
        DamagePercent = damagePercent;
        HealingPercent = healingPercent;
        HealingPriority = healingPriority;
        AutoStop = autoStop;
    }

    internal static void Reset() => Apply(DefaultDamagePercent, DefaultHealingPercent);

    internal static CombatAiBonus Current => new(DamagePercent, HealingPercent);
}

public sealed partial class OwnedWorldCombatTransport
{
    internal Func<bool>? PlayerDelegated { get; set; }

    internal CombatAiBonus AiBonusFor(CombatActorToken token)
    {
        if (PlayerDelegated == null || Plugin.Game is not { } game || !ReferenceEquals(game.World, world) ||
            !TryRead(token, out _, out _)) return default;
        SimCharacter actor;
        try { actor = Get(token).Actor; }
        catch { return default; }
        if (actor is SimPlayer)
        {
            if (!ReferenceEquals(actor, world.Party.Player) || !PlayerDelegated()) return default;
        }
        else if (actor is not SimPartyNpc { AiEnabled: true }) return default;
        return CombatAiBonusRuntime.Current;
    }
}

public sealed partial class CombatJobModelBridge
{
    private readonly Dictionary<string, CombatAiBonus> inputBonuses = [];

    private CombatAiBonus CurrentAiBonus => transport is OwnedWorldCombatTransport owned
        ? owned.AiBonusFor(source) : default;

    internal CombatAiBonus BonusForInput(string? origin) =>
        origin != null && inputBonuses.TryGetValue(origin, out var bonus) ? bonus : CurrentAiBonus;
}

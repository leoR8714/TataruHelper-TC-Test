#nullable enable
using System;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Combat;

internal sealed class CombatScholarFairy(
    SimWorld world, OwnedWorldCombatTransport transport, Func<bool> current,
    Action<SimCharacter, uint, string> report, Action<CombatResolutionResult> observeSettlement, string stream)
{
    private float nextFairyScan, nextFairyCast;
    private (SimCharacter Target, SimEnemy Pet, DamageEventContext Context, float Due, uint Amount)? pendingFairyHeal;

    internal void TickScholarFairy(float now, SimCharacter scholar, CombatJobModelBridge model)
    {
        if (now < nextFairyScan || !current() || model.Faulted || scholar.Proxy?.ClassJob != 28 || !scholar.IsAlive()) return;
        nextFairyScan = now + .1f;
        if (!transport.TryGetScholarFairy(model.SourceActor, out var pet, out var action)) return;
        if (now < nextFairyCast || model.Resource("FEY_UNION") > 0 || pet!.FindStatus(1222, scholar.GameObjectId) != null) return;
        var target = CombatLevel100Effects.FairyTarget(world, pet.Position);
        if (target == null || !transport.TryBind(target, out var recipient)) return;
        var context = world.DamageContext;
        try
        {
            var rng = world.Stream(stream);
            var rolls = CombatHealingRolls.Draw(rng.NextDouble);
            var finish = transport.ReleaseScholarFairyHeal(model.SourceActor, pet, recipient!, action, rolls, out var amount, model);
            if (finish == null) return;
            nextFairyCast = now + 3f;
            var delay = action == OwnedWorldCombatTransport.EmbraceActionId ? .624f : 1.026f;
            pendingFairyHeal = (target, pet, context, now + delay, amount);
            world.Events.AddUnowned(delay, () =>
            {
                pendingFairyHeal = null;
                if (!current() || context != world.DamageContext) return;
                var receipt = finish();
                if (receipt == null) return;
                observeSettlement(receipt);
                if (receipt.State != "applied") report(scholar, action, receipt.Reason);
            });
        }
        catch (InvalidOperationException error)
        {
            nextFairyCast = now + 3f;
            report(scholar, action, error.Message);
        }
    }
}

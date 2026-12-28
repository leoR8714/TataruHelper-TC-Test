#nullable enable
using System.Collections.Generic;

namespace AnoMech.Core.Combat;

public sealed partial class CombatJobModelBridge
{
    private (string Origin, CombatActorToken Donor)? releasedAdloquium;
    private (string Origin, string Deployment, float Radius)? pendingDeployment;
    private readonly HashSet<string> deployedGalvanize = [];

    private void RememberAdloquium(string sequence, CombatJobModelAction skill)
    {
        if (job != "SCH" || skill.ActionId != 185 || friendlySequences[sequence] is not [var donor]) return;
        releasedAdloquium = (sequence, donor);
        pendingDeployment = null;
    }

    internal void DeployReleasedGalvanize(string sequence, CombatActorToken donor)
    {
        if (!HasConfirmedPlannedInput(sequence) || transport is not OwnedWorldCombatTransport owned ||
            NativeMetadata(3585) is not { } row || !deployedGalvanize.Add(sequence)) return;
        if (releasedAdloquium is { } cast && cast.Donor == donor && IsInputCurrent(cast.Origin) &&
            SameRecipientLife(cast.Origin, donor))
        {
            pendingDeployment = (cast.Origin, sequence, row.EffectRange);
            return;
        }
        if (!owned.DeployGalvanize(source, donor, row.EffectRange))
            BarrierReason = "Deployment could not confirm Galvanize and its recipients.";
    }

    private void FinishAdloquium(string? origin, CombatActorToken donor, bool registered)
    {
        if (releasedAdloquium is not { } cast || origin != cast.Origin || donor != cast.Donor) return;
        releasedAdloquium = null;
        var waiting = pendingDeployment;
        pendingDeployment = null;
        if (registered && waiting is { } spread && spread.Origin == origin &&
            IsInputCurrent(spread.Deployment) && HasConfirmedPlannedInput(spread.Deployment) &&
            SameRecipientLife(spread.Deployment, donor) && SameRecipientLife(origin, donor) &&
            transport is OwnedWorldCombatTransport owned && !owned.DeployGalvanize(source, donor, spread.Radius))
            BarrierReason = "Deployment could not confirm the released Adloquium.";
    }

    private void RetireDeployment(string? sequence = null)
    {
        if (sequence == null || releasedAdloquium?.Origin == sequence)
        {
            releasedAdloquium = null;
            pendingDeployment = null;
        }
        if (sequence == null) deployedGalvanize.Clear();
    }

    private bool SameRecipientLife(string? origin, CombatActorToken target)
    {
        if (origin == null || transport is not OwnedWorldCombatTransport world) return true;
        return world.TryRead(target, out var live, out _) && live is { Alive: true };
    }
}

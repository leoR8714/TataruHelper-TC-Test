using System;
using AnoMech.Core.Combat;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Scenarios.Top;

namespace AnoMech.Control;

public sealed partial class GameRuntimeControlAdapter
{
    private uint? topJob;
    private PracticeOpening? retryEquipment;

    internal bool SelectTopP5Strategy(AnoMech.Scenarios.Top.P5.TopP5Strategy strategy)
    {
        if (Busy || duties.Active is not TopControlDuty top || !top.SelectP5Strategy(strategy)) return false;
        Revision++;
        return true;
    }

    // A local wipe retires the old override, then seats a new party without a
    // desktop start command. Confirm the remembered equipment while seated.
    private void RememberRetryEquipment()
    {
        retryEquipment = null;
        if (Busy || game.Mode != SessionMode.Local || practiceJob.Active ||
            game.Opening is not { } opening || Natives.UserActions is not Core.UserActions.UserActions) return;
        if (topJob.HasValue && opening.Parameters.Scenario is TopRun && duties.Active is TopControlDuty { Numerical: true } ||
            teaJob.HasValue && duties.Active is Scenarios.Tea.TeaControlDuty)
            retryEquipment = opening;
    }

    private void PrepareRetryEquipment()
    {
        if (retryEquipment is not { } opening) return;
        if (opening != game.Opening || opening.Requested || practiceJob.Active || Busy)
        {
            retryEquipment = null;
            return;
        }
        if (!EquippedOpeningReady() || !NativePetRetirementState.Capture().Clear) return;
        retryEquipment = null;
        void Completed(ControlOutcome outcome)
        {
            if (!outcome.Succeeded) Core.DiagnosticLog.Warn($"[Practice] Retry equipment failed: {outcome.Message}");
        }
        try
        {
            if (opening.Parameters.Scenario is TopRun) PrepareTopEquipment(Completed, () => { });
            else PrepareTeaEquipment(Completed, () => { });
        }
        catch (InvalidOperationException error) { Completed(new(false, error.Message)); }
    }

    private void RetireTopEquipment(ScenarioSession ending)
    {
        if (ending.Scenario is not TopRun || game.Mode != SessionMode.Local || !practiceJob.Active) return;
        topJob = (uint)practiceJob.SelectedJob;
        practiceJob.Restore();
    }

    // Creating the next opening can move the arena and retire the previous
    // job on the same frame. Wait for the native selection checks to settle.
    private bool EquippedOpeningReady() => WorldReady() && game.Opening is { Ready: true, Requested: false } &&
        (Natives.UserActions is not Core.UserActions.UserActions || PracticeJobInputIdle());

    // Selection, jump and the panel's pull use the same asynchronous native
    // weapon preparation as an explicit job change. A retry remembers the job
    // but must confirm the new party and equipment before starting the clock.
    private bool PrepareTopEquipment(Action<ControlOutcome> done, Action resume)
        => PreparePartyEquipment("top", "絕歐", 90, topJob,
            job => TopControlDuty.Matches(practiceJob.ConfirmedEquipment90, job, TopControlDuty.PartyJobs(game, job)), done, resume);

    private bool PreparePartyEquipment(string duty, string label, int level, uint? selectedJob, Func<uint, bool> matches,
        Action<ControlOutcome> done, Action resume)
    {
        var actor = Natives.BattleCharas.LocalPlayer;
        var job = selectedJob ?? actor.ClassJob;
        if (!actor.Exists || CombatJobCatalog.Find(job) == null)
            throw new InvalidOperationException($"請先選擇支援的 {level} 級練習職業。");
        bool Ready() => actor.Exists && actor.ClassJob == job && actor.Level == level && matches(job);
        if (Natives.UserActions is not Core.UserActions.UserActions)
        {
            if (actor.Level != level) throw new InvalidOperationException($"{label}需要 {level} 級練習職業。");
            return false;
        }
        if (Ready()) return false;
        if (game.ActiveScenario != null || game.Opening?.Requested == true)
            throw new InvalidOperationException($"請先返回準備狀態，再確認{label}練習配裝。");
        try
        {
            Begin(new() { action = "setPracticeJob", dutyId = duty, playerJob = (int)job, playerLevel = level }, result =>
            {
                if (!result.Succeeded) { done(result); return; }
                try
                {
                    if (!Ready()) { done(new(false, $"{label}配裝與當前職業或隊伍不一致，請重新選擇練習職業。")); return; }
                    resume();
                }
                catch (InvalidOperationException error) { done(new(false, error.Message)); }
            });
        }
        catch (InvalidOperationException error) { done(new(false, error.Message)); }
        return true;
    }
}

using System;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Scenarios.Dragonsong;
using AnoMech.Scenarios.Fru.Encounter;
using Moniqi.Control.Protocol;

namespace AnoMech.Control;

public sealed partial class GameRuntimeControlAdapter
{
    private (string Action, string Duty, string Phase)? selectedStart;
    private (string Duty, string Phase)? entryPreview;
    internal bool Busy => completed != null;
    internal bool LocalAi => combat?.PlayerAiEnabled == true;
    internal bool CanEnableLocalAi => combat?.CanEnablePlayerAi == true;
    internal uint MedicineItem => combat?.QuickMedicineItem ?? 0;
    internal double MedicineCooldown => combat?.QuickMedicineCooldown ?? 0;
    private (string Id, string Name)[]? panelDuties;
    internal (string Id, string Name)[] PanelDuties => panelDuties ??= duties.Describe()
        .Where(d => d.available && d.id is "dragonsong" or "fru" or "top" or "tea" or "training")
        .OrderBy(d => d.id == "training")
        .Select(d => (d.id, d.id == "dragonsong" ? "龍詩絕境戰" : d.name)).ToArray();
    internal DutyInfo? SelectedDuty() => duties.Active?.Describe();
    internal string SelectedPhase => duties.Active?.CurrentPhaseId ?? "";
    internal string EntryPreview(string duty) => entryPreview is { } entry && entry.Duty == duty ? entry.Phase : "";
    internal string? DragonsongEquipmentNotice => game.Zone == DragonsongZone.Instance && !practiceJob.Active &&
        combat is { HasActualDsrCapture: false } ? combat.EntryPreset != null
            ? "當前裝備屬性未能完整核對，開始練習時將使用同職業的 90 級裝等 605 練習配裝。"
            : "未取得可用的龍詩裝備屬性。請在桌面控制台選擇 90 級練習職業並點選「切換職業」。"
        : null;

    // Called on a framework tick. The panel shares the desktop adapter's admission
    // checks for job/phase changes, player control, briefings and limit break.
    internal void BeginFromPanel(ControlCommand command, Action<ControlOutcome> done)
    {
        if (Busy) throw new InvalidOperationException("上一個操作正在處理，請稍候。");
        var room = Plugin.Multiplayer;
        switch (command.action)
        {
            case "pull":
                var seconds = PullCountdown.Clamp(Plugin.Config.PracticeCountdownSeconds);
                if (room.InSession)
                {
                    if (!room.BeginCountdown(seconds)) throw new InvalidOperationException("請等待房主和全體隊員就位。");
                    done(new(true, ""));
                    return;
                }
                if (NativePetRetirementState.Capture().BlockReason is { } blocked) throw new InvalidOperationException(blocked);
                if (game.Mode != SessionMode.Local || !game.CanPull || game.Opening is not { } opening)
                    throw new InvalidOperationException("請先選擇練習起點，等待場地就緒。");
                if (opening.Parameters.Scenario is DragonsongRun)
                {
                    if (combat == null) throw new InvalidOperationException("戰鬥配置尚未就緒。");
                    combat.PrepareDragonsongRun();
                }
                if (opening.Parameters.Scenario is FruEncounterScenario &&
                    (practiceJob.EffectiveLevel != 100 || practiceJob.EffectiveJob != EdenEquippedJob()))
                    throw new InvalidOperationException("請先選擇與當前裝備一致的 100 級職業配置。");
                if (!game.BeginCountdown(error =>
                {
                    if (error != null) { done(new(false, error)); return; }
                    if (selectedStart is { } start)
                        victoryReturn.Start(game.LastRun, game.Mode, start.Action, start.Duty, start.Phase);
                    Revision++;
                    done(new(true, ""));
                }, seconds)) throw new InvalidOperationException("當前不能發起倒計時。");
                return;
            case "returnToOpening":
                var prepared = room.InSession ? room.ReturnToRoomOpening() : game.ReturnToLocalOpening();
                if (!prepared) throw new InvalidOperationException("當前沒有可以重開的練習。");
                Revision++;
                done(new(true, "已返回所選起點。"));
                return;
            default:
                Begin(command, done);
                return;
        }
    }
}

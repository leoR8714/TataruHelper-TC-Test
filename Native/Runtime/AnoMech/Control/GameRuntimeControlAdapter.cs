using AnoMech.Core.Combat;
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Multiplayer;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;
using Moniqi.Control.Protocol;
using RuntimeGame = AnoMech.Core.Game.Game;

namespace AnoMech.Control;

public sealed partial class GameRuntimeControlAdapter : IRuntimeControlAdapter
{
    private readonly RuntimeGame game;
    private readonly PracticeActJournal actJournal;
    private readonly DutyRegistry duties;
    private readonly CombatCalibrationControl? calibration;
    private readonly ClientCombatRuntime? combat;
    private readonly Action<string, DragonsongTarget[]?>? startRoom;
    private readonly Action? stopRoom;
    private static readonly string[] RoomIds = ProjectRoomDuty.ListedDuties.Select(duty => duty.Id).ToArray();
    private static readonly string[] RoomTitles = ProjectRoomDuty.ListedDuties.Select(duty => duty.Title).ToArray();
    internal bool AtPracticeInn => Plugin.ClientState.IsLoggedIn && game.Zone == null && Natives.Zone.IsInInn() && !Natives.Zone.IsActive;
    internal bool CanManageRooms => startRoom != null && (Plugin.Multiplayer.InSession ? Plugin.ClientState.IsLoggedIn : AtPracticeInn);
    private bool CanSetLocalAiBonuses => Plugin.Config != null && Plugin.Multiplayer?.InSession != true &&
        (game.Zone == null || game.Mode == SessionMode.Local && WorldReady() && NpcControlService.For(game).SupportsPartySetup);
    internal Func<bool>? CardRoomActive { get; init; }
    internal bool CanVisitCardRoom => !Busy && !practiceJob.RestorationPending;
    private readonly PracticeJobOverride practiceJob;
    private readonly LocalVictoryReturn victoryReturn = new();
    private Func<bool>? readiness;
    private Action<ControlOutcome>? completed;
    // The console's player AI is on unless the user turned it off (user, 2026-11-13: the player had no
    // AI for mechanics or damage, so an HP-gated boss never fell).
    private bool playerAiRequested = true;
    private ControlOutcome? result;
    private PracticeJobPreparationCommand? practiceJobCommand;
    private Func<bool>? prepareSummonerEntry;
    private DateTime deadline;
    private long operationId;
    private object? zoneIdentity, runIdentity, scenarioIdentity;
    private string phaseIdentity = "";
    private bool endedIdentity;
    private object? practiceActionRun;
    private object? practiceCureRun;
    private int practiceCureAttempts;
    private int practiceCureIIRequests;
    public long Revision { get; private set; }

    public GameRuntimeControlAdapter(RuntimeGame game, DutyRegistry duties, CombatCalibrationControl? calibration = null, ClientCombatRuntime? combat = null, Action<string, DragonsongTarget[]?>? startRoom = null, Action? stopRoom = null)
    {
        this.startRoom = startRoom;
        this.stopRoom = stopRoom;
        this.game = game; this.duties = duties; this.calibration = calibration; this.combat = combat;
        actJournal = game.World.SimEvents.Meter.Act;
        practiceJob = new(() => WorldReady() && game.ActiveScenario == null && (game.Mode == SessionMode.Local || PreparingRoomJob()));
        game.RunRetired += RetireTrainingEquipment;
        game.OpeningPrepared += RememberRetryEquipment;
        if (duties.Find("tea") is Scenarios.Tea.TeaControlDuty)
        {
            game.RunRetired += RetireTeaEquipment;
            game.InstanceExited += () => teaJob = null;
        }
        if (duties.Find("top") is Scenarios.Top.TopControlDuty { Numerical: true })
        {
            game.RunRetired += RetireTopEquipment;
            game.InstanceExited += () => topJob = null;
        }
        if (startRoom != null) Plugin.Multiplayer.PrepareCombatJob = PrepareRoomJob;
    }

    private bool PreparingRoomJob() => game.Mode is SessionMode.Host or SessionMode.Peer &&
        Plugin.Multiplayer.IsRunning && Plugin.Multiplayer.TryResolveScenario() is { } room &&
        room is RoomDragonsongRun or Scenarios.Fru.Encounter.FruEncounterScenario && game.Zone == room.Phase.Zone;

    private void PrepareRoomJob(byte job, Action<string?> ready)
    {
        if (!PreparingRoomJob() || !PracticeJobInputIdle()) { ready("職業切換需要在場地內停止施法並等待技能佇列清空。"); return; }
        if (job == 0)
        {
            try { practiceJob.Restore(); }
            catch (Exception error) { ready(error.Message); return; }
            ready(null);
            return;
        }
        if (job == 27 && !RegisteredCarbuncle(Natives.BattleCharas.LocalPlayer.EntityId))
        { ready("召喚師需要先在旅館登記寶石獸。"); return; }
        if (practiceJob.ConfirmedProfile?.JobId == job) { ready(null); return; }
        var session = Plugin.Multiplayer.Session;
        try
        {
            Await(outcome => ready(outcome.Succeeded ? null : outcome.Message), () => true, _ =>
            {
                practiceJob.BeginWeaponPreparation(job, 90);
                practiceJobCommand = new(() => ReferenceEquals(Plugin.Multiplayer.Session, session) && PreparingRoomJob() && PracticeJobInputIdle(),
                    practiceJob.PollWeaponPreparation, () =>
                    {
                        (Natives.UserActions as Core.UserActions.UserActions)?.CancelPendingForPracticeJob();
                        practiceJob.CommitWeaponPreparation();
                        if (practiceJob.ConfirmedProfile?.JobId != job) throw new InvalidOperationException("房間職業未能確認。");
                    }, practiceJob.CancelWeaponPreparation, () => "房間職業已就緒。");
            });
        }
        catch (Exception error) { ready(error.Message); }
    }

    public void Tick()
    {
        calibration?.Tick();
        PrepareRetryEquipment();
        combat?.Tick();
        ObserveIdentity();
        var run = game.ActiveScenario == null ? null : game.LastRun;
        var victory = run?.Status == SessionStatus.Succeeded && DutyComplete(game.ActiveScenario, run.Status);
        if (victoryReturn.Due(run, game.Mode, victory && Plugin.Config.ReturnAfterVictory, victory && game.EncounterScenePlaying?.Invoke() == true,
                completed != null, Environment.TickCount64))
            game.Leave();
        if (completed == null) return;
        if (prepareSummonerEntry != null)
        {
            try { if (prepareSummonerEntry()) prepareSummonerEntry = null; }
            catch (Exception error) { Finish(new(false, error.Message)); return; }
        }
        if (practiceJobCommand != null) result = practiceJobCommand.Tick();
        if (result is { Succeeded: false }) Finish(result);
        else if (result != null && (readiness?.Invoke() ?? true)) Finish(result);
        else if (DateTime.UtcNow >= deadline) Finish(new(false, PracticeFault.CommandTimeout.Message));
    }

    private void ObserveIdentity()
    {
        if (game.Zone == null) entryPreview = null;
        var phase = duties.Active?.CurrentPhaseId ?? "";
        var ended = game.LastRun?.Ended ?? false;
        if (!ReferenceEquals(zoneIdentity, game.Zone) || !ReferenceEquals(runIdentity, game.LastRun)
            || !ReferenceEquals(scenarioIdentity, game.ActiveScenario ?? game.Opening?.Parameters.Scenario) || phaseIdentity != phase || endedIdentity != ended)
        {
            zoneIdentity = game.Zone; runIdentity = game.LastRun; scenarioIdentity = game.ActiveScenario ?? game.Opening?.Parameters.Scenario;
            phaseIdentity = phase; endedIdentity = ended; Revision++;
        }
    }

    private void Finish(ControlOutcome outcome)
    {
        var callback = completed;
        completed = null; readiness = null; result = null; prepareSummonerEntry = null;
        practiceJobCommand?.Cancel(); practiceJobCommand = null;
        callback?.Invoke(outcome);
    }

    private void Await(Action<ControlOutcome> callback, Func<bool> ready, Action<Action<ControlOutcome>> submit, int timeoutSeconds = 20)
    {
        if (completed != null) throw new InvalidOperationException("Another runtime operation is still executing.");
        completed = callback; readiness = ready; result = null; deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        var operation = ++operationId;
        try { submit(outcome => { if (operation == operationId && completed != null) result = outcome; }); }
        catch
        {
            completed = null; readiness = null; result = null;
            practiceJobCommand?.Cancel(); practiceJobCommand = null;
            practiceJob.CancelWeaponPreparation();
            throw;
        }
    }

    public void Begin(ControlCommand command, Action<ControlOutcome> callback)
    {
        if (CardRoomActive?.Invoke() == true)
            throw new InvalidOperationException("請先在遊戲大廳離開鬥地主牌室，再進行練習。");
        if (command.dragonsongTargets is { Length: > 0 } pins)
        {
            var local = command.action is "start" or "jump" or "restart" && command.dutyId == "dragonsong" &&
                duties.Find("dragonsong") is Scenarios.Dragonsong.DragonsongControlDuty;
            var host = command.action == "roomStart" && command.roomOptions?.scenario?.StartsWith("dragonsong.", StringComparison.Ordinal) == true;
            if (!local && !host) throw new InvalidOperationException("龍詩點名只能用於開始龍詩練習。");
            if (!DragonsongTargeting.TryCreate(pins, out _, out var error)) throw new InvalidOperationException(error);
        }
        if (command.action is "roomAlias" or "roomJob" or "roomSeat" or "roomSelect" or "roomStart" or "roomStop" ||
            command.action == "setPlayerAi" && Plugin.Multiplayer?.InSession == true)
        {
            var mp = Plugin.Multiplayer;
            if (!RoomLobbyReady(mp) && !(command.action == "roomStop" && CanManageRooms && mp.IsRunning && mp.IsHost) &&
                !(command.action == "setPlayerAi" && CanManageRooms && mp.CanChangeLiveSeatAi))
                throw new InvalidOperationException("請等待房間連線就緒。");
            switch (command.action)
            {
                case "roomSelect": mp.SelectRoomScenario(command.roomOptions?.scenario ?? ""); break;
                case "setPlayerAi":
                    if (!MultiplayerManager.SupportsSeatAi(mp.TryResolveScenario()) || !mp.IsHost && mp.IsVersionMismatched(mp.Session.HostId) ||
                        !mp.SetDebugBotControlled(command.enabled)) throw new InvalidOperationException("當前無法調整自己的 AI 託管，請等待房間同步或開戰。");
                    break;
                case "roomAlias": mp.SetRoomAlias(command.playerAlias); break;
                case "roomJob": mp.SelectRoomJob(command.playerJob); break;
                case "roomSeat":
                    if (!mp.IsHost && mp.IsVersionMismatched(mp.Session.HostId)) throw new InvalidOperationException("請與房主使用同一版本。");
                    if (command.role == -1) mp.ReleaseRole();
                    else if (command.role is >= 0 and < 8 && !mp.Session.ClaimedBy.ContainsKey((PartyRole)command.role)) mp.ClaimRole((PartyRole)command.role);
                    else throw new InvalidOperationException("該位置已經被佔用。");
                    break;
                case "roomStart" when mp.IsHost && startRoom != null:
                    if (ProjectRoomDuty.FromWire(mp.Session.ScenarioIndex) is not { Listed: true } published || published.Id != command.roomOptions?.scenario)
                        throw new InvalidOperationException("副本已變化，請確認房間當前副本後再開始。");
                    startRoom(published.Id, command.dragonsongTargets);
                    if (mp.StartCheckFailureReason is { } failure) throw new InvalidOperationException(failure);
                    callback(new(true, mp.IsRunning ? "正在進入副本…" : "正在檢查全隊入場條件…"));
                    return;
                case "roomStop" when mp.IsHost && mp.IsRunning && stopRoom != null: stopRoom(); break;
                default: throw new InvalidOperationException("當前房間狀態不支援此操作。");
            }
            callback(new(true, "已處理房間操作。"));
            return;
        }
        if (command.action is "createRoom" or "joinRoom" or "leaveRoom")
        {
            var mp = Plugin.Multiplayer;
            if (mp == null || !CanManageRooms || mp.InSession != (command.action == "leaveRoom"))
                throw new InvalidOperationException("房間狀態已變化。請在旅館建立或加入房間。");
            if (command.action == "leaveRoom")
            {
                mp.LeaveSession();
                if (game.World.Map.IsInInstance) game.Leave();
                callback(new(true, "已退出房間。"));
                return;
            }
            mp.SetRoomAlias(command.playerAlias);
            var options = command.roomOptions;
            if (command.action == "createRoom")
            {
                if (mp.CreateRoom(options?.address, options?.port ?? 0, options?.portMapping) is { } error) throw new InvalidOperationException(error);
            }
            else if (LanInvite.TryParse(options?.invite, out var lan)) mp.JoinLan(lan!);
            else if (RoomInvite.TryRelayCode(options?.invite, out var code)) mp.JoinRelayRoom(code);
            else if (RoomInvite.TryParse(options?.invite ?? "", out var invite)) mp.JoinRoom(invite!);
            else throw new InvalidOperationException(PracticeFault.Invite.Message);
            callback(new(true, "房間連線請求已提交。"));
            return;
        }
        if (command.action == "setBriefing")
        {
            game.World.Teaching.BriefEnabled = command.enabled;
            Revision++;
            callback(new(true, command.enabled ? "個人機制簡述已開啟" : "個人機制簡述已關閉"));
            return;
        }
        if (command.action == "setLimitBreak")
        {
            var opts = command.limitBreakControl;
            if (Plugin.Multiplayer is { InSession: true, IsHost: false } guest)
            {
                guest.RequestLimitBreak(new(
                    opts?.units ?? (opts?.bars is { } guestBars ? (int)Math.Round(guestBars * 10000) : null),
                    opts?.locked, opts?.reserveForPlayer));
                Revision++;
                callback(new(true, "已向房主送出隊伍極限技設定，等待同步。"));
                return;
            }
            if (!WorldReady() || game.Mode == SessionMode.Peer || (Plugin.Multiplayer?.InSession == true && !Plugin.Multiplayer.IsHost))
                throw new InvalidOperationException("當前狀態不可手動調整極限技。");
            var lb = game.World.Party.LimitBreak;
            if (opts != null)
                lb.ApplyControl(opts.units ?? (opts.bars is { } bars ? (int)Math.Round(bars * 10000) : null),
                    opts.locked, opts.reserveForPlayer);
            Revision++;
            callback(new(true, $"極限技已更新：{lb.FilledBars}/{Math.Clamp((int)lb.AvailableBars, 1, 3)} 格" +
                (lb.Locked ? "（已鎖定）" : "") + (lb.BotUsageDisabled ? "（禁 AI 釋放）" : "")));
            return;
        }
        if (command.action == "setAiPresentation")
        {
            if (command.aiBonuses?.IsValid() != true) throw new InvalidOperationException("請檢查 AI 外觀設定。");
            var personal = Plugin.Config.ReadAiBonuses();
            personal.muteVoices = command.aiBonuses.muteVoices;
            Plugin.Config.SaveAiBonuses(personal);
            Revision++;
            callback(new(true, "已儲存本機 AI 語音設定。"));
            return;
        }
        if (command.action == "setAiBonuses")
        {
            if (command.aiBonuses?.IsValid() != true)
                throw new InvalidOperationException("請檢查 AI 增益設定。");
            if (Plugin.Multiplayer is { InSession: true } room)
            {
                if (!CanManageRooms) throw new InvalidOperationException("請等待房間連線就緒。");
                room.SetRoomAiBonuses(command.aiBonuses);
            }
            else
            {
                if (!CanSetLocalAiBonuses)
                    throw new InvalidOperationException("場地狀態已變化，請在旅館或小隊副本中調整 AI 設定。");
                Plugin.Config.SaveAiBonuses(command.aiBonuses);
            }
            Revision++;
            callback(new(true, $"已儲存 AI 設定，DPS +{Plugin.Config.AiDamageBonusPercent}%，治療量 +{Plugin.Config.AiHealingBonusPercent}%，全局減傷 {Plugin.Config.AiTankReductionPercent}%，治療優先級 {Plugin.Config.AiHealingPriority} 檔。"));
            return;
        }
        if (command.action == "setAutomaticMarks")
        {
            if (Plugin.Multiplayer is { InSession: true } marksRoom && (!CanManageRooms || !marksRoom.CanSetRoomAiBonuses))
                throw new InvalidOperationException("聯機自動標記僅限已連線的房主設定。");
            var previous = Plugin.Config.AutomaticMarks;
            Plugin.Config.AutomaticMarks = command.enabled;
            try { Plugin.Config.Save(); }
            catch
            {
                Plugin.Config.AutomaticMarks = previous;
                throw;
            }
            if (!command.enabled) game.World.Party.ClearAutomaticMarks();
            if (Plugin.Multiplayer is { InSession: true, IsHost: true } marksHost)
            {
                marksHost.Session.AutomaticMarks = command.enabled;
                marksHost.BroadcastLobbyState();
            }
            Revision++;
            callback(new(true, command.enabled ? "副本自動目標標記已開啟" : "副本自動目標標記已關閉"));
            return;
        }
        if (command.action == "setInvincible" && Plugin.Multiplayer is { InSession: true } protectionRoom)
        {
            if (!protectionRoom.SetMyProtection(command.enabled))
                throw new InvalidOperationException("請先連線房間並選擇自己的站位。");
            Revision++;
            callback(new(true, protectionRoom.IsHost ? command.enabled ? "自己和 AI 的無敵已開啟" : "自己和 AI 的無敵已關閉" : "已向房主同步個人無敵設定。"));
            return;
        }
        if (Plugin.Multiplayer is { InSession: true } connectedRoom)
        {
            var personal = command.action == "setPracticeOptions" ||
                command.action == "setTeaching" && Plugin.Game.Mode == SessionMode.Host;
            var shared = (command.action is "setCasterMobileCast" or "setAutomaticMarks") && connectedRoom.CanSetRoomAiBonuses;
            if (!personal && !shared) throw new InvalidOperationException("此操作需要房主權限或目前房間不支援。");
        }
        if (command.action is ("enter" or "start" or "jump" or "restart") && NativePetRetirementState.Capture().BlockReason is { } retirementBlock)
            throw new InvalidOperationException(retirementBlock);
        var changesRoster = command.action is "setPartySetup" or "setPlayerRole" or "setPracticeJob" ||
            command.action == "setNpc" && command.npc?.operation is "preset" or "job";
        if (game.Opening?.Requested == true && changesRoster)
            throw new InvalidOperationException("請先取消倒計時再修改隊伍或職業。");
        if (game.Opening is { Requested: false } && changesRoster)
        {
            var original = callback;
            callback = outcome =>
            {
                if (outcome.Succeeded)
                {
                    try { game.RefreshPreparedParty(); }
                    catch (InvalidOperationException error)
                    {
                        game.Reset();
                        outcome = new(false, "隊伍配置未能就位，請重新選擇練習起點。" + error.Message);
                    }
                }
                original(outcome);
            };
        }
        var duty = duties.Find(command.dutyId ?? "");
        switch (command.action)
        {
            case "enter":
                RequireAvailable(duty, command.phaseId, false);
                if (!duty!.OwnsCurrentSession)
                {
                    if (Natives.Zone.StartBlockedReason(out var settling) is { } blocked && settling == null)
                        throw new InvalidOperationException(blocked);
                }
                Await(callback, () => duty.OwnsCurrentSession && WorldReady(), done =>
                {
                    void Enter()
                    {
                        if (!duty.OwnsCurrentSession) combat?.CaptureBeforeEntry();
                        duty.Enter(command.phaseId, result =>
                        {
                            if (result.Succeeded) entryPreview = (command.dutyId ?? "", command.phaseId);
                            done(result);
                        });
                    }
                    if (!duty.OwnsCurrentSession && game.Zone == null &&
                        Natives.Zone.IsInInn() && !Natives.Zone.IsActive && Plugin.ObjectTable.LocalPlayer is { } player &&
                        player.ClassJob.RowId == 27 && player.Level >= 2 && !RegisteredCarbuncle(player.EntityId))
                    {
                        var actor = player.EntityId;
                        var territory = Plugin.ClientState.TerritoryType;
                        var wait = new SummonerEntryPreparation(DateTime.UtcNow);
                        bool Prepare() => wait.Advance(DateTime.UtcNow,
                            !Plugin.Multiplayer.IsConnected && game.Zone == null && !Natives.Zone.IsActive &&
                            Plugin.ClientState.TerritoryType == territory && Plugin.ObjectTable.LocalPlayer is { } local &&
                            local.EntityId == actor && local.ClassJob.RowId == 27,
                            () => RegisteredCarbuncle(actor), () => Natives.Zone.StartBlockedReason(out _) == null,
                            RequestInnCarbuncle, Enter);
                        if (!Prepare()) prepareSummonerEntry = Prepare;
                    }
                    else Enter();
                }, timeoutSeconds: 30);
                break;
            case "start": case "jump": case "restart":
                RequireAvailable(duty, command.phaseId, command.action != "restart");
                if (command.strategy != null && (command.action == "restart" ||
                    duty!.Describe().phases.FirstOrDefault(p => p.id == command.phaseId)?.strategy != command.strategy))
                    throw new InvalidOperationException("所選打法不適用於這個階段，請重新選擇。");
                if(practiceJob.OwnsActualMnk100&&practiceJob.ConfirmedMnk100==null)
                    throw new InvalidOperationException("Restore the changed MNK100 context before starting or changing a practice run.");
                if(practiceJob.OwnsActualDsr&&practiceJob.ConfirmedActualDsr==null)
                    throw new InvalidOperationException("Restore the changed actual DSR attributes before starting or changing a practice run.");
                if (!duty!.OwnsCurrentSession || !WorldReady()) throw new InvalidOperationException("Enter this duty and wait for native readiness first.");
                var omega = duty is Scenarios.Top.TopControlDuty { Numerical: true };
                var tea = duty is Scenarios.Tea.TeaControlDuty;
                if (omega && combat == null) throw new InvalidOperationException("絕歐戰鬥配置尚未就緒。");
                if (omega && game.ActiveScenario == null && PrepareTopEquipment(callback, () => Begin(command, callback))) return;
                if (tea && combat == null) throw new InvalidOperationException("絕亞戰鬥配置尚未就緒。");
                if (tea && game.ActiveScenario == null && PrepareTeaEquipment(callback, () => Begin(command, callback))) return;
                var entryId = command.action == "restart" ? duty.CurrentPhaseId : command.phaseId;
                if (command.dutyId == "fru" && entryId?.StartsWith(nameof(Scenarios.Fru.Encounter.FruEncounterScenario), StringComparison.Ordinal) == true &&
                    (practiceJob.EffectiveLevel != 100 || practiceJob.EffectiveJob != EdenEquippedJob()))
                    throw new InvalidOperationException("伊甸階段練習需要有戰鬥配置的 100 級主控。請在旅館裝備對應套裝，進場後選擇該職業的 100 級配置。");
                var training = command.dutyId == "training";
                if (training)
                {
                    if (combat == null || practiceJob.Active && practiceJob.ConfirmedProfile == null && practiceJob.ConfirmedMnk100 == null)
                        throw new InvalidOperationException("木人戰鬥配置尚未就緒，請重新選擇練習職業。");
                    if (PrepareTrainingEquipment(command, duty.CurrentPhaseId, entryId, callback)) return;
                    if (!practiceJob.Active && !Scenarios.Training.Training100Scenario.Supports((uint)practiceJob.EffectiveJob, practiceJob.EffectiveLevel))
                        throw new InvalidOperationException("請使用已支援的 100 級戰鬥職業，或在準備階段選擇 80 級或 90 級練習配裝。");
                }
                var requiresPlayerCombat = command.dutyId == "dragonsong";
                if (requiresPlayerCombat)
                {
                    if (combat == null) throw new InvalidOperationException("Dragonsong player combat is unavailable.");
                    if (!practiceJob.Active)
                    {
                        if (game.ActiveScenario != null || !PracticeJobInputIdle())
                            throw new InvalidOperationException("Re-enter Dragonsong in ready state before initializing player damage.");
                        if (!combat.HasActualDsrCapture && combat.EntryPreset is { } preset)
                        {
                            var actor = Natives.BattleCharas.LocalPlayer;
                            if (!preset.Matches(actor.EntityId, actor.ClassJob, CombatEquipmentReader.ReadIdentity()))
                                throw new InvalidOperationException("進場後職業或裝備已變化，請重新進入場地。");
                            Begin(new() { action = "setPracticeJob", dutyId = command.dutyId,
                                playerJob = (int)preset.Job, playerLevel = 90 }, prepared =>
                            {
                                if (!prepared.Succeeded) { callback(prepared); return; }
                                if (practiceJob.ConfirmedProfile?.JobId != preset.Job)
                                { callback(new(false, "無法確認當前職業的 90 級練習配裝。")); return; }
                                try { Begin(command, callback); }
                                catch (InvalidOperationException error) { callback(new(false, error.Message)); }
                            });
                            return;
                        }
                        (Core.Native.Interfaces.Natives.UserActions as Core.UserActions.UserActions)?.CancelPendingForPracticeJob();
                        practiceJob.ApplyActualDsr(combat.ActualDsrCapture, combat.ConfiguredAttributeParty);
                        Revision++;
                    }
                    combat.PrepareDragonsongRun();
                }
                if ((requiresPlayerCombat || command.dutyId == "fru") && playerAiRequested &&
                    combat is { PlayerAiEnabled: false, CanEnablePlayerAi: true })
                {
                    combat.ConfigurePlayerAi(true);
                    Revision++;
                }
                Await(outcome =>
                {
                    if (outcome.Succeeded)
                    {
                        entryPreview = null;
                        if (game.Opening == null) victoryReturn.Start(game.LastRun, game.Mode, command.action, command.dutyId, command.phaseId);
                        else selectedStart = (command.action, command.dutyId ?? "", command.phaseId);
                    }
                    callback(outcome);
                }, () => duty.OwnsCurrentSession && (game.Opening != null || game.ActiveScenario != null &&
                        (!requiresPlayerCombat || combat!.DragonsongPlayerReady) && (!training || combat!.TrainingPlayerReady)),
                    done => { if (duty is Scenarios.Dragonsong.DragonsongControlDuty dsr)
                        {
                            if (command.action == "restart") dsr.Restart(command.seed, command.dragonsongTargets, done, command.rerollOnRetry);
                            else dsr.Start(command.phaseId, command.seed, command.dragonsongTargets, done, command.rerollOnRetry);
                        }
                        else if (command.action == "start") duty.Start(command.phaseId, command.seed, done);
                        else if (command.action == "jump") duty.Jump(command.phaseId, command.seed, done);
                        else duty.Restart(command.seed, done); });
                break;
            case "leave":
                Await(callback, () => game.Zone == null && ZoneControl.Current?.IsContained != true && NativePetRetirementState.Capture().Clear,
                    done => { game.Leave(); done(new(true, "The original world and transport were restored.")); }, timeoutSeconds: 75);
                break;
            case "reset":
                if (!WorldReady() || game.Mode != SessionMode.Local || game.ActiveScenario == null && game.Opening == null)
                    throw new InvalidOperationException("當前沒有正在進行的本地練習。");
                Await(callback, () => WorldReady() && game.ActiveScenario == null && game.Opening == null,
                    done => { game.Reset(); done(new(true, "已結束當前輪次並返回場地準備狀態。")); }, timeoutSeconds: 10);
                break;
            case "setRetrySeed":
                if (duty?.OwnsCurrentSession != true || !game.SetRetrySeed(command.seed))
                    throw new InvalidOperationException("當前沒有可更改種子的本地練習。");
                Revision++;
                callback(new(true, command.seed == 0 ? "下次重試將隨機點名。" : $"下次重試已固定種子 {command.seed}。"));
                break;
            case "setPracticeOptions":
                if (command.practiceOptions is not { } opts)
                    throw new InvalidOperationException("缺少練習參數配置。");
                var wasSuppressBgm = Plugin.Config.SuppressBgm;
                var wasLogging = Plugin.Config.EnableEventLogging;
                Plugin.Config.SuppressBgm = opts.suppressBgm;
                Plugin.Config.EnableMechanicResultMarks = opts.mechanicMarks;
                Plugin.Config.EnableTankMitigation = opts.tankMitigation;
                Plugin.Config.CastInterruptThreshold = float.IsFinite(opts.slidecastWindow) ? Math.Clamp(opts.slidecastWindow, 0f, 0.5f) : 0.5f;
                Plugin.Config.SpectatorCamera = opts.spectatorCamera;
                Plugin.Config.SpectatorDistance = float.IsFinite(opts.spectatorDistance) ? Math.Clamp(opts.spectatorDistance, 0f, 80f) : 0f;
                Plugin.Config.SpectatorPitch = float.IsFinite(opts.spectatorPitch) ? Math.Clamp(opts.spectatorPitch, -1.45f, -0.05f) : -0.6f;
                Plugin.Config.SafeMode = opts.safeMode;
                Plugin.Config.OpenSimMenuOnInn = opts.openOnInn;
                Plugin.Config.EnableEventLogging = opts.eventLogging;
                Plugin.Config.EnableEdenDevelopmentPractice = opts.edenFullPractice;
                Plugin.Config.ReturnAfterVictory = opts.returnAfterVictory;
                Plugin.Config.Save();
                if (wasLogging != opts.eventLogging && Plugin.LogManager != null)
                {
                    if (opts.eventLogging) Plugin.LogManager.Open();
                    else Plugin.LogManager.Close();
                }
                if (game.World.Map.IsInInstance && wasSuppressBgm != opts.suppressBgm)
                {
                    if (opts.suppressBgm) game.World.FadeOutBgm(0.3f);
                    else if (game.ActiveScenario is { Phase.Bgm: > 0 } runningScenario) game.World.PlayBgm(runningScenario.Phase.Bgm, 0f);
                }
                Revision++;
                callback(new(true, "練習參數已即時更新。"));
                break;
            case "setStrategy":
                if (command.dutyId is not ("dragonsong" or "fru") || string.IsNullOrWhiteSpace(command.strategy))
                    throw new InvalidOperationException("請選擇副本和攻略。");
                if (Plugin.Multiplayer?.InSession == true && Plugin.Multiplayer.IsHost != true)
                    throw new InvalidOperationException("房間中的攻略由房主選擇。");
                if (command.dutyId == "dragonsong" && command.strategy == PracticeStrategies.DragonsongCurrentLegacy)
                    command.strategy = PracticeStrategies.DragonsongCurrent;
                if (!PracticeStrategies.Choices(command.dutyId).Contains(command.strategy))
                    throw new InvalidOperationException("所選攻略不適用於這個副本。");
                PracticeStrategyRuntime.Save(command.dutyId, command.strategy);
                if (command.dutyId == "dragonsong" && game.Zone == AnoMech.Scenarios.Dragonsong.DragonsongZone.Instance ||
                    command.dutyId == "fru" && game.Zone == AnoMech.Scenarios.Fru.FruZone.Instance)
                    game.World.Waymarks.ReplaceForStrategy();
                Revision++;
                callback(new(true, "已選擇攻略 " + command.strategy + "。"));
                break;
            case "setTeaching":
                if (!WorldReady() || game.Mode is not (SessionMode.Local or SessionMode.Host)) throw new InvalidOperationException("請先進入本地練習場地。");
                game.World.Teaching.Enabled = command.enabled;
                Revision++;
                callback(new(true, command.enabled ? "機制教學已開啟" : "機制教學已關閉"));
                break;
            case "setPresentation":
                if (!WorldReady() || game.Mode != SessionMode.Local || Plugin.Presentation is not { } presentation)
                    throw new InvalidOperationException("請先進入本地練習場地。");
                presentation.Configure(command.playerAlias, command.enabled);
                Revision++;
                callback(new(true, presentation.Status));
                break;
            case "setInvincible":
                game.GodMode = command.enabled;
                if (command.enabled) game.ApplyPracticeProtection();
                callback(new(game.GodMode == command.enabled, command.enabled ? "無敵練習已開啟" : "無敵練習已關閉"));
                break;
            case "setCasterMobileCast":
                Plugin.Config.CasterAiMobileCast = command.enabled;
                Plugin.Config.Save();
                Revision++;
                callback(new(Plugin.Config.CasterAiMobileCast == command.enabled,
                    command.enabled ? "法系 AI 移動施法已開啟" : "法系 AI 移動施法已關閉"));
                break;
            case "setSpeed":
                if (!float.IsFinite(command.speed) || command.speed < .1f || command.speed > 3f) throw new ArgumentOutOfRangeException(nameof(command.speed), "Mechanic speed must be between 0.1 and 3.");
                game.EventTimeScale = command.speed;
                callback(new(true, "Mechanic clock speed updated; native animation speed is unchanged."));
                break;
            case "setPlayerAi":
                if (combat == null || command.enabled && (completed != null || !WorldReady()))
                    throw new InvalidOperationException("Wait for the ready local practice arena before enabling player AI.");
                combat.ConfigurePlayerAi(command.enabled);
                playerAiRequested = command.enabled;
                Revision++;
                callback(new(true, "Player AI updated for this local practice instance."));
                break;
            case "setNpc": SetNpc(command.npc, callback); break;
            case "setPartySetup":
                if (completed != null || !WorldReady() || game.ActiveScenario != null || game.Mode != SessionMode.Local || duty?.OwnsCurrentSession != true)
                    throw new InvalidOperationException("請在對應副本準備就緒時應用配隊。");
                NpcControlService.For(game).SetPartySetup(command);
                Revision++;
                callback(new(true, "已儲存，下次開場使用所選隊友和舞伴。"));
                break;
            case "setPlayerRole":
                if (completed != null || !WorldReady()) throw new InvalidOperationException("Wait for ready state before selecting the player seat.");
                NpcControlService.For(game).ConfigurePlayerRole(command.role);
                Revision++;
                callback(new(true, "Player seat saved for next Start/Restart; the local player's job is unchanged."));
                break;
            case "setActualDsrAttributes":
            case "setActualDsrPartyAttributes":
                if(completed!=null||!WorldReady()||game.Mode!=SessionMode.Local||game.ActiveScenario!=null||combat?.IsDsrAttributeWorld!=true||!PracticeJobInputIdle())
                    throw new InvalidOperationException("Select actual DSR attributes in the ready local DSR or training world.");
                (Core.Native.Interfaces.Natives.UserActions as Core.UserActions.UserActions)?.CancelPendingForPracticeJob();
                practiceJob.ApplyActualDsr(combat.ActualDsrCapture,command.action=="setActualDsrPartyAttributes"?combat.ConfiguredAttributeParty:null);Revision++;
                callback(new(true,System.Text.Json.JsonSerializer.Serialize(practiceJob.CaptureSnapshot(),ControlJson.Options)));
                break;
            case "equipPracticeGearset":
                EquipPracticeGearset(command, callback);
                break;
            case "setPracticeJob":
                if (game.Zone == Scenarios.Top.TopZone.Instance && command.playerLevel != 90)
                    throw new InvalidOperationException("絕歐只支援 90 級裝等 635 練習配裝。");
                if (game.Zone == Scenarios.Tea.TeaZone.Instance && command.playerLevel != 80)
                    throw new InvalidOperationException("絕亞只支援 80 級裝等 475 練習配裝。");
                if (game.Zone != Scenarios.Tea.TeaZone.Instance && command.playerLevel == 80 && duties.Active is not Scenarios.Training.TrainingControlDuty)
                    throw new InvalidOperationException("當前場地不支援 80 級練習配裝。");
                if (command.playerLevel == 100 && command.playerJob > 0 && command.playerJob == EdenEquippedJob())
                {
                    if (completed != null || !WorldReady() || game.Mode != SessionMode.Local ||
                        game.ActiveScenario != null || !PracticeJobInputIdle())
                        throw new InvalidOperationException("請在絕伊甸場地準備就緒、技能佇列空閒時選擇 100 級職業。");
                    if (practiceJob.Active)
                    {
                        (Natives.UserActions as Core.UserActions.UserActions)?.CancelPendingForPracticeJob();
                        practiceJob.Restore();
                    }
                    if (practiceJob.EffectiveLevel != 100 || practiceJob.EffectiveJob != command.playerJob)
                        throw new InvalidOperationException("當前裝備職業與所選絕伊甸職業不一致。");
                    Revision++;
                    callback(new(true, "已選用當前裝備職業的絕伊甸 100 級配置。"));
                    break;
                }
                var actual100=command.playerJob==20&&command.playerLevel==100;
                if (completed != null || !WorldReady() || game.Mode != SessionMode.Local || game.ActiveScenario != null ||
                    (command.playerLevel is not (80 or 90) && !actual100) || command.playerJob != 0 && Core.Combat.CombatJobCatalog.Find((uint)command.playerJob) == null || !PracticeJobInputIdle())
                    throw new InvalidOperationException("Select a reviewed practice level-80/i475 or level-90 profile, or actual current-equipment MNK100 profile in the ready local duty.");
                if (command.playerJob == 27 && command.playerLevel is 80 or 90 &&
                    (game.Zone == Scenarios.Dragonsong.DragonsongZone.Instance || game.Zone == Scenarios.Top.TopZone.Instance ||
                     game.Zone == Scenarios.Tea.TeaZone.Instance) &&
                    !RegisteredCarbuncle(Natives.BattleCharas.LocalPlayer.EntityId))
                    throw new InvalidOperationException("當前角色的寵物欄沒有登記寶石獸。請返回旅館，換上召喚師套裝，再點選進入場地；控制臺會先召喚寶石獸。");
                if(actual100)
                {
                    (Core.Native.Interfaces.Natives.UserActions as Core.UserActions.UserActions)?.CancelPendingForPracticeJob();
                    practiceJob.ApplyActualMnk100();Revision++;
                    callback(new(true,System.Text.Json.JsonSerializer.Serialize(practiceJob.CaptureSnapshot(),ControlJson.Options)));
                    break;
                }
                if (command.playerJob != 0 && !practiceJob.CanApply((uint)command.playerJob, command.playerLevel, out var rejection))
                    throw new InvalidOperationException(rejection);
                if (command.playerJob == 0)
                {
                    (Core.Native.Interfaces.Natives.UserActions as Core.UserActions.UserActions)?.CancelPendingForPracticeJob();
                    practiceJob.Restore();
                    if (game.Zone == Scenarios.Top.TopZone.Instance) topJob = null;
                    if (game.Zone == Scenarios.Tea.TeaZone.Instance) teaJob = null;
                    Revision++;
                    callback(new(true, System.Text.Json.JsonSerializer.Serialize(practiceJob.CaptureSnapshot(), ControlJson.Options)));
                    break;
                }
                var preparedWorld = game.World;
                var preparedZone = game.Zone;
                Await(callback, () => true, _ =>
                {
                    practiceJob.BeginWeaponPreparation((uint)command.playerJob, command.playerLevel);
                    practiceJobCommand = new(
                        () => ReferenceEquals(game.World, preparedWorld) && ReferenceEquals(game.Zone, preparedZone) &&
                            WorldReady() && game.Mode == SessionMode.Local && game.ActiveScenario == null && PracticeJobInputIdle(),
                        practiceJob.PollWeaponPreparation,
                        () =>
                        {
                            (Core.Native.Interfaces.Natives.UserActions as Core.UserActions.UserActions)?.CancelPendingForPracticeJob();
                            var equipment = duties.Active switch
                            {
                                Scenarios.Top.TopControlDuty top => top.PracticeEquipment((uint)command.playerJob),
                                Scenarios.Tea.TeaControlDuty teaDuty => teaDuty.PracticeEquipment((uint)command.playerJob),
                                Scenarios.Training.TrainingControlDuty when command.playerLevel == 80 =>
                                    Core.Combat.CombatGear475.For((uint)command.playerJob, [(uint)command.playerJob]),
                                _ => null
                            };
                            practiceJob.CommitWeaponPreparation(equipment);
                            if (game.Zone == Scenarios.Top.TopZone.Instance) topJob = (uint)command.playerJob;
                            if (game.Zone == Scenarios.Tea.TeaZone.Instance) teaJob = (uint)command.playerJob;
                            Revision++;
                        },
                        practiceJob.CancelWeaponPreparation,
                        () => System.Text.Json.JsonSerializer.Serialize(practiceJob.CaptureSnapshot(), ControlJson.Options));
                }, timeoutSeconds: 7);
                break;
            case "validatePracticeCure":
                callback(new(true, System.Text.Json.JsonSerializer.Serialize(ValidatePracticeCure(), ControlJson.Options)));
                return;
            case "validatePracticeAction":
                callback(new(true, System.Text.Json.JsonSerializer.Serialize(ValidatePracticeAction(), ControlJson.Options)));
                break;
            case "validatePracticeJobInput":
                callback(new(true, System.Text.Json.JsonSerializer.Serialize(ValidatePracticeJobInput(), ControlJson.Options)));
                break;
            case "validatePracticeBarrageBuff":
            case "validatePracticeBarrageShot":
                callback(new(true, System.Text.Json.JsonSerializer.Serialize(ValidatePracticeBarrage(command.action=="validatePracticeBarrageShot"), ControlJson.Options)));
                break;
            case "validatePracticeJobSupport":
                callback(new(true, System.Text.Json.JsonSerializer.Serialize(ValidatePracticeJobSupport(command.playerActionId,command.playerActionTarget), ControlJson.Options)));
                break;
            case "validatePracticeJobGround":
                callback(new(true, System.Text.Json.JsonSerializer.Serialize(ValidatePracticeJobGround(command.playerActionId), ControlJson.Options)));
                break;
            case "validatePracticeAdlo":
                callback(new(true,System.Text.Json.JsonSerializer.Serialize(ValidatePracticeAdloquium(),ControlJson.Options)));
                break;
            case "validateAllJobs":
                if (completed != null || game.Zone != null || combat == null) throw new InvalidOperationException("All-job validation requires idle local runtime.");
                callback(new(true, System.Text.Json.JsonSerializer.Serialize(combat.ValidateAllJobEngines(), ControlJson.Options)));
                break;
            case "armCalibration": case "stopCalibration":
                callback(calibration?.Execute(command.action) ?? new(false, "Calibration is unavailable."));
                break;
            case "refreshCombatProfile":
                callback(combat?.RefreshProfile()??new(false,"Combat profile capture is unavailable."));
                break;
            case "armEncounterIncomingReference":
                if (completed != null || combat?.CanArmEncounterIncomingReference != true)
                    throw new InvalidOperationException("A fresh early unprotected owned P1 run is required for the explicit incoming reference.");
                callback(new(true, System.Text.Json.JsonSerializer.Serialize(combat.ArmEncounterIncomingReference(), ControlJson.Options)));
                break;
            case "configureNextRunNpcAi":
                if (completed != null || combat?.CanConfigureNextRunNpcAi != true)
                    throw new InvalidOperationException("Configure party AI in the ready local world before starting a run.");
                callback(new(true, System.Text.Json.JsonSerializer.Serialize(combat.ConfigureNextRunNpcAi(command.enabled), ControlJson.Options)));
                break;
            case "configureNextRunDirectHits":
                if (completed != null || combat?.CanConfigureNextRunDirectHits != true)
                    throw new InvalidOperationException("Configure direct-hit numerical settlement before starting a run.");
                callback(new(true, System.Text.Json.JsonSerializer.Serialize(combat.ConfigureNextRunDirectHits(command.enabled), ControlJson.Options)));
                break;
            case "validateNpcHealing":
                if (completed != null || combat?.CanValidateNpcHealing != true)
                    throw new InvalidOperationException("The controlled NPC healing validation is unavailable in the current runtime state.");
                var validation = combat.ValidateNpcHealingReference();
                callback(new(true, System.Text.Json.JsonSerializer.Serialize(validation, ControlJson.Options)));
                break;
            case "validateHealerBarrier":
                if(completed!=null||combat?.CanValidateNpcHealing!=true)
                    throw new InvalidOperationException("The controlled healer barrier fixture is unavailable in the current runtime state.");
                callback(new(true,System.Text.Json.JsonSerializer.Serialize(combat.ValidateHealerBarrierReference(),ControlJson.Options)));
                break;
            case "validateNpcDefense":
                if (completed != null || combat?.CanValidateNpcDefense != true)
                    throw new InvalidOperationException("The controlled NPC defense validation is unavailable in the current runtime state.");
                var defenseValidation = combat.ValidateNpcDefenseReference();
                callback(new(true, System.Text.Json.JsonSerializer.Serialize(defenseValidation, ControlJson.Options)));
                break;
            default: throw new InvalidOperationException("Unsupported control command.");
        }
    }

    private static void RequireAvailable(IControlDuty? duty, string phaseId, bool phaseRequired)
    {
        var info = duty?.Describe();
        if (info?.available != true) throw new InvalidOperationException("This duty is not available for execution; inspect its validation status.");
        if (phaseRequired && !info.phases.Any(p => p.id == phaseId && p.available)) throw new InvalidOperationException("The requested phase preset is unavailable.");
    }

    private static bool RegisteredCarbuncle(uint owner) =>
        Natives.BattleCharas is ICombatPetCommandContext pets && pets.ReadPetCommandContext(owner).LocalSummonerBuddyListed == true;

    private static unsafe void RequestInnCarbuncle()
    {
        const uint summon = 25798;
        var player = Plugin.ObjectTable.LocalPlayer;
        var actions = ActionManager.Instance();
        if (player == null || actions == null || actions->ActionQueued || player.IsCasting ||
            ActionManager.Addresses.GetActionStatus.Value == 0 || ActionManager.Addresses.UseAction.Value == 0 ||
            actions->GetActionStatus(ActionType.Action, summon, player.GameObjectId) != 0 ||
            !actions->UseAction(ActionType.Action, summon, player.GameObjectId))
            throw new InvalidOperationException("客戶端當前無法施放「寶石獸召喚」。請在旅館完成召喚，再進入練習。");
    }

    private bool WorldReady() => game.ZoneReady;

    // Lobby names can be real character names. Only export the practice seat for remote actors.
    private SimCharacter[] Actors() => game.World.Party.AllMembers().Concat(game.World.Children.OfType<SimCharacter>())
        .Where(a => a.Proxy is { Exists: true }).Distinct().Take(128).ToArray();
    private static string Id(SimCharacter actor) => "actor:" + actor.EntityId.ToString("X8");
    private void SetNpc(NpcSettings? settings, Action<ControlOutcome> callback)
    {
        if (settings == null || !WorldReady()) throw new InvalidOperationException("An owned NPC and a ready local duty are required.");
        if (settings.operation is "preset" or "job")
        {
            var role = settings.role;
            if (!string.IsNullOrEmpty(settings.id))
            {
                var member = Actors().SingleOrDefault(a => Id(a) == settings.id) as SimPartyNpc
                    ?? throw new InvalidOperationException("The selected party bot is no longer owned by this run.");
                if (role >= 0 && role != (int)member.Role) throw new InvalidOperationException("The requested seat does not match the selected party bot.");
                role = (int)member.Role;
            }
            NpcPresetChange? change = null;
            Await(callback, () => change?.IsObserved == true, done =>
            {
                Revision++;
                change = NpcControlService.For(game).Configure(role, settings.presetId, settings.classJob);
                done(new(true, change.Message));
            });
            return;
        }
        var actor = Actors().SingleOrDefault(a => Id(a) == settings.id && a is SimNpc and not SimNetworkPuppet);
        if (actor?.Proxy is not { Exists: true } proxy) throw new InvalidOperationException("The NPC is no longer owned by the current run.");
        if (settings.operation == "ai")
        {
            if (actor is not SimPartyNpc bot) throw new InvalidOperationException("Only a party bot has a controllable AI setting.");
            bot.AiEnabled = settings.enabled;
            bot.StopMoving();
            callback(new(bot.AiEnabled == settings.enabled, "Party bot AI setting applied; forced mechanic motion remains active."));
            return;
        }
        if (actor is SimPartyNpc { AiEnabled: true }) throw new InvalidOperationException("Disable this bot's AI before manually moving or rotating it.");
        if (settings.operation == "move")
        {
            var position = new Vector3(settings.x, settings.y, settings.z);
            if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z)
                || MathF.Abs(position.X) > 10000 || MathF.Abs(position.Y) > 10000 || MathF.Abs(position.Z) > 10000)
                throw new ArgumentOutOfRangeException(nameof(settings), "Invalid scenario-local position.");
            var id = actor.EntityId;
            var nativePosition = game.World.Coordinates.ToGlobal(position);
            Await(callback, () => actor.EntityId == id && actor.Proxy is { Exists: true } current && Vector3.Distance(current.Position, nativePosition) < .1f,
                done => { actor.SetPosition(position); done(new(true, "NPC scenario-local position observed.")); });
        }
        else if (settings.operation == "rotate")
        {
            if (!float.IsFinite(settings.rotation) || MathF.Abs(settings.rotation) > MathF.PI * 2) throw new ArgumentOutOfRangeException(nameof(settings.rotation));
            var id = actor.EntityId;
            Await(callback, () => actor.EntityId == id && actor.Proxy is { Exists: true } current && MathF.Abs(MathF.IEEERemainder(current.Rotation - settings.rotation, MathF.PI * 2)) < .05f,
                done => { actor.SetRotation(settings.rotation); done(new(true, "NPC world rotation observed.")); });
        }
        else throw new InvalidOperationException("This NPC operation is not implemented. Arbitrary model/HP/target and action changes are unavailable; select a standard opening preset for job and appearance changes.");
    }

    internal static bool DutyComplete(Scenarios.IScenario? scenario, SessionStatus? result) => scenario switch
    {
        Scenarios.Dragonsong.DragonsongRun { FinalVictory: true } => result == SessionStatus.Succeeded,
        Scenarios.Dsr.DsrScenario { Encounter.Cleared: true } => true,
        Scenarios.Fru.Encounter.FruEncounterScenario { CanComplete: true } => result == SessionStatus.Succeeded,
        Scenarios.Top.TopRun { P6.Cleared: true } => result == SessionStatus.Succeeded,
        Scenarios.ActionLab.ActionLabScenario { CanComplete: true } => result is SessionStatus.Succeeded or SessionStatus.CompletedWithMistake,
        _ => false,
    };

    internal bool RoomLobbyReady(MultiplayerManager mp) => CanManageRooms && !mp.PreparingRoomMapping && mp.SessionCode != null && mp.IsConnected &&
        (mp.IsHost || mp.EverHeardFromHost) && !mp.LobbyLocked;

    internal static string RoomDetail(MultiplayerManager mp) => mp.ConnectionError ?? mp.SessionEndReason ??
        (mp.InSession && !mp.IsHost && mp.Session.Names.ContainsKey(mp.Session.HostId) && mp.IsVersionMismatched(mp.Session.HostId)
            ? "與房主的外掛構建不匹配。請全隊用同一份安裝包更新並重啟遊戲。"
            : mp.StartCheckFailureReason ?? mp.StartWaitingOn ?? mp.RunEndReason ?? "");

    public void RequestRaidbossEvents() => game.World.Raidboss.Request();
    public PracticeActPage? ReadActHits(string? pull, int next) => actJournal.Read(pull, next);

    internal static RoomMemberSnapshot[] CaptureRoomRoster(MultiplayerSession session, Guid self, Func<Guid, bool> disconnected)
        => session.Names.Select(pair => new RoomMemberSnapshot
        {
            alias = RoomAlias.FromPeer(pair.Value), host = pair.Key == session.HostId, self = pair.Key == self,
            job = session.JobOf(pair.Key), seat = (int?)session.RoleOf(pair.Key) ?? -1,
            ai = session.DebugBots.Contains(pair.Key), disconnected = disconnected(pair.Key)
        }).ToArray();

    private bool reportedActiveReadinessLoss;

    public RuntimeSnapshot Capture()
    {
        ObserveIdentity();
        var active = duties.Active;
        var catalog = duties.Describe();
        var retirements = NativePetRetirementState.Capture();
        var zone = Natives.Zone;
        bool playingCards = CardRoomActive?.Invoke() == true;
        var entryBlock = playingCards ? "請先在遊戲大廳離開鬥地主牌室，再進行練習。" :
            retirements.BlockReason ?? (game.Zone == null ? zone.StartBlockedReason(out _) ?? "" : "");
        var capabilities = new List<string> { "command.leave", "command.setInvincible", "command.setCasterMobileCast", "command.setAutomaticMarks", "command.setPracticeOptions" };
        if (completed == null && WorldReady() && game.Mode == SessionMode.Local && (game.ActiveScenario != null || game.Opening != null)) capabilities.Add("command.reset");
        if (WorldReady() && (game.Mode == SessionMode.Local || game.Mode == SessionMode.Host)) capabilities.Add("command.setTeaching");
        if (completed == null && game.CanSetRetrySeed) capabilities.Add("command.setRetrySeed");
        if (WorldReady() && game.Mode == SessionMode.Local && Plugin.Presentation != null) capabilities.Add("command.setPresentation");
        if (Plugin.Multiplayer?.InSession != true &&
            (combat?.PlayerAiEnabled == true || completed == null && WorldReady() && combat?.CanEnablePlayerAi == true))
            capabilities.Add("command.setPlayerAi");
        if (calibration != null && Plugin.ClientState.IsLoggedIn && game.Zone == null && ZoneControl.Current?.IsContained != true)
            capabilities.AddRange(["command.armCalibration", "command.stopCalibration"]);
        if (combat != null && Plugin.ClientState.IsLoggedIn && game.Zone == null && ZoneControl.Current?.IsContained != true)
            capabilities.Add("command.refreshCombatProfile");
        if (completed == null && combat?.CanConfigureNextRunNpcAi == true)
            capabilities.Add("command.configureNextRunNpcAi");
        if (completed == null && combat?.CanConfigureNextRunDirectHits == true)
            capabilities.Add("command.configureNextRunDirectHits");
        if(completed==null&&WorldReady()&&game.Mode==SessionMode.Local&&game.ActiveScenario==null&&combat?.IsDsrAttributeWorld==true&&combat.HasActualDsrCapture&&!practiceJob.Active)
            capabilities.AddRange(["command.setActualDsrAttributes","command.setActualDsrPartyAttributes"]);
        if (completed == null && combat?.CanArmEncounterIncomingReference == true)
            capabilities.Add("command.armEncounterIncomingReference");
        if (completed == null && combat?.CanValidateNpcHealing == true)
            capabilities.Add("command.validateNpcHealing");
        if (completed == null && combat?.CanValidateNpcDefense == true)
            capabilities.Add("command.validateNpcDefense");
        if (completed == null && combat?.CanValidateNpcHealing == true)
            capabilities.Add("command.validateHealerBarrier");
        if (CanValidatePracticeAction) capabilities.Add("command.validatePracticeAction");
        if (CanValidatePracticeJobInput) capabilities.Add("command.validatePracticeJobInput");
        if (CanValidateBarrageBuff) capabilities.Add("command.validatePracticeBarrageBuff");
        if (CanValidateBarrageShot) capabilities.Add("command.validatePracticeBarrageShot");
        if (CanValidatePracticeJobSupport) capabilities.Add("command.validatePracticeJobSupport");
        if (CanValidatePracticeJobSupport) capabilities.Add("command.validatePracticeJobGround");
        if (CanValidatePracticeCure) capabilities.Add("command.validatePracticeCure");
        if (CanValidatePracticeAdloquium) capabilities.Add("command.validatePracticeAdlo");
        if (completed == null && game.Zone == null && combat != null) capabilities.Add("command.validateAllJobs");
        if (catalog.Any(d => d.available) && entryBlock.Length == 0) capabilities.Add("command.enter");
        capabilities.Add("command.setStrategy");
        capabilities.Add(ControlContract.PracticeStrategyFeature);
        if (zone is not UnavailablePracticeZone && catalog.Any(d => d.available && d.phases.Any(p => p.available)))
            capabilities.AddRange(["command.start", "command.restart", "command.jump"]);
        if (WorldReady() && Actors().Any(a => a is SimNpc and not SimNetworkPuppet)) capabilities.AddRange(["command.setNpc", "npc.move", "npc.rotate"]);
        if (WorldReady() && Actors().Any(a => a is SimPartyNpc)) capabilities.Add("npc.ai");
        if (WorldReady() && game.Mode == SessionMode.Local && game.ActiveScenario == null && game.Opening?.Requested != true)
        {
            if (completed == null && NpcControlService.For(game).SupportsPartySetup) capabilities.Add("command.setPartySetup");
            if (completed == null) capabilities.Add("command.setPlayerRole");
            if (completed == null) capabilities.Add("command.setPracticeJob");
            if (!capabilities.Contains("command.setNpc")) capabilities.Add("command.setNpc");
            if (NpcControlService.For(game).FixedDpsPractice) capabilities.Add("party.fixedDpsSeats");
            else capabilities.Add("npc.preset");
        }
        var innSets = completed == null && entryBlock.Length == 0 ? InnGearsets() : [];
        if (innSets.Length > 0) capabilities.Add("command.equipPracticeGearset");
        if (Plugin.Multiplayer?.InSession == true) capabilities.Clear();
        if (game.CountingDown) capabilities.Add(ControlContract.CountingDown);
        else if (game.Opening != null) capabilities.Add(ControlContract.WaitingForPull);
        capabilities.AddRange([ControlContract.BriefingFeature, ControlContract.LastRunFeature, ControlContract.LimitBreakControlFeature,
            ControlContract.DragonsongTargetsFeature, ControlContract.PartyAssistsFeature, "command.setBriefing"]);
        var canAdjustLb = WorldReady() && game.Mode != SessionMode.Peer && (Plugin.Multiplayer?.InSession != true || Plugin.Multiplayer.IsHost)
            || Plugin.Multiplayer is { InSession: true } lbRoom && lbRoom.CanAdjustLimitBreak;
        if (canAdjustLb) capabilities.Add("command.setLimitBreak");
        capabilities.Add(PracticeActPage.Feature);
        var aiBonuses = Plugin.Multiplayer?.InSession == true ? Plugin.Multiplayer.Session.AiBonuses?.Copy()
            : CanSetLocalAiBonuses ? Plugin.Config.ReadAiBonuses() : Plugin.Config?.ReadAiBonuses();
        if (aiBonuses != null)
        {
            capabilities.Add(ControlContract.AiBonusesFeature);
            capabilities.Add(ControlContract.GlobalReductionFeature);
            capabilities.Add("command.setAiPresentation");
            aiBonuses.muteVoices = Plugin.Config.MuteAiVoices;
            if (Plugin.Multiplayer?.InSession != true || CanManageRooms && Plugin.Multiplayer.CanSetRoomAiBonuses)
                capabilities.Add("command.setAiBonuses");
        }
        if (game.Mode != SessionMode.Peer || game.ActiveScenario is AnoMech.Multiplayer.IRoomCombatScenario)
            capabilities.Add(ControlContract.RaidbossFeature);
        capabilities.Add(ControlContract.CueFeature);
        var mp = Plugin.Multiplayer;
        if (mp != null && CanManageRooms)
        {
            capabilities.Add(ControlContract.RoomSelectionFeature);
            capabilities.Add(ControlContract.RoomAliasFeature);
            capabilities.Add(ControlContract.RoomPortMappingFeature);
            capabilities.Add(ControlContract.RoomIPv6Feature);
            capabilities.Add(ControlContract.RoomRelayFeature);
            capabilities.Add(ControlContract.RoomLanFeature);
            capabilities.Add(ControlContract.RoomKeyFeature);
            if (mp.InSession)
            {
                capabilities.Add("command.leaveRoom");
                if (mp.CanChangeLiveSeatAi) capabilities.Add("command.setPlayerAi");
                if (mp.CanProtectMySeat) capabilities.Add("command.setInvincible");
                capabilities.Add("command.setAiBonuses");
                if (mp.IsHost && WorldReady()) capabilities.Add("command.setTeaching");
                if (mp.CanSetRoomAiBonuses) capabilities.AddRange(["command.setCasterMobileCast", "command.setAutomaticMarks"]);
                if (RoomLobbyReady(mp))
                {
                    capabilities.Add("command.roomAlias");
                    capabilities.Add("command.roomJob");
                    capabilities.Add("command.roomSeat");
                    if (mp.IsHost) capabilities.Add("command.roomSelect");
                    if ((mp.IsHost || !mp.IsVersionMismatched(mp.Session.HostId)) && MultiplayerManager.SupportsSeatAi(mp.TryResolveScenario()))
                        capabilities.Add("command.setPlayerAi");
                    if (mp.IsHost && startRoom != null) capabilities.Add("command.roomStart");
                }
                if (mp.IsHost && mp.IsRunning && stopRoom != null) capabilities.Add("command.roomStop");
            }
            else capabilities.AddRange(["command.createRoom", "command.joinRoom"]);
        }
        RoomMemberSnapshot[] roster = startRoom != null && mp?.InSession == true
            ? CaptureRoomRoster(mp.Session, mp.MyPeerId, id => id == mp.MyPeerId ? !mp.IsConnected || mp.IsReconnecting
                : id == mp.Session.HostId ? mp.IsHostStale : mp.IsPeerStale(id))
            : [];
        var readyForSnapshot = WorldReady();
        if (readyForSnapshot || game.ActiveScenario == null) reportedActiveReadinessLoss = false;
        else if (!reportedActiveReadinessLoss && game.Mode == SessionMode.Local && game.Zone is { } activeZone &&
            active?.OwnsCurrentSession == true && ZoneControl.Current is { } control)
        {
            reportedActiveReadinessLoss = true;
            control.LogActiveReadinessLoss(activeZone.TerritoryId);
        }
        return new RuntimeSnapshot
        {
            practiceFramework = AnoMech.Cn.CnBuildBinding.VerifiedFramework,
            pluginVersion = typeof(Plugin).Assembly.GetName().Version!.ToString(), loggedIn = Plugin.ClientState.IsLoggedIn, busy = completed != null,
            state = zone is UnavailablePracticeZone ? "compatibility" : game.Zone == null ? (ZoneControl.Current?.IsContained == true || !retirements.Clear ? "stopping" : "offline") : !readyForSnapshot ? "entering" : game.ActiveScenario != null ? game.Paused ? "paused" : "running" : "ready",
            room = startRoom == null || mp == null ? null : new RoomSnapshot {
                state = !mp.InSession ? "idle" : mp.IsHostConnecting || mp.PreparingRoomMapping ? "creating" : mp.IsReconnecting ? "reconnecting" :
                    !mp.IsHost && !mp.EverHeardFromHost ? "joining" : !mp.IsConnected ? "disconnected" : mp.IsRunning ? "running" : "lobby",
                selectedJob = mp.RoomJob, mySeat = (int?)mp.MyClaimedRole ?? -1,
                availableSeats = mp.InSession ? Enumerable.Range(0, 8).Where(i => !mp.Session.ClaimedBy.ContainsKey((PartyRole)i)).ToArray() : [],
                scenarios = mp.InSession && mp.IsHost ? RoomIds : [],
                scenarioTitles = mp.InSession && mp.IsHost ? RoomTitles : [],
                selectedScenario = ProjectRoomDuty.FromWire(mp.Session.ScenarioIndex)?.Id,
                selectedDuty = ProjectRoomDuty.FromWire(mp.Session.ScenarioIndex)?.Title, roomPhase = mp.Session.RoomPhase,
                startFailure = mp.StartCheckFailureReason,
                detail = mp.ConnectionError ?? mp.SessionEndReason ??
                    (mp.InSession && !mp.IsHost && mp.Session.Names.ContainsKey(mp.Session.HostId) && mp.IsVersionMismatched(mp.Session.HostId)
                        ? "與房主的外掛構建不匹配。請全隊用同一份安裝包更新並重啟遊戲。"
                        : mp.StartCheckFailureReason ?? mp.StartWaitingOn ?? mp.RunEndReason ?? ""), host = mp.InSession && mp.IsHost,
                invite = mp.FullInvite ?? "", address = mp.SuggestedAddress, port = Plugin.Config.EmbeddedRelayPort,
                mappingDetail = mp.RoomMappingDetail,
                lobbyLocked = mp.InSession && mp.LobbyLocked, roster = roster,
                members = roster.Select(member => member.ai ? member.alias + " · 託管" : member.alias).ToArray() },
            blockReason = entryBlock,
            dutyId = active?.Describe().id ?? "", phaseId = active?.CurrentPhaseId ?? "",
            elapsed = game.ActiveScenario == null ? 0 : game.Mode == SessionMode.Peer ? game.Events.Elapsed : game.LastRun?.ElapsedSeconds ?? 0,
            briefingEnabled = game.World.Teaching.BriefEnabled,
            lastRun = game.CaptureLastRun(),
            damageMeter = mp?.PeerMeter?.Copy() ?? game.World.SimEvents.Meter.Capture(game.World.Events.Elapsed),
            playerAlias = Plugin.Presentation?.Alias ?? "", jobOutfit = Plugin.Presentation?.Outfit ?? false, outfitStatus = Plugin.Presentation?.Status ?? "",
            invincible = mp?.InSession == true ? mp.MySeatProtected : game.GodMode, speed = game.EventTimeScale, capabilities = capabilities.ToArray(), duties = catalog,
            aiBonuses = aiBonuses,
            teaching = game.Mode == SessionMode.Local && MechanicTeaching.CanPresent(game) ? game.World.Teaching.Read() : null,
            raidboss = game.ActiveScenario is { } scenario && (game.Mode != SessionMode.Peer || scenario is AnoMech.Multiplayer.IRoomCombatScenario) ? game.World.Raidboss.Read(game.World.Teaching.RunId, scenario.Phase.Zone.TerritoryId) : null,
            cues = game.ActiveScenario == null ? null : game.Mode == SessionMode.Peer ? mp?.PeerCues : game.World.Teaching.ReadCues(),
            teachingEnabled = game.World.Teaching.Enabled, playerAiEnabled = mp?.InSession == true ? mp.DebugBotControlled : combat?.PlayerAiEnabled == true,
            playerAiStatus = mp?.InSession == true ? !mp.OwnAiConfirmed ? "同步中" : mp.DebugBotControlled ? "已開啟" : "已關閉" : combat?.PlayerAiStatus ?? "不可用",
            casterMobileCast = Plugin.Config?.CasterAiMobileCast ?? true,
            automaticMarks = SimParty.AutomaticMarksEnabled,
            practiceOptions = new PracticeOptionsSnapshot
            {
                suppressBgm = Plugin.Config?.SuppressBgm ?? false,
                mechanicMarks = Plugin.Config?.EnableMechanicResultMarks ?? false,
                tankMitigation = Plugin.Config?.EnableTankMitigation ?? true,
                slidecastWindow = Plugin.Config?.CastInterruptThreshold ?? 0.5f,
                spectatorCamera = Plugin.Config?.SpectatorCamera ?? false,
                spectatorDistance = Plugin.Config?.SpectatorDistance ?? 0f,
                spectatorPitch = Plugin.Config?.SpectatorPitch ?? -0.6f,
                safeMode = Plugin.Config?.SafeMode ?? true,
                openOnInn = Plugin.Config?.OpenSimMenuOnInn ?? true,
                eventLogging = Plugin.Config?.EnableEventLogging ?? false,
                edenFullPractice = (Plugin.Config?.EnableEdenDevelopmentPractice ?? false) || Environment.GetEnvironmentVariable("MONIQI_FRU_DEVELOPMENT") == "1",
                lastSeed = game.Opening?.Parameters.Seed ?? game.LastRun?.ActiveSeed ?? 0,
                returnAfterVictory = Plugin.Config?.ReturnAfterVictory ?? false,
            },
            partySetup = capabilities.Contains("command.setPartySetup") ? NpcControlService.For(game).PartySetup() : null,
            dancePartnerSeat = NpcControlService.For(game).ConfiguredDancePartner,
            npcPresets = NpcControlService.For(game).Describe(),
            playerRoleOverride = NpcControlService.For(game).PlayerRoleOverride,
            actors = Actors().Select(a => { var p = a.Proxy!; var position = game.World.Coordinates.ToLocal(p.Position); return new ActorSnapshot { id = Id(a), name = a is SimNetworkPuppet peer ? peer.DisplayName : a is SimEnemy enemy ? enemy.DisplayName : a is SimPartyNpc bot ? bot.DisplayName : Plugin.Presentation?.Alias is { Length: > 0 } name ? name : "Player",
                kind = a is SimPlayer ? "player" : a is SimNetworkPuppet ||
                    a is SimPartyNpc seat && mp is { InSession: true, IsHost: true } && mp.Session.ClaimedBy.ContainsKey(seat.Role)
                    ? "peer" : a is SimPartyNpc ? "bot" : "enemy", classJob = a is SimNetworkPuppet remote ? remote.ClassJob : p.ClassJob, role = a is ISimPartyMember member ? (int)member.Role : -1,
                x = position.X, y = position.Y, z = position.Z, rotation = p.Rotation, hp = p.Health, maxHp = p.MaxHealth,
                alive = !a.Dead && p.Health > 0, castActionId = p.IsCasting ? p.CastActionId : 0, aiEnabled = a is SimPartyNpc { AiEnabled: true } or SimNetworkPuppet { BotDriven: true } }; }).ToArray(),
            issues = game.LastRun?.Issues.Select(i => i.ToString() ?? "").TakeLast(64).ToArray() ?? [],
            practiceJob = DescribePracticeJob(innSets),
            calibration = calibration?.Capture() ?? new CalibrationSnapshot(),
            combat = combat?.Capture() ?? new CombatSnapshot(),
            limitBreak = new LimitBreakSnapshot {
                currentUnits = game.World.Party.LimitBreak.CurrentUnits, barUnits = 10000,
                barCount = Math.Clamp((int)game.World.Party.LimitBreak.AvailableBars, 1, 3),
                filledBars = game.World.Party.LimitBreak.FilledBars,
                generationEnabled = game.World.Party.LimitBreak.PassiveGenerationEnabled && !game.World.Party.LimitBreak.Locked,
                scope = game.World.Party.LimitBreak.GenerationScope,
                sourceKind = game.World.Party.LimitBreak.LastObservation != null ? "observation" : (game.World.Party.LimitBreak.PassiveGenerationEnabled && !game.World.Party.LimitBreak.Locked) ? "reference" : "disabled",
                sourceReference = game.World.Party.LimitBreak.LastObservation?.SourceReference ?? ((game.World.Party.LimitBreak.PassiveGenerationEnabled && !game.World.Party.LimitBreak.Locked) ? "https://www.akhmorning.com/allagan-studies/limit-break/gauge-generation/" : ""),
                locked = game.World.Party.LimitBreak.Locked,
                reserveForPlayer = game.World.Party.LimitBreak.BotUsageDisabled,
                canAdjust = canAdjustLb,
            },
            dutyComplete = DutyComplete(game.ActiveScenario, game.LastRun?.Status),
        };
    }

    private sealed record InnGearset(int Slot, byte Job, short ItemLevel, string JobName);

    private unsafe InnGearset[] InnGearsets()
    {
        if (game.Zone != null || practiceJob.Active || Plugin.Multiplayer?.InSession == true ||
            Plugin.ClientState?.IsLoggedIn != true || Plugin.ObjectTable?.LocalPlayer == null || !Natives.Zone.IsInInn() || Natives.Zone.IsActive)
            return [];
        var module = FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureGearsetModule.Instance();
        if (module == null) return [];
        var jobs = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.ClassJob>();
        var sets = new List<InnGearset>();
        for (int i = 0; i < module->Entries.Length; i++)
        {
            ref var entry = ref module->Entries[i];
            if (entry.Id != i || !entry.Flags.HasFlag(FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureGearsetModule.GearsetFlag.Exists) ||
                Core.Combat.CombatJobCatalog.Find(entry.ClassJob) == null) continue;
            var job = jobs.GetRow(entry.ClassJob);
            if (Plugin.PlayerState.GetClassJobLevel(job) == 100)
                sets.Add(new(i, entry.ClassJob, entry.ItemLevel, job.Name.ExtractText()));
        }
        var equipped = module->CurrentGearsetIndex;
        return sets.GroupBy(s => s.Job).Select(g => g.OrderByDescending(s => s.Slot == equipped)
            .ThenByDescending(s => s.ItemLevel).ThenBy(s => s.Slot).First()).OrderBy(s => s.Job).ToArray();
    }

    private unsafe void EquipPracticeGearset(ControlCommand command, Action<ControlOutcome> callback)
    {
        if (completed != null || command.playerLevel != 100 || Natives.Zone.StartBlockedReason(out _) != null ||
            InnGearsets().FirstOrDefault(s => s.Job == command.playerJob) is not { } set)
            throw new InvalidOperationException("請在旅館就緒後選擇已儲存的 100 級職業套裝。");
        var character = Plugin.PlayerState.ContentId;
        bool Equipped()
        {
            var module = FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureGearsetModule.Instance();
            return character == Plugin.PlayerState.ContentId && Plugin.ObjectTable.LocalPlayer is { Level: 100 } player &&
                player.ClassJob.RowId == set.Job && module != null && module->CurrentGearsetIndex == set.Slot;
        }
        if (Equipped()) { callback(new(true, $"已裝備套裝 {set.Slot + 1}")); return; }
        Await(callback, Equipped, done =>
        {
            var module = FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureGearsetModule.Instance();
            if (module == null || module->EquipGearset(set.Slot) < 0) done(new(false, "遊戲未能裝備所選套裝。"));
            else done(new(true, $"已裝備 {set.JobName} 100 · 套裝 {set.Slot + 1}"));
        }, timeoutSeconds: 8);
    }

    private int EdenEquippedJob()
    {
        if (game.Zone != Scenarios.Fru.FruZone.Instance) return 0;
        var job = practiceJob.Active ? practiceJob.OriginalJob : practiceJob.EffectiveJob;
        var level = practiceJob.Active ? practiceJob.OriginalLevel : practiceJob.EffectiveLevel;
        return CombatGear100.Find((uint)job, level) != null ? job : 0;
    }

    private PracticeJobSnapshot DescribePracticeJob(InnGearset[] innSets)
    {
        var ready = completed == null && WorldReady() && game.Mode == SessionMode.Local && game.ActiveScenario == null;
        var options = new List<PracticeJobOption>
        { new() { jobId = 0, level = 90, name = "恢復原職業", available = ready && PracticeJobInputIdle(),
            reason = ready ? "Restore the captured baseline once native input is idle." : "Wait for the ready local duty." } };
        foreach (var identity in Core.Combat.CombatJobCatalog.Jobs)
        {
            var job = checked((int)identity.JobId);
            var available = practiceJob.CanApply((uint)job, 90, out var explanation);
            var name = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.ClassJob>().GetRow(identity.JobId).Name.ExtractText();
            options.Add(new() { jobId = job, level = 90, name = name + " 90",
                available = ready && available, reason = explanation });
        }
        if (duties.Active is Scenarios.Tea.TeaControlDuty || duties.Active is Scenarios.Training.TrainingControlDuty)
        foreach (var identity in Core.Combat.CombatJobCatalog.Jobs)
        {
            var job = checked((int)identity.JobId);
            var available = practiceJob.CanApply((uint)job, 80, out var explanation);
            var name = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.ClassJob>().GetRow(identity.JobId).Name.ExtractText();
            options.Add(new() { jobId = job, level = 80, name = name + " 80 · i475",
                available = ready && available, reason = explanation });
        }
        foreach (var set in innSets)
            options.Add(new() { jobId = set.Job, level = 100, name = $"{set.JobName} 100 · 套裝 {set.Slot + 1}", available = true,
                reason = "在旅館穿上已儲存的套裝。" });
        var equipped = EdenEquippedJob();
        if (equipped > 0)
        {
            var name = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.ClassJob>().GetRow((uint)equipped).Name.ExtractText();
            options.Insert(0, new() { jobId = equipped, level = 100, name = name + " 100（絕伊甸）",
                available = ready && PracticeJobInputIdle(), reason = "使用進場職業與絕伊甸 100 級戰鬥配置。" });
        }
        var actualAvailable=practiceJob.CanApplyActualMnk100(out var actualReason);
        options.Add(new(){jobId=20,level=100,name="武僧 100（當前裝備）",available=ready&&actualAvailable,reason=actualReason});
        return new()
        {
            selectedJob = practiceJob.Active ? practiceJob.SelectedJob : 0, effectiveJob = practiceJob.EffectiveJob, effectiveLevel = practiceJob.EffectiveLevel,
            originalJob = practiceJob.OriginalJob == 0 ? practiceJob.EffectiveJob : practiceJob.OriginalJob,
            originalLevel = practiceJob.OriginalLevel == 0 ? practiceJob.EffectiveLevel : practiceJob.OriginalLevel,
            restorationPending = practiceJob.RestorationPending, state = practiceJob.State, reason = practiceJob.Reason,
            supportedJobs = options.ToArray(),
        };
    }

    private bool CanValidatePracticeAction => completed == null && WorldReady() && game.Mode == SessionMode.Local &&
        game.ActiveScenario is AnoMech.Scenarios.Dsr.DsrScenario && game.LastRun is { Ended: false, Paused: false } &&
        !ReferenceEquals(practiceActionRun, game.LastRun) && practiceJob.ConfirmedProfile is { JobId: 24 or 28 } && Core.Native.Interfaces.Natives.UserActions.Enabled;

    private unsafe bool PracticeJobInputIdle()
    {
        var manager = ActionManager.Instance();
        var native = (FFXIVClientStructs.FFXIV.Client.Game.Character.BattleChara*)(Plugin.ObjectTable.LocalPlayer?.Address ?? 0);
        return manager != null && native != null && PracticeJobOverride.PendingInputRejection(native->CastInfo.IsCasting,
            manager->ActionQueued, manager->AnimationLock, manager->CastActionId != 0 && manager->CastTimeTotal > manager->CastTimeElapsed,
            manager->AreaTargetingActionId != 0, manager->LastUsedActionSequence, manager->LastHandledActionSequence) == null;
    }

    private bool CanValidatePracticeCure => completed == null && WorldReady() && game.Mode == SessionMode.Local &&
        game.ActiveScenario is AnoMech.Scenarios.Dsr.DsrScenario && game.LastRun is { Ended: false, Paused: false } &&
        practiceJob.ConfirmedProfile is { JobId: 24, Level: 90 } && Core.Native.Interfaces.Natives.UserActions.Enabled &&
        (!ReferenceEquals(practiceCureRun, game.LastRun) ||
            (practiceCureIIRequests == 0 && (practiceCureAttempts < 24 || PracticeFreecureSeconds() > 0)) ||
            (practiceCureIIRequests == 1 && PracticeFreecureSeconds() <= 0));

    private static unsafe float PracticeFreecureSeconds()
    {
        var player = (FFXIVClientStructs.FFXIV.Client.Game.Character.BattleChara*)(Plugin.ObjectTable.LocalPlayer?.Address ?? 0);
        if (player != null)
            foreach (var status in player->StatusManager.Status)
                if (status.StatusId == 155 && status.RemainingTime > 0) return status.RemainingTime;
        return 0;
    }

    private unsafe object ValidatePracticeCure()
    {
        if (!CanValidatePracticeCure || game.Player?.Proxy is not { } proxy || !PracticeJobInputIdle())
            throw new InvalidOperationException("The bounded Cure/Freecure probe requires idle owned WHM90 in running local DSR; it permits at most24 Cure requests, one naturally proc-gated CureII and one normal CureII after consumption.");
        var manager = ActionManager.Instance();
        var native = (FFXIVClientStructs.FFXIV.Client.Game.Character.BattleChara*)(Plugin.ObjectTable.LocalPlayer?.Address ?? 0);
        if (manager == null || native == null || native->EntityId != proxy.EntityId ||
            ActionManager.Addresses.GetActionStatus.Value == 0 || ActionManager.Addresses.GetActionCost.Value == 0)
            throw new InvalidOperationException("The native input/cost query routes or owned player are unavailable.");
        if (!ReferenceEquals(practiceCureRun, game.LastRun))
        {
            practiceCureRun = game.LastRun; practiceCureAttempts = 0; practiceCureIIRequests = 0;
        }
        var freecureBefore = PracticeFreecureSeconds();
        var action = practiceCureIIRequests == 1 || freecureBefore > 0 ? 135u : 120u;
        var stage = action == 120 ? "cure" : practiceCureIIRequests == 0 ? "freecure-cureII" : "normal-cureII";
        var gate = manager->GetActionStatus(ActionType.Action, action, proxy.GameObjectId.Id);
        var baseline = ActionManager.GetActionCost(ActionType.Action, action, 1, 0, 0, 0);
        var contextual = ActionManager.GetActionCost(ActionType.Action, action, 1, 0, 1, 0);
        if (gate != 0)
            throw new InvalidOperationException("The native gate refused the bounded input; action=" + action + "; status=" + gate + "; currentMP=" + native->Mana + "; contextualCost=" + contextual);
        var before = manager->LastUsedActionSequence;
        var mpBefore = native->Mana;
        if (action == 135) ++practiceCureIIRequests; else ++practiceCureAttempts;
        var used = manager->UseAction(ActionType.Action, action, proxy.GameObjectId.Id);
        return new { Source = "Bounded native Cure/Freecure input probe; no forced status, random result, MP write or arbitrary action ID",
            ActionId = action, ProbeStage = stage, CureAttempt = practiceCureAttempts, MaxCureAttempts = 24, NativeGateStatus = gate,
            NativeRequestAccepted = used, SequenceBefore = before, SequenceAfter = manager->LastUsedActionSequence,
            MpBefore = mpBefore, MpImmediateAfter = native->Mana, NativeBaselineCost = baseline, NativeContextualCost = contextual,
            FreecureSecondsBefore = freecureBefore, FreecureSecondsImmediateAfter = PracticeFreecureSeconds(),
            CastStarted = native->CastInfo.IsCasting, CastActionId = native->CastInfo.ActionId, CastSeconds = native->CastInfo.TotalCastTime,
            SourceEntityId = proxy.EntityId, TargetId = proxy.GameObjectId.Id,
            Scope = "Raw current native queries and actual bounded input; final response, MP spending and proc consumption require independent resolved telemetry. No full-skill acceptance." };
    }

    private unsafe object ValidatePracticeAction()
    {
        if (!CanValidatePracticeAction || practiceJob.ConfirmedProfile is not { } selected || game.Player?.Proxy is not { } proxy)
            throw new InvalidOperationException("The fixed player-action validation requires an owned active practice job and running local DSR.");
        var manager = ActionManager.Instance();
        var native = (FFXIVClientStructs.FFXIV.Client.Game.Character.BattleChara*)(Plugin.ObjectTable.LocalPlayer?.Address ?? 0);
        var action = selected.JobId == 24 ? 135u : 190u;
        if (manager == null || native == null || native->EntityId != proxy.EntityId || manager->ActionQueued || native->CastInfo.IsCasting ||
            manager->AnimationLock > 0 || ActionManager.Addresses.GetActionStatus.Value == 0)
            throw new InvalidOperationException("The native action manager must be idle and match the owned player.");
        var status = manager->GetActionStatus(ActionType.Action, action, proxy.GameObjectId.Id);
        if (status != 0) throw new InvalidOperationException("The native action gate refused the fixed basic heal; raw status=" + status);
        var before = manager->LastUsedActionSequence;
        practiceActionRun = game.LastRun;
        var used = manager->UseAction(ActionType.Action, action, proxy.GameObjectId.Id);
        var after = manager->LastUsedActionSequence;
        if (!used) throw new InvalidOperationException("The native action request was refused after reservation; it will not replay in this run.");
        return new { Source = "Explicit one-shot practice-job basic-heal input validation", JobId = selected.JobId, Level = selected.Level,
            ActionId = action, NativeGateStatus = status, NativeRequestAccepted = used, SequenceBefore = before, SequenceAfter = after,
            CastStarted = native->CastInfo.IsCasting, CastActionId = native->CastInfo.ActionId, CastSeconds = native->CastInfo.TotalCastTime,
            SourceEntityId = proxy.EntityId, TargetId = proxy.GameObjectId.Id,
            Scope = "An actual native input request; final cast completion and owned response require independent observation. No skill-unlock gate was bypassed." };
    }
}

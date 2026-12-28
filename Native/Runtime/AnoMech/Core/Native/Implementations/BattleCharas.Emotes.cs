using System;
using System.Collections.Generic;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace AnoMech.Core.Native.Implementations;

// Resolve both directions from the installed client's Emote sheet. A room
// cannot supply a raw timeline, layout instance, object id or controller mode.
internal sealed class RoomEmoteCatalog
{
    private enum Track { Gesture, Loop, Pose, Expression }
    private readonly record struct Entry(ushort Id, Track Track, byte Mode);
    private readonly Dictionary<ushort, Entry> rows = [];
    private readonly Dictionary<ushort, Entry> timelines = [];
    private readonly Dictionary<byte, (ushort Start, ushort End, CharacterModes Condition)> loops = [];
    internal ushort NeutralExpression { get; }

    internal RoomEmoteCatalog(ExcelSheet<Emote> sheet)
    {
        foreach (var row in sheet)
        {
            if (row.RowId is 0 or > ushort.MaxValue || row.EmoteMode.RowId > byte.MaxValue ||
                row.ActionTimeline[0].RowId == 0 || row.ActionTimeline[0].ValueNullable is not { } baseTimeline) continue;
            var id = (ushort)row.RowId;
            var mode = (byte)row.EmoteMode.RowId;
            var key = baseTimeline.Key.ToString();
            Track kind;
            if (row.EmoteCategory.RowId == 3 && key.StartsWith("facial/pose/", StringComparison.Ordinal))
            {
                kind = Track.Expression;
                if (key == "facial/pose/base") NeutralExpression = id;
            }
            else if (!BodyTimeline(key)) continue;
            else if (row.EmoteCategory.RowId == 4 && mode is 0 or 1 or 2) kind = Track.Pose;
            else if (row.EmoteCategory.RowId is 1 or 2 && row.TextCommand.RowId != 0)
            {
                if (mode == 0) kind = Track.Gesture;
                else if (row.EmoteMode.ValueNullable is { } m && m.StartEmote.RowId == id &&
                         m.ConditionMode is (byte)CharacterModes.EmoteLoop or (byte)CharacterModes.InPositionLoop &&
                         m.EndEmote.RowId <= ushort.MaxValue)
                {
                    loops[mode] = (id, (ushort)m.EndEmote.RowId, (CharacterModes)m.ConditionMode);
                    kind = Track.Loop;
                }
                else continue;
            }
            else continue;
            var entry = rows[id] = new(id, kind, mode);
            foreach (var link in row.ActionTimeline)
            {
                if (link.RowId is 0 or > ushort.MaxValue || link.ValueNullable is not { } timeline) continue;
                var name = timeline.Key.ToString();
                if (kind == Track.Expression ? name.StartsWith("facial/pose/", StringComparison.Ordinal) :
                    BodyTimeline(name) || name is "event_base/event_base_ground_start" or "event_base/event_base_chair_start")
                    timelines.TryAdd((ushort)link.RowId, entry);
            }
        }
    }

    private static bool BodyTimeline(string key) =>
        key.StartsWith("emote/", StringComparison.Ordinal) || key.StartsWith("emote_sp/", StringComparison.Ordinal) ||
        key.StartsWith("emote_ajust/", StringComparison.Ordinal);

    private bool Allows(ushort id, Track track) => id == 0 || rows.TryGetValue(id, out var entry) && entry.Track == track;
    internal bool Supports(RoomEmotes state) =>
        Allows(state.Loop, Track.Loop) && Allows(state.Gesture, Track.Gesture) &&
        Allows(state.Expression, Track.Expression) && Allows(state.Pose, Track.Pose) &&
        (state.Pose == 0 || rows[state.Pose].Mode == (state.Loop == 0 ? 0 : rows[state.Loop].Mode));

    internal ushort EndOf(ushort loop) => loops[rows[loop].Mode].End;

    internal RoomEmotes Resolve(CharacterModes mode, byte parameter, ushort controllerId,
        ReadOnlySpan<ushort> slots, out int gestureSlot)
    {
        gestureSlot = -1;
        ushort loop = 0, pose = 0, face = 0, gesture = 0;
        if (mode is CharacterModes.EmoteLoop or CharacterModes.InPositionLoop &&
            loops.TryGetValue(parameter, out var current) && current.Condition == mode) loop = current.Start;
        for (var i = 0; i < slots.Length; ++i)
        {
            if (slots[i] == 0 || !timelines.TryGetValue(slots[i], out var entry)) continue;
            switch (entry.Track)
            {
                case Track.Loop when loop == 0 || entry.Id == controllerId:
                    loop = entry.Id;
                    break;
                case Track.Pose:
                    pose = entry.Id;
                    if (entry.Mode != 0 && loops.TryGetValue(entry.Mode, out var seated)) loop = seated.Start;
                    break;
                case Track.Expression:
                    face = entry.Id == NeutralExpression ? (ushort)0 : entry.Id;
                    break;
                case Track.Gesture when gesture == 0 || entry.Id == controllerId:
                    gesture = entry.Id;
                    gestureSlot = i;
                    break;
            }
        }
        if (pose != 0 && rows[pose].Mode != (loop == 0 ? 0 : rows[loop].Mode)) pose = 0;
        return new(loop, pose, face, gesture);
    }
}

internal sealed unsafe partial class BattleCharas
{
    private RoomEmoteCatalog? emoteCatalog;
    private bool emoteSheetUnavailable;
    private bool emoteReadUnavailable;
    private bool emoteDisplayUnavailable;

    private RoomEmoteCatalog? EmoteCatalog()
    {
        if (emoteCatalog != null || emoteSheetUnavailable) return emoteCatalog;
        try { return emoteCatalog = new(Plugin.DataManager.GetExcelSheet<Emote>()); }
        catch (Exception e)
        {
            emoteSheetUnavailable = true;
            DiagnosticLog.Warn($"[GameHall] Emote sheet unavailable ({e.GetType().Name}).");
            return null;
        }
    }

    public bool TryReadLocalEmotes(out RoomEmoteSample sample)
    {
        sample = default;
        if (emoteReadUnavailable || Plugin.ObjectTable.LocalPlayer is not { Address: not 0 } player) return false;
        var actor = (BattleChara*)player.Address;
        if (actor->EntityId != player.EntityId || !BattleCharaProxy.ReadModelReady(actor) ||
            actor->EmoteController.OwnerObject != actor || actor->Timeline.TimelineSequencer.Parent == null) return false;
        try
        {
            if (EmoteCatalog() == null) return false;
            if (actor->Mode is not (CharacterModes.Normal or CharacterModes.None or CharacterModes.EmoteLoop
                or CharacterModes.InPositionLoop)) return true;
            var state = ReadEmoteRows(actor, out var gestureSlot);
            float timestamp = -1;
            if (gestureSlot >= 0)
            {
                var scheduler = actor->Timeline.TimelineSequencer.GetSchedulerTimeline((uint)gestureSlot);
                if (scheduler != null && float.IsFinite(scheduler->CurrentTimestamp)) timestamp = scheduler->CurrentTimestamp;
            }
            sample = new(state, actor->EmoteController.Target.Id, timestamp);
            return true;
        }
        catch (Exception e)
        {
            emoteReadUnavailable = true;
            DiagnosticLog.Warn($"[GameHall] Local emote read unavailable ({e.GetType().Name}).");
            return false;
        }
    }

    private RoomEmotes ReadEmoteRows(BattleChara* actor, out int gestureSlot)
    {
        Span<ushort> slots = stackalloc ushort[14];
        for (var i = 0; i < slots.Length; ++i)
            slots[i] = actor->Timeline.TimelineSequencer.GetSlotTimeline((uint)i);
        return emoteCatalog!.Resolve(actor->Mode, actor->ModeParam, actor->EmoteController.EmoteId, slots, out gestureSlot)
            with { WeaponDrawn = actor->IsWeaponDrawn };
    }

    public bool SupportsEmotes(RoomEmotes state) => EmoteCatalog()?.Supports(state) == true;

    public bool TryShowEmotes(int slot, uint entity, RoomEmotes previous, RoomEmotes next, ulong target)
    {
        // API 13 EmoteController has GetAvailablePoses/GetPoseKind only. PlayEmote, SetPose and
        // PoseTypeInfoList are absent, so remote body emotes cannot be driven. Weapon stance still
        // uses ActorControl. Returning true keeps GameHall from retrying forever.
        var manager = CharacterManager.Instance();
        if (manager == null || (uint)slot >= manager->BattleCharas.Length || entity != DoppelEntityIdBase + (uint)slot)
            return false;
        var actor = BattleCharaProxy.PtrAt(slot);
        if (actor == null || actor->EntityId != entity || actor == BattleCharaProxy.PtrAt(-1) ||
            actor->EmoteController.OwnerObject != actor || !BattleCharaProxy.ReadModelReady(actor) ||
            actor->Timeline.TimelineSequencer.Parent == null || actor->CastInfo.IsCasting ||
            actor->Mode is not (CharacterModes.Normal or CharacterModes.None or CharacterModes.EmoteLoop
                or CharacterModes.InPositionLoop)) return false;
        try
        {
            if ((previous.WeaponDrawn || next.WeaponDrawn) && actor->IsWeaponDrawn != next.WeaponDrawn)
                new ActorControl(() => BattleCharaProxy.ForSlot(slot)).SetWeaponDrawn(next.WeaponDrawn);
            if (!emoteDisplayUnavailable)
            {
                emoteDisplayUnavailable = true;
                DiagnosticLog.Warn("[GameHall] Remote emote display unavailable on this ClientStructs API.");
            }
            return true;
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[GameHall] Remote emote display unavailable ({e.GetType().Name}).");
            return false;
        }
    }
}

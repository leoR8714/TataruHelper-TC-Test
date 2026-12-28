using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Dragonsong;
using AnoMech.Scenarios.Fru.Encounter;
using AnoMech.Scenarios.Uwu;

namespace AnoMech.Multiplayer;

internal interface IRoomCombatScenario : IScenario
{
    byte RequiredLevel { get; }
    bool AllowsJobOverride { get; }
}

// Stable room IDs occupy their own range, independent of catalog order and translated titles.
internal sealed record ProjectRoomDuty(int WireId, string Id, string Title, Func<IScenario> Create, bool Listed = true)
{
    internal static readonly IReadOnlyList<ProjectRoomDuty> All = [
        // Primary full-duty co-op entries (DSR Lv.90 & FRU Lv.100)
        new(0x10003, "dragonsong.combat90", "龍詩絕境戰 · P1–P7 全程實戰 (Lv.90)", () => new RoomDragonsongCombatRun()),
        new(0x10021, "fru.full", "伊甸絕境戰 · P1–P5 全程實戰 (Lv.100)", () => new FruEncounterScenario()),

        // Dragonsong's Reprise (DSR, Lv.90 i605) — stage entries
        new(0x10012, "dragonsong.p2",  "龍詩絕境戰 · P2 騎神托爾丹起 (Lv.90)", () => RoomDragonsongCombatRun.FromPhase(DragonsongZone.Thordan, fullThordanOpening: true)),
        new(0x10013, "dragonsong.p3",  "龍詩絕境戰 · P3 尼德霍格起 (Lv.90)", () => RoomDragonsongCombatRun.FromPhase(DragonsongZone.Nidhogg)),
        new(0x10014, "dragonsong.p4",  "龍詩絕境戰 · P4 雙龍眼起 (Lv.90)", () => RoomDragonsongCombatRun.FromPhase(DragonsongZone.Eyes)),
        new(0x10015, "dragonsong.p45", "龍詩絕境戰 · P4.5 救援奧爾什方起 (Lv.90)", () => RoomDragonsongCombatRun.FromPhase(DragonsongZone.Rescue)),
        new(0x10016, "dragonsong.p5",  "龍詩絕境戰 · P5 偽典托爾丹起 (Lv.90)", () => RoomDragonsongCombatRun.FromPhase(DragonsongZone.ThordanReturns)),
        new(0x10017, "dragonsong.p6",  "龍詩絕境戰 · P6 邪龍與聖龍起 (Lv.90)", () => RoomDragonsongCombatRun.FromPhase(DragonsongZone.Dragons)),
        new(0x10018, "dragonsong.p7",  "龍詩絕境戰 · P7 龍威騎神起 (Lv.90)", () => RoomDragonsongCombatRun.FromPhase(DragonsongZone.DragonKing)),

        // Futures Rewritten (FRU, Lv.100 i735) — stage entries
        new(0x10022, "fru.p2",   "伊甸絕境戰 · P2 希瓦·米特隆起 (Lv.100)", () => FruEncounterScenario.FromStage(EdenPhase.Usurper)),
        new(0x10023, "fru.p25",  "伊甸絕境戰 · P2.5 永久冰晶起 (Lv.100)", () => FruEncounterScenario.FromStage(EdenPhase.Ice)),
        new(0x10024, "fru.p3",   "伊甸絕境戰 · P3 暗之巫女起 (Lv.100)", () => FruEncounterScenario.FromStage(EdenPhase.Oracle)),
        new(0x10025, "fru.p4",   "伊甸絕境戰 · P4 雙首領起 (Lv.100)", () => FruEncounterScenario.FromStage(EdenPhase.Both)),
        new(0x10026, "fru.p5",   "伊甸絕境戰 · P5 潘多拉起 (Lv.100)", () => FruEncounterScenario.FromStage(EdenPhase.Pandora)),

        // Pure mechanic-only DSR entry
        new(0x10000, "dragonsong.full", "龍詩絕境戰 · P1–P7 純機制練習", () => new RoomDragonsongRun()),

        // Listed mechanic practices. Wire IDs stay independent of the local picker order.
        new(0x10030, "dragonsong.mech.strength", "龍詩絕境戰 · 機制練習 · P2 雷槍I&II", () => RoomDragonsongMechanicPractice.Create(DragonsongControlDuty.StrengthPracticeId)),
        new(0x10031, "dragonsong.mech.sanctity", "龍詩絕境戰 · 機制練習 · P2 聖杖I&II", () => RoomDragonsongMechanicPractice.Create(DragonsongControlDuty.SanctityPracticeId)),
        new(0x10032, "dragonsong.mech.wrath", "龍詩絕境戰 · 機制練習 · P5 風槍", () => RoomDragonsongMechanicPractice.Create(DragonsongControlDuty.WrathPracticeId)),
        new(0x10033, "dragonsong.mech.death", "龍詩絕境戰 · 機制練習 · P5 死刻", () => RoomDragonsongMechanicPractice.Create(DragonsongControlDuty.DeathPracticeId)),
        new(0x10034, "dragonsong.mech.p6first", "龍詩絕境戰 · 機制練習 · P6 前半", () => RoomDragonsongMechanicPractice.Create(DragonsongControlDuty.P6FirstHalfPracticeId)),
        new(0x10035, "dragonsong.mech.p6second", "龍詩絕境戰 · 機制練習 · P6 後半", () => RoomDragonsongMechanicPractice.Create(DragonsongControlDuty.P6SecondHalfPracticeId)),
        new(0x10036, "dragonsong.mech.akh", "龍詩絕境戰 · 機制練習 · P7 百京核爆劍", () => RoomDragonsongMechanicPractice.Create(DragonsongControlDuty.AkhMornPracticeId)),
        new(0x10040, "fru.mech.light", "伊甸絕境戰 · 機制練習 · P2 光之失控", RoomFruMechanicPractice.LightRampant),
        new(0x10041, "fru.mech.relativity", "伊甸絕境戰 · 機制練習 · P3 時間壓縮", RoomFruMechanicPractice.Relativity),
        new(0x10042, "fru.mech.apocalypse", "伊甸絕境戰 · 機制練習 · P3 啟示", RoomFruMechanicPractice.Apocalypse),
        new(0x10043, "fru.mech.darklit", "伊甸絕境戰 · 機制練習 · P4 光與暗的龍詩", RoomFruMechanicPractice.Darklit),
        new(0x10044, "fru.mech.crystallize", "伊甸絕境戰 · 機制練習 · P4 時間結晶", RoomFruMechanicPractice.Crystallize),

        // Legacy unlisted UWU room duty retained for unit tests & wire compatibility
        new(0x10002, "uwu.garuda-thermal", "究極神兵 · 迦樓羅覺醒", () => new UwuGarudaThermal(), Listed: false)
    ];
    internal static readonly IReadOnlyList<ProjectRoomDuty> ListedDuties = All.Where(duty => duty.Listed).ToArray();
    internal static ProjectRoomDuty? FromWire(int value) => All.FirstOrDefault(duty => duty.WireId == value);
}

internal sealed class RoomDragonsongCombatRun : RoomDragonsongRun, IRoomCombatScenario
{
    public byte RequiredLevel => 90;
    public bool AllowsJobOverride => true;

    internal RoomDragonsongCombatRun() { }

    private RoomDragonsongCombatRun(string label, IReadOnlyList<IScenario> sequence, bool fullThordanOpening)
        : base(label, sequence, fullThordanOpening)
    {
        UseEntryHealth = !fullThordanOpening;
    }

    internal static RoomDragonsongCombatRun FromPhase(IPhase phase, bool fullThordanOpening = false) =>
        new($"{phase.Name}–P7", ScenarioCatalog.Create().Scenarios
            .Where(s => s.Phase.Zone == DragonsongZone.Instance)
            .SkipWhile(s => s.Phase != phase)
            .ToArray(), fullThordanOpening);
}

internal class RoomDragonsongRun : DragonsongRun
{
    internal RoomDragonsongRun() => EnableOpeningCountdown();

    protected RoomDragonsongRun(string label, IReadOnlyList<IScenario> sequence, bool fullThordanOpening = false)
        : base(label, sequence, fullThordanOpening) => EnableOpeningCountdown();
}

internal sealed class RoomDragonsongMechanicPractice : RoomDragonsongRun
{
    internal RoomDragonsongMechanicPractice(string label, IReadOnlyList<IScenario> sequence) : base(label, sequence) { }
    internal override bool IsolatedMechanic => true;

    internal static RoomDragonsongMechanicPractice Create(string practiceId)
    {
        var (label, blocks) = DragonsongControlDuty.MechanicBlocks(practiceId);
        return new(label, blocks);
    }
}

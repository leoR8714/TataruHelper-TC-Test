using AnoMech.Core.Game;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Dragonsong;
using AnoMech.Scenarios.Dragonsong.P1Knights;
using AnoMech.Scenarios.Dragonsong.P1PureOfHeart;
using AnoMech.Scenarios.Dragonsong.P45Rescue;
using AnoMech.Scenarios.Fru.Encounter;
using Moniqi.Control.Protocol;

namespace AnoMech.Control;

internal static class PracticeStrategyRuntime
{
    internal static string Selected(string dutyId)
    {
        var stored = dutyId == "dragonsong" ? Plugin.Config?.DragonsongStrategy : dutyId == "fru" ? Plugin.Config?.FruStrategy : "";
        return PracticeStrategies.Normalize(dutyId, stored);
    }

    internal static bool Alternate(string dutyId) => PracticeStrategies.IsAlternate(dutyId, Selected(dutyId));

    internal static void Save(string dutyId, string strategy)
    {
        var name = PracticeStrategies.Normalize(dutyId, strategy);
        if (dutyId == "dragonsong") Plugin.Config.DragonsongStrategy = name;
        else if (dutyId == "fru") Plugin.Config.FruStrategy = name;
        else throw new System.InvalidOperationException("這個副本沒有可選攻略。");
        Plugin.Config.Save();
    }

    internal static void Publish(DutyInfo info)
    {
        var choices = PracticeStrategies.Choices(info.id);
        if (choices.Length == 0) return;
        info.strategies = choices;
        info.selectedStrategy = Selected(info.id);
        foreach (var phase in info.phases ?? [])
            phase.strategy = Label(info.id, phase.id, phase.strategy);
    }

    internal static string Label(string dutyId, string phaseId, string current)
    {
        if (!Alternate(dutyId)) return PracticeStrategies.Shown(dutyId, Selected(dutyId), current, false);
        return PracticeStrategies.Shown(dutyId, Selected(dutyId), current, true);
    }

    internal static int DragonsongAi(IScenario scenario)
    {
        if (!Alternate("dragonsong")) return 0;
        return 1;
    }

    internal static int FruAi(IScenario scenario)
    {
        if (!Alternate("fru")) return 0;
        // Darklit keeps its two current baits at 0 and 1. 日野 is the third strat.
        if (scenario is AnoMech.Multiplayer.RoomFruMechanicPractice room) scenario = room.Inner;
        if (scenario is AnoMech.Scenarios.Fru.P4DarklitDragonsong.FruP4DarklitDragonsongScenario) return 2;
        return 1;
    }

    internal static int RoomAi(string dutyId, IScenario scenario)
    {
        var key = dutyId.StartsWith("fru", System.StringComparison.Ordinal) ? "fru"
            : dutyId.StartsWith("dragonsong", System.StringComparison.Ordinal) ? "dragonsong" : dutyId;
        return key == "fru" ? FruAi(scenario) : key == "dragonsong" ? DragonsongAi(scenario) : 0;
    }
}

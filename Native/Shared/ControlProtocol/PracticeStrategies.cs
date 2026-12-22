using System;
using System.Linq;

namespace Moniqi.Control.Protocol
{
    // Duty-level practice strategies. The first entry is always the current default.
    public static class PracticeStrategies
    {
        public const string Feature = "desktopPracticeStrategy.v1";
        public const string DragonsongCurrent = "目前打法（莫古力／子言）";
        public const string DragonsongTuuf = "TUUF";
        public const string FruCurrent = "國服野隊";
        public const string FruHino = "日野 · 安置基準";
        public const string FallbackSuffix = "（本階段沿用目前站位）";

        public static string[] Choices(string dutyId) => dutyId switch
        {
            "dragonsong" => [DragonsongCurrent, DragonsongTuuf],
            "fru" => [FruCurrent, FruHino],
            _ => []
        };

        public static string Default(string dutyId) => Choices(dutyId).FirstOrDefault() ?? "";

        public static string Normalize(string dutyId, string selected)
        {
            var choices = Choices(dutyId);
            if (choices.Length == 0) return "";
            return selected != null && choices.Contains(selected) ? selected : choices[0];
        }

        public static bool IsAlternate(string dutyId, string selected) =>
            Choices(dutyId) is { Length: > 1 } choices && Normalize(dutyId, selected) == choices[1];

        public static string Shown(string dutyId, string selected, string currentPhaseStrategy, bool alternateMoves)
        {
            if (!IsAlternate(dutyId, selected))
                return string.IsNullOrWhiteSpace(currentPhaseStrategy) ? Default(dutyId) : currentPhaseStrategy;
            var name = Normalize(dutyId, selected);
            return alternateMoves ? name : name + FallbackSuffix;
        }

        public static bool DragonsongAlternateMoves(string phaseId) => phaseId is
            "DragonsongP1KnightsScenario" or "DragonsongP1PureOfHeartScenario" or "DragonsongP45RescueScenario"
            or "DragonsongRun" or "DragonsongRun.ResumePractice";

        public static bool FruAlternateMoves(string phaseId) =>
            phaseId == "FruEncounterScenario" || phaseId == "FruEncounterScenario.ResumePractice";

        public static string DragonsongRunLabel => DragonsongTuuf + "（P1／純潔心靈／救援；其餘沿用目前站位）";
        public static string FruRunLabel => FruHino + "（P1 墮罪之囚南列；其餘沿用目前站位）";
    }
}

using System;
using System.Linq;

namespace Moniqi.Control.Protocol
{
    // Duty-level practice strategies. Empty or unknown saved values use the requested default.
    public static class PracticeStrategies
    {
        public const string Feature = "desktopPracticeStrategy.v1";
        public const string DragonsongCurrent = "莫古力/子言";
        public const string DragonsongCurrentLegacy = "目前打法（莫古力／子言）";
        public const string DragonsongTuuf = "TUUF";
        public const string FruCurrent = "國服野隊";
        public const string FruHino = "日野 · 安置基準";

        public static string[] Choices(string dutyId) => dutyId switch
        {
            "dragonsong" => [DragonsongTuuf, DragonsongCurrent],
            "fru" => [FruHino, FruCurrent],
            _ => []
        };

        public static string Default(string dutyId) => dutyId switch
        {
            "dragonsong" => DragonsongTuuf,
            "fru" => FruHino,
            _ => ""
        };

        public static string Normalize(string dutyId, string selected)
        {
            var choices = Choices(dutyId);
            if (choices.Length == 0) return "";
            if (dutyId == "dragonsong" && selected == DragonsongCurrentLegacy) selected = DragonsongCurrent;
            return selected != null && choices.Contains(selected) ? selected : Default(dutyId);
        }

        public static bool IsAlternate(string dutyId, string selected) => dutyId switch
        {
            "dragonsong" => Normalize(dutyId, selected) == DragonsongTuuf,
            "fru" => Normalize(dutyId, selected) == FruHino,
            _ => false
        };

        public static string Shown(string dutyId, string selected, string currentPhaseStrategy, bool alternateMoves)
        {
            if (!IsAlternate(dutyId, selected))
                return string.IsNullOrWhiteSpace(currentPhaseStrategy) ? Default(dutyId) : currentPhaseStrategy;
            var name = Normalize(dutyId, selected);
            return alternateMoves ? name : name;
        }

        public static bool DragonsongAlternateMoves(string phaseId) => true;

        public static bool FruAlternateMoves(string phaseId) => true;

        public static string DragonsongRunLabel => DragonsongTuuf;
        public static string FruRunLabel => FruHino;
    }
}

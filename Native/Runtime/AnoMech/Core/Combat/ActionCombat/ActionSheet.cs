using LuminaAction = Lumina.Excel.Sheets.Action;

namespace AnoMech.Core.Combat.ActionCombat;

// TC Lumina.Excel Action exposes Icon, Range, CanTargetHostile, CooldownGroup,
// AdditionalCooldownGroup, Recast100ms and MaxCharges. RecastSeconds is Recast100ms / 10.
internal readonly record struct ActionSheetRow(
    uint Icon, int Range, bool CanTargetHostile,
    byte CooldownGroup, byte AdditionalCooldownGroup,
    float RecastSeconds, byte MaxCharges);

internal static class ActionSheet
{
    internal static bool TryRead(uint id, out ActionSheetRow row)
    {
        row = default;
        try
        {
            if (Plugin.DataManager?.GetExcelSheet<LuminaAction>() is not { } sheet ||
                !sheet.TryGetRow(id, out var lumina))
                return false;
            row = new(lumina.Icon, lumina.Range, lumina.CanTargetHostile,
                lumina.CooldownGroup, lumina.AdditionalCooldownGroup,
                lumina.Recast100ms / 10f, lumina.MaxCharges);
            return true;
        }
        catch
        {
            return false;
        }
    }
}

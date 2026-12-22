using System;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.Native.Implementations;

// The TC client lights a combo continuation by comparing the action row's raw
// ActionCombo parent with Combo.Action. Practice stores the executed upgraded
// id, so Heated Slug Shot (parent Split Shot) never matches Heated Split Shot.
// While a practice stay is contained, treat the continuation as highlighted when
// the adjusted parent matches the adjusted combo action and the combo timer is live.
internal sealed unsafe class ComboHighlightHook : IDisposable
{
    private readonly Hook<ActionManager.Delegates.IsActionHighlighted>? hook;

    internal ComboHighlightHook(IGameInteropProvider provider)
    {
        var address = ActionManager.Addresses.IsActionHighlighted.Value;
        if (address == 0)
        {
            DiagnosticLog.Warn("[ComboHighlight] IsActionHighlighted is unavailable; combo highlight stays on the native path.");
            return;
        }
        try
        {
            hook = provider.HookFromAddress<ActionManager.Delegates.IsActionHighlighted>(address, Detour);
            hook.Enable();
            DiagnosticLog.Info($"[ComboHighlight] Ready address=0x{address:X}.");
        }
        catch (Exception error)
        {
            hook?.Dispose();
            hook = null;
            DiagnosticLog.Warn($"[ComboHighlight] Hook unavailable: {error.Message}");
        }
    }

    private bool Detour(ActionManager* self, ActionType actionType, uint actionId)
    {
        var highlighted = hook!.Original(self, actionType, actionId);
        if (highlighted || self == null || actionType != ActionType.Action) return highlighted;
        if (ZoneControl.Current?.IsContained != true) return highlighted;
        if (self->Combo.Timer <= 0f || self->Combo.Action == 0) return highlighted;
        if (ActionManager.Addresses.GetAdjustedActionId.Value == 0) return highlighted;

        var sheet = Plugin.DataManager?.GetExcelSheet<Lumina.Excel.Sheets.Action>();
        if (sheet == null || !sheet.TryGetRow(actionId, out var row)) return highlighted;
        var parent = row.ActionCombo.RowId;
        if (parent == 0) return highlighted;

        var parentAdjusted = self->GetAdjustedActionId(parent);
        var comboAdjusted = self->GetAdjustedActionId(self->Combo.Action);
        if (parent != self->Combo.Action && parentAdjusted != comboAdjusted && parentAdjusted != self->Combo.Action)
            return highlighted;
        return true;
    }

    public void Dispose() => hook?.Dispose();
}

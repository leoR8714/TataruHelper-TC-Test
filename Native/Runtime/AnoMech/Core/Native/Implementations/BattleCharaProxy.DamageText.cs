using System;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.Native.Implementations;

internal sealed unsafe partial class BattleCharaProxy
{
    // CN LogMessage: named skill hits, not the adjacent auto-attack rows.
    internal static int DamageLogMessage(byte flags) => (flags & 0x60) switch
    {
        0x60 => 451,
        0x20 => 511,
        0x40 => 448,
        _ => 510,
    };

    public void ShowDirectDamage(IBattleCharaProxy target, uint action, uint amount, byte flags)
    {
        // Only the attacking player's client owns outgoing skill text. Never replay ActionEffect.
        if (Slot != LocalPlayer.Slot || amount == 0) return;
        try
        {
            var source = Ptr;
            var actor = PtrAt(target.Slot);
            if (source == null || actor == null || actor->EntityId != target.EntityId || amount > int.MaxValue ||
                !Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().TryGetRow(action, out _)) return;
            // API 13 has no BattleLog.AddToScreenLogWithLogMessageId. RaptureLogModule.ShowLogMessage
            // takes only a log message id, so it cannot carry the source, target, action or amount.
            // TODO: confirm the TC damage-text entry point in game before showing these hits.
            return;
        }
        catch (Exception error)
        {
            // A missing HUD must never turn a settled hit into a failed action or retry.
            Plugin.Log.Warning(error, "Could not display direct damage for action {ActionId}", action);
        }
    }
}

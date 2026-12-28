using System;
using System.Buffers.Binary;
using AnoMech.Core.Game.Party;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Slot = FFXIVClientStructs.FFXIV.Client.Game.Character.DrawDataContainer.EquipmentSlot;

namespace AnoMech.Core.Native.Implementations;

internal sealed unsafe partial class BattleCharas
{
    public PartyAppearance? ReadPartyAppearance()
    {
        if (Plugin.ObjectTable.LocalPlayer is not { Address: not 0 } player) return null;
        var actor = (BattleChara*)player.Address;
        if (actor->EntityId != player.EntityId || actor->DrawData.OwnerObject != (Character*)actor ||
            !BattleCharaProxy.ReadModelReady(actor)) return null;
        ref var draw = ref actor->DrawData;
        Span<byte> equipment = stackalloc byte[PartyAppearance.EquipmentBytes];
        for (var i = 0; i < PartyAppearance.Slots; i++)
        {
            var entry = equipment.Slice(i * PartyAppearance.SlotBytes, PartyAppearance.SlotBytes);
            var item = i == (int)Slot.Head && draw.IsHatHidden ? default : draw.Equipment((Slot)i);
            BinaryPrimitives.WriteUInt16LittleEndian(entry, item.Id);
            entry[2] = item.Variant;
            entry[3] = item.Stain0;
            entry[4] = item.Stain1;
        }
        // API 13 DrawDataContainer.Weapon returns DrawObjectData; the model id lives on ModelId.Value.
        var look = new PartyAppearance((byte)player.ClassJob.RowId, Convert.ToBase64String(draw.CustomizeData.Data),
            Convert.ToBase64String(equipment), draw.Weapon(DrawDataContainer.WeaponSlot.MainHand).ModelId.Value,
            draw.Weapon(DrawDataContainer.WeaponSlot.OffHand).ModelId.Value);
        return look.Valid ? look : null;
    }
}

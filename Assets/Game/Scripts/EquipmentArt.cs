using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

public static class EquipmentArt
{
    static readonly Dictionary<(ItemId, ItemRarity), Sprite> Icons = new();

    public static Sprite Icon(ItemInstance item, FxSprites fallback)
    {
        if (Load(item.Id, item.Rarity) is Sprite variant) return variant;
        if (item.Rarity != ItemRarity.Common && Load(item.Id, ItemRarity.Common) is Sprite common) return common;

        int index = (int)item.Id;
        return fallback != null && fallback.items != null && index >= 0 && index < fallback.items.Length
            ? fallback.items[index]
            : null;
    }

    static Sprite Load(ItemId id, ItemRarity rarity)
    {
        var key = (id, rarity);
        if (!Icons.TryGetValue(key, out var icon))
            Icons[key] = icon = Resources.Load<Sprite>($"Equipment/Icons/{id}_{rarity}");
        return icon;
    }

    public static Color RarityColor(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Uncommon => new Color32(123, 201, 149, 255),
        ItemRarity.Rare => new Color32(121, 174, 255, 255),
        ItemRarity.Epic => new Color32(191, 149, 242, 255),
        _ => new Color32(156, 163, 175, 255),
    };
}

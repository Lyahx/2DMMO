namespace Game.Rules
{
    public enum ItemId { IronSword, SteelSword, ForestSword, ClothArmor, LeatherArmor, ChainArmor, SlimeJelly, WolfPelt }
    /// <summary>Loot only stacks and only sells; weapons and armor go in their equipment slot.</summary>
    public enum ItemKind { Weapon, Armor, Loot }

    public sealed class ItemDef
    {
        public readonly ItemId Id;
        public readonly string Name;   // shown in the UI
        public readonly ItemKind Kind;
        public readonly int Bonus;     // weapon: attack, armor: max health
        public readonly int? Buy;      // shop price; null: the shop does not sell it
        public readonly int Sell;      // half the buy price; loot has its own; 0: nobody pays for it (Task 3 decides the forest sword)
        public readonly string Icon;   // sprite name in Assets/Art/Ui

        public ItemDef(ItemId id, string name, ItemKind kind, int bonus = 0, int? buy = null, int? sell = null)
        {
            Id = id; Name = name; Kind = kind; Bonus = bonus; Buy = buy;
            Sell = sell ?? (buy ?? 0) / 2;
            Icon = "ui_item_" + // SteelSword -> ui_item_steel_sword
                   System.Text.RegularExpressions.Regex.Replace(id.ToString(), "(?<=.)([A-Z])", "_$1").ToLowerInvariant();
        }
    }

    /// <summary>The item catalog, the only place item numbers live (spec "Varsayılan sayılar").</summary>
    public static class Items
    {
        static readonly ItemDef[] All =
        {
            new ItemDef(ItemId.IronSword, "Demir kılıç", ItemKind.Weapon),
            new ItemDef(ItemId.SteelSword, "Çelik kılıç", ItemKind.Weapon, bonus: 5, buy: 120),
            new ItemDef(ItemId.ForestSword, "Orman kılıcı", ItemKind.Weapon, bonus: 9),
            new ItemDef(ItemId.ClothArmor, "Bez zırh", ItemKind.Armor),
            new ItemDef(ItemId.LeatherArmor, "Deri zırh", ItemKind.Armor, bonus: 20, buy: 100),
            new ItemDef(ItemId.ChainArmor, "Zincir zırh", ItemKind.Armor, bonus: 45, buy: 250),
            new ItemDef(ItemId.SlimeJelly, "Slime jölesi", ItemKind.Loot, sell: 3),
            new ItemDef(ItemId.WolfPelt, "Kurt postu", ItemKind.Loot, sell: 6),
        };

        public static ItemDef Get(ItemId id) => All[(int)id]; // rows in enum order
    }
}

namespace Game.Rules
{
    public enum ItemId
    {
        IronSword, SteelSword, ForestSword, ClothArmor, LeatherArmor, ChainArmor, SlimeJelly, WolfPelt,
        GuardHelmet, GuardChest, GuardGloves, GuardBoots, GuardLeggings, GuardNecklace, GuardSignet, GuardBand, GuardShield,
        GuardGreatsword, GuardKatana, GuardRapier, GuardDagger,
        // v1.5 materials: appended, never reordered (saves store names, FxSprites.items is indexed by value)
        BoarTusk, ArcherFletching, ScorpionShell, MirageSilk, FrostPelt, RimeShard, AlphaMane,
        RootCore, SporeSac, ThornSilk, GroveObsidian, VultureFeather,
        GlassHorn, SandPearl, SealStone, AshScale, UrnDust,
        GlacierFang, WraithEssence, RimeWeb, PolarCore, ReaperShard,
        ForestHeart, DesertHeart, FrostHeart,
        CopperOre, HealingHerb, SilverOre, IronOre, DesertSage, Sunstone, FrostIron, SnowBloom, FrostCrystal,
        // v1.6 smithing: copper gear and the unique Grove Fang, appended after the materials
        CopperIngot, CopperSword, CopperGreatsword, CopperKatana, CopperRapier, CopperDagger, CopperShield,
        CopperHelmet, CopperChest, CopperGloves, CopperBoots, CopperLeggings, GroveFang,
    }
    /// <summary>Loot stacks as a material. Equipment uses the slot on its definition.</summary>
    public enum ItemKind { Weapon, Armor, Loot }
    public enum WeaponStyle { OneHanded, Greatsword, Katana, Rapier, Dagger, Shield, DualWield }

    public sealed class ItemDef
    {
        public readonly ItemId Id;
        public readonly string Name;   // shown in the UI
        public readonly ItemKind Kind;
        public readonly int Bonus;     // weapon: attack, armor: max health
        public readonly int? Buy;      // shop price; null: the shop does not sell it
        public readonly int Sell;      // half the buy price; loot has its own; 0: nobody pays for it (Task 3 decides the forest sword)
        public readonly string Icon;   // sprite name in Assets/Art/Ui
        public readonly EquipmentSlot? Slot;
        public readonly WeaponStyle Style;
        public bool TwoHanded => Style == WeaponStyle.Greatsword;

        public ItemDef(ItemId id, string name, ItemKind kind, int bonus = 0, int? buy = null, int? sell = null,
            EquipmentSlot? slot = null, WeaponStyle style = WeaponStyle.OneHanded)
        {
            Id = id; Name = name; Kind = kind; Bonus = bonus; Buy = buy;
            Sell = sell ?? (buy ?? 0) / 2;
            Slot = slot ?? (kind == ItemKind.Weapon ? EquipmentSlot.MainHand : kind == ItemKind.Armor ? EquipmentSlot.Chest : (EquipmentSlot?)null);
            Style = style;
            Icon = "ui_item_" + // SteelSword -> ui_item_steel_sword
                   System.Text.RegularExpressions.Regex.Replace(id.ToString(), "(?<=.)([A-Z])", "_$1").ToLowerInvariant();
        }

        public bool Fits(EquipmentSlot slot) => Slot == slot || Slot == EquipmentSlot.Ring1 && slot == EquipmentSlot.Ring2 ||
            slot == EquipmentSlot.OffHand && Items.IsDualSword(Id);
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
            new ItemDef(ItemId.GuardHelmet, "Muhafız kafalığı", ItemKind.Armor, sell: 12, slot: EquipmentSlot.Head),
            new ItemDef(ItemId.GuardChest, "Muhafız göğüslüğü", ItemKind.Armor, bonus: 8, sell: 18, slot: EquipmentSlot.Chest),
            new ItemDef(ItemId.GuardGloves, "Muhafız eldiveni", ItemKind.Armor, sell: 10, slot: EquipmentSlot.Hands),
            new ItemDef(ItemId.GuardBoots, "Muhafız ayakkabısı", ItemKind.Armor, sell: 10, slot: EquipmentSlot.Feet),
            new ItemDef(ItemId.GuardLeggings, "Muhafız pantolonu", ItemKind.Armor, sell: 12, slot: EquipmentSlot.Legs),
            new ItemDef(ItemId.GuardNecklace, "Muhafız kolyesi", ItemKind.Armor, sell: 16, slot: EquipmentSlot.Necklace),
            new ItemDef(ItemId.GuardSignet, "Mühür yüzüğü", ItemKind.Armor, sell: 14, slot: EquipmentSlot.Ring1),
            new ItemDef(ItemId.GuardBand, "Hilal yüzüğü", ItemKind.Armor, sell: 14, slot: EquipmentSlot.Ring1),
            new ItemDef(ItemId.GuardShield, "Muhafız kalkanı", ItemKind.Armor, buy: 110, sell: 16, slot: EquipmentSlot.OffHand, style: WeaponStyle.Shield),
            new ItemDef(ItemId.GuardGreatsword, "Muhafız büyük kılıcı", ItemKind.Weapon, bonus: 7, buy: 180, style: WeaponStyle.Greatsword),
            new ItemDef(ItemId.GuardKatana, "Muhafız katanası", ItemKind.Weapon, bonus: 4, buy: 165, style: WeaponStyle.Katana),
            new ItemDef(ItemId.GuardRapier, "Muhafız raşpiyeri", ItemKind.Weapon, bonus: 4, buy: 155, style: WeaponStyle.Rapier),
            new ItemDef(ItemId.GuardDagger, "Muhafız hançeri", ItemKind.Weapon, bonus: 2, buy: 95, slot: EquipmentSlot.OffHand, style: WeaponStyle.Dagger),
            new ItemDef(ItemId.BoarTusk, "Domuz dişi", ItemKind.Loot, sell: 7),
            new ItemDef(ItemId.ArcherFletching, "Ok tüyü", ItemKind.Loot, sell: 6),
            new ItemDef(ItemId.ScorpionShell, "Akrep kabuğu", ItemKind.Loot, sell: 10),
            new ItemDef(ItemId.MirageSilk, "Serap ipeği", ItemKind.Loot, sell: 11),
            new ItemDef(ItemId.FrostPelt, "Ayaz postu", ItemKind.Loot, sell: 14),
            new ItemDef(ItemId.RimeShard, "Kırağı parçası", ItemKind.Loot, sell: 15),
            new ItemDef(ItemId.AlphaMane, "Alfa yelesi", ItemKind.Loot, sell: 20),
            new ItemDef(ItemId.RootCore, "Kök özü", ItemKind.Loot, sell: 25),
            new ItemDef(ItemId.SporeSac, "Spor kesesi", ItemKind.Loot, sell: 25),
            new ItemDef(ItemId.ThornSilk, "Diken ipeği", ItemKind.Loot, sell: 25),
            new ItemDef(ItemId.GroveObsidian, "Koru obsidyeni", ItemKind.Loot, sell: 25),
            new ItemDef(ItemId.VultureFeather, "Kara tüy", ItemKind.Loot, sell: 25),
            new ItemDef(ItemId.GlassHorn, "Cam boynuz", ItemKind.Loot, sell: 35),
            new ItemDef(ItemId.SandPearl, "Kum incisi", ItemKind.Loot, sell: 35),
            new ItemDef(ItemId.SealStone, "Mühür taşı", ItemKind.Loot, sell: 35),
            new ItemDef(ItemId.AshScale, "Kül pulu", ItemKind.Loot, sell: 35),
            new ItemDef(ItemId.UrnDust, "Küp tozu", ItemKind.Loot, sell: 35),
            new ItemDef(ItemId.GlacierFang, "Buzul azı", ItemKind.Loot, sell: 45),
            new ItemDef(ItemId.WraithEssence, "Kırağı özü", ItemKind.Loot, sell: 45),
            new ItemDef(ItemId.RimeWeb, "Kırağı ağı", ItemKind.Loot, sell: 45),
            new ItemDef(ItemId.PolarCore, "Kutup çekirdeği", ItemKind.Loot, sell: 45),
            new ItemDef(ItemId.ReaperShard, "Orak kırığı", ItemKind.Loot, sell: 45),
            new ItemDef(ItemId.ForestHeart, "Orman yüreği", ItemKind.Loot, sell: 60),
            new ItemDef(ItemId.DesertHeart, "Çöl yüreği", ItemKind.Loot, sell: 80),
            new ItemDef(ItemId.FrostHeart, "Buz yüreği", ItemKind.Loot, sell: 100),
            new ItemDef(ItemId.CopperOre, "Bakır cevheri", ItemKind.Loot, sell: 4),
            new ItemDef(ItemId.HealingHerb, "Şifalı ot", ItemKind.Loot, sell: 4),
            new ItemDef(ItemId.SilverOre, "Gümüş cevheri", ItemKind.Loot, sell: 12),
            new ItemDef(ItemId.IronOre, "Demir cevheri", ItemKind.Loot, sell: 8),
            new ItemDef(ItemId.DesertSage, "Çöl adaçayı", ItemKind.Loot, sell: 8),
            new ItemDef(ItemId.Sunstone, "Güneş taşı", ItemKind.Loot, sell: 20),
            new ItemDef(ItemId.FrostIron, "Ayaz demiri", ItemKind.Loot, sell: 12),
            new ItemDef(ItemId.SnowBloom, "Kar çiçeği", ItemKind.Loot, sell: 12),
            new ItemDef(ItemId.FrostCrystal, "Buz kristali", ItemKind.Loot, sell: 30),
            new ItemDef(ItemId.CopperIngot, "Bakır külçesi", ItemKind.Loot, sell: 10),
            new ItemDef(ItemId.CopperSword, "Bakır kılıç", ItemKind.Weapon, bonus: 3, sell: 20),
            new ItemDef(ItemId.CopperGreatsword, "Bakır büyük kılıç", ItemKind.Weapon, bonus: 7, sell: 45, style: WeaponStyle.Greatsword),
            new ItemDef(ItemId.CopperKatana, "Bakır katana", ItemKind.Weapon, bonus: 4, sell: 40, style: WeaponStyle.Katana),
            new ItemDef(ItemId.CopperRapier, "Bakır raşpiyer", ItemKind.Weapon, bonus: 4, sell: 38, style: WeaponStyle.Rapier),
            new ItemDef(ItemId.CopperDagger, "Bakır hançer", ItemKind.Weapon, bonus: 2, sell: 24, slot: EquipmentSlot.OffHand, style: WeaponStyle.Dagger),
            new ItemDef(ItemId.CopperShield, "Bakır kalkan", ItemKind.Armor, sell: 30, slot: EquipmentSlot.OffHand, style: WeaponStyle.Shield),
            new ItemDef(ItemId.CopperHelmet, "Bakır kafalık", ItemKind.Armor, sell: 18, slot: EquipmentSlot.Head),
            new ItemDef(ItemId.CopperChest, "Bakır göğüslük", ItemKind.Armor, bonus: 8, sell: 36, slot: EquipmentSlot.Chest),
            new ItemDef(ItemId.CopperGloves, "Bakır eldiven", ItemKind.Armor, sell: 14, slot: EquipmentSlot.Hands),
            new ItemDef(ItemId.CopperBoots, "Bakır ayakkabı", ItemKind.Armor, sell: 16, slot: EquipmentSlot.Feet),
            new ItemDef(ItemId.CopperLeggings, "Bakır pantolon", ItemKind.Armor, sell: 22, slot: EquipmentSlot.Legs),
            new ItemDef(ItemId.GroveFang, "Koru Dişi", ItemKind.Weapon, bonus: 9, sell: 90),
        };

        internal static bool Knows(ItemId id) => (uint)id < (uint)All.Length;
        public static ItemDef Get(ItemId id) => All[(int)id]; // rows in enum order
        /// <summary>The item whose model the hero wears: copper gear borrows the look of its guard piece (or the sword it replaces).</summary>
        public static ItemId WornAs(ItemId id) => id switch
        {
            ItemId.CopperSword => ItemId.SteelSword,
            ItemId.GroveFang => ItemId.ForestSword,
            ItemId.CopperGreatsword => ItemId.GuardGreatsword,
            ItemId.CopperKatana => ItemId.GuardKatana,
            ItemId.CopperRapier => ItemId.GuardRapier,
            ItemId.CopperDagger => ItemId.GuardDagger,
            ItemId.CopperShield => ItemId.GuardShield,
            ItemId.CopperChest => ItemId.GuardChest,
            ItemId.CopperHelmet => ItemId.GuardHelmet,
            _ => id,
        };
        public static WeaponStyle Style(ItemId? item) => item.HasValue ? Get(item.Value).Style : WeaponStyle.OneHanded;
        public static bool IsDualSword(ItemId? item) => item is ItemId id &&
            Get(id).Slot == EquipmentSlot.MainHand && Get(id).Style == WeaponStyle.OneHanded;
    }
}

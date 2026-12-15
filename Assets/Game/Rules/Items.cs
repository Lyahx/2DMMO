using System.Collections.Generic;
using System.Linq;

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
        // v1.6.1 floor sets, appended in this order: Kum (floor 2) and Kırağı (floor 3) loot, Demir and Ayaz crafted gear, the two uniques
        SandHelmet, SandChest, SandGloves, SandBoots, SandLeggings, SandNecklace, SandSignet, SandBand, SandShield,
        SandSword, SandGreatsword, SandKatana, SandRapier, SandDagger,
        RimeHelmet, RimeChest, RimeGloves, RimeBoots, RimeLeggings, RimeNecklace, RimeSignet, RimeBand, RimeShield,
        RimeSword, RimeGreatsword, RimeKatana, RimeRapier, RimeDagger,
        IronIngot, ForgedIronSword, IronGreatsword, IronKatana, IronRapier, IronDagger, IronShield,
        IronHelmet, IronChest, IronGloves, IronBoots, IronLeggings, MirageCutter,
        FrostIngot, FrostSword, FrostGreatsword, FrostKatana, FrostRapier, FrostDagger, FrostShield,
        FrostHelmet, FrostChest, FrostGloves, FrostBoots, FrostLeggings, CrownBreaker,
        // v1.7 tailoring: the three refined materials, then the Deri, İpek and Kürk pieces, each set followed by its unique
        TannedLeather, MirageCloth, CuredFur,
        HideHelmet, HideChest, HideGloves, HideBoots, HideLeggings, GroveGrip,
        SilkHelmet, SilkChest, SilkGloves, SilkBoots, SilkLeggings, MirageStride,
        FurHelmet, FurChest, FurGloves, FurBoots, FurLeggings, SnowVest,
        // v1.7.4 jewelcrafting: the three refined materials, then the Gümüş, Güneş and Kristal pieces, each set followed by its unique
        SilverBar, PolishedSunstone, CutCrystal,
        SilverNecklace, SilverSignet, SilverBand, GroveSeal,
        SunNecklace, SunSignet, SunBand, MirageTorc,
        CrystalNecklace, CrystalSignet, CrystalBand, FrostLoop,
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
        public readonly int Floor;     // the floor the piece is made for: its stats are scaled by Tuning.FloorGearScale and its weapon gates multiplied
        public readonly ItemStat? Primary; // the stat its roll centres on; null: the slot decides (EquipmentRoll.PrimaryOf)
        public bool TwoHanded => Style == WeaponStyle.Greatsword;

        public ItemDef(ItemId id, string name, ItemKind kind, int bonus = 0, int? buy = null, int? sell = null,
            EquipmentSlot? slot = null, WeaponStyle style = WeaponStyle.OneHanded, int floor = 1, ItemStat? primary = null)
        {
            Id = id; Name = name; Kind = kind; Bonus = bonus; Buy = buy; Primary = primary;
            Sell = sell ?? (buy ?? 0) / 2;
            Slot = slot ?? (kind == ItemKind.Weapon ? EquipmentSlot.MainHand : kind == ItemKind.Armor ? EquipmentSlot.Chest : (EquipmentSlot?)null);
            Style = style;
            Floor = floor;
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
            new ItemDef(ItemId.SandHelmet, "Kum kafalığı", ItemKind.Armor, sell: 17, slot: EquipmentSlot.Head, floor: 2),
            new ItemDef(ItemId.SandChest, "Kum göğüslüğü", ItemKind.Armor, bonus: 8, sell: 26, slot: EquipmentSlot.Chest, floor: 2),
            new ItemDef(ItemId.SandGloves, "Kum eldiveni", ItemKind.Armor, sell: 14, slot: EquipmentSlot.Hands, floor: 2),
            new ItemDef(ItemId.SandBoots, "Kum ayakkabısı", ItemKind.Armor, sell: 14, slot: EquipmentSlot.Feet, floor: 2),
            new ItemDef(ItemId.SandLeggings, "Kum pantolonu", ItemKind.Armor, sell: 17, slot: EquipmentSlot.Legs, floor: 2),
            new ItemDef(ItemId.SandNecklace, "Kum kolyesi", ItemKind.Armor, sell: 23, slot: EquipmentSlot.Necklace, floor: 2),
            new ItemDef(ItemId.SandSignet, "Kum mühür yüzüğü", ItemKind.Armor, sell: 20, slot: EquipmentSlot.Ring1, floor: 2),
            new ItemDef(ItemId.SandBand, "Kum hilal yüzüğü", ItemKind.Armor, sell: 20, slot: EquipmentSlot.Ring1, floor: 2),
            new ItemDef(ItemId.SandShield, "Kum kalkanı", ItemKind.Armor, sell: 23, slot: EquipmentSlot.OffHand, style: WeaponStyle.Shield, floor: 2),
            new ItemDef(ItemId.SandSword, "Kum kılıcı", ItemKind.Weapon, sell: 10, floor: 2),
            new ItemDef(ItemId.SandGreatsword, "Kum büyük kılıcı", ItemKind.Weapon, bonus: 7, sell: 126, style: WeaponStyle.Greatsword, floor: 2),
            new ItemDef(ItemId.SandKatana, "Kum katanası", ItemKind.Weapon, bonus: 4, sell: 115, style: WeaponStyle.Katana, floor: 2),
            new ItemDef(ItemId.SandRapier, "Kum raşpiyeri", ItemKind.Weapon, bonus: 4, sell: 108, style: WeaponStyle.Rapier, floor: 2),
            new ItemDef(ItemId.SandDagger, "Kum hançeri", ItemKind.Weapon, bonus: 2, sell: 66, slot: EquipmentSlot.OffHand, style: WeaponStyle.Dagger, floor: 2),
            new ItemDef(ItemId.RimeHelmet, "Kırağı kafalığı", ItemKind.Armor, sell: 22, slot: EquipmentSlot.Head, floor: 3),
            new ItemDef(ItemId.RimeChest, "Kırağı göğüslüğü", ItemKind.Armor, bonus: 8, sell: 33, slot: EquipmentSlot.Chest, floor: 3),
            new ItemDef(ItemId.RimeGloves, "Kırağı eldiveni", ItemKind.Armor, sell: 18, slot: EquipmentSlot.Hands, floor: 3),
            new ItemDef(ItemId.RimeBoots, "Kırağı ayakkabısı", ItemKind.Armor, sell: 18, slot: EquipmentSlot.Feet, floor: 3),
            new ItemDef(ItemId.RimeLeggings, "Kırağı pantolonu", ItemKind.Armor, sell: 22, slot: EquipmentSlot.Legs, floor: 3),
            new ItemDef(ItemId.RimeNecklace, "Kırağı kolyesi", ItemKind.Armor, sell: 29, slot: EquipmentSlot.Necklace, floor: 3),
            new ItemDef(ItemId.RimeSignet, "Kırağı mühür yüzüğü", ItemKind.Armor, sell: 26, slot: EquipmentSlot.Ring1, floor: 3),
            new ItemDef(ItemId.RimeBand, "Kırağı hilal yüzüğü", ItemKind.Armor, sell: 26, slot: EquipmentSlot.Ring1, floor: 3),
            new ItemDef(ItemId.RimeShield, "Kırağı kalkanı", ItemKind.Armor, sell: 29, slot: EquipmentSlot.OffHand, style: WeaponStyle.Shield, floor: 3),
            new ItemDef(ItemId.RimeSword, "Kırağı kılıcı", ItemKind.Weapon, sell: 14, floor: 3),
            new ItemDef(ItemId.RimeGreatsword, "Kırağı büyük kılıcı", ItemKind.Weapon, bonus: 7, sell: 162, style: WeaponStyle.Greatsword, floor: 3),
            new ItemDef(ItemId.RimeKatana, "Kırağı katanası", ItemKind.Weapon, bonus: 4, sell: 148, style: WeaponStyle.Katana, floor: 3),
            new ItemDef(ItemId.RimeRapier, "Kırağı raşpiyeri", ItemKind.Weapon, bonus: 4, sell: 139, style: WeaponStyle.Rapier, floor: 3),
            new ItemDef(ItemId.RimeDagger, "Kırağı hançeri", ItemKind.Weapon, bonus: 2, sell: 85, slot: EquipmentSlot.OffHand, style: WeaponStyle.Dagger, floor: 3),
            new ItemDef(ItemId.IronIngot, "Demir külçesi", ItemKind.Loot, sell: 20, floor: 2),
            new ItemDef(ItemId.ForgedIronSword, "Dövme demir kılıç", ItemKind.Weapon, bonus: 3, sell: 28, floor: 2),
            new ItemDef(ItemId.IronGreatsword, "Demir büyük kılıç", ItemKind.Weapon, bonus: 7, sell: 63, style: WeaponStyle.Greatsword, floor: 2),
            new ItemDef(ItemId.IronKatana, "Demir katana", ItemKind.Weapon, bonus: 4, sell: 56, style: WeaponStyle.Katana, floor: 2),
            new ItemDef(ItemId.IronRapier, "Demir raşpiyer", ItemKind.Weapon, bonus: 4, sell: 54, style: WeaponStyle.Rapier, floor: 2),
            new ItemDef(ItemId.IronDagger, "Demir hançer", ItemKind.Weapon, bonus: 2, sell: 34, slot: EquipmentSlot.OffHand, style: WeaponStyle.Dagger, floor: 2),
            new ItemDef(ItemId.IronShield, "Demir kalkan", ItemKind.Armor, sell: 42, slot: EquipmentSlot.OffHand, style: WeaponStyle.Shield, floor: 2),
            new ItemDef(ItemId.IronHelmet, "Demir kafalık", ItemKind.Armor, sell: 26, slot: EquipmentSlot.Head, floor: 2),
            new ItemDef(ItemId.IronChest, "Demir göğüslük", ItemKind.Armor, bonus: 8, sell: 51, slot: EquipmentSlot.Chest, floor: 2),
            new ItemDef(ItemId.IronGloves, "Demir eldiven", ItemKind.Armor, sell: 20, slot: EquipmentSlot.Hands, floor: 2),
            new ItemDef(ItemId.IronBoots, "Demir ayakkabı", ItemKind.Armor, sell: 23, slot: EquipmentSlot.Feet, floor: 2),
            new ItemDef(ItemId.IronLeggings, "Demir pantolon", ItemKind.Armor, sell: 31, slot: EquipmentSlot.Legs, floor: 2),
            new ItemDef(ItemId.MirageCutter, "Serap Kesen", ItemKind.Weapon, bonus: 8, sell: 130, style: WeaponStyle.Katana, floor: 2),
            new ItemDef(ItemId.FrostIngot, "Ayaz külçesi", ItemKind.Loot, sell: 30, floor: 3),
            new ItemDef(ItemId.FrostSword, "Ayaz kılıç", ItemKind.Weapon, bonus: 3, sell: 36, floor: 3),
            new ItemDef(ItemId.FrostGreatsword, "Ayaz büyük kılıç", ItemKind.Weapon, bonus: 7, sell: 81, style: WeaponStyle.Greatsword, floor: 3),
            new ItemDef(ItemId.FrostKatana, "Ayaz katana", ItemKind.Weapon, bonus: 4, sell: 72, style: WeaponStyle.Katana, floor: 3),
            new ItemDef(ItemId.FrostRapier, "Ayaz raşpiyer", ItemKind.Weapon, bonus: 4, sell: 69, style: WeaponStyle.Rapier, floor: 3),
            new ItemDef(ItemId.FrostDagger, "Ayaz hançer", ItemKind.Weapon, bonus: 2, sell: 44, slot: EquipmentSlot.OffHand, style: WeaponStyle.Dagger, floor: 3),
            new ItemDef(ItemId.FrostShield, "Ayaz kalkan", ItemKind.Armor, sell: 54, slot: EquipmentSlot.OffHand, style: WeaponStyle.Shield, floor: 3),
            new ItemDef(ItemId.FrostHelmet, "Ayaz kafalık", ItemKind.Armor, sell: 33, slot: EquipmentSlot.Head, floor: 3),
            new ItemDef(ItemId.FrostChest, "Ayaz göğüslük", ItemKind.Armor, bonus: 8, sell: 65, slot: EquipmentSlot.Chest, floor: 3),
            new ItemDef(ItemId.FrostGloves, "Ayaz eldiven", ItemKind.Armor, sell: 26, slot: EquipmentSlot.Hands, floor: 3),
            new ItemDef(ItemId.FrostBoots, "Ayaz ayakkabı", ItemKind.Armor, sell: 29, slot: EquipmentSlot.Feet, floor: 3),
            new ItemDef(ItemId.FrostLeggings, "Ayaz pantolon", ItemKind.Armor, sell: 40, slot: EquipmentSlot.Legs, floor: 3),
            new ItemDef(ItemId.CrownBreaker, "Taç Kıran", ItemKind.Weapon, bonus: 11, sell: 170, style: WeaponStyle.Greatsword, floor: 3),
            new ItemDef(ItemId.TannedLeather, "Tabaklanmış deri", ItemKind.Loot, sell: 15),
            new ItemDef(ItemId.MirageCloth, "Serap kumaşı", ItemKind.Loot, sell: 28, floor: 2),
            new ItemDef(ItemId.CuredFur, "İşlenmiş kürk", ItemKind.Loot, sell: 35, floor: 3),
            new ItemDef(ItemId.HideHelmet, "Deri kafalık", ItemKind.Armor, sell: 18, slot: EquipmentSlot.Head, primary: ItemStat.CriticalChance),
            new ItemDef(ItemId.HideChest, "Deri göğüslük", ItemKind.Armor, bonus: 8, sell: 36, slot: EquipmentSlot.Chest, primary: ItemStat.HealthRegen),
            new ItemDef(ItemId.HideGloves, "Deri eldiven", ItemKind.Armor, sell: 14, slot: EquipmentSlot.Hands, primary: ItemStat.AttackSpeed),
            new ItemDef(ItemId.HideBoots, "Deri ayakkabı", ItemKind.Armor, sell: 16, slot: EquipmentSlot.Feet, primary: ItemStat.AttackSpeed),
            new ItemDef(ItemId.HideLeggings, "Deri pantolon", ItemKind.Armor, sell: 22, slot: EquipmentSlot.Legs, primary: ItemStat.CriticalChance),
            new ItemDef(ItemId.GroveGrip, "Koru Pençesi", ItemKind.Armor, sell: 35, slot: EquipmentSlot.Hands, primary: ItemStat.AttackSpeed),
            new ItemDef(ItemId.SilkHelmet, "İpek kafalık", ItemKind.Armor, sell: 26, slot: EquipmentSlot.Head, floor: 2, primary: ItemStat.CriticalChance),
            new ItemDef(ItemId.SilkChest, "İpek göğüslük", ItemKind.Armor, bonus: 8, sell: 51, slot: EquipmentSlot.Chest, floor: 2, primary: ItemStat.HealthRegen),
            new ItemDef(ItemId.SilkGloves, "İpek eldiven", ItemKind.Armor, sell: 20, slot: EquipmentSlot.Hands, floor: 2, primary: ItemStat.AttackSpeed),
            new ItemDef(ItemId.SilkBoots, "İpek ayakkabı", ItemKind.Armor, sell: 23, slot: EquipmentSlot.Feet, floor: 2, primary: ItemStat.AttackSpeed),
            new ItemDef(ItemId.SilkLeggings, "İpek pantolon", ItemKind.Armor, sell: 31, slot: EquipmentSlot.Legs, floor: 2, primary: ItemStat.CriticalChance),
            new ItemDef(ItemId.MirageStride, "Serap Adımı", ItemKind.Armor, sell: 58, slot: EquipmentSlot.Feet, floor: 2, primary: ItemStat.AttackSpeed),
            new ItemDef(ItemId.FurHelmet, "Kürk kafalık", ItemKind.Armor, sell: 33, slot: EquipmentSlot.Head, floor: 3, primary: ItemStat.CriticalChance),
            new ItemDef(ItemId.FurChest, "Kürk göğüslük", ItemKind.Armor, bonus: 8, sell: 65, slot: EquipmentSlot.Chest, floor: 3, primary: ItemStat.HealthRegen),
            new ItemDef(ItemId.FurGloves, "Kürk eldiven", ItemKind.Armor, sell: 26, slot: EquipmentSlot.Hands, floor: 3, primary: ItemStat.AttackSpeed),
            new ItemDef(ItemId.FurBoots, "Kürk ayakkabı", ItemKind.Armor, sell: 29, slot: EquipmentSlot.Feet, floor: 3, primary: ItemStat.AttackSpeed),
            new ItemDef(ItemId.FurLeggings, "Kürk pantolon", ItemKind.Armor, sell: 40, slot: EquipmentSlot.Legs, floor: 3, primary: ItemStat.CriticalChance),
            new ItemDef(ItemId.SnowVest, "Kar Yeleği", ItemKind.Armor, bonus: 8, sell: 163, slot: EquipmentSlot.Chest, floor: 3, primary: ItemStat.HealthRegen),
            // v1.7.4: a piece copies its guard twin's slot, sells as the twin x the floor scale; a signet's primary is attack (the loot signet's stays critical)
            new ItemDef(ItemId.SilverBar, "Gümüş külçe", ItemKind.Loot, sell: 26),
            new ItemDef(ItemId.PolishedSunstone, "Cilalı güneş taşı", ItemKind.Loot, sell: 42, floor: 2),
            new ItemDef(ItemId.CutCrystal, "Kesilmiş buz kristali", ItemKind.Loot, sell: 62, floor: 3),
            new ItemDef(ItemId.SilverNecklace, "Gümüş kolye", ItemKind.Armor, sell: 16, slot: EquipmentSlot.Necklace),
            new ItemDef(ItemId.SilverSignet, "Gümüş mühür yüzüğü", ItemKind.Armor, sell: 14, slot: EquipmentSlot.Ring1, primary: ItemStat.Attack),
            new ItemDef(ItemId.SilverBand, "Gümüş halka", ItemKind.Armor, sell: 14, slot: EquipmentSlot.Ring1),
            new ItemDef(ItemId.GroveSeal, "Koru Mührü", ItemKind.Armor, sell: 35, slot: EquipmentSlot.Ring1, primary: ItemStat.Attack),
            new ItemDef(ItemId.SunNecklace, "Güneş kolyesi", ItemKind.Armor, sell: 23, slot: EquipmentSlot.Necklace, floor: 2),
            new ItemDef(ItemId.SunSignet, "Güneş mühür yüzüğü", ItemKind.Armor, sell: 20, slot: EquipmentSlot.Ring1, floor: 2, primary: ItemStat.Attack),
            new ItemDef(ItemId.SunBand, "Güneş halkası", ItemKind.Armor, sell: 20, slot: EquipmentSlot.Ring1, floor: 2),
            new ItemDef(ItemId.MirageTorc, "Serap Gerdanlığı", ItemKind.Armor, sell: 40, slot: EquipmentSlot.Necklace, floor: 2),
            new ItemDef(ItemId.CrystalNecklace, "Kristal kolye", ItemKind.Armor, sell: 29, slot: EquipmentSlot.Necklace, floor: 3),
            new ItemDef(ItemId.CrystalSignet, "Kristal mühür yüzüğü", ItemKind.Armor, sell: 26, slot: EquipmentSlot.Ring1, floor: 3, primary: ItemStat.Attack),
            new ItemDef(ItemId.CrystalBand, "Kristal halka", ItemKind.Armor, sell: 26, slot: EquipmentSlot.Ring1, floor: 3),
            new ItemDef(ItemId.FrostLoop, "Ayaz Halkası", ItemKind.Armor, sell: 35, slot: EquipmentSlot.Ring1, floor: 3),
        };

        // Base piece -> its floor 2 and floor 3 versions. The loot sets replace a guard drop on the upper floors; the crafted sets are
        // the same pieces as copper gear (the smith's recipes, Task 3), so they never drop.
        static readonly (ItemId Base, ItemId Floor2, ItemId Floor3)[] LootSets =
        {
            (ItemId.GuardHelmet, ItemId.SandHelmet, ItemId.RimeHelmet), (ItemId.GuardChest, ItemId.SandChest, ItemId.RimeChest),
            (ItemId.GuardGloves, ItemId.SandGloves, ItemId.RimeGloves), (ItemId.GuardBoots, ItemId.SandBoots, ItemId.RimeBoots),
            (ItemId.GuardLeggings, ItemId.SandLeggings, ItemId.RimeLeggings), (ItemId.GuardNecklace, ItemId.SandNecklace, ItemId.RimeNecklace),
            (ItemId.GuardSignet, ItemId.SandSignet, ItemId.RimeSignet), (ItemId.GuardBand, ItemId.SandBand, ItemId.RimeBand),
            (ItemId.GuardShield, ItemId.SandShield, ItemId.RimeShield), (ItemId.IronSword, ItemId.SandSword, ItemId.RimeSword),
            (ItemId.GuardGreatsword, ItemId.SandGreatsword, ItemId.RimeGreatsword), (ItemId.GuardKatana, ItemId.SandKatana, ItemId.RimeKatana),
            (ItemId.GuardRapier, ItemId.SandRapier, ItemId.RimeRapier), (ItemId.GuardDagger, ItemId.SandDagger, ItemId.RimeDagger),
        };

        static readonly (ItemId Base, ItemId Floor2, ItemId Floor3)[] CraftSets =
        {
            (ItemId.CopperIngot, ItemId.IronIngot, ItemId.FrostIngot), (ItemId.CopperSword, ItemId.ForgedIronSword, ItemId.FrostSword),
            (ItemId.CopperGreatsword, ItemId.IronGreatsword, ItemId.FrostGreatsword), (ItemId.CopperKatana, ItemId.IronKatana, ItemId.FrostKatana),
            (ItemId.CopperRapier, ItemId.IronRapier, ItemId.FrostRapier), (ItemId.CopperDagger, ItemId.IronDagger, ItemId.FrostDagger),
            (ItemId.CopperShield, ItemId.IronShield, ItemId.FrostShield), (ItemId.CopperHelmet, ItemId.IronHelmet, ItemId.FrostHelmet),
            (ItemId.CopperChest, ItemId.IronChest, ItemId.FrostChest), (ItemId.CopperGloves, ItemId.IronGloves, ItemId.FrostGloves),
            (ItemId.CopperBoots, ItemId.IronBoots, ItemId.FrostBoots), (ItemId.CopperLeggings, ItemId.IronLeggings, ItemId.FrostLeggings),
        };

        static readonly Dictionary<ItemId, ItemId> BaseOf = BuildBaseOf();

        static Dictionary<ItemId, ItemId> BuildBaseOf()
        {
            var map = new Dictionary<ItemId, ItemId>();
            foreach (var set in LootSets.Concat(CraftSets)) { map[set.Floor2] = set.Base; map[set.Floor3] = set.Base; }
            return map;
        }

        internal static bool Knows(ItemId id) => (uint)id < (uint)All.Length;
        public static ItemDef Get(ItemId id) => All[(int)id]; // rows in enum order

        /// <summary>
        /// The floor 2 or 3 version of a guard piece (or the starter sword), what a foe on that floor drops where the table says
        /// the guard piece. Floor 1, and any other item, come back unchanged.
        /// </summary>
        public static ItemId LootTwin(ItemId guardPiece, int floor)
        {
            if (floor < 2) return guardPiece;
            foreach (var set in LootSets)
                if (set.Base == guardPiece) return floor == 2 ? set.Floor2 : set.Floor3;
            return guardPiece;
        }

        /// <summary>The item whose model the hero wears: copper gear borrows the look of its guard piece (or the sword it replaces); the floor sets look like their twin.</summary>
        public static ItemId WornAs(ItemId id)
        {
            id = BaseOf.TryGetValue(id, out var twin) ? twin : id;
            return id switch
            {
                ItemId.CopperSword => ItemId.SteelSword,
                ItemId.GroveFang => ItemId.ForestSword,
                ItemId.CopperGreatsword or ItemId.CrownBreaker => ItemId.GuardGreatsword,
                ItemId.CopperKatana or ItemId.MirageCutter => ItemId.GuardKatana,
                ItemId.CopperRapier => ItemId.GuardRapier,
                ItemId.CopperDagger => ItemId.GuardDagger,
                ItemId.CopperShield => ItemId.GuardShield,
                ItemId.CopperChest => ItemId.GuardChest,
                ItemId.CopperHelmet => ItemId.GuardHelmet,
                // v1.7: leather, silk, fur and the tailor's uniques are drawn as the guard piece of their slot
                ItemId.HideHelmet or ItemId.SilkHelmet or ItemId.FurHelmet => ItemId.GuardHelmet,
                ItemId.HideChest or ItemId.SilkChest or ItemId.FurChest or ItemId.SnowVest => ItemId.GuardChest,
                ItemId.HideGloves or ItemId.SilkGloves or ItemId.FurGloves or ItemId.GroveGrip => ItemId.GuardGloves,
                ItemId.HideBoots or ItemId.SilkBoots or ItemId.FurBoots or ItemId.MirageStride => ItemId.GuardBoots,
                ItemId.HideLeggings or ItemId.SilkLeggings or ItemId.FurLeggings => ItemId.GuardLeggings,
                // v1.7.4: the jeweler's pieces as the guard jewelry of their kind
                ItemId.SilverNecklace or ItemId.SunNecklace or ItemId.CrystalNecklace or ItemId.MirageTorc => ItemId.GuardNecklace,
                ItemId.SilverSignet or ItemId.SunSignet or ItemId.CrystalSignet or ItemId.GroveSeal => ItemId.GuardSignet,
                ItemId.SilverBand or ItemId.SunBand or ItemId.CrystalBand or ItemId.FrostLoop => ItemId.GuardBand,
                _ => id,
            };
        }
        public static WeaponStyle Style(ItemId? item) => item.HasValue ? Get(item.Value).Style : WeaponStyle.OneHanded;
        public static bool IsDualSword(ItemId? item) => item is ItemId id &&
            Get(id).Slot == EquipmentSlot.MainHand && Get(id).Style == WeaponStyle.OneHanded;
    }
}

using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Appended only (saves store the names).</summary>
    public enum RecipeId
    {
        CopperIngot, CopperDagger, CopperGloves, CopperBoots, CopperHelmet, CopperSword, CopperLeggings,
        CopperRapier, CopperShield, CopperKatana, CopperChest, CopperGreatsword, GroveFang,
        // v1.6.1: Demir (floor 2 metal) and Ayaz (floor 3 metal), each with its own ingot and its master recipe
        IronIngot, IronDagger, IronGloves, IronBoots, IronHelmet, ForgedIronSword, IronLeggings,
        IronRapier, IronShield, IronKatana, IronChest, IronGreatsword, MirageCutter,
        FrostIngot, FrostDagger, FrostGloves, FrostBoots, FrostHelmet, FrostSword, FrostLeggings,
        FrostRapier, FrostShield, FrostKatana, FrostChest, FrostGreatsword, CrownBreaker,
        // v1.7 tailoring, in the plan's table order
        TannedLeather, HideGloves, HideBoots, HideHelmet, HideLeggings, HideChest, GroveGrip,
        MirageCloth, SilkGloves, SilkBoots, SilkHelmet, SilkLeggings, SilkChest, MirageStride,
        CuredFur, FurGloves, FurBoots, FurHelmet, FurLeggings, FurChest, SnowVest,
        // v1.7.4 jewelcrafting, in the plan's table order
        SilverBar, SilverBand, SilverSignet, SilverNecklace, GroveSeal,
        PolishedSunstone, SunBand, SunSignet, SunNecklace, MirageTorc,
        CutCrystal, CrystalBand, CrystalSignet, CrystalNecklace, FrostLoop,
    }

    public sealed class RecipeDef
    {
        public readonly RecipeId Id;
        public readonly string Name;            // the output item's name
        public readonly Profession Profession;
        public readonly int Level;              // skill in its profession needed to make it
        public readonly ItemId Output;
        public readonly IReadOnlyList<(ItemId Item, int Count)> Needs;
        public readonly int? Price;             // the trainer's price; null: not for sale
        public readonly int? AutoAt;            // known on its own from this skill; null: bought or dropped
        public readonly bool Master;            // a drop only (that floor's elites)
        public readonly string Group;           // the recipe list's heading: the metal (Bakır, Demir, Ayaz) or the cloth (Deri, İpek, Kürk), or "Usta" for a master recipe
        public readonly int GroupOrder;         // the headings' order: floor 1, 2, 3, then Usta
        /// <summary>A refining recipe (an ingot, tanned leather, ...): it makes an intermediate material, so it never fails and is made by the batch.</summary>
        public bool IsSmelt => Items.Get(Output).Slot == null;

        internal RecipeDef(RecipeId id, int level, ItemId output, (ItemId, int)[] needs, string group, Profession profession = Profession.Smithing,
            int? price = null, int? autoAt = null, bool master = false)
        {
            Id = id; Level = level; Output = output; Needs = needs; Price = price; AutoAt = autoAt; Master = master;
            Name = Items.Get(output).Name;
            Profession = profession;
            Group = master ? "Usta" : group;
            GroupOrder = Group switch
            {
                "Bakır" or "Deri" or "Gümüş" => 0, "Demir" or "İpek" or "Güneş" => 1, "Ayaz" or "Kürk" or "Kristal" => 2, "Usta" => 3,
                _ => throw new ArgumentOutOfRangeException(nameof(group), group, "unknown group"),
            };
        }
    }

    /// <summary>The recipe table, the only place recipe numbers live (plan "Tarifler").</summary>
    public static class Recipes
    {
        const Profession Tailor = Profession.Tailoring;
        const Profession Jewel = Profession.Jewelcrafting;

        public static readonly IReadOnlyList<RecipeDef> All = new[] // rows in enum order
        {
            new RecipeDef(RecipeId.CopperIngot, 1, ItemId.CopperIngot, new[] { (ItemId.CopperOre, 2) }, "Bakır", autoAt: 1),
            new RecipeDef(RecipeId.CopperDagger, 1, ItemId.CopperDagger, new[] { (ItemId.CopperIngot, 2), (ItemId.SlimeJelly, 1) }, "Bakır", autoAt: 1),
            new RecipeDef(RecipeId.CopperGloves, 5, ItemId.CopperGloves, new[] { (ItemId.CopperIngot, 2), (ItemId.SlimeJelly, 2) }, "Bakır", price: 20),
            new RecipeDef(RecipeId.CopperBoots, 8, ItemId.CopperBoots, new[] { (ItemId.CopperIngot, 3), (ItemId.WolfPelt, 1) }, "Bakır", price: 25),
            new RecipeDef(RecipeId.CopperHelmet, 12, ItemId.CopperHelmet, new[] { (ItemId.CopperIngot, 3), (ItemId.ArcherFletching, 2) }, "Bakır", price: 30),
            new RecipeDef(RecipeId.CopperSword, 15, ItemId.CopperSword, new[] { (ItemId.CopperIngot, 4), (ItemId.WolfPelt, 2) }, "Bakır", autoAt: 15),
            new RecipeDef(RecipeId.CopperLeggings, 18, ItemId.CopperLeggings, new[] { (ItemId.CopperIngot, 4), (ItemId.WolfPelt, 2) }, "Bakır", price: 35),
            new RecipeDef(RecipeId.CopperRapier, 22, ItemId.CopperRapier, new[] { (ItemId.CopperIngot, 4), (ItemId.ArcherFletching, 2) }, "Bakır", price: 40),
            new RecipeDef(RecipeId.CopperShield, 25, ItemId.CopperShield, new[] { (ItemId.CopperIngot, 5), (ItemId.BoarTusk, 2) }, "Bakır", autoAt: 25),
            new RecipeDef(RecipeId.CopperKatana, 28, ItemId.CopperKatana, new[] { (ItemId.CopperIngot, 4), (ItemId.WolfPelt, 2) }, "Bakır", price: 50),
            new RecipeDef(RecipeId.CopperChest, 32, ItemId.CopperChest, new[] { (ItemId.CopperIngot, 6), (ItemId.BoarTusk, 3) }, "Bakır", price: 55),
            new RecipeDef(RecipeId.CopperGreatsword, 35, ItemId.CopperGreatsword, new[] { (ItemId.CopperIngot, 6), (ItemId.BoarTusk, 2), (ItemId.ArcherFletching, 2) }, "Bakır", price: 60),
            new RecipeDef(RecipeId.GroveFang, 30, ItemId.GroveFang, new[] { (ItemId.CopperIngot, 5), (ItemId.ForestHeart, 1), (ItemId.WolfPelt, 2) }, "Bakır", master: true),
            // Demir: smelts Demir cevheri; Akrep kabuğu and Serap ipeği ride along
            new RecipeDef(RecipeId.IronIngot, 35, ItemId.IronIngot, new[] { (ItemId.IronOre, 2) }, "Demir", autoAt: 35),
            new RecipeDef(RecipeId.IronDagger, 36, ItemId.IronDagger, new[] { (ItemId.IronIngot, 2), (ItemId.ScorpionShell, 1) }, "Demir", price: 60),
            new RecipeDef(RecipeId.IronGloves, 40, ItemId.IronGloves, new[] { (ItemId.IronIngot, 2), (ItemId.MirageSilk, 2) }, "Demir", price: 65),
            new RecipeDef(RecipeId.IronBoots, 43, ItemId.IronBoots, new[] { (ItemId.IronIngot, 3), (ItemId.ScorpionShell, 1) }, "Demir", price: 70),
            new RecipeDef(RecipeId.IronHelmet, 47, ItemId.IronHelmet, new[] { (ItemId.IronIngot, 3), (ItemId.MirageSilk, 2) }, "Demir", price: 75),
            new RecipeDef(RecipeId.ForgedIronSword, 50, ItemId.ForgedIronSword, new[] { (ItemId.IronIngot, 4), (ItemId.ScorpionShell, 2) }, "Demir", autoAt: 50),
            new RecipeDef(RecipeId.IronLeggings, 53, ItemId.IronLeggings, new[] { (ItemId.IronIngot, 4), (ItemId.ScorpionShell, 2) }, "Demir", price: 85),
            new RecipeDef(RecipeId.IronRapier, 57, ItemId.IronRapier, new[] { (ItemId.IronIngot, 4), (ItemId.MirageSilk, 2) }, "Demir", price: 90),
            new RecipeDef(RecipeId.IronShield, 60, ItemId.IronShield, new[] { (ItemId.IronIngot, 5), (ItemId.ScorpionShell, 2) }, "Demir", autoAt: 60),
            new RecipeDef(RecipeId.IronKatana, 63, ItemId.IronKatana, new[] { (ItemId.IronIngot, 4), (ItemId.MirageSilk, 2) }, "Demir", price: 105),
            new RecipeDef(RecipeId.IronChest, 66, ItemId.IronChest, new[] { (ItemId.IronIngot, 6), (ItemId.ScorpionShell, 3) }, "Demir", price: 110),
            new RecipeDef(RecipeId.IronGreatsword, 70, ItemId.IronGreatsword, new[] { (ItemId.IronIngot, 6), (ItemId.ScorpionShell, 2), (ItemId.MirageSilk, 2) }, "Demir", price: 120),
            new RecipeDef(RecipeId.MirageCutter, 65, ItemId.MirageCutter, new[] { (ItemId.IronIngot, 5), (ItemId.DesertHeart, 1), (ItemId.MirageSilk, 2) }, "Demir", master: true),
            // Ayaz: smelts Ayaz demiri; Ayaz postu and Kırağı parçası ride along
            new RecipeDef(RecipeId.FrostIngot, 70, ItemId.FrostIngot, new[] { (ItemId.FrostIron, 2) }, "Ayaz", autoAt: 70),
            new RecipeDef(RecipeId.FrostDagger, 71, ItemId.FrostDagger, new[] { (ItemId.FrostIngot, 2), (ItemId.FrostPelt, 1) }, "Ayaz", price: 120),
            new RecipeDef(RecipeId.FrostGloves, 74, ItemId.FrostGloves, new[] { (ItemId.FrostIngot, 2), (ItemId.RimeShard, 2) }, "Ayaz", price: 130),
            new RecipeDef(RecipeId.FrostBoots, 77, ItemId.FrostBoots, new[] { (ItemId.FrostIngot, 3), (ItemId.FrostPelt, 1) }, "Ayaz", price: 140),
            new RecipeDef(RecipeId.FrostHelmet, 80, ItemId.FrostHelmet, new[] { (ItemId.FrostIngot, 3), (ItemId.RimeShard, 2) }, "Ayaz", price: 150),
            new RecipeDef(RecipeId.FrostSword, 83, ItemId.FrostSword, new[] { (ItemId.FrostIngot, 4), (ItemId.FrostPelt, 2) }, "Ayaz", autoAt: 83),
            new RecipeDef(RecipeId.FrostLeggings, 86, ItemId.FrostLeggings, new[] { (ItemId.FrostIngot, 4), (ItemId.FrostPelt, 2) }, "Ayaz", price: 165),
            new RecipeDef(RecipeId.FrostRapier, 89, ItemId.FrostRapier, new[] { (ItemId.FrostIngot, 4), (ItemId.RimeShard, 2) }, "Ayaz", price: 175),
            new RecipeDef(RecipeId.FrostShield, 92, ItemId.FrostShield, new[] { (ItemId.FrostIngot, 5), (ItemId.FrostPelt, 2) }, "Ayaz", autoAt: 92),
            new RecipeDef(RecipeId.FrostKatana, 95, ItemId.FrostKatana, new[] { (ItemId.FrostIngot, 4), (ItemId.RimeShard, 2) }, "Ayaz", price: 185),
            new RecipeDef(RecipeId.FrostChest, 98, ItemId.FrostChest, new[] { (ItemId.FrostIngot, 6), (ItemId.FrostPelt, 3) }, "Ayaz", price: 195),
            new RecipeDef(RecipeId.FrostGreatsword, 100, ItemId.FrostGreatsword, new[] { (ItemId.FrostIngot, 6), (ItemId.FrostPelt, 2), (ItemId.RimeShard, 2) }, "Ayaz", price: 200),
            new RecipeDef(RecipeId.CrownBreaker, 95, ItemId.CrownBreaker, new[] { (ItemId.FrostIngot, 5), (ItemId.FrostHeart, 1), (ItemId.FrostPelt, 2) }, "Ayaz", master: true),
            // Terzilik: tans Kurt postu, weaves Serap ipeği and cures Ayaz postu; the same creature materials ride along
            new RecipeDef(RecipeId.TannedLeather, 1, ItemId.TannedLeather, new[] { (ItemId.WolfPelt, 2) }, "Deri", Tailor, autoAt: 1),
            new RecipeDef(RecipeId.HideGloves, 1, ItemId.HideGloves, new[] { (ItemId.TannedLeather, 2), (ItemId.SlimeJelly, 1) }, "Deri", Tailor, autoAt: 1),
            new RecipeDef(RecipeId.HideBoots, 6, ItemId.HideBoots, new[] { (ItemId.TannedLeather, 3), (ItemId.BoarTusk, 1) }, "Deri", Tailor, price: 20),
            new RecipeDef(RecipeId.HideHelmet, 12, ItemId.HideHelmet, new[] { (ItemId.TannedLeather, 3), (ItemId.ArcherFletching, 2) }, "Deri", Tailor, price: 30),
            new RecipeDef(RecipeId.HideLeggings, 20, ItemId.HideLeggings, new[] { (ItemId.TannedLeather, 4), (ItemId.SlimeJelly, 2) }, "Deri", Tailor, autoAt: 20),
            new RecipeDef(RecipeId.HideChest, 32, ItemId.HideChest, new[] { (ItemId.TannedLeather, 6), (ItemId.BoarTusk, 3) }, "Deri", Tailor, price: 55),
            new RecipeDef(RecipeId.GroveGrip, 30, ItemId.GroveGrip, new[] { (ItemId.TannedLeather, 5), (ItemId.ForestHeart, 1), (ItemId.ArcherFletching, 2) }, "Deri", Tailor, master: true),
            new RecipeDef(RecipeId.MirageCloth, 35, ItemId.MirageCloth, new[] { (ItemId.MirageSilk, 2) }, "İpek", Tailor, autoAt: 35),
            new RecipeDef(RecipeId.SilkGloves, 36, ItemId.SilkGloves, new[] { (ItemId.MirageCloth, 2), (ItemId.ScorpionShell, 1) }, "İpek", Tailor, price: 60),
            new RecipeDef(RecipeId.SilkBoots, 43, ItemId.SilkBoots, new[] { (ItemId.MirageCloth, 3), (ItemId.ScorpionShell, 1) }, "İpek", Tailor, price: 70),
            new RecipeDef(RecipeId.SilkHelmet, 50, ItemId.SilkHelmet, new[] { (ItemId.MirageCloth, 3), (ItemId.ScorpionShell, 2) }, "İpek", Tailor, autoAt: 50),
            new RecipeDef(RecipeId.SilkLeggings, 57, ItemId.SilkLeggings, new[] { (ItemId.MirageCloth, 4), (ItemId.ScorpionShell, 2) }, "İpek", Tailor, price: 90),
            new RecipeDef(RecipeId.SilkChest, 66, ItemId.SilkChest, new[] { (ItemId.MirageCloth, 6), (ItemId.ScorpionShell, 3) }, "İpek", Tailor, price: 110),
            new RecipeDef(RecipeId.MirageStride, 65, ItemId.MirageStride, new[] { (ItemId.MirageCloth, 5), (ItemId.DesertHeart, 1), (ItemId.ScorpionShell, 2) }, "İpek", Tailor, master: true),
            new RecipeDef(RecipeId.CuredFur, 70, ItemId.CuredFur, new[] { (ItemId.FrostPelt, 2) }, "Kürk", Tailor, autoAt: 70),
            new RecipeDef(RecipeId.FurGloves, 71, ItemId.FurGloves, new[] { (ItemId.CuredFur, 2), (ItemId.RimeShard, 1) }, "Kürk", Tailor, price: 120),
            new RecipeDef(RecipeId.FurBoots, 77, ItemId.FurBoots, new[] { (ItemId.CuredFur, 3), (ItemId.RimeShard, 1) }, "Kürk", Tailor, price: 140),
            new RecipeDef(RecipeId.FurHelmet, 83, ItemId.FurHelmet, new[] { (ItemId.CuredFur, 3), (ItemId.RimeShard, 2) }, "Kürk", Tailor, autoAt: 83),
            new RecipeDef(RecipeId.FurLeggings, 89, ItemId.FurLeggings, new[] { (ItemId.CuredFur, 4), (ItemId.RimeShard, 2) }, "Kürk", Tailor, price: 175),
            new RecipeDef(RecipeId.FurChest, 98, ItemId.FurChest, new[] { (ItemId.CuredFur, 6), (ItemId.RimeShard, 3) }, "Kürk", Tailor, price: 195),
            new RecipeDef(RecipeId.SnowVest, 95, ItemId.SnowVest, new[] { (ItemId.CuredFur, 5), (ItemId.FrostHeart, 1), (ItemId.RimeShard, 2) }, "Kürk", Tailor, master: true),
            new RecipeDef(RecipeId.SilverBar, 1, ItemId.SilverBar, new[] { (ItemId.SilverOre, 2) }, "Gümüş", Jewel, autoAt: 1),
            new RecipeDef(RecipeId.SilverBand, 1, ItemId.SilverBand, new[] { (ItemId.SilverBar, 2), (ItemId.ArcherFletching, 1) }, "Gümüş", Jewel, autoAt: 1),
            new RecipeDef(RecipeId.SilverSignet, 10, ItemId.SilverSignet, new[] { (ItemId.SilverBar, 2), (ItemId.SlimeJelly, 2) }, "Gümüş", Jewel, price: 25),
            new RecipeDef(RecipeId.SilverNecklace, 22, ItemId.SilverNecklace, new[] { (ItemId.SilverBar, 3), (ItemId.BoarTusk, 1) }, "Gümüş", Jewel, price: 45),
            new RecipeDef(RecipeId.GroveSeal, 30, ItemId.GroveSeal, new[] { (ItemId.SilverBar, 5), (ItemId.ForestHeart, 1), (ItemId.AlphaMane, 1) }, "Gümüş", Jewel, master: true),
            new RecipeDef(RecipeId.PolishedSunstone, 35, ItemId.PolishedSunstone, new[] { (ItemId.Sunstone, 2) }, "Güneş", Jewel, autoAt: 35),
            new RecipeDef(RecipeId.SunBand, 35, ItemId.SunBand, new[] { (ItemId.PolishedSunstone, 2), (ItemId.MirageSilk, 1) }, "Güneş", Jewel, autoAt: 35),
            new RecipeDef(RecipeId.SunSignet, 45, ItemId.SunSignet, new[] { (ItemId.PolishedSunstone, 2), (ItemId.ScorpionShell, 2) }, "Güneş", Jewel, price: 80),
            new RecipeDef(RecipeId.SunNecklace, 58, ItemId.SunNecklace, new[] { (ItemId.PolishedSunstone, 3), (ItemId.MirageSilk, 2) }, "Güneş", Jewel, price: 110),
            new RecipeDef(RecipeId.MirageTorc, 65, ItemId.MirageTorc, new[] { (ItemId.PolishedSunstone, 5), (ItemId.DesertHeart, 1), (ItemId.ScorpionShell, 2) }, "Güneş", Jewel, master: true),
            new RecipeDef(RecipeId.CutCrystal, 70, ItemId.CutCrystal, new[] { (ItemId.FrostCrystal, 2) }, "Kristal", Jewel, autoAt: 70),
            new RecipeDef(RecipeId.CrystalBand, 70, ItemId.CrystalBand, new[] { (ItemId.CutCrystal, 2), (ItemId.RimeShard, 1) }, "Kristal", Jewel, autoAt: 70),
            new RecipeDef(RecipeId.CrystalSignet, 80, ItemId.CrystalSignet, new[] { (ItemId.CutCrystal, 2), (ItemId.RimeShard, 2) }, "Kristal", Jewel, price: 150),
            new RecipeDef(RecipeId.CrystalNecklace, 92, ItemId.CrystalNecklace, new[] { (ItemId.CutCrystal, 3), (ItemId.FrostPelt, 2) }, "Kristal", Jewel, price: 190),
            new RecipeDef(RecipeId.FrostLoop, 98, ItemId.FrostLoop, new[] { (ItemId.CutCrystal, 5), (ItemId.FrostHeart, 1), (ItemId.RimeShard, 2) }, "Kristal", Jewel, master: true),
        };

        public static RecipeDef Get(RecipeId id) => All[(int)id];
    }
}

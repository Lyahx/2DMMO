using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Rules
{
    public enum CraftColor { Orange, Yellow, Green, Gray }
    public enum CraftResult { Ok, Failed, UnknownRecipe, SkillTooLow, MissingMaterials, InventoryFull, BadGuide }

    /// <summary>What one craft did: the item made (an ingot batch reports the ingot), how many, and the skill points it taught.</summary>
    public readonly struct CraftOutcome
    {
        public readonly CraftResult Result;
        public readonly ItemInstance? Made;
        public readonly int Count;
        public readonly int Gain;

        public CraftOutcome(CraftResult result, ItemInstance? made = null, int count = 0, int gain = 0)
        { Result = result; Made = made; Count = count; Gain = gain; }
    }

    /// <summary>
    /// The crafting rules of every profession (plan "Yönlendiren malzemeler", "Nadirlik"): difficulty colours, failure, rarity, guiding
    /// materials and the craft itself, on Session.Inventory and Session.Crafts. A refused Check or Craft changes nothing.
    /// </summary>
    public static class Crafting
    {
        public static CraftColor Color(int level, int skill) =>
            skill < level + Tuning.CraftColorStep ? CraftColor.Orange :
            skill < level + 2 * Tuning.CraftColorStep ? CraftColor.Yellow :
            skill < level + 3 * Tuning.CraftColorStep ? CraftColor.Green : CraftColor.Gray;

        public static double FailChance(RecipeDef recipe, int skill) => recipe.IsSmelt ? 0 : Color(recipe.Level, skill) switch
        {
            CraftColor.Orange => Tuning.CraftFailOrange,
            CraftColor.Yellow => Tuning.CraftFailYellow,
            CraftColor.Green => Tuning.CraftFailGreen,
            _ => 0,
        };

        /// <summary>Draws one number; the better the skill, the likelier the higher rarities.</summary>
        public static ItemRarity RollRarity(int skill, Random dice)
        {
            double q = dice.NextDouble();
            double t = Math.Clamp((skill - 1) / (double)(Tuning.ProfessionSkillMax - 1), 0, 1);
            double Slide(double at1, double atMax) => at1 + (atMax - at1) * t;
            return q < Slide(Tuning.CommonBelowAt1, Tuning.CommonBelowAtMax) ? ItemRarity.Common
                : q < Slide(Tuning.UncommonBelowAt1, Tuning.UncommonBelowAtMax) ? ItemRarity.Uncommon
                : q < Slide(Tuning.RareBelowAt1, Tuning.RareBelowAtMax) ? ItemRarity.Rare : ItemRarity.Epic;
        }

        public static string RarityName(ItemRarity rarity) => rarity switch
        {
            ItemRarity.Common => "Sıradan",
            ItemRarity.Uncommon => "Seçkin",
            ItemRarity.Rare => "Nadir",
            _ => "Destansı",
        };

        // ---- Guiding materials ----
        static (ItemStat Stat, int Floor)? GuideRow(ItemId id) => id switch
        {
            ItemId.AlphaMane => (ItemStat.Attack, 1), ItemId.RootCore => (ItemStat.MaxHp, 1), ItemId.GroveObsidian => (ItemStat.DamageReduction, 1),
            ItemId.VultureFeather => (ItemStat.CriticalChance, 1), ItemId.ThornSilk => (ItemStat.AttackSpeed, 1), ItemId.SporeSac => (ItemStat.HealthRegen, 1),
            ItemId.GlassHorn => (ItemStat.Attack, 2), ItemId.UrnDust => (ItemStat.MaxHp, 2), ItemId.SealStone => (ItemStat.DamageReduction, 2),
            ItemId.AshScale => (ItemStat.CriticalChance, 2), ItemId.SandPearl => (ItemStat.HealthRegen, 2),
            ItemId.GlacierFang => (ItemStat.Attack, 3), ItemId.PolarCore => (ItemStat.MaxHp, 3), ItemId.RimeWeb => (ItemStat.DamageReduction, 3),
            ItemId.ReaperShard => (ItemStat.CriticalChance, 3), ItemId.WraithEssence => (ItemStat.AttackSpeed, 3),
            _ => null,
        };

        static int GuideValue(ItemStat stat, int floor) => stat switch
        {
            ItemStat.Attack => 1 + floor,
            ItemStat.MaxHp => 5 + 2 * floor,
            ItemStat.CriticalChance => 2 + floor,
            ItemStat.AttackSpeed => 3 + floor,
            _ => 1 + floor / 2, // DamageReduction, HealthRegen
        };

        /// <summary>The stat a creature material guarantees and by how much; null for anything else (hearts included).</summary>
        public static (ItemStat Stat, int Value)? Guide(ItemId id)
        {
            if (GuideRow(id) is not (ItemStat stat, int floor)) return null;
            return (stat, GuideValue(stat, floor));
        }

        public static bool IsHeart(ItemId id) => id is ItemId.ForestHeart or ItemId.DesertHeart or ItemId.FrostHeart;
        public static bool IsGuide(ItemId id) => Guide(id) != null || IsHeart(id);

        /// <summary>Whether this guide does anything for this recipe: none for ingots, and no heart where the needs already take one.</summary>
        public static bool Guides(RecipeDef recipe, ItemId guide) =>
            !recipe.IsSmelt && IsGuide(guide) && !(IsHeart(guide) && recipe.Needs.Any(n => IsHeart(n.Item)));

        // ---- Check and Craft ----
        /// <summary>How many ingots of this smelting recipe the bag can make right now: its own ore pairs, within the room for its ingot.</summary>
        public static int MaxSmelt(RecipeId id)
        {
            var recipe = Recipes.Get(id);
            var (ore, perIngot) = recipe.Needs[0];
            return Math.Min(Session.Inventory.Count(ore) / perIngot, Session.Inventory.Room(recipe.Output));
        }

        /// <summary>Everything one craft takes from the bag. Only an ingot batch scales; the guide adds one more of itself, even when it is also an ingredient.</summary>
        static Dictionary<ItemId, int> Takes(RecipeDef recipe, int count, ItemId? guide)
        {
            var takes = new Dictionary<ItemId, int>();
            foreach (var (item, n) in recipe.Needs) takes[item] = n * (recipe.IsSmelt ? count : 1);
            if (guide is ItemId g) takes[g] = takes.GetValueOrDefault(g) + 1;
            return takes;
        }

        /// <summary>Whether this craft could start now; changes nothing. count matters only for an ingot batch.</summary>
        public static CraftResult Check(RecipeId id, int count, ItemId? guide)
        {
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
            if ((uint)id >= (uint)Recipes.All.Count || !Session.Crafts.Knows(id)) return CraftResult.UnknownRecipe;
            var recipe = Recipes.Get(id);
            if (Session.Crafts.Skill(recipe.Profession) < recipe.Level) return CraftResult.SkillTooLow;
            if (guide is ItemId g && !Guides(recipe, g)) return CraftResult.BadGuide;
            var bag = Session.Inventory;
            if (Takes(recipe, count, guide).Any(t => bag.Count(t.Key) < t.Value)) return CraftResult.MissingMaterials;
            // shortcut: room is judged before the inputs leave, so a full bag whose last stack the craft would empty still says full; upgrade if players hit it.
            return bag.Room(recipe.Output) < (recipe.IsSmelt ? count : 1) ? CraftResult.InventoryFull : CraftResult.Ok;
        }

        /// <summary>
        /// Checks, then crafts: the inputs and the guide are spent, the item (or ingots) lands in the bag and the skill grows.
        /// Dice order: failure (equipment only), rarity, the equipment roll, skill gain (once per ingot in a batch). A failure keeps the gain but makes nothing.
        /// </summary>
        public static CraftOutcome Craft(RecipeId id, int count, ItemId? guide, Random dice)
        {
            if (dice == null) throw new ArgumentNullException(nameof(dice));
            var refused = Check(id, count, guide);
            if (refused != CraftResult.Ok) return new CraftOutcome(refused);

            var recipe = Recipes.Get(id);
            var crafts = Session.Crafts;
            int skill = crafts.Skill(recipe.Profession);
            ItemInstance? made = null;
            int madeCount = 0;
            if (recipe.IsSmelt)
            {
                made = ItemInstance.Standard(recipe.Output);
                madeCount = count;
            }
            else if (!(dice.NextDouble() < FailChance(recipe, skill)))
            {
                made = Make(recipe, guide, skill, dice);
                madeCount = 1;
            }

            if (made is ItemInstance item && !Session.Inventory.TryAdd(item, madeCount)) return new CraftOutcome(CraftResult.InventoryFull);
            foreach (var take in Takes(recipe, count, guide)) Session.Inventory.Remove(take.Key, take.Value);

            // an ingot batch earns per ingot, and the colour can change part-way; the outcome reports the real skill change
            for (int i = recipe.IsSmelt ? count : 1; i > 0; i--)
                crafts.AddSkill(recipe.Profession, Gain(Color(recipe.Level, crafts.Skill(recipe.Profession)), dice));
            int gain = crafts.Skill(recipe.Profession) - skill;
            return made == null ? new CraftOutcome(CraftResult.Failed, null, 0, gain) : new CraftOutcome(CraftResult.Ok, made, madeCount, gain);
        }

        static ItemInstance Make(RecipeDef recipe, ItemId? guide, int skill, Random dice)
        {
            var rarity = RollRarity(skill, dice);
            if (guide is ItemId g && IsHeart(g) || recipe.Needs.Any(n => IsHeart(n.Item))) rarity = (ItemRarity)Math.Max((int)rarity, (int)ItemRarity.Rare);
            bool uniqueArmor = recipe.Master && Items.Get(recipe.Output).Kind == ItemKind.Armor;
            var item = EquipmentRoll.Roll(recipe.Output, rarity, dice, uniqueArmor ? Tuning.MasterArmorScale : Tuning.CraftPrimaryScale);
            if (guide is ItemId used && Guide(used) is (ItemStat stat, int value))
                // the item's own stat grows by it; any other stat becomes at least it
                item = item.With(stat, stat == EquipmentRoll.PrimaryOf(recipe.Output) ? item.Get(stat) + value : Math.Max(item.Get(stat), value));
            return item;
        }

        static int Gain(CraftColor color, Random dice) => color switch
        {
            CraftColor.Orange or CraftColor.Yellow => 1,
            CraftColor.Green => dice.NextDouble() < Tuning.CraftGreenGain ? 1 : 0,
            _ => 0,
        };

        // One row per profession, in Profession order (a new profession needs its row); each lists the master recipe of floors 1, 2, 3.
        static readonly RecipeId[][] MasterByFloor =
        {
            new[] { RecipeId.GroveFang, RecipeId.MirageCutter, RecipeId.CrownBreaker },
            new[] { RecipeId.GroveGrip, RecipeId.MirageStride, RecipeId.SnowVest },
            new[] { RecipeId.GroveSeal, RecipeId.MirageTorc, RecipeId.FrostLoop },
        };

        /// <summary>
        /// An elite may drop its own floor's master recipe of each profession the hero holds, once each: one die per profession,
        /// in Profession order, none for a profession not held or whose recipe is already taught. The caller teaches them (Session.Crafts.Teach).
        /// </summary>
        public static IReadOnlyList<RecipeId> RollMasterRecipes(Foe foe, Random dice)
        {
            var dropped = new List<RecipeId>();
            if (EliteRoster.Find(foe) == null) return dropped;
            int floor = Loot.FloorOf(foe);
            for (int p = 0; p < MasterByFloor.Length; p++)
            {
                var recipe = MasterByFloor[p][floor - 1];
                if (!Session.Crafts.Has((Profession)p) || Session.Crafts.Taught.Contains(recipe)) continue;
                if (dice.NextDouble() < Tuning.MasterRecipeChance) dropped.Add(recipe);
            }
            return dropped;
        }
    }
}

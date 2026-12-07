using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Appended only (saves store the names).</summary>
    public enum RecipeId
    {
        CopperIngot, CopperDagger, CopperGloves, CopperBoots, CopperHelmet, CopperSword, CopperLeggings,
        CopperRapier, CopperShield, CopperKatana, CopperChest, CopperGreatsword, GroveFang,
    }

    public sealed class RecipeDef
    {
        public readonly RecipeId Id;
        public readonly string Name;            // the output item's name
        public readonly Profession Profession;
        public readonly int Level;              // smithing skill needed to make it
        public readonly ItemId Output;
        public readonly IReadOnlyList<(ItemId Item, int Count)> Needs;
        public readonly int? Price;             // the trainer's price; null: not for sale
        public readonly int? AutoAt;            // known on its own from this skill; null: bought or dropped
        public readonly bool Master;            // a drop only (floor-1 elites)
        public readonly string Group;           // the recipe list's heading
        public bool IsSmelt => Id == RecipeId.CopperIngot;

        internal RecipeDef(RecipeId id, int level, ItemId output, (ItemId, int)[] needs, int? price = null, int? autoAt = null, bool master = false)
        {
            Id = id; Level = level; Output = output; Needs = needs; Price = price; AutoAt = autoAt; Master = master;
            Name = Items.Get(output).Name;
            Profession = Profession.Smithing;
            Group = master ? "Usta" : "Bakır";
        }
    }

    /// <summary>The recipe table, the only place recipe numbers live (plan "Tarifler").</summary>
    public static class Recipes
    {
        public static readonly IReadOnlyList<RecipeDef> All = new[] // rows in enum order
        {
            new RecipeDef(RecipeId.CopperIngot, 1, ItemId.CopperIngot, new[] { (ItemId.CopperOre, 2) }, autoAt: 1),
            new RecipeDef(RecipeId.CopperDagger, 1, ItemId.CopperDagger, new[] { (ItemId.CopperIngot, 2), (ItemId.SlimeJelly, 1) }, autoAt: 1),
            new RecipeDef(RecipeId.CopperGloves, 5, ItemId.CopperGloves, new[] { (ItemId.CopperIngot, 2), (ItemId.SlimeJelly, 2) }, price: 20),
            new RecipeDef(RecipeId.CopperBoots, 8, ItemId.CopperBoots, new[] { (ItemId.CopperIngot, 3), (ItemId.WolfPelt, 1) }, price: 25),
            new RecipeDef(RecipeId.CopperHelmet, 12, ItemId.CopperHelmet, new[] { (ItemId.CopperIngot, 3), (ItemId.ArcherFletching, 2) }, price: 30),
            new RecipeDef(RecipeId.CopperSword, 15, ItemId.CopperSword, new[] { (ItemId.CopperIngot, 4), (ItemId.WolfPelt, 2) }, autoAt: 15),
            new RecipeDef(RecipeId.CopperLeggings, 18, ItemId.CopperLeggings, new[] { (ItemId.CopperIngot, 4), (ItemId.WolfPelt, 2) }, price: 35),
            new RecipeDef(RecipeId.CopperRapier, 22, ItemId.CopperRapier, new[] { (ItemId.CopperIngot, 4), (ItemId.ArcherFletching, 2) }, price: 40),
            new RecipeDef(RecipeId.CopperShield, 25, ItemId.CopperShield, new[] { (ItemId.CopperIngot, 5), (ItemId.BoarTusk, 2) }, autoAt: 25),
            new RecipeDef(RecipeId.CopperKatana, 28, ItemId.CopperKatana, new[] { (ItemId.CopperIngot, 4), (ItemId.WolfPelt, 2) }, price: 50),
            new RecipeDef(RecipeId.CopperChest, 32, ItemId.CopperChest, new[] { (ItemId.CopperIngot, 6), (ItemId.BoarTusk, 3) }, price: 55),
            new RecipeDef(RecipeId.CopperGreatsword, 35, ItemId.CopperGreatsword, new[] { (ItemId.CopperIngot, 6), (ItemId.BoarTusk, 2), (ItemId.ArcherFletching, 2) }, price: 60),
            new RecipeDef(RecipeId.GroveFang, 30, ItemId.GroveFang, new[] { (ItemId.CopperIngot, 5), (ItemId.ForestHeart, 1), (ItemId.WolfPelt, 2) }, master: true),
        };

        public static RecipeDef Get(RecipeId id) => All[(int)id];
    }
}

using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Appended only (saves store the names).</summary>
    public enum Profession { Smithing, Tailoring, Jewelcrafting }
    public enum LearnResult { Ok, AlreadyKnown, SlotsFull, NotEnoughGold, SkillTooLow, NotForSale, NoProfession }

    /// <summary>
    /// The hero's professions: up to <c>slots</c> main ones, each with a skill 1..ProfessionSkillMax, and the recipes taught by a
    /// trainer or a drop. Taught recipes outlive a dropped profession; earned ones (AutoAt) follow the skill.
    /// </summary>
    public sealed class ProfessionBook
    {
        readonly int _slots;
        readonly List<Profession> _main = new List<Profession>();
        readonly int[] _skill = new int[Enum.GetValues(typeof(Profession)).Length]; // 0: not learned
        readonly SortedSet<RecipeId> _taught = new SortedSet<RecipeId>();

        public ProfessionBook(int slots = Tuning.MainProfessionSlots) { _slots = slots; }

        public IReadOnlyList<Profession> Main => _main;
        public IEnumerable<RecipeId> Taught => _taught;
        public bool Has(Profession profession) => _main.Contains(profession);
        public int Skill(Profession profession) => _skill[(int)profession];

        /// <summary>Adds to the skill of a learned profession, kept within 1..ProfessionSkillMax. Not learned: nothing happens.</summary>
        public void AddSkill(Profession profession, int amount)
        {
            if (Has(profession)) _skill[(int)profession] = Math.Clamp(_skill[(int)profession] + amount, 1, Tuning.ProfessionSkillMax);
        }

        public LearnResult Learn(Profession profession)
        {
            if (Has(profession)) return LearnResult.AlreadyKnown;
            if (_main.Count >= _slots) return LearnResult.SlotsFull;
            _main.Add(profession);
            _skill[(int)profession] = 1;
            return LearnResult.Ok;
        }

        /// <summary>The skill is lost; taught recipes stay.</summary>
        public void Drop(Profession profession)
        {
            _main.Remove(profession);
            _skill[(int)profession] = 0;
        }

        public bool Knows(RecipeId id)
        {
            var recipe = Recipes.Get(id);
            return Has(recipe.Profession) && (_taught.Contains(id) || recipe.AutoAt is int at && at <= Skill(recipe.Profession));
        }

        public void Teach(RecipeId id) => _taught.Add(id);
    }

    /// <summary>The trainers' side of Session.Crafts: learning a profession and buying recipes.</summary>
    public static class Trainer
    {
        public static string Name(Profession profession) => profession switch
        {
            Profession.Smithing => "Demircilik",
            Profession.Tailoring => "Terzilik",
            Profession.Jewelcrafting => "Kuyumculuk",
            _ => throw new ArgumentOutOfRangeException(nameof(profession)),
        };

        public static LearnResult Learn(Profession profession) => Session.Crafts.Learn(profession);

        /// <summary>A refused buy changes nothing. Needs the profession, a recipe level within the skill, and the gold.</summary>
        public static LearnResult Buy(RecipeId id)
        {
            var recipe = Recipes.Get(id);
            var crafts = Session.Crafts;
            if (recipe.Price is not int price) return LearnResult.NotForSale;
            if (!crafts.Has(recipe.Profession)) return LearnResult.NoProfession;
            if (crafts.Knows(id)) return LearnResult.AlreadyKnown;
            if (crafts.Skill(recipe.Profession) < recipe.Level) return LearnResult.SkillTooLow;
            if (!Session.TrySpend(price)) return LearnResult.NotEnoughGold;
            crafts.Teach(id);
            return LearnResult.Ok;
        }
    }
}

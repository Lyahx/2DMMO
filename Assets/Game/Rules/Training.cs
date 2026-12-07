namespace Game.Rules
{
    public enum RespecResult { Ok, NothingSpent, WeaponEquipped, NotEnoughGold }

    public static class Training
    {
        /// <summary>Refunds spent points for gold. Mastery and all gear rolls remain. Take off a restricted blade first.</summary>
        public static RespecResult Respec()
        {
            var build = Session.Progression.Build;
            if (!build.HasSpend) return RespecResult.NothingSpent;
            var inventory = Session.Inventory;
            if (RequiresTraining(inventory.Weapon) || RequiresTraining(inventory.OffHand) || Items.IsDualSword(inventory.OffHand))
                return RespecResult.WeaponEquipped;
            if (!Session.TrySpend(Tuning.RespecPrice)) return RespecResult.NotEnoughGold;
            build.Reset();
            return RespecResult.Ok;
        }

        static bool RequiresTraining(ItemId? item) => item is ItemId weapon &&
            (Stats.RequiredStrength(weapon) > 0 || Stats.RequiredAgility(weapon) > 0);
    }
}

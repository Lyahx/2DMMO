using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>One result code per refusal, so the UI can show the right warning.</summary>
    public enum ShopResult { Ok, NotEnoughGold, InventoryFull, CannotSell, Empty }

    public readonly struct ShopEntry
    {
        public readonly ItemId? Item; // null: a potion (goes to Session.Potions, not the inventory)
        public readonly int Price;
        public ShopEntry(ItemId? item, int price) { Item = item; Price = price; }
    }

    /// <summary>Bora's shop, on Session's gold, inventory and potions. A refused call changes nothing.</summary>
    public static class Shop
    {
        public const int PotionIndex = 3;

        public static readonly IReadOnlyList<ShopEntry> Stock = new[]
        {
            new ShopEntry(ItemId.SteelSword, Items.Get(ItemId.SteelSword).Buy.Value),
            new ShopEntry(ItemId.LeatherArmor, Items.Get(ItemId.LeatherArmor).Buy.Value),
            new ShopEntry(ItemId.ChainArmor, Items.Get(ItemId.ChainArmor).Buy.Value),
            new ShopEntry(null, Tuning.PotionPrice),
            new ShopEntry(ItemId.GuardGreatsword, Items.Get(ItemId.GuardGreatsword).Buy.Value),
            new ShopEntry(ItemId.GuardKatana, Items.Get(ItemId.GuardKatana).Buy.Value),
            new ShopEntry(ItemId.GuardRapier, Items.Get(ItemId.GuardRapier).Buy.Value),
            new ShopEntry(ItemId.GuardDagger, Items.Get(ItemId.GuardDagger).Buy.Value),
            new ShopEntry(ItemId.GuardShield, Items.Get(ItemId.GuardShield).Buy.Value),
        };

        /// <summary>Gold is checked first; a potion needs no inventory room.</summary>
        public static ShopResult Buy(ShopEntry entry)
        {
            if (Session.Gold < entry.Price) return ShopResult.NotEnoughGold;
            if (entry.Item is ItemId item) { if (!Session.Inventory.TryAdd(item)) return ShopResult.InventoryFull; }
            else Session.Potions.Add(1);
            Session.TrySpend(entry.Price);
            return ShopResult.Ok;
        }

        /// <summary>
        /// Sells from this slot at Items.Sell each; a count above the stack sells the whole stack.
        /// Items with Sell 0 (starting gear, the forest sword: one boss drop, gone for good if sold by mistake) cannot be sold.
        /// Worn gear is not in a slot, so it cannot be sold either.
        /// </summary>
        public static ShopResult Sell(int slot, int count = 1)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (Session.Inventory[slot] is not ItemStack s) return ShopResult.Empty;
            int price = Items.Get(s.Item).Sell;
            if (price == 0) return ShopResult.CannotSell;
            count = Math.Min(count, s.Count);
            Session.Inventory.RemoveAt(slot, count);
            Session.AddGold(price * count);
            return ShopResult.Ok;
        }
    }
}

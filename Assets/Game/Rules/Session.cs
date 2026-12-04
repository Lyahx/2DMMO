using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>
    /// What carries across scenes for one run. ToSave and Load turn it into a save file's data and back (SaveSlots writes the file).
    /// Static, and domain reload is off on Enter Play Mode, so it survives between Play runs: the game calls Reset() when a run starts.
    /// </summary>
    public static class Session
    {
        // Scene names, the only place they are spelled out.
        public const string Kasaba = "Kasaba", Kat1 = "Kat1";
        /// <summary>Where the crystal can take you, in menu order. Stage 5 adds floor 2.</summary>
        public static readonly IReadOnlyList<string> Places = new[] { Kasaba, Kat1 };

        public static PotionBag Potions { get; private set; } = new PotionBag();
        // Floor 1: the boss stays dead (its door open), the chest stays open.
        public static bool BossDefeated { get; set; }
        public static bool ChestOpened { get; set; }

        public static int Gold { get; private set; }
        public static Inventory Inventory { get; private set; } = new Inventory();
        public static Progression Progression { get; private set; } = new Progression();
        public static Quests Quests { get; private set; } = new Quests();

        /// <summary>The save slot (1-3) this run writes to; null: an unsaved run (Play started straight in Kat1 or the Diorama).</summary>
        public static int? Slot { get; set; }
        /// <summary>The scene the hero is in, where a loaded save returns to.</summary>
        public static string Scene { get; set; }
        /// <summary>Seconds played, for the slot list.</summary>
        public static float PlayTime { get; set; }
        static int? _pendingHeroHp;

        /// <summary>The loaded save's hero health, once: the first spawn after loading takes it, later ones start full.</summary>
        public static int? TakePendingHeroHp()
        {
            var hp = _pendingHeroHp;
            _pendingHeroHp = null;
            return hp;
        }

        /// <summary>heroHp comes from the hero in the scene: Session does not track live health.</summary>
        public static SaveData ToSave(int heroHp)
        {
            var slots = new SlotData[Tuning.InventorySlots];
            for (int i = 0; i < slots.Length; i++)
                slots[i] = Inventory[i] is ItemStack s ? new SlotData(SaveData.Name(s.Item), s.Count) : new SlotData("", 0);
            return new SaveData
            {
                Level = Progression.Level, Xp = Progression.Xp, Gold = Gold, Potions = Potions.Count,
                Slots = slots, Weapon = SaveData.Name(Inventory.Weapon), Armor = SaveData.Name(Inventory.Armor),
                Quest = Quests.Index, QuestAccepted = Quests.Accepted, Slimes = Quests.Slimes,
                BossDefeated = BossDefeated, ChestOpened = ChestOpened, Scene = Scene, HeroHp = heroHp, PlayTime = PlayTime,
            };
        }

        /// <summary>Takes data SaveSlots.Read returned Ok. Leaves Slot alone: whoever loads picks it.</summary>
        public static void Load(SaveData data)
        {
            var stacks = new ItemStack?[Tuning.InventorySlots];
            for (int i = 0; i < stacks.Length; i++)
                if (SaveData.Item(data.Slots[i].Item) is ItemId id) stacks[i] = new ItemStack(id, data.Slots[i].Count);
            Inventory = new Inventory(stacks, SaveData.Item(data.Weapon), SaveData.Item(data.Armor));
            Progression = new Progression(data.Level, data.Xp);
            Quests = new Quests(data.Quest, data.QuestAccepted, data.Slimes);
            Potions = new PotionBag(data.Potions);
            Gold = data.Gold;
            BossDefeated = data.BossDefeated;
            ChestOpened = data.ChestOpened;
            Scene = data.Scene;
            _pendingHeroHp = data.HeroHp;
            PlayTime = data.PlayTime;
        }

        public static void AddGold(int amount)
        {
            if (amount < 0) throw new System.ArgumentOutOfRangeException(nameof(amount));
            Gold += amount;
        }

        /// <summary>False, and nothing spent, when there is not enough: gold never goes below zero.</summary>
        public static bool TrySpend(int amount)
        {
            if (amount < 0) throw new System.ArgumentOutOfRangeException(nameof(amount));
            if (amount > Gold) return false;
            Gold -= amount;
            return true;
        }

        /// <summary>The hero died: DeathGoldLoss of the gold, rounded down, comes off (9 -> 0, 10 -> 1, 125 -> 12). Returns what it took.</summary>
        public static int LoseDeathGold()
        {
            int lost = (int)(Gold * Tuning.DeathGoldLoss);
            Gold -= lost;
            return lost;
        }

        public static void Reset()
        {
            Potions = new PotionBag();
            BossDefeated = ChestOpened = false;
            Gold = 0;
            Inventory = new Inventory();
            Progression = new Progression();
            Quests = new Quests();
            Slot = null;
            Scene = null;
            PlayTime = 0;
            _pendingHeroHp = null;
        }
    }
}

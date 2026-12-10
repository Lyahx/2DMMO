using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Rules
{
    public enum FloorReward { BossSword, ChestSword }

    /// <summary>
    /// What carries across scenes for one run. ToSave and Load turn it into a save file's data and back (SaveSlots writes the file).
    /// Static, and domain reload is off on Enter Play Mode, so it survives between Play runs: the game calls Reset() when a run starts.
    /// </summary>
    public static class Session
    {
        // Scene names, the only place they are spelled out.
        public const string Kasaba = "Kasaba", Kat1 = "Kat1", Kat2 = "Kat2", Kat3 = "Kat3";
        public static readonly IReadOnlyList<string> Places = new[] { Kasaba, Kat1, Kat2, Kat3 };
        public static bool CanVisit(string place) => place switch
        {
            Kasaba or Kat1 => true,
            Kat2 => BossDefeated,
            Kat3 => BossDefeated && DesertGuardianDefeated,
            _ => false,
        };

        public static PotionBag Potions { get; private set; } = new PotionBag();
        // Progress, set once for good: a beaten floor boss's door stays open (the boss itself comes back, BossRespawn); the chest stays open.
        public static bool BossDefeated { get; set; }
        public static bool DesertGuardianDefeated { get; set; }
        public static bool FrostGuardianDefeated { get; set; }
        public static bool ChestOpened { get; set; }
        static readonly float[] _respawnAt = new float[Enum.GetValues(typeof(FloorBoss)).Length];

        /// <summary>Play time (Session.PlayTime seconds) when a beaten boss is back; 0: ready.</summary>
        public static float RespawnAt(FloorBoss boss) => _respawnAt[(int)boss];
        public static void SetRespawnAt(FloorBoss boss, float at) => _respawnAt[(int)boss] = at;
        static readonly float[] _miniBossRespawnAt = new float[MiniBossRoster.All.Count];
        static readonly MiniBossRoll?[] _miniBossRolls = new MiniBossRoll?[MiniBossRoster.All.Count];

        /// <summary>Play time when a beaten mini boss (MiniBossDesign.Index) is back; 0: ready.</summary>
        public static float MiniBossRespawnAt(int index) => _miniBossRespawnAt[index];
        public static void SetMiniBossRespawnAt(int index, float at) => _miniBossRespawnAt[index] = at;
        /// <summary>What a mini boss stands as (spot and affixes); null: not rolled yet (a new game, or an old save).</summary>
        public static MiniBossRoll? StoredRoll(int index) => _miniBossRolls[index];
        public static void Store(int index, MiniBossRoll roll) => _miniBossRolls[index] = roll;
        static ItemInstance? _pendingBossSword, _pendingChestSword;

        public static ItemInstance? PendingReward(FloorReward reward) => RewardSlot(reward);

        /// <summary>Records the exact one-time roll before any reward side effect can save the run.</summary>
        public static bool RememberReward(FloorReward reward, ItemInstance item)
        {
            if (item.Id != RewardItem(reward) || !item.IsValid())
                throw new ArgumentException("Invalid floor reward.", nameof(item));
            ref var pending = ref RewardSlot(reward);
            if (pending.HasValue) return false;
            pending = item;
            return true;
        }

        /// <summary>Moves the pending roll into the bag. A full bag leaves the reward pending.</summary>
        public static bool TryCollectReward(FloorReward reward, ItemInstance item)
        {
            ref var pending = ref RewardSlot(reward);
            if (pending is not ItemInstance saved || !saved.Equals(item) || !Inventory.TryAdd(saved)) return false;
            pending = null;
            return true;
        }

        internal static ItemId RewardItem(FloorReward reward) => reward switch
        {
            FloorReward.BossSword => ItemId.ForestSword,
            FloorReward.ChestSword => ItemId.SteelSword,
            _ => throw new ArgumentOutOfRangeException(nameof(reward))
        };

        static ref ItemInstance? RewardSlot(FloorReward reward)
        {
            switch (reward)
            {
                case FloorReward.BossSword: return ref _pendingBossSword;
                case FloorReward.ChestSword: return ref _pendingChestSword;
                default: throw new ArgumentOutOfRangeException(nameof(reward));
            }
        }

        public static int Gold { get; private set; }
        public static Inventory Inventory { get; private set; } = new Inventory();
        public static Progression Progression { get; private set; } = new Progression();
        public static Quests Quests { get; private set; } = new Quests();
        public static MapExploration Exploration { get; private set; } = new MapExploration();

        /// <summary>The hero's professions, their skill and the recipes taught (v1.6); Reset and Load replace the whole book.</summary>
        public static ProfessionBook Crafts { get; private set; } = new ProfessionBook();

        static int _gatherSkill = 1;
        /// <summary>Gathering skill, 1..Tuning.GatherSkillMax. Out of range is clamped, so a save never holds a value its own check refuses.</summary>
        public static int GatherSkill
        {
            get => _gatherSkill;
            set => _gatherSkill = Math.Clamp(value, 1, Tuning.GatherSkillMax);
        }

        /// <summary>The save slot (1-3) this run writes to; null: an unsaved run (Play started straight in Kat1 or the Diorama).</summary>
        public static int? Slot { get; set; }
        /// <summary>The town opens on the title screen (with no slot loaded): true as a run starts and when the Esc menu goes
        /// back to it; any travel clears it, so an unsaved run started in Kat1 never meets the title.</summary>
        public static bool ShowTitle { get; set; }
        /// <summary>The scene the hero is in, where a loaded save returns to.</summary>
        public static string Scene { get; set; }
        /// <summary>Seconds played, for the slot list and the bosses' respawn clock. Whole seconds while playing (AddPlayTime).</summary>
        public static float PlayTime { get; set; }
        static double _playCarry; // played time under a second, not on PlayTime yet

        /// <summary>
        /// Adds a frame's real time. Only whole seconds reach the float PlayTime, so a tiny frame time never rounds away on a
        /// large total (exact up to 2^24 s, ~194 days).
        /// </summary>
        public static void AddPlayTime(float dt)
        {
            _playCarry += dt;
            double whole = Math.Floor(_playCarry);
            PlayTime += (float)whole;
            _playCarry -= whole;
        }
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
                slots[i] = Inventory[i] is ItemStack s ? new SlotData(s) : new SlotData("", 0);
            var equipment = new List<WornItemData>();
            foreach (EquipmentSlot slot in System.Enum.GetValues(typeof(EquipmentSlot)))
                if (Inventory.Equipped(slot) is ItemInstance item) equipment.Add(new WornItemData(slot, item));
            var save = new SaveData
            {
                Level = Progression.Level, Xp = Progression.Xp, Gold = Gold, Potions = Potions.Count,
                Build = Progression.Build.Snapshot(),
                Exploration = Exploration.Snapshot(),
                Gathering = GatherSkill,
                Professions = Crafts.Main.Count == 0 ? null : Crafts.Main.Select(p => p.ToString()).ToArray(),
                Recipes = Crafts.Taught.Any() ? Crafts.Taught.Select(r => r.ToString()).ToArray() : null,
                Slots = slots, Weapon = SaveData.Name(Inventory.Weapon), Armor = SaveData.Name(Inventory.Armor), Equipment = equipment.ToArray(),
                Quest = Quests.Index, QuestAccepted = Quests.Accepted, Slimes = Quests.Slimes,
                BossDefeated = BossDefeated, DesertGuardianDefeated = DesertGuardianDefeated,
                FrostGuardianDefeated = FrostGuardianDefeated,
                BossRespawnAt = RespawnAt(FloorBoss.Grove), DesertRespawnAt = RespawnAt(FloorBoss.Desert), FrostRespawnAt = RespawnAt(FloorBoss.Frost),
                MiniBossRespawnAt = (float[])_miniBossRespawnAt.Clone(),
                MiniBossSpot = _miniBossRolls.Select(r => r?.Spot ?? -1).ToArray(),
                MiniBossAffixes = _miniBossRolls.Select(r => r is { } roll ? SaveData.Mask(roll.Affixes) : 0).ToArray(),
                ChestOpened = ChestOpened, Scene = Scene, HeroHp = heroHp, PlayTime = PlayTime,
                PendingBossSword = _pendingBossSword is ItemInstance bossSword ? new ItemRollData(bossSword) : null,
                PendingChestSword = _pendingChestSword is ItemInstance chestSword ? new ItemRollData(chestSword) : null,
            };
            foreach (Profession profession in System.Enum.GetValues(typeof(Profession)))
                save.SetSkill(profession, Crafts.Skill(profession));
            return save;
        }

        /// <summary>Takes data SaveSlots.Read returned Ok. Leaves Slot alone: whoever loads picks it.</summary>
        public static void Load(SaveData data)
        {
            var stacks = new ItemStack?[Tuning.InventorySlots];
            for (int i = 0; i < stacks.Length; i++)
            {
                var slot = data.Slots[i];
                if (SaveData.Item(slot.Item) is not ItemId id) continue;
                if (slot.Roll == null) stacks[i] = new ItemStack(id, slot.Count);
                else if (slot.Roll.TryRead(id, out var instance)) stacks[i] = new ItemStack(instance, slot.Count);
                else throw new System.ArgumentException("Invalid item roll.", nameof(data));
            }
            if (!data.TryReadCharacter(out var equipment, out var build))
                throw new System.ArgumentException("Invalid character build or equipped items.", nameof(data));
            var exploration = MapExploration.Restore(data.Exploration);
            if (!data.TryReadFloorRewards(out var bossSword, out var chestSword))
                throw new ArgumentException("Invalid floor rewards.", nameof(data));
            if (!data.TryReadCrafts(out var crafts))
                throw new ArgumentException("Invalid professions or recipes.", nameof(data));
            Inventory = new Inventory(stacks, equipment);
            Progression = new Progression(data.Level, data.Xp, build);
            Quests = new Quests(data.Quest, data.QuestAccepted, data.Slimes);
            Exploration = exploration;
            Crafts = crafts;
            GatherSkill = data.Gathering; // 0: a save from before gathering, the clamp makes it 1
            Gathering.ResetSpots();
            Potions = new PotionBag(data.Potions);
            Gold = data.Gold;
            BossDefeated = data.BossDefeated;
            DesertGuardianDefeated = data.DesertGuardianDefeated;
            FrostGuardianDefeated = data.FrostGuardianDefeated;
            SetRespawnAt(FloorBoss.Grove, data.BossRespawnAt);
            SetRespawnAt(FloorBoss.Desert, data.DesertRespawnAt);
            SetRespawnAt(FloorBoss.Frost, data.FrostRespawnAt);
            for (int i = 0; i < _miniBossRolls.Length; i++) // a missing or invalid entry means ready and unrolled, never a refused save
            {
                _miniBossRespawnAt[i] = data.ReadMiniBossTimer(i);
                _miniBossRolls[i] = data.ReadMiniBossRoll(i);
            }
            ChestOpened = data.ChestOpened;
            _pendingBossSword = bossSword;
            _pendingChestSword = chestSword;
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
            BossDefeated = DesertGuardianDefeated = FrostGuardianDefeated = ChestOpened = false;
            _pendingBossSword = _pendingChestSword = null;
            Array.Clear(_respawnAt, 0, _respawnAt.Length);
            Array.Clear(_miniBossRespawnAt, 0, _miniBossRespawnAt.Length);
            Array.Clear(_miniBossRolls, 0, _miniBossRolls.Length);
            Gold = 0;
            Inventory = new Inventory();
            Progression = new Progression();
            Quests = new Quests();
            Exploration = new MapExploration();
            Crafts = new ProfessionBook();
            GatherSkill = 1;
            Gathering.ResetSpots();
            Slot = null;
            Scene = null;
            PlayTime = 0;
            _playCarry = 0;
            _pendingHeroHp = null;
        }
    }
}

using System;
using System.Linq;
using System.Runtime.Serialization;

namespace Game.Rules
{
    /// <summary>One inventory slot. Rolled equipment carries its exact bonuses; an empty slot is "" and 0.</summary>
    [DataContract]
    public struct SlotData
    {
        [DataMember(IsRequired = true)] public string Item;
        [DataMember(IsRequired = true)] public int Count;
        [DataMember(EmitDefaultValue = false)] public ItemRollData Roll;
        public SlotData(string item, int count) { Item = item; Count = count; Roll = null; }

        internal SlotData(ItemStack stack) : this(SaveData.Name(stack.Item), stack.Count)
        {
            if (Items.Get(stack.Item).Slot != null) Roll = new ItemRollData(stack.Instance);
        }
    }

    [DataContract]
    public sealed class ItemRollData
    {
        [DataMember(IsRequired = true)] public string Rarity;
        [DataMember(IsRequired = true)] public int Attack;
        [DataMember(IsRequired = true)] public int MaxHp;
        [DataMember(IsRequired = true)] public int DamageReduction;
        [DataMember(IsRequired = true)] public int CriticalChance;
        [DataMember(IsRequired = true)] public int AttackSpeed;
        [DataMember(IsRequired = true)] public int HealthRegen;
        [DataMember(IsRequired = true)] public int Sockets;

        internal ItemRollData(ItemInstance instance)
        {
            Rarity = instance.Rarity.ToString();
            Attack = instance.Attack;
            MaxHp = instance.MaxHp;
            DamageReduction = instance.DamageReduction;
            CriticalChance = instance.CriticalChance;
            AttackSpeed = instance.AttackSpeed;
            HealthRegen = instance.HealthRegen;
            Sockets = instance.Sockets;
        }

        internal bool TryRead(ItemId id, out ItemInstance instance)
        {
            instance = default;
            if (Rarity == null || !Enum.IsDefined(typeof(ItemRarity), Rarity)) return false;
            var rarity = (ItemRarity)Enum.Parse(typeof(ItemRarity), Rarity);
            instance = new ItemInstance(id, rarity, Attack, MaxHp, DamageReduction, CriticalChance, AttackSpeed, HealthRegen, Sockets);
            return instance.IsValid();
        }
    }

    [DataContract]
    public sealed class WornItemData
    {
        [DataMember(IsRequired = true)] public string Slot;
        [DataMember(IsRequired = true)] public string Item;
        [DataMember(IsRequired = true)] public ItemRollData Roll;

        internal WornItemData(EquipmentSlot slot, ItemInstance instance)
        {
            Slot = slot.ToString();
            Item = SaveData.Name(instance.Id);
            Roll = new ItemRollData(instance);
        }
    }

    /// <summary>
    /// One save slot's file, flat so the JSON stays readable. Session.ToSave fills it, Session.Load reads it back.
    /// Items are ItemId names, so reordering the enum never shifts a save. Fields added after version 1 must not be
    /// IsRequired, so older saves still load.
    /// A new optional field with a non-zero default sets it in an [OnDeserializing] method: the serializer runs no initializers.
    /// </summary>
    [DataContract]
    public sealed class SaveData
    {
        public const int CurrentVersion = 4;

        [DataMember(IsRequired = true)] public int Version = CurrentVersion;
        [DataMember(IsRequired = true)] public int Level;
        [DataMember(IsRequired = true)] public int Xp;
        [DataMember(IsRequired = true)] public int Gold;
        [DataMember(IsRequired = true)] public int Potions;
        [DataMember(IsRequired = true)] public SlotData[] Slots;
        [DataMember(IsRequired = true)] public string Weapon;   // "" when nothing is worn
        [DataMember(IsRequired = true)] public string Armor;
        [DataMember(EmitDefaultValue = false)] public WornItemData[] Equipment;
        [DataMember(EmitDefaultValue = false)] public BuildSnapshot Build;
        [DataMember(EmitDefaultValue = false)] public MapExplorationData[] Exploration;
        [DataMember(EmitDefaultValue = false)] public int Gathering;  // gather skill; 0 (no field) reads as 1
        [DataMember(EmitDefaultValue = false)] public string[] Professions; // ProfessionBook.Main by name; no field: none learned
        [DataMember(EmitDefaultValue = false)] public int Smithing;         // its skill, 1..100 while the profession is held, else 0
        [DataMember(EmitDefaultValue = false)] public int Tailoring;        // the same for Terzilik; a save from before it has no field
        [DataMember(EmitDefaultValue = false)] public int Jewelcrafting;    // the same for Kuyumculuk (v1.7.4)
        [DataMember(EmitDefaultValue = false)] public string[] Recipes;     // recipes taught by a trainer or a drop, by name
        [DataMember(IsRequired = true)] public int Quest;       // Quests' raw state: first quest not handed in,
        [DataMember(IsRequired = true)] public bool QuestAccepted; // whether it was accepted,
        [DataMember(IsRequired = true)] public int Slimes;      // and slimes killed for the hunt
        [DataMember(IsRequired = true)] public bool BossDefeated;
        [DataMember(EmitDefaultValue = false)] public bool DesertGuardianDefeated;
        [DataMember(EmitDefaultValue = false)] public bool FrostGuardianDefeated;
        [DataMember(EmitDefaultValue = false)] public float BossRespawnAt, DesertRespawnAt, FrostRespawnAt; // play time a beaten boss is back; 0: ready
        // v1.7.1 mini bosses, by MiniBossDesign.Index. No field (an older save): all ready and unrolled. Entries that do not read are dropped one by one, never the save.
        [DataMember(EmitDefaultValue = false)] public float[] MiniBossRespawnAt; // play time each is back; 0: ready
        [DataMember(EmitDefaultValue = false)] public int[] MiniBossSpot;        // its rolled spot (index into Spots); -1: not rolled
        [DataMember(EmitDefaultValue = false)] public int[] MiniBossAffixes;     // its rolled affixes, bit (1 << MiniBossAffix)
        [DataMember(IsRequired = true)] public bool ChestOpened;
        [DataMember(EmitDefaultValue = false)] public ItemRollData PendingBossSword;
        [DataMember(EmitDefaultValue = false)] public ItemRollData PendingChestSword;
        [DataMember(IsRequired = true)] public string Scene;
        [DataMember(IsRequired = true)] public int HeroHp;
        [DataMember(IsRequired = true)] public float PlayTime;  // seconds

        public static string Name(ItemId? item) => item?.ToString() ?? "";
        public static ItemId? Item(string name) => string.IsNullOrEmpty(name) ? null : (ItemId)Enum.Parse(typeof(ItemId), name);

        /// <summary>The file is outside the game's control: anything Session.Load would trip on, or that breaks an Inventory rule, fails here.</summary>
        internal bool IsValid()
        {
            if (Version < 1 || Version > CurrentVersion) return false;
            if (Level < 1 || Level > Tuning.MaxLevel || Xp < 0 || Gold < 0 || Potions < 0 || HeroHp < 1) return false;
            if (float.IsNaN(PlayTime) || float.IsInfinity(PlayTime) || PlayTime < 0) return false;
            foreach (float at in new[] { BossRespawnAt, DesertRespawnAt, FrostRespawnAt })
                if (float.IsNaN(at) || float.IsInfinity(at) || at < 0) return false;
            if (Gathering < 0 || Gathering > Tuning.GatherSkillMax) return false;
            if (!TryReadCrafts(out _)) return false;
            if (Quest < 0 || Quest > Enum.GetValues(typeof(QuestId)).Length || Slimes < 0) return false;
            if (Slots == null || Slots.Length != Tuning.InventorySlots || !Session.Places.Contains(Scene)) return false;
            bool hasDesertProgress = Scene == Session.Kat2 || DesertGuardianDefeated ||
                Exploration?.Any(floor => floor?.Scene == Session.Kat2) == true;
            if (hasDesertProgress && (Version < 4 || !BossDefeated)) return false;
            bool hasIceProgress = Scene == Session.Kat3 || FrostGuardianDefeated ||
                Exploration?.Any(floor => floor?.Scene == Session.Kat3) == true;
            if (hasIceProgress && (Version < 4 || !BossDefeated || !DesertGuardianDefeated)) return false;
            foreach (var s in Slots)
            {
                if (string.IsNullOrEmpty(s.Item))
                {
                    if (s.Count != 0 || s.Roll != null) return false;
                    continue;
                }
                if (!TryReadItem(s.Item, out var id)) return false;
                if (s.Count < 1 || s.Count > Inventory.StackLimit(id)) return false;
                if (Version == 1)
                {
                    if (id > ItemId.WolfPelt || s.Roll != null) return false;
                }
                else if (Items.Get(id).Slot != null ? s.Roll == null || !s.Roll.TryRead(id, out _) : s.Roll != null) return false;
            }
            return TryReadCharacter(out _, out _) && MapExploration.IsValid(Exploration) && TryReadFloorRewards(out _, out _);
        }

        public static int Mask(MiniBossAffix[] affixes) => affixes.Aggregate(0, (mask, affix) => mask | 1 << (int)affix);

        /// <summary>When a mini boss is back: a missing, NaN, infinite or negative entry is ready (0).</summary>
        internal float ReadMiniBossTimer(int index)
        {
            if (!(index < MiniBossRespawnAt?.Length)) return 0f;
            float at = MiniBossRespawnAt[index];
            return float.IsNaN(at) || float.IsInfinity(at) || at < 0 ? 0f : at;
        }

        /// <summary>A stored roll if both its entries exist and hold: a spot the design has, one or two known affixes. Otherwise null (rolled anew).</summary>
        internal MiniBossRoll? ReadMiniBossRoll(int index)
        {
            if (!(index < MiniBossSpot?.Length) || !(index < MiniBossAffixes?.Length)) return null;
            int spot = MiniBossSpot[index], mask = MiniBossAffixes[index];
            var kinds = (MiniBossAffix[])Enum.GetValues(typeof(MiniBossAffix));
            if ((uint)spot >= (uint)MiniBossRoster.All[index].Spots.Length || mask <= 0 || mask >= 1 << kinds.Length) return null;
            var affixes = kinds.Where(a => (mask & 1 << (int)a) != 0).ToArray();
            return affixes.Length <= 2 ? new MiniBossRoll(spot, affixes) : null;
        }

        /// <summary>The skill field of a profession. A new profession needs its case here, in SetSkill and in the field list; the round-trip test catches a miss.</summary>
        public int SkillOf(Profession p) => p switch
        {
            Profession.Smithing => Smithing,
            Profession.Tailoring => Tailoring,
            Profession.Jewelcrafting => Jewelcrafting,
            _ => throw new ArgumentOutOfRangeException(nameof(p), p, "no save field for this profession"),
        };

        public void SetSkill(Profession p, int skill)
        {
            switch (p)
            {
                case Profession.Smithing: Smithing = skill; break;
                case Profession.Tailoring: Tailoring = skill; break;
                case Profession.Jewelcrafting: Jewelcrafting = skill; break;
                default: throw new ArgumentOutOfRangeException(nameof(p), p, "no save field for this profession");
            }
        }

        /// <summary>Each profession has its own skill field (named like it); a held profession needs a skill, a missing one needs none.</summary>
        internal bool TryReadCrafts(out ProfessionBook book)
        {
            book = new ProfessionBook();
            foreach (Profession profession in Enum.GetValues(typeof(Profession)))
                if (SkillOf(profession) < 0 || SkillOf(profession) > Tuning.ProfessionSkillMax) return false;
            foreach (var name in Professions ?? Array.Empty<string>())
            {
                if (name == null || !Enum.IsDefined(typeof(Profession), name)) return false;
                var profession = (Profession)Enum.Parse(typeof(Profession), name);
                if (book.Learn(profession) != LearnResult.Ok) return false; // twice, or more than the slots hold
                book.AddSkill(profession, SkillOf(profession) - 1);
            }
            foreach (Profession profession in Enum.GetValues(typeof(Profession)))
                if (book.Has(profession) != SkillOf(profession) > 0) return false;
            var seen = new System.Collections.Generic.HashSet<RecipeId>();
            foreach (var name in Recipes ?? Array.Empty<string>())
            {
                if (name == null || !Enum.IsDefined(typeof(RecipeId), name)) return false;
                var id = (RecipeId)Enum.Parse(typeof(RecipeId), name);
                if (!seen.Add(id)) return false;
                book.Teach(id);
            }
            return true;
        }

        internal bool TryReadFloorRewards(out ItemInstance? bossSword, out ItemInstance? chestSword)
        {
            bossSword = chestSword = null;
            // A save without these fields could already have awarded its swords. Never mint a replacement.
            if (PendingBossSword != null)
            {
                if (Version < 4 || !BossDefeated || !PendingBossSword.TryRead(Session.RewardItem(FloorReward.BossSword), out var sword))
                    return false;
                bossSword = sword;
            }
            if (PendingChestSword != null)
            {
                if (Version < 4 || !ChestOpened || !PendingChestSword.TryRead(Session.RewardItem(FloorReward.ChestSword), out var sword))
                    return false;
                chestSword = sword;
            }
            return true;
        }

        internal bool TryReadCharacter(out ItemInstance?[] equipment, out CharacterBuild build)
        {
            build = null;
            if (!TryReadEquipment(out equipment) || !TryReadBuild(out build)) return false;
            var main = equipment[(int)EquipmentSlot.MainHand]?.Id;
            var offHand = equipment[(int)EquipmentSlot.OffHand]?.Id;
            return Inventory.HandsCompatible(main, offHand, build.Knows(PassiveAbility.DualWield));
        }

        internal bool TryReadBuild(out CharacterBuild build)
        {
            build = null;
            if (Version < 3)
            {
                if (Build != null) return false;
                build = CharacterBuild.Legacy(Level);
                return true;
            }
            if (Build == null) return false;
            if (Version == 3 && (Build.GreatswordMastery != 0 || Build.KatanaMastery != 0 ||
                Build.RapierMastery != 0 || Build.DaggerMastery != 0 || Build.ShieldMastery != 0 || Build.DualMastery != 0 ||
                (Build.Learned & ~0b1111) != 0 || (Build.Passives & ~0b111) != 0 ||
                Build.Active == null || Build.Active.Any(skill => skill > 3))) return false;
            return CharacterBuild.TryRestore(Build, Level, out build);
        }

        internal bool TryReadEquipment(out ItemInstance?[] equipment)
        {
            equipment = new ItemInstance?[(int)EquipmentSlot.Ring2 + 1];
            if (Version == 1)
                return Equipment == null && ReadLegacy(Weapon, EquipmentSlot.MainHand, equipment) && ReadLegacy(Armor, EquipmentSlot.Chest, equipment);

            if (Equipment == null || Equipment.Length > equipment.Length) return false;
            foreach (var worn in Equipment)
            {
                if (worn == null || worn.Slot == null || !Enum.IsDefined(typeof(EquipmentSlot), worn.Slot) ||
                    !TryReadItem(worn.Item, out var id) || worn.Roll == null) return false;
                var slot = (EquipmentSlot)Enum.Parse(typeof(EquipmentSlot), worn.Slot);
                if (equipment[(int)slot] != null || !Items.Get(id).Fits(slot) || !worn.Roll.TryRead(id, out var instance)) return false;
                equipment[(int)slot] = instance;
            }
            var mainHand = equipment[(int)EquipmentSlot.MainHand]?.Id;
            var offHand = equipment[(int)EquipmentSlot.OffHand]?.Id;
            return Inventory.HandsCompatible(mainHand, offHand, Version == CurrentVersion) && Weapon == Name(mainHand) &&
                Armor == Name(equipment[(int)EquipmentSlot.Chest]?.Id);
        }

        bool TryReadItem(string name, out ItemId id)
        {
            id = default;
            if (!Known(name)) return false;
            id = Item(name).Value;
            return Version == CurrentVersion || id <= ItemId.GuardShield;
        }

        // IsDefined on a string matches names only, so "3" or "A, B" are refused.
        static bool Known(string name) => name != null && Enum.IsDefined(typeof(ItemId), name);

        static bool ReadLegacy(string name, EquipmentSlot slot, ItemInstance?[] equipment)
        {
            if (string.IsNullOrEmpty(name)) return true;
            if (!Known(name)) return false;
            var id = Item(name).Value;
            if (id > ItemId.WolfPelt || !Items.Get(id).Fits(slot)) return false;
            equipment[(int)slot] = ItemInstance.Standard(id);
            return true;
        }
    }
}

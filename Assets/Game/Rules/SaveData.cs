using System;
using System.Linq;
using System.Runtime.Serialization;

namespace Game.Rules
{
    /// <summary>One inventory slot in a save: an ItemId name and a count; "" and 0 for an empty slot.</summary>
    [DataContract]
    public struct SlotData
    {
        [DataMember(IsRequired = true)] public string Item;
        [DataMember(IsRequired = true)] public int Count;
        public SlotData(string item, int count) { Item = item; Count = count; }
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
        public const int CurrentVersion = 1;

        [DataMember(IsRequired = true)] public int Version = CurrentVersion;
        [DataMember(IsRequired = true)] public int Level;
        [DataMember(IsRequired = true)] public int Xp;
        [DataMember(IsRequired = true)] public int Gold;
        [DataMember(IsRequired = true)] public int Potions;
        [DataMember(IsRequired = true)] public SlotData[] Slots;
        [DataMember(IsRequired = true)] public string Weapon;   // "" when nothing is worn
        [DataMember(IsRequired = true)] public string Armor;
        [DataMember(IsRequired = true)] public int Quest;       // Quests' raw state: first quest not handed in,
        [DataMember(IsRequired = true)] public bool QuestAccepted; // whether it was accepted,
        [DataMember(IsRequired = true)] public int Slimes;      // and slimes killed for the hunt
        [DataMember(IsRequired = true)] public bool BossDefeated;
        [DataMember(IsRequired = true)] public bool ChestOpened;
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
            if (Quest < 0 || Quest > Enum.GetValues(typeof(QuestId)).Length || Slimes < 0) return false;
            if (Slots == null || Slots.Length != Tuning.InventorySlots || !Session.Places.Contains(Scene)) return false;
            foreach (var s in Slots)
                if (string.IsNullOrEmpty(s.Item) ? s.Count != 0
                    : !Known(s.Item) || s.Count < 1 || s.Count > Inventory.StackLimit(Item(s.Item).Value)) return false;
            return Worn(Weapon, ItemKind.Weapon) && Worn(Armor, ItemKind.Armor);
        }

        // IsDefined on a string matches names only, so "3" or "A, B" are refused.
        static bool Known(string name) => Enum.IsDefined(typeof(ItemId), name);
        static bool Worn(string name, ItemKind kind) => string.IsNullOrEmpty(name) || Known(name) && Items.Get(Item(name).Value).Kind == kind;
    }
}

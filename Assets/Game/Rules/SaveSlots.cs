using System;
using System.IO;
using System.Runtime.Serialization.Json;

namespace Game.Rules
{
    public enum SlotState { Empty, Ok, Unreadable }

    /// <summary>
    /// The three save files, slot1.json … slot3.json in one folder: Application.persistentDataPath in the game, a temp folder in tests.
    /// JsonUtility is out of reach here (Game.Rules has no engine references), DataContractJsonSerializer is plain .NET.
    /// </summary>
    public sealed class SaveSlots
    {
        public const int Count = 3;
        static readonly DataContractJsonSerializer Serializer = new DataContractJsonSerializer(typeof(SaveData));
        readonly string _folder;

        public SaveSlots(string folder) => _folder = folder;

        string PathOf(int slot)
        {
            if (slot < 1 || slot > Count) throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.Combine(_folder, $"slot{slot}.json");
        }

        /// <summary>Writes slotN.json.tmp, then swaps it in: a crash mid-write leaves the last save whole.</summary>
        public void Write(int slot, SaveData data)
        {
            string path = PathOf(slot), tmp = path + ".tmp";
            // Data Read would refuse must never replace the last good save; it is a bug in the caller, like a bad slot.
            if (!data.IsValid()) throw new ArgumentException("invalid save data", nameof(data));
            Directory.CreateDirectory(_folder);
            using (var f = File.Create(tmp))
            {
                Serializer.WriteObject(f, data);
                f.Flush(true); // on disk before the swap, not just in the OS cache
            }
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        /// <summary>Never throws for a bad file: a broken, half-written or newer-version save reads as Unreadable, data null.</summary>
        public SlotState Read(int slot, out SaveData data)
        {
            data = null;
            string path = PathOf(slot);
            if (!File.Exists(path)) return SlotState.Empty;
            try
            {
                using (var f = File.OpenRead(path)) data = (SaveData)Serializer.ReadObject(f);
            }
            catch (Exception) // parse errors, missing fields, IO: the slot list shows "Okunamadı" instead of crashing
            {
                data = null;
                return SlotState.Unreadable;
            }
            if (data != null && data.IsValid()) return SlotState.Ok;
            data = null;
            return SlotState.Unreadable;
        }

        /// <summary>Also clears a leftover .tmp. Deleting an empty slot is fine.</summary>
        public void Delete(int slot)
        {
            string path = PathOf(slot);
            foreach (var p in new[] { path, path + ".tmp" })
                if (File.Exists(p)) File.Delete(p); // File.Delete throws when the folder itself is missing
        }
    }
}

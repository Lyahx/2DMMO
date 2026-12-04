using System;
using System.IO;
using System.Text;
using Game.Rules;
using NUnit.Framework;

public class SaveTests
{
    string _dir;
    SaveSlots _slots;

    // Every test writes to its own temp folder, never to the player's persistentDataPath.
    [SetUp]
    public void SetUp()
    {
        Session.Reset();
        _dir = Path.Combine(Path.GetTempPath(), "2dmmo-save-tests-" + Guid.NewGuid().ToString("N"));
        _slots = new SaveSlots(_dir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        Session.Reset();
    }

    string FileOf(int slot) => Path.Combine(_dir, $"slot{slot}.json");

    // Everything Session holds, as one string, so a round trip compares field by field in one assert.
    static string Describe()
    {
        var b = new StringBuilder();
        b.Append($"lv {Session.Progression.Level} xp {Session.Progression.Xp} gold {Session.Gold} potions {Session.Potions.Count}\n");
        for (int i = 0; i < Tuning.InventorySlots; i++)
            b.Append(Session.Inventory[i] is ItemStack s ? $"{s.Item}x{s.Count} " : "- ");
        b.Append($"\nweapon {Session.Inventory.Weapon} armor {Session.Inventory.Armor}\n");
        foreach (QuestId q in Enum.GetValues(typeof(QuestId)))
            b.Append($"{q} {Session.Quests.State(q)} {Session.Quests.Progress(q)}; ");
        b.Append($"current {Session.Quests.Current}\n");
        b.Append($"boss {Session.BossDefeated} chest {Session.ChestOpened} scene {Session.Scene} time {Session.PlayTime:R}");
        return b.ToString();
    }

    void SaveResetLoad(int heroHp, int slot = 1)
    {
        _slots.Write(slot, Session.ToSave(heroHp));
        Session.Reset();
        Assert.AreEqual(SlotState.Ok, _slots.Read(slot, out var data));
        Session.Load(data);
    }

    // ---- Round trip ----
    [Test]
    public void RoundTripKeepsEverySessionField()
    {
        Session.Progression.AddXp(Tuning.XpPerLevel * 3 + 7); // level 3 and some xp toward 4
        Session.AddGold(437);
        Session.Potions.Add(4);
        var inv = Session.Inventory;
        Assert.IsTrue(inv.TryAdd(ItemId.SlimeJelly, 150)); // a full stack and a part stack
        Assert.IsTrue(inv.TryAdd(ItemId.WolfPelt, 2));
        Assert.IsTrue(inv.TryAdd(ItemId.SteelSword));
        Assert.IsTrue(inv.TryAdd(ItemId.ChainArmor));
        Assert.IsTrue(inv.RemoveAt(1, 51)); // a gap between stacks
        Assert.IsTrue(inv.Equip(3));        // steel sword worn, iron sword back in slot 3
        Assert.IsTrue(inv.Unequip(ItemKind.Armor)); // no armor worn
        Session.Quests.Accept();
        for (int i = 0; i < 3; i++) Session.Quests.OnKill(Foe.Slime);
        Session.BossDefeated = Session.ChestOpened = true;
        Session.Scene = Session.Kat1;
        Session.PlayTime = 4332.7183f;
        string before = Describe();
        StringAssert.Contains("SteelSword", before);
        StringAssert.Contains("armor \n", before, "armor really is empty");

        SaveResetLoad(heroHp: 87);

        Assert.AreEqual(before, Describe());
        Assert.AreEqual(87, Session.TakePendingHeroHp());
        Assert.IsNull(Session.TakePendingHeroHp(), "the saved health is used once");
        Session.Quests.OnKill(Foe.Slime);
        Session.Quests.OnKill(Foe.Slime);
        Assert.AreEqual(QuestState.Ready, Session.Quests.State(QuestId.SlimeHunt), "the slime counter came back, not just its display");
    }

    // Each step leaves the quests in a different state: Available, Active, Ready, Done then Active, Ready, all Done.
    [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
    public void RoundTripKeepsEveryQuestState(int step)
    {
        var q = Session.Quests;
        if (step >= 1) { q.Accept(); for (int i = 0; i < 3; i++) q.OnKill(Foe.Slime); }
        if (step >= 2) { q.OnKill(Foe.Slime); q.OnKill(Foe.Slime); }
        if (step >= 3) { Assert.IsTrue(q.TurnIn(out _)); q.Accept(); Session.Inventory.TryAdd(ItemId.WolfPelt, 2); }
        if (step >= 4) { Session.Inventory.TryAdd(ItemId.WolfPelt); Assert.IsTrue(q.TurnIn(out _)); q.Accept(); Session.BossDefeated = true; }
        if (step >= 5) Assert.IsTrue(q.TurnIn(out _));
        Session.Scene = Session.Kasaba;
        string before = Describe();

        SaveResetLoad(heroHp: 100);

        Assert.AreEqual(before, Describe());
    }

    // ---- Slots ----
    [Test]
    public void ASlotNeverWrittenIsEmpty()
    {
        Assert.AreEqual(SlotState.Empty, _slots.Read(1, out var data));
        Assert.IsNull(data);
        Assert.IsFalse(Directory.Exists(_dir), "reading creates nothing");
    }

    [Test]
    public void WriteGoesToSlotNJsonAndLeavesNoTmp()
    {
        Session.Scene = Session.Kasaba;
        _slots.Write(2, Session.ToSave(100));
        _slots.Write(2, Session.ToSave(100)); // over an existing save too
        Assert.IsTrue(File.Exists(FileOf(2)));
        Assert.IsFalse(File.Exists(FileOf(2) + ".tmp"));
        CollectionAssert.AreEquivalent(new[] { FileOf(2) }, Directory.GetFiles(_dir));
    }

    [TestCase("")]
    [TestCase("{")]
    [TestCase("null")]
    [TestCase("[1,2,3]")]
    [TestCase("not json at all")]
    public void ACorruptFileIsUnreadable(string text)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FileOf(1), text);
        Assert.AreEqual(SlotState.Unreadable, _slots.Read(1, out var data));
        Assert.IsNull(data);
    }

    [Test]
    public void AHalfWrittenFileIsUnreadable()
    {
        Session.Scene = Session.Kasaba;
        _slots.Write(1, Session.ToSave(100));
        string json = File.ReadAllText(FileOf(1));
        File.WriteAllText(FileOf(1), json.Substring(0, json.Length / 2));
        Assert.AreEqual(SlotState.Unreadable, _slots.Read(1, out _));
    }

    // Edits one valid save's JSON text and reads it back.
    SlotState ReadEdited(Func<string, string> edit)
    {
        Session.Scene = Session.Kasaba;
        Session.Inventory.TryAdd(ItemId.SlimeJelly, 3);
        _slots.Write(1, Session.ToSave(100));
        string json = File.ReadAllText(FileOf(1)), edited = edit(json);
        Assert.AreNotEqual(json, edited, "the edit found its target");
        File.WriteAllText(FileOf(1), edited);
        return _slots.Read(1, out _);
    }

    [Test]
    public void AMissingFieldIsUnreadable() =>
        Assert.AreEqual(SlotState.Unreadable, ReadEdited(j => j.Replace("\"Gold\":0,", "")));

    [Test]
    public void ANewerVersionIsUnreadable() =>
        Assert.AreEqual(SlotState.Unreadable, ReadEdited(j => j.Replace("\"Version\":1", "\"Version\":2")));

    [Test]
    public void AnUnknownItemIsUnreadable() =>
        Assert.AreEqual(SlotState.Unreadable, ReadEdited(j => j.Replace("SlimeJelly", "Banana")));

    [Test]
    public void AnUnknownSceneIsUnreadable() =>
        Assert.AreEqual(SlotState.Unreadable, ReadEdited(j => j.Replace("\"Kasaba\"", "\"Kat9\"")));

    [Test]
    public void ZeroHeroHealthIsUnreadable() =>
        Assert.AreEqual(SlotState.Unreadable, ReadEdited(j => j.Replace("\"HeroHp\":100", "\"HeroHp\":0")));

    // Bad data is a programmer error: Write throws before touching the disk, so the last good save survives.
    [TestCase(null, 100, 1f)]
    [TestCase("Diorama", 100, 1f)]
    [TestCase(Session.Kasaba, 0, 1f)]
    [TestCase(Session.Kasaba, 100, float.NaN)]
    [TestCase(Session.Kasaba, 100, float.PositiveInfinity)]
    public void WriteRefusesInvalidDataAndKeepsTheLastSave(string scene, int heroHp, float playTime)
    {
        Session.Scene = Session.Kasaba;
        Session.AddGold(5);
        _slots.Write(1, Session.ToSave(100));

        Session.Scene = scene;
        Session.PlayTime = playTime;
        Assert.Throws<ArgumentException>(() => _slots.Write(1, Session.ToSave(heroHp)));

        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out var data));
        Assert.AreEqual(5, data.Gold);
        Assert.IsFalse(File.Exists(FileOf(1) + ".tmp"));
    }

    [Test]
    public void ALeftoverTmpDoesNotHideTheLastSave()
    {
        Session.Scene = Session.Kasaba;
        Session.AddGold(55);
        _slots.Write(1, Session.ToSave(100));
        File.WriteAllText(FileOf(1) + ".tmp", "{\"Version\":1,\"Go"); // a crash halfway through the next write
        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out var data));
        Assert.AreEqual(55, data.Gold);

        Session.AddGold(1);
        _slots.Write(1, Session.ToSave(100)); // the next write goes over the leftover
        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out data));
        Assert.AreEqual(56, data.Gold);
        Assert.IsFalse(File.Exists(FileOf(1) + ".tmp"));
    }

    [Test]
    public void TheThreeSlotsAreSeparateAndDeleteEmptiesOne()
    {
        Session.Scene = Session.Kasaba;
        for (int slot = 1; slot <= 3; slot++)
        {
            Session.AddGold(10);
            _slots.Write(slot, Session.ToSave(100));
        }
        for (int slot = 1; slot <= 3; slot++)
        {
            Assert.AreEqual(SlotState.Ok, _slots.Read(slot, out var data));
            Assert.AreEqual(slot * 10, data.Gold);
        }

        _slots.Delete(2);
        Assert.AreEqual(SlotState.Empty, _slots.Read(2, out _));
        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out _));
        Assert.AreEqual(SlotState.Ok, _slots.Read(3, out _));
        Assert.DoesNotThrow(() => _slots.Delete(2), "deleting an empty slot is fine");
    }

    [Test]
    public void DeleteRemovesAnUnreadableFileAndItsTmp()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FileOf(3), "{");
        File.WriteAllText(FileOf(3) + ".tmp", "{");
        _slots.Delete(3);
        Assert.AreEqual(SlotState.Empty, _slots.Read(3, out _));
        Assert.IsEmpty(Directory.GetFiles(_dir));
    }

    [Test]
    public void OnlySlotsOneToThreeExist()
    {
        Assert.AreEqual(3, SaveSlots.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => _slots.Read(0, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => _slots.Read(4, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => _slots.Write(4, Session.ToSave(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => _slots.Delete(0));
    }

    // ---- Session ----
    [Test]
    public void ResetClearsSlotSceneHealthAndTime()
    {
        Session.Slot = 2;
        Session.Scene = Session.Kat1;
        Session.PlayTime = 12;
        Session.Load(Session.ToSave(50));
        Session.Reset();
        Assert.IsNull(Session.Slot);
        Assert.IsNull(Session.Scene);
        Assert.AreEqual(0f, Session.PlayTime);
        Assert.IsNull(Session.TakePendingHeroHp());
    }

    [Test]
    public void LoadLeavesTheSlotAlone()
    {
        Session.Scene = Session.Kasaba;
        var data = Session.ToSave(100);
        Session.Slot = 3;
        Session.Load(data);
        Assert.AreEqual(3, Session.Slot, "whoever loads picks the slot");
    }
}

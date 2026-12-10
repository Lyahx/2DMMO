using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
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

    [TestCase(Session.Kat1, 32, 55, 12)]
    [TestCase(Session.Kat2, 29, 39, 12)]
    [TestCase(Session.Kat3, 35, 44, 16)]
    public void LegacyDiscoveryStaysAtTheSameWorldPosition(string scene, int width, int row, int column)
    {
        Session.Scene = scene;
        Session.BossDefeated = true;
        Session.DesertGuardianDefeated = true;
        var save = Session.ToSave(57);
        save.Exploration = new[]
        {
            new MapExplorationData { Scene = scene, Revealed = new[] { (row - 1) * width + column + 1 } }
        };
        _slots.Write(1, save);
        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out var data));
        Session.Load(data);
        var map = MapLayout.ForScene(scene);
        int migrated = (int)map.Row(MapLayout.TileSize) * map.Width + (int)map.Column(MapLayout.TileSize);
        Assert.IsTrue(Session.Exploration.IsRevealed(scene, migrated));

        _slots.Write(1, Session.ToSave(57));
        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out data));
        Session.Load(data);
        Assert.IsTrue(Session.Exploration.IsRevealed(scene, migrated));
    }

    [Test]
    public void IceFloorNeedsBothVictoriesAndStoresItsOwnExploration()
    {
        Session.Scene = Session.Kat3;
        Session.BossDefeated = true;
        Assert.IsFalse(Session.CanVisit(Session.Kat3));
        Assert.Throws<ArgumentException>(() => _slots.Write(1, Session.ToSave(57)));
        Session.DesertGuardianDefeated = true;
        Session.FrostGuardianDefeated = true;
        var map = MapLayout.ForScene(Session.Kat3);
        int spawn = (int)map.Row(0f) * map.Width + (int)map.Column(0f);
        Assert.IsTrue(Session.Exploration.Reveal(Session.Kat3, spawn));
        _slots.Write(1, Session.ToSave(57));
        Session.Reset();
        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out var data));
        Session.Load(data);
        Assert.AreEqual(Session.Kat3, Session.Scene);
        Assert.AreEqual(57, Session.TakePendingHeroHp());
        Assert.IsTrue(Session.CanVisit(Session.Kat3));
        Assert.IsTrue(Session.FrostGuardianDefeated);
        Assert.IsTrue(Session.Exploration.IsRevealed(Session.Kat3, spawn));
        Assert.IsFalse(Session.Exploration.IsRevealed(Session.Kat2, spawn));
    }

    [Test]
    public void DesertUnlockAndDiscoverySurviveAnIndependentSaveSlot()
    {
        Session.Scene = Session.Kat2;
        Assert.Throws<ArgumentException>(() => _slots.Write(1, Session.ToSave(63)));
        Session.BossDefeated = true;
        Session.DesertGuardianDefeated = true;
        var map = MapLayout.ForScene(Session.Kat2);
        int index = (int)map.Row(0) * map.Width + (int)map.Column(0);
        Assert.IsTrue(Session.Exploration.Reveal(Session.Kat2, index));
        _slots.Write(1, Session.ToSave(63));
        Session.Reset();
        Assert.IsFalse(Session.CanVisit(Session.Kat2));
        Assert.AreEqual(SlotState.Empty, _slots.Read(2, out _));
        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out var data));
        Session.Load(data);
        Assert.IsTrue(Session.CanVisit(Session.Kat2));
        Assert.IsTrue(Session.DesertGuardianDefeated);
        Assert.IsTrue(Session.Exploration.IsRevealed(Session.Kat2, index));
        Assert.AreEqual(63, Session.TakePendingHeroHp());
    }

    [Test]
    public void VersionFourKeepsBothWeaponMasteriesAndAllowsOldBuildSaves()
    {
        Session.Scene = Session.Kasaba;
        Session.Progression.AddXp(600);
        var build = Session.Progression.Build;
        Assert.IsTrue(build.Learn(Skill.GreatCleave, Session.Progression.Level));
        Assert.IsTrue(build.Learn(Skill.KatanaDraw, Session.Progression.Level));
        build.AwardMastery(WeaponStyle.Greatsword);
        build.AwardMastery(WeaponStyle.Katana);
        build.AwardMastery(WeaponStyle.Katana);
        Session.Inventory.TryAdd(ItemId.GuardGreatsword);
        Assert.IsTrue(Session.Inventory.Equip(0));
        _slots.Write(1, Session.ToSave(100));
        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out var data));
        Session.Load(data);
        Assert.AreEqual(ItemId.GuardGreatsword, Session.Inventory.Weapon);
        Assert.AreEqual(1, Session.Progression.Build.MasteryFor(WeaponStyle.Greatsword));
        Assert.AreEqual(2, Session.Progression.Build.MasteryFor(WeaponStyle.Katana));
        Assert.IsTrue(Session.Progression.Build.Knows(Skill.KatanaDraw));

        Session.Reset();
        Session.Scene = Session.Kasaba;
        Session.Progression.AddXp(100);
        Assert.IsTrue(Session.Progression.Build.Learn(Skill.Dash, 2));
        var older = Session.ToSave(90);
        older.Version = 3;
        _slots.Write(2, older);
        Assert.AreEqual(SlotState.Ok, _slots.Read(2, out older));
        Session.Load(older);
        Assert.AreEqual(Skill.Dash, Session.Progression.Build.ActiveSkill(0));
        Assert.AreEqual(0, Session.Progression.Build.MasteryFor(WeaponStyle.Katana));
    }

    [Test]
    public void VersionFourKeepsDualWieldNewMasteriesAndExactOffhand()
    {
        Session.Scene = Session.Kasaba;
        Session.Progression.AddXp(Tuning.XpPerLevel * 45);
        var build = Session.Progression.Build;
        var families = new[]
        {
            (WeaponStyle.Rapier, Skill.RapierThrust, PassiveAbility.RapierPrecision),
            (WeaponStyle.Dagger, Skill.DaggerFlurry, PassiveAbility.DaggerEdge),
            (WeaponStyle.Shield, Skill.ShieldBash, PassiveAbility.ShieldGuard),
            (WeaponStyle.DualWield, Skill.DualCross, PassiveAbility.DualRhythm),
        };
        for (int hit = 0; hit < CharacterBuild.FamilyPassiveMastery; hit++) build.AwardMastery();
        Assert.IsTrue(build.Learn(PassiveAbility.DualWield, Tuning.MaxLevel));
        foreach (var (style, skill, passive) in families)
        {
            Assert.IsTrue(build.Learn(skill, Tuning.MaxLevel));
            for (int hit = 0; hit < CharacterBuild.FamilyPassiveMastery; hit++) build.AwardMastery(style);
            Assert.IsTrue(build.Learn(passive, Tuning.MaxLevel));
        }
        var second = new ItemInstance(ItemId.IronSword, ItemRarity.Rare, attack: 8, sockets: 1);
        Assert.IsTrue(Session.Inventory.TryAdd(second));
        Assert.IsTrue(Session.Inventory.Equip(0, EquipmentSlot.OffHand, allowDual: true));

        SaveResetLoad(100);

        Assert.AreEqual(second, Session.Inventory.Equipped(EquipmentSlot.OffHand));
        Assert.AreEqual(WeaponStyle.DualWield, Session.Inventory.PrimaryStyle);
        var restored = Session.Progression.Build;
        Assert.IsTrue(restored.Knows(PassiveAbility.DualWield));
        Assert.AreEqual(Skill.DualCross, restored.ActiveSkill(3));
        foreach (var (style, skill, passive) in families)
        {
            Assert.IsTrue(restored.Knows(skill));
            Assert.IsTrue(restored.Knows(passive));
            Assert.AreEqual(CharacterBuild.FamilyPassiveMastery, restored.MasteryFor(style));
        }
    }

    [Test]
    public void SaveRejectsSecondSwordWithoutUnlockedStyle()
    {
        Session.Scene = Session.Kasaba;
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.IronSword));
        Assert.IsTrue(Session.Inventory.Equip(0, EquipmentSlot.OffHand, allowDual: true));
        AssertUnreadable(Session.ToSave(100));
    }

    [Test]
    public void MapExplorationRoundTripsEachFloorAndKeepsSlotsSeparate()
    {
        Session.Scene = Session.Kasaba;
        Assert.IsTrue(Session.Exploration.Reveal(Session.Kasaba, 12));
        Assert.IsTrue(Session.Exploration.Reveal(Session.Kasaba, 8));
        Assert.IsFalse(Session.Exploration.Reveal(Session.Kasaba, 8));
        Assert.IsFalse(Session.Exploration.IsRevealed(Session.Kat1, 8));
        Session.Scene = Session.Kat1;
        Assert.IsTrue(Session.Exploration.Reveal(Session.Kat1, 9));
        var first = Session.ToSave(100);
        CollectionAssert.AreEqual(new[] { 8, 12 }, first.Exploration[0].Revealed);
        _slots.Write(1, first);

        Session.Reset();
        Assert.IsFalse(Session.Exploration.IsRevealed(Session.Kasaba, 8));
        Session.Scene = Session.Kat1;
        Assert.IsTrue(Session.Exploration.Reveal(Session.Kat1, 8));
        _slots.Write(2, Session.ToSave(100));

        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out var firstData));
        Session.Load(firstData);
        Assert.IsTrue(Session.Exploration.IsRevealed(Session.Kasaba, 8));
        Assert.IsTrue(Session.Exploration.IsRevealed(Session.Kat1, 9));
        Assert.IsFalse(Session.Exploration.IsRevealed(Session.Kat1, 8));
        Assert.AreEqual(SlotState.Ok, _slots.Read(2, out var secondData));
        Session.Load(secondData);
        Assert.IsFalse(Session.Exploration.IsRevealed(Session.Kasaba, 8));
        Assert.IsFalse(Session.Exploration.IsRevealed(Session.Kat1, 9));
        Assert.IsTrue(Session.Exploration.IsRevealed(Session.Kat1, 8));
    }

    [Test]
    public void SaveWithoutExplorationLoadsWithBothFloorsUndiscovered()
    {
        Session.Scene = Session.Kasaba;
        var legacy = Session.ToSave(100);
        Assert.AreEqual(4, legacy.Version);
        _slots.Write(1, legacy);
        StringAssert.DoesNotContain("\"Exploration\"", File.ReadAllText(FileOf(1)));
        Session.Exploration.Reveal(Session.Kasaba, 8);
        Session.Exploration.Reveal(Session.Kat1, 8);

        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out var data));
        Session.Load(data);
        Assert.IsFalse(Session.Exploration.IsRevealed(Session.Kasaba, 8));
        Assert.IsFalse(Session.Exploration.IsRevealed(Session.Kat1, 8));
    }

    [Test]
    public void ExplorationRejectsInvalidFloorAndCellIndices()
    {
        var layout = MapLayout.ForScene(Session.Kasaba);
        int count = layout.Width * layout.Height;
        Assert.IsFalse(Session.Exploration.Reveal(null, 0));
        Assert.IsFalse(Session.Exploration.Reveal("Diorama", 0));
        Assert.IsFalse(Session.Exploration.Reveal(Session.Kasaba, -1));
        Assert.IsFalse(Session.Exploration.Reveal(Session.Kasaba, count));
        Assert.IsTrue(Session.Exploration.Reveal(Session.Kasaba, count - 1));

        Session.Scene = Session.Kasaba;
        var corrupt = Session.ToSave(100);
        corrupt.Exploration[0].Revealed[0] = count;
        AssertUnreadable(corrupt);
    }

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

    [Test]
    public void V1EquipmentKeepsItsOldStatsAndCanBeSavedInTheCurrentVersion()
    {
        Session.Scene = Session.Kasaba;
        var legacy = Session.ToSave(81);
        legacy.Version = 1;
        legacy.Level = 2;
        legacy.Equipment = null;
        legacy.Build = null;
        legacy.Weapon = "SteelSword";
        legacy.Armor = "ChainArmor";
        legacy.Slots[0] = new SlotData("ForestSword", 1);
        legacy.Slots[1] = new SlotData("SlimeJelly", 3);
        _slots.Write(1, legacy);

        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out var data));
        Session.Load(data);
        Assert.AreEqual(5, Session.Inventory.Equipped(EquipmentSlot.MainHand)?.Attack);
        Assert.AreEqual(45, Session.Inventory.Equipped(EquipmentSlot.Chest)?.MaxHp);
        Assert.AreEqual(9, Session.Inventory[0]?.Instance.Attack);
        Assert.IsNull(Session.Inventory.Equipped(EquipmentSlot.Head));
        Assert.AreEqual(81, Session.TakePendingHeroHp());
        Assert.AreEqual(3, Session.Inventory.Count(ItemId.SlimeJelly));
        Assert.AreEqual(Skill.Dash, Session.Progression.Build.ActiveSkill(0));

        SaveResetLoad(heroHp: 81);
        Assert.AreEqual(ItemInstance.Standard(ItemId.ForestSword), Session.Inventory[0]?.Instance);
        Assert.AreEqual(ItemInstance.Standard(ItemId.ChainArmor), Session.Inventory.Equipped(EquipmentSlot.Chest));
    }

    [Test]
    public void RoundTripKeepsDifferentRollsOfTheSameRingInEquipmentAndBag()
    {
        Session.Scene = Session.Kat1;
        var first = new ItemInstance(ItemId.GuardBand, ItemRarity.Epic, attack: 3, maxHp: 5, damageReduction: 1,
            criticalChance: 5, attackSpeed: 2, healthRegen: 1, sockets: 3);
        var second = new ItemInstance(ItemId.GuardBand, ItemRarity.Rare, attack: 2, criticalChance: 3, sockets: 1);
        var bag = new ItemInstance(ItemId.GuardBand, ItemRarity.Uncommon, criticalChance: 2);
        Assert.IsTrue(Session.Inventory.TryAdd(first));
        Assert.IsTrue(Session.Inventory.TryAdd(second));
        Assert.IsTrue(Session.Inventory.TryAdd(bag));
        Assert.IsTrue(Session.Inventory.Equip(0));
        Assert.IsTrue(Session.Inventory.Equip(1));

        SaveResetLoad(heroHp: 100);

        Assert.AreEqual(first, Session.Inventory.Equipped(EquipmentSlot.Ring1));
        Assert.AreEqual(second, Session.Inventory.Equipped(EquipmentSlot.Ring2));
        Assert.AreEqual(bag, Session.Inventory[2]?.Instance);
    }

    [Test]
    public void V2KeepsRolledEquipmentAndOriginalSkillSlots()
    {
        Session.Scene = Session.Kat1;
        Session.Progression.AddXp(Tuning.XpPerLevel * 15); // level 6, all three legacy skills
        var ring = new ItemInstance(ItemId.GuardBand, ItemRarity.Rare, attack: 2, criticalChance: 3, sockets: 1);
        Assert.IsTrue(Session.Inventory.TryAdd(ring));
        Assert.IsTrue(Session.Inventory.Equip(0));
        var legacy = Session.ToSave(81);
        legacy.Version = 2;
        legacy.Build = null;
        _slots.Write(1, legacy);

        Session.Reset();
        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out var saved));
        Assert.IsNull(saved.Build);
        Session.Load(saved);

        var build = Session.Progression.Build;
        Assert.AreEqual(6, Session.Progression.Level);
        Assert.AreEqual(ring, Session.Inventory.Equipped(EquipmentSlot.Ring1));
        Assert.AreEqual(Skill.Dash, build.ActiveSkill(0));
        Assert.AreEqual(Skill.Spin, build.ActiveSkill(1));
        Assert.AreEqual(Skill.Power, build.ActiveSkill(2));
        Assert.IsNull(build.ActiveSkill(3));
        var snapshot = build.Snapshot();
        Assert.AreEqual((0, 0, 0), (snapshot.Strength, snapshot.Agility, snapshot.Vitality));
    }

    [Test]
    public void V3RoundTripKeepsAllocationsMasteryTrainingAndCustomSlots()
    {
        Session.Scene = Session.Kasaba;
        var progress = Session.Progression;
        progress.AddXp(Tuning.XpPerLevel * 15);
        var build = progress.Build;
        Assert.IsTrue(build.Spend(HeroAttribute.Strength, progress.Level));
        Assert.IsTrue(build.Spend(HeroAttribute.Agility, progress.Level));
        Assert.IsTrue(build.Spend(HeroAttribute.Vitality, progress.Level));
        Assert.IsTrue(build.Learn(Skill.Dash, progress.Level));
        Assert.IsTrue(build.Learn(Skill.Spin, progress.Level));
        Assert.IsTrue(build.Learn(PassiveAbility.Focus, progress.Level));
        for (int hit = 0; hit < 23; hit++) build.AwardMastery();
        Assert.IsTrue(build.Learn(Skill.GuardBreak, progress.Level));
        Assert.IsTrue(build.Assign(2, null));
        Assert.IsTrue(build.Assign(3, Skill.GuardBreak));
        var before = build.Snapshot();

        SaveResetLoad(heroHp: 100);

        var restored = Session.Progression.Build;
        var after = restored.Snapshot();
        Assert.AreEqual((before.Strength, before.Agility, before.Vitality, before.Mastery, before.Learned, before.Passives),
            (after.Strength, after.Agility, after.Vitality, after.Mastery, after.Learned, after.Passives));
        CollectionAssert.AreEqual(before.Active, after.Active);
        Assert.IsTrue(restored.Knows(PassiveAbility.Focus));
        Assert.IsNull(restored.ActiveSkill(2));
        Assert.AreEqual(Skill.GuardBreak, restored.ActiveSkill(3));
    }

    [Test]
    public void V3RejectsMissingBuildAndOverspentAttributes()
    {
        Session.Scene = Session.Kasaba;
        var corrupt = Session.ToSave(100);
        corrupt.Build.Strength = 1; // a level-one hero has earned no points
        AssertUnreadable(corrupt);

        corrupt.Build = null;
        AssertUnreadable(corrupt);
    }

    void AssertUnreadable(SaveData corrupt)
    {
        Directory.CreateDirectory(_dir);
        var serializer = new DataContractJsonSerializer(typeof(SaveData));
        using (var file = File.Create(FileOf(1))) serializer.WriteObject(file, corrupt);
        Assert.AreEqual(SlotState.Unreadable, _slots.Read(1, out _));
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
        Assert.AreEqual(SlotState.Unreadable, ReadEdited(j => j.Replace($"\"Version\":{SaveData.CurrentVersion}", $"\"Version\":{SaveData.CurrentVersion + 1}")));

    [Test]
    public void DuplicateEquippedSlotsAreUnreadable()
    {
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.GuardSignet));
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.GuardBand));
        Assert.IsTrue(Session.Inventory.Equip(0));
        Assert.IsTrue(Session.Inventory.Equip(1));
        Assert.AreEqual(SlotState.Unreadable, ReadEdited(j => j.Replace("\"Slot\":\"Ring2\"", "\"Slot\":\"Ring1\"")));
    }

    [Test]
    public void AnUnrecognizedRarityIsUnreadable() =>
        Assert.AreEqual(SlotState.Unreadable, ReadEdited(j => j.Replace("\"Rarity\":\"Common\"", "\"Rarity\":\"0\"")));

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

    // ---- Mini bosses (v1.7.1) ----
    static MiniBossRoll Rolled(int spot, params MiniBossAffix[] affixes) => new MiniBossRoll(spot, affixes);

    static void AssertRoll(MiniBossRoll? actual, int spot, params MiniBossAffix[] affixes)
    {
        Assert.IsTrue(actual.HasValue);
        Assert.AreEqual(spot, actual.Value.Spot);
        CollectionAssert.AreEqual(affixes, actual.Value.Affixes);
    }

    [Test]
    public void MiniBossTimersAndRollsRoundTrip()
    {
        Session.Scene = Session.Kasaba;
        Session.SetMiniBossRespawnAt(0, 700f);
        Session.SetMiniBossRespawnAt(3, 1234.5f);
        Session.Store(0, Rolled(2, MiniBossAffix.Swift, MiniBossAffix.DeathBurst));
        Session.Store(4, Rolled(1, MiniBossAffix.Armored));

        SaveResetLoad(57);

        Assert.AreEqual(700f, Session.MiniBossRespawnAt(0));
        Assert.AreEqual(1234.5f, Session.MiniBossRespawnAt(3));
        Assert.AreEqual(0f, Session.MiniBossRespawnAt(1));
        AssertRoll(Session.StoredRoll(0), 2, MiniBossAffix.Swift, MiniBossAffix.DeathBurst);
        AssertRoll(Session.StoredRoll(4), 1, MiniBossAffix.Armored);
        foreach (int none in new[] { 1, 2, 3 }) Assert.IsNull(Session.StoredRoll(none));
    }

    [Test]
    public void ASaveWithoutMiniBossFieldsLoadsAsReadyAndUnrolled()
    {
        Session.Scene = Session.Kasaba;
        var save = Session.ToSave(57);
        save.MiniBossRespawnAt = null;
        save.MiniBossSpot = null;
        save.MiniBossAffixes = null;
        _slots.Write(1, save);
        StringAssert.DoesNotContain("MiniBoss", File.ReadAllText(FileOf(1)), "version 4 saves from before the mini bosses have no field");
        Session.SetMiniBossRespawnAt(2, 999f);
        Session.Store(2, Rolled(0, MiniBossAffix.Agile));
        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out var data));
        Session.Load(data);
        for (int i = 0; i < MiniBossRoster.All.Count; i++)
        {
            Assert.IsNull(Session.StoredRoll(i), "the loaded save replaces what was in memory");
            Assert.AreEqual(0f, Session.MiniBossRespawnAt(i));
            Assert.IsFalse(MiniBossRespawn.Waiting(MiniBossRoster.All[i], 0f));
        }
    }

    [Test]
    public void BadMiniBossRollsAreDroppedPerBossAndTheSaveStillLoads()
    {
        Session.Scene = Session.Kasaba;
        for (int i = 0; i < MiniBossRoster.All.Count; i++) Session.Store(i, Rolled(1, MiniBossAffix.Regenerating));
        var save = Session.ToSave(57);
        save.MiniBossSpot[1] = MiniBossRoster.All[1].Spots.Length; // one past the last candidate
        save.MiniBossAffixes[2] = 0;                               // no affix at all
        save.MiniBossAffixes[3] = 1 << 7;                          // a bit no affix has
        save.MiniBossAffixes[4] = 0b111;                           // three affixes
        _slots.Write(1, save);
        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out var data));
        Session.Load(data);
        AssertRoll(Session.StoredRoll(0), 1, MiniBossAffix.Regenerating);
        for (int i = 1; i < 5; i++) Assert.IsNull(Session.StoredRoll(i), $"mini boss {i}");

        save = Session.ToSave(57);
        save.MiniBossSpot[0] = -1;
        _slots.Write(1, save);
        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out data));
        Session.Load(data);
        Assert.IsNull(Session.StoredRoll(0));
    }

    [Test]
    public void MiniBossArraysOfTheWrongLengthDropOnlyTheBossesTheyMiss()
    {
        Session.Scene = Session.Kasaba;
        for (int i = 0; i < MiniBossRoster.All.Count; i++)
        {
            Session.Store(i, Rolled(0, MiniBossAffix.Shielded));
            Session.SetMiniBossRespawnAt(i, 100f + i);
        }
        var save = Session.ToSave(57);
        save.MiniBossSpot = save.MiniBossSpot.Take(2).ToArray();
        save.MiniBossAffixes = save.MiniBossAffixes.Concat(new[] { 1, 1, 1 }).ToArray(); // longer: the extra entries belong to no mini boss
        save.MiniBossRespawnAt = save.MiniBossRespawnAt.Take(3).ToArray();
        _slots.Write(1, save);
        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out var data));
        Session.Load(data);
        for (int i = 0; i < MiniBossRoster.All.Count; i++)
        {
            if (i < 2) AssertRoll(Session.StoredRoll(i), 0, MiniBossAffix.Shielded);
            else Assert.IsNull(Session.StoredRoll(i), $"mini boss {i}");
            Assert.AreEqual(i < 3 ? 100f + i : 0f, Session.MiniBossRespawnAt(i), $"mini boss {i}");
        }

        save = Session.ToSave(57);
        save.MiniBossSpot = Array.Empty<int>();
        save.MiniBossAffixes = null;
        _slots.Write(1, save);
        Assert.AreEqual(SlotState.Ok, _slots.Read(1, out data));
        Session.Load(data);
        for (int i = 0; i < MiniBossRoster.All.Count; i++) Assert.IsNull(Session.StoredRoll(i));
    }

    [Test]
    public void BadMiniBossTimersAreReadyNotRejected()
    {
        Session.Scene = Session.Kasaba;
        var save = Session.ToSave(57);
        save.MiniBossRespawnAt = new[] { float.NaN, float.PositiveInfinity, -5f, 42f, 0f };
        Session.Load(save); // straight from the data: JSON has no clean spelling for NaN
        CollectionAssert.AreEqual(new[] { 0f, 0f, 0f, 42f, 0f }, Enumerable.Range(0, 5).Select(Session.MiniBossRespawnAt).ToArray());
    }
}

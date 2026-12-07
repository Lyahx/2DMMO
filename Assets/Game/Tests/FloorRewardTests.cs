using System;
using System.IO;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public class FloorRewardTests
{
    static readonly Vector3 RewardPosition = new Vector3(900f, 0f, -900f);
    string folder;
    SaveSlots slots;

    [SetUp]
    public void SetUp()
    {
        Session.Reset();
        Session.Scene = Session.Kat1;
        folder = Path.Combine(Path.GetTempPath(), "2dmmo-floor-rewards-" + Guid.NewGuid().ToString("N"));
        slots = new SaveSlots(folder);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Session.Reset();
    }

    [TestCase(FloorReward.BossSword, ItemId.ForestSword)]
    [TestCase(FloorReward.ChestSword, ItemId.SteelSword)]
    public void OneTimeSwordPersistsPastExpiryAndReturnsWithTheSameRoll(FloorReward source, ItemId id)
    {
        var previousPickups = Object.FindObjectsByType<Pickup>().ToHashSet();
        var heroGo = new GameObject("FloorRewardTestHero");
        try
        {
            var hero = heroGo.AddComponent<HeroCombat>();
            heroGo.transform.position = RewardPosition + Vector3.forward * 10f;
            Session.BossDefeated = source == FloorReward.BossSword;
            Session.ChestOpened = source == FloorReward.ChestSword;
            Pickup.Reward(new Drop(0, 0, id), RewardPosition, hero, oneTime: source);

            var original = FindDrop();
            var rolled = original.Instance.Value;
            Assert.AreEqual(rolled, Session.PendingReward(source));
            original.Tick(Tuning.PickupLife + 1f);
            Assert.IsNotNull(original.gameObject);
            Assert.IsTrue(original.Body.enabled, "the one-time reward is still visible past its usual lifetime");

            slots.Write(1, Session.ToSave(100));
            Object.DestroyImmediate(original.gameObject);
            Session.Reset();
            Assert.AreEqual(SlotState.Ok, slots.Read(1, out var save));
            Session.Load(save);
            Pickup.RestoreReward(source, RewardPosition, hero);
            var restored = FindDrop();
            Assert.AreEqual(rolled, restored.Instance);

            restored.Tick(Tuning.PickupHopTime + .01f);
            heroGo.transform.position = restored.transform.position;
            restored.Tick(0f);
            Assert.IsNull(Session.PendingReward(source));
            Assert.AreEqual(rolled, Session.Inventory[0]?.Instance);
            slots.Write(1, Session.ToSave(100));
            Session.Reset();
            Assert.AreEqual(SlotState.Ok, slots.Read(1, out var collected));
            Session.Load(collected);
            Pickup.RestoreReward(source, RewardPosition, hero);
            Assert.IsFalse(Object.FindObjectsByType<Pickup>().Any(p => !previousPickups.Contains(p) && p.Item == id));
            Assert.AreEqual(1, Session.Inventory.Count(id));
        }
        finally
        {
            foreach (var pickup in Object.FindObjectsByType<Pickup>().Where(p => !previousPickups.Contains(p)))
                Object.DestroyImmediate(pickup.gameObject);
            Object.DestroyImmediate(heroGo);
        }

        Pickup FindDrop() => Object.FindObjectsByType<Pickup>().Single(p => !previousPickups.Contains(p) && p.Item == id);
    }

    [Test]
    public void AFullBagKeepsThePendingSwordAndTheOtherSaveSlotStaysEmpty()
    {
        var sword = new ItemInstance(ItemId.ForestSword, ItemRarity.Rare, attack: 15, sockets: 1);
        Session.BossDefeated = true;
        Assert.IsTrue(Session.RememberReward(FloorReward.BossSword, sword));
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.IronSword, Tuning.InventorySlots));
        Assert.IsFalse(Session.TryCollectReward(FloorReward.BossSword, sword));
        Assert.AreEqual(sword, Session.PendingReward(FloorReward.BossSword));
        slots.Write(1, Session.ToSave(100));

        Session.Reset();
        Session.Scene = Session.Kasaba;
        slots.Write(2, Session.ToSave(100));
        Assert.AreEqual(SlotState.Ok, slots.Read(2, out var second));
        Session.Load(second);
        Assert.IsNull(Session.PendingReward(FloorReward.BossSword));
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.ForestSword));
    }

    [Test]
    public void LegacyCompletedFlagsDoNotGenerateSwordsAndImpossiblePendingDataCannotBeWritten()
    {
        var data = Session.ToSave(100);
        data.BossDefeated = data.ChestOpened = true;
        slots.Write(1, data);
        Assert.AreEqual(SlotState.Ok, slots.Read(1, out var oldSave));
        Session.Load(oldSave);
        Assert.IsNull(Session.PendingReward(FloorReward.BossSword));
        Assert.IsNull(Session.PendingReward(FloorReward.ChestSword));

        var sword = new ItemInstance(ItemId.SteelSword, ItemRarity.Common, attack: 6);
        Assert.IsTrue(Session.RememberReward(FloorReward.ChestSword, sword));
        var invalid = Session.ToSave(100);
        invalid.ChestOpened = false;
        Assert.Throws<ArgumentException>(() => slots.Write(2, invalid));
        Assert.AreEqual(SlotState.Empty, slots.Read(2, out _));
    }
}

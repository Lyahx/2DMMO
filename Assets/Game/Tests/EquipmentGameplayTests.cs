using System;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public class EquipmentGameplayTests
{
    [Test]
    public void AllEquipmentSlotsContributeToCombatStats()
    {
        var inventory = new Inventory();
        inventory.TryAdd(new ItemInstance(ItemId.GuardSignet, ItemRarity.Rare, attack: 2, maxHp: 9, damageReduction: 3, criticalChance: 12, sockets: 1));
        inventory.Equip(0, EquipmentSlot.Ring1);
        inventory.TryAdd(new ItemInstance(ItemId.GuardBand, ItemRarity.Epic, attack: 3, attackSpeed: 25, healthRegen: 2, sockets: 2));
        inventory.Equip(0, EquipmentSlot.Ring2);

        Assert.AreEqual(Tuning.HeroAttack + 5, Stats.Attack(new Progression(), inventory));
        Assert.AreEqual(Tuning.HeroMaxHp + 9, Stats.MaxHp(new Progression(), inventory));
        Assert.AreEqual(12, Stats.CriticalChance(inventory));
        Assert.AreEqual(2, Stats.HealthRegen(inventory));
        Assert.AreEqual(7, Stats.IncomingDamage(10, inventory));
        Assert.AreEqual(1, Stats.IncomingDamage(2, inventory));
        Assert.AreEqual(0, Stats.IncomingDamage(0, inventory));
        Assert.AreEqual(0.8f, Stats.SwingTime(1f, inventory), 0.0001f);
    }

    [Test]
    public void HealthRegenerationWaitsAfterDamageAndCannotRaiseTheDead()
    {
        Session.Reset();
        UiLock.Clear();
        var go = new GameObject("EquipmentGameplayTestHero");
        try
        {
            Session.Inventory.TryAdd(new ItemInstance(ItemId.GuardNecklace, ItemRarity.Common, healthRegen: 2));
            Session.Inventory.Equip(0);
            var hero = go.AddComponent<HeroCombat>();
            hero.TakeHit(new HitInfo { damage = 10 });
            int injured = hero.Health.Current;
            hero.Tick(Tuning.GearRegenDelay - 0.5f);
            Assert.AreEqual(injured, hero.Health.Current);
            hero.Tick(1f);
            Assert.AreEqual(injured + 1, hero.Health.Current);
            hero.TakeHit(new HitInfo { damage = 999 });
            hero.Tick(Tuning.GearRegenDelay + 10f);
            Assert.AreEqual(0, hero.Health.Current);
        }
        finally
        {
            Object.DestroyImmediate(go);
            Session.Reset();
            UiLock.Clear();
        }
    }

    [Test]
    public void GuardGearHasIndependentDropsAndDistinctRarityArt()
    {
        var roll = new System.Random(42);
        var found = new System.Collections.Generic.HashSet<ItemId>();
        for (int round = 0; round < 200; round++)
            foreach (Foe foe in Enum.GetValues(typeof(Foe)))
                if (Loot.RollEquipment(foe, roll) is ItemInstance gear) found.Add(gear.Id);

        var ids = ((ItemId[])Enum.GetValues(typeof(ItemId))).Where(id => id >= ItemId.GuardHelmet && id <= ItemId.GuardDagger); // the guard gear; the materials and the crafted copper gear come after it
        foreach (var id in ids)
        {
            Assert.Contains(id, found.ToList());
            var sprites = ((ItemRarity[])Enum.GetValues(typeof(ItemRarity)))
                .Select(tier => Resources.Load<Sprite>($"Equipment/Icons/{id}_{tier}")).ToArray();
            Assert.That(sprites.All(s => s != null), id.ToString());
            Assert.AreEqual(4, sprites.Distinct().Count(), id.ToString());
            Assert.That(sprites.All(s => s.texture.filterMode == FilterMode.Point), id.ToString());
        }
    }
}

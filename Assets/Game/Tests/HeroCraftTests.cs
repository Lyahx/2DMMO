using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEngine;

// v1.6 Task 5: "Üret" closes the panel and the hero works at the anvil (HeroCraft): 2.5 s for an item, 1 s per ingot, a hammer
// beat every 0.5 s. Walking off, a panel or a hit cancels it with nothing spent; at the end Crafting.Craft decides and the HUD says.
public class HeroCraftTests : CraftFixture
{
    void StartDagger()
    {
        Smith(1);
        Give(ItemId.CopperIngot, 2);
        Give(ItemId.SlimeJelly, 1);
        panel.OpenStation(anvil);
        panel.Select(RecipeId.CopperDagger);
        Assert.AreEqual(CraftResult.Ok, panel.Make());
    }

    void AssertNothingSpent()
    {
        Assert.IsNull(craft.Station);
        Assert.AreEqual(0f, craft.Progress01);
        craft.Tick(5f);
        Assert.AreEqual(2, Session.Inventory.Count(ItemId.CopperIngot));
        Assert.AreEqual(1, Session.Inventory.Count(ItemId.SlimeJelly));
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.CopperDagger));
        Assert.AreEqual(1, Session.Crafts.Skill(Profession.Smithing));
    }

    [Test]
    public void WorkFinishesAfterTwoAndAHalfSeconds()
    {
        using var ear = new SfxEar();
        HeroCraft.Dice = new FixedDice(0.5); // no failure, Sıradan at skill 1
        StartDagger();
        Assert.IsFalse(panel.IsOpen, "Üret closes the panel");
        Assert.AreSame(anvil, craft.Station, "the hero works at the anvil");
        CollectionAssert.Contains(ear.Heard, SfxId.AnvilHit, "the first beat sounds at once");

        craft.Tick(2.4f); // the frame the panel let go in: the work still runs
        Assert.AreSame(anvil, craft.Station);
        Assert.AreEqual(2.4f / 2.5f, craft.Progress01, 1e-4f);
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.CopperDagger));
        Assert.AreEqual(2, Session.Inventory.Count(ItemId.CopperIngot), "nothing spent yet");

        craft.Tick(0.2f);
        Assert.IsNull(craft.Station);
        Assert.AreEqual(1, Session.Inventory.Count(ItemId.CopperDagger));
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.CopperIngot));
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.SlimeJelly));
        Assert.AreEqual("Bakır hançer (Sıradan) +1 Demircilik", hud.RewardText);
        CollectionAssert.Contains(ear.Heard, SfxId.ItemPickup);

        // grey (skill 35 over a level-1 recipe): no gain, so no "+0 Demircilik"
        Session.Crafts.AddSkill(Profession.Smithing, 33);
        Give(ItemId.CopperIngot, 2);
        Give(ItemId.SlimeJelly, 1);
        craft.Begin(anvil, RecipeId.CopperDagger, 1, null);
        craft.Tick(2.6f);
        Assert.AreEqual("Bakır hançer (Seçkin)", hud.RewardText);
    }

    // v1.7: the bench beats Stitch (no clang; the spark is HitFx's, which needs sprites a test does not load), the same swing.
    [Test]
    public void BenchBeatsStitchNotTheAnvil()
    {
        using var ear = new SfxEar();
        HeroCraft.Dice = new FixedDice(0.5);
        Tailor(1);
        Give(ItemId.WolfPelt, 2);
        panel.OpenStation(bench);
        panel.Select(RecipeId.TannedLeather);
        Assert.AreEqual(CraftResult.Ok, panel.Make());
        Assert.AreSame(bench, craft.Station);
        CollectionAssert.Contains(ear.Heard, SfxId.Stitch, "the first beat sounds at once");
        craft.Tick(0.6f);
        Assert.AreEqual(2, ear.Heard.Count(id => id == SfxId.Stitch), "a beat every 0.5 s");
        craft.Tick(0.5f);
        CollectionAssert.DoesNotContain(ear.Heard, SfxId.AnvilHit);
        Assert.AreEqual(1, Session.Inventory.Count(ItemId.TannedLeather));
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.WolfPelt));
        Assert.AreEqual("Tabaklanmış deri ×1 +1 Terzilik", hud.RewardText);
    }

    [Test]
    public void SmeltTakesOneSecondEach()
    {
        Smith(1);
        Give(ItemId.CopperOre, 6);
        panel.OpenStation(anvil);
        panel.Select(RecipeId.CopperIngot);
        panel.Step(1);
        panel.Step(1);
        Assert.AreEqual(CraftResult.Ok, panel.Make());
        craft.Tick(2.9f);
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.CopperIngot));
        Assert.AreEqual(6, Session.Inventory.Count(ItemId.CopperOre));
        craft.Tick(0.2f);
        Assert.AreEqual(3, Session.Inventory.Count(ItemId.CopperIngot));
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.CopperOre));
        Assert.AreEqual("Bakır külçesi ×3 +3 Demircilik", hud.RewardText);
    }

    [Test]
    public void CancelLeavesEverything()
    {
        StartDagger();
        craft.Tick(1f);
        PlaceHero(Home + new Vector3(0f, 0f, 0.3f));
        craft.Tick(0.1f);
        AssertNothingSpent(); // walked off

        PlaceHero(Home);
        frame++;
        craft.Begin(anvil, RecipeId.CopperDagger, 1, null);
        var owner = new GameObject("CraftTestPanel");
        try
        {
            UiLock.Take(owner); // the Esc menu, a panel
            craft.Tick(0.1f);
            Assert.IsFalse(combat.CanAct);
        }
        finally
        {
            UiLock.Release(owner);
            Object.DestroyImmediate(owner);
        }
        AssertNothingSpent();

        frame++;
        craft.Begin(anvil, RecipeId.CopperDagger, 1, null);
        craft.Tick(1f);
        Assert.Greater(combat.TakeHit(new HitInfo { damage = 10, from = Home + Vector3.forward }), 0);
        AssertNothingSpent(); // a hit (and a death, which is one)
    }

    [Test]
    public void BagFilledDuringWorkWarnsAndKeepsMaterials()
    {
        StartDagger();
        FillBag(1);
        craft.Tick(1f);
        FillBag(0); // a pickup takes the last slot mid-work
        craft.Tick(2f);
        Assert.AreEqual("Envanter dolu", hud.Warning);
        Assert.IsNull(craft.Station);
        Assert.AreEqual(2, Session.Inventory.Count(ItemId.CopperIngot));
        Assert.AreEqual(1, Session.Inventory.Count(ItemId.SlimeJelly));
        Assert.AreEqual(1, Session.Crafts.Skill(Profession.Smithing));
    }

    [Test]
    public void FailureShowsTheFailText()
    {
        using var ear = new SfxEar();
        HeroCraft.Dice = new FixedDice(0.1); // under orange's 0.30
        StartDagger();
        craft.Tick(3f);
        Assert.AreEqual("Üretim başarısız — malzemeler gitti", hud.Warning);
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.CopperDagger));
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.CopperIngot), "the materials went");
        Assert.AreEqual(2, Session.Crafts.Skill(Profession.Smithing), "the skill still grew");
        CollectionAssert.Contains(ear.Heard, SfxId.PotionDeny);
        Assert.IsNull(hud.RewardText);
    }
}

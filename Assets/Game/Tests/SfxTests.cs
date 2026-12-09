using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

// An SfxPlayer owner for EditMode tests (Unity calls no OnEnable there), muted: Heard is what played since it was made.
public sealed class SfxEar : IDisposable
{
    readonly GameObject go;
    readonly SfxPlayer player;

    public SfxEar()
    {
        go = new GameObject("TestSfx", typeof(AudioSource));
        go.GetComponent<AudioSource>().mute = true;
        player = go.AddComponent<SfxPlayer>();
        Call("OnEnable");
    }

    public List<SfxId> Heard => SfxPlayer.Played;

    void Call(string message) => typeof(SfxPlayer).GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(player, null);

    public void Dispose()
    {
        Call("OnDisable");
        Object.DestroyImmediate(go);
    }
}

public class SfxTests
{
    const int Rate = 44100;

    static SfxParams Sample(Wave wave) => new SfxParams
    {
        Wave = wave, Frequency = 440f, Slide = -1f, Duty = 0.5f,
        Attack = 0.01f, Sustain = 0.05f, Decay = 0.1f, Volume = 1f,
    };

    static float Rms(float[] s)
    {
        double sum = 0;
        foreach (var x in s) sum += x * x;
        return (float)Math.Sqrt(sum / s.Length);
    }

    [Test]
    public void SamplesStayInRange([Values] Wave wave)
    {
        var p = Sample(wave);
        p.Volume = 3f; // louder than full scale: Render clips
        foreach (var x in Sfx.Render(p, Rate)) Assert.That(x, Is.InRange(-1f, 1f));
    }

    [Test]
    public void LengthFollowsTheEnvelope([Values] Wave wave)
    {
        var p = Sample(wave);
        Assert.AreEqual((p.Attack + p.Sustain + p.Decay) * Rate, Sfx.Render(p, Rate).Length, 1f);
    }

    [Test]
    public void SameParamsSameSamples([Values] Wave wave)
    {
        CollectionAssert.AreEqual(Sfx.Render(Sample(wave), Rate), Sfx.Render(Sample(wave), Rate));
    }

    [Test]
    public void NotSilent([Values] Wave wave)
    {
        Assert.Greater(Rms(Sfx.Render(Sample(wave), Rate)), 0.05f);
    }

    [Test]
    public void EverySoundHasAudibleParams([Values] SfxId id)
    {
        var p = Sfx.Of(id);
        var samples = Sfx.Render(p, Rate);
        Assert.AreEqual((p.Attack + p.Sustain + p.Decay) * Rate, samples.Length, 1f);
        Assert.Greater(Rms(samples), 0.01f, $"{id} is silent");
        foreach (var x in samples) Assert.That(x, Is.InRange(-1f, 1f));
    }

    // As loud as the first sounds were (0.25-0.8): no new voice drowns the rest or gets lost.
    [Test]
    public void EverySoundSitsInTheVolumeRange([Values] SfxId id) => Assert.That(Sfx.Of(id).Volume, Is.InRange(0.25f, 0.8f));

    [Test]
    public void EverySoundIsItsOwnVoice()
    {
        var ids = (SfxId[])Enum.GetValues(typeof(SfxId));
        Assert.AreEqual(ids.Length, ids.Select(Sfx.Of).Distinct().Count());
    }

    // v1.7: the cutting bench's beat: shears, not a hammer: noise, very short, high
    [Test]
    public void StitchIsAShortHighSnip()
    {
        var p = Sfx.Of(SfxId.Stitch);
        Assert.AreEqual(Wave.Noise, p.Wave);
        Assert.Less(p.Attack + p.Sustain + p.Decay, 0.1f, "very short");
        Assert.GreaterOrEqual(p.Frequency, 4000f, "high");
        Assert.Less(p.Attack + p.Sustain + p.Decay, Sfx.Of(SfxId.AnvilHit).Decay, "shorter than the anvil's clang");
    }

    // one per line shown: short enough that fast E presses do not pile up
    [Test]
    public void DialogBlipIsShort()
    {
        var p = Sfx.Of(SfxId.DialogBlip);
        Assert.Less(p.Attack + p.Sustain + p.Decay, 0.1f);
    }

    // Q pressed when the bag refuses: a short, low tick, unlike the gulp of a drink
    [Test]
    public void PotionDenyIsAShortDullTick()
    {
        var deny = Sfx.Of(SfxId.PotionDeny);
        var drink = Sfx.Of(SfxId.PotionDrink);
        Assert.Less(deny.Attack + deny.Sustain + deny.Decay, 0.1f);
        Assert.Less(deny.Frequency, 200f, "dull");
        Assert.Greater(drink.Attack + drink.Sustain + drink.Decay, 0.15f, "the gulp is longer than the tick");
    }

    // Stage 4b: the level-up is a rising arpeggio: the pitch climbs in steps of ArpStep every ArpTime, flat in between.
    [Test]
    public void LevelUpClimbsInSteps()
    {
        var p = Sfx.Of(SfxId.LevelUp);
        Assert.Greater(p.ArpStep, 1f, "rising");
        Assert.Greater(p.ArpTime, 0f);
        var samples = Sfx.Render(p, Rate);
        int Crossings(int step)
        {
            int from = (int)((step * p.ArpTime + 0.01f) * Rate), to = (int)(((step + 1) * p.ArpTime - 0.01f) * Rate), n = 0;
            for (int i = from + 1; i < to; i++) if (samples[i] > 0f != samples[i - 1] > 0f) n++;
            return n;
        }
        for (int step = 1; step < 4; step++)
            Assert.AreEqual(p.ArpStep, (float)Crossings(step) / Crossings(step - 1), 0.15f, $"step {step}");
    }

    // Stage 4b: picking up gold is a short bright clink (two quick high notes), an item a short rising tone; both short so a
    // pile of drops picked up together does not drag.
    [Test]
    public void PickupSoundsAreShortAndBright()
    {
        var gold = Sfx.Of(SfxId.GoldPickup);
        var item = Sfx.Of(SfxId.ItemPickup);
        foreach (var p in new[] { gold, item }) Assert.Less(p.Attack + p.Sustain + p.Decay, 0.25f);
        Assert.Greater(gold.Frequency, 1000f, "a clink");
        Assert.Greater(gold.ArpStep, 1f, "two notes up");
        Assert.Greater(item.Slide, 0f, "rising");
        Assert.Less(item.Frequency, gold.Frequency);
    }

    // Stage 4b: wearing or taking off gear in the inventory: a short "tak", a noise click, not a tone like the pickups
    [Test]
    public void EquipIsAShortClick()
    {
        var p = Sfx.Of(SfxId.Equip);
        Assert.Less(p.Attack + p.Sustain + p.Decay, 0.1f);
        Assert.AreEqual(Wave.Noise, p.Wave);
    }

    [Test]
    public void SwingStepsDifferInPitch()
    {
        CollectionAssert.AreEqual(new[] { 1f, 1.08f, 0.9f }, Sfx.SwingPitches);
    }

    [Test]
    public void PlayWithoutAnOwnerIsSilent()
    {
        Assert.DoesNotThrow(() => SfxPlayer.Play(SfxId.Hit, 1.08f));
    }
}

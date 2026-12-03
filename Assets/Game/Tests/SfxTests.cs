using System;
using Game.Rules;
using NUnit.Framework;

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

using System;

namespace Game.Rules
{
    public enum Wave { Square, Saw, Sine, Noise }

    public enum SfxId { Swing, Hit, HeavyHit, Dodge, Dash, Spin, PowerCharge, PowerStrike, HeroHurt, EnemyDeath }

    /// <summary>A trimmed sfxr voice. Slide is octaves per second (negative falls). Times are seconds.</summary>
    public struct SfxParams
    {
        public Wave Wave;
        public float Frequency, Slide, Duty, Attack, Sustain, Decay, Volume;
    }

    // sfxr-style sound maker: one wave, a pitch slide and a linear attack/sustain/decay envelope. Every sound of the
    // game is a named voice here, so the numbers live in one place.
    public static class Sfx
    {
        public static readonly float[] SwingPitches = { 1f, 1.08f, 0.9f }; // combo steps 1, 2, 3

        public static readonly SfxParams Swing = new SfxParams { Wave = Wave.Noise, Frequency = 5000f, Slide = -2f, Attack = 0.02f, Sustain = 0.03f, Decay = 0.1f, Volume = 0.3f };
        public static readonly SfxParams Hit = new SfxParams { Wave = Wave.Noise, Frequency = 1500f, Slide = -2f, Sustain = 0.02f, Decay = 0.12f, Volume = 0.5f };
        public static readonly SfxParams HeavyHit = new SfxParams { Wave = Wave.Noise, Frequency = 500f, Slide = -2.5f, Sustain = 0.05f, Decay = 0.25f, Volume = 0.7f };
        public static readonly SfxParams Dodge = new SfxParams { Wave = Wave.Noise, Frequency = 2500f, Slide = 1.5f, Attack = 0.04f, Sustain = 0.05f, Decay = 0.15f, Volume = 0.25f };
        public static readonly SfxParams Dash = new SfxParams { Wave = Wave.Saw, Frequency = 180f, Slide = 2f, Attack = 0.01f, Sustain = 0.1f, Decay = 0.1f, Volume = 0.3f };
        public static readonly SfxParams Spin = new SfxParams { Wave = Wave.Saw, Frequency = 300f, Slide = 1.5f, Attack = 0.02f, Sustain = 0.12f, Decay = 0.15f, Volume = 0.3f };
        public static readonly SfxParams PowerCharge = new SfxParams { Wave = Wave.Sine, Frequency = 220f, Slide = 2f, Attack = 0.1f, Sustain = 0.3f, Decay = 0.1f, Volume = 0.4f };
        public static readonly SfxParams PowerStrike = new SfxParams { Wave = Wave.Noise, Frequency = 300f, Slide = -1.5f, Sustain = 0.05f, Decay = 0.35f, Volume = 0.8f };
        public static readonly SfxParams HeroHurt = new SfxParams { Wave = Wave.Square, Frequency = 440f, Slide = -3f, Duty = 0.5f, Sustain = 0.05f, Decay = 0.15f, Volume = 0.35f };
        public static readonly SfxParams EnemyDeath = new SfxParams { Wave = Wave.Square, Frequency = 600f, Slide = -4f, Duty = 0.25f, Sustain = 0.1f, Decay = 0.25f, Volume = 0.35f };

        public static SfxParams Of(SfxId id) => id switch
        {
            SfxId.Swing => Swing,
            SfxId.Hit => Hit,
            SfxId.HeavyHit => HeavyHit,
            SfxId.Dodge => Dodge,
            SfxId.Dash => Dash,
            SfxId.Spin => Spin,
            SfxId.PowerCharge => PowerCharge,
            SfxId.PowerStrike => PowerStrike,
            SfxId.HeroHurt => HeroHurt,
            SfxId.EnemyDeath => EnemyDeath,
            _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
        };

        /// <summary>Mono samples in [-1, 1], (attack + sustain + decay) × sampleRate long. Same params, same samples.</summary>
        public static float[] Render(SfxParams p, int sampleRate)
        {
            int attack = (int)MathF.Round(p.Attack * sampleRate), sustain = (int)MathF.Round(p.Sustain * sampleRate);
            int length = (int)MathF.Round((p.Attack + p.Sustain + p.Decay) * sampleRate);
            int decay = Math.Max(1, length - attack - sustain);
            var samples = new float[length];
            var random = new Random(1); // fixed seed: noise is the same every render
            float phase = 0f, noise = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / sampleRate;
                phase += p.Frequency * MathF.Pow(2f, p.Slide * t) / sampleRate;
                bool wrapped = phase >= 1f || i == 0;
                phase -= MathF.Floor(phase);
                if (wrapped) noise = (float)(random.NextDouble() * 2.0 - 1.0); // sfxr noise: a new value every period
                float wave = p.Wave switch
                {
                    Wave.Square => phase < p.Duty ? 1f : -1f,
                    Wave.Saw => 2f * phase - 1f,
                    Wave.Sine => MathF.Sin(2f * MathF.PI * phase),
                    _ => noise,
                };
                float envelope = i < attack ? (float)i / attack : i < attack + sustain ? 1f : 1f - (float)(i - attack - sustain) / decay;
                samples[i] = Math.Clamp(wave * envelope * p.Volume, -1f, 1f);
            }
            return samples;
        }
    }
}

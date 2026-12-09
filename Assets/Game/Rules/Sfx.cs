using System;

namespace Game.Rules
{
    public enum Wave { Square, Saw, Sine, Noise }

    public enum SfxId { Swing, Hit, HeavyHit, Dodge, Dash, Spin, PowerCharge, PowerStrike, HeroHurt, EnemyDeath,
        BoarPaw, BoarCharge, BoarCrash, BowDraw, ArrowLoose, ArrowBreak, BossRoar, RootStrike, Quake, Rain, BossDeath,
        SpringHeal, ChestOpen, WallShut, WallOpen, GateOpen, CrystalMenu, Teleport, DialogBlip,
        PotionDrink, PotionDeny, LevelUp, GoldPickup, ItemPickup, Equip, Sell, QuestDone, GatherOre, GatherHerb, AnvilHit, Stitch }

    /// <summary>A trimmed sfxr voice. Slide is octaves per second (negative falls). Times are seconds.</summary>
    public struct SfxParams
    {
        public Wave Wave;
        public float Frequency, Slide, Duty, Attack, Sustain, Decay, Volume;
        /// <summary>Arpeggio: every ArpTime the pitch jumps by ArpStep (0: none).</summary>
        public float ArpStep, ArpTime;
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

        // Floor 1 (Stage 3). Enemies and the boss sound low and rough; the spring, chest and gate bright and tonal.
        public static readonly SfxParams BoarPaw = new SfxParams { Wave = Wave.Noise, Frequency = 900f, Slide = -1f, Attack = 0.01f, Sustain = 0.03f, Decay = 0.08f, Volume = 0.3f };       // a hoof scrapes the dirt
        public static readonly SfxParams BoarCharge = new SfxParams { Wave = Wave.Square, Frequency = 700f, Slide = -1.5f, Duty = 0.3f, Attack = 0.02f, Sustain = 0.12f, Decay = 0.1f, Volume = 0.35f }; // a squeal as it runs
        public static readonly SfxParams BoarCrash = new SfxParams { Wave = Wave.Noise, Frequency = 220f, Slide = -2f, Sustain = 0.06f, Decay = 0.3f, Volume = 0.75f };    // lower and longer than HeavyHit
        public static readonly SfxParams BowDraw = new SfxParams { Wave = Wave.Saw, Frequency = 260f, Slide = 1.2f, Attack = 0.3f, Sustain = 0.1f, Decay = 0.05f, Volume = 0.25f }; // a creak that tightens through the 0.6 s draw
        public static readonly SfxParams ArrowLoose = new SfxParams { Wave = Wave.Square, Frequency = 520f, Slide = -1f, Duty = 0.5f, Sustain = 0.02f, Decay = 0.12f, Volume = 0.3f };   // the string's twang
        public static readonly SfxParams ArrowBreak = new SfxParams { Wave = Wave.Noise, Frequency = 3000f, Slide = -2f, Sustain = 0.01f, Decay = 0.05f, Volume = 0.25f };   // a short quiet snap
        public static readonly SfxParams BossRoar = new SfxParams { Wave = Wave.Saw, Frequency = 110f, Slide = -0.8f, Attack = 0.1f, Sustain = 0.6f, Decay = 0.4f, Volume = 0.7f };     // through most of the 1.2 s roar
        public static readonly SfxParams RootStrike = new SfxParams { Wave = Wave.Noise, Frequency = 900f, Slide = -1f, Sustain = 0.08f, Decay = 0.25f, Volume = 0.6f };    // roots crack out of the ground
        public static readonly SfxParams Quake = new SfxParams { Wave = Wave.Noise, Frequency = 120f, Slide = -1f, Attack = 0.02f, Sustain = 0.15f, Decay = 0.45f, Volume = 0.8f }; // a deep rumble
        public static readonly SfxParams Rain = new SfxParams { Wave = Wave.Noise, Frequency = 2500f, Slide = -1.5f, Sustain = 0.05f, Decay = 0.25f, Volume = 0.4f };       // leaves and fruit patter down
        public static readonly SfxParams BossDeath = new SfxParams { Wave = Wave.Saw, Frequency = 200f, Slide = -1.5f, Attack = 0.05f, Sustain = 0.4f, Decay = 0.8f, Volume = 0.7f };   // a long falling groan
        public static readonly SfxParams SpringHeal = new SfxParams { Wave = Wave.Sine, Frequency = 660f, Slide = 1f, Attack = 0.05f, Sustain = 0.2f, Decay = 0.3f, Volume = 0.4f };    // higher and softer than PowerCharge
        public static readonly SfxParams ChestOpen = new SfxParams { Wave = Wave.Square, Frequency = 392f, Slide = 1.5f, Duty = 0.5f, Attack = 0.01f, Sustain = 0.1f, Decay = 0.25f, Volume = 0.35f }; // the lid's rising tone
        public static readonly SfxParams WallShut = new SfxParams { Wave = Wave.Noise, Frequency = 300f, Slide = 1.5f, Attack = 0.1f, Sustain = 0.15f, Decay = 0.1f, Volume = 0.6f };   // roots rise behind the hero (0.3 s)
        public static readonly SfxParams WallOpen = new SfxParams { Wave = Wave.Noise, Frequency = 400f, Slide = -1.5f, Attack = 0.02f, Sustain = 0.15f, Decay = 0.2f, Volume = 0.5f };  // and sink back
        public static readonly SfxParams GateOpen = new SfxParams { Wave = Wave.Sine, Frequency = 440f, Slide = 0.8f, Attack = 0.3f, Sustain = 0.4f, Decay = 0.8f, Volume = 0.5f };    // a swell with the gate's flash of light

        // Town (Stage 4a).
        public static readonly SfxParams CrystalMenu = new SfxParams { Wave = Wave.Sine, Frequency = 1320f, Slide = -0.2f, Attack = 0.005f, Sustain = 0.04f, Decay = 0.45f, Volume = 0.3f };  // a soft bell
        public static readonly SfxParams Teleport = new SfxParams { Wave = Wave.Square, Frequency = 500f, Slide = 2.5f, Duty = 0.25f, Attack = 0.05f, Sustain = 0.25f, Decay = 0.3f, Volume = 0.3f }; // a rising shimmer
        public static readonly SfxParams DialogBlip = new SfxParams { Wave = Wave.Square, Frequency = 880f, Duty = 0.5f, Sustain = 0.02f, Decay = 0.04f, Volume = 0.25f }; // a short soft tick per line
        public static readonly SfxParams PotionDrink = new SfxParams { Wave = Wave.Sine, Frequency = 240f, Slide = 2.5f, Attack = 0.01f, Sustain = 0.12f, Decay = 0.12f, Volume = 0.45f };  // a gulp rising
        public static readonly SfxParams PotionDeny = new SfxParams { Wave = Wave.Square, Frequency = 140f, Slide = -1f, Duty = 0.5f, Sustain = 0.015f, Decay = 0.04f, Volume = 0.3f };    // a short dull tick

        // Progress (Stage 4b).
        public static readonly SfxParams LevelUp = new SfxParams { Wave = Wave.Square, Frequency = 392f, Duty = 0.5f, Attack = 0.01f, Sustain = 0.3f, Decay = 0.2f, Volume = 0.35f,
            ArpStep = 1.26f, ArpTime = 0.08f }; // G4 up in major thirds every 0.08 s: a rising arpeggio
        public static readonly SfxParams GoldPickup = new SfxParams { Wave = Wave.Square, Frequency = 1320f, Duty = 0.5f, Sustain = 0.05f, Decay = 0.1f, Volume = 0.3f,
            ArpStep = 1.335f, ArpTime = 0.05f }; // a coin's clink: two quick high notes, a fourth apart
        public static readonly SfxParams ItemPickup = new SfxParams { Wave = Wave.Square, Frequency = 520f, Slide = 2f, Duty = 0.25f, Attack = 0.01f, Sustain = 0.06f, Decay = 0.1f, Volume = 0.3f }; // a short rising tone

        public static readonly SfxParams Sell = new SfxParams { Wave = Wave.Square, Frequency = 990f, Duty = 0.5f, Sustain = 0.04f, Decay = 0.12f, Volume = 0.3f,
            ArpStep = 1.26f, ArpTime = 0.04f }; // gold paid in: a quicker, lower clink than picking it up (buying plays GoldPickup)
        public static readonly SfxParams QuestDone = new SfxParams { Wave = Wave.Square, Frequency = 523f, Duty = 0.25f, Attack = 0.01f, Sustain = 0.3f, Decay = 0.25f, Volume = 0.35f,
            ArpStep = 1.335f, ArpTime = 0.1f }; // a quest handed in: C5 climbing in fourths, slower and brighter than LevelUp
        public static readonly SfxParams Equip = new SfxParams { Wave = Wave.Noise, Frequency = 2500f, Slide = -3f, Sustain = 0.01f, Decay = 0.05f, Volume = 0.35f }; // a short "tak" as gear goes on or off

        // Gathering (v1.5): one beat every 0.5 s while E is held.
        public static readonly SfxParams GatherOre = new SfxParams { Wave = Wave.Square, Frequency = 1100f, Slide = -2f, Duty = 0.5f, Sustain = 0.01f, Decay = 0.08f, Volume = 0.25f }; // a pick's "tink" on stone
        public static readonly SfxParams GatherHerb = new SfxParams { Wave = Wave.Noise, Frequency = 4000f, Slide = -1f, Attack = 0.02f, Sustain = 0.03f, Decay = 0.08f, Volume = 0.25f }; // a soft rustle of leaves

        // Smithing (v1.6): one hammer beat every 0.5 s while the hero works at the anvil.
        public static readonly SfxParams AnvilHit = new SfxParams { Wave = Wave.Square, Frequency = 700f, Slide = -1.5f, Duty = 0.5f, Decay = 0.12f, Volume = 0.3f }; // a hammer's clang on the anvil

        // Tailoring (v1.7): one beat every 0.5 s at the cutting bench.
        public static readonly SfxParams Stitch = new SfxParams { Wave = Wave.Noise, Frequency = 6000f, Slide = -1f, Attack = 0.005f, Sustain = 0.01f, Decay = 0.05f, Volume = 0.25f }; // a quick high snip, like shears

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
            SfxId.BoarPaw => BoarPaw,
            SfxId.BoarCharge => BoarCharge,
            SfxId.BoarCrash => BoarCrash,
            SfxId.BowDraw => BowDraw,
            SfxId.ArrowLoose => ArrowLoose,
            SfxId.ArrowBreak => ArrowBreak,
            SfxId.BossRoar => BossRoar,
            SfxId.RootStrike => RootStrike,
            SfxId.Quake => Quake,
            SfxId.Rain => Rain,
            SfxId.BossDeath => BossDeath,
            SfxId.SpringHeal => SpringHeal,
            SfxId.ChestOpen => ChestOpen,
            SfxId.WallShut => WallShut,
            SfxId.WallOpen => WallOpen,
            SfxId.GateOpen => GateOpen,
            SfxId.CrystalMenu => CrystalMenu,
            SfxId.Teleport => Teleport,
            SfxId.DialogBlip => DialogBlip,
            SfxId.PotionDrink => PotionDrink,
            SfxId.PotionDeny => PotionDeny,
            SfxId.LevelUp => LevelUp,
            SfxId.GoldPickup => GoldPickup,
            SfxId.ItemPickup => ItemPickup,
            SfxId.Equip => Equip,
            SfxId.Sell => Sell,
            SfxId.QuestDone => QuestDone,
            SfxId.GatherOre => GatherOre,
            SfxId.GatherHerb => GatherHerb,
            SfxId.AnvilHit => AnvilHit,
            SfxId.Stitch => Stitch,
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
                float arp = p.ArpTime > 0f ? MathF.Pow(p.ArpStep, MathF.Floor(t / p.ArpTime)) : 1f;
                phase += p.Frequency * arp * MathF.Pow(2f, p.Slide * t) / sampleRate;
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

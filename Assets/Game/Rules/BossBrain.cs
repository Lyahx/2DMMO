using System;
using System.Numerics;

namespace Game.Rules
{
    /// <summary>Strike lasts one Tick: the body hits the pattern's area on the Tick that enters it.</summary>
    public enum BossState { Idle, Telegraph, Strike, Cooldown, Roar, Dead }

    public enum BossPattern { Cone, Ring, Rain } // order = Tuning.BossWeights order

    /// <summary>
    /// Tree guardian: Telegraph (Pattern) → Strike → Cooldown, over and over. At half health it roars once
    /// (after a running telegraph and strike) and enters phase 2. No movement or areas here: the body reads State/Pattern.
    /// </summary>
    public sealed class BossBrain
    {
        readonly Func<int, int> _roll;
        BossPattern _last;
        int _repeat;     // times _last came in a row
        bool _roarDue;

        /// <param name="roll">roll(n) returns 0..n-1; pass new Random(seed).Next in tests. Null: an unseeded Random.</param>
        public BossBrain(Func<int, int> roll = null) => _roll = roll ?? new Random().Next;

        public BossState State { get; private set; }
        public float StateTime { get; private set; }
        public BossPattern Pattern { get; private set; }
        public int Phase { get; private set; } = 1;
        /// <summary>For the health bar. Damage goes through TakeDamage so the roar can trigger.</summary>
        public Health Health { get; } = new Health(Tuning.BossHp, 0f);

        float CooldownTime => Phase == 2 ? Tuning.BossCooldown * Tuning.BossPhase2Cooldown : Tuning.BossCooldown;

        /// <summary>The fight begins (from Idle only: a dead boss stays dead).</summary>
        public void Start()
        {
            if (State == BossState.Idle) NextPattern();
        }

        /// <summary>Full health, phase 1, Idle, pattern history cleared.</summary>
        public void Reset()
        {
            Health.Refill();
            Phase = 1;
            _roarDue = false;
            _repeat = 0;
            Pattern = default;
            Go(BossState.Idle);
        }

        /// <summary>Dead from the start (a floor loaded after this boss fell): no fight, its fall long over.</summary>
        public void Defeat()
        {
            Health.TakeDamage(Health.Max);
            Go(BossState.Dead);
            StateTime = 3600f; // an hour ago: any death clip has played out
        }

        /// <summary>Landed damage; 0 before the fight starts and once dead.</summary>
        public int TakeDamage(int amount)
        {
            if (State == BossState.Idle || State == BossState.Dead) return 0;
            int landed = Health.TakeDamage(amount);
            if (Health.Dead) Go(BossState.Dead);
            else if (Phase == 1 && Health.Current * 2 <= Health.Max) _roarDue = true;
            return landed;
        }

        public void Tick(float dt)
        {
            StateTime += dt;
            switch (State)
            {
                case BossState.Telegraph:
                    if (StateTime >= Tuning.BossTelegraph) Go(BossState.Strike);
                    break;
                case BossState.Strike:
                    if (_roarDue) Roar();
                    else Go(BossState.Cooldown);
                    break;
                case BossState.Cooldown:
                    if (_roarDue) Roar();
                    else if (StateTime >= CooldownTime) NextPattern();
                    break;
                case BossState.Roar:
                    if (StateTime >= Tuning.BossRoar) NextPattern();
                    break;
            }
        }

        public static int Damage(BossPattern p) =>
            p == BossPattern.Cone ? Tuning.BossConeDamage : p == BossPattern.Ring ? Tuning.BossRingDamage : Tuning.BossRainDamage;

        /// <summary>Root strike area: within BossConeRange and half of BossConeDegrees either side of facing (any length).</summary>
        public static bool InCone(Vector2 origin, Vector2 facing, Vector2 point)
        {
            var d = point - origin;
            float len = d.Length();
            if (len > Tuning.BossConeRange) return false;
            if (len < 1e-5f) return true;
            float cos = (float)Math.Cos(Tuning.BossConeDegrees * 0.5 * Math.PI / 180.0);
            return Vector2.Dot(d / len, Vector2.Normalize(facing)) >= cos - 1e-5f;
        }

        /// <summary>Ground slam area: from BossRingInner to BossRingOuter round the boss, both edges included.</summary>
        public static bool InRing(Vector2 origin, Vector2 point)
        {
            float d2 = Vector2.DistanceSquared(origin, point);
            return d2 >= Tuning.BossRingInner * Tuning.BossRingInner && d2 <= Tuning.BossRingOuter * Tuning.BossRingOuter;
        }

        /// <summary>Rain drop centres (radius BossRainRadius): [0] on the hero, the rest evenly round it at BossRainSpread, turned at random.</summary>
        public Vector2[] RainPoints(Vector2 hero)
        {
            var pts = new Vector2[Tuning.BossRainPoints];
            pts[0] = hero;
            double turn = _roll(360) * Math.PI / 180.0, step = 2.0 * Math.PI / (pts.Length - 1);
            for (int i = 1; i < pts.Length; i++)
            {
                double a = turn + step * i;
                pts[i] = hero + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * Tuning.BossRainSpread;
            }
            return pts;
        }

        void Roar()
        {
            _roarDue = false;
            Phase = 2;
            Go(BossState.Roar);
        }

        void NextPattern()
        {
            var w = (int[])(Phase == 2 ? Tuning.BossWeightsPhase2 : Tuning.BossWeights).Clone();
            if (_repeat >= Tuning.BossMaxRepeat) w[(int)_last] = 0;
            int total = 0;
            foreach (int x in w) total += x;
            int r = _roll(total), p = 0;
            while (r >= w[p]) r -= w[p++];
            Pattern = (BossPattern)p;
            _repeat = _repeat > 0 && Pattern == _last ? _repeat + 1 : 1;
            _last = Pattern;
            Go(BossState.Telegraph);
        }

        void Go(BossState s)
        {
            State = s;
            StateTime = 0f;
        }
    }
}

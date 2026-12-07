using System;

namespace Game.Rules
{
    public sealed class Health
    {
        readonly float _hurtInvuln;
        float _invuln;
        double? _shareBeforeResize;

        /// <param name="hurtInvuln">Invulnerability started by a landed hit. Enemies pass 0 so every combo hit lands.</param>
        public Health(int max, float hurtInvuln = Tuning.HurtInvuln)
        {
            Max = max;
            Current = max;
            _hurtInvuln = hurtInvuln;
        }

        public int Max { get; private set; }
        public int Current { get; private set; }
        public bool Invulnerable => _invuln > 0f;
        public bool Dead => Current <= 0;

        /// <summary>Returns the damage that landed (0 when invulnerable or already dead). Overkill is not clipped, so the number shown is the hit.</summary>
        public int TakeDamage(int amount)
        {
            if (Invulnerable || Dead || amount <= 0) return 0;
            Current = Math.Max(0, Current - amount);
            _shareBeforeResize = null;
            SetInvulnerable(_hurtInvuln);
            return amount;
        }

        /// <summary>Never shortens a longer invulnerability already running.</summary>
        public void SetInvulnerable(float seconds) => _invuln = Math.Max(_invuln, seconds);

        public void Tick(float dt) => _invuln = Math.Max(0f, _invuln - dt);

        /// <summary>Up to Max; the dead stay dead (only Refill brings them back).</summary>
        public void Heal(int amount)
        {
            if (Dead || amount <= 0 || Current == Max) return;
            Current = Math.Min(Max, Current + amount);
            _shareBeforeResize = null;
        }

        /// <summary>Keeps the health share (80% stays 80%, armour on or off); never kills the living (at least 1), never raises the dead.</summary>
        public void SetMax(int max)
        {
            if (max == Max) return;
            if (!Dead)
            {
                // Repeated equipment changes use the share before rounding the first change.
                _shareBeforeResize ??= (double)Current / Max;
                Current = Math.Clamp((int)Math.Round(_shareBeforeResize.Value * max), 1, max);
            }
            Max = max;
        }

        /// <summary>A loaded save's health, kept within [1, Max]: a hand-edited or out-of-date number never spawns a dead hero.</summary>
        public void Restore(int hp)
        {
            Current = Math.Clamp(hp, 1, Max);
            _shareBeforeResize = null;
        }

        public void Refill()
        {
            Current = Max;
            _shareBeforeResize = null;
            _invuln = 0f;
        }
    }
}

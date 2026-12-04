using System;

namespace Game.Rules
{
    /// <summary>Healing potions: heal a share of max health, then a short cooldown. Lives in Session so the count crosses scenes.</summary>
    public sealed class PotionBag
    {
        readonly Cooldown _cooldown = new Cooldown();

        public int Count { get; private set; } = Tuning.StartPotions;

        public PotionBag() { }
        /// <summary>A loaded save's count; the cooldown starts ready.</summary>
        public PotionBag(int count) => Count = count;
        /// <summary>The wait after a drink (HUD cover).</summary>
        public Cooldown Cooldown => _cooldown;

        /// <summary>False with no potions, full or dead health, or the cooldown still running.</summary>
        public bool CanDrink(Health health) =>
            Count > 0 && _cooldown.Ready && !health.Dead && health.Current < health.Max;

        public bool TryDrink(Health health)
        {
            if (!CanDrink(health)) return false;
            health.Heal((int)MathF.Round(health.Max * Tuning.PotionHealFraction));
            Count--;
            _cooldown.Start(Tuning.PotionCooldown);
            return true;
        }

        /// <summary>Game time (Time.deltaTime), like the skill cooldowns.</summary>
        public void Tick(float dt) => _cooldown.Tick(dt);

        public void Add(int count) => Count += count;
    }
}

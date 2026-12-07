namespace Game.Rules
{
    /// <summary>Three-step basic attacks. Every weapon uses the same input queue and attack-speed stat.</summary>
    public sealed class WeaponAttack
    {
        static readonly WeaponAttack OneHanded = new(Tuning.SwingDurations, Tuning.ComboMultipliers,
            Tuning.HitRange, Tuning.HitArcDegrees, Tuning.SwingHitAt, Tuning.ComboKnockback, 0f, 1f);
        static readonly WeaponAttack Greatsword = new(new[] { .48f, .54f, .66f }, new[] { 1.25f, 1.35f, 1.8f },
            1.65f, 170f, .56f, .85f, .28f, 1.45f);
        static readonly WeaponAttack Katana = new(new[] { .19f, .20f, .25f }, new[] { .78f, .83f, 1.19f },
            1.24f, 94f, .38f, .32f, 0f, .82f);
        static readonly WeaponAttack Rapier = new(new[] { .21f, .22f, .26f }, new[] { .82f, .90f, 1.24f },
            1.82f, 42f, .42f, .25f, 0f, .9f);
        static readonly WeaponAttack DualWield = new(new[] { .23f, .23f, .29f }, new[] { .85f, .92f, 1.36f },
            1.24f, 128f, .43f, .38f, 0f, .95f);

        readonly float[] durations, damage;
        public readonly float Reach, Arc, HitAt, Knockback, Stagger, TrailScale;

        WeaponAttack(float[] durations, float[] damage, float reach, float arc, float hitAt,
            float knockback, float stagger, float trailScale)
        {
            this.durations = durations;
            this.damage = damage;
            Reach = reach;
            Arc = arc;
            HitAt = hitAt;
            Knockback = knockback;
            Stagger = stagger;
            TrailScale = trailScale;
        }

        public float Duration(int step) => durations[step];
        public float Damage(int step) => damage[step];

        public static WeaponAttack For(WeaponStyle style) => style switch
        {
            WeaponStyle.Greatsword => Greatsword,
            WeaponStyle.Katana => Katana,
            WeaponStyle.Rapier => Rapier,
            WeaponStyle.DualWield => DualWield,
            _ => OneHanded,
        };
    }
}

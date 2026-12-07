namespace Game.Rules
{
    // Timings of the new active attacks. Contact times are in seconds from activation.
    public readonly struct FamilyAttack
    {
        public readonly float Windup, Recovery, Interval, Reach, Arc, Damage, Stagger, Step;
        public readonly int Contacts;
        public float AnimationTime => (Contacts - 1) * Interval + Recovery;

        FamilyAttack(float windup, float recovery, float interval, float reach, float arc,
            float damage, float stagger, float step, int contacts)
        {
            Windup = windup;
            Recovery = recovery;
            Interval = interval;
            Reach = reach;
            Arc = arc;
            Damage = damage;
            Stagger = stagger;
            Step = step;
            Contacts = contacts;
        }

        public static FamilyAttack For(Skill skill) => skill switch
        {
            Skill.RapierThrust => new(.11f, .24f, 0f, 2.12f, 36f, 2.0f, 0f, .38f, 1),
            Skill.DaggerFlurry => new(.09f, .16f, .095f, 1.16f, 80f, .78f, 0f, .20f, 2),
            Skill.ShieldBash => new(.27f, .28f, 0f, 1.28f, 105f, 1.22f, .75f, .20f, 1),
            Skill.DualCross => new(.15f, .24f, .12f, 1.55f, 152f, 1.08f, 0f, .28f, 2),
            _ => default,
        };
    }
}

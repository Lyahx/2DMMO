namespace Game.Rules
{
    /// <summary>Per-species numbers. Spec values come from Tuning; the rest are first-pass picks to tune by playing.</summary>
    public sealed class EnemyProfile
    {
        public int MaxHp;
        public int Damage;
        public float Notice;       // notice hero inside this distance
        public float AttackRange;  // start the windup inside this distance
        public float Windup;       // crouch before the move
        public float LungeTime;    // how long the hop or bite lasts
        public float Recover;      // pause after the move, before chasing again
        public float HurtTime;     // stagger after a hit
        public float ChaseSpeed;   // units/s; hero walks 3, runs 5
        public float LungeSpeed;
        public float ReturnSpeed;

        public static readonly EnemyProfile Slime = new EnemyProfile
        {
            MaxHp = Tuning.SlimeHp, Damage = Tuning.SlimeDamage, Notice = Tuning.SlimeNotice, Windup = Tuning.SlimeWindup,
            AttackRange = 1.3f, LungeTime = 0.35f, Recover = 0.6f, HurtTime = 0.3f,
            ChaseSpeed = 1.5f, LungeSpeed = 4f, ReturnSpeed = 2.5f,
        };

        public static readonly EnemyProfile Wolf = new EnemyProfile
        {
            MaxHp = Tuning.WolfHp, Damage = Tuning.WolfDamage, Notice = Tuning.WolfNotice, Windup = Tuning.WolfWindup,
            AttackRange = 1.8f, LungeTime = 0.3f, Recover = 0.7f, HurtTime = 0.25f,
            ChaseSpeed = 4.5f, LungeSpeed = 2.5f / 0.3f, ReturnSpeed = 4f, // a running hero (5) gets away; the bite covers 2.5 units
        };
    }
}

namespace Game.Rules
{
    /// <summary>How the brain attacks: Melee windup + lunge, Charger windup + straight charge, Ranged draw + shot.</summary>
    public enum EnemyKind { Melee, Charger, Ranged }

    /// <summary>Per-species numbers. Spec values come from Tuning; the rest are first-pass picks to tune by playing.</summary>
    public sealed class EnemyProfile
    {
        public EnemyKind Kind;
        public int MaxHp;
        public int Damage;
        public float Notice;       // notice hero inside this distance
        public float AttackRange;  // start the windup (charger: the charge, ranged: the draw) inside this distance
        public float Windup;       // crouch before the move; the boar's pawing, the archer's draw
        public float LungeTime;    // how long the hop, bite or charge lasts
        public float Recover;      // pause after the move, before chasing again
        public float HurtTime;     // stagger after a hit
        public float ChaseSpeed;   // units/s; hero walks 3, runs 5
        public float LungeSpeed;
        public float ReturnSpeed;
        public float StunTime;     // charger: after hitting a wall
        public float RetreatRange; // ranged: backs off when the hero is closer than this...
        public float SafeRange;    // ...until this far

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

        public static readonly EnemyProfile AlphaWolf = new EnemyProfile
        {
            MaxHp = Tuning.AlphaWolfHp, Damage = Tuning.AlphaWolfDamage, Notice = Tuning.AlphaWolfNotice,
            Windup = Tuning.AlphaWolfWindup, ChaseSpeed = Tuning.AlphaWolfChase,
            AttackRange = 1.8f, LungeTime = 0.3f, Recover = 0.7f, HurtTime = 0.25f, // the wolf's; Task 8 may widen the reach for the bigger body
            LungeSpeed = 2.5f / 0.3f, ReturnSpeed = 4f,
        };

        public static readonly EnemyProfile Boar = new EnemyProfile
        {
            Kind = EnemyKind.Charger,
            MaxHp = Tuning.BoarHp, Damage = Tuning.BoarDamage, Windup = Tuning.BoarWindup, AttackRange = Tuning.BoarChargeRange,
            LungeSpeed = Tuning.BoarChargeSpeed, LungeTime = Tuning.BoarChargeMax / Tuning.BoarChargeSpeed, StunTime = Tuning.BoarStun,
            Notice = 7f, Recover = 0.8f, HurtTime = 0.25f, ChaseSpeed = 3f, ReturnSpeed = 3.5f,
        };

        public static readonly EnemyProfile Archer = new EnemyProfile
        {
            Kind = EnemyKind.Ranged,
            MaxHp = Tuning.ArcherHp, Damage = Tuning.ArcherDamage, Windup = Tuning.ArcherDraw, AttackRange = Tuning.ArcherRange,
            RetreatRange = Tuning.ArcherRetreat, SafeRange = Tuning.ArcherSafe,
            Notice = 8f, Recover = 0.8f, HurtTime = 0.25f, ChaseSpeed = 2.5f, ReturnSpeed = 3f, // retreats at ChaseSpeed: a walking hero (3) catches up
        };
    }
}

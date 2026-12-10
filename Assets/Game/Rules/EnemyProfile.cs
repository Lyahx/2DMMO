namespace Game.Rules
{
    /// <summary>How the brain attacks: Melee windup + lunge, Charger windup + straight charge, Ranged draw + shot.</summary>
    public enum EnemyKind { Melee, Charger, Ranged }
    public enum EnemyVariant { Standard, Skirmisher, Bulwark, Captain, Volley }
    public enum ElitePattern { None, Stomp, Cleave, Pounce, Rush, GroundBurst, Fan, Summon }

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
        public float FanAngle;     // ranged: shoots two additional projectiles at this angle
        public ElitePattern Pattern;
        public float ImpactRadius;
        public int AttackCount;
        public float LeashDistance; // gives the chase up this far from home; 0: Tuning.GiveUpDistance (mini bosses roam farther)
        public float RetreatSpeed;  // ranged: speed of the back-off; 0: ChaseSpeed

        internal EnemyProfile Copy() => (EnemyProfile)MemberwiseClone();

        public EnemyProfile WithVariant(EnemyVariant variant)
        {
            if (variant == EnemyVariant.Standard) return this;
            var result = (EnemyProfile)MemberwiseClone();
            switch (variant)
            {
                case EnemyVariant.Skirmisher:
                    result.MaxHp = System.Math.Max(1, MaxHp * 3 / 4);
                    result.Damage = System.Math.Max(1, Damage * 4 / 5);
                    result.Windup *= .8f;
                    result.ChaseSpeed *= 1.18f;
                    result.LungeSpeed *= 1.13f;
                    break;
                case EnemyVariant.Bulwark:
                    result.MaxHp = MaxHp * 3 / 2;
                    result.Damage = Damage * 6 / 5;
                    result.ChaseSpeed *= .8f;
                    result.Windup = System.Math.Max(.56f, Windup * 1.2f);
                    result.Recover *= 1.2f;
                    if (Kind != EnemyKind.Ranged)
                    {
                        result.Kind = EnemyKind.Charger;
                        result.AttackRange = System.Math.Max(3.2f, AttackRange);
                        result.LungeTime = System.Math.Max(.42f, LungeTime);
                        result.StunTime = System.Math.Max(.85f, StunTime);
                        result.LungeSpeed = System.Math.Max(7f, LungeSpeed);
                    }
                    break;
                case EnemyVariant.Captain:
                    result.MaxHp = MaxHp * 7 / 4;
                    result.Damage = Damage * 5 / 4;
                    result.Notice += .75f;
                    result.HurtTime *= .72f;
                    break;
                case EnemyVariant.Volley:
                    if (Kind == EnemyKind.Ranged)
                    {
                        result.FanAngle = FanAngle > 0f ? FanAngle * 1.5f : 12f;
                        result.Windup = System.Math.Max(Windup, .72f);
                        result.Recover *= 1.15f;
                    }
                    break;
            }
            return result;
        }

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
            AttackRange = 2f, LungeTime = 0.3f, Recover = 0.7f, HurtTime = 0.25f, // the wolf's, but the reach: its 1.5x body is 0.225 wider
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

        public static readonly EnemyProfile Scorpion = new()
        {
            MaxHp = 82, Damage = 15, Notice = 6.5f, Windup = .43f, AttackRange = 2.25f,
            LungeTime = .29f, LungeSpeed = 8.5f, ChaseSpeed = 3.8f, ReturnSpeed = 4f,
            Recover = .82f, HurtTime = .22f,
        };

        public static readonly EnemyProfile MirageWeaver = new()
        {
            Kind = EnemyKind.Ranged, MaxHp = 64, Damage = 14, Notice = 9f, AttackRange = 6.2f,
            Windup = .56f, RetreatRange = 2.2f, SafeRange = 3.8f, ChaseSpeed = 3f,
            ReturnSpeed = 3.6f, Recover = .94f, HurtTime = .26f,
        };

        public static readonly EnemyProfile Frostfang = new()
        {
            MaxHp = 105, Damage = 18, Notice = 7.3f, Windup = .36f, AttackRange = 2.3f,
            LungeTime = .25f, LungeSpeed = 10f, ChaseSpeed = 4.8f, ReturnSpeed = 4.5f,
            Recover = .83f, HurtTime = .23f,
        };

        public static readonly EnemyProfile Shardkin = new()
        {
            Kind = EnemyKind.Ranged, MaxHp = 83, Damage = 15, Notice = 8.8f, AttackRange = 6.4f,
            Windup = .78f, RetreatRange = 2.0f, SafeRange = 3.6f, ChaseSpeed = 2.8f,
            ReturnSpeed = 3.7f, Recover = 1.18f, HurtTime = .26f,
            FanAngle = 13f,
        };
    }
}

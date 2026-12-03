namespace Game.Rules
{
    public enum EnemyState { Idle, Chase, Windup, Lunge, Recover, Hurt, Return, Dead }

    /// <summary>
    /// Enemy state machine, no movement. The caller moves the body by State (chase/lunge/return speeds in the profile)
    /// and feeds back distances. One transition per Tick.
    /// </summary>
    public sealed class EnemyBrain
    {
        readonly EnemyProfile _p;

        public EnemyBrain(EnemyProfile profile) => _p = profile;

        public EnemyState State { get; private set; }
        /// <summary>Seconds in the current state (windup squash progress, etc.).</summary>
        public float StateTime { get; private set; }

        public void Tick(float dt, float distToHero, float distFromHome)
        {
            StateTime += dt;
            switch (State)
            {
                case EnemyState.Idle:
                    if (distToHero <= _p.Notice) Go(EnemyState.Chase);
                    break;
                case EnemyState.Chase:
                    if (distFromHome > Tuning.GiveUpDistance) Go(EnemyState.Return);
                    else if (distToHero <= _p.AttackRange) Go(EnemyState.Windup);
                    break;
                case EnemyState.Windup:
                    if (StateTime >= _p.Windup) Go(EnemyState.Lunge);
                    break;
                case EnemyState.Lunge:
                    if (StateTime >= _p.LungeTime) Go(EnemyState.Recover);
                    break;
                case EnemyState.Recover:
                    if (StateTime >= _p.Recover) Go(EnemyState.Chase);
                    break;
                case EnemyState.Hurt:
                    if (StateTime >= _p.HurtTime) Go(EnemyState.Chase);
                    break;
                case EnemyState.Return:
                    if (distFromHome <= Tuning.HomeArrive) Go(EnemyState.Idle);
                    break;
            }
        }

        /// <summary>A group mate noticed the hero.</summary>
        public void Alert()
        {
            if (State == EnemyState.Idle) Go(EnemyState.Chase);
        }

        /// <summary>The NavMesh has no way to the hero: give the chase up. The windup and lunge go straight and ignore it.</summary>
        public void NoPath()
        {
            if (State == EnemyState.Chase) Go(EnemyState.Return);
        }

        /// <summary>Any hit staggers (cutting a windup or lunge) and re-times the stagger when hit again.</summary>
        public void Hit()
        {
            if (State != EnemyState.Dead) Go(EnemyState.Hurt);
        }

        public void Die() => Go(EnemyState.Dead);
        public void Respawn() => Go(EnemyState.Idle);

        void Go(EnemyState s)
        {
            State = s;
            StateTime = 0f;
        }
    }
}

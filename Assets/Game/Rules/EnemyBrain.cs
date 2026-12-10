using System;

namespace Game.Rules
{
    /// <summary>Charge/Stunned: the charger (boar). Retreat/Draw/Shoot: the ranged kind (archer); Shoot lasts one Tick.</summary>
    public enum EnemyState { Idle, Chase, Windup, Lunge, Recover, Hurt, Return, Dead, Charge, Stunned, Retreat, Draw, Shoot }

    /// <summary>
    /// Enemy state machine, no movement. The caller moves the body by State (chase/lunge/return speeds in the profile)
    /// and feeds back distances. One transition per Tick.
    /// </summary>
    public sealed class EnemyBrain
    {
        EnemyProfile _p;
        float _renotice; // after NoPath: no noticing (or waking by a mate) until this runs out, so an unreachable hero doesn't flicker it
        float _stunLength;

        public EnemyBrain(EnemyProfile profile) => _p = profile;

        /// <summary>A mini boss changes move: the next move's numbers apply from the next Tick. The state and its clock stay.</summary>
        public void SetProfile(EnemyProfile profile) => _p = profile;

        /// <summary>A chained move: leaves Recover for Chase at once (anywhere else it does nothing).</summary>
        public void SkipRecover()
        {
            if (State == EnemyState.Recover) Go(EnemyState.Chase);
        }

        public EnemyState State { get; private set; }
        /// <summary>Seconds in the current state (windup squash progress, etc.).</summary>
        public float StateTime { get; private set; }

        /// <param name="lineClear">Nothing solid between it and the hero (the body checks it for the boar and the archer): without it
        /// the attack waits and the chase goes on, so a boar does not charge a tree and an archer does not shoot a wall.</param>
        public void Tick(float dt, float distToHero, float distFromHome, bool lineClear = true)
        {
            StateTime += dt;
            float leash = _p.LeashDistance > 0f ? _p.LeashDistance : Tuning.GiveUpDistance;
            _renotice = Math.Max(0f, _renotice - dt);
            switch (State)
            {
                case EnemyState.Idle:
                    if (distToHero <= _p.Notice && _renotice <= 0f) Go(EnemyState.Chase);
                    break;
                case EnemyState.Chase:
                    if (distFromHome > leash) Go(EnemyState.Return);
                    // backing off from a hero it cannot see only loses it again (Chase <-> Retreat at a fence corner): walk on
                    else if (_p.Kind == EnemyKind.Ranged && distToHero < _p.RetreatRange && lineClear) Go(EnemyState.Retreat);
                    else if (distToHero <= _p.AttackRange && lineClear) Go(_p.Kind == EnemyKind.Ranged ? EnemyState.Draw : EnemyState.Windup);
                    break;
                case EnemyState.Windup:
                    if (StateTime >= _p.Windup) Go(_p.Kind == EnemyKind.Charger ? EnemyState.Charge : EnemyState.Lunge);
                    break;
                case EnemyState.Lunge:
                case EnemyState.Charge: // LungeTime x LungeSpeed is the charge's full run
                    if (StateTime >= _p.LungeTime) Go(EnemyState.Recover);
                    break;
                case EnemyState.Stunned:
                    if (StateTime >= _stunLength) Go(EnemyState.Chase);
                    break;
                case EnemyState.Retreat:
                    if (distFromHome > leash) Go(EnemyState.Return);
                    else if (distToHero >= _p.SafeRange) Go(EnemyState.Chase);
                    break;
                case EnemyState.Draw:
                    if (StateTime >= _p.Windup) Go(EnemyState.Shoot);
                    break;
                case EnemyState.Shoot:
                    Go(EnemyState.Recover);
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
            if (State == EnemyState.Idle && _renotice <= 0f) Go(EnemyState.Chase);
        }

        /// <summary>The NavMesh has no way to the hero: give the chase up. The windup and lunge go straight and ignore it.</summary>
        public void NoPath()
        {
            if (State != EnemyState.Chase) return;
            Go(EnemyState.Return);
            _renotice = Tuning.RenoticeDelay;
        }

        /// <summary>The charge ran into a wall or tree: stunned, or with no stun time (the rotten boar's) it just ends.</summary>
        public void HitWall()
        {
            if (State != EnemyState.Charge) return;
            if (_p.StunTime > 0f) StunFor(_p.StunTime);
            else Go(EnemyState.Recover);
        }

        public void StunFor(float seconds)
        {
            if (State == EnemyState.Dead || seconds <= 0f) return;
            if (State != EnemyState.Stunned) Go(EnemyState.Stunned);
            else if (StateTime + seconds <= _stunLength) return;
            _stunLength = StateTime + seconds;
        }

        /// <summary>The charge ran into the hero (the body deals the damage): it ends without a stun.</summary>
        public void HitHero()
        {
            if (State == EnemyState.Charge) Go(EnemyState.Recover);
        }

        /// <summary>The archer has no room to back off (wall behind): it stands and draws instead.</summary>
        public void Cornered()
        {
            if (State == EnemyState.Retreat) Go(EnemyState.Draw);
        }

        /// <summary>Any hit staggers (cutting a windup, lunge, charge or draw) and re-times the stagger when hit again.
        /// A stunned enemy stays stunned on its own clock.</summary>
        public void Hit()
        {
            if (State != EnemyState.Dead && State != EnemyState.Stunned) Go(EnemyState.Hurt);
        }

        public void Die() => Go(EnemyState.Dead);

        public void Respawn()
        {
            Go(EnemyState.Idle);
            _renotice = 0f;
        }

        void Go(EnemyState s)
        {
            State = s;
            StateTime = 0f;
        }
    }
}

using Game.Rules;
using UnityEngine;
using UnityEngine.AI;

// One of the town's fake players: walks the NavMesh to a random wander point, idles there 2-6 s, picks another; now and then
// sits on a free bench (one sitter per bench) for 6-15 s instead. Not solid: no collider, so the hero walks through it and
// the NavMesh never sees it. Fake players keep off each other: a soft push that also steps a walker aside round one ahead,
// and a walker never walks towards one that close (Avoid). HeroAnimator draws it (its look's sprites; the looping "sit" clip on a bench). Tick runs on scaled time.
// The path follow is Enemy.Steer's idea, simplified: the target never moves, so the path is found once (and every
// RepathEvery seconds after a push), with no direct-chase shortcut.
[RequireComponent(typeof(HeroAnimator))]
public class FakePlayer : MonoBehaviour
{
    public enum Mode { Wait, Walk, Sit }

    public Transform[] points;  // the wander points
    public Bench[] benches;
    public int seed;            // edit-mode runs (tests) repeat; Play mixes in the clock so every visit differs

    const float Arrive = 0.1f;        // this close to the target is there
    const float CornerReached = 0.2f; // as Enemy
    const float SampleReach = 0.5f;
    const float RepathEvery = 1f;

    System.Random rng;
    NavMeshPath path;
    readonly Vector3[] corners = new Vector3[32];
    int cornerCount, corner;
    float timeLeft, repathIn, speed;
    FakePlayer[] crowd;

    public Mode State { get; private set; }
    public Vector3 Target { get; private set; }
    /// <summary>The bench it is walking to or sitting on (reserved: no other fake player picks it).</summary>
    public Bench Bench { get; private set; }

    HeroAnimator Animator => GetComponent<HeroAnimator>();

    static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

    void Update() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        if (rng == null) // first tick: a staggered start where it stands
        {
            rng = new System.Random(Application.isPlaying ? seed ^ System.Environment.TickCount : seed);
            crowd = transform.parent != null ? transform.parent.GetComponentsInChildren<FakePlayer>() : new[] { this };
            Target = transform.position;
            timeLeft = (float)rng.NextDouble() * 2f;
        }
        switch (State)
        {
            case Mode.Wait:
                Animator.Drive(Vector3.zero, 0f);
                Move(Separation(Vector3.zero) * dt);
                if ((timeLeft -= dt) <= 0f) PickTarget();
                break;
            case Mode.Sit:
                if ((timeLeft -= dt) > 0f) break;
                Bench = null;
                Animator.PlayClip(null, 0f); // stands up
                PickTarget();
                break;
            case Mode.Walk:
                Walk(dt);
                break;
        }
    }

    /// <summary>Sits down on the bench's seat, looking its way, for 6-15 s.</summary>
    public void SitOn(Bench bench)
    {
        rng ??= new System.Random(seed);
        Bench = bench;
        Target = transform.position = bench.Seat;
        State = Mode.Sit;
        timeLeft = Range(Tuning.FakeSitMin, Tuning.FakeSitMax);
        Animator.Drive(bench.facing, 0f);
        Animator.PlayClip("sit", timeLeft);
    }

    float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);

    // A free bench now and then, else a wander point nobody else is at or heading to; never where it already is.
    void PickTarget()
    {
        Bench = null;
        if (benches != null && rng.NextDouble() < Tuning.FakeSitChance)
        {
            var free = System.Array.FindAll(benches, b => Flat(b.Seat - Target).magnitude > Arrive && System.Array.TrueForAll(crowd, p => p.Bench != b));
            if (free.Length > 0) Bench = free[rng.Next(free.Length)];
        }
        if (Bench != null) Target = Bench.Seat;
        else
        {
            var open = System.Array.FindAll(points, w => Flat(w.position - Target).magnitude > Arrive
                && System.Array.TrueForAll(crowd, p => p == this || Flat(p.Target - w.position).magnitude > Arrive));
            if (open.Length > 0) Target = open[rng.Next(open.Length)].position;
        }
        speed = Tuning.FakeWalkSpeed * (1f + Range(-Tuning.FakeSpeedSpread, Tuning.FakeSpeedSpread));
        repathIn = 0f;
        State = Mode.Walk;
    }

    void Walk(float dt)
    {
        var from = transform.position;
        if ((repathIn -= dt) <= 0f)
        {
            repathIn = RepathEvery;
            path ??= new NavMeshPath();
            cornerCount = 0;
            if (NavMesh.SamplePosition(from, out var start, SampleReach, NavMesh.AllAreas)
                && NavMesh.SamplePosition(Target, out var end, SampleReach, NavMesh.AllAreas)
                && NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                cornerCount = path.GetCornersNonAlloc(corners);
            corner = 1; // corners[0] is where it stands
        }
        if (cornerCount < 2) // no way there: idle a moment, then try somewhere else
        {
            State = Mode.Wait;
            timeLeft = Tuning.FakeWaitMin;
            Bench = null;
            return;
        }
        while (corner < cornerCount - 1 && Flat(corners[corner] - from).magnitude < CornerReached) corner++;
        var offset = Flat((corner == cornerCount - 1 ? Target : corners[corner]) - from);
        if (corner == cornerCount - 1 && offset.magnitude <= Mathf.Max(Arrive, speed * dt))
        {
            if (Bench != null) { SitOn(Bench); return; }
            transform.position = new Vector3(Target.x, from.y, Target.z);
            State = Mode.Wait;
            timeLeft = Range(Tuning.FakeWaitMin, Tuning.FakeWaitMax);
            Animator.Drive(Vector3.zero, 0f);
            return;
        }
        var dir = offset.normalized;
        Animator.Drive(dir, speed);
        Move(Avoid(dir * speed + Separation(dir)) * dt);
    }

    // Away from every other fake player inside FakeSeparationRadius, stronger the closer; a walker also steps to its
    // right round one ahead of it, so two meeting head-on pass instead of pushing. A sitter is never pushed.
    Vector3 Separation(Vector3 heading)
    {
        var push = Vector3.zero;
        foreach (var other in crowd)
        {
            if (other == this || !other.isActiveAndEnabled) continue;
            var away = Flat(transform.position - other.transform.position);
            float d = away.magnitude;
            if (d < 1e-4f || d >= Tuning.FakeSeparationRadius) continue;
            float w = 1f - d / Tuning.FakeSeparationRadius;
            push += away / d * w;
            if (Vector3.Dot(away, heading) < 0f) push += Vector3.Cross(Vector3.up, heading) * w;
        }
        return push * Tuning.FakeSeparationSpeed;
    }

    // Takes out the velocity towards any close fake player: a walker never closes in on another, it only goes round.
    Vector3 Avoid(Vector3 velocity)
    {
        foreach (var other in crowd)
        {
            if (other == this || !other.isActiveAndEnabled) continue;
            var to = Flat(other.transform.position - transform.position);
            float d = to.magnitude;
            if (d < 1e-4f || d >= Tuning.FakeSeparationRadius) continue;
            float closing = Vector3.Dot(velocity, to / d);
            if (closing > 0f) velocity -= to / d * closing;
        }
        return velocity;
    }

    // Slides along the NavMesh edge instead of leaving it; keeps its height (flat town).
    void Move(Vector3 step)
    {
        if (step == Vector3.zero) return;
        var to = transform.position + step;
        if (NavMesh.SamplePosition(to, out var on, SampleReach, NavMesh.AllAreas)) to = new Vector3(on.position.x, transform.position.y, on.position.z);
        else return;
        transform.position = to;
    }
}

using Game.Rules;
using UnityEngine;

// The boss area's way in: a wall of roots (this object) that lies sunk in the ground while the way is open. When the hero
// walks EnterDepth past it towards the boss, the roots rise behind them and the fight begins. The wall is shut exactly
// while the boss fights, so it sinks again when the boss falls; a fallen boss fights again only once it is back (Boss.Revive,
// after BossRespawnSeconds of play time) and Idle (a hero who dies leaves the floor: HeroRespawn). Its solid box sits on
// Default, so a roll or dash (they only ignore Hero-Enemy contacts) does not pass either.
[RequireComponent(typeof(BoxCollider))]
public class BossArena : MonoBehaviour
{
    public const float EnterDepth = 2f; // past the wall's middle: the hero is clear of its box (half a unit deep) when it shuts
    const float RiseTime = 0.3f;        // the roots rising or sinking through the frames

    public Boss boss;
    public HeroCombat hero;
    public Sprite[] frames; // spr_root_wall_0..3: 0 risen (shut), 3 sunk (open)

    float sunk = 1f; // 0 risen .. 1 sunk: which frame shows

    public bool Closed => GetComponent<BoxCollider>().enabled;

    void Update() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        if (boss == null) return;
        if (boss.State == BossState.Idle && hero != null && hero.Alive && Depth(hero.transform.position) >= EnterDepth) boss.Begin();
        var box = GetComponent<BoxCollider>();
        if (box.enabled != boss.Fighting) SfxPlayer.Play(boss.Fighting ? SfxId.WallShut : SfxId.WallOpen);
        box.enabled = boss.Fighting;
        sunk = Mathf.MoveTowards(sunk, boss.Fighting ? 0f : 1f, dt / RiseTime);
        if (frames.Length > 0) GetComponent<SpriteRenderer>().sprite = frames[Mathf.RoundToInt(sunk * (frames.Length - 1))];
    }

    // How far a point lies past the wall, towards the boss.
    float Depth(Vector3 p)
    {
        var into = boss.transform.position - transform.position;
        into.y = 0f;
        var offset = p - transform.position;
        offset.y = 0f;
        return Vector3.Dot(offset, into.normalized);
    }
}

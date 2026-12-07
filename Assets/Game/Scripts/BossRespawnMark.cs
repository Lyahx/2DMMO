using Game.Rules;
using UnityEngine;

// v1.5.1: a pale ring where a beaten floor boss stood, shown (its child renderers) while the boss waits to come back. A hero
// who walks within radius is told once how long ("Ağaç Koruyucu 20 dakika sonra dönecek"); stepping out and in tells again.
public class BossRespawnMark : MonoBehaviour
{
    public FloorBoss boss;
    public string displayName;
    public HeroCombat hero;
    public float radius = 2.5f;

    bool? shown;
    bool near;

    void Update() => Tick();

    public void Tick()
    {
        float now = boss switch { FloorBoss.Grove => Boss.Clock(), FloorBoss.Desert => DesertGuardian.Clock(), _ => FrostGuardian.Clock() };
        bool waiting = BossRespawn.Waiting(boss, now);
        if (shown != waiting)
        {
            shown = waiting;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = waiting;
        }
        var offset = hero != null ? hero.transform.position - transform.position : Vector3.zero;
        offset.y = 0f;
        bool inside = waiting && hero != null && offset.sqrMagnitude <= radius * radius;
        if (inside && !near) FindAnyObjectByType<Hud>()?.Warn($"{displayName} {BossRespawn.MinutesLeft(boss, now)} dakika sonra dönecek");
        near = inside;
    }
}

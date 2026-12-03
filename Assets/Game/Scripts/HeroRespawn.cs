using System.Linq;
using UnityEngine;

// At 0 health the hero is back the same frame: no death animation, no fade (Karar #37). Back at the boss door if the boss
// fight was on, else at start. The hero comes back clean and every enemy goes home with full health, the dead ones too
// (review focus 5); a living boss starts over (so the root wall sinks), no arrow stays in flight and the camera stops
// shaking. LateUpdate: after this frame's enemy hits.
[RequireComponent(typeof(HeroCombat))]
public class HeroRespawn : MonoBehaviour
{
    public Transform start, bossDoor;

    void LateUpdate()
    {
        if (!GetComponent<HeroCombat>().Alive) Respawn();
    }

    public void Respawn()
    {
        var bosses = FindObjectsByType<Boss>();
        var point = bossDoor != null && bosses.Any(b => b.Fighting) ? bossDoor : start; // asked before the fight resets
        var at = point != null ? point.position : Vector3.zero;
        GetComponent<HeroCombat>().Respawn(at);
        foreach (var spawn in FindObjectsByType<EnemySpawn>()) spawn.ResetEnemy();
        foreach (var boss in bosses) boss.ResetFight(); // a dead one stays dead
        foreach (var arrow in FindObjectsByType<Projectile>())
            if (Application.isPlaying) Destroy(arrow.gameObject);
            else DestroyImmediate(arrow.gameObject); // EditMode tests
        var rig = FindAnyObjectByType<CameraRig>();
        if (rig == null) return;
        rig.transform.position = at; // cut, don't glide across the map
        rig.Shake.Stop();
    }
}

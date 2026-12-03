using UnityEngine;

// At 0 health the hero is back at start the same frame: no death animation, no fade (Karar #37). The hero comes back
// clean and every enemy goes home with full health, the dead ones too (review focus 5). LateUpdate: after this
// frame's enemy hits.
[RequireComponent(typeof(HeroCombat))]
public class HeroRespawn : MonoBehaviour
{
    public Transform start;

    void LateUpdate()
    {
        if (!GetComponent<HeroCombat>().Alive) Respawn();
    }

    public void Respawn()
    {
        var at = start != null ? start.position : Vector3.zero;
        GetComponent<HeroCombat>().Respawn(at);
        foreach (var spawn in FindObjectsByType<EnemySpawn>()) spawn.ResetEnemy();
        var rig = FindAnyObjectByType<CameraRig>();
        if (rig != null) rig.transform.position = at; // cut, don't glide across the map
    }
}

using Game.Rules;
using UnityEngine;

// Where one enemy (its child) lives: its home, its group (mates within GroupAlertRadius join a chase) and its respawn,
// RespawnSeconds after it died. An empty spawn (enemy null) is a spot waiting for its enemy (the wolves, Task 8).
public class EnemySpawn : MonoBehaviour
{
    public string group;
    public Enemy enemy;

    float deadFor;

    void Update() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        if (enemy == null || enemy.Alive)
        {
            deadFor = 0f;
            return;
        }
        deadFor += dt;
        if (deadFor >= Tuning.RespawnSeconds) ResetEnemy();
    }

    /// <summary>The enemy home at once with full health, dead or not.</summary>
    public void ResetEnemy()
    {
        deadFor = 0f;
        if (enemy != null) enemy.Respawn();
    }
}

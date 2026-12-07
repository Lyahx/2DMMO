using UnityEngine;

// The rig ROOT follows `target` at yaw 0 (fixed camera, Karar #44); HeroMover.cameraPivot is this root.
// The camera is a child at CameraOffset(pitch, 0, distance) looking at the root.
// While the boss fights, the root leans from the hero towards the boss and north, and the camera pulls back a little,
// so the 4 u tree's crown is not cut off and stays under the HUD's boss bar. It glides there and back like the follow.
// Shake (CameraShake) moves only the camera child, on top of all that.
[DefaultExecutionOrder(-100)] // runs before Billboard/HeroAnimator LateUpdate so they see this frame's camera
public class CameraRig : MonoBehaviour
{
    public Transform target;
    public Boss boss;
    public DesertGuardian desertBoss;
    public FrostGuardian frostBoss;
    [SerializeField] float pitch = 35f, distance = 18f, fov = 25f, followSharpness = 10f;
    [SerializeField] float bossLead = 0.35f, bossLift = 2.6f, bossShiftMax = 3.8f, bossDistance = 20f;

    public readonly CameraShake Shake = new CameraShake();

    Camera cam;
    float pulledBack; // units past `distance`, gliding to bossDistance - distance in the fight

    // Vector from the target to the camera. At yaw 90 the camera is west of the target (W then walks east).
    public static Vector3 CameraOffset(float pitch, float yaw, float distance)
    {
        float p = pitch * Mathf.Deg2Rad;
        return Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, distance * Mathf.Sin(p), -distance * Mathf.Cos(p));
    }

    void LateUpdate()
    {
        Shake.Tick(Time.unscaledDeltaTime); // real time: it shakes through a hit-stop (see CameraShake)
        Tick(Time.deltaTime);
    }

    public void Tick(float dt)
    {
        float follow = 1f - Mathf.Exp(-followSharpness * dt);
        Transform opponent = boss != null && boss.Fighting ? boss.transform :
            desertBoss != null && desertBoss.Fighting ? desertBoss.transform :
            frostBoss != null && frostBoss.Fighting ? frostBoss.transform : null;
        bool fight = opponent != null;
        if (target != null)
        {
            var goal = target.position;
            if (fight)
            {
                var lean = (opponent.position - goal) * bossLead + Vector3.forward * bossLift;
                lean.y = 0f;
                goal += Vector3.ClampMagnitude(lean, bossShiftMax); // the hero stays on screen however far south
            }
            transform.position = Vector3.Lerp(transform.position, goal, follow);
        }
        pulledBack = Mathf.Lerp(pulledBack, fight ? bossDistance - distance : 0f, follow);

        transform.rotation = Quaternion.identity;
        if (cam == null) cam = GetComponentInChildren<Camera>();
        if (cam == null) return;
        cam.fieldOfView = fov;
        cam.transform.SetLocalPositionAndRotation(CameraOffset(pitch, 0f, distance + pulledBack) + Shake.Offset, Quaternion.Euler(pitch, 0f, 0f));
    }
}

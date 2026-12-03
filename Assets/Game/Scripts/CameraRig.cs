using UnityEngine;

// The rig ROOT follows `target` at yaw 0 (fixed camera, Karar #44); HeroMover.cameraPivot is this root.
// The camera is a child at CameraOffset(pitch, 0, distance) looking at the root.
[DefaultExecutionOrder(-100)] // runs before Billboard/HeroAnimator LateUpdate so they see this frame's camera
public class CameraRig : MonoBehaviour
{
    public Transform target;
    [SerializeField] float pitch = 35f, distance = 18f, fov = 25f, followSharpness = 10f;

    Camera cam;

    // Vector from the target to the camera. At yaw 90 the camera is west of the target (W then walks east).
    public static Vector3 CameraOffset(float pitch, float yaw, float distance)
    {
        float p = pitch * Mathf.Deg2Rad;
        return Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, distance * Mathf.Sin(p), -distance * Mathf.Cos(p));
    }

    void LateUpdate() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        if (target != null)
            transform.position = Vector3.Lerp(transform.position, target.position, 1f - Mathf.Exp(-followSharpness * dt));

        transform.rotation = Quaternion.identity;
        if (cam == null) cam = GetComponentInChildren<Camera>();
        if (cam == null) return;
        cam.fieldOfView = fov;
        cam.transform.SetLocalPositionAndRotation(CameraOffset(pitch, 0f, distance), Quaternion.Euler(pitch, 0f, 0f));
    }
}

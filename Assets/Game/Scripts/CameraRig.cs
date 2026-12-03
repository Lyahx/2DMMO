using UnityEngine;
using UnityEngine.InputSystem;

// The rig ROOT follows `target` and is rotated to exactly Euler(0, Yaw, 0); HeroMover.cameraPivot is this root.
// The camera is a child at CameraOffset(pitch, 0, distance) looking at the root, so its world yaw equals Yaw.
[DefaultExecutionOrder(-100)] // runs before Billboard/HeroAnimator LateUpdate so they read this frame's yaw
public class CameraRig : MonoBehaviour
{
    public Transform target;
    [SerializeField] float pitch = 35f, distance = 18f, fov = 25f, followSharpness = 10f;

    public float Yaw { get; private set; }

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

        if (allowRotation) // rotation experiment (Karar #24): see the marked block below
        {
            int step = (rotateRight != null && rotateRight.action.WasPressedThisFrame() ? 1 : 0)
                     - (rotateLeft != null && rotateLeft.action.WasPressedThisFrame() ? 1 : 0);
            if (step != 0)
            {
                turnFrom = Yaw; // a press mid-turn starts from where the view is now, aiming one step past the old target
                targetYaw = TargetYawAfterStep(targetYaw, step);
                turnTime = 0f;
            }
            turnTime += dt;
            Yaw = YawAt(turnFrom, targetYaw, turnTime / Mathf.Max(rotateDuration, 1e-4f));
        }

        transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
        if (cam == null) cam = GetComponentInChildren<Camera>();
        if (cam == null) return;
        cam.fieldOfView = fov;
        cam.transform.SetLocalPositionAndRotation(CameraOffset(pitch, 0f, distance), Quaternion.Euler(pitch, 0f, 0f));
    }

    // ---- ROTATION EXPERIMENT (Karar #24): to drop it, delete this block, the allowRotation branch in Tick, and OnEnable/OnDisable ----
    public bool allowRotation;
    [SerializeField] float rotateDuration = 0.25f;
    [SerializeField] InputActionReference rotateLeft, rotateRight; // CameraLeft = step -1, CameraRight = step +1

    float turnFrom, targetYaw, turnTime;

    void OnEnable()
    {
        if (rotateLeft != null) rotateLeft.action.Enable();
        if (rotateRight != null) rotateRight.action.Enable();
    }

    void OnDisable()
    {
        if (rotateLeft != null) rotateLeft.action.Disable();
        if (rotateRight != null) rotateRight.action.Disable();
    }

    public static float TargetYawAfterStep(float currentTargetYaw, int step) =>
        Mathf.Repeat(currentTargetYaw + step * 90f, 360f);

    // t in 0..1 eased; DeltaAngle makes it the short way round (270 -> 0 is +90).
    public static float YawAt(float from, float to, float t) =>
        Mathf.Repeat(from + Mathf.DeltaAngle(from, to) * Mathf.SmoothStep(0f, 1f, t), 360f);
    // ---- END ROTATION EXPERIMENT ----
}

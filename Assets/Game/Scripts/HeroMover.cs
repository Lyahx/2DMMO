using UnityEngine;
using UnityEngine.InputSystem;

// Walks/runs the hero relative to the camera. Camera rig root yaw = cameraPivot's y rotation.
// Walks only while HeroCombat.CanAct (Free, no panel open); Push (swing step, roll, knockback) moves the hero regardless.
[RequireComponent(typeof(CharacterController))]
public class HeroMover : MonoBehaviour
{
    [SerializeField] InputActionReference move, run;
    [SerializeField] float walkSpeed = 3f, runSpeed = 5f;
    [SerializeField] Transform cameraPivot;

    const float Gravity = -9.81f;

    CharacterController controller;
    HeroAnimator animator;
    HeroCombat combat;
    InputAction moveAction, runAction;
    float fallSpeed, animSpeed;
    Vector3 pushVelocity;
    float pushLeft;

    // Input "up" goes away from the camera; the result is XZ-plane and never longer than 1 (no faster diagonals).
    public static Vector3 CameraRelativeMove(Vector2 input, float cameraYaw) =>
        Vector3.ClampMagnitude(Quaternion.Euler(0f, cameraYaw, 0f) * new Vector3(input.x, 0f, input.y), 1f);

    // Where the player pushes in the world right now (zero without input).
    public Vector3 InputDirection =>
        CameraRelativeMove(moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero, cameraPivot != null ? cameraPivot.eulerAngles.y : 0f);

    // Moves at velocity for seconds instead of walking; a new push replaces the one running.
    public void Push(Vector3 velocity, float seconds)
    {
        pushVelocity = velocity;
        pushLeft = seconds;
    }

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.stepOffset = 0f; // it climbed onto enemies' bodies (a roll ending in one, or walking into one); the floors are flat
        animator = GetComponent<HeroAnimator>();
        combat = GetComponent<HeroCombat>();
        moveAction = move != null ? move.action : null;
        runAction = run != null ? run.action : null;
    }

    void OnEnable()
    {
        moveAction?.Enable();
        runAction?.Enable();
    }

    void OnDisable()
    {
        moveAction?.Disable();
        runAction?.Disable();
    }

    void Update() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        float speed = runAction != null && runAction.IsPressed() ? runSpeed : walkSpeed;
        bool free = combat != null ? combat.CanAct : !UiLock.Held;
        var input = InputDirection;
        var velocity = free ? input * speed : Vector3.zero;
        var step = velocity * dt;
        bool pushed = pushLeft > 0f;
        if (pushed)
        {
            step = pushVelocity * Mathf.Min(pushLeft, dt); // the last frame covers only what is left: exact distance
            pushLeft -= dt;
        }

        // small downward push while grounded keeps isGrounded true on the next frame
        fallSpeed = controller.isGrounded ? -1f : fallSpeed + Gravity * dt;
        controller.Move(step + Vector3.up * fallSpeed * dt);

        // face where the player pushes, but pick walk/idle from the real speed so pushing into a rock idles
        var moved = controller.velocity;
        moved.y = 0f;
        // a push (roll, swing step) plays its own clip: its speed must not leak into a run frame when the clip ends
        animSpeed = SmoothSpeed(animSpeed, pushed ? 0f : moved.magnitude, dt);
        if (animator != null) animator.Drive(velocity, AnimSpeed(animSpeed, velocity.magnitude, free ? input.magnitude : 0f));
    }

    // controller.velocity flips between 0 and the slide speed frame to frame against a wall; smoothing stops sprite flicker
    public static float SmoothSpeed(float current, float actual, float dt) =>
        Mathf.Lerp(current, actual, 1f - Mathf.Exp(-dt / 0.06f));

    // A lightly pushed stick is slower than IdleBelow but must still walk. Blocked (real speed under half the asked one,
    // e.g. pushing into a rock) it keeps the real speed and idles.
    public static float AnimSpeed(float smoothed, float intended, float input) =>
        input > 0.1f && smoothed >= 0.5f * intended ? Mathf.Max(smoothed, HeroAnimator.IdleBelow) : smoothed;
}

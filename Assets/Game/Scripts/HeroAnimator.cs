using Game.Rules;
using UnityEngine;

// Picks the hero's sprite frame from its velocity and the camera yaw. HeroMover calls Drive.
// PlayClip (swing, roll) takes over for its duration, then the move animation comes back. Fake players use it too
// (their look's sprites; the looping sit clip).
public class HeroAnimator : MonoBehaviour
{
    [SerializeField] DirectionalSpriteSet set;
    [SerializeField] DirectionalClips clips;
    [SerializeField] SpriteRenderer body;
    [SerializeField] float idleFps = 6f, walkFps = 10f, runFps = 14f;
    [SerializeField] float runThreshold = 4f;

    // The horizontal heading changes only while the player pushes, so the hero keeps looking where it last went.
    Vector3 worldFacing = Vector3.back; // starts facing the camera at yaw 0
    float speed;
    string clipName; // null: the move animation plays
    float clipTime, clipDuration;
    WeaponStyle? clipAttackStyle;
    int clipAttackVariant;
    HeroEquipmentVisual equipmentVisual;

    void Awake()
    {
        if (GetComponent<HeroCombat>() != null)
            equipmentVisual = new HeroEquipmentVisual();
    }

    void OnDestroy() => equipmentVisual?.Dispose();

    void ShowFrame(Sprite frame) => body.sprite = equipmentVisual == null ? frame :
        equipmentVisual.Resolve(frame, Session.Inventory, clipName == "swing" ? clipAttackStyle : null, clipAttackVariant);

    public static Facing ViewFacing(Vector3 worldForward, float cameraYaw)
    {
        var v = Quaternion.Euler(0f, -cameraYaw, 0f) * worldForward;
        // epsilon: the yaw rotation leaves exact diagonals ~1e-7 apart, and a tie must still pick the side view
        if (Mathf.Abs(v.x) + 1e-3f >= Mathf.Abs(v.z)) return v.x < 0f ? Facing.Left : Facing.Right;
        return v.z > 0f ? Facing.Up : Facing.Down;
    }

    // 8 equal 45° sectors on screen. The angle from screen-up is folded to 0..180 so left and right mirror exactly;
    // the epsilon (degrees) sends a heading on a border, give or take the yaw rotation's float noise, always to the later sector.
    public static Facing ViewFacing8(Vector3 worldForward, float cameraYaw)
    {
        var v = Quaternion.Euler(0f, -cameraYaw, 0f) * worldForward;
        float a = Mathf.Atan2(Mathf.Abs(v.x), v.z) * Mathf.Rad2Deg;
        bool left = v.x < 0f;
        switch ((int)((a + 22.5f + 1e-3f) / 45f))
        {
            case 0: return Facing.Up;
            case 1: return left ? Facing.UpLeft : Facing.UpRight;
            case 2: return left ? Facing.Left : Facing.Right;
            case 3: return left ? Facing.DownLeft : Facing.DownRight;
            default: return Facing.Down;
        }
    }

    public static bool Mirrored(Facing f) => f == Facing.Left || f == Facing.DownLeft || f == Facing.UpLeft;

    // sliding along a rock face runs 0.26-0.52 u/s (measured) and should read as standing; real walking is 3
    public const float IdleBelow = 1f;

    public static int FrameIndex(float time, float fps, int count) => time <= 0f ? 0 : (int)(time * fps) % count;

    // A one-shot clip is stretched over its duration and holds its last frame.
    public static int ClipFrame(float time, float duration, int count) => Mathf.Min(count - 1, (int)(time / duration * count));

    public void PlayClip(string name, float duration, WeaponStyle? attackStyle = null, int attackVariant = 0)
    {
        clipName = name;
        clipTime = 0f;
        clipDuration = duration;
        clipAttackStyle = attackStyle;
        clipAttackVariant = attackVariant;
    }

    public static MoveAnim AnimFor(float speed, float runThreshold) =>
        speed < IdleBelow ? MoveAnim.Idle : speed < runThreshold ? MoveAnim.Walk : MoveAnim.Run;

    public SpriteRenderer Body => body;

    // Where the hero looks on the ground plane (Stage 2 attacks go this way).
    public Vector3 WorldFacing => worldFacing;

    // direction is where the player pushes (zero = no input), speed is how fast the hero really moves:
    // a push straight into a wall turns the hero but keeps it idle.
    public void Drive(Vector3 direction, float speed)
    {
        direction.y = 0f;
        this.speed = speed;
        if (direction != Vector3.zero) worldFacing = direction.normalized;
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (set == null || body == null || cam == null) return;
        var facing = ViewFacing8(worldFacing, cam.transform.eulerAngles.y);
        body.flipX = Mirrored(facing);
        if (clipName != null)
        {
            clipTime += Time.deltaTime;
            var clip = clips != null && clipTime < clipDuration ? clips.Find(clipName) : null;
            var clipFrames = clip != null ? clips.Get(clipName, facing) : null;
            if (clipFrames != null && clipFrames.Length > 0)
            {
                ShowFrame(clipFrames[EnemyAnimator.FrameOf(clip, clipFrames.Length, clipTime, clipDuration)]); // a loop (a fake player's sit) cycles at its fps
                return;
            }
            clipName = null;
        }
        var anim = AnimFor(speed, runThreshold);
        var frames = set.Get(facing, anim);
        if (frames == null || frames.Length == 0) return;
        float fps = anim == MoveAnim.Idle ? idleFps : anim == MoveAnim.Walk ? walkFps : runFps;
        ShowFrame(frames[FrameIndex(Time.time, fps, frames.Length)]);
    }
}

using Game.Rules;
using UnityEngine;

// The stone gate to floor 2 at the back of the boss area. Shut until the boss falls, then it shows open in a flash of
// light (the glow starts bright and settles) with a light shaft in front, and stays so: loaded again after the boss fell
// (Session), it is open from the start, softly lit and quiet.
public class FloorGate : MonoBehaviour
{
    public const string Upcoming = "2. Kat — yakında";
    const float FlashTime = 1.5f; // the glow's flash settling
    const float FlashPeak = 25f, Glow = 5f; // URP point-light intensity: 5 reads as a soft glow in the dim area, 25 as a flash

    public Boss boss;
    public Sprite open;
    public Light glow;       // off until it opens
    public GameObject shaft; // hidden until it opens

    float openFor = -1f;

    public bool Opened => openFor >= 0f;

    void Start()
    {
        if (Session.BossDefeated) Open(FlashTime);
    }

    void Update() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        if (Opened) openFor += dt;
        else if (boss != null && !boss.Alive)
        {
            Open(0f);
            SfxPlayer.Play(SfxId.GateOpen);
        }
        else return;
        glow.intensity = Mathf.Lerp(FlashPeak, Glow, openFor / FlashTime);
    }

    // `ago` seconds into its flash: FlashTime or more is settled.
    void Open(float ago)
    {
        openFor = ago;
        GetComponent<SpriteRenderer>().sprite = open;
        shaft.SetActive(true);
        glow.enabled = true;
        glow.intensity = Mathf.Lerp(FlashPeak, Glow, ago / FlashTime);
        if (TryGetComponent<BoxCollider>(out var doorway))
        {
            if (!TryGetComponent<Rigidbody>(out var body)) body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            doorway.isTrigger = true;
        }
    }

    void OnTriggerEnter(Collider other) => TryCross(other);
    void OnTriggerStay(Collider other) => TryCross(other);

    void TryCross(Collider other)
    {
        if (!Opened || UiLock.Held || !other.TryGetComponent<HeroCombat>(out var hero) || !hero.Alive) return;
        if (Session.BossDefeated && TravelMenu.DesertAvailable) Travel.Go(Session.Kat2, TravelMenu.Label(Session.Kat2));
        else Travel.Go(Session.Kasaba, Upcoming);
    }
}

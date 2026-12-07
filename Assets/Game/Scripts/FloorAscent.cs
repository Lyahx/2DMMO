using Game.Rules;
using UnityEngine;

[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public sealed class FloorAscent : MonoBehaviour
{
    public string destination;
    public Light beacon;
    public GameObject barrier;

    BoxCollider entrance;
    bool available;

    public bool Opened { get; private set; }

    void Awake()
    {
        entrance = GetComponent<BoxCollider>();
        available = TravelMenu.SceneAvailable(destination);
    }

    void Start() => Apply(Session.CanVisit(destination) && available);

    void Update()
    {
        bool unlocked = Session.CanVisit(destination) && available;
        if (unlocked == Opened) return;
        Apply(unlocked);
        if (unlocked) SfxPlayer.Play(SfxId.GateOpen);
    }

    void Apply(bool unlocked)
    {
        Opened = unlocked;
        entrance.isTrigger = unlocked;
        if (beacon != null) beacon.enabled = unlocked;
        if (barrier != null) barrier.SetActive(!unlocked);
    }

    void OnTriggerEnter(Collider other) => Cross(other);
    void OnTriggerStay(Collider other) => Cross(other);

    void Cross(Collider other)
    {
        if (!Opened || UiLock.Held || !other.TryGetComponent<HeroCombat>(out var hero) || !hero.Alive) return;
        Travel.Go(destination, TravelMenu.Label(destination));
    }
}

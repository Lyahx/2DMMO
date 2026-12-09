using Game.Rules;
using UnityEngine;
using UnityEngine.AI;

// Gold or one item on the floor, from a kill, the boss or the chest. It hops out of where it fell along a short arc (kept on
// the NavMesh, so never into a wall), then lies there, gold glinting, an item bobbing. Once landed, the living hero picks it
// up by walking within PickupReach: gold always (Session.AddGold), an item only if Session.Inventory takes it. A full bag
// leaves the item there and the HUD says "Envanter dolu" once, until the hero steps away and comes back. Ordinary drops
// expire after PickupLife. One-time floor swords stay on the ground and return on scene load until collected. Scaled time.
// Sprites come from the hero's HitFx (FxSprites); with none (a test hero) it is invisible but works the same.
public class Pickup : MonoBehaviour
{
    const float HopHeight = 0.5f, BobHeight = 0.04f, BobPerSecond = 0.8f, GlintFps = 6f, BlinkFps = 8f;
    const float ShadowScale = 0.5f, ShadowLift = 0.02f;
    const int CoinMax = 9; // 1-9 gold lies as one coin, more as a pile

    /// <summary>Rolls the loot and the hop. Tests swap in fixed dice.</summary>
    public static System.Random Dice = new System.Random();
    public static System.Random EquipmentDice = new System.Random();

    HeroCombat hero;
    Sprite[] glint; // gold only
    Vector3 from, to;
    bool warned;
    FloorReward? oneTime;

    public int Gold { get; private set; }
    public ItemId? Item => Instance?.Id;
    public ItemInstance? Instance { get; private set; }
    public SpriteRenderer Body { get; private set; }
    public float Age { get; private set; }

    /// <summary>What a kill, the boss or the chest gives: XP straight to the hero, the gold and the item hop out of at.</summary>
    public static void Reward(Drop drop, Vector3 at, HeroCombat hero, Foe? foe = null, FloorReward? oneTime = null)
    {
        ItemInstance? reward = null;
        if (drop.Item is ItemId item)
        {
            var instance = Items.Get(item).Kind == ItemKind.Loot ? ItemInstance.Standard(item) :
                Loot.RollEquipment(item, foe, EquipmentDice);
            if (oneTime is not FloorReward source || Session.RememberReward(source, instance)) reward = instance;
        }
        if (drop.Xp > 0) HeroCombat.GainXp(drop.Xp);
        if (drop.Gold > 0) Spawn(at, drop.Gold, null, hero);
        if (reward is ItemInstance rolled) SpawnInstance(at, 0, rolled, hero).oneTime = oneTime;
        if (foe is Foe defeated && Loot.RollEquipment(defeated, EquipmentDice) is ItemInstance gear)
            SpawnInstance(at, 0, gear, hero);
        if (foe is Foe slain && slain != Foe.Boss && Loot.RollRareMaterial(slain, EquipmentDice) is ItemId material)
            Spawn(at, 0, material, hero); // after the gear: the seeded rolls above keep their sequence
        if (foe is Foe elite && Crafting.RollMasterRecipes(elite, EquipmentDice) is { Count: > 0 } recipes) // last draws, for the same reason
        {
            var hud = FindAnyObjectByType<Hud>();
            foreach (var recipe in recipes)
            {
                Session.Crafts.Teach(recipe); // learnt on the spot, never an item
                if (hud != null) hud.Reward("Usta tarifi: " + Recipes.Get(recipe).Name);
            }
            SaveGame.Save();
        }
    }

    /// <summary>
    /// A floor boss's heart goes straight into the bag (it must not be lost on the floor); the returned
    /// text ("  Çöl yüreği") is for the boss's HUD reward line. A full bag leaves the heart on the floor and returns "".
    /// </summary>
    public static string Heart(ItemId heart, Vector3 at, HeroCombat hero)
    {
        if (!Session.Inventory.TryAdd(heart))
        {
            Spawn(at, 0, heart, hero);
            return "";
        }
        return "  " + Items.Get(heart).Name;
    }

    public static void RestoreReward(FloorReward source, Vector3 at, HeroCombat hero)
    {
        if (Session.PendingReward(source) is ItemInstance reward)
            SpawnInstance(at, 0, reward, hero).oneTime = source;
    }

    /// <summary>Gold (item null) or one item, hopping out of at in a random direction.</summary>
    public static Pickup Spawn(Vector3 at, int gold, ItemId? item, HeroCombat hero) =>
        SpawnInstance(at, gold, item is ItemId id ? ItemInstance.Standard(id) : null, hero);

    public static Pickup SpawnInstance(Vector3 at, int gold, ItemInstance? item, HeroCombat hero)
    {
        var go = new GameObject(item?.Id.ToString() ?? "Gold");
        go.transform.position = at;
        var p = go.AddComponent<Pickup>();
        p.hero = hero;
        p.Gold = gold;
        p.Instance = item;
        p.from = at;
        float turn = (float)Dice.NextDouble() * 360f, reach = Mathf.Lerp(Tuning.PickupHopMin, Tuning.PickupHopMax, (float)Dice.NextDouble());
        p.to = Land(at, Quaternion.Euler(0f, turn, 0f) * Vector3.forward * reach);

        var sprites = hero != null && hero.TryGetComponent(out HitFx fx) ? fx.Sprites : null;
        var body = new GameObject("Body");
        body.transform.SetParent(go.transform, false);
        body.AddComponent<Billboard>();
        p.Body = body.AddComponent<SpriteRenderer>();
        p.Body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (sprites == null) return p;
        p.glint = item != null ? null : gold <= CoinMax ? sprites.coin : sprites.pile;
        p.Body.sprite = item is ItemInstance instance ? EquipmentArt.Icon(instance, sprites) : p.glint[0];

        // the contact shadow, as the scene builders lay it (DioramaSceneBuilder.AddContactShadow)
        var shadow = new GameObject("Shadow");
        shadow.transform.SetParent(go.transform, false);
        shadow.transform.localPosition = new Vector3(0f, ShadowLift, -sprites.shadow.bounds.size.y * ShadowScale / 2f);
        shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        shadow.transform.localScale = Vector3.one * ShadowScale;
        var blob = shadow.AddComponent<SpriteRenderer>();
        blob.sprite = sprites.shadow;
        blob.color = new Color(1f, 1f, 1f, 0.45f);
        blob.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return p;
    }

    // Where the hop ends: at + offset, or where the NavMesh stops first (a wall, a tree), on the NavMesh's floor (a body can
    // die up on another one). No NavMesh: straight out, at the height it fell from.
    static Vector3 Land(Vector3 at, Vector3 offset)
    {
        var to = at + offset;
        if (!NavMesh.SamplePosition(at, out var start, 1f, NavMesh.AllAreas)) return to;
        if (NavMesh.Raycast(start.position, to, out var edge, NavMesh.AllAreas)) to = edge.position;
        to.y = start.position.y;
        return to;
    }

    void Update() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        Age += dt;
        if (!oneTime.HasValue && Age >= Tuning.PickupLife)
        {
            Remove();
            return;
        }
        float hop = Mathf.Clamp01(Age / Tuning.PickupHopTime);
        transform.position = Vector3.Lerp(from, to, hop);
        float lift = hop < 1f ? 4f * HopHeight * hop * (1f - hop) : glint != null ? 0f : BobHeight * (1f - Mathf.Cos(Age * BobPerSecond * 2f * Mathf.PI));
        Body.transform.localPosition = Vector3.up * lift;
        if (glint != null)
        {
            int f = (int)(Age * GlintFps) % (glint.Length * 2); // a run of glints, then as long without
            Body.sprite = glint[f < glint.Length ? f : 0];
        }
        Body.enabled = oneTime.HasValue || Age < Tuning.PickupLife - Tuning.PickupBlink || (int)(Age * BlinkFps) % 2 == 0;
        if (hop >= 1f) TryCollect();
    }

    void TryCollect()
    {
        var offset = hero != null ? hero.transform.position - transform.position : Vector3.positiveInfinity;
        offset.y = 0f;
        if (hero == null || !hero.Alive || offset.magnitude > Tuning.PickupReach)
        {
            warned = false; // stepped away: warn again on the way back
            return;
        }
        if (oneTime is FloorReward source && !Session.PendingReward(source).HasValue)
        {
            Remove();
            return;
        }
        if (Instance is ItemInstance item &&
            !(oneTime is FloorReward floorReward ? Session.TryCollectReward(floorReward, item) : Session.Inventory.TryAdd(item)))
        {
            if (warned) return;
            warned = true;
            var hud = FindAnyObjectByType<Hud>();
            if (hud != null) hud.Warn("Envanter dolu");
            return;
        }
        if (Item == null) Session.AddGold(Gold);
        SfxPlayer.Play(Item == null ? SfxId.GoldPickup : SfxId.ItemPickup);
        if (hero.TryGetComponent(out HitFx fx) && fx.Sprites != null) fx.Pickup(Body.bounds.center);
        Remove();
        if (oneTime.HasValue) SaveGame.Save();
    }

    void Remove()
    {
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject); // EditMode tests
    }
}

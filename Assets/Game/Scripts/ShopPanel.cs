using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Bora's shop on the HUD, opened from his dialog's "Dükkân": the stock on the left (icon, name, price; a click buys), the bag on
// the right (ItemGrid, as in the inventory: a click sells one, Shift+click the whole stack, the tooltip shows the price) with the
// gold under it. A refused buy or sell changes nothing (Shop) and warns over the hotbar. Esc closes it, it holds the hero
// (UiLock), a hit closes it. It reads Session every frame it is open.
public class ShopPanel : MonoBehaviour
{
    const string PotionName = "İksir"; // the potion is no ItemDef (Shop.Stock's null item)

    [SerializeField] InputActionReference close;
    [SerializeField] FxSprites sprites; // items: the icons by ItemId

    VisualElement panel;
    ItemGrid grid;
    Label gold;

    public bool IsOpen { get; private set; }

    void OnEnable()
    {
        if (close != null) close.action.Enable();
    }

    void Start() => Attach(GetComponent<UIDocument>().rootVisualElement); // after every OnEnable: the UIDocument's tree is built

    void OnDisable()
    {
        if (close != null) close.action.Disable();
        Close();
    }

    public void Attach(VisualElement root)
    {
        panel = root.Q("shop");
        gold = root.Q<Label>("shopGold");
        grid = new ItemGrid(panel, root.Q("shopSlots"), root.Q("shopTip"), sprites, "shopSlot", (slot, all) => ClickSlot(slot, all));
        var stock = root.Q("shopStock");
        stock.Clear();
        for (int i = 0; i < Shop.Stock.Count; i++)
        {
            int index = i;
            var entry = Shop.Stock[i];
            ItemInstance? item = entry.Item is ItemId id ? ItemInstance.Standard(id) : null;
            var row = new VisualElement();
            row.AddToClassList("shop-row");
            var frame = Child(row, "inv-slot");
            var icon = Child(frame, "inv-icon");
            if (item != null) grid.Show(frame, item);
            else icon.AddToClassList("shop-potion");
            var name = Child(row, "shop-name", item is ItemInstance gear ? Items.Get(gear.Id).Name : PotionName);
            if (item is ItemInstance equipped && Items.Get(equipped.Id).Slot.HasValue)
                name.style.color = EquipmentArt.RarityColor(equipped.Rarity);
            Child(row, "shop-price", entry.Price.ToString());
            Child(row, "inv-gold");
            grid.Bind(row, () => item, _ => Buy(index));
            stock.Add(row);
        }
        panel.style.display = DisplayStyle.None;
    }

    static VisualElement Child(VisualElement parent, string className, string text = null)
    {
        var child = text != null ? new Label(text) : new VisualElement();
        child.pickingMode = PickingMode.Ignore;
        child.AddToClassList(className);
        parent.Add(child);
        return child;
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        panel.style.display = DisplayStyle.Flex;
        UiLock.Take(this, Close);
        Refresh();
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (panel != null)
        {
            grid.Hover(null);
            panel.style.display = DisplayStyle.None;
        }
        UiLock.Release(this);
    }

    /// <summary>Buys Shop.Stock[index]: a coin's clink, or a warning and nothing changes.</summary>
    public ShopResult Buy(int index) => Report(Shop.Buy(Shop.Stock[index]), SfxId.GoldPickup);

    /// <summary>Sells one from this bag slot, or the whole stack (Shift).</summary>
    public ShopResult ClickSlot(int slot, bool all = false) => Report(Shop.Sell(slot, all ? int.MaxValue : 1), SfxId.Sell);

    public void Hover(VisualElement slot) => grid.Hover(slot);

    ShopResult Report(ShopResult result, SfxId done)
    {
        if (result == ShopResult.Ok)
        {
            SfxPlayer.Play(done);
            SaveGame.Save();
        }
        else if (Warning(result) is string text) GetComponent<Hud>().Warn(text);
        Refresh();
        return result;
    }

    static string Warning(ShopResult result) => result switch
    {
        ShopResult.NotEnoughGold => "Altın yetmiyor",
        ShopResult.InventoryFull => "Envanter dolu",
        ShopResult.CannotSell => "Bu satılmaz",
        _ => null, // an empty slot: nothing to say
    };

    void Update()
    {
        if (IsOpen && close != null && close.action.WasPressedThisFrame()) Close();
        if (IsOpen) Refresh();
    }

    void Refresh()
    {
        gold.text = Session.Gold.ToString();
        grid.Refresh();
    }
}

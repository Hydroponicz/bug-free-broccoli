using System;
using System.Linq;
using Godot;

namespace GravedustGulch;

/// <summary>Doc Pettigrew's shop screen. Keys: 1-4 buy, R reroll, E / Esc leave.</summary>
public partial class ShopMenu : Control
{
    public event Action CloseRequested;

    private Trader _trader;
    private ShopContext _ctx;
    private Label _money, _message;
    private VBoxContainer _items;
    private HBoxContainer _weaponChoice;
    private Label _weaponPrompt;
    private Button _reroll;
    private ShopItem _pendingWeaponItem;

    private static readonly string[] Greetings =
    {
        "\"Step right up, friend! Cures what ails ya... mostly.\"",
        "\"Don't mind the bars. Purely decorative. Mostly.\"",
        "\"Finest tonics this side of the grave, partner!\"",
        "\"Satisfaction guaranteed or your money... well. No refunds.\"",
    };

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var dim = new ColorRect { Color = new Color(0.05f, 0.02f, 0.02f, 0.6f) };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        var panel = new PanelContainer();
        center.AddChild(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        panel.AddChild(v);

        v.AddChild(UiTheme.Label(TraderStock.ShopName.ToUpperInvariant(), 34, UiTheme.GoldText));
        v.AddChild(UiTheme.Label(Greetings[GD.RandRange(0, Greetings.Length - 1)], 17, new Color(0.85f, 0.78f, 0.65f)));
        _money = UiTheme.Label("", 26, new Color(0.85f, 0.9f, 1f));
        v.AddChild(_money);

        _items = new VBoxContainer();
        _items.AddThemeConstantOverride("separation", 8);
        v.AddChild(_items);

        _weaponPrompt = UiTheme.Label("Which weapon gets the tonic?", 18, UiTheme.GoldText);
        v.AddChild(_weaponPrompt);
        _weaponChoice = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _weaponChoice.AddThemeConstantOverride("separation", 8);
        v.AddChild(_weaponChoice);

        _message = UiTheme.Label("", 18, new Color(0.7f, 1f, 0.7f));
        _message.CustomMinimumSize = new Vector2(600, 0);
        _message.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        v.AddChild(_message);

        var bottom = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        bottom.AddThemeConstantOverride("separation", 12);
        v.AddChild(bottom);
        _reroll = new Button { CustomMinimumSize = new Vector2(250, 48) };
        _reroll.Pressed += Reroll;
        bottom.AddChild(_reroll);
        var leave = new Button { Text = "Leave  (E / Esc)", CustomMinimumSize = new Vector2(250, 48) };
        leave.Pressed += () => CloseRequested?.Invoke();
        bottom.AddChild(leave);
    }

    public void Open(Trader trader, ShopContext ctx)
    {
        _trader = trader;
        _ctx = ctx;
        _pendingWeaponItem = null;
        _message.Text = "";
        Refresh();
        var first = _items.GetChildren().OfType<Button>().FirstOrDefault(b => !b.Disabled);
        (first ?? _reroll).CallDeferred(Control.MethodName.GrabFocus);
    }

    private void Refresh()
    {
        _money.Text = $"Your purse:  ${_ctx.Player.Money}";
        foreach (var c in _items.GetChildren()) { _items.RemoveChild(c); c.QueueFree(); }

        for (int i = 0; i < _trader.Stock.Count; i++)
        {
            var item = _trader.Stock[i];
            bool afford = _ctx.Player.Money >= item.Price;
            var ware = TraderStock.Find(item.Id);
            int before = _trader.Ledger?.BoughtThisRun(item.Id) ?? 0;
            string status = item.Sold ? "SOLD" : $"${item.Price}" + (before > 0 ? $"  (bought {before}x - Doc's raised the price)" : "");
            string limit = ware != null && ware.MaxPerVisit == 1 ? "  [one per visit]" : "";
            var b = new Button
            {
                Text = $"{i + 1}.  {item.Name}   -   {status}\n{item.Description}{limit}",
                CustomMinimumSize = new Vector2(600, 72),
                Alignment = HorizontalAlignment.Left,
                Disabled = item.Sold || !afford,
            };
            if (!item.Sold && !afford) b.TooltipText = "Not enough money";
            var it = item;
            b.Pressed += () => Buy(it);
            _items.AddChild(b);
        }

        int rerollsLeft = TraderStock.MaxRerolls - _trader.Rerolls;
        int rerollPrice = TraderStock.RerollPrice(_trader.Rerolls);
        _reroll.Text = rerollsLeft > 0 ? $"Reroll stock  (R)  -  ${rerollPrice}   ({rerollsLeft} left)" : "No more rerolls this visit";
        _reroll.Disabled = rerollsLeft <= 0 || _ctx.Player.Money < rerollPrice;

        bool choosing = _pendingWeaponItem != null;
        _weaponPrompt.Visible = choosing;
        _weaponChoice.Visible = choosing;
        foreach (var c in _weaponChoice.GetChildren()) { _weaponChoice.RemoveChild(c); c.QueueFree(); }
        if (choosing)
        {
            foreach (var w in _ctx.Player.Weapons.Where(w => !w.IsMaxed))
            {
                var weapon = w;
                var wb = new Button { Text = $"{w.DisplayName}  Lv {w.Level} > {w.Level + 1}", CustomMinimumSize = new Vector2(190, 44) };
                wb.Pressed += () => Buy(_pendingWeaponItem, weapon);
                _weaponChoice.AddChild(wb);
            }
            var cancel = new Button { Text = "Never mind", CustomMinimumSize = new Vector2(140, 44) };
            cancel.Pressed += () => { _pendingWeaponItem = null; Refresh(); };
            _weaponChoice.AddChild(cancel);
        }
    }

    private void Buy(ShopItem item, Weapon weapon = null)
    {
        if (item == null || item.Sold) return;
        if (_ctx.Player.Money < item.Price)
        {
            Say("\"No coin, no cure, friend.\"", false);
            return;
        }
        if (item.NeedsWeaponChoice && weapon == null)
        {
            _pendingWeaponItem = item;
            Refresh();
            _weaponChoice.GetChildren().OfType<Button>().FirstOrDefault()?.CallDeferred(Control.MethodName.GrabFocus);
            return;
        }
        var ware = TraderStock.Find(item.Id);
        if (ware != null && !TraderStock.CanStillBuy(ware, _trader.Ledger))
        {
            Say("\"One to a customer, partner.\"", false);
            return;
        }
        _ctx.Player.Spend(item.Price);
        item.Sold = true;
        TraderStock.RecordPurchase(_trader, item);
        Sfx.Ui("cash_register");
        _pendingWeaponItem = null;
        Say(item.Apply(_ctx, weapon), true);
        Refresh();
    }

    private void Reroll()
    {
        if (_trader.Rerolls >= TraderStock.MaxRerolls) { Say("\"That's all I got, friend. Take it or leave it.\"", false); return; }
        int price = TraderStock.RerollPrice(_trader.Rerolls);
        if (!_ctx.Player.Spend(price)) { Say("\"Rerolls ain't free, partner.\"", false); return; }
        _trader.Rerolls++;
        _trader.Stock = TraderStock.Roll(_trader.Visit, _ctx.Player, _ctx.Rng, _trader.Ledger);
        _pendingWeaponItem = null;
        Say("Doc rummages around in the back... \"How about these?\"", true);
        Refresh();
    }

    private void Say(string text, bool good)
    {
        _message.Text = text;
        _message.AddThemeColorOverride("font_color", good ? new Color(0.7f, 1f, 0.7f) : new Color(1f, 0.55f, 0.45f));
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Visible || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        int idx = key.PhysicalKeycode switch { Key.Key1 => 0, Key.Key2 => 1, Key.Key3 => 2, Key.Key4 => 3, _ => -1 };
        if (idx >= 0 && idx < _trader.Stock.Count)
        {
            Buy(_trader.Stock[idx]);
            GetViewport().SetInputAsHandled();
        }
        else if (key.PhysicalKeycode == Key.R)
        {
            Reroll();
            GetViewport().SetInputAsHandled();
        }
    }
}

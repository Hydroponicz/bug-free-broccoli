using Godot;

namespace GravedustGulch;

/// <summary>Weathered-wood western theme for all menus, built in code.</summary>
public static class UiTheme
{
    public static readonly Color Parchment = new(0.95f, 0.86f, 0.66f);
    public static readonly Color Blood = new(0.75f, 0.12f, 0.08f);
    public static readonly Color GoldText = new(1f, 0.8f, 0.35f);
    public static readonly Color PanelBg = new(0.17f, 0.10f, 0.06f, 0.95f);
    public static readonly Color Border = new(0.55f, 0.38f, 0.2f);

    public static Theme Build()
    {
        var theme = new Theme { DefaultFontSize = 20 };

        theme.SetStylebox("panel", "PanelContainer", Box(PanelBg, Border, 3, 8, 18));

        theme.SetStylebox("normal", "Button", Box(new Color(0.32f, 0.20f, 0.11f), Border, 2, 6, 12));
        theme.SetStylebox("hover", "Button", Box(new Color(0.45f, 0.29f, 0.15f), GoldText, 2, 6, 12));
        theme.SetStylebox("pressed", "Button", Box(new Color(0.25f, 0.15f, 0.08f), GoldText, 2, 6, 12));
        theme.SetStylebox("focus", "Button", Box(new Color(0, 0, 0, 0), GoldText, 3, 6, 12));
        theme.SetColor("font_color", "Button", Parchment);
        theme.SetColor("font_hover_color", "Button", GoldText);
        theme.SetColor("font_focus_color", "Button", GoldText);
        theme.SetColor("font_pressed_color", "Button", GoldText);
        theme.SetFontSize("font_size", "Button", 22);

        theme.SetColor("font_color", "Label", Parchment);
        theme.SetColor("font_outline_color", "Label", new Color(0, 0, 0));
        theme.SetConstant("outline_size", "Label", 6);
        return theme;
    }

    public static StyleBoxFlat Box(Color bg, Color border, int borderWidth, int corner, float margin)
    {
        var sb = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        sb.SetBorderWidthAll(borderWidth);
        sb.SetCornerRadiusAll(corner);
        sb.SetContentMarginAll(margin);
        return sb;
    }

    public static Label Label(string text, int size, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Center)
    {
        var l = new Label { Text = text, HorizontalAlignment = align };
        l.AddThemeFontSizeOverride("font_size", size);
        if (color.HasValue) l.AddThemeColorOverride("font_color", color.Value);
        return l;
    }

    public static ProgressBar Bar(Color fill, Color bg, float height)
    {
        var bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, height), MinValue = 0, MaxValue = 1 };
        bar.AddThemeStyleboxOverride("fill", Box(fill, fill.Lightened(0.2f), 0, 3, 0));
        bar.AddThemeStyleboxOverride("background", Box(bg, new Color(0, 0, 0), 2, 3, 0));
        return bar;
    }
}

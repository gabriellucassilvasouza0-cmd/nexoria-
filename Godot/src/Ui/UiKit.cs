using System;
using Godot;
using Nexoria.Core;

namespace Nexoria.GodotApp.Ui
{
    /// <summary>Tokens visuais (os mesmos do UiTheme da Unity, escalados para a tela-base 1600×900).</summary>
    public static class UiTheme
    {
        public static readonly Color Scrim = new Color(0.03f, 0.04f, 0.06f, 0.78f);
        public static readonly Color Surface = new Color(0.082f, 0.102f, 0.133f, 0.98f);
        public static readonly Color SurfaceRaised = new Color(0.11f, 0.137f, 0.18f, 1f);
        public static readonly Color SurfaceHover = new Color(0.15f, 0.185f, 0.24f, 1f);
        public static readonly Color Border = new Color(0.165f, 0.204f, 0.259f, 1f);
        public static readonly Color TextPrimary = new Color(0.91f, 0.925f, 0.95f, 1f);
        public static readonly Color TextSecondary = new Color(0.6f, 0.65f, 0.714f, 1f);
        public static readonly Color Accent = new Color(0.788f, 0.643f, 0.361f, 1f);
        public static readonly Color AccentPressed = new Color(0.62f, 0.5f, 0.27f, 1f);
        public static readonly Color Success = new Color(0.435f, 0.749f, 0.557f, 1f);
        public static readonly Color Danger = new Color(0.816f, 0.376f, 0.369f, 1f);
        public static readonly Color OnAccent = new Color(0.09f, 0.07f, 0.03f, 1f);

        public const int TitleSize = 34, HeadingSize = 26, BodySize = 20, SmallSize = 17;
        public const int Space1 = 8, Space2 = 14, Space3 = 20, Space4 = 28;
        public const int Radius = 10;
        public const float ButtonHeight = 54f;

        public static Color Rarity(ItemRarity r)
        {
            switch (r)
            {
                case ItemRarity.Uncommon: return new Color(0.435f, 0.749f, 0.557f);
                case ItemRarity.Rare: return new Color(0.357f, 0.608f, 0.878f);
                case ItemRarity.Epic: return new Color(0.659f, 0.475f, 0.902f);
                case ItemRarity.Legendary: return new Color(0.91f, 0.639f, 0.239f);
                case ItemRarity.Mythic: return new Color(0.898f, 0.337f, 0.435f);
            }
            return new Color(0.722f, 0.753f, 0.8f);
        }

        public static Color RaceRarity(RaceRarity r)
        {
            switch (r)
            {
                case Core.RaceRarity.Rare: return Rarity(ItemRarity.Rare);
                case Core.RaceRarity.Epic: return Rarity(ItemRarity.Epic);
                case Core.RaceRarity.Legendary: return Rarity(ItemRarity.Legendary);
            }
            return Rarity(ItemRarity.Common);
        }

        static StyleBoxFlat Box(Color bg, Color border, int borderWidth, int pad)
        {
            StyleBoxFlat s = new StyleBoxFlat();
            s.BgColor = bg;
            s.BorderColor = border;
            s.SetBorderWidthAll(borderWidth);
            s.SetCornerRadiusAll(Radius);
            s.SetContentMarginAll(pad);
            s.AntiAliasing = true;
            return s;
        }

        public static StyleBoxFlat PanelBox(Color bg, int pad = Space3) { return Box(bg, Border, 1, pad); }

        /// <summary>Tema global: botão com todos os estados, painéis, rolagem e textos.</summary>
        public static Theme Build()
        {
            Theme t = new Theme();
            t.DefaultFontSize = BodySize;

            t.SetStylebox("normal", "Button", Box(SurfaceRaised, Border, 1, Space2));
            t.SetStylebox("hover", "Button", Box(SurfaceHover, Border, 1, Space2));
            t.SetStylebox("pressed", "Button", Box(AccentPressed, Accent, 1, Space2));
            t.SetStylebox("disabled", "Button", Box(new Color(SurfaceRaised, 0.5f), new Color(Border, 0.5f), 1, Space2));
            t.SetStylebox("focus", "Button", Box(new Color(0, 0, 0, 0), Accent, 2, Space2));
            t.SetColor("font_color", "Button", TextPrimary);
            t.SetColor("font_hover_color", "Button", TextPrimary);
            t.SetColor("font_pressed_color", "Button", TextPrimary);
            t.SetColor("font_focus_color", "Button", TextPrimary);
            t.SetColor("font_disabled_color", "Button", new Color(TextSecondary, 0.6f));

            t.SetStylebox("normal", "OptionButton", Box(SurfaceRaised, Border, 1, Space2));
            t.SetStylebox("hover", "OptionButton", Box(SurfaceHover, Border, 1, Space2));
            t.SetStylebox("pressed", "OptionButton", Box(SurfaceHover, Accent, 1, Space2));
            t.SetStylebox("focus", "OptionButton", Box(new Color(0, 0, 0, 0), Accent, 2, Space2));
            t.SetStylebox("panel", "PopupMenu", Box(Surface, Border, 1, Space1));

            t.SetStylebox("panel", "PanelContainer", Box(SurfaceRaised, Border, 1, Space3));
            t.SetColor("font_color", "Label", TextPrimary);
            t.SetColor("default_color", "RichTextLabel", TextPrimary);
            t.SetConstant("separation", "VBoxContainer", Space1);
            t.SetConstant("separation", "HBoxContainer", Space1);
            t.SetConstant("h_separation", "GridContainer", Space1);
            t.SetConstant("v_separation", "GridContainer", Space1);
            return t;
        }
    }

    public enum ButtonKind { Primary, Secondary, Danger }

    /// <summary>Atalhos para montar telas por código.</summary>
    public static class Ui
    {
        public static string Hex(Color c) { return "#" + c.ToHtml(false); }
        public static string Colored(string text, Color c) { return "[color=" + Hex(c) + "]" + Escape(text) + "[/color]"; }
        public static string Bold(string text) { return "[b]" + Escape(text) + "[/b]"; }
        /// <summary>Texto vindo das traduções não pode virar comando BBCode.</summary>
        public static string Escape(string text) { return text == null ? "" : text.Replace("[", "[lb]"); }
        public static string Percent(float fraction) { return Mathf.RoundToInt(fraction * 1000f) / 10f + "%"; }

        public static T Add<T>(Node parent, T child) where T : Node { parent.AddChild(child); return child; }

        public static VBoxContainer VBox(Node parent, int separation = UiTheme.Space1)
        {
            VBoxContainer v = Add(parent, new VBoxContainer());
            v.AddThemeConstantOverride("separation", separation);
            return v;
        }

        public static HBoxContainer HBox(Node parent, int separation = UiTheme.Space1)
        {
            HBoxContainer h = Add(parent, new HBoxContainer());
            h.AddThemeConstantOverride("separation", separation);
            return h;
        }

        public static PanelContainer Card(Node parent, Color bg, int pad = UiTheme.Space3)
        {
            PanelContainer p = Add(parent, new PanelContainer());
            p.AddThemeStyleboxOverride("panel", UiTheme.PanelBox(bg, pad));
            return p;
        }

        public static Label Label(Node parent, string text, int size, Color color, HorizontalAlignment align = HorizontalAlignment.Left)
        {
            Label l = Add(parent, new Label());
            l.Text = text;
            l.HorizontalAlignment = align;
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            l.AddThemeFontSizeOverride("font_size", size);
            l.AddThemeColorOverride("font_color", color);
            return l;
        }

        /// <summary>Texto com cor/negrito em partes ([color], [b]). Cresce com o conteúdo.</summary>
        public static RichTextLabel Rich(Node parent, string bbcode, int size)
        {
            RichTextLabel r = Add(parent, new RichTextLabel());
            r.BbcodeEnabled = true;
            r.FitContent = true;
            r.ScrollActive = false;
            r.AddThemeFontSizeOverride("normal_font_size", size);
            r.AddThemeFontSizeOverride("bold_font_size", size);
            r.Text = bbcode;
            r.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            return r;
        }

        public static Button Button(Node parent, string text, ButtonKind kind, Action onClick)
        {
            Button b = Add(parent, new Button());
            b.Text = text;
            b.CustomMinimumSize = new Vector2(0f, UiTheme.ButtonHeight);
            b.FocusMode = Control.FocusModeEnum.All;
            if (kind == ButtonKind.Primary)
            {
                b.AddThemeStyleboxOverride("normal", Solid(UiTheme.Accent));
                b.AddThemeStyleboxOverride("hover", Solid(UiTheme.Accent.Lightened(0.08f)));
                b.AddThemeStyleboxOverride("pressed", Solid(UiTheme.AccentPressed));
                b.AddThemeColorOverride("font_color", UiTheme.OnAccent);
                b.AddThemeColorOverride("font_hover_color", UiTheme.OnAccent);
                b.AddThemeColorOverride("font_pressed_color", UiTheme.OnAccent);
                b.AddThemeColorOverride("font_focus_color", UiTheme.OnAccent);
            }
            else if (kind == ButtonKind.Danger)
            {
                b.AddThemeColorOverride("font_color", UiTheme.Danger);
                b.AddThemeColorOverride("font_hover_color", UiTheme.Danger.Lightened(0.15f));
            }
            if (onClick != null) b.Pressed += onClick;
            return b;
        }

        static StyleBoxFlat Solid(Color c)
        {
            StyleBoxFlat s = new StyleBoxFlat();
            s.BgColor = c;
            s.SetCornerRadiusAll(UiTheme.Radius);
            s.SetContentMarginAll(UiTheme.Space2);
            return s;
        }

        public static void FullRect(Control c) { c.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); }

        public static ScrollContainer Scroll(Node parent)
        {
            ScrollContainer s = Add(parent, new ScrollContainer());
            s.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
            s.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            s.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            return s;
        }

        public static void Clear(Node n) { foreach (Node c in n.GetChildren()) { n.RemoveChild(c); c.QueueFree(); } }
    }

    /// <summary>Botão que pede um segundo toque para confirmar ações caras ou irreversíveis.</summary>
    public sealed class ConfirmButton
    {
        public readonly Button Button;
        readonly string _label;
        readonly Action _action;
        ulong _armedUntil;

        public ConfirmButton(Node parent, string label, ButtonKind kind, Action action)
        {
            _label = label;
            _action = action;
            Button = Ui.Button(parent, label, kind, OnClick);
        }

        void OnClick()
        {
            ulong now = Time.GetTicksMsec();
            if (now <= _armedUntil)
            {
                _armedUntil = 0;
                Button.Text = _label;
                _action();
                return;
            }
            _armedUntil = now + 3000;
            Button.Text = Loc.T("ui.confirm");
        }

        public void Reset() { _armedUntil = 0; Button.Text = _label; }
    }
}

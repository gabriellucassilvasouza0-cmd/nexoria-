using System;
using Nexoria.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Nexoria.UI
{
    /// <summary>
    /// Tokens visuais dos menus (uma fonte única de cores, tamanhos e espaçamentos).
    /// Resolução de referência 1920×1080; o CanvasScaler adapta para celular e PC.
    /// </summary>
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

        public const int TitleSize = 40;
        public const int HeadingSize = 30;
        public const int BodySize = 24;
        public const int SmallSize = 20;

        public const float Space1 = 8f, Space2 = 16f, Space3 = 24f, Space4 = 32f;
        /// <summary>Altura mínima de botão: alvo de toque confortável no celular.</summary>
        public const float ButtonHeight = 64f;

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
                case Nexoria.Core.RaceRarity.Rare: return Rarity(ItemRarity.Rare);
                case Nexoria.Core.RaceRarity.Epic: return Rarity(ItemRarity.Epic);
                case Nexoria.Core.RaceRarity.Legendary: return Rarity(ItemRarity.Legendary);
            }
            return Rarity(ItemRarity.Common);
        }

        static Font _font;
        /// <summary>Fonte embutida da Unity para texto legado. Se faltar, usa uma fonte do sistema.</summary>
        public static Font Font
        {
            get
            {
                if (_font != null) return _font;
                try { _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (Exception) { _font = null; }
                if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", BodySize);
                return _font;
            }
        }

        public static string Hex(Color c) { return ColorUtility.ToHtmlStringRGB(c); }
    }

    public enum ButtonKind { Primary, Secondary, Danger }

    /// <summary>Fábrica de elementos uGUI criados por código (sem prefabs).</summary>
    public static class Ui
    {
        public static RectTransform Rect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(RectTransform rt, float left, float top, float right, float bottom)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Posiciona por âncora/pivô no mesmo ponto (ex.: (0,1) = canto superior esquerdo).</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Panel(Transform parent, string name, Color color)
        {
            RectTransform rt = Rect(name, parent);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor align)
        {
            RectTransform rt = Rect("Text", parent);
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = UiTheme.Font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        public static Button Button(Transform parent, string label, ButtonKind kind, Action onClick)
        {
            RectTransform rt = Rect("Button", parent);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = Color.white;   // a cor vem do ColorBlock (estados normal/hover/pressionado/desativado)
            Button b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;

            Color normal = kind == ButtonKind.Primary ? UiTheme.Accent : kind == ButtonKind.Danger ? UiTheme.Danger : UiTheme.SurfaceRaised;
            Color hover = kind == ButtonKind.Secondary ? UiTheme.SurfaceHover : Color.Lerp(normal, Color.white, 0.15f);
            Color pressed = kind == ButtonKind.Primary ? UiTheme.AccentPressed : Color.Lerp(normal, Color.black, 0.25f);

            ColorBlock cb = ColorBlock.defaultColorBlock;
            cb.normalColor = normal;
            cb.highlightedColor = hover;
            cb.pressedColor = pressed;
            cb.selectedColor = normal;
            cb.disabledColor = new Color(normal.r, normal.g, normal.b, 0.35f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            b.colors = cb;

            Navigation nav = new Navigation();
            nav.mode = Navigation.Mode.None;   // Espaço/Enter não "clicam" botões por acidente
            b.navigation = nav;

            Color textColor = kind == ButtonKind.Secondary ? UiTheme.TextPrimary : new Color(0.07f, 0.08f, 0.1f);
            Text t = Label(rt, label, UiTheme.BodySize, textColor, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform, UiTheme.Space1, 0f, UiTheme.Space1, 0f);
            t.fontStyle = FontStyle.Bold;

            if (onClick != null) b.onClick.AddListener(delegate { onClick(); });
            return b;
        }

        public static Text ButtonText(Button b) { return b.GetComponentInChildren<Text>(); }

        public static VerticalLayoutGroup VStack(RectTransform rt, float spacing, int padding)
        {
            VerticalLayoutGroup v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childAlignment = TextAnchor.UpperLeft;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HStack(RectTransform rt, float spacing, int padding)
        {
            HorizontalLayoutGroup h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = new RectOffset(padding, padding, padding, padding);
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            return h;
        }

        public static LayoutElement Size(Component c, float preferredWidth, float preferredHeight, float flexibleWidth)
        {
            LayoutElement le = c.gameObject.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (preferredWidth >= 0f) le.preferredWidth = preferredWidth;
            if (preferredHeight >= 0f) { le.preferredHeight = preferredHeight; le.minHeight = preferredHeight; }
            if (flexibleWidth >= 0f) le.flexibleWidth = flexibleWidth;
            return le;
        }

        /// <summary>Área com rolagem vertical. O conteúdo cresce com o que for colocado dentro.</summary>
        public static ScrollRect Scroll(Transform parent, out RectTransform content)
        {
            RectTransform root = Rect("Scroll", parent);
            Image bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.001f);   // recebe o arraste
            ScrollRect sr = root.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 40f;

            RectTransform viewport = Stretch(Rect("Viewport", root), 0f, 0f, 0f, 0f);
            viewport.gameObject.AddComponent<RectMask2D>();

            content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            ContentSizeFitter fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            sr.viewport = viewport;
            sr.content = content;
            return sr;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        public static string Colored(string text, Color c) { return "<color=#" + UiTheme.Hex(c) + ">" + text + "</color>"; }

        public static string Percent(float fraction) { return Mathf.RoundToInt(fraction * 1000f) / 10f + "%"; }
    }
}

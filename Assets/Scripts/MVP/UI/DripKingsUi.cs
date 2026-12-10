using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DripKings.MVP
{
    /// <summary>
    /// Shared UGUI kit for the Drip Kings menus: one palette, one font, a couple of
    /// generated sprites and the widget constructors the screens need.
    ///
    /// Everything is built in code so the scenes stay disposable and regenerable, the
    /// same reason the Panama City Beach world generates itself at load.
    /// </summary>
    internal static class DripKingsUi
    {
        public static readonly Color Night = new Color32(10, 15, 28, 255);
        public static readonly Color PanelBack = new Color32(25, 34, 51, 255);
        public static readonly Color Screen = new Color32(17, 26, 42, 255);
        public static readonly Color Bar = new Color32(15, 22, 38, 255);
        public static readonly Color Tile = new Color32(35, 49, 71, 255);
        public static readonly Color Gold = new Color32(244, 171, 58, 255);
        public static readonly Color GoldHover = new Color32(255, 195, 102, 255);
        public static readonly Color Cream = new Color32(247, 239, 222, 255);
        public static readonly Color Muted = new Color32(166, 182, 203, 255);
        public static readonly Color Secondary = new Color32(41, 52, 73, 255);
        public static readonly Color SecondaryHover = new Color32(66, 80, 106, 255);
        public static readonly Color Hairline = new Color(1f, 1f, 1f, 0.16f);
        public static readonly Color Stripe = new Color(0.18f, 0.22f, 0.32f, 0.12f);

        private const int RoundedSize = 48;
        private const int RoundedRadius = 10;

        private static Sprite solidSprite;
        private static Sprite roundedSprite;
        private static TMP_FontAsset font;

        public static Sprite Solid
        {
            get { return solidSprite != null ? solidSprite : solidSprite = MakeSolid(); }
        }

        public static Sprite Rounded
        {
            get { return roundedSprite != null ? roundedSprite : roundedSprite = MakeRounded(); }
        }

        public static TMP_FontAsset Font
        {
            get { return font != null ? font : font = ResolveFont(); }
        }

        private static TMP_FontAsset ResolveFont()
        {
            // TMP reads "TMP Settings" from a Resources folder; the asset in this project
            // is named to match. Keep the explicit paths as a fallback for other layouts.
            TMP_FontAsset asset = TMP_Settings.defaultFontAsset;
            if (asset != null) return asset;
            asset = Resources.Load<TMP_FontAsset>("FontsAndMaterials/LiberationSansSDF");
            if (asset != null) return asset;
            return Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        }

        // ---------------------------------------------------------------- scene plumbing

        public static Canvas CreateCanvas(Transform parent, string name, int sortingOrder)
        {
            var canvasObject = new GameObject(name, typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(parent, false);

            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            // Expand never crops the reference box and never stretches it: content keeps
            // its proportions and the backdrop takes up the slack on any aspect ratio.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100f;
            return canvas;
        }

        public static void EnsureEventSystem(Transform parent)
        {
            if (Object.FindFirstObjectByType<EventSystem>() != null) return;

            var inputObject = new GameObject("Drip Kings UI Input", typeof(EventSystem));
            inputObject.transform.SetParent(parent, false);
            var module = inputObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        // ---------------------------------------------------------------------- layout

        /// <summary>
        /// A rect placed the way the previous IMGUI screens measured: <paramref name="x"/>
        /// and <paramref name="y"/> are pixels from the top-left of the parent, in
        /// 1280x720 design units.
        /// </summary>
        public static RectTransform Node(Transform parent, string name, float x, float y,
            float width, float height)
        {
            var nodeObject = new GameObject(name, typeof(RectTransform));
            nodeObject.transform.SetParent(parent, false);
            var rect = (RectTransform)nodeObject.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        /// <summary>A rect that fills its parent, ignoring anchors.</summary>
        public static RectTransform Fill(Transform parent, string name)
        {
            var nodeObject = new GameObject(name, typeof(RectTransform));
            nodeObject.transform.SetParent(parent, false);
            var rect = (RectTransform)nodeObject.transform;
            Stretch(rect);
            return rect;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>Anchor a rect to one screen edge and offset it from there.</summary>
        public static RectTransform Anchor(Transform parent, string name, Vector2 anchor,
            Vector2 pivot, Vector2 offset, Vector2 size)
        {
            var nodeObject = new GameObject(name, typeof(RectTransform));
            nodeObject.transform.SetParent(parent, false);
            var rect = (RectTransform)nodeObject.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
            return rect;
        }

        // --------------------------------------------------------------------- widgets

        public static Image Panel(Transform parent, string name, float x, float y, float width,
            float height, Color color, bool rounded = false)
        {
            RectTransform rect = Node(parent, name, x, y, width, height);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            image.sprite = rounded ? Rounded : Solid;
            image.type = rounded ? Image.Type.Sliced : Image.Type.Simple;
            return image;
        }

        public static TextMeshProUGUI Label(Transform parent, string name, float x, float y,
            float width, float height, string text, int size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft,
            FontStyles style = FontStyles.Normal, bool wrap = true)
        {
            RectTransform rect = Node(parent, name, x, y, width, height);
            return Label(rect, text, size, color, align, style, wrap);
        }

        public static TextMeshProUGUI Label(Transform parent, string text, int size, Color color,
            TextAlignmentOptions align, FontStyles style, bool wrap = true)
        {
            var labelObject = new GameObject("Label", typeof(RectTransform));
            labelObject.transform.SetParent(parent, false);
            var label = labelObject.AddComponent<TextMeshProUGUI>();
            Stretch(label.rectTransform);
            label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.alignment = align;
            label.raycastTarget = false;
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            return label;
        }

        public static TextMeshProUGUI FillLabel(Transform parent, string name, string text,
            int size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center,
            FontStyles style = FontStyles.Normal)
        {
            RectTransform rect = Fill(parent, name);
            return Label(rect, text, size, color, align, style);
        }

        public static Button TextButton(Transform parent, string name, float x, float y,
            float width, float height, string caption, bool primary, int fontSize,
            UnityAction onClick)
        {
            return Decorate(Node(parent, name, x, y, width, height), caption, fontSize, primary,
                onClick);
        }

        public static Button SmallButton(Transform parent, string name, float x, float y,
            float width, float height, string caption, UnityAction onClick)
        {
            return Decorate(Node(parent, name, x, y, width, height), caption, 13, false, onClick);
        }

        /// <summary>
        /// Turns an already-placed rect into a button. Split out so screen-edge-anchored
        /// buttons (the pause plate, the tablet close) get exactly the same treatment as the
        /// design-box ones instead of being hand-built and drifting.
        /// </summary>
        public static Button Decorate(RectTransform rect, string caption, int fontSize,
            bool primary, UnityAction onClick)
        {
            var background = rect.gameObject.AddComponent<Image>();
            background.sprite = Rounded;
            background.type = Image.Type.Sliced;
            // White here: the ColorBlock below supplies the actual tint, and the two multiply.
            background.color = Color.white;
            background.raycastTarget = true;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = primary ? PrimaryColors() : SecondaryColors();
            // No keyboard focus ring: Enter is already bound to a screen transition, and a
            // selected button would fire twice on the same press.
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) button.onClick.AddListener(onClick);

            Color resting = primary ? Night : Cream;
            TextMeshProUGUI label = Label(rect, caption, fontSize, resting,
                TextAlignmentOptions.Center, FontStyles.Bold, false);
            // Horizontal padding keeps long captions off the rounded corners.
            label.rectTransform.offsetMin = new Vector2(10f, 0f);
            label.rectTransform.offsetMax = new Vector2(-10f, 0f);

            var hover = rect.gameObject.AddComponent<DripKingsButtonHover>();
            hover.Configure(label, resting, primary ? Night : Gold);

            // AddComponent runs Selectable.OnEnable before the ColorBlock above exists, so the
            // plate is left tinted with Unity's default white and no later assignment
            // re-applies it. Toggling the component re-runs the instant state transition.
            button.enabled = false;
            button.enabled = true;
            return button;
        }

        private static ColorBlock PrimaryColors()
        {
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.normalColor = Gold;
            colors.highlightedColor = GoldHover;
            colors.pressedColor = GoldHover;
            colors.selectedColor = Gold;
            colors.disabledColor = Muted;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            return colors;
        }

        private static ColorBlock SecondaryColors()
        {
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.normalColor = Secondary;
            colors.highlightedColor = SecondaryHover;
            colors.pressedColor = SecondaryHover;
            colors.selectedColor = Secondary;
            colors.disabledColor = new Color32(28, 36, 52, 255);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            return colors;
        }

        /// <summary>
        /// A paint swatch: the colour itself, with a gold keyline and underline when it is
        /// the current selection. Drawn as a gold frame behind an inset colour fill rather
        /// than a tick glyph, because LiberationSans SDF has no U+2713.
        /// </summary>
        public static Button Swatch(Transform parent, string name, float x, float y, float width,
            float height, Color color, bool selected, UnityAction onClick)
        {
            RectTransform rect = Node(parent, name, x, y, width, height);
            var frame = rect.gameObject.AddComponent<Image>();
            frame.color = selected ? Gold : Color.clear;
            frame.raycastTarget = true;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) button.onClick.AddListener(onClick);

            // Children draw over the parent's own graphic, so the fill sits on the gold.
            float inset = selected ? 3f : 0f;
            Image fill = Panel(rect, "Fill", inset, inset, width - inset * 2f, height - inset * 2f,
                color);
            fill.raycastTarget = false;

            if (selected)
            {
                Image underline = Panel(rect, "Underline", 0f, height + 3f, width, 3f, Gold);
                underline.raycastTarget = false;
            }

            return button;
        }

        // ---------------------------------------------------------------------- sprites

        private static Sprite MakeSolid()
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                name = "DripKings UI Solid",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect);
        }

        private static Sprite MakeRounded()
        {
            const int size = RoundedSize;
            const float radius = RoundedRadius;
            const float half = size * 0.5f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "DripKings UI Rounded",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Signed distance to a rounded rectangle, one-pixel soft edge.
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - (half - radius), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - (half - radius), 0f);
                    float distance = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    byte alpha = (byte)(Mathf.Clamp01(0.5f - distance) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();

            // A nine-sliced border of half the radius keeps corners crisp at every size.
            float border = radius + 2f;
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
        }
    }
}

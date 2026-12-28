using DuckAndCover.Game;
using UnityEngine;
using UnityEngine.UI;

namespace DuckAndCover.UI
{
    /// <summary>
    /// Small helpers for building screens in code: a canvas, flat boxes, text and visor line work
    /// (<see cref="VisorGraphic"/>). Positions are in a 1920 x 1080 layout that scales with the screen.
    /// Every screen uses these, so the look changes in one place.
    /// </summary>
    public static class UIKit
    {
        const int UILayer = 5;
        /// <summary>The display font (<see cref="DisplayFont"/>), shared with the bars over heads.</summary>
        public static Font Font => DisplayFont.Font;

        /// <summary>
        /// A canvas drawn by the main camera (so screenshots taken from that camera include it),
        /// laid out at 1920 x 1080.
        /// </summary>
        public static Canvas Canvas(string name, Transform parent, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = UILayer;
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Camera.main;
            canvas.planeDistance = 0.3f;
            canvas.sortingOrder = order;
            // Snap text to whole screen pixels so it stays sharp.
            canvas.pixelPerfect = true;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        /// <summary>
        /// An empty rectangle. <paramref name="anchor"/> is the point of the parent it hangs from
        /// (0,0 bottom left to 1,1 top right) and also its own pivot; <paramref name="offset"/> moves
        /// it from there in layout pixels.
        /// </summary>
        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = UILayer;
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
            return rect;
        }

        public static Image Box(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size, Color color)
        {
            var rect = Rect(parent, name, anchor, offset, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Text Label(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size, string text, int fontSize, Color color, TextAnchor align)
        {
            var rect = Rect(parent, name, anchor, offset, size);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = Font;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = align;
            label.text = text;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        /// <summary>A bar that fills from the left: a dark back and a coloured fill. Returns the fill; set its width with <see cref="SetFill"/>.</summary>
        public static RectTransform Bar(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size, Color color)
        {
            var back = Box(parent, name, anchor, offset, size, new Color(0f, 0f, 0f, 0.55f));
            var fill = Box(back.transform, "Fill", new Vector2(0f, 0.5f), Vector2.zero, size, color);
            return fill.rectTransform;
        }

        public static void SetFill(RectTransform fill, float fullWidth, float share)
        {
            fill.sizeDelta = new Vector2(fullWidth * Mathf.Clamp01(share), fill.sizeDelta.y);
        }

        /// <summary>
        /// Keep a camera canvas just past the camera's near clip plane, in front of everything else the
        /// camera draws: the gun in the player's hands sits closer than the old 0.3 m and covered the ammo.
        /// The canvas fills the view at any field of view, so zooming or scoping in keeps it whole. Call
        /// every frame: the camera can change.
        /// </summary>
        public static void KeepInFront(Canvas canvas)
        {
            if (canvas.worldCamera == null) canvas.worldCamera = Camera.main;
            var cam = canvas.worldCamera;
            if (cam == null) return;
            float distance = cam.nearClipPlane * 1.02f + 0.001f;
            if (Mathf.Abs(canvas.planeDistance - distance) > 1e-5f) canvas.planeDistance = distance;
        }

        /// <summary>
        /// A 1920 x 1080 layer centred on <paramref name="parent"/>. Helmet-display parts hang from it and
        /// are placed in its pixels, (0, 0) bottom left to (1920, 1080) top right.
        /// </summary>
        public static RectTransform Layer(Transform parent, string name) =>
            Rect(parent, name, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));

        /// <summary>Line work covering a whole <see cref="Layer"/>; its shapes use the layer's pixels.</summary>
        public static VisorGraphic Lines(Transform layer, string name)
        {
            var rect = Rect(layer, name, Vector2.zero, Vector2.zero, new Vector2(1920f, 1080f));
            // The renderer first: a Graphic draws nothing without one.
            var renderer = rect.gameObject.AddComponent<CanvasRenderer>();
            // Glow edges fade to nothing; never let the renderer skip a mesh for its clear corners.
            renderer.cullTransparentMesh = false;
            var graphic = rect.gameObject.AddComponent<VisorGraphic>();
            graphic.raycastTarget = false;
            return graphic;
        }

        /// <summary>
        /// Text centred on <paramref name="centre"/> in a <see cref="Layer"/>'s pixels, with a soft dark
        /// edge so it reads over a bright sky without a box behind it. For running text and other screens; the
        /// HUD places its type by baseline with <see cref="Type"/>.
        /// </summary>
        public static Text Readout(Transform layer, string name, Vector2 centre, Vector2 size, string text, int fontSize, Color color, TextAnchor align, bool bold = false)
        {
            var label = Label(layer, name, Vector2.zero, Vector2.zero, size, text, fontSize, color, align);
            label.font = DisplayFont.Get(bold ? Face.Display : Face.Plain);
            var rect = label.rectTransform;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = centre;
            Edge(label, fontSize);
            return label;
        }

        /// <summary>From this size up letters get a dark outline; smaller ones a single crisp shadow, because smeared copies blur them.</summary>
        const int OutlineFromSize = 30;

        static void Edge(Text label, int fontSize)
        {
            if (fontSize >= OutlineFromSize)
            {
                var outline = label.gameObject.AddComponent<Outline>();
                outline.effectColor = UITheme.WithAlpha(UITheme.TypeEdge, 0.5f);
                outline.effectDistance = new Vector2(1.5f, 1.5f);
                return;
            }
            var edge = label.gameObject.AddComponent<Shadow>();
            edge.effectColor = UITheme.TypeEdge;
            edge.effectDistance = new Vector2(1f, -1f);
        }

        /// <summary>
        /// One line of HUD type whose baseline sits at <paramref name="y"/> in a <see cref="Layer"/>'s pixels.
        /// <paramref name="x"/> is its left edge, middle or right edge by <paramref name="side"/> (-1, 0, 1), and
        /// <paramref name="tracking"/> the pixels added between letters.
        /// </summary>
        public static Text Type(Transform layer, string name, float x, float y, int side, Face face, int fontSize, Color color, float tracking = 0f, string text = "")
        {
            var label = Label(layer, name, Vector2.zero, Vector2.zero, new Vector2(600f, fontSize * 1.3f), text, fontSize, color,
                              side < 0 ? TextAnchor.UpperLeft : side > 0 ? TextAnchor.UpperRight : TextAnchor.UpperCenter);
            label.font = DisplayFont.Get(face);
            label.rectTransform.pivot = new Vector2(side < 0 ? 0f : side > 0 ? 1f : 0.5f, 1f);
            if (tracking != 0f) label.gameObject.AddComponent<Tracking>().spacing = tracking;
            Edge(label, fontSize);
            Place(label, face, x, y);
            return label;
        }

        /// <summary>Move a line made by <see cref="Type"/> to another x and baseline.</summary>
        public static void Place(Text label, Face face, float x, float y) =>
            label.rectTransform.anchoredPosition = new Vector2(x, y + label.fontSize * DisplayFont.Ascent(face));

        /// <summary>How wide a line is drawn, with its <see cref="Tracking"/>.</summary>
        public static float WidthOf(Text label)
        {
            if (string.IsNullOrEmpty(label.text)) return 0f;
            var tracking = label.GetComponent<Tracking>();
            return label.preferredWidth + (tracking == null ? 0f : tracking.spacing * (label.text.Length - 1));
        }

        /// <summary>Set a line's text at <paramref name="fontSize"/>, or as much smaller (down to <paramref name="smallest"/>) as it takes to fit <paramref name="width"/>.</summary>
        public static void Fit(Text label, Face face, string text, float x, float y, float width, int fontSize, int smallest)
        {
            if (label.text == text) return;
            label.text = text;
            label.fontSize = fontSize;
            while (label.fontSize > smallest && WidthOf(label) > width) label.fontSize--;
            Place(label, face, x, y);
        }
    }
}

using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace DuckAndCover.Game
{
    /// <summary>
    /// The bar over a hero's head, in the helmet display's style: the hero's level in a slanted chip and a slanted
    /// health strip on dark glass, green for this player's team and red for the other. Health only: heroes carry no
    /// shields (taken out Nov 19, 2026). Drawn on a small world-space canvas that turns to face the camera; colours
    /// are UI vertex colours, not material colours, so the <see cref="Paint"/> rule doesn't apply.
    /// </summary>
    public class OverheadBar : MonoBehaviour
    {
        /// <summary>Health for this player's team and for the other (the HUD's own health green and danger red).</summary>
        public static readonly Color Ally = new Color(0.40f, 0.95f, 0.55f);
        public static readonly Color Enemy = new Color(1.00f, 0.32f, 0.28f);
        static readonly Color Glass = new Color(0.027f, 0.078f, 0.129f);
        static readonly Color Ink = new Color(0.92f, 0.96f, 0.98f);

        // The whole bar in canvas pixels, twice the size it is designed at on a 1080p screen so its number stays sharp.
        const float Whole = 396f, ChipWidth = 62f, ChipHeight = 56f, StripX = 66f, StripWidth = 326f, StripHeight = 40f, Lean = 6f;

        /// <summary>The player camera's field of view from the hip, in degrees from top to bottom.</summary>
        public const float HipFieldOfView = 78f;

        float size;
        VisorGraphic frame, fill;
        Text level;
        int shownLevel = -1, shownSide = -1, shownHealth = -1;

        /// <summary>A bar <paramref name="width"/> metres long (with the level chip), centred over <paramref name="parent"/> at <paramref name="localPosition"/>.</summary>
        public static OverheadBar Create(Transform parent, Vector3 localPosition, float width, int layer)
        {
            var go = new GameObject("Overhead", typeof(RectTransform));
            go.layer = layer;
            var root = go.GetComponent<RectTransform>();
            root.SetParent(parent, false);
            root.localPosition = localPosition;
            root.localScale = Vector3.one * (width / Whole);
            root.sizeDelta = new Vector2(Whole, ChipHeight);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var bar = go.AddComponent<OverheadBar>();
            bar.size = width / Whole;
            bar.frame = Lines(root, "Frame", layer);
            bar.fill = Lines(root, "Health", layer);
            bar.level = Label(root, "Level", layer);
            return bar;
        }

        /// <summary>Line work measured from the middle of the bar.</summary>
        static VisorGraphic Lines(RectTransform root, string name, int layer)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(root, false);
            rect.sizeDelta = new Vector2(Whole, ChipHeight);
            go.AddComponent<CanvasRenderer>().cullTransparentMesh = false;
            var graphic = go.AddComponent<VisorGraphic>();
            graphic.raycastTarget = false;
            return graphic;
        }

        static Text Label(RectTransform root, string name, int layer)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(root, false);
            rect.anchoredPosition = new Vector2(-Whole * 0.5f + ChipWidth * 0.5f + 2f, 1f);
            rect.sizeDelta = new Vector2(ChipWidth, ChipHeight);
            go.AddComponent<CanvasRenderer>();
            var text = go.AddComponent<Text>();
            text.font = DisplayFont.Get(Face.Display);
            text.fontSize = 42;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.color = Ink;
            return text;
        }

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>
        /// Health as a share of the maximum (0..1), whether the hero is on this player's team, their level
        /// (0 hides the chip's number), and turn the bar to face a camera.
        /// </summary>
        public void Show(float health, bool friendly, int heroLevel, Camera viewer)
        {
            int side = friendly ? 1 : 0, cells = Mathf.RoundToInt(Mathf.Clamp01(health) * 640f);
            Color c = friendly ? Ally : Enemy;
            const float left = -Whole * 0.5f, inner = StripX + 6f;
            if (side != shownSide)
            {
                var chip = VisorGraphic.Slanted(left, -ChipHeight * 0.5f, ChipWidth - 8f, ChipHeight, 8f);
                var strip = VisorGraphic.Slanted(left + StripX, -StripHeight * 0.5f, StripWidth - Lean, StripHeight, Lean);
                frame.Clear();
                frame.Fill(chip, WithAlpha(Glass, 0.95f));
                frame.Fill(chip, WithAlpha(c, 0.18f));
                frame.Line(chip, 4f, c, true, 0f);
                frame.Fill(strip, WithAlpha(Glass, 0.88f));
                frame.Line(strip, 3.6f, c, true, 0f);
                frame.Commit();
            }
            if (side != shownSide || cells != shownHealth)
            {
                fill.Clear();
                if (cells > 0) fill.Fill(VisorGraphic.Slanted(left + inner, -StripHeight * 0.5f + 6f, (StripWidth - Lean - 12f) * cells / 640f, StripHeight - 12f, Lean * 0.7f), c);
                fill.Commit();
            }
            shownSide = side;
            shownHealth = cells;
            if (heroLevel != shownLevel)
            {
                shownLevel = heroLevel;
                level.text = heroLevel > 0 ? heroLevel.ToString(CultureInfo.InvariantCulture) : "";
            }
            // Face the camera the way a sign does: the canvas's front looks back at the viewer.
            if (viewer == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - viewer.transform.position);
            transform.localScale = Vector3.one * (size * ZoomScale(viewer));
        }

        /// <summary>What to scale a bar by so it stays the size it has from the hip while a sight narrows the view.</summary>
        public static float ZoomScale(Camera viewer) =>
            Mathf.Min(1f, Mathf.Tan(viewer.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(HipFieldOfView * 0.5f * Mathf.Deg2Rad));
    }
}

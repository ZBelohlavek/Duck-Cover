using System;
using System.Collections.Generic;
using DuckAndCover.UI;
using SkiaSharp;
using UnityEngine;
using UnityEngine.UI;

namespace HudPreviewTool
{
    /// <summary>Paints a tree of UI objects the way Unity's canvas would: in order, meshes as triangles, text by its box.</summary>
    static class Painter
    {
        public const int Width = 1920, Height = 1080;

        /// <summary>
        /// Paint onto a picture <paramref name="scale"/> times 1920 x 1080. Triangles have hard edges here as in the
        /// game (the HUD's own soft edges smooth them), so nothing is prettier than it will be.
        /// </summary>
        public static SKBitmap Paint(Transform root, SKBitmap background, int scale, Color plain)
        {
            var picture = new SKBitmap(Width * scale, Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul);
            using var canvas = new SKCanvas(picture);
            canvas.Clear(Sk(plain));
            if (background != null)
            {
                using var smooth = new SKPaint { FilterQuality = SKFilterQuality.High };
                canvas.DrawBitmap(background, new SKRect(0, 0, picture.Width, picture.Height), smooth);
            }
            canvas.Scale(scale);
            Walk(canvas, root, 0f, 0f, Width, Height, 1f);
            return picture;
        }

        static SKColor Sk(Color c) { Color32 b = c; return new SKColor(b.r, b.g, b.b, b.a); }

        /// <summary>Lay a rectangle out in its parent's (left and bottom edges, size) and paint it, then its children over it.</summary>
        static void Walk(SKCanvas canvas, Transform t, float left, float bottom, float width, float height, float scale)
        {
            if (!t.gameObject.activeSelf) return;
            var r = (RectTransform)t;
            float w = r.sizeDelta.x * scale, h = r.sizeDelta.y * scale;
            float px = left + width * r.anchorMin.x + r.anchoredPosition.x * scale, py = bottom + height * r.anchorMin.y + r.anchoredPosition.y * scale;
            float x = px - w * r.pivot.x, y = py - h * r.pivot.y;
            foreach (var part in t.gameObject.parts)
            {
                if (part is Text text) Draw(canvas, text, x, y, w, h, scale);
                else if (part is Graphic g) Draw(canvas, g.Mesh(), px, py, scale);
            }
            foreach (var child in t.children) Walk(canvas, child, x, y, w, h, scale * child.localScale.x);
        }

        static void Draw(SKCanvas canvas, VertexHelper mesh, float px, float py, float scale)
        {
            if (mesh.triangles.Count == 0) return;
            var points = new SKPoint[mesh.triangles.Count];
            var colors = new SKColor[mesh.triangles.Count];
            for (int i = 0; i < points.Length; i++)
            {
                var v = mesh.vertices[mesh.triangles[i]];
                points[i] = new SKPoint(px + v.position.x * scale, Height - (py + v.position.y * scale));
                colors[i] = new SKColor(v.color.r, v.color.g, v.color.b, v.color.a);
            }
            using var paint = new SKPaint { Color = SKColors.White, IsAntialias = false };
            canvas.DrawVertices(SKVertexMode.Triangles, points, null, colors, SKBlendMode.Modulate, null, paint);
        }

        static void Draw(SKCanvas canvas, Text text, float x, float y, float w, float h, float scale)
        {
            if (string.IsNullOrEmpty(text.text)) return;
            var lines = text.Lines();
            var spacing = text.GetComponent<Tracking>();
            float track = spacing == null ? 0f : spacing.spacing, line = text.LineHeight * scale;
            int column = (int)text.alignment % 3, row = (int)text.alignment / 3;
            float top = row == 0 ? y + h : row == 1 ? y + (h + line * lines.Count) * 0.5f : y + line * lines.Count;
            for (int i = 0; i < lines.Count; i++)
            {
                float wide = (text.Advance(lines[i]) + track * (lines[i].Length - 1)) * scale;
                float at = column == 0 ? x : column == 1 ? x + (w - wide) * 0.5f : x + w - wide;
                float baseline = Height - (top - i * line - text.Ascent * scale);
                var edge = text.GetComponent<Shadow>();
                if (edge != null)
                {
                    Vector2 d = edge.effectDistance;
                    var copies = edge is Outline ? new[] { d, new Vector2(d.x, -d.y), new Vector2(-d.x, d.y), new Vector2(-d.x, -d.y) } : new[] { d };
                    foreach (var c in copies)
                        Letters(canvas, text, lines[i], at + c.x * scale, baseline - c.y * scale, track, scale, new Color(edge.effectColor.r, edge.effectColor.g, edge.effectColor.b, edge.effectColor.a * text.color.a));
                }
                Letters(canvas, text, lines[i], at, baseline, track, scale, text.color);
            }
        }

        static void Letters(SKCanvas canvas, Text text, string s, float x, float baseline, float track, float scale, Color color)
        {
            using var font = new SKFont(text.font.face, text.fontSize * scale) { Subpixel = true, Edging = SKFontEdging.Antialias };
            using var paint = new SKPaint { Color = Sk(color), IsAntialias = true };
            foreach (char c in s)
            {
                canvas.DrawText(c.ToString(), x, baseline, font, paint);
                x += (text.Advance(c.ToString()) + track) * scale;
            }
        }
    }
}

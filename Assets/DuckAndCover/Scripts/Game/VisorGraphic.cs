using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DuckAndCover.Game
{
    /// <summary>
    /// Line work for the helmet display, drawn as a UI mesh: thin glowing lines, slanted bars, rings,
    /// arcs and icons, with no textures. Every edge fades out over about a pixel, so shapes stay smooth
    /// without antialiasing, and a glow can reach further out, so the HUD looks projected onto the visor.
    /// Shapes are in the graphic's own layout pixels, measured from its pivot. Build them between
    /// <see cref="Clear"/> and <see cref="Commit"/>; <see cref="Graphic.color"/> tints the whole graphic.
    /// Keep moving parts (a bar's fill) on a graphic of their own, so a change rebuilds only a few shapes.
    /// </summary>
    // Image and Text ask for their CanvasRenderer themselves; Graphic doesn't, and without one nothing draws.
    [RequireComponent(typeof(CanvasRenderer))]
    public class VisorGraphic : MaskableGraphic
    {
        /// <summary>How far the glow reaches past a line's edge, in layout pixels.</summary>
        public const float DefaultGlow = 5f;
        /// <summary>The glow's strength at the line, and halfway out, where most of it is gone.</summary>
        const float GlowStrength = 0.38f, GlowMiddle = 0.13f;
        /// <summary>Half the width of the soft edge every shape has, in layout pixels.</summary>
        const float Soft = 0.5f;

        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> triangles = new List<int>();

        /// <summary>Corners drawn now, and how many times Unity has asked for the mesh (for the capture's HUD check).</summary>
        public int VertexCount => points.Count;
        public int MeshBuilds { get; private set; }

        protected VisorGraphic()
        {
            // The mesh path Image and Text use (VertexHelper straight to the renderer), not the old Mesh one.
            useLegacyMeshGeneration = false;
        }

        public void Clear()
        {
            points.Clear();
            colors.Clear();
            triangles.Clear();
        }

        /// <summary>Show what was drawn since <see cref="Clear"/>.</summary>
        public void Commit() => SetVerticesDirty();

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            MeshBuilds++;
            Color tint = color;
            for (int i = 0; i < points.Count; i++)
            {
                Color c = colors[i];
                vh.AddVert(points[i], new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a * tint.a), Vector4.zero);
            }
            for (int i = 0; i + 2 < triangles.Count; i += 3) vh.AddTriangle(triangles[i], triangles[i + 1], triangles[i + 2]);
        }

        int Vert(Vector2 p, Color c)
        {
            points.Add(new Vector3(p.x, p.y, 0f));
            colors.Add(c);
            return points.Count - 1;
        }

        /// <summary>
        /// One triangle, always wound clockwise on screen as Unity's own Image and Text meshes are, so a
        /// pipeline that culls back faces still draws it.
        /// </summary>
        void Tri(int a, int b, int c)
        {
            Vector3 pa = points[a], pb = points[b], pc = points[c];
            float cross = (pb.x - pa.x) * (pc.y - pa.y) - (pb.y - pa.y) * (pc.x - pa.x);
            triangles.Add(a);
            if (cross > 0f) { triangles.Add(c); triangles.Add(b); }
            else { triangles.Add(b); triangles.Add(c); }
        }

        static Color Faded(Color c, float alpha) => new Color(c.r, c.g, c.b, c.a * alpha);

        /// <summary>A four-cornered patch, corners in order around it, each with its own colour (for gradients).</summary>
        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            int i0 = Vert(a, ca), i1 = Vert(b, cb), i2 = Vert(c, cc), i3 = Vert(d, cd);
            Tri(i0, i1, i2);
            Tri(i0, i2, i3);
        }

        // ---- Filled shapes ----

        /// <summary>A filled convex shape, corners in order around it, with a glow fading out past its edges.</summary>
        public void Fill(IList<Vector2> corners, Color c, float glow = 0f)
        {
            int n = corners.Count;
            if (n < 3) return;
            var push = Offsets(corners, true);
            // The offsets point left of the path; turn them outward.
            float area = 0f;
            Vector2 middle = Vector2.zero;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % n];
                area += a.x * b.y - a.y * b.x;
                middle += a;
            }
            middle = middle * (1f / n);
            float sign = area > 0f ? -1f : 1f;
            int centre = Vert(middle, c);
            int first = points.Count;
            for (int i = 0; i < n; i++) Vert(corners[i] - push[i] * (sign * Soft), c);
            for (int i = 0; i < n; i++) Tri(centre, first + i, first + (i + 1) % n);
            Band(corners, push, true, -sign * Soft, sign * Soft, c, Faded(c, 0f));
            if (glow <= 0f) return;
            Band(corners, push, true, 0f, sign * glow * 0.45f, Faded(c, GlowStrength), Faded(c, GlowMiddle));
            Band(corners, push, true, sign * glow * 0.45f, sign * glow, Faded(c, GlowMiddle), Faded(c, 0f));
        }

        /// <summary>
        /// A slanted bar shaded from bottom to top: <paramref name="stops"/> gives heights (0 bottom to 1 top, rising)
        /// and their colours.
        /// </summary>
        public void Shaded(float x, float y, float width, float height, float slant, params (float at, Color color)[] stops)
        {
            for (int i = 0; i + 1 < stops.Length; i++)
            {
                float a = stops[i].at, b = stops[i + 1].at;
                Quad(new Vector2(x + slant * a, y + height * a), new Vector2(x + width + slant * a, y + height * a),
                     new Vector2(x + width + slant * b, y + height * b), new Vector2(x + slant * b, y + height * b),
                     stops[i].color, stops[i].color, stops[i + 1].color, stops[i + 1].color);
            }
        }

        /// <summary>
        /// A level strip shaded from left to right: <paramref name="stops"/> gives x positions (rising) and their colours.
        /// </summary>
        public void Strip(float bottom, float top, params (float x, Color color)[] stops)
        {
            for (int i = 0; i + 1 < stops.Length; i++)
                Quad(new Vector2(stops[i].x, bottom), new Vector2(stops[i + 1].x, bottom), new Vector2(stops[i + 1].x, top), new Vector2(stops[i].x, top),
                     stops[i].color, stops[i + 1].color, stops[i + 1].color, stops[i].color);
        }

        public void Dot(float cx, float cy, float radius, Color c, float glow = 0f) => Fill(Regular(cx, cy, radius, radius > 6f ? 24 : 14, 0f), c, glow);

        /// <summary>A small ring (an empty round, an empty charge).</summary>
        public void Ring(float cx, float cy, float radius, float width, Color c) => Line(Regular(cx, cy, radius, 14, 0f), width, c, true, 0f);

        /// <summary>An icon (<see cref="GlyphPath"/>) with its origin at a point, <paramref name="scale"/> layout pixels to one of its units.</summary>
        public void Glyph(GlyphPath glyph, float cx, float cy, float scale, Color c)
        {
            if (glyph == null) return;
            var at = new Vector2(cx, cy);
            foreach (var q in glyph.Pieces)
                Quad(at + q.a * scale, at + q.b * scale, at + q.c * scale, at + q.d * scale, c, c, c, c);
            // The pieces' outer edges, each with its outward side known, get the same soft edge.
            Color clear = Faded(c, 0f);
            foreach (var e in glyph.Edges)
            {
                Vector2 a = at + e.a * scale, b = at + e.b * scale, o = e.outward * (Soft * 1.5f);
                Quad(a, b, b + o, a + o, Faded(c, 0.75f), Faded(c, 0.75f), clear, clear);
            }
        }

        // ---- Lines ----

        /// <summary>
        /// A line through <paramref name="path"/>, <paramref name="width"/> wide, its corners joined cleanly, with a
        /// glow on both sides. <paramref name="round"/> gives it round ends.
        /// </summary>
        public void Line(IList<Vector2> path, float width, Color c, bool closed = false, float glow = DefaultGlow, bool round = false)
        {
            if (path.Count < 2) return;
            var push = Offsets(path, closed);
            float h = width * 0.5f;
            float core = Mathf.Max(0f, h - Soft), edge = h + Soft;
            Color clear = Faded(c, 0f);
            // A line thinner than its soft edge is dimmed instead of widened.
            Color body = Faded(c, Mathf.Min(1f, (width + 0.4f) / (Soft * 2f + 0.4f)));
            if (glow > 0f)
            {
                Color near = Faded(c, GlowStrength), middle = Faded(c, GlowMiddle);
                for (int side = -1; side <= 1; side += 2)
                {
                    Band(path, push, closed, side * h, side * (h + glow * 0.45f), near, middle);
                    Band(path, push, closed, side * (h + glow * 0.45f), side * (h + glow), middle, clear);
                }
            }
            if (core > 0f) Band(path, push, closed, -core, core, body, body);
            Band(path, push, closed, core, edge, body, clear);
            Band(path, push, closed, -core, -edge, body, clear);
            if (closed || !round) return;
            Cap(path[0], path[1], core, edge, body);
            Cap(path[path.Count - 1], path[path.Count - 2], core, edge, body);
        }

        public void Segment(Vector2 a, Vector2 b, float width, Color c, float glow = DefaultGlow, bool round = false) =>
            Line(new[] { a, b }, width, c, false, glow, round);

        /// <summary>Half a disc on the end of a line at <paramref name="end"/>, on the side away from <paramref name="inside"/>.</summary>
        void Cap(Vector2 end, Vector2 inside, float core, float edge, Color c)
        {
            float from = Mathf.Atan2(end.y - inside.y, end.x - inside.x) - Mathf.PI * 0.5f;
            const int Steps = 6;
            Color clear = Faded(c, 0f);
            Vector2 last = Vector2.zero;
            for (int i = 0; i <= Steps; i++)
            {
                float a = from + Mathf.PI * i / Steps;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                if (i > 0)
                {
                    int m = Vert(end, c), p = Vert(end + last * core, c), q = Vert(end + d * core, c);
                    Tri(m, p, q);
                    Quad(end + last * core, end + d * core, end + d * edge, end + last * edge, c, c, clear, clear);
                }
                last = d;
            }
        }

        /// <summary>
        /// Part of a ring around (<paramref name="cx"/>, <paramref name="cy"/>), from <paramref name="fromDegrees"/>
        /// to <paramref name="toDegrees"/> (0 is right, counter-clockwise is positive).
        /// </summary>
        public void Arc(float cx, float cy, float radius, float width, float fromDegrees, float toDegrees, Color c, float glow = DefaultGlow, bool round = false)
        {
            float span = toDegrees - fromDegrees;
            if (Mathf.Abs(span) < 0.01f) return;
            int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(span) / 5f));
            var path = new Vector2[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float a = (fromDegrees + span * i / steps) * Mathf.Deg2Rad;
                path[i] = new Vector2(cx + Mathf.Cos(a) * radius, cy + Mathf.Sin(a) * radius);
            }
            Line(path, width, c, false, glow, round);
        }

        /// <summary>
        /// For each point of a path, how far to move to sit one pixel to its left, corners included (so a band
        /// between two distances keeps its width around a bend). Very sharp corners are cut short.
        /// </summary>
        static Vector2[] Offsets(IList<Vector2> path, bool closed)
        {
            int n = path.Count;
            var push = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                bool hasIn = closed || i > 0, hasOut = closed || i < n - 1;
                Vector2 into = hasIn ? Left(path[(i + n - 1) % n], path[i]) : Vector2.zero;
                Vector2 outOf = hasOut ? Left(path[i], path[(i + 1) % n]) : Vector2.zero;
                if (!hasIn) { push[i] = outOf; continue; }
                if (!hasOut) { push[i] = into; continue; }
                Vector2 sum = into + outOf;
                float square = sum.x * sum.x + sum.y * sum.y;
                push[i] = square < 0.25f ? into : sum * (2f / square);
            }
            return push;
        }

        /// <summary>The unit direction to the left of the way from a to b.</summary>
        static Vector2 Left(Vector2 a, Vector2 b)
        {
            float dx = b.x - a.x, dy = b.y - a.y;
            float length = Mathf.Sqrt(dx * dx + dy * dy);
            return length < 1e-5f ? Vector2.zero : new Vector2(-dy / length, dx / length);
        }

        /// <summary>The band along a path between two distances to its left (negative = right), shaded across.</summary>
        void Band(IList<Vector2> path, Vector2[] push, bool closed, float from, float to, Color near, Color far)
        {
            int n = path.Count, first = points.Count;
            for (int i = 0; i < n; i++)
            {
                Vert(path[i] + push[i] * from, near);
                Vert(path[i] + push[i] * to, far);
            }
            int joins = closed ? n : n - 1;
            for (int i = 0; i < joins; i++)
            {
                int a = first + i * 2, b = first + (i + 1) % n * 2;
                Tri(a, b, b + 1);
                Tri(a, b + 1, a + 1);
            }
        }

        // ---- Corners of common shapes ----

        /// <summary>The corners of a slanted bar (a parallelogram) whose bottom edge starts at (x, y): the top edge is shifted right by <paramref name="slant"/>.</summary>
        public static Vector2[] Slanted(float x, float y, float width, float height, float slant) => new[]
        {
            new Vector2(x, y), new Vector2(x + width, y), new Vector2(x + width + slant, y + height), new Vector2(x + slant, y + height),
        };

        /// <summary>The corners of a regular shape with <paramref name="sides"/> sides around a point, the first corner at <paramref name="startDegrees"/>.</summary>
        public static Vector2[] Regular(float cx, float cy, float radius, int sides, float startDegrees)
        {
            var corners = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (startDegrees + 360f * i / sides) * Mathf.Deg2Rad;
                corners[i] = new Vector2(cx + Mathf.Cos(a) * radius, cy + Mathf.Sin(a) * radius);
            }
            return corners;
        }

        /// <summary>A six-sided badge with a point at the top and bottom and upright sides, <paramref name="width"/> by <paramref name="height"/>.</summary>
        public static Vector2[] Hexagon(float cx, float cy, float width, float height)
        {
            float w = width * 0.5f, h = height * 0.5f, q = height * 0.25f;
            return new[]
            {
                new Vector2(cx, cy + h), new Vector2(cx + w, cy + q), new Vector2(cx + w, cy - q),
                new Vector2(cx, cy - h), new Vector2(cx - w, cy - q), new Vector2(cx - w, cy + q),
            };
        }
    }
}

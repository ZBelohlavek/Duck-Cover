using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>
    /// An icon read from an SVG-style path string (absolute M, L, H, V, Q and Z, y down) and cut into flat
    /// pieces <see cref="VisorGraphic.Glyph"/> can draw. Overlapping outlines cut holes (the even-odd rule).
    /// The icons are data: Data/Resources/Hud/icons.json.
    /// </summary>
    public sealed class GlyphPath
    {
        public struct Piece { public Vector2 a, b, c, d; }
        /// <summary>Part of the outline, with the direction that leads out of the icon.</summary>
        public struct Edge { public Vector2 a, b, outward; }

        public readonly List<Piece> Pieces = new List<Piece>();
        public readonly List<Edge> Edges = new List<Edge>();

        const int CurveSteps = 8;

        /// <summary>Read a path. With a <paramref name="stroke"/> above 0 its lines are drawn that wide; otherwise it is filled.</summary>
        public static GlyphPath Parse(string path, float stroke = 0f)
        {
            var glyph = new GlyphPath();
            var outlines = Outlines(path, out var closed);
            if (stroke <= 0f)
            {
                glyph.Cut(outlines, false);
                return glyph;
            }
            // Each stretch becomes a bar, run on by half the width so corners close up; the bars merge into one shape.
            var bars = new List<List<Vector2>>();
            for (int i = 0; i < outlines.Count; i++)
            {
                var o = outlines[i];
                int joins = closed[i] ? o.Count : o.Count - 1;
                for (int k = 0; k < joins; k++) bars.Add(Bar(o[k], o[(k + 1) % o.Count], stroke));
            }
            glyph.Cut(bars, true);
            return glyph;
        }

        /// <summary>Add another path's pieces to this icon (a filled dot in a drawn outline).</summary>
        public GlyphPath With(GlyphPath other)
        {
            Pieces.AddRange(other.Pieces);
            Edges.AddRange(other.Edges);
            return this;
        }

        static List<Vector2> Bar(Vector2 a, Vector2 b, float width)
        {
            float dx = b.x - a.x, dy = b.y - a.y, length = Mathf.Max(1e-4f, Mathf.Sqrt(dx * dx + dy * dy)), h = width * 0.5f;
            var along = new Vector2(dx / length * h, dy / length * h);
            var across = new Vector2(-along.y, along.x);
            a -= along;
            b += along;
            return new List<Vector2> { a - across, b - across, b + across, a + across };
        }

        // ---- Reading ----

        static List<List<Vector2>> Outlines(string path, out List<bool> closed)
        {
            var all = new List<List<Vector2>>();
            closed = new List<bool>();
            List<Vector2> now = null;
            Vector2 at = Vector2.zero, start = Vector2.zero;
            char command = ' ';
            int i = 0;
            while (true)
            {
                while (i < path.Length && (char.IsWhiteSpace(path[i]) || path[i] == ',')) i++;
                if (i >= path.Length) break;
                if (char.IsLetter(path[i]))
                {
                    command = path[i++];
                    if (command == 'Z')
                    {
                        if (closed.Count > 0) closed[closed.Count - 1] = true;
                        at = start;
                        now = null;
                    }
                    continue;
                }
                if (command == 'Z' || command == ' ') throw new FormatException("a number without a command in the icon path: " + path);
                switch (command)
                {
                    case 'M': at = Point(path, ref i); break;
                    case 'L': at = Point(path, ref i); break;
                    case 'H': at = new Vector2(Number(path, ref i), at.y); break;
                    case 'V': at = new Vector2(at.x, -Number(path, ref i)); break;
                    case 'Q': break;
                    default: throw new FormatException("the icon path uses " + command + ", which isn't supported: " + path);
                }
                if (command == 'M')
                {
                    start = at;
                    now = new List<Vector2> { at };
                    all.Add(now);
                    closed.Add(false);
                    command = 'L';
                    continue;
                }
                if (now == null)
                {
                    now = new List<Vector2> { start };
                    all.Add(now);
                    closed.Add(false);
                }
                if (command == 'Q')
                {
                    Vector2 from = now[now.Count - 1], bend = Point(path, ref i), to = Point(path, ref i);
                    for (int k = 1; k <= CurveSteps; k++)
                    {
                        float t = k / (float)CurveSteps, u = 1f - t;
                        now.Add(from * (u * u) + bend * (2f * u * t) + to * (t * t));
                    }
                    at = to;
                }
                else now.Add(at);
            }
            return all;
        }

        /// <summary>A point, with y turned to point up.</summary>
        static Vector2 Point(string s, ref int i)
        {
            float x = Number(s, ref i), y = Number(s, ref i);
            return new Vector2(x, -y);
        }

        static float Number(string s, ref int i)
        {
            while (i < s.Length && (char.IsWhiteSpace(s[i]) || s[i] == ',')) i++;
            int from = i;
            if (i < s.Length && (s[i] == '-' || s[i] == '+')) i++;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
            if (i == from) throw new FormatException("a number is missing in the icon path: " + s);
            return float.Parse(s.Substring(from, i - from), CultureInfo.InvariantCulture);
        }

        // ---- Cutting ----

        /// <summary>
        /// Slice the outlines into level bands at every corner and crossing; inside a band the edges never
        /// cross, so neighbours bound flat pieces. Where outlines overlap they cut a hole, or with
        /// <paramref name="merge"/> join up (they must all run the same way round).
        /// </summary>
        void Cut(List<List<Vector2>> outlines, bool merge)
        {
            var from = new List<Vector2>();
            var to = new List<Vector2>();
            var levels = new List<float>();
            foreach (var o in outlines)
                for (int i = 0; i < o.Count; i++)
                {
                    Vector2 a = o[i], b = o[(i + 1) % o.Count];
                    if (Mathf.Abs(a.x - b.x) < 1e-5f && Mathf.Abs(a.y - b.y) < 1e-5f) continue;
                    from.Add(a);
                    to.Add(b);
                    levels.Add(a.y);
                }
            int edges = from.Count;
            for (int i = 0; i < edges; i++)
                for (int j = i + 1; j < edges; j++)
                    if (Crossing(from[i], to[i], from[j], to[j], out float y)) levels.Add(y);
            levels.Sort();
            var hits = new List<(float middle, float low, float high, int turn)>();
            for (int k = 0; k + 1 < levels.Count; k++)
            {
                float low = levels[k], high = levels[k + 1];
                if (high - low < 1e-4f) continue;
                float middle = (low + high) * 0.5f;
                hits.Clear();
                for (int i = 0; i < edges; i++)
                {
                    Vector2 a = from[i], b = to[i];
                    if (a.y > middle == b.y > middle) continue;
                    hits.Add((XAt(a, b, middle), XAt(a, b, low), XAt(a, b, high), b.y > a.y ? 1 : -1));
                }
                hits.Sort((p, q) => p.middle.CompareTo(q.middle));
                int turns = 0, opened = 0;
                for (int i = 0; i < hits.Count; i++)
                {
                    bool was = Filled(turns, merge);
                    turns += merge ? hits[i].turn : 1;
                    if (!was) { opened = i; continue; }
                    if (Filled(turns, merge)) continue;
                    var l = hits[opened];
                    var r = hits[i];
                    var piece = new Piece { a = new Vector2(l.low, low), b = new Vector2(r.low, low), c = new Vector2(r.high, high), d = new Vector2(l.high, high) };
                    Pieces.Add(piece);
                    Outline(piece.a, piece.d, -1f);
                    Outline(piece.b, piece.c, 1f);
                }
            }
            // Level edges: outward is whichever side isn't filled.
            for (int i = 0; i < edges; i++)
            {
                Vector2 a = from[i], b = to[i];
                if (Mathf.Abs(a.y - b.y) > 1e-4f) continue;
                float x = (a.x + b.x) * 0.5f;
                bool above = Inside(from, to, x, a.y + 0.02f, merge), below = Inside(from, to, x, a.y - 0.02f, merge);
                if (above != below) Edges.Add(new Edge { a = a, b = b, outward = new Vector2(0f, above ? -1f : 1f) });
            }
        }

        void Outline(Vector2 a, Vector2 b, float side)
        {
            float dx = b.x - a.x, dy = b.y - a.y, length = Mathf.Sqrt(dx * dx + dy * dy);
            if (length > 1e-5f) Edges.Add(new Edge { a = a, b = b, outward = new Vector2(dy / length * side, -dx / length * side) });
        }

        static float XAt(Vector2 a, Vector2 b, float y) => a.x + (b.x - a.x) * (y - a.y) / (b.y - a.y);

        static bool Filled(int turns, bool merge) => merge ? turns != 0 : (turns & 1) != 0;

        static bool Inside(List<Vector2> from, List<Vector2> to, float x, float y, bool merge)
        {
            int turns = 0;
            for (int i = 0; i < from.Count; i++)
                if (from[i].y > y != to[i].y > y && XAt(from[i], to[i], y) > x) turns += merge ? (to[i].y > from[i].y ? 1 : -1) : 1;
            return Filled(turns, merge);
        }

        static bool Crossing(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out float y)
        {
            y = 0f;
            float rx = b.x - a.x, ry = b.y - a.y, sx = d.x - c.x, sy = d.y - c.y, cross = rx * sy - ry * sx;
            if (Mathf.Abs(cross) < 1e-6f) return false;
            float t = ((c.x - a.x) * sy - (c.y - a.y) * sx) / cross, u = ((c.x - a.x) * ry - (c.y - a.y) * rx) / cross;
            if (t <= 0f || t >= 1f || u <= 0f || u >= 1f) return false;
            y = a.y + ry * t;
            return true;
        }
    }
}

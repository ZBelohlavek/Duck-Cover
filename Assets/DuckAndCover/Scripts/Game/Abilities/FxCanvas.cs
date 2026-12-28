using System.Collections.Generic;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>The floor under a round area: its height at steps around the edge, so a rim follows slopes and steps.</summary>
    public class GroundPatch
    {
        public const int Steps = 48;
        const float TallestStep = 1.2f;

        public Vector3 center;
        public float radius;
        private readonly float[] heights = new float[Steps];

        public static GroundPatch Flat(Vector3 center, float radius)
        {
            GroundPatch patch = new GroundPatch { center = center, radius = radius };
            for (int i = 0; i < Steps; i++)
            {
                patch.heights[i] = center.y;
            }
            return patch;
        }

        public static GroundPatch Measure(Vector3 center, float radius)
        {
            GroundPatch patch = Flat(center, radius);
            for (int i = 0; i < Steps; i++)
            {
                float angle = i * 2f * Mathf.PI / Steps;
                Vector3 above = center + new Vector3(Mathf.Sin(angle) * radius, TallestStep, Mathf.Cos(angle) * radius);
                if (Physics.Raycast(above, Vector3.down, out RaycastHit hit, TallestStep * 2f, PhysicsWorld.GeometryMask, QueryTriggerInteraction.Ignore))
                {
                    patch.heights[i] = hit.point.y;
                }
            }
            return patch;
        }

        /// <summary>A point on the floor. The angle is in turns, clockwise from north.</summary>
        public Vector3 At(float turn, float distance, float lift)
        {
            float step = Mathf.Repeat(turn, 1f) * Steps;
            int i = Mathf.Min((int)step, Steps - 1);
            float edge = Mathf.Lerp(heights[i], heights[(i + 1) % Steps], step - i);
            float share = radius < .01f ? 0f : Mathf.Clamp01(distance / radius);
            float angle = turn * 2f * Mathf.PI;
            return new Vector3(center.x + Mathf.Sin(angle) * distance, Mathf.Lerp(center.y, edge, share) + lift, center.z + Mathf.Cos(angle) * distance);
        }
    }

    /// <summary>
    /// One mesh of coloured shapes, filled again every frame. <c>alpha</c> is how strong a shape is, and
    /// <c>cover</c> how much it hides what is behind it: 0 only adds light, 1 is paint. Paint shows on bright
    /// ground and light doesn't, so everything a player has to read has some cover and a dark line under it.
    /// </summary>
    public class FxCanvas
    {
        public static readonly Color Ink = new Color(.016f, .063f, .11f);
        const float Lift = .04f;
        const int MostVertices = 60000;

        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<Color32> colors = new List<Color32>();
        public readonly List<int> triangles = new List<int>();

        private readonly List<Vector3> path = new List<Vector3>();
        private readonly List<float> weights = new List<float>();
        private Vector3 eye;
        private Vector3 right = new Vector3(1f, 0f, 0f);
        private Vector3 up = new Vector3(0f, 1f, 0f);

        public Vector3 Eye => eye;
        public Vector3 Right => right;
        public Vector3 Up => up;

        public void Begin(Vector3 eyePosition, Quaternion eyeRotation)
        {
            eye = eyePosition;
            right = eyeRotation * Vector3.right;
            up = eyeRotation * Vector3.up;
            vertices.Clear();
            uvs.Clear();
            colors.Clear();
            triangles.Clear();
        }

        // ============================================================================
        // Shapes
        // Facing the eye, lying along a line, or flat on the floor.
        // ============================================================================

        public void Sprite(FxShape shape, Vector3 at, float size, float angle, Color color, float alpha, float cover)
        {
            Vector3 u = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * size;
            Vector3 w = (up * Mathf.Cos(angle) - right * Mathf.Sin(angle)) * size;
            Quad(at - u - w, at + u - w, at + u + w, at - u + w, shape, Tint(color, alpha, cover), Tint(color, alpha, cover));
        }

        /// <summary>A shape with its top toward <paramref name="way"/>, turned about that line to face the eye.</summary>
        public void Along(FxShape shape, Vector3 at, Vector3 way, float halfLength, float halfWidth, Color color, float alpha, float cover)
        {
            Vector3 side = Vector3.Cross(way, at - eye);
            if (side.sqrMagnitude < .000001f)
            {
                return;
            }
            Vector3 u = side.normalized * halfWidth;
            Vector3 w = way.normalized * halfLength;
            Color32 tint = Tint(color, alpha, cover);
            Quad(at - u - w, at + u - w, at + u + w, at - u + w, shape, tint, tint);
        }

        /// <summary>A shape lying on the floor with its top toward <paramref name="turn"/>.</summary>
        public void Flat(FxShape shape, Vector3 at, float turn, float halfWidth, float halfLength, Color color, float alpha, float cover)
        {
            float angle = turn * 2f * Mathf.PI;
            Vector3 w = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * halfLength;
            Vector3 u = new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle)) * halfWidth;
            Vector3 p = at + new Vector3(0f, Lift, 0f);
            Color32 tint = Tint(color, alpha, cover);
            Quad(p - u - w, p + u - w, p + u + w, p - u + w, shape, tint, tint);
        }

        public void Line(Vector3 a, Vector3 b, float halfWidth, Color color, float alphaA, float alphaB, float cover)
        {
            Vector3 side = Vector3.Cross(b - a, (a + b) * .5f - eye);
            if (side.sqrMagnitude < .0000001f)
            {
                return;
            }
            side = side.normalized * halfWidth;
            Quad(a - side, b - side, b + side, a + side, FxShape.Beam, Tint(color, alphaA, cover), Tint(color, alphaB, cover));
        }

        /// <summary>A streak that is strongest in the middle and runs out to nothing at both ends.</summary>
        public void Streak(Vector3 a, Vector3 b, float halfWidth, Color color, float alpha, float cover)
        {
            Vector3 middle = (a + b) * .5f;
            Line(middle, a, halfWidth, color, alpha, 0f, cover);
            Line(middle, b, halfWidth, color, alpha, 0f, cover);
        }

        /// <summary>One band through many points without seams. Each point's strength sets both its light and its width.</summary>
        public void Ribbon(List<Vector3> points, List<float> strengths, float halfWidth, Color color, float cover)
        {
            Vector3 sideA = Vector3.zero;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 before = points[Mathf.Max(0, i - 1)];
                Vector3 after = points[Mathf.Min(points.Count - 1, i + 1)];
                float strength = Mathf.Clamp01(strengths[i]);
                Vector3 side = Vector3.Cross(after - before, points[i] - eye).normalized * (halfWidth * (.25f + .75f * strength));
                if (i > 0)
                {
                    float was = Mathf.Clamp01(strengths[i - 1]);
                    Quad(points[i - 1] - sideA, points[i] - side, points[i] + side, points[i - 1] + sideA, FxShape.Beam, Tint(color, was, cover), Tint(color, strength, cover));
                }
                sideA = side;
            }
        }

        /// <summary>A bent band from a to b, pulled toward <paramref name="bend"/> on the way.</summary>
        public void Curve(Vector3 a, Vector3 bend, Vector3 b, float halfWidth, Color color, float alphaA, float alphaB, float cover)
        {
            const int Pieces = 16;
            path.Clear();
            weights.Clear();
            for (int i = 0; i <= Pieces; i++)
            {
                float t = (float)i / Pieces;
                path.Add(Vector3.Lerp(Vector3.Lerp(a, bend, t), Vector3.Lerp(bend, b, t), t));
                weights.Add(Mathf.Lerp(alphaA, alphaB, t));
            }
            Ribbon(path, weights, halfWidth, color, cover);
        }

        /// <summary>
        /// A band winding around an upright line, thin at both ends: from one radius and height to another, starting at
        /// <paramref name="turn"/> and going <paramref name="turns"/> times around.
        /// </summary>
        public void Swirl(Vector3 middle, float radiusA, float radiusB, float heightA, float heightB, float turn, float turns, float halfWidth, Color color, float alpha, float cover)
        {
            int pieces = Mathf.Max(6, Mathf.CeilToInt(Mathf.Abs(turns) * 30f));
            path.Clear();
            weights.Clear();
            for (int i = 0; i <= pieces; i++)
            {
                float t = (float)i / pieces;
                float angle = (turn + turns * t) * 2f * Mathf.PI;
                float far = Mathf.Lerp(radiusA, radiusB, t);
                path.Add(middle + new Vector3(Mathf.Sin(angle) * far, Mathf.Lerp(heightA, heightB, t), Mathf.Cos(angle) * far));
                weights.Add(Mathf.Sqrt(Mathf.Clamp01(Mathf.Sin(t * Mathf.PI))) * alpha);
            }
            Ribbon(path, weights, halfWidth, color, cover);
        }

        // The right half of a standing body: metres to the side and up from the feet.
        private static readonly float[] Half =
        {
            0f, 1.80f, .10f, 1.77f, .13f, 1.66f, .11f, 1.55f, .07f, 1.49f, .20f, 1.44f, .29f, 1.36f, .33f, 1.10f, .35f, .82f, .27f, .80f,
            .23f, 1.12f, .20f, .92f, .23f, .50f, .20f, .03f, .07f, .03f, .05f, .45f, 0f, .78f,
        };

        /// <summary>The outline of a body, facing the eye.</summary>
        public void Figure(Vector3 feet, float halfWidth, Color color, float alpha, float fill)
        {
            Color32 inside = Tint(color, fill, .7f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 2; i < Half.Length; i += 2)
                {
                    Vector3 a = feet + right * (side * Half[i - 2]) + new Vector3(0f, Half[i - 1], 0f);
                    Vector3 b = feet + right * (side * Half[i]) + new Vector3(0f, Half[i + 1], 0f);
                    Line(a, b, halfWidth * 2f, Ink, alpha * .5f, alpha * .5f, 1f);
                    Line(a, b, halfWidth, color, alpha, alpha, .9f);
                }
                Part(feet, side, 0f, .12f, 1.53f, .12f, 1.77f, inside);
                Part(feet, side, 0f, .21f, .85f, .25f, 1.43f, inside);
                Part(feet, side, .24f, .34f, .82f, .29f, 1.36f, inside);
                Part(feet, side, .05f, .20f, .04f, .22f, .85f, inside);
            }
        }

        void Part(Vector3 feet, int side, float inner, float low, float bottom, float high, float top, Color32 tint)
        {
            Vector3 u = right * side;
            Vector3 y0 = feet + new Vector3(0f, bottom, 0f);
            Vector3 y1 = feet + new Vector3(0f, top, 0f);
            Quad(y0 + u * inner, y0 + u * low, y1 + u * high, y1 + u * inner, FxShape.Solid, tint, tint);
        }

        /// <summary>A line with a dark edge, for shapes that must show against any background.</summary>
        public void InkLine(Vector3 a, Vector3 b, float halfWidth, Color color, float alpha)
        {
            Line(a, b, halfWidth * 1.9f, Ink, alpha * .6f, alpha * .6f, 1f);
            Line(a, b, halfWidth, color, alpha, alpha, .9f);
        }

        /// <summary>A flat-coloured four-sided panel, one strength at the bottom and one at the top.</summary>
        public void Panel(Vector3 a, Vector3 b, Vector3 topB, Vector3 topA, Color color, float bottom, float top, float cover)
        {
            Quad(a, topA, topB, b, FxShape.Solid, Tint(color, bottom, cover), Tint(color, top, cover));
        }

        // ============================================================================
        // Round areas on the floor
        // Angles are in turns, clockwise from north, like the clock a rim runs down on.
        // ============================================================================

        public void Arc(GroundPatch patch, float radius, float halfWidth, float from, float to, Color color, float alpha, float cover)
        {
            if (to - from < .001f || alpha <= 0f || radius <= 0f)
            {
                return;
            }
            int steps = Mathf.Max(1, Mathf.CeilToInt((to - from) * GroundPatch.Steps * (radius > 3f ? 2f : 1f)));
            Color32 tint = Tint(color, alpha, cover);
            float inner = Mathf.Max(0f, radius - halfWidth);
            Vector3 lowA = patch.At(from, inner, Lift);
            Vector3 highA = patch.At(from, radius + halfWidth, Lift);
            for (int i = 1; i <= steps; i++)
            {
                float turn = Mathf.Lerp(from, to, (float)i / steps);
                Vector3 lowB = patch.At(turn, inner, Lift);
                Vector3 highB = patch.At(turn, radius + halfWidth, Lift);
                Quad(lowA, lowB, highB, highA, FxShape.Beam, tint, tint);
                lowA = lowB;
                highA = highB;
            }
        }

        /// <summary>The same ring in dashes.</summary>
        public void Dashes(GroundPatch patch, float radius, float halfWidth, float from, float to, Color color, float alpha, float cover)
        {
            int count = Mathf.Max(8, Mathf.RoundToInt(2f * Mathf.PI * radius / .75f));
            for (int i = 0; i < count; i++)
            {
                Arc(patch, radius, halfWidth, Mathf.Max(from, (float)i / count), Mathf.Min(to, (i + .58f) / count), color, alpha, cover);
            }
        }

        /// <summary>A filled ring from one radius to another. Keep the middle weak, so legs stay visible.</summary>
        public void Fill(GroundPatch patch, float inner, float outer, Color color, float innerAlpha, float outerAlpha, float cover)
        {
            Color32 near = Tint(color, innerAlpha, cover);
            Color32 far = Tint(color, outerAlpha, cover);
            for (int i = 0; i < GroundPatch.Steps; i++)
            {
                float a = (float)i / GroundPatch.Steps;
                float b = (float)(i + 1) / GroundPatch.Steps;
                Quad(patch.At(a, inner, Lift), patch.At(a, outer, Lift), patch.At(b, outer, Lift), patch.At(b, inner, Lift), FxShape.Solid, near, far);
            }
        }

        /// <summary>A standing band of light around an area, strong at the floor and gone at the top.</summary>
        public void Curtain(GroundPatch patch, float radius, float height, Color color, float alpha, float cover)
        {
            Color32 low = Tint(color, alpha, cover);
            Color32 high = Tint(color, 0f, 0f);
            Vector3 rise = new Vector3(0f, height, 0f);
            for (int i = 0; i < GroundPatch.Steps; i++)
            {
                Vector3 a = patch.At((float)i / GroundPatch.Steps, radius, Lift);
                Vector3 b = patch.At((float)(i + 1) / GroundPatch.Steps, radius, Lift);
                Quad(a, a + rise, b + rise, b, FxShape.Solid, low, high);
            }
        }

        /// <summary>Teeth on the inside of a rim, pointing in.</summary>
        public void Teeth(GroundPatch patch, float radius, float size, Color color, float alpha)
        {
            int count = Mathf.Max(8, Mathf.RoundToInt(2f * Mathf.PI * radius / (size * 2.6f)));
            for (int i = 0; i < count; i++)
            {
                float turn = (i + .5f) / count;
                Flat(FxShape.Tooth, patch.At(turn, radius - size * .95f, 0f), turn + .5f, size * .80f, size * 1.05f, Ink, alpha * .6f, 1f);
                Flat(FxShape.Tooth, patch.At(turn, radius - size * .85f, .004f), turn + .5f, size * .56f, size * .80f, color, alpha, 1f);
            }
        }

        // ============================================================================
        // The mesh
        // ============================================================================

        /// <summary>The colour of a vertex. Strength is a share of the light, and the shader reads colours as sRGB.</summary>
        public static Color32 Tint(Color color, float alpha, float cover)
        {
            float strength = Mathf.Clamp01(alpha);
            float level = Mathf.Pow(strength, 1f / 2.2f);
            return new Color(color.r * level, color.g * level, color.b * level, strength * Mathf.Clamp01(cover));
        }

        /// <summary>a and b are the bottom of the shape. d and a get the first colour, b and c the second.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, FxShape shape, Color32 start, Color32 end)
        {
            if (vertices.Count > MostVertices || (start.a == 0 && end.a == 0 && start.r + start.g + start.b + end.r + end.g + end.b == 0))
            {
                return;
            }
            int first = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            // Solid and beam cells are sampled well inside, so nothing bleeds in along a strip.
            bool strip = shape == FxShape.Solid || shape == FxShape.Beam;
            float insetX = strip ? .4f : .01f;
            float insetY = shape == FxShape.Solid ? .4f : .01f;
            int cell = (int)shape;
            float left = (float)(cell % FxShapes.Columns) / FxShapes.Columns;
            float bottom = (float)(cell / FxShapes.Columns) / FxShapes.Rows;
            float x0 = left + insetX / FxShapes.Columns;
            float x1 = left + (1f - insetX) / FxShapes.Columns;
            float y0 = bottom + insetY / FxShapes.Rows;
            float y1 = bottom + (1f - insetY) / FxShapes.Rows;
            uvs.Add(new Vector2(x0, y0));
            uvs.Add(new Vector2(x1, y0));
            uvs.Add(new Vector2(x1, y1));
            uvs.Add(new Vector2(x0, y1));
            colors.Add(start);
            colors.Add(end);
            colors.Add(end);
            colors.Add(start);
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }

        public void Write(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            // The shapes are all over the map: never cull them.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(20000f, 20000f, 20000f));
        }
    }
}

using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>The shapes ability effects are made of. The order is their place in the sheet.</summary>
    public enum FxShape
    {
        Soft, Solid, Beam, Puff, Plus, Flame, Glint, Bat,
        Leaf, Shard, Drop, Mute, Mark, Shield, Chevron, Hidden,
        Mushroom, Star, Broken, Skull, Tooth, Blaze, Slashed, Wing,
        Chunk, Spore,
    }

    /// <summary>Draws the sheet of shapes in code, once. Each cell is a mask: white where the shape is.</summary>
    public static class FxShapes
    {
        public const int Columns = 8;
        public const int Rows = 4;
        const int Cell = 128;
        // Shapes stay this far inside their cell, so the smaller mip levels don't mix neighbours.
        const float Margin = 1.12f;

        static readonly float[] BatOutline =
        {
            0f, .12f, .08f, .34f, .14f, .14f, .34f, .30f, .62f, .46f, .98f, .30f, .80f, .10f, .74f, -.16f,
            .56f, -.04f, .40f, -.28f, .22f, -.12f, 0f, -.46f,
        };
        static readonly float[] LeafOutline = { 0f, .95f, .30f, .55f, .42f, .10f, .30f, -.40f, .06f, -.70f, .05f, -.95f };
        static readonly float[] ShardOutline = { 0f, .95f, .26f, .1f, .12f, -.7f, 0f, -.95f };
        static readonly float[] ShieldOutline = { 0f, .88f, .35f, .72f, .72f, .66f, .70f, .05f, .48f, -.46f, 0f, -.90f };
        static readonly float[] ChevronOutline = { 0f, .62f, .86f, -.16f, .86f, -.62f, 0f, .14f };
        static readonly float[] CapOutline = { 0f, .80f, .34f, .72f, .66f, .46f, .84f, .10f, .80f, -.06f, .40f, -.14f, 0f, -.16f };
        static readonly float[] StemOutline = { 0f, -.05f, .20f, -.05f, .20f, -.45f, .30f, -.78f, 0f, -.84f };
        static readonly float[] ToothOutline = { 0f, .95f, .80f, -.95f, 0f, -.95f };

        public static Texture2D Build()
        {
            int width = Columns * Cell;
            int height = Rows * Cell;
            Color[] pixels = new Color[width * height];
            int count = System.Enum.GetValues(typeof(FxShape)).Length;
            for (int i = 0; i < count; i++)
            {
                int left = (i % Columns) * Cell;
                int bottom = (i / Columns) * Cell;
                for (int y = 0; y < Cell; y++)
                {
                    for (int x = 0; x < Cell; x++)
                    {
                        float u = ((x + .5f) / Cell * 2f - 1f) * Margin;
                        float v = ((y + .5f) / Cell * 2f - 1f) * Margin;
                        float mask = Mathf.Clamp01(Mask((FxShape)i, u, v));
                        pixels[(bottom + y) * width + left + x] = new Color(mask, mask, mask, 1f);
                    }
                }
            }
            Texture2D sheet = new Texture2D(width, height, TextureFormat.RGBA32, true, true);
            sheet.name = "Ability shapes";
            sheet.wrapMode = TextureWrapMode.Clamp;
            sheet.filterMode = FilterMode.Bilinear;
            sheet.SetPixels(pixels);
            sheet.Apply(true);
            return sheet;
        }

        static float Mask(FxShape shape, float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float side = Mathf.Abs(x);
            switch (shape)
            {
                case FxShape.Soft:
                {
                    float s = Mathf.Clamp01(1f - r);
                    return s * s * (3f - 2f * s);
                }
                case FxShape.Solid:
                    return 1f;
                case FxShape.Beam:
                    return Edge(.62f - Mathf.Abs(y), .30f);
                case FxShape.Puff:
                {
                    float lumps = .5f * Noise(x * 2.2f + 7f, y * 2.2f) + .5f * Noise(x * 4.6f, y * 4.6f + 3f);
                    return Edge(.98f - r - .55f * lumps, .30f) * (.55f + .45f * lumps);
                }
                case FxShape.Plus:
                    return Edge(Mathf.Max(Box(x, y, .26f, .80f), Box(x, y, .80f, .26f)), .04f);
                case FxShape.Flame:
                {
                    // Wide and round at the bottom, a leaning tongue at the top.
                    float up = (y + .95f) / 1.9f;
                    float lean = .16f * Mathf.Sin(up * 4.2f) * up;
                    float half = up < 0f || up > 1f ? -1f : .62f * Mathf.Sin(Mathf.PI * Mathf.Pow(up, .55f)) * (1f - .25f * up);
                    return Edge(half - Mathf.Abs(x - lean), .16f);
                }
                case FxShape.Glint:
                    return Edge(.95f - Mathf.Pow(Mathf.Sqrt(side) + Mathf.Sqrt(Mathf.Abs(y)), 2f), .16f);
                case FxShape.Bat:
                    return Edge(Inside(BatOutline, side, y), .04f);
                case FxShape.Leaf:
                    return Edge(Inside(LeafOutline, side, y), .05f) * (side < .025f ? .45f : 1f);
                case FxShape.Shard:
                    return Edge(Inside(ShardOutline, side, y), .05f) * (x < 0f ? 1f : .72f);
                case FxShape.Drop:
                {
                    float round = .52f - Mathf.Sqrt(x * x + (y + .32f) * (y + .32f));
                    float tip = y > -.32f ? .50f * (1f - (y + .32f) / 1.24f) - side : -1f;
                    return Edge(Mathf.Max(round, tip), .05f);
                }
                case FxShape.Mute:
                {
                    // A speech bubble with a stroke through it.
                    float outline = .085f - Mathf.Abs(Box(x, y - .12f, .78f, .52f));
                    float tail = Mathf.Min(Mathf.Min(x + .42f, .02f - x - .5f * (y + .4f)), Mathf.Min(-.40f - y, y + .86f));
                    float gap = Mathf.Abs(x * .78f - y * .62f + .02f);
                    float body = Mathf.Min(Mathf.Max(outline, tail), gap - .22f);
                    return Edge(Mathf.Max(body, Mathf.Min(.10f - gap, .98f - r)), .04f);
                }
                case FxShape.Mark:
                {
                    float corner = Mathf.Min(.09f - Mathf.Abs(Mathf.Max(side, Mathf.Abs(y)) - .80f), Mathf.Min(side, Mathf.Abs(y)) - .38f);
                    float diamond = .36f - (side + Mathf.Abs(y));
                    return Edge(Mathf.Max(corner, diamond), .04f);
                }
                case FxShape.Shield:
                    return Edge(Inside(ShieldOutline, side, y), .04f);
                case FxShape.Chevron:
                    return Edge(Inside(ChevronOutline, side, y), .05f);
                case FxShape.Hidden:
                {
                    // An eye with a stroke through it.
                    float lid = .56f - Mathf.Abs(y) - .62f * x * x;
                    float rim = .09f - Mathf.Abs(lid);
                    float pupil = .24f - r;
                    float gap = Mathf.Abs(x * .78f - y * .62f);
                    float eye = Mathf.Min(Mathf.Max(rim, pupil), gap - .20f);
                    return Edge(Mathf.Max(eye, Mathf.Min(.09f - gap, .95f - r)), .04f);
                }
                case FxShape.Mushroom:
                {
                    float cap = Inside(CapOutline, side, y);
                    float spots = Mathf.Min(Mathf.Sqrt(x * x + (y - .46f) * (y - .46f)) - .15f, Mathf.Sqrt((side - .46f) * (side - .46f) + (y - .14f) * (y - .14f)) - .12f);
                    return Edge(Mathf.Max(Mathf.Min(cap, spots), Inside(StemOutline, side, y)), .04f);
                }
                case FxShape.Star:
                {
                    float around = Mathf.Repeat(Mathf.Atan2(x, y) / (2f * Mathf.PI) * 5f + .5f, 1f) - .5f;
                    return Edge(Mathf.Lerp(.92f, .40f, Mathf.Abs(around) * 2f) - r, .05f);
                }
                case FxShape.Broken:
                {
                    float crack = Mathf.Abs(x - .16f * (Mathf.Abs(Mathf.Repeat(y * 1.7f, 2f) - 1f) * 2f - 1f));
                    return Edge(Mathf.Min(Inside(ShieldOutline, side, y), crack - .10f), .04f);
                }
                case FxShape.Skull:
                {
                    float head = .66f - Mathf.Sqrt(x * x + (y - .2f) * (y - .2f));
                    float jaw = Box(x, y + .55f, .36f, .28f);
                    float eyes = Mathf.Sqrt((side - .27f) * (side - .27f) + (y - .1f) * (y - .1f)) - .18f;
                    float teeth = y < -.45f ? Mathf.Abs(side - .13f) - .035f : 1f;
                    return Edge(Mathf.Min(Mathf.Max(head, jaw), Mathf.Min(eyes, teeth)), .04f);
                }
                case FxShape.Blaze:
                {
                    // A clump of fire: tongues of different heights on one base, all pulled the same way at the top.
                    float up = (y + .92f) / 1.84f;
                    float pulled = x + .16f * Mathf.Sin(up * 5f + 1.2f) * up - .10f * up * up;
                    float inside = Tongue(pulled, up, -.58f, .20f, .42f);
                    inside = Mathf.Max(inside, Tongue(pulled, up, -.30f, .24f, .78f));
                    inside = Mathf.Max(inside, Tongue(pulled, up, .04f, .28f, 1f));
                    inside = Mathf.Max(inside, Tongue(pulled, up, .36f, .22f, .66f));
                    inside = Mathf.Max(inside, Tongue(pulled, up, .62f, .17f, .36f));
                    return Edge(inside, .10f) * Mathf.Clamp01(up * 6f);
                }
                case FxShape.Slashed:
                {
                    // A circle with a stroke through it: an ability that can't be used.
                    float ring = .10f - Mathf.Abs(r - .70f);
                    float stroke = Mathf.Min(.10f - Mathf.Abs(x * .78f - y * .62f), 1.02f - r);
                    return Edge(Mathf.Max(ring, stroke), .05f);
                }
                case FxShape.Wing:
                {
                    // The skin of a bat's wings, between the arm along the top and the three fingers.
                    float skin = Mathf.Min(Inside(BatOutline, side, y) - .045f, side - .17f);
                    float finger = Mathf.Min(Stroke(side, y, .34f, .30f, .40f, -.28f), Stroke(side, y, .62f, .46f, .74f, -.16f));
                    return Edge(Mathf.Min(skin, finger - .028f), .05f) * Mathf.Lerp(1f, .55f, side);
                }
                case FxShape.Chunk:
                {
                    // A lump of stone with a lit top, a side and a dark foot.
                    float angle = Mathf.Atan2(y, x);
                    float edge = .74f + .12f * Mathf.Sin(angle * 3f + .7f) + .08f * Mathf.Sin(angle * 5f + 2f);
                    float facet = y > .18f + x * .35f ? 1f : x > -.05f + y * .3f ? .62f : .80f;
                    return Edge(edge - r, .05f) * facet;
                }
                case FxShape.Spore:
                {
                    // A lumpy ball with dark pits.
                    float around = Mathf.Repeat(Mathf.Atan2(x, y) / (2f * Mathf.PI) * 11f, 1f) - .5f;
                    float ball = Mathf.Lerp(.92f, .74f, Mathf.Abs(around) * 2f) - r;
                    float pits = Mathf.Min(Pit(x, y, -.26f, .24f, .17f), Pit(x, y, .28f, .30f, .13f));
                    pits = Mathf.Min(pits, Mathf.Min(Pit(x, y, .10f, -.18f, .19f), Pit(x, y, -.36f, -.28f, .12f)));
                    return Edge(ball, .05f) * (pits < 0f ? .35f : 1f - .3f * r);
                }
                case FxShape.Tooth:
                    return Edge(Inside(ToothOutline, side, y), .05f);
            }
            return 0f;
        }

        /// <summary>One tongue of fire: round at the foot, a thin tip at its own height.</summary>
        static float Tongue(float x, float up, float middle, float half, float height)
        {
            float t = up / height;
            if (t < 0f || t > 1f)
            {
                return -1f;
            }
            return half * Mathf.Pow(1f - t, .85f) * Mathf.Clamp01(.20f + t * 4f) * 1.15f - Mathf.Abs(x - middle);
        }

        static float Pit(float x, float y, float atX, float atY, float radius)
        {
            return Mathf.Sqrt((x - atX) * (x - atX) + (y - atY) * (y - atY)) - radius;
        }

        /// <summary>How far a point is from the line between two others.</summary>
        static float Stroke(float x, float y, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax;
            float dy = by - ay;
            float t = Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy));
            float ex = x - ax - dx * t;
            float ey = y - ay - dy * t;
            return Mathf.Sqrt(ex * ex + ey * ey);
        }

        static float Edge(float inside, float soft)
        {
            float t = Mathf.Clamp01(inside / soft + .5f);
            return t * t * (3f - 2f * t);
        }

        static float Box(float x, float y, float halfWidth, float halfHeight)
        {
            return Mathf.Min(halfWidth - Mathf.Abs(x), halfHeight - Mathf.Abs(y));
        }

        /// <summary>How far a point is inside the right half of a mirrored outline (below 0 is outside).</summary>
        static float Inside(float[] half, float x, float y)
        {
            int count = half.Length / 2;
            float nearest = 10f;
            bool inside = false;
            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                float ax = half[i * 2];
                float ay = half[i * 2 + 1];
                float bx = half[j * 2];
                float by = half[j * 2 + 1];
                if ((ay > y) != (by > y) && x < (bx - ax) * (y - ay) / (by - ay) + ax)
                {
                    inside = !inside;
                }
                // The line down the middle is where the two halves meet, not an edge.
                if (j == 0)
                {
                    continue;
                }
                float dx = bx - ax;
                float dy = by - ay;
                float t = Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy));
                float ex = x - ax - dx * t;
                float ey = y - ay - dy * t;
                nearest = Mathf.Min(nearest, Mathf.Sqrt(ex * ex + ey * ey));
            }
            return inside ? nearest : -nearest;
        }

        static float Noise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float low = Mathf.Lerp(Random01(ix, iy), Random01(ix + 1, iy), fx);
            float high = Mathf.Lerp(Random01(ix, iy + 1), Random01(ix + 1, iy + 1), fx);
            return Mathf.Lerp(low, high, fy);
        }

        /// <summary>The same number from 0 to 1 for the same pair, every time.</summary>
        public static float Random01(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + (uint)b * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }
    }
}

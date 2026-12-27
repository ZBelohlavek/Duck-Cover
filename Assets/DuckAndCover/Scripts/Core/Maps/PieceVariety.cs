using System;
using System.Collections.Generic;

namespace DuckAndCover.Core
{
    /// <summary>How one placed piece differs from the others of its group.</summary>
    public struct PieceLook
    {
        /// <summary>Which model, paint coat and bend, from 0.</summary>
        public int shape, coat, bend;
        /// <summary>Quarter turns, 0 to 3 (only 0 and 2 for pieces longer than they are deep).</summary>
        public int turn;
        public bool mirror;
    }

    /// <summary>
    /// Chooses looks for the walls and cover of a map so pieces standing near each other never match. Each
    /// new piece looks at the ones already placed within <see cref="Reach"/> metres, in its own run or any
    /// other, and takes the model, paint coat, turn and bend least like them. Ties are settled by where the
    /// piece stands, so a map looks the same on every machine and every time. Drawing only: no rule reads it.
    /// </summary>
    public class PieceVariety
    {
        public const float Reach = 14f;

        struct Placed
        {
            public string group;
            public float x, z;
            public PieceLook look;
        }

        readonly List<Placed> placed = new List<Placed>();
        readonly int seed;

        public PieceVariety(int seed) { this.seed = seed; }

        /// <summary>
        /// The look for a piece of <paramref name="group"/> (pieces that can stand in for each other) at a place on the map.
        /// </summary>
        public PieceLook Next(string group, float x, float z, int shapes, int coats, int bends, bool quarterTurns)
        {
            var near = new List<Placed>();
            foreach (var p in placed)
                if (p.group == group && Distance(p, x, z) < Reach) near.Add(p);

            var best = new PieceLook();
            float bestCost = float.MaxValue;
            for (int shape = 0; shape < Math.Max(1, shapes); shape++)
            for (int coat = 0; coat < Math.Max(1, coats); coat++)
            {
                float cost = 0.35f * Hash(x, z, 1 + shape * 16 + coat);
                foreach (var p in near)
                {
                    bool sameShape = p.look.shape == shape, sameCoat = p.look.coat == coat;
                    if (!sameShape && !sameCoat) continue;
                    float close = 1f - Distance(p, x, z) / Reach;
                    cost += close * close * ((sameShape ? 1f : 0f) + (sameCoat ? 0.7f : 0f) + (sameShape && sameCoat ? 3f : 0f));
                }
                if (cost >= bestCost) continue;
                bestCost = cost;
                best.shape = shape;
                best.coat = coat;
            }

            // Then how it stands: unlike the nearby copies of the same model.
            bestCost = float.MaxValue;
            var chosen = best;
            for (int turn = 0; turn < 4; turn += quarterTurns ? 1 : 2)
            for (int mirror = 0; mirror < 2; mirror++)
            for (int bend = 0; bend < Math.Max(1, bends); bend++)
            {
                float cost = 0.35f * Hash(x, z, 1000 + turn * 64 + mirror * 32 + bend);
                foreach (var p in near)
                {
                    if (p.look.shape != best.shape) continue;
                    float close = 1f - Distance(p, x, z) / Reach;
                    bool same = p.look.turn == turn && p.look.mirror == (mirror == 1);
                    cost += close * close * ((same ? 1f : 0f) + (p.look.bend == bend ? 0.6f : 0f));
                }
                if (cost >= bestCost) continue;
                bestCost = cost;
                chosen.turn = turn;
                chosen.mirror = mirror == 1;
                chosen.bend = bend;
            }
            placed.Add(new Placed { group = group, x = x, z = z, look = chosen });
            return chosen;
        }

        static float Distance(Placed p, float x, float z)
        {
            float dx = p.x - x, dz = p.z - z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>0 to 1 from a place (to the nearest 10 cm), the map's seed and a salt.</summary>
        public float Hash(float x, float z, int salt)
        {
            unchecked
            {
                uint h = (uint)(int)Math.Floor(x * 10f + 0.5f) * 73856093u ^ (uint)(int)Math.Floor(z * 10f + 0.5f) * 19349663u
                    ^ (uint)salt * 83492791u ^ (uint)seed * 2654435761u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffff) / 65536f;
            }
        }

        /// <summary>
        /// Moves a point of a piece a little, so two copies of a model have stones and leaves of different
        /// sizes in different places. Bend 0 is the model as made. The point never moves out of the piece's
        /// box, the foot stays on the floor, and at full <paramref name="strength"/> the top sinks by at most
        /// 4.5% and the faces draw in by at most 6%. <paramref name="half"/> is half the box's length and depth
        /// (x, z) and its full height (y); the origin is the floor centre.
        /// </summary>
        public static Vec3 Bend(Vec3 p, Vec3 half, int bend, float strength)
        {
            if (bend <= 0 || strength <= 0f) return p;
            float u = p.x / Math.Max(0.01f, half.x), v = p.y / Math.Max(0.01f, half.y), w = p.z / Math.Max(0.01f, half.z);
            float a = bend * 2.399f, b = bend * 4.13f + 1f, c = bend * 1.71f + 2f;
            float inX = Math.Max(0f, 1f - u * u), inY = Math.Max(0f, 4f * v * (1f - v));
            float along = 0.10f * inX * Sin(2.1f * u + 1.9f * v + a);
            float up = 0.045f * inY * Sin(2.6f * u + b);
            float sink = 0.045f * (0.5f + 0.5f * Sin(2.3f * u + 0.8f * w + c));
            float draw = 0.06f * (0.5f + 0.5f * Sin(2.7f * u + 2.4f * v + b));
            return new Vec3(
                p.x + half.x * along * strength,
                p.y * (1f - sink * strength) + half.y * up * strength * (1f - 0.5f * v),
                p.z * (1f - draw * strength));
        }

        static float Sin(float v) => (float)Math.Sin(v);
    }
}

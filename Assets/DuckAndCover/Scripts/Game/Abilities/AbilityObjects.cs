using DuckAndCover.Core;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>
    /// Things abilities leave in the world, drawn every frame from the server's copy: fires, healing areas,
    /// shields, walls, the drone and the blood aura.
    /// </summary>
    public class AbilityObjects
    {
        const float OpenSeconds = .22f;
        const float WeakShare = .35f;
        static readonly Color Warning = new Color(1f, .77f, .25f);

        /// <summary>One placed object as it is drawn now. Its clock runs on between state copies.</summary>
        public class Shown
        {
            public ObjectState state;
            public AbilityLook look;
            public bool friend;
            /// <summary>The local player holds it, right in front of their eyes.</summary>
            public bool mine;
            public Vector3 position;
            public Quaternion facing;
            public GroundPatch patch;
            public float age;
            public float left;
            /// <summary>1 the moment it is hit, gone soon after.</summary>
            public float struck;
        }

        private readonly AbilityView view;
        private readonly FxCanvas fx;

        public AbilityObjects(AbilityView view, FxCanvas fx)
        {
            this.view = view;
            this.fx = fx;
        }

        public void Draw(Shown s)
        {
            switch (s.look.style)
            {
                case "fire":
                    Fire(s);
                    break;
                case "heal":
                    HealArea(s, false);
                    break;
                case "bloom":
                    HealArea(s, true);
                    break;
                case "aura":
                    Aura(s);
                    break;
                case "shield":
                    Wall(s, false);
                    break;
                case "wall":
                    Wall(s, true);
                    break;
                case "drone":
                    Drone(s);
                    break;
            }
        }

        static float Rand(int a, int b)
        {
            return FxShapes.Random01(a, b);
        }

        /// <summary>The share of its time that is left.</summary>
        static float TimeLeft(Shown s)
        {
            return s.state.def.lifetime <= 0f ? 1f : Mathf.Clamp01(s.left / s.state.def.lifetime);
        }

        static float Opening(Shown s)
        {
            float t = 1f - Mathf.Clamp01(s.age / OpenSeconds);
            return 1f - t * t;
        }

        // ============================================================================
        // Areas on the floor
        // ============================================================================

        void Fire(Shown s)
        {
            float radius = s.state.radius * Opening(s);
            float ending = s.state.def.lifetime <= 0f ? 1f : Mathf.Clamp01(s.left / .3f);
            Color deep = new Color(.68f, .22f, .12f);
            // Scorched ground with embers still glowing in it. It lies flat, so legs stay clear in the middle.
            fx.Fill(s.patch, 0f, radius, FxCanvas.Ink, .58f * ending, .40f * ending, 1f);
            for (int i = 0; i < 9; i++)
            {
                fx.Flat(FxShape.Puff, s.patch.At(i * .381966f, radius * Mathf.Sqrt(i / 9f) * .75f, .003f), Rand(i, 70), radius * .28f, radius * .28f, i % 3 == 0 ? deep : FxCanvas.Ink, .55f * ending, 1f);
            }
            fx.Fill(s.patch, radius * .45f, radius, deep, .05f, .55f * ending, .9f);
            float glow = (.80f + .12f * Mathf.Sin(s.age * 7f)) * ending;
            fx.Flat(FxShape.Soft, s.patch.center, 0f, radius * .55f, radius * .55f, deep, glow, .6f);
            fx.Flat(FxShape.Soft, s.patch.center, 0f, radius * .28f, radius * .28f, s.look.main, glow * .9f, .3f);
            Embers(s, radius, ending);
            AbilityCasts.Rim(fx, s.patch, radius, s.friend, true, TimeLeft(s), s.look.main, 1f);
            if (s.look.prop != "")
            {
                view.ShowProp(s, s.look.prop, s.position, Quaternion.Euler(0f, s.state.id * 77f, 90f), 1.3f);
                Smoke(s, ending);
            }
            // Clumps of fire crowd the edge, tall at the back of the shape and at the front alike; a few low ones burn inside.
            int around = Mathf.Clamp(Mathf.RoundToInt(radius * 5f), 8, 30);
            for (int i = 0; i < around; i++)
            {
                float turn = (i + .7f * Rand(i, 1)) / around;
                Blaze(s, i, turn, radius * (.86f + .07f * Rand(i, 2)), (.26f + .30f * Rand(i, 3)) * ending);
            }
            int within = around / 3;
            for (int i = 0; i < within; i++)
            {
                Blaze(s, i + 50, (i + Rand(i, 4)) / within, radius * (.40f + .28f * Rand(i, 8)), (.20f + .14f * Rand(i, 9)) * ending);
            }
            for (int i = 0; i < 16; i++)
            {
                float t = Mathf.Repeat(s.age * .7f + Rand(i, 5), 1f);
                Vector3 at = s.patch.At(Rand(i, 6) + t * .05f, radius * Mathf.Sqrt(Rand(i, 7)), .3f + 2f * t);
                fx.Sprite(FxShape.Soft, at, .05f, 0f, s.look.second, (1f - t) * ending, .5f);
            }
        }

        /// <summary>One clump of fire. Two mirrored pictures of it fade into each other, so it never stands still.</summary>
        void Blaze(Shown s, int i, float turn, float distance, float tall)
        {
            Color outer = new Color(1f, .36f, .08f);
            Color hot = new Color(1f, .82f, .38f);
            Vector3 up = new Vector3(.12f * Mathf.Sin(s.age * 4f + i), 1f, 0f);
            for (int k = 0; k < 2; k++)
            {
                float beat = Mathf.Repeat(s.age * (1.7f + .6f * Rand(i, 11)) + Rand(i, 12) + k * .5f, 1f);
                float alpha = Mathf.Sin(beat * Mathf.PI);
                float high = tall * (.75f + .45f * beat);
                float wide = tall * 1.25f * (k == 0 ? 1f : -1f);
                Vector3 at = s.patch.At(turn, distance, high * .90f);
                fx.Along(FxShape.Blaze, at, up, high, wide, outer, alpha, .85f);
                fx.Along(FxShape.Blaze, at - new Vector3(0f, high * .20f, 0f), up, high * .74f, wide * .80f, s.look.main, alpha, .75f);
                fx.Along(FxShape.Blaze, at - new Vector3(0f, high * .42f, 0f), up, high * .44f, wide * .46f, hot, alpha, .5f);
            }
        }

        /// <summary>Glowing cracks running out from the middle.</summary>
        void Embers(Shown s, float radius, float ending)
        {
            const int Cracks = 13;
            for (int i = 0; i < Cracks; i++)
            {
                float turn = (i + .6f * Rand(i, 61)) / Cracks;
                float reach = radius * (.45f + .40f * Rand(i, 62));
                float alpha = (.55f + .30f * Mathf.Sin(s.age * 5f + i * 2f)) * ending;
                Vector3 before = s.patch.At(turn, radius * .10f, .045f);
                for (int k = 1; k <= 5; k++)
                {
                    float share = k / 5f;
                    Vector3 now = s.patch.At(turn + (Rand(i, 62 + k) - .5f) * .06f, reach * share, .045f);
                    fx.Line(before, now, .05f * (1.3f - share), s.look.main, alpha * (1.15f - share), alpha * (.95f - share), .5f);
                    before = now;
                }
            }
        }

        /// <summary>A thin plume off the spent canister.</summary>
        void Smoke(Shown s, float ending)
        {
            Color grey = new Color(.46f, .42f, .42f);
            for (int i = 0; i < 7; i++)
            {
                float t = Mathf.Repeat(s.age * .45f + i / 7f, 1f);
                Vector3 at = s.position + new Vector3(.25f * Mathf.Sin(t * 4f + s.age), .2f + 1.7f * t, .10f * Mathf.Sin(t * 6f));
                fx.Sprite(FxShape.Puff, at, .10f + .26f * t, t * 2f + i, grey, .42f * Mathf.Sin(t * Mathf.PI) * ending, .8f);
            }
        }

        void HealArea(Shown s, bool fungus)
        {
            float radius = s.state.radius * Opening(s);
            float ending = Mathf.Clamp01(s.left / .3f);
            float dim = s.friend ? 1f : .6f;
            fx.Fill(s.patch, 0f, radius, s.look.main, .05f, .30f * ending, .85f);
            AbilityCasts.Rim(fx, s.patch, radius, s.friend, false, TimeLeft(s), s.look.main, 1f);
            if (s.state.def.interval > 0f)
            {
                // A soft ring goes out with every pulse of healing.
                float beat = Mathf.Repeat(s.age / s.state.def.interval * .5f, 1f);
                fx.Arc(s.patch, radius * beat, .10f, 0f, 1f, AbilityLooks.Heal, (1f - beat) * .8f * ending * dim, .8f);
            }
            if (fungus)
            {
                Roots(s, radius, ending);
            }
            // Healing is always green crosses going up, whoever does it.
            for (int i = 0; i < 14; i++)
            {
                float t = Mathf.Repeat(s.age * .55f + Rand(i, 11), 1f);
                float far = radius * (.25f + .65f * Mathf.Sqrt(Rand(i, 12)));
                Vector3 at = s.patch.At(Rand(i, 13), far, .15f + 1.7f * t);
                float alpha = Mathf.Sin(t * Mathf.PI) * ending * dim;
                fx.Sprite(FxShape.Plus, at, .20f, 0f, FxCanvas.Ink, alpha * .5f, 1f);
                fx.Sprite(FxShape.Plus, at, .15f, 0f, AbilityLooks.Heal, alpha, 1f);
            }
            float pop = Opening(s) * (1f + .05f * Mathf.Sin(s.age * 6f));
            view.ShowProp(s, s.look.prop, s.position, Quaternion.identity, pop);
        }

        /// <summary>Threads under Bloom Cap, with small mushrooms where they reach the edge.</summary>
        void Roots(Shown s, float radius, float ending)
        {
            const int Threads = 9;
            for (int i = 0; i < Threads; i++)
            {
                float turn = (i + .5f * Rand(i, 21)) / Threads;
                Vector3 before = s.patch.At(turn, .25f, .05f);
                for (int k = 1; k <= 4; k++)
                {
                    Vector3 now = s.patch.At(turn + (Rand(i, 22 + k) - .5f) * .07f, radius * .84f * k / 4f, .05f);
                    fx.Line(before, now, .06f * (1.2f - k * .2f), s.look.second, .75f * ending, .75f * ending, .9f);
                    before = now;
                }
                float grown = Mathf.Clamp01((s.age - .1f - .03f * i) / .2f) * ending;
                float size = (.20f + .10f * Rand(i, 30)) * grown;
                fx.Sprite(FxShape.Mushroom, before + new Vector3(0f, size * .8f, 0f), size * 1.15f, 0f, FxCanvas.Ink, .6f * grown, 1f);
                fx.Sprite(FxShape.Mushroom, before + new Vector3(0f, size * .8f, 0f), size, 0f, s.look.main, grown, 1f);
            }
        }

        void Aura(Shown s)
        {
            float radius = s.state.radius * Opening(s);
            fx.Fill(s.patch, radius * .3f, radius, s.look.main, 0f, .38f, .9f);
            AbilityCasts.Rim(fx, s.patch, radius, s.friend, true, TimeLeft(s), s.look.main, 1f);
            // Blood spiralling in to him: this one takes, it doesn't give.
            for (int i = 0; i < 26; i++)
            {
                float t = Mathf.Repeat(s.age * .8f + Rand(i, 41), 1f);
                float far = radius * (1f - t * .85f);
                Vector3 at = s.patch.At(Rand(i, 42) + t * .35f, far, .25f + t * .9f);
                Vector3 next = s.patch.At(Rand(i, 42) + t * .35f + .02f, far * .93f, .25f + t * .93f);
                fx.Along(FxShape.Drop, at, at - next, .19f, .10f, s.look.main, Mathf.Sin(t * Mathf.PI), 1f);
            }
        }

        // ============================================================================
        // Shields and walls
        // Bulwark's shield rides on his arm; his wall stands on its own between two posts.
        // ============================================================================

        void Wall(Shown s, bool standing)
        {
            ObjectDef def = s.state.def;
            float width = def.width;
            if (def.expandTime > 0f && s.age < def.expandTime)
            {
                width *= Mathf.Lerp(def.expandFrom, 1f, s.age / def.expandTime);
            }
            float rise = standing ? Mathf.Clamp01(s.age / .18f) : 1f;
            float height = def.height * rise;
            Vector3 side = s.facing * new Vector3(width * .5f, 0f, 0f);
            Vector3 up = new Vector3(0f, height, 0f);
            Vector3 low = new Vector3(0f, standing ? .05f : .12f, 0f);
            Vector3 a = s.position - side + low;
            Vector3 b = s.position + side + low;
            Vector3 topA = s.position - side + up;
            Vector3 topB = s.position + side + up;

            Color team = s.friend ? AbilityLooks.Friend : AbilityLooks.Foe;
            float health = def.health <= 0f ? 1f : Mathf.Clamp01(s.state.health / def.health);
            // A nearly broken shield flickers amber.
            bool weak = health < WeakShare;
            float shake = weak ? .75f + .25f * Mathf.Sin(s.age * 31f) : 1f;
            Color glass = weak ? Color.Lerp(team, Warning, .5f) : team;

            // Behind it a player sees through; in front of it an enemy sees something shut.
            float solid = s.mine ? .05f : s.friend ? .17f : .40f;
            fx.Panel(a, b, topB, topA, glass, (solid + .10f) * shake, solid * .6f * shake, .75f);
            if (s.struck > 0f)
            {
                fx.Panel(a, b, topB, topA, Color.white, s.struck * (s.mine ? .12f : .35f), s.struck * (s.mine ? .12f : .35f), .2f);
            }
            if (s.friend)
            {
                Arrows(s, a, b, up - low, width);
            }
            else
            {
                Bars(a, b, up - low, width, team);
            }
            Cracks(s, a, b, up - low, health);

            float edge = standing ? .10f : .07f;
            // The frame is the side's colour: Bulwark's own red would read as an enemy. His red caps the corners.
            fx.InkLine(topA, topB, edge, team, 1f);
            fx.InkLine(a, topA, edge, team, 1f);
            fx.InkLine(b, topB, edge, team, 1f);
            fx.InkLine(a, b, edge, team, s.mine ? .5f : 1f);
            Corner(a, b, topA, edge, s.look.main);
            Corner(b, a, topB, edge, s.look.main);
            Corner(topA, topB, a, edge, s.look.main);
            Corner(topB, topA, b, edge, s.look.main);
            if (standing)
            {
                Posts(s, a, b, topA, topB);
            }
        }

        void Corner(Vector3 at, Vector3 across, Vector3 along, float edge, Color color)
        {
            float reach = Mathf.Min(.45f, (across - at).magnitude * .3f);
            fx.InkLine(at, at + (across - at).normalized * reach, edge * 1.5f, color, 1f);
            fx.InkLine(at, at + (along - at).normalized * reach, edge * 1.5f, color, 1f);
        }

        /// <summary>Your side: faint arrows going out through it, because shots pass that way.</summary>
        void Arrows(Shown s, Vector3 a, Vector3 b, Vector3 up, float width)
        {
            int count = Mathf.Max(2, Mathf.RoundToInt(width / 1.5f));
            float alpha = s.mine ? .22f : .55f;
            for (int i = 0; i < count; i++)
            {
                float t = (i + .5f) / count;
                float beat = Mathf.Repeat(s.age * .7f + t, 1f);
                Vector3 at = Vector3.Lerp(a, b, t) + up * (.25f + .5f * beat);
                Vector3 across = (b - a).normalized;
                Vector3 u = across * .30f;
                Vector3 w = up.normalized * .24f;
                Color32 tint = FxCanvas.Tint(AbilityLooks.Friend, alpha * Mathf.Sin(beat * Mathf.PI), .8f);
                fx.Quad(at - u - w, at + u - w, at + u + w, at - u + w, FxShape.Chevron, tint, tint);
            }
        }

        /// <summary>The enemy's side: slanted bars, like a closed gate.</summary>
        void Bars(Vector3 a, Vector3 b, Vector3 up, float width, Color team)
        {
            Vector3 across = (b - a).normalized;
            float slant = up.magnitude * .6f;
            int count = Mathf.CeilToInt((width + slant) / .9f);
            for (int i = 0; i <= count; i++)
            {
                // Cut each bar where it leaves the panel.
                float foot = i * .9f - slant;
                float from = foot < 0f ? -foot / slant : 0f;
                float to = foot + slant > width ? (width - foot) / slant : 1f;
                if (to <= from)
                {
                    continue;
                }
                Vector3 low = a + across * (foot + slant * from) + up * from;
                Vector3 high = a + across * (foot + slant * to) + up * to;
                fx.Line(low, high, .09f, team, .75f, .55f, .9f);
            }
        }

        /// <summary>Cracks spread as its strength goes.</summary>
        void Cracks(Shown s, Vector3 a, Vector3 b, Vector3 up, float health)
        {
            int count = Mathf.FloorToInt((1f - health) * 9f);
            for (int i = 0; i < count; i++)
            {
                Vector3 middle = Vector3.Lerp(a, b, .12f + .76f * Rand(i, 51)) + up * (.2f + .6f * Rand(i, 52));
                for (int arm = 0; arm < 4; arm++)
                {
                    float angle = (arm + Rand(i, 53 + arm)) * .5f * Mathf.PI;
                    Vector3 way = (b - a).normalized * Mathf.Cos(angle) + up.normalized * Mathf.Sin(angle);
                    Vector3 bend = middle + way * .28f + up.normalized * (.16f * (Rand(i, 60 + arm) - .5f));
                    fx.Line(middle, bend, .035f, Color.white, .95f, .9f, .9f);
                    fx.Line(bend, bend + way * .3f, .022f, Color.white, .9f, 0f, .9f);
                }
            }
        }

        void Posts(Shown s, Vector3 a, Vector3 b, Vector3 topA, Vector3 topB)
        {
            fx.Line(a, topA, .24f, FxCanvas.Ink, .9f, .9f, 1f);
            fx.Line(b, topB, .24f, FxCanvas.Ink, .9f, .9f, 1f);
            fx.Line(a, topA, .16f, s.look.main, 1f, 1f, 1f);
            fx.Line(b, topB, .16f, s.look.main, 1f, 1f, 1f);
            fx.Line(a, topA, .05f, s.look.second, 1f, 1f, 1f);
            fx.Line(b, topB, .05f, s.look.second, 1f, 1f, 1f);
            // The bright line along the top shrinks to the middle as the wall's time runs out.
            float left = TimeLeft(s);
            Vector3 middle = (topA + topB) * .5f + new Vector3(0f, .26f, 0f);
            Vector3 half = (topB - topA) * (.5f * left);
            fx.InkLine(middle - half, middle + half, .07f, s.friend ? AbilityLooks.Friend : AbilityLooks.Foe, 1f);
        }

        // ============================================================================
        // Patch Drone
        // ============================================================================

        void Drone(Shown s)
        {
            Vector3 at = s.position + new Vector3(0f, .08f * Mathf.Sin(s.age * 3f), 0f);
            view.ShowProp(s, s.look.prop, at, s.facing, Opening(s));
            Color team = s.friend ? AbilityLooks.Friend : AbilityLooks.Foe;
            // A ring that faces the eye and runs down with its time, in the team's colour: enemies may shoot it.
            const int Steps = 28;
            int lit = Mathf.CeilToInt(Steps * TimeLeft(s));
            for (int i = 0; i < Steps; i++)
            {
                Vector3 from = OnRing(at, i / (float)Steps);
                Vector3 to = OnRing(at, (i + 1) / (float)Steps);
                fx.Line(from, to, .05f, FxCanvas.Ink, .55f, .55f, 1f);
                fx.Line(from, to, .028f, team, i < lit ? 1f : .25f, i < lit ? 1f : .25f, 1f);
            }
            if (s.struck > 0f)
            {
                fx.Sprite(FxShape.Glint, at, .7f, s.age * 9f, Color.white, s.struck, .3f);
            }
            if (s.mine || !view.ChestOf(s.state.ownerId, out Vector3 chest))
            {
                return;
            }
            fx.Line(at, chest, .10f, s.look.second, .35f, .35f, .5f);
            fx.Line(at, chest, .03f, s.look.second, 1f, 1f, .7f);
            for (int i = 0; i < 3; i++)
            {
                float t = Mathf.Repeat(s.age * .9f + i / 3f, 1f);
                Vector3 p = Vector3.Lerp(at, chest, t);
                fx.Sprite(FxShape.Plus, p, .15f, 0f, FxCanvas.Ink, .5f, 1f);
                fx.Sprite(FxShape.Plus, p, .11f, 0f, s.look.second, 1f, 1f);
            }
        }

        Vector3 OnRing(Vector3 at, float turn)
        {
            float angle = turn * 2f * Mathf.PI;
            return at + (fx.Right * Mathf.Sin(angle) + fx.Up * Mathf.Cos(angle)) * .55f;
        }
    }
}

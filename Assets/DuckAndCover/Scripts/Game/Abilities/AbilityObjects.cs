using System.Collections.Generic;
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
            /// <summary>Where shots stopped on it a moment ago: metres across and up from its foot, and seconds since.</summary>
            public readonly List<Vector3> hits = new List<Vector3>();
            /// <summary>How far a wall is broken, as drawn last: 0 whole, 1 from half its health, 2 from a quarter. -1 before the first look.</summary>
            public int damage = -1;
        }

        private readonly AbilityView view;
        private readonly FxCanvas fx;
        private readonly List<Vector3> outline = new List<Vector3>();
        private readonly List<float> strengths = new List<float>();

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
                    Rampart(s);
                    break;
                case "wall":
                    Bulkhead(s);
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
            float dim = s.friend ? 1f : .5f;
            Color pale = Color.Lerp(s.look.main, Color.white, .55f);
            fx.Fill(s.patch, 0f, radius, s.look.main, .20f * ending * dim, .30f * ending * dim, .7f);
            fx.Flat(FxShape.Soft, s.patch.center, 0f, radius * .7f, radius * .7f, s.look.main, .55f * ending * dim, .3f);
            AbilityCasts.Rim(fx, s.patch, radius, s.friend, false, TimeLeft(s), s.look.main, 1f);
            if (s.state.def.interval > 0f)
            {
                // A soft ring draws in to the middle with the healing.
                float beat = Mathf.Repeat(s.age / s.state.def.interval * .5f, 1f);
                fx.Arc(s.patch, radius * (1f - .8f * beat), .05f, 0f, 1f, pale, Mathf.Sin(beat * Mathf.PI) * .7f * ending * dim, .7f);
            }
            if (fungus)
            {
                Threads(s, radius, ending * dim, pale);
            }
            else
            {
                Ripples(s, ending * dim, pale);
            }
            Mist(s, radius, ending * dim);
            // Healing is always green crosses going up, whoever does it.
            for (int i = 0; i < 12; i++)
            {
                float t = Mathf.Repeat(s.age * .5f + Rand(i, 11), 1f);
                float far = radius * (.12f + .75f * Mathf.Sqrt(Rand(i, 12)));
                Vector3 at = s.patch.At(Rand(i, 13), far, .15f + 1.6f * t);
                float alpha = Mathf.Sin(t * Mathf.PI) * ending * dim;
                float size = .13f + .08f * Rand(i, 14);
                fx.Sprite(FxShape.Soft, at, size * 2f, 0f, AbilityLooks.Heal, alpha * .5f, .2f);
                fx.Sprite(FxShape.Plus, at, size * 1.3f, 0f, FxCanvas.Ink, alpha * .45f, 1f);
                fx.Sprite(FxShape.Plus, at, size, 0f, Color.Lerp(AbilityLooks.Heal, Color.white, .35f), alpha, 1f);
            }
            float pop = Opening(s) * (1f + .05f * Mathf.Sin(s.age * 6f));
            // The mushroom stands; the canister lies where it rolled to.
            Quaternion lying = Quaternion.Euler(0f, 35f + s.state.id * 77f, 90f);
            view.ShowProp(s, s.look.prop, s.position + new Vector3(0f, fungus ? 0f : .16f, 0f), fungus ? Quaternion.identity : lying, fungus ? pop * 1.25f : pop);
        }

        /// <summary>Low rings running out around the canister.</summary>
        void Ripples(Shown s, float alpha, Color pale)
        {
            for (int i = 0; i < 4; i++)
            {
                float t = Mathf.Repeat(s.age * .55f + i * .25f, 1f);
                fx.Arc(s.patch, .25f + 1.15f * t, .03f, 0f, 1f, pale, (1f - t) * Mathf.Clamp01(t * 6f) * alpha, .7f);
            }
        }

        /// <summary>Thin cloud lying on the floor. Low, so nobody is hidden in it.</summary>
        void Mist(Shown s, float radius, float alpha)
        {
            Color mist = Color.Lerp(s.look.main, Color.white, .25f);
            for (int i = 0; i < 11; i++)
            {
                float t = Mathf.Repeat(s.age * .28f + Rand(i, 15), 1f);
                float size = .38f + .30f * Rand(i, 16);
                Vector3 at = s.patch.At(i * .381966f + s.age * .02f, radius * .85f * Mathf.Sqrt((i + .5f) / 11f), .14f + .40f * t);
                fx.Along(FxShape.Puff, at, Vector3.up, size * .55f, size * 1.2f, mist, Mathf.Sin(t * Mathf.PI) * .26f * alpha, .45f);
            }
        }

        /// <summary>Light running through the floor from Bloom Cap's foot, and the earth and leaves it came up through.</summary>
        void Threads(Shown s, float radius, float alpha, Color pale)
        {
            const int Count = 11;
            for (int i = 0; i < Count; i++)
            {
                float turn = (i + .5f * Rand(i, 21)) / Count;
                float shine = .30f + .20f * Mathf.Sin(s.age * 2.4f + i * 1.7f);
                Vector3 before = s.patch.At(turn, .30f, .02f);
                for (int k = 1; k <= 6; k++)
                {
                    Vector3 now = s.patch.At(turn + (Rand(i, 22 + k) - .5f) * .08f, radius * .92f * k / 6f, .02f);
                    fx.Line(before, now, .045f, pale, shine * alpha, shine * alpha, .3f);
                    before = now;
                }
            }
            Color earth = new Color(.27f, .20f, .13f);
            for (int i = 0; i < 9; i++)
            {
                float turn = (i + Rand(i, 24)) / 9f;
                Vector3 at = s.patch.At(turn, .26f + .16f * Rand(i, 25), .05f);
                fx.Sprite(FxShape.Chunk, at, .08f + .05f * Rand(i, 26), i, earth, Opening(s), 1f);
                if (i % 2 == 0)
                {
                    fx.Along(FxShape.Leaf, at + new Vector3(0f, .12f, 0f), at - s.patch.center + new Vector3(0f, .5f, 0f), .17f, .13f, new Color(.45f, .74f, .22f), Opening(s), 1f);
                }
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
        // Rampart
        // A clear field on Bulwark's arm. Only its edge is bright, and only the spot that is hit lights up.
        // ============================================================================

        void Rampart(Shown s)
        {
            ObjectDef def = s.state.def;
            float width = def.width;
            if (def.expandTime > 0f && s.age < def.expandTime)
            {
                width *= Mathf.Lerp(def.expandFrom, 1f, s.age / def.expandTime);
            }
            float height = def.height - .08f;
            Vector3 across = s.facing * new Vector3(1f, 0f, 0f);
            Vector3 foot = s.position + new Vector3(0f, .08f, 0f);
            Color team = s.friend ? AbilityLooks.Friend : AbilityLooks.Foe;
            float health = def.health <= 0f ? 1f : Mathf.Clamp01(s.state.health / def.health);
            // A nearly broken shield flickers amber.
            bool weak = health < WeakShare;
            float shake = weak ? .70f + .30f * Mathf.Sin(s.age * 31f) : 1f;
            Color edge = weak ? Color.Lerp(team, Warning, .55f) : team;

            // Seen through from both sides, but an enemy has to notice that his shots stop here.
            float solid = s.mine ? .02f : s.friend ? .13f : .21f;
            Color32 low = FxCanvas.Tint(edge, solid * 1.3f, .65f);
            Color32 high = FxCanvas.Tint(edge, solid * .7f, .65f);
            const int Steps = 40;
            Vector3 before = Edge(foot, across, width, height, 0f);
            for (int i = 1; i <= Steps; i++)
            {
                Vector3 now = Edge(foot, across, width, height, (float)i / Steps);
                Vector3 under = foot + across * Vector3.Dot(before - foot, across);
                Vector3 underNow = foot + across * Vector3.Dot(now - foot, across);
                fx.Quad(under, before, now, underNow, FxShape.Solid, low, high);
                before = now;
            }
            outline.Clear();
            for (int i = 0; i <= Steps; i++)
            {
                outline.Add(Edge(foot, across, width, height, (float)i / Steps));
            }
            Outline(.24f, edge, .30f * shake, .15f);
            Outline(.055f, FxCanvas.Ink, .45f, 1f);
            Outline(.035f, edge, shake, .9f);
            Outline(.012f, Color.white, .8f * shake, .6f);
            fx.Line(foot - across * (width * .5f), foot + across * (width * .5f), .03f, edge, .5f, .5f, .8f);
            // The holder is so close that the edge is out of sight: the cells tell them it is up.
            Honeycomb(foot, across, width, height, edge, s.mine ? .34f : .22f);
            Cracks(s, foot - across * (width * .5f), foot + across * (width * .5f), new Vector3(0f, height, 0f), health);
            foreach (Vector3 hit in s.hits)
            {
                Struck(foot + across * hit.x + new Vector3(0f, hit.y - .08f, 0f), across, hit.z, edge, s.mine ? .5f : 1f);
            }
        }

        void Outline(float halfWidth, Color color, float alpha, float cover)
        {
            strengths.Clear();
            foreach (Vector3 point in outline)
            {
                strengths.Add(alpha);
            }
            fx.Ribbon(outline, strengths, halfWidth, color, cover);
        }

        /// <summary>A point on the field's edge: up one side, over the top with round corners, down the other.</summary>
        static Vector3 Edge(Vector3 foot, Vector3 across, float width, float height, float t)
        {
            float corner = Mathf.Min(.55f, width * .3f);
            float side = height - corner;
            float bend = corner * Mathf.PI * .5f;
            float top = width - corner * 2f;
            float at = t * (side * 2f + bend * 2f + top);
            float x;
            float y;
            if (at < side)
            {
                x = 0f;
                y = at;
            }
            else if (at < side + bend)
            {
                float angle = (at - side) / corner;
                x = corner - corner * Mathf.Cos(angle);
                y = side + corner * Mathf.Sin(angle);
            }
            else if (at < side + bend + top)
            {
                x = corner + at - side - bend;
                y = height;
            }
            else if (at < side + bend * 2f + top)
            {
                float angle = (at - side - bend - top) / corner;
                x = width - corner + corner * Mathf.Sin(angle);
                y = side + corner * Mathf.Cos(angle);
            }
            else
            {
                x = width;
                y = Mathf.Max(0f, side - (at - side - bend * 2f - top));
            }
            return foot + across * (x - width * .5f) + new Vector3(0f, y, 0f);
        }

        /// <summary>Faint six-sided cells, fading toward the floor.</summary>
        void Honeycomb(Vector3 foot, Vector3 across, float width, float height, Color color, float strength)
        {
            const float Size = .34f;
            float stepX = Size * 1.732f;
            float stepY = Size * 1.5f;
            for (int row = 0; row * stepY + Size < height; row++)
            {
                for (float x = -width * .5f + Size * 1.2f + (row % 2) * stepX * .5f; x < width * .5f - Size; x += stepX)
                {
                    float up = height - Size - row * stepY;
                    float alpha = strength * Mathf.Clamp01(up / height);
                    Vector3 middle = foot + across * x + new Vector3(0f, up, 0f);
                    // Three of the six sides: the neighbours draw the rest.
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k * Mathf.PI / 3f;
                        float b = (k + 1) * Mathf.PI / 3f;
                        fx.Line(middle + (across * Mathf.Sin(a) + Vector3.up * Mathf.Cos(a)) * Size, middle + (across * Mathf.Sin(b) + Vector3.up * Mathf.Cos(b)) * Size, .010f, color, alpha, alpha, .4f);
                    }
                }
            }
        }

        /// <summary>One shot stopping on the field: a warm spark and two rings in the field around it. The rest stays clear.</summary>
        void Struck(Vector3 at, Vector3 across, float since, Color color, float strength)
        {
            Color spark = new Color(1f, .89f, .67f);
            Color hot = new Color(1f, .60f, .20f);
            float left = 1f - since / HitSeconds;
            float reach = .35f * Mathf.Sqrt(Mathf.Clamp01(since / .14f));
            for (int k = 0; k < 2; k++)
            {
                float radius = reach * (k == 0 ? 1f : .6f);
                for (int i = 0; i < 20; i++)
                {
                    float a = i / 20f * 2f * Mathf.PI;
                    float b = (i + 1) / 20f * 2f * Mathf.PI;
                    fx.Line(at + (across * Mathf.Sin(a) + Vector3.up * Mathf.Cos(a)) * radius, at + (across * Mathf.Sin(b) + Vector3.up * Mathf.Cos(b)) * radius, .022f, color, left * strength, left * strength, .8f);
                }
            }
            float flash = 1f - since / .12f;
            if (flash <= 0f)
            {
                return;
            }
            fx.Sprite(FxShape.Soft, at, .32f * strength, 0f, hot, flash * strength, .3f);
            fx.Sprite(FxShape.Glint, at, .26f * strength, since * 20f, spark, flash, .3f);
            for (int i = 0; i < 9; i++)
            {
                float turn = (i + Rand(i, Mathf.RoundToInt(at.x * 90f))) / 9f * 2f * Mathf.PI;
                Vector3 way = across * Mathf.Sin(turn) + Vector3.up * Mathf.Cos(turn);
                fx.Line(at + way * (.05f + since), at + way * (.16f + since * 3f), .014f * strength, i % 2 == 0 ? spark : hot, flash, 0f, .5f);
            }
        }

        public const float HitSeconds = .28f;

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
                    fx.Line(middle, bend, .022f, Color.white, .8f, .7f, .9f);
                    fx.Line(bend, bend + way * .3f, .014f, Color.white, .7f, 0f, .9f);
                }
            }
        }

        // ============================================================================
        // Bulkhead
        // A steel wall that comes up out of the floor. Nobody sees or shoots through it, and it looks the same to both teams.
        // Its model changes at half and at a quarter of its health; destroyed, its plates come off to both ends (AbilityCasts.Shatter).
        // ============================================================================

        /// <summary>The size the wall is modelled at.</summary>
        const float SteelWidth = 9f;
        const float SteelHeight = 3.5f;
        const float RiseSeconds = .2f;

        void Bulkhead(Shown s)
        {
            ObjectDef def = s.state.def;
            // The same curve its blocking height follows in the rules.
            float below = 1f - Mathf.Clamp01(s.age / RiseSeconds);
            float hidden = def.height * below * below * below;
            int damage = SteelDamage(s.state);
            view.ShowProp(s, s.look.prop + SteelStage(s.state), s.position - new Vector3(0f, hidden, 0f), s.facing, SteelSize(def));
            if (damage == 2)
            {
                Failing(s);
            }
        }

        /// <summary>Added to the wall's model name: whole, one torn fork, cracked from end to end.</summary>
        static readonly string[] SteelStages = { "", "Half", "Quarter" };

        public static string SteelStage(ObjectState state)
        {
            return SteelStages[SteelDamage(state)];
        }

        /// <summary>How far a wall is broken: 0 whole, 1 at half its health or less, 2 at a quarter or less.</summary>
        public static int SteelDamage(ObjectState state)
        {
            if (state.def.health <= 0f)
            {
                return 0;
            }
            float health = state.health / state.def.health;
            return health <= .25f ? 2 : health <= .5f ? 1 : 0;
        }

        /// <summary>The wall is about to give: thin smoke off its top and sparks out of the cracks, on both faces.</summary>
        void Failing(Shown s)
        {
            Color smoke = new Color(.20f, .18f, .19f);
            Color hot = new Color(1f, .62f, .22f);
            float width = s.state.def.width;
            float height = s.state.def.height;
            for (int i = 0; i < 9; i++)
            {
                float t = Mathf.Repeat(s.age * .45f + Rand(i, 81), 1f);
                float x = (i / 8f - .5f) * width * .85f;
                Vector3 at = s.position + s.facing * new Vector3(x + .25f * t, height * (.80f + .10f * Rand(i, 82)) + 1.1f * t, i % 2 == 0 ? .22f : -.22f);
                fx.Sprite(FxShape.Puff, at, .22f + .40f * t, t * 2f + i, smoke, .34f * Mathf.Sin(t * Mathf.PI), 1f);
            }
            for (int i = 0; i < 10; i++)
            {
                // Each spot spits now and then, somewhere else every time.
                float clock = s.age * 1.3f + Rand(i, 83);
                int round = Mathf.FloorToInt(clock);
                float t = (clock - round) * 2.2f;
                if (t >= 1f)
                {
                    continue;
                }
                float side = i % 2 == 0 ? 1f : -1f;
                Vector3 from = new Vector3((Rand(i + round * 13, 84) - .5f) * width * .85f, height * (.25f + .65f * Rand(i + round * 13, 85)), side * .18f);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 way = new Vector3((Rand(i + k * 5, 86 + round) - .5f) * 1.6f, .5f * Rand(k, 87 + i), side * (.5f + .5f * Rand(k, 88 + i)));
                    Vector3 a = s.position + s.facing * (from + way * t - new Vector3(0f, 1.3f * t * t, 0f));
                    Vector3 b = s.position + s.facing * (from + way * (t + .09f) - new Vector3(0f, 1.3f * (t + .09f) * (t + .09f), 0f));
                    fx.Line(a, b, .022f, hot, (1f - t) * .3f, 1f - t, .4f);
                }
            }
        }

        public static Vector3 SteelSize(ObjectDef def)
        {
            return new Vector3(def.width / SteelWidth, def.height / SteelHeight, 1f);
        }

        // ============================================================================
        // Patch Drone
        // ============================================================================

        void Drone(Shown s)
        {
            Vector3 at = s.position + new Vector3(0f, .08f * Mathf.Sin(s.age * 3f), 0f);
            view.ShowProp(s, s.look.prop, at, s.facing, Opening(s));
            // Two small jets hold it up.
            Color jet = new Color(.45f, .95f, 1f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 nozzle = at + s.facing * new Vector3(side * .52f, -.10f, 0f);
                float burn = .16f + .03f * Mathf.Sin(s.age * 40f + side);
                fx.Along(FxShape.Drop, nozzle - new Vector3(0f, burn * .8f, 0f), Vector3.down, burn, .055f, jet, .8f, .4f);
            }
            if (!s.friend)
            {
                // Enemies may shoot it down: a thin red ring says so.
                const int Steps = 28;
                for (int i = 0; i < Steps; i++)
                {
                    Vector3 from = OnRing(at, i / (float)Steps);
                    Vector3 to = OnRing(at, (i + 1) / (float)Steps);
                    fx.Line(from, to, .035f, FxCanvas.Ink, .5f, .5f, 1f);
                    fx.Line(from, to, .018f, AbilityLooks.Foe, 1f, 1f, 1f);
                }
            }
            if (s.struck > 0f)
            {
                fx.Sprite(FxShape.Glint, at, .7f, s.age * 9f, Color.white, s.struck, .3f);
            }
            if (s.mine || !view.ChestOf(s.state.ownerId, out Vector3 chest))
            {
                return;
            }
            // The repair beam hangs in a bow from the drone to the plate on his back.
            Color glow = new Color(.36f, 1f, .60f);
            Color core = new Color(.91f, 1f, .96f);
            Vector3 back = chest + s.facing * new Vector3(.06f, .22f, -.42f);
            Vector3 port = at - new Vector3(0f, .20f, 0f);
            Vector3 bend = Vector3.Lerp(port, back, .5f) + s.facing * new Vector3(.12f, -.45f, -.55f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 sway = s.facing * new Vector3(.09f * Mathf.Sin(s.age * 4f + i * 2.1f), .08f * Mathf.Cos(s.age * 5f + i * 2.1f), -.05f * i);
                fx.Curve(port, bend + sway, back, i == 0 ? .10f : .03f, glow, i == 0 ? .55f : .9f, i == 0 ? .55f : .9f, i == 0 ? .35f : .7f);
            }
            fx.Curve(port, bend, back, .022f, core, 1f, 1f, .8f);
            fx.Sprite(FxShape.Soft, back, .22f + .03f * Mathf.Sin(s.age * 12f), 0f, glow, .9f, .3f);
            fx.Sprite(FxShape.Glint, back, .20f, s.age * 2f, core, 1f, .3f);
            for (int i = 0; i < 5; i++)
            {
                float t = Mathf.Repeat(s.age * .55f + i / 5f, 1f);
                Vector3 p = Vector3.Lerp(Vector3.Lerp(port, bend, t), Vector3.Lerp(bend, back, t), t) + fx.Right * (i % 2 == 0 ? .15f : -.15f) + fx.Up * (.12f * Rand(i, 65));
                float size = (.055f + .035f * Rand(i, 66)) * Mathf.Sin(t * Mathf.PI);
                fx.Sprite(FxShape.Plus, p, size * 1.35f, 0f, FxCanvas.Ink, .5f, 1f);
                fx.Sprite(FxShape.Plus, p, size, 0f, Color.Lerp(s.look.second, Color.white, .35f), 1f, 1f);
            }
        }

        Vector3 OnRing(Vector3 at, float turn)
        {
            float angle = turn * 2f * Mathf.PI;
            return at + (fx.Right * Mathf.Sin(angle) + fx.Up * Mathf.Cos(angle)) * .55f;
        }
    }
}

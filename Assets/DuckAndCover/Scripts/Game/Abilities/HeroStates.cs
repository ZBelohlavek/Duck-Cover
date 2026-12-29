using System.Collections.Generic;
using DuckAndCover.Core;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>
    /// What abilities have done to a hero, shown on them for as long as it lasts: a badge over the head that
    /// runs down (round for help, pointed for harm) and something on the body. A cloaked enemy shows only the
    /// shimmer, and the local player's own states are the HUD's business.
    /// </summary>
    public class HeroStates
    {
        const float BadgeHeight = 1.66f;

        struct Badge
        {
            public FxShape shape;
            public Color color;
            public bool harmful;
            public float left;
        }

        private readonly AbilityView view;
        private readonly FxCanvas fx;
        /// <summary>Drawn over walls.</summary>
        private readonly FxCanvas over;
        private bool revealed;
        /// <summary>A bright rim over their body this frame, and whether it takes the body's place.</summary>
        private bool lit;
        private bool clear;
        private Color sheen;
        /// <summary>How each hero has been moving, for lines that trail behind them.</summary>
        private readonly Dictionary<int, Vector3> places = new Dictionary<int, Vector3>();
        private readonly Dictionary<int, Vector3> speeds = new Dictionary<int, Vector3>();
        private Vector3 speed;
        private float step;
        private readonly List<Badge> badges = new List<Badge>();
        private float clock;

        public HeroStates(AbilityView view, FxCanvas fx, FxCanvas over)
        {
            this.view = view;
            this.fx = fx;
            this.over = over;
        }

        public void Tick(float dt)
        {
            clock += dt;
            step = dt;
        }

        /// <param name="friend">On the local player's team.</param>
        /// <param name="healing">Their gun is loaded with healing rounds.</param>
        public void Draw(HeroUnit unit, bool friend, bool healing)
        {
            if (!view.ChestOf(unit.playerId, out Vector3 chest))
            {
                return;
            }
            speed = Moving(unit.playerId, chest);
            revealed = false;
            lit = false;
            clear = false;
            if (unit.stealthed && !friend)
            {
                CombatView.Instance.Sheen(unit.playerId, false, sheen, false);
                CombatView.Instance.Reveal(unit.playerId, false, 0f);
                Shimmer(chest);
                return;
            }
            badges.Clear();
            foreach (StatusInstance status in unit.statuses)
            {
                StatusLook look = AbilityLooks.Current.Status(status.statusId);
                StatusDef def = HeroData.Abilities.Status(status.statusId);
                if (look == null || def == null)
                {
                    continue;
                }
                Body(look, status, chest, friend);
                if (look.icon != "")
                {
                    float share = status.duration <= 0f ? 1f : Mathf.Clamp01(status.timeLeft / status.duration);
                    badges.Add(new Badge { shape = look.shape, color = look.main, harmful = def.negative, left = share });
                }
            }
            if (healing)
            {
                badges.Add(new Badge { shape = FxShape.Plus, color = AbilityLooks.Heal, left = 1f });
            }
            CombatView.Instance.Reveal(unit.playerId, revealed, revealed ? InFront(chest) : 0f);
            CombatView.Instance.Sheen(unit.playerId, lit, sheen, clear);
            Badges(chest + new Vector3(0f, BadgeHeight, 0f), revealed ? over : fx);
        }

        /// <summary>Metres a second along the floor, smoothed so that trails don't jitter.</summary>
        Vector3 Moving(int id, Vector3 chest)
        {
            if (!places.TryGetValue(id, out Vector3 was))
            {
                was = chest;
            }
            speeds.TryGetValue(id, out Vector3 before);
            Vector3 now = step <= 0f ? before : (chest - was) / step;
            now.y = 0f;
            // Put somewhere else in one step (a respawn), not moving.
            if (now.magnitude > 40f)
            {
                now = Vector3.zero;
            }
            Vector3 smooth = Vector3.Lerp(before, now, Mathf.Clamp01(step * 10f));
            places[id] = chest;
            speeds[id] = smooth;
            return smooth;
        }

        void Glow(Color color, bool alone)
        {
            lit = true;
            clear = alone;
            sheen = color;
        }

        static float Rand(int a, int b)
        {
            return FxShapes.Random01(a, b);
        }

        // ============================================================================
        // Badges
        // ============================================================================

        void Badges(Vector3 at, FxCanvas on)
        {
            if (badges.Count == 0)
            {
                return;
            }
            // Never smaller than this on screen, so a mark can be read across the map.
            float size = Mathf.Clamp((at - fx.Eye).magnitude * .014f, .19f, .65f);
            float gap = size * 2.35f;
            Vector3 place = at + new Vector3(0f, size, 0f) - fx.Right * (gap * (badges.Count - 1) * .5f);
            foreach (Badge badge in badges)
            {
                Plate(on, place, size, badge);
                on.Sprite(badge.shape, place, size * .66f, 0f, badge.color, 1f, 1f);
                place += fx.Right * gap;
            }
        }

        /// <summary>The dark plate behind a badge, with a rim that runs down.</summary>
        void Plate(FxCanvas on, Vector3 at, float size, Badge badge)
        {
            int sides = badge.harmful ? 4 : 24;
            Color rim = badge.harmful ? AbilityLooks.Foe : AbilityLooks.Heal;
            float reach = badge.harmful ? size * 1.28f : size;
            Color32 dark = FxCanvas.Tint(FxCanvas.Ink, .88f, 1f);
            for (int i = 0; i < sides; i += 2)
            {
                on.Quad(at, Corner(at, reach, i, sides), Corner(at, reach, i + 1, sides), Corner(at, reach, i + 2, sides), FxShape.Solid, dark, dark);
            }
            const int Pieces = 24;
            for (int i = 0; i < Pieces; i++)
            {
                float a = (float)i / Pieces;
                float b = (float)(i + 1) / Pieces;
                float alpha = a < badge.left ? 1f : .25f;
                on.Line(OnPlate(at, reach, a, sides), OnPlate(at, reach, b, sides), size * .13f, rim, alpha, alpha, 1f);
            }
        }

        Vector3 Corner(Vector3 at, float reach, int i, int sides)
        {
            float angle = (float)i / sides * 2f * Mathf.PI;
            return at + (fx.Right * Mathf.Sin(angle) + fx.Up * Mathf.Cos(angle)) * reach;
        }

        Vector3 OnPlate(Vector3 at, float reach, float turn, int sides)
        {
            float step = turn * sides;
            int i = (int)step;
            return Vector3.Lerp(Corner(at, reach, i, sides), Corner(at, reach, i + 1, sides), step - i);
        }

        // ============================================================================
        // On the body
        // ============================================================================

        void Body(StatusLook look, StatusInstance status, Vector3 chest, bool friend)
        {
            switch (look.body)
            {
                case "mark":
                    // In the open they look as always, with the badge; behind cover their body shows as glass.
                    revealed = !friend;
                    break;
                case "stun":
                    Stars(chest, look.main);
                    break;
                case "silence":
                    Gag(chest, look.main);
                    break;
                case "slow":
                    Weight(chest, look.main, 0f);
                    break;
                case "weak":
                    Weight(chest, look.main, .9f);
                    break;
                case "burn":
                    Flames(chest, look.main, new Color(1f, .9f, .69f), 7, .26f);
                    break;
                case "rage":
                    Rage(chest, look.main, Left(status));
                    break;
                case "heal":
                    Rising(FxShape.Plus, chest, look.main, 5, .13f, true);
                    break;
                case "spoils":
                    Trailing(chest, look.main, new Color(.92f, 1f, .72f), -.95f, -.20f);
                    break;
                case "poison":
                    Infested(chest, look.main);
                    break;
                case "bleed":
                    Falling(chest, look.main);
                    break;
                case "drain":
                    Falling(chest, look.main);
                    break;
                case "speed":
                    Trailing(chest, look.main, Color.Lerp(look.main, Color.white, .6f), -.80f, .45f);
                    break;
                case "frenzy":
                    Frenzy(chest, look.main, Left(status));
                    break;
                case "ward":
                    Ward(chest, look.main);
                    break;
                case "cloak":
                    Cloaked(chest, look.main, Left(status));
                    break;
                case "bats":
                    Swarm(chest);
                    break;
            }
        }

        static float Left(StatusInstance status)
        {
            return status.duration <= 0f ? 1f : Mathf.Clamp01(status.timeLeft / status.duration);
        }

        static GroundPatch Feet(Vector3 chest, float radius)
        {
            return GroundPatch.Flat(chest - new Vector3(0f, 1.1f, 0f), radius);
        }

        /// <summary>
        /// How far in front of a marked body something has to stand to count as cover: the size of a body, so it
        /// is never hidden by itself, or less when a thin wall is closer than that.
        /// </summary>
        float InFront(Vector3 chest)
        {
            const float BodyDepth = 1f;
            Vector3 way = chest - fx.Eye;
            if (Physics.Raycast(fx.Eye, way.normalized, out RaycastHit hit, way.magnitude, PhysicsWorld.GeometryMask, QueryTriggerInteraction.Ignore))
            {
                return Mathf.Clamp(way.magnitude - hit.distance - .05f, .05f, BodyDepth);
            }
            return BodyDepth;
        }

        void Stars(Vector3 chest, Color color)
        {
            Vector3 head = chest + new Vector3(0f, .82f, 0f);
            GroundPatch ring = GroundPatch.Flat(head, .5f);
            fx.Arc(ring, .46f, .035f, 0f, 1f, color, .7f, .8f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = ring.At(i / 4f + clock * .7f, .46f, .04f);
                fx.Sprite(FxShape.Star, at, .20f, clock * 3f, FxCanvas.Ink, .6f, 1f);
                fx.Sprite(FxShape.Star, at, .155f, clock * 3f, color, 1f, 1f);
            }
        }

        /// <summary>Two ribbons winding slowly around whoever can't use their abilities. The badge over them says what it is.</summary>
        void Gag(Vector3 chest, Color color)
        {
            Color pale = Color.Lerp(color, Color.white, .6f);
            for (int i = 0; i < 4; i++)
            {
                float turn = i * .27f + clock * (.55f + .1f * i);
                float low = -.98f + .30f * i + .05f * Mathf.Sin(clock * 3f + i);
                float wide = .62f - .05f * i;
                fx.Swirl(chest, wide, wide - .08f, low, low + .22f, turn, .72f, .085f, FxCanvas.Ink, .55f, .5f);
                fx.Swirl(chest, wide, wide - .08f, low, low + .22f, turn, .72f, .060f, color, .95f, .7f);
                fx.Swirl(chest, wide, wide - .08f, low, low + .22f, turn, .72f, .018f, pale, 1f, .7f);
            }
        }

        /// <summary>Arrows sinking down a body: slower at the legs, weaker at the arms.</summary>
        void Weight(Vector3 chest, Color color, float height)
        {
            for (int i = 0; i < 4; i++)
            {
                float t = Mathf.Repeat(clock * .9f + i * .25f, 1f);
                Vector3 at = chest + fx.Right * (i % 2 == 0 ? .50f : -.50f) + new Vector3(0f, -.55f + height * .7f + .45f * (.5f - t), 0f);
                float alpha = Mathf.Sin(t * Mathf.PI);
                fx.Sprite(FxShape.Chevron, at, .19f, Mathf.PI, FxCanvas.Ink, .6f * alpha, 1f);
                fx.Sprite(FxShape.Chevron, at, .145f, Mathf.PI, color, alpha, 1f);
            }
        }

        void Flames(Vector3 chest, Color color, Color core, int count, float size)
        {
            for (int i = 0; i < count; i++)
            {
                float t = Mathf.Repeat(clock * (1.1f + .5f * Rand(i, 71)) + Rand(i, 72), 1f);
                float turn = Rand(i, 73) + i * .381966f;
                float angle = turn * 2f * Mathf.PI;
                Vector3 at = chest + new Vector3(Mathf.Sin(angle) * .38f, -1f + 1.7f * Rand(i, 74) + .5f * t, Mathf.Cos(angle) * .38f);
                float s = size * Mathf.Sin(t * Mathf.PI);
                Vector3 up = new Vector3(0f, 1f, 0f);
                fx.Along(FxShape.Flame, at, up, s, s * .55f, color, .95f, .7f);
                fx.Along(FxShape.Flame, at - new Vector3(0f, s * .3f, 0f), up, s * .55f, s * .3f, core, .9f, .4f);
            }
        }

        /// <summary>Gold light in cracks over his arms and chest, and arcs of it sweeping up around him.</summary>
        void Rage(Vector3 chest, Color color, float left)
        {
            Color pale = new Color(1f, .94f, .70f);
            Glow(color, false);
            GroundPatch ring = Feet(chest, 1f);
            fx.Fill(ring, 0f, .95f, color, .30f, .04f, .5f);
            Countdown(ring, .95f, color, left);
            for (int i = 0; i < 6; i++)
            {
                float t = Mathf.Repeat(clock * .75f + i / 6f, 1f);
                float alpha = Mathf.Sin(t * Mathf.PI);
                float turn = i * .381966f + clock * .35f;
                float low = -1.05f + .9f * t;
                fx.Swirl(chest, .78f, .62f, low, low + 1.05f, turn, .26f, .10f, color, alpha * .85f, .45f);
                fx.Swirl(chest, .78f, .62f, low, low + 1.05f, turn, .25f, .030f, pale, alpha, .6f);
            }
            // Two points of light standing off the shoulders: the axe hits harder.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 shoulder = chest + fx.Right * (side * .40f) + new Vector3(0f, .30f, 0f);
                Vector3 tip = shoulder + fx.Right * (side * (.20f + .05f * Mathf.Sin(clock * 9f + side))) + new Vector3(0f, .78f, 0f);
                Vector3 bend = shoulder + fx.Right * (side * .52f) + new Vector3(0f, .30f, 0f);
                fx.Curve(shoulder, bend, tip, .10f, color, 1f, 0f, .5f);
                fx.Curve(shoulder, bend, tip, .035f, pale, 1f, 0f, .6f);
            }
            for (int i = 0; i < 8; i++)
            {
                Crack(chest, i, color, pale);
            }
        }

        /// <summary>One glowing crack on the side of the body that faces the eye: arms first, then the chest.</summary>
        void Crack(Vector3 chest, int i, Color color, Color pale)
        {
            Vector3 near = (fx.Eye - chest).normalized * .34f;
            float side = i % 2 == 0 ? 1f : -1f;
            Vector3 at = i < 6
                ? chest + near + fx.Right * (side * (.36f + .10f * Rand(i, 111))) + new Vector3(0f, .32f - .16f * (i / 2) + .06f * Rand(i, 112), 0f)
                : chest + near + fx.Right * (side * .10f) + new Vector3(0f, .22f, 0f);
            float beat = .65f + .35f * Mathf.Sin(clock * 5f + i);
            for (int arm = 0; arm < 3; arm++)
            {
                Vector3 before = at;
                float angle = (arm + Rand(i, 113 + arm)) / 3f * 2f * Mathf.PI;
                for (int k = 0; k < 2; k++)
                {
                    float bent = angle + (Rand(i, 120 + arm * 2 + k) - .5f) * 1.6f;
                    Vector3 now = before + (fx.Right * Mathf.Cos(bent) + fx.Up * Mathf.Sin(bent)) * .085f;
                    fx.Line(before, now, .022f, color, beat, beat, .6f);
                    fx.Line(before, now, .008f, pale, beat, beat, .7f);
                    before = now;
                }
            }
        }

        /// <summary>A ring at the feet that runs down with a buff.</summary>
        void Countdown(GroundPatch ring, float radius, Color color, float left)
        {
            fx.Arc(ring, radius, .11f, 0f, 1f, FxCanvas.Ink, .55f, 1f);
            fx.Arc(ring, radius, .05f, 0f, 1f, color, .3f, 1f);
            fx.Arc(ring, radius, .06f, 0f, left, color, 1f, 1f);
        }

        void Rising(FxShape shape, Vector3 chest, Color color, int count, float size, bool edged)
        {
            for (int i = 0; i < count; i++)
            {
                float t = Mathf.Repeat(clock * .8f + Rand(i, 81), 1f);
                float angle = (i + Rand(i, 82)) / count * 2f * Mathf.PI;
                Vector3 at = chest + new Vector3(Mathf.Sin(angle) * .52f, -.9f + 1.7f * t, Mathf.Cos(angle) * .52f);
                float alpha = Mathf.Sin(t * Mathf.PI);
                if (edged)
                {
                    fx.Sprite(shape, at, size * 1.35f, 0f, FxCanvas.Ink, .5f * alpha, 1f);
                }
                fx.Sprite(shape, at, size, 0f, color, alpha, 1f);
            }
        }

        void Falling(Vector3 chest, Color color)
        {
            for (int i = 0; i < 6; i++)
            {
                float t = Mathf.Repeat(clock * 1.3f + Rand(i, 91), 1f);
                float angle = (i + Rand(i, 92)) / 6f * 2f * Mathf.PI;
                Vector3 at = chest + new Vector3(Mathf.Sin(angle) * .42f, .2f - 1.2f * t * t, Mathf.Cos(angle) * .42f);
                fx.Along(FxShape.Drop, at, new Vector3(0f, 1f, 0f), .15f, .09f, color, 1f - t * t, 1f);
            }
        }

        /// <summary>
        /// Short lines streaming back from someone who is moving, between two heights on the body. Standing still, small
        /// sparks of the same colour rise instead, so the state can still be seen.
        /// </summary>
        void Trailing(Vector3 chest, Color color, Color core, float low, float high)
        {
            float fast = speed.magnitude;
            float moving = Mathf.Clamp01((fast - .4f) / 1.2f);
            if (moving > 0f)
            {
                Vector3 back = speed / -fast;
                Vector3 across = new Vector3(back.z, 0f, -back.x);
                for (int i = 0; i < 9; i++)
                {
                    float t = Mathf.Repeat(clock * (2.2f + Rand(i, 131)) + Rand(i, 132), 1f);
                    float alpha = Mathf.Sin(t * Mathf.PI) * moving;
                    float length = (.55f + .55f * Rand(i, 133)) * Mathf.Clamp(fast * .3f, .6f, 1.5f);
                    Vector3 from = chest + back * (.18f + .5f * t) + across * ((Rand(i, 134) - .5f) * .8f) + new Vector3(0f, Mathf.Lerp(low, high, (i + Rand(i, 135)) / 9f), 0f);
                    Vector3 to = from + back * length;
                    fx.Line(from, to, .060f, FxCanvas.Ink, alpha * .35f, 0f, 1f);
                    fx.Line(from, to, .045f, color, alpha, 0f, .75f);
                    fx.Line(from, from + back * (length * .6f), .014f, core, alpha, 0f, .8f);
                }
            }
            for (int i = 0; i < 5; i++)
            {
                float t = Mathf.Repeat(clock * .9f + Rand(i, 136), 1f);
                float angle = (i + Rand(i, 137)) / 5f * 2f * Mathf.PI;
                Vector3 at = chest + new Vector3(Mathf.Sin(angle) * .46f, Mathf.Lerp(low, high, t), Mathf.Cos(angle) * .46f);
                float alpha = Mathf.Sin(t * Mathf.PI) * (1f - moving);
                fx.Along(FxShape.Shard, at, Vector3.up, .13f, .06f, color, alpha, .9f);
            }
        }

        /// <summary>Clumps of the spore stuck to a body, with dark breath coming off them.</summary>
        void Infested(Vector3 chest, Color color)
        {
            Color dark = Color.Lerp(color, FxCanvas.Ink, .45f);
            for (int i = 0; i < 5; i++)
            {
                float angle = (i * .381966f + .1f) * 2f * Mathf.PI;
                Vector3 at = chest + new Vector3(Mathf.Sin(angle) * .40f, -.62f + .28f * i, Mathf.Cos(angle) * .40f);
                float size = (.11f + .05f * Rand(i, 141)) * (1f + .10f * Mathf.Sin(clock * 5f + i));
                fx.Sprite(FxShape.Soft, at, size * 2.2f, 0f, color, .6f, .3f);
                fx.Sprite(FxShape.Spore, at, size * 1.2f, i, FxCanvas.Ink, .6f, 1f);
                fx.Sprite(FxShape.Spore, at, size, i, color, 1f, 1f);
                float t = Mathf.Repeat(clock * .7f + Rand(i, 142), 1f);
                fx.Sprite(FxShape.Puff, at + new Vector3(0f, .1f + .5f * t, 0f), .10f + .10f * t, t * 2f + i, dark, Mathf.Sin(t * Mathf.PI) * .6f, .8f);
            }
        }

        /// <summary>A golden rim over the whole body, a small cap on the shoulder, two arrows over the head and the time left at the feet.</summary>
        void Frenzy(Vector3 chest, Color color, float left)
        {
            Color pale = Color.Lerp(color, Color.white, .6f);
            Glow(color, false);
            Countdown(Feet(chest, 1f), .85f, color, left);
            Vector3 shoulder = chest + fx.Right * -.30f + new Vector3(0f, .52f, 0f);
            float size = .19f * (1f + .06f * Mathf.Sin(clock * 9f));
            fx.Sprite(FxShape.Soft, shoulder, .34f, 0f, color, .8f, .2f);
            fx.Sprite(FxShape.Mushroom, shoulder, size * 1.18f, .25f, FxCanvas.Ink, .7f, 1f);
            fx.Sprite(FxShape.Mushroom, shoulder, size, .25f, color, 1f, 1f);
            float hop = .05f * Mathf.Sin(clock * 6f);
            for (int i = 0; i < 2; i++)
            {
                Vector3 at = chest + fx.Right * -.62f + new Vector3(0f, .74f + .19f * i + hop, 0f);
                fx.Sprite(FxShape.Chevron, at, .20f, 0f, FxCanvas.Ink, .6f, 1f);
                fx.Sprite(FxShape.Chevron, at, .16f, 0f, pale, 1f, 1f);
            }
            for (int i = 0; i < 9; i++)
            {
                float t = Mathf.Repeat(clock * 1.1f + Rand(i, 151), 1f);
                float angle = (i + Rand(i, 152)) / 9f * 2f * Mathf.PI;
                Vector3 at = chest + new Vector3(Mathf.Sin(angle) * .48f, -.9f + 2f * t, Mathf.Cos(angle) * .48f);
                fx.Along(FxShape.Soft, at, Vector3.up, .10f, .03f, pale, Mathf.Sin(t * Mathf.PI), .5f);
            }
        }

        void Ward(Vector3 chest, Color color)
        {
            for (int i = 0; i < 3; i++)
            {
                float angle = (i / 3f + clock * .25f) * 2f * Mathf.PI;
                Vector3 at = chest + new Vector3(Mathf.Sin(angle) * .75f, 0f, Mathf.Cos(angle) * .75f);
                fx.Sprite(FxShape.Shield, at, .24f, 0f, FxCanvas.Ink, .55f, 1f);
                fx.Sprite(FxShape.Shield, at, .19f, 0f, color, .95f, .9f);
            }
        }

        /// <summary>What teammates see of a cloaked friend: a body of clear violet glass, with leaves still coming off it.</summary>
        void Cloaked(Vector3 chest, Color color, float left)
        {
            Glow(color, true);
            Countdown(Feet(chest, 1f), .8f, color, left);
            for (int i = 0; i < 9; i++)
            {
                float t = Mathf.Repeat(clock * .45f + Rand(i, 161), 1f);
                float angle = (i / 9f + clock * .12f) * 2f * Mathf.PI;
                float far = .42f + .45f * t;
                Vector3 at = chest + new Vector3(Mathf.Sin(angle) * far, -.7f + 1.4f * Rand(i, 162) + .25f * t, Mathf.Cos(angle) * far);
                fx.Sprite(FxShape.Leaf, at, .10f + .05f * Rand(i, 163), angle + t * 2f, i % 3 == 0 ? new Color(.62f, .68f, .32f) : color, .85f * Mathf.Sin(t * Mathf.PI), .9f);
            }
        }

        /// <summary>All an enemy sees of a cloak, and only from close by: a pale figure with bent light running down it.</summary>
        void Shimmer(Vector3 chest)
        {
            fx.Figure(chest - new Vector3(0f, 1.1f, 0f), .018f, new Color(.80f, .64f, 1f), .38f, .14f);
            for (int i = 0; i < 9; i++)
            {
                float height = -1f + 1.85f * (i + Mathf.Repeat(clock * .6f, 1f)) / 9f;
                float wide = height > .55f ? .17f : .36f;
                float sway = .10f * Mathf.Sin(clock * 7f + i * 1.9f);
                Vector3 at = chest + new Vector3(0f, height, 0f) + fx.Right * sway;
                float alpha = .20f + .12f * Mathf.Sin(clock * 5f + i * 2.4f);
                fx.Line(at - fx.Right * wide, at, .05f, Color.white, 0f, alpha, .15f);
                fx.Line(at, at + fx.Right * wide, .05f, new Color(.80f, .66f, 1f), alpha, 0f, .15f);
            }
        }

        void Swarm(Vector3 chest)
        {
            AbilityLook look = AbilityLooks.Current.Ability("vampire_bats");
            for (int i = 0; i < 18; i++)
            {
                float angle = (Rand(i, 101) + clock * (1.6f + Rand(i, 102))) * 2f * Mathf.PI;
                float far = .15f + .55f * Rand(i, 103);
                Vector3 at = chest + new Vector3(Mathf.Sin(angle) * far, -.75f + 1.5f * Rand(i, 104) + .12f * Mathf.Sin(clock * 11f + i), Mathf.Cos(angle) * far);
                AbilityCasts.DrawBat(fx, at, .32f, clock * 28f + i, 1f, look, .5f * (Rand(i, 105) - .5f));
            }
        }
    }
}

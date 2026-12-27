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
        }

        /// <param name="friend">On the local player's team.</param>
        /// <param name="healing">Their gun is loaded with healing rounds.</param>
        public void Draw(HeroUnit unit, bool friend, bool healing)
        {
            if (!view.ChestOf(unit.playerId, out Vector3 chest))
            {
                return;
            }
            revealed = false;
            if (unit.stealthed && !friend)
            {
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
            Badges(chest + new Vector3(0f, BadgeHeight, 0f), revealed ? over : fx);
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
                    Rising(FxShape.Leaf, chest, look.main, 5, .13f, true);
                    break;
                case "poison":
                    Rising(FxShape.Soft, chest, look.main, 9, .13f, false);
                    break;
                case "bleed":
                    Falling(chest, look.main);
                    break;
                case "drain":
                    Falling(chest, look.main);
                    break;
                case "speed":
                    Speed(chest, look.main);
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

        /// <summary>A band wound around the mouth.</summary>
        void Gag(Vector3 chest, Color color)
        {
            GroundPatch ring = GroundPatch.Flat(chest + new Vector3(0f, .48f, 0f), .4f);
            fx.Arc(ring, .33f, .12f, 0f, 1f, FxCanvas.Ink, .7f, 1f);
            for (int i = 0; i < 8; i++)
            {
                float from = i / 8f + clock * .35f;
                fx.Arc(ring, .33f, .075f, from, from + .085f, color, 1f, 1f);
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

        void Rage(Vector3 chest, Color color, float left)
        {
            Color hot = new Color(1f, .42f, .10f);
            GroundPatch ring = Feet(chest, 1f);
            fx.Fill(ring, 0f, .95f, hot, .45f, .05f, .8f);
            Countdown(ring, .95f, color, left);
            Flames(chest, hot, color, 16, .34f);
            // Shoulders and fists burn hottest: the axe hits harder.
            for (int i = 0; i < 2; i++)
            {
                Vector3 at = chest + fx.Right * (i == 0 ? .42f : -.42f) + new Vector3(0f, .42f, 0f);
                float s = .36f + .05f * Mathf.Sin(clock * 17f + i * 2f);
                fx.Along(FxShape.Flame, at, new Vector3(0f, 1f, 0f), s, s * .5f, color, .95f, .7f);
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

        void Speed(Vector3 chest, Color color)
        {
            for (int i = 0; i < 6; i++)
            {
                float t = Mathf.Repeat(clock * 1.7f + i / 6f, 1f);
                float side = i % 2 == 0 ? .46f : -.46f;
                Vector3 at = chest + fx.Right * side + new Vector3(0f, -1f + 1.7f * t, 0f);
                float alpha = Mathf.Sin(t * Mathf.PI);
                fx.Sprite(FxShape.Chevron, at, .19f, 0f, FxCanvas.Ink, .5f * alpha, 1f);
                fx.Sprite(FxShape.Chevron, at, .145f, 0f, color, alpha, 1f);
            }
        }

        /// <summary>Mushrooms sprouting on the shoulders, spores, and the time left at the feet.</summary>
        void Frenzy(Vector3 chest, Color color, float left)
        {
            Countdown(Feet(chest, 1f), .85f, color, left);
            for (int i = 0; i < 3; i++)
            {
                float size = (i == 1 ? .24f : .18f) * (1f + .08f * Mathf.Sin(clock * 9f + i * 2f));
                Vector3 at = chest + fx.Right * ((i - 1) * .36f) + new Vector3(0f, i == 1 ? .92f : .50f, 0f);
                fx.Sprite(FxShape.Mushroom, at, size * 1.18f, (1 - i) * .35f, FxCanvas.Ink, .7f, 1f);
                fx.Sprite(FxShape.Mushroom, at, size, (1 - i) * .35f, color, 1f, 1f);
            }
            Speed(chest, color);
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

        /// <summary>What teammates see of a cloaked friend.</summary>
        void Cloaked(Vector3 chest, Color color, float left)
        {
            Countdown(Feet(chest, 1f), .8f, color, left);
            for (int i = 0; i < 5; i++)
            {
                float angle = (i / 5f + clock * .3f) * 2f * Mathf.PI;
                Vector3 at = chest + new Vector3(Mathf.Sin(angle) * .6f, .35f * Mathf.Sin(clock * 2f + i * 1.7f), Mathf.Cos(angle) * .6f);
                fx.Sprite(FxShape.Leaf, at, .13f, angle, color, .8f, .9f);
            }
        }

        /// <summary>All an enemy sees of a cloak, and only from close by: a pale figure with bent light running down it.</summary>
        void Shimmer(Vector3 chest)
        {
            fx.Figure(chest - new Vector3(0f, 1.1f, 0f), .018f, new Color(.86f, .78f, 1f), .38f, .16f);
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
                AbilityCasts.DrawBat(fx, at, .30f, clock * 28f + i, 1f, look.main, look.second);
            }
        }
    }
}

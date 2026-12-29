using System;
using System.Collections.Generic;
using DuckAndCover.Core;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>
    /// What an ability looks like the moment it is used: the throw, the warning before a delayed blast, the
    /// burst, the dash. Everything here is drawn from its age, and ends by itself. Areas are drawn at the size
    /// the rules use, so what a player sees is what can reach them.
    /// </summary>
    public class AbilityCasts
    {
        /// <summary>One use of an ability, with the numbers it had when it was used.</summary>
        public class Cast
        {
            public AbilityLook look;
            public AbilityDef def;
            public int casterId;
            public bool friend;
            public Vector3 hand;
            public Vector3 aim;
            public Vector3[] points;
            public int[] targets;
            public float radius;
            /// <summary>Seconds until its effects land.</summary>
            public float fuse;
            /// <summary>Seconds its own dash takes, or 0.</summary>
            public float dash;
            /// <summary>The area effects push enemies away from where it started (Lancer's Repulse).</summary>
            public bool pushes;
            /// <summary>How wide a wall it puts up, or 0.</summary>
            public float wallWidth;
        }

        class Running
        {
            public float age;
            public float life;
            public Action<float> draw;
        }

        class Trail
        {
            public readonly List<Vector3> points = new List<Vector3>();
            public readonly List<float> times = new List<float>();
        }

        private readonly AbilityView view;
        private readonly FxCanvas fx;
        private readonly List<Running> running = new List<Running>();
        private readonly List<Vector3> band = new List<Vector3>();
        private readonly List<float> strengths = new List<float>();
        private readonly List<int> peeled = new List<int>();
        private int seeds;

        public AbilityCasts(AbilityView view, FxCanvas fx)
        {
            this.view = view;
            this.fx = fx;
        }

        public void Clear()
        {
            running.Clear();
        }

        public void Draw(float dt)
        {
            peeled.Clear();
            for (int i = running.Count - 1; i >= 0; i--)
            {
                Running r = running[i];
                r.age += dt;
                if (r.age >= r.life)
                {
                    running.RemoveAt(i);
                    continue;
                }
                r.draw(r.age);
            }
        }

        void Play(float life, Action<float> draw)
        {
            running.Add(new Running { life = life, draw = draw });
        }

        public void Start(Cast c)
        {
            switch (c.look.style)
            {
                case "none":
                    break;
                case "dash":
                    Dash(c);
                    break;
                case "mark":
                    Mark(c);
                    break;
                case "firebomb":
                    Firebomb(c);
                    break;
                case "launch":
                    Launch(c);
                    break;
                case "slam":
                    Slam(c);
                    break;
                case "throw":
                    foreach (Vector3 point in c.points)
                    {
                        Throw(c, point, .18f);
                    }
                    break;
                case "purge":
                    Purge(c);
                    break;
                case "rounds":
                    Rounds(c);
                    break;
                case "vanish":
                    Vanish(c.casterId, c.look.main);
                    break;
                case "stim":
                    Stim(c);
                    break;
                case "hush":
                    Hush(c);
                    break;
                case "leap":
                    Leap(c);
                    break;
                case "axe":
                    AxeThrow(c);
                    break;
                case "rage":
                    Rage(c);
                    break;
                case "shrapnel":
                    Shrapnel(c);
                    break;
                case "knife":
                    Knife(c);
                    break;
                case "rot":
                    Rot(c);
                    break;
                case "frenzy":
                    Frenzy(c);
                    break;
                case "bats":
                    Bats(c);
                    break;
                case "grasp":
                    break;
                case "sweep":
                    Sweep(c);
                    break;
                default:
                    Plain(c);
                    break;
            }
        }

        // ============================================================================
        // Parts the abilities share
        // ============================================================================

        static float Rand(int seed, int i)
        {
            return FxShapes.Random01(seed, i);
        }

        /// <summary>Quick at first, then settling: how a blast grows.</summary>
        static float Out(float t)
        {
            float left = 1f - Mathf.Clamp01(t);
            return 1f - left * left * left;
        }

        /// <summary>1, falling to 0 over the last part of a life.</summary>
        static float Fade(float age, float life, float over)
        {
            return Mathf.Clamp01((life - age) / over);
        }

        /// <summary>
        /// The edge of an area: a dark line, then blue-white for this player's team or red for the other. Red
        /// teeth mean that standing here hurts; red dashes, that it only helps the other team. The bright part runs
        /// down with the time that is left.
        /// </summary>
        public static void Rim(FxCanvas fx, GroundPatch patch, float radius, bool friend, bool hurts, float left, Color hero, float alpha)
        {
            Color side = friend ? AbilityLooks.Friend : AbilityLooks.Foe;
            if (!friend && !hurts)
            {
                fx.Dashes(patch, radius - .07f, .15f, 0f, 1f, FxCanvas.Ink, .55f * alpha, 1f);
                fx.Dashes(patch, radius - .05f, .085f, 0f, 1f, side, .34f * alpha, 1f);
                fx.Dashes(patch, radius - .05f, .085f, 0f, Mathf.Clamp01(left), side, alpha, 1f);
                return;
            }
            fx.Arc(patch, radius - .09f, .19f, 0f, 1f, FxCanvas.Ink, .62f * alpha, 1f);
            fx.Arc(patch, radius - .05f, .075f, 0f, 1f, side, .34f * alpha, 1f);
            fx.Arc(patch, radius - .05f, .085f, 0f, Mathf.Clamp01(left), side, alpha, 1f);
            fx.Arc(patch, radius - .21f, .04f, 0f, 1f, hero, .9f * alpha, 1f);
            if (hurts && !friend)
            {
                fx.Teeth(patch, radius - .16f, .30f, side, .95f * alpha);
            }
        }

        /// <summary>Pieces thrown out of a point, falling and slowing. Drawn from the age alone.</summary>
        void Burst(FxShape shape, int seed, float age, Vector3 from, int count, float speed, float rise, float gravity, float life, float size, float stretch, Color a, Color b, float cover)
        {
            for (int i = 0; i < count; i++)
            {
                float lasts = life * (.6f + .4f * Rand(seed, i * 5));
                if (age >= lasts)
                {
                    continue;
                }
                float turn = (i + Rand(seed, i * 5 + 1)) / count * 2f * Mathf.PI;
                float fast = speed * (.55f + .45f * Rand(seed, i * 5 + 2));
                Vector3 v = new Vector3(Mathf.Sin(turn) * fast, rise * (.4f + .8f * Rand(seed, i * 5 + 3)), Mathf.Cos(turn) * fast);
                float slowed = (1f - Mathf.Exp(-3f * age)) / 3f;
                Vector3 at = from + v * slowed + new Vector3(0f, -.5f * gravity * age * age, 0f);
                float t = age / lasts;
                Color color = Color.Lerp(a, b, t);
                float alpha = Mathf.Clamp01((1f - t) * 2f);
                float s = size * (.7f + .6f * Rand(seed, i * 5 + 4));
                if (stretch > 0f)
                {
                    Vector3 now = v * Mathf.Exp(-3f * age) + new Vector3(0f, -gravity * age, 0f);
                    fx.Along(shape, at, now, s * stretch, s, color, alpha, cover);
                }
                else
                {
                    fx.Sprite(shape, at, s, turn + age * 4f * (Rand(seed, i) - .5f), color, alpha, cover);
                }
            }
        }

        /// <summary>Soft clouds that swell where they are and thin out.</summary>
        void Puffs(int seed, float age, float life, Vector3 at, float spread, int count, float size, Color color, float alpha)
        {
            for (int i = 0; i < count; i++)
            {
                float turn = (i + .5f * Rand(seed, i)) / count * 2f * Mathf.PI;
                float far = spread * (.35f + .65f * Rand(seed, i + 40)) * Out(age / life);
                Vector3 p = at + new Vector3(Mathf.Sin(turn) * far, .15f + (.3f + .6f * Rand(seed, i + 80)) * age, Mathf.Cos(turn) * far);
                float t = age / life;
                fx.Sprite(FxShape.Puff, p, size * (.6f + .7f * Out(t)), turn + age * .4f, color, alpha * (1f - t) * Mathf.Clamp01(age * 14f + .3f), .85f);
            }
        }

        void Flash(float age, float life, Vector3 at, float size, Color color)
        {
            if (age >= life)
            {
                return;
            }
            float left = 1f - age / life;
            fx.Sprite(FxShape.Soft, at, size, 0f, color, left, .2f);
            fx.Sprite(FxShape.Glint, at, size * (.35f + .25f * left), .4f, Color.white, left * left, .1f);
        }

        /// <summary>A flash on the ground, held up far enough that the floor doesn't cut it off in a straight line.</summary>
        void GroundFlash(float age, float life, Vector3 at, float size, Color color)
        {
            Flash(age, life, at + new Vector3(0f, size * .55f, 0f), size, color);
        }

        /// <summary>A thrown thing on its way: the model on a low arc, with a streak behind it.</summary>
        void Fly(Cast c, Vector3 to, float age, float flight)
        {
            const int Pieces = 12;
            float height = .10f * (to - c.hand).magnitude;
            float head = Mathf.Clamp01(age / flight);
            float tail = Mathf.Clamp01((age - .16f) / flight);
            float alpha = Mathf.Clamp01(1f - (age - flight) / .16f);
            Vector3 before = OnArc(c.hand, to, height, tail);
            for (int i = 1; i <= Pieces; i++)
            {
                Vector3 now = OnArc(c.hand, to, height, Mathf.Lerp(tail, head, (float)i / Pieces));
                float strong = (float)i / Pieces * alpha;
                fx.Line(before, now, .15f, FxCanvas.Ink, strong * .4f, strong * .4f, 1f);
                fx.Line(before, now, .10f, c.look.main, strong * .9f, strong * .9f, .7f);
                before = now;
            }
            if (age < flight && c.look.prop != "")
            {
                view.ShowProp(c, c.look.prop, before, Quaternion.Euler(age * 900f, age * 300f, 0f), 1f);
            }
        }

        static Vector3 OnArc(Vector3 from, Vector3 to, float height, float t)
        {
            return Vector3.Lerp(from, to, t) + new Vector3(0f, height * 4f * t * (1f - t), 0f);
        }

        void Throw(Cast c, Vector3 to, float flight)
        {
            Play(flight + .16f, age => Fly(c, to, age, flight));
        }

        /// <summary>An area that will go off: its true edge at once, and a floor that fills up as the time runs out.</summary>
        void Warn(Cast c, GroundPatch patch, float age)
        {
            float t = Mathf.Clamp01(age / c.fuse);
            float blink = t > .6f ? .75f + .25f * Mathf.Sin(age * 45f) : 1f;
            Rim(fx, patch, patch.radius, c.friend, true, 1f, c.look.main, blink * Mathf.Clamp01(age * 16f));
            Color fill = c.friend ? c.look.main : Color.Lerp(c.look.main, AbilityLooks.Foe, .5f);
            fx.Fill(patch, 0f, patch.radius * t, fill, .14f, .42f, .9f);
            fx.Arc(patch, Mathf.Max(.05f, patch.radius * t), .06f, 0f, 1f, c.look.second, .95f, 1f);
        }

        void Shockwave(GroundPatch patch, float age, float life, Color color, float width)
        {
            if (age >= life)
            {
                return;
            }
            float t = age / life;
            float reach = patch.radius * Out(t);
            fx.Arc(patch, reach, width * 1.7f, 0f, 1f, FxCanvas.Ink, .4f * (1f - t), 1f);
            fx.Arc(patch, reach, width, 0f, 1f, color, 1f - t * t, .8f);
        }

        bool ChestOf(int id, out Vector3 chest)
        {
            return view.ChestOf(id, out chest);
        }

        Vector3 FeetOf(int id, Vector3 otherwise)
        {
            if (CombatView.Instance != null && CombatView.Instance.DrawnFeet(id, out Vector3 feet))
            {
                return feet;
            }
            return otherwise;
        }

        /// <summary>Follows a hero for a while and leaves a band behind them. Drawn at some height and to one side.</summary>
        void Follow(int id, float record, float keep, float height, float side, float halfWidth, Color color, float cover)
        {
            Trail trail = new Trail();
            Play(record + keep, age =>
            {
                if (age <= record && CombatView.Instance != null && CombatView.Instance.DrawnFeet(id, out Vector3 feet))
                {
                    trail.points.Add(feet);
                    trail.times.Add(age);
                }
                band.Clear();
                strengths.Clear();
                for (int i = 0; i < trail.points.Count; i++)
                {
                    float strength = 1f - (age - trail.times[i]) / keep;
                    Vector3 along = trail.points[Mathf.Min(i + 1, trail.points.Count - 1)] - trail.points[Mathf.Max(0, i - 1)];
                    if (strength > 0f && along.sqrMagnitude > .0001f)
                    {
                        band.Add(trail.points[i] + new Vector3(along.z, 0f, -along.x).normalized * side + new Vector3(0f, height, 0f));
                        strengths.Add(strength);
                    }
                }
                fx.Ribbon(band, strengths, halfWidth, color, cover);
            });
        }

        /// <summary>Thin streams of blood from someone to the hero who takes their health: they fly to him and are gone.</summary>
        void Drain(int fromId, int toId, Color color)
        {
            int seed = seeds++;
            const float Life = .75f;
            const int Streams = 3;
            const int Pieces = 18;
            Color shine = Color.Lerp(color, Color.white, .45f);
            Play(Life, age =>
            {
                if (!ChestOf(fromId, out Vector3 from) || !ChestOf(toId, out Vector3 to))
                {
                    return;
                }
                // To his hands, not into his face: the middle of his own view stays clear.
                to += new Vector3(0f, view.IsLocal(toId) ? -.35f : 0f, 0f);
                Vector3 across = Vector3.Cross(Vector3.up, to - from).normalized;
                float left = Fade(age, Life, .25f);
                float head = Out(age / .45f);
                float tail = Mathf.Clamp01((age - .25f) / .5f);
                for (int i = 0; i < Streams; i++)
                {
                    Vector3 swing = across * ((i - 1) * .45f) + new Vector3(0f, .25f + .5f * Rand(seed, i), 0f);
                    band.Clear();
                    strengths.Clear();
                    for (int k = 0; k <= Pieces; k++)
                    {
                        float share = (float)k / Pieces;
                        float t = Mathf.Lerp(tail, head, share);
                        float wave = Mathf.Sin(t * 9f + i * 2f + age * 8f) * .07f;
                        band.Add(Vector3.Lerp(from + new Vector3(0f, -.25f + .2f * i, 0f), to, t) + swing * (4f * t * (1f - t) * .5f) + new Vector3(0f, wave, 0f));
                        strengths.Add(Mathf.Sqrt(Mathf.Sin(Mathf.PI * Mathf.Clamp(share, .03f, .97f))) * left);
                    }
                    fx.Ribbon(band, strengths, .055f, FxCanvas.Ink, .6f);
                    fx.Ribbon(band, strengths, .042f, color, 1f);
                    fx.Ribbon(band, strengths, .013f, shine, .9f);
                }
            });
        }

        // ============================================================================
        // Lancer
        // ============================================================================

        void Dash(Cast c)
        {
            Vector3 start = FeetOf(c.casterId, c.hand - new Vector3(0f, 1.3f, 0f));
            if (view.IsLocal(c.casterId))
            {
                RushPast(c);
            }
            else
            {
                Boots(c, .14f, .22f);
                Boots(c, -.14f, .42f);
            }
            // Dust kicked up where he pushed off.
            Color dust = new Color(.86f, .74f, .56f);
            Color pebble = new Color(.52f, .40f, .28f);
            Vector3 flat = new Vector3(c.aim.x, 0f, c.aim.z).normalized;
            int seed = seeds++;
            Play(.6f, age =>
            {
                Puffs(seed, age, .6f, start - flat * (.2f + age), .75f, 9, .42f, dust, .62f);
                Burst(FxShape.Shard, seed, age, start + new Vector3(0f, .1f, 0f), 7, 2f, 2.4f, 9f, .5f, .045f, 1f, pebble, pebble, 1f);
            });
            if (c.pushes)
            {
                GroundPatch patch = GroundPatch.Measure(view.Ground(start), c.radius);
                Play(.45f, age => Shockwave(patch, age, .45f, c.look.main, .22f));
            }
        }

        /// <summary>
        /// The streak one boot leaves: it hangs off the boot and sinks to the floor behind. Long and blue-white for
        /// his team; short, his own blue and pale at the boot for an enemy.
        /// </summary>
        void Boots(Cast c, float side, float height)
        {
            float keep = c.friend ? .30f : .12f;
            Color glow = c.friend ? AbilityLooks.Friend : c.look.main;
            Color core = c.friend ? Color.white : c.look.second;
            Trail trail = new Trail();
            float record = c.dash + .04f;
            Play(record + keep, age =>
            {
                if (age <= record && CombatView.Instance != null && CombatView.Instance.DrawnFeet(c.casterId, out Vector3 feet))
                {
                    trail.points.Add(feet);
                    trail.times.Add(age);
                }
                band.Clear();
                strengths.Clear();
                int last = trail.points.Count - 1;
                int first = 0;
                while (first < last && age - trail.times[first] > keep)
                {
                    first++;
                }
                Vector3 whole = last < 0 ? Vector3.zero : trail.points[last] - trail.points[first];
                if (whole.magnitude < .15f)
                {
                    return;
                }
                Vector3 across = new Vector3(whole.z, 0f, -whole.x).normalized * side;
                float alpha = Fade(age, record + keep, keep);
                const int Pieces = 14;
                for (int i = 0; i <= Pieces; i++)
                {
                    // Thin at both ends, widest just behind the boot.
                    float t = (float)i / Pieces;
                    float step = Mathf.Lerp(first, last, t);
                    int k = Mathf.Min((int)step, last - 1);
                    Vector3 at = Vector3.Lerp(trail.points[k], trail.points[k + 1], step - k);
                    band.Add(at + across + new Vector3(0f, .05f + height * t * t, 0f));
                    strengths.Add(t * Mathf.Clamp01((1f - t) * 6f + .15f) * alpha);
                }
                fx.Ribbon(band, strengths, .13f, FxCanvas.Ink, .35f);
                fx.Ribbon(band, strengths, .10f, glow, .75f);
                fx.Ribbon(band, strengths, .035f, core, .9f);
            });
        }

        /// <summary>His own dash through his own eyes: two short lines at each edge of the view, and a clear middle.</summary>
        void RushPast(Cast c)
        {
            float life = c.dash + .10f;
            Play(life, age =>
            {
                float left = Fade(age, life, .10f) * Mathf.Clamp01(age * 25f);
                Camera cam = Camera.main;
                float high = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
                float wide = high * cam.aspect;
                Vector3 ahead = Vector3.Cross(fx.Right, fx.Up);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 off = fx.Right * (i < 2 ? wide : -wide) * .97f + fx.Up * (high * (i % 2 == 0 ? .16f : -.16f));
                    float near = Mathf.Lerp(1.25f, 1.02f, Mathf.Repeat(age * 6f + i * .25f, 1f));
                    fx.Line(fx.Eye + ahead * near + off, fx.Eye + ahead * (near + .22f) + off, .010f, AbilityLooks.Friend, .85f * left, .25f * left, .7f);
                }
            });
        }

        /// <summary>One amber tracer along the shot. Where it lands on someone: four short corners and a few sparks.</summary>
        void Mark(Cast c)
        {
            const float Travel = .07f;
            // It starts right beside his own eyes.
            float thin = view.IsLocal(c.casterId) ? .45f : 1f;
            bool hit = c.targets.Length > 0;
            foreach (Vector3 point in c.points)
            {
                Vector3 to = point;
                Vector3 back = (c.hand - to).normalized;
                int seed = seeds++;
                Play(.45f, age =>
                {
                    Vector3 head = Vector3.Lerp(c.hand, to, age / Travel);
                    Vector3 tail = Vector3.Lerp(c.hand, to, (age - .06f) / .12f);
                    float left = Fade(age, .20f, .08f);
                    fx.Line(tail, head, .13f * thin, FxCanvas.Ink, 0f, left * .4f, 1f);
                    fx.Line(tail, head, .09f * thin, c.look.main, left * .15f, left, .8f);
                    fx.Line(tail, head, .030f * thin, c.look.second, left * .3f, left, .5f);
                    float after = age - Travel * .7f;
                    if (after < 0f)
                    {
                        return;
                    }
                    if (hit)
                    {
                        Corners(to, Mathf.Lerp(.42f, .26f, Out(after / .10f)), c.look.main, Fade(after, .24f, .10f));
                        Flash(after, .10f, to, .35f, c.look.second);
                    }
                    Burst(FxShape.Soft, seed, after, to + back * .25f, hit ? 12 : 6, 4.5f, 3.5f, 11f, .32f, .035f, 6f, c.look.second, c.look.main, .6f);
                });
            }
        }

        /// <summary>Four open corners around a point, facing the eye.</summary>
        void Corners(Vector3 at, float half, Color color, float alpha)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 u = fx.Right * (i < 2 ? half : -half);
                Vector3 w = fx.Up * (i % 2 == 0 ? half : -half);
                fx.InkLine(at + u + w, at + u * .4f + w, .022f, color, alpha);
                fx.InkLine(at + u + w, at + u + w * .4f, .022f, color, alpha);
            }
        }

        void Firebomb(Cast c)
        {
            Color spark = new Color(1f, .83f, .52f);
            Color smoke = new Color(.30f, .26f, .25f);
            foreach (Vector3 point in c.points)
            {
                Vector3 to = point;
                GroundPatch patch = GroundPatch.Measure(view.Ground(point), c.radius);
                int seed = seeds++;
                Throw(c, point, .10f);
                Play(1.1f, age =>
                {
                    Sparks(seed, age, c.hand, to, .10f, spark, c.look.main);
                    // The burst's true edge, for the blast alone. The fire that stays is wider and has an edge of its own.
                    Vector3 low = patch.center + new Vector3(0f, .4f, 0f);
                    GroundFlash(age, .12f, low, c.radius * .32f, c.look.second);
                    Shockwave(patch, age, .22f, c.look.second, .16f);
                    float rim = Fade(age, .34f, .14f) * Mathf.Clamp01((age - .06f) * 20f);
                    fx.Arc(patch, c.radius, .09f, 0f, 1f, FxCanvas.Ink, rim * .4f, 1f);
                    fx.Arc(patch, c.radius, .05f, 0f, 1f, c.look.second, rim * .92f, 1f);
                    Puffs(seed + 5000, age, .32f, low, c.radius * .55f, 9, .75f, c.look.main, .95f);
                    Burst(FxShape.Soft, seed + 9000, age, low, 18, 9f, 8f, 14f, .7f, .05f, 4f, c.look.second, c.look.main, .4f);
                    Puffs(seed, age, 1.1f, low, c.radius * .4f, 6, .7f, smoke, .45f);
                });
            }
        }

        /// <summary>
        /// A throw still in the hand, for the thrower alone: its path in dashes, a circle where it will burst, and a
        /// broken line as far as what it leaves behind will reach.
        /// </summary>
        public void Aim(AbilityLook look, Vector3 hand, Vector3 to, float burst, float after)
        {
            const int Dashes = 14, Pieces = 36;
            float height = .10f * (to - hand).magnitude;
            for (int i = 2; i < Dashes; i++)
            {
                Vector3 a = OnArc(hand, to, height, (float)i / Dashes);
                Vector3 b = OnArc(hand, to, height, (i + .5f) / Dashes);
                // Thin beside the thrower's own eyes.
                float wide = .035f * Mathf.Clamp01((a - fx.Eye).magnitude / 7f);
                fx.Line(a, b, wide * 1.7f, FxCanvas.Ink, .45f, .45f, 1f);
                fx.Line(a, b, wide, look.second, .9f, .9f, 1f);
            }
            GroundPatch patch = GroundPatch.Measure(view.Ground(to), Mathf.Max(burst, after));
            fx.Fill(patch, 0f, burst, look.main, .10f, .26f, .8f);
            fx.Arc(patch, burst, .11f, 0f, 1f, FxCanvas.Ink, .6f, 1f);
            fx.Arc(patch, burst, .06f, 0f, 1f, look.second, 1f, 1f);
            fx.Arc(patch, .14f, .10f, 0f, 1f, FxCanvas.Ink, .6f, 1f);
            fx.Arc(patch, .14f, .06f, 0f, 1f, look.second, 1f, 1f);
            if (after <= burst)
            {
                return;
            }
            for (int i = 0; i < Pieces; i++)
            {
                fx.Arc(patch, after, .10f, (float)i / Pieces, (i + .5f) / Pieces, FxCanvas.Ink, .6f, 1f);
                fx.Arc(patch, after, .055f, (float)i / Pieces, (i + .5f) / Pieces, look.main, .95f, 1f);
            }
        }

        /// <summary>Sparks shed along a throw. They hang where the canister passed and drop, so the path can still be read.</summary>
        void Sparks(int seed, float age, Vector3 from, Vector3 to, float flight, Color hot, Color cool)
        {
            const int Count = 30;
            const float Life = .45f;
            float height = .10f * (to - from).magnitude;
            for (int i = 0; i < Count; i++)
            {
                float t = (float)i / Count;
                float since = age - t * flight;
                float life = Life * (.5f + .5f * Rand(seed, i));
                if (since < 0f || since > life)
                {
                    continue;
                }
                Vector3 drift = new Vector3(Rand(seed, i + 60) - .5f, .3f, Rand(seed, i + 90) - .5f) * (since * 1.4f) - new Vector3(0f, 2.5f * since * since, 0f);
                float left = 1f - since / life;
                Vector3 at = OnArc(from, to, height, t) + drift;
                // Small beside the thrower's own eyes.
                float size = .10f * Mathf.Clamp01((at - fx.Eye).magnitude / 5f);
                fx.Sprite(FxShape.Soft, at, size * (.4f + .6f * left), 0f, Color.Lerp(cool, hot, left), left, .7f);
            }
        }

        // ============================================================================
        // Bulwark
        // ============================================================================

        void Launch(Cast c)
        {
            int seed = seeds++;
            Play(.4f, age =>
            {
                if (ChestOf(c.casterId, out Vector3 chest))
                {
                    Vector3 back = chest + new Vector3(0f, .7f, 0f) - new Vector3(c.aim.x, 0f, c.aim.z).normalized * .6f;
                    Flash(age, .15f, back, .6f, c.look.second);
                    Burst(FxShape.Soft, seed, age, back, 10, 2f, 3f, 6f, .35f, .05f, 2f, c.look.second, c.look.main, .4f);
                }
            });
        }

        /// <summary>The floor breaks open along a line and the wall comes up through it: dust and chips of stone.</summary>
        void Slam(Cast c)
        {
            Vector3 facing = new Vector3(c.aim.x, 0f, c.aim.z).normalized;
            foreach (Vector3 point in c.points)
            {
                Dust(view.Ground(point), new Vector3(facing.z, 0f, -facing.x), c.wallWidth * .5f, 1.1f);
            }
        }

        void Dust(Vector3 floor, Vector3 along, float half, float life)
        {
            Color dust = new Color(.80f, .70f, .56f);
            Color stone = new Color(.56f, .48f, .40f);
            Vector3 across = new Vector3(along.z, 0f, -along.x);
            int seed = seeds++;
            const int Spots = 17;
            Play(life, age =>
            {
                for (int i = 0; i < Spots; i++)
                {
                    Vector3 at = floor + along * Mathf.Lerp(-half, half, (float)i / (Spots - 1)) + across * (i % 2 == 0 ? .35f : -.35f);
                    Puffs(seed + i * 7, age, life * (.7f + .3f * Rand(seed, i)), at, .7f, 3, .58f, dust, .50f);
                    Burst(FxShape.Chunk, seed + i * 7, age, at + new Vector3(0f, .1f, 0f), 3, 2.2f, 4.5f, 13f, .8f, .09f, 0f, stone, stone, 1f);
                }
            });
        }

        /// <summary>The wall's time is up: it drops back into the floor. It no longer stops anyone.</summary>
        public void Retract(string piece, Vector3 at, Quaternion facing, Vector3 size, float height, float width)
        {
            const float Life = .22f;
            object key = new object();
            Dust(at, facing * new Vector3(1f, 0f, 0f), width * .5f, .7f);
            Play(Life, age =>
            {
                float t = age / Life;
                view.ShowProp(key, piece, at - new Vector3(0f, height * t * t, 0f), facing, size);
            });
        }

        /// <summary>The wall cracks a step further: dust shaken out of it and splinters off both faces.</summary>
        public void Crack(Vector3 at, Quaternion facing, float width, float height)
        {
            Color dust = new Color(.62f, .55f, .50f);
            Color paint = new Color(.72f, .20f, .17f);
            Color hot = new Color(1f, .74f, .40f);
            int seed = seeds++;
            Play(.7f, age =>
            {
                for (int i = 0; i < 10; i++)
                {
                    float side = i % 2 == 0 ? .25f : -.25f;
                    Vector3 spot = at + facing * new Vector3((i / 9f - .5f) * width * .8f, height * (.35f + .5f * Rand(seed, i)), side);
                    Puffs(seed + i * 5, age, .6f, spot, .25f, 2, .34f, dust, .50f);
                    Burst(FxShape.Shard, seed + i * 5, age, spot, 3, 2f, 1.5f, 11f, .7f, .10f, 0f, paint, dust, 1f);
                    Burst(FxShape.Soft, seed + i * 5 + 2, age, spot, 3, 2.6f, 2f, 9f, .35f, .028f, 5f, Color.white, hot, .5f);
                }
            });
        }

        /// <summary>
        /// The wall is destroyed: its plates shear off to both ends and fall in two low heaps, and the middle of the lane is open at once.
        /// Nothing stands any more by the time a player could run at it, and nothing here stops a shot.
        /// </summary>
        public void Shatter(string piece, Vector3 at, Quaternion facing, Vector3 size, float height, float width, Vector3 away)
        {
            const float Life = 1.5f;
            const float Gravity = 20f;
            const float Lying = .13f;
            object key = new object();
            int seed = seeds++;
            Color dust = new Color(.66f, .58f, .50f);
            Color hot = new Color(1f, .66f, .28f);
            Color steel = new Color(.24f, .23f, .28f);
            Vector3 side = facing * new Vector3(1f, 0f, 0f);
            Vector3 push = Quaternion.Inverse(facing) * away;
            Dust(at, side, width * .5f, 1f);
            Play(Life, age =>
            {
                GameObject wall = view.ShowProp(key, piece, at, facing, size);
                if (wall == null)
                {
                    return;
                }
                int i = 0;
                foreach (Transform slab in wall.transform)
                {
                    i++;
                    if (slab.gameObject.name.StartsWith("bodyPost", StringComparison.Ordinal))
                    {
                        // The rails are left standing for a blink, then go down.
                        float down = Mathf.Clamp01((age - .25f) / .3f);
                        slab.localPosition = new Vector3(0f, -(height + .2f) / size.y * down * down, 0f);
                        continue;
                    }
                    Vector3 middle = slab.GetComponent<MeshFilter>().sharedMesh.bounds.center;
                    float outward = middle.x < 0f ? -1f : 1f;
                    // They end in two low heaps at the ends, the middle of the lane is open.
                    float heap = .13f + .34f * Rand(seed + 6, i);
                    float high = middle.y * size.y;
                    float up = .6f + 2f * Rand(seed, i);
                    // When it reaches the floor; after that it lies still.
                    float land = (up + Mathf.Sqrt(up * up + 2f * Gravity * Mathf.Max(0f, high - heap))) / Gravity;
                    float t = Mathf.Min(age, land);
                    Vector3 rest = new Vector3(outward * (2.5f + 1.5f * Rand(seed + 2, i)), 0f, push.z * (.1f + 1.1f * Rand(seed + 1, i)));
                    Vector3 moved = new Vector3(Mathf.Lerp(middle.x, rest.x, t / land), middle.y + (up * t - .5f * Gravity * t * t) / size.y, middle.z + rest.z * t / land);
                    moved.y = Mathf.Max(moved.y, heap / size.y);
                    float turned = t / land;
                    Quaternion spin = Quaternion.Euler(push.z * (70f + 35f * Rand(seed + 4, i)) * turned, (Rand(seed + 3, i) - .5f) * 90f * turned, -outward * 70f * turned * (1f - turned));
                    // At the end the pieces shrink away.
                    float left = Mathf.Clamp01((Life - age) / .25f);
                    slab.localScale = Vector3.one * left;
                    slab.localRotation = spin;
                    slab.localPosition = moved - spin * (middle * left);
                }
                for (int end = -1; end <= 1; end += 2)
                {
                    // Sparks where the plates tore off the rails.
                    Vector3 rail = at + side * (end * width * .45f) + new Vector3(0f, height * .8f, 0f);
                    Burst(FxShape.Soft, seed + 90 + end, age, rail, 12, 3f, 2.5f, 9f, .6f, .035f, 6f, Color.white, hot, .5f);
                }
                for (int k = 0; k < 7; k++)
                {
                    Vector3 spot = at + side * ((k / 6f - .5f) * width * .85f) + new Vector3(0f, height * (.25f + .55f * Rand(seed + 5, k)), 0f);
                    Puffs(seed + k * 9, age, .55f, spot, .5f, 3, .70f, dust, .45f);
                    Burst(FxShape.Chunk, seed + k * 9, age, spot, 5, 4.2f, 3f, 14f, .9f, .11f, 0f, steel, steel, 1f);
                    Burst(FxShape.Soft, seed + k * 9 + 4, age, spot, 6, 5f, 3f, 11f, .45f, .035f, 5f, Color.white, hot, .5f);
                }
            });
        }

        /// <summary>A bullet stopping on steel.</summary>
        public void SteelSpark(Vector3 at, Vector3 back)
        {
            Color hot = new Color(1f, .74f, .40f);
            int seed = seeds++;
            Play(.28f, age =>
            {
                Flash(age, .10f, at + back * .05f, .32f, hot);
                Burst(FxShape.Soft, seed, age, at + back * .08f, 9, 3.2f, 2.6f, 11f, .28f, .028f, 5f, new Color(1f, .93f, .75f), hot, .5f);
            });
        }

        /// <summary>His shield is broken: its edge jumps apart in two halves, and that is all. Nothing left stops a shot.</summary>
        public void Split(Vector3 at, Quaternion facing, float width, float height, Color color)
        {
            const float Life = .26f;
            int seed = seeds++;
            Vector3 across = facing * new Vector3(1f, 0f, 0f);
            Play(Life, age =>
            {
                float left = 1f - age / Life;
                float apart = .10f + .5f * Out(age / Life);
                float blink = Mathf.Repeat(age, .08f) < .05f ? 1f : .35f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 foot = at + across * (side * (width * .5f + apart));
                    Vector3 top = foot + new Vector3(0f, height, 0f);
                    fx.InkLine(foot, top, .05f, color, left * blink);
                    fx.InkLine(top, top - across * (side * width * .42f), .05f, color, left * blink);
                    fx.InkLine(foot, foot - across * (side * width * .36f), .05f, color, left * blink);
                    Burst(FxShape.Shard, seed + side, age, top - across * (side * width * .3f) - new Vector3(0f, height * .4f, 0f), 7, 2.2f, 2f, 9f, Life, .10f, 1.4f, Color.white, color, .8f);
                }
            });
        }

        // ============================================================================
        // Mender
        // ============================================================================

        /// <summary>A clean wave of light in thin lines, sweeping out from her chest at waist height to the end of its reach.</summary>
        void Purge(Cast c)
        {
            const float Grow = .35f;
            const float Life = .85f;
            Vector3 middle = view.Ground(FeetOf(c.casterId, c.points.Length > 0 ? c.points[0] : c.hand));
            GroundPatch patch = GroundPatch.Measure(middle, c.radius);
            Color pale = new Color(.86f, 1f, .97f);
            int seed = seeds++;
            bool own = view.IsLocal(c.casterId);
            Play(Life, age =>
            {
                float reach = c.radius * Out(age / Grow);
                float left = Fade(age, Life, .5f);
                fx.Arc(patch, reach, .10f, 0f, 1f, FxCanvas.Ink, .4f * left, 1f);
                fx.Arc(patch, reach, .05f, 0f, 1f, c.look.main, left, 1f);
                fx.Fill(patch, reach * .5f, reach, c.look.main, 0f, .16f * left, .5f);
                // Long thin lines winding outward, each at a height of its own.
                for (int i = 0; i < 11; i++)
                {
                    float share = 1f - .55f * Rand(seed, i);
                    float height = own ? .45f + .25f * Rand(seed, i + 20) : .45f + .85f * Rand(seed, i + 20);
                    float turn = i * .381966f + age * (.35f + .3f * Rand(seed, i + 40));
                    float turns = .32f + .30f * Rand(seed, i + 60);
                    bool thick = i % 3 == 0;
                    fx.Swirl(middle, reach * share * .93f, reach * share, height, height + .12f, turn, turns, thick ? .11f : .06f, c.look.main, left * .75f, .55f);
                    fx.Swirl(middle, reach * share * .93f, reach * share, height, height + .12f, turn + .01f, turns * .9f, thick ? .035f : .018f, pale, left, .7f);
                }
                if (!own && ChestOf(c.casterId, out Vector3 chest))
                {
                    float glow = Fade(age, .55f, .3f);
                    Vector3 front = chest + new Vector3(c.aim.x, 0f, c.aim.z).normalized * .28f + new Vector3(0f, .15f, 0f);
                    fx.Sprite(FxShape.Soft, front, .55f, 0f, c.look.main, glow, .3f);
                    fx.Sprite(FxShape.Glint, front, .34f, .4f, Color.white, glow, .2f);
                }
            });
            foreach (int id in c.targets)
            {
                Cleansed(id, c.look.main);
            }
        }

        /// <summary>The wave passing up a body.</summary>
        void Cleansed(int id, Color color)
        {
            const float Life = .7f;
            Play(Life, age =>
            {
                float t = age / Life;
                if (!ChestOf(id, out Vector3 chest) || view.IsLocal(id))
                {
                    return;
                }
                for (int i = 0; i < 2; i++)
                {
                    float height = Mathf.Lerp(-1f, .7f, Out(t)) - .25f * i;
                    fx.Swirl(chest, .58f, .50f, height, height + .3f, i * .5f + age * 1.6f, .8f, .06f, color, 1f - t * t, .6f);
                    fx.Swirl(chest, .58f, .50f, height, height + .3f, i * .5f + age * 1.6f, .8f, .02f, Color.white, 1f - t * t, .7f);
                }
            });
        }

        /// <summary>Something bad came off a body: dark violet pieces of it peel away and fall. Only when there was something.</summary>
        public void Peeled(int id)
        {
            if (peeled.Contains(id) || view.IsLocal(id))
            {
                return;
            }
            peeled.Add(id);
            int seed = seeds++;
            const float Life = .8f;
            Color dark = new Color(.36f, .16f, .44f);
            Color light = new Color(.62f, .34f, .72f);
            Play(Life, age =>
            {
                if (!ChestOf(id, out Vector3 chest))
                {
                    return;
                }
                float t = age / Life;
                float off = Out(age / .6f);
                // Two bands that held them crack open...
                for (int i = 0; i < 9; i++)
                {
                    float turn = (i + .5f * Rand(seed, i)) / 9f;
                    float angle = turn * 2f * Mathf.PI;
                    Vector3 way = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    Vector3 at = chest + way * (.42f + .8f * off) + new Vector3(0f, -.35f + (i % 3) * .35f + .4f * off - 1.6f * t * t, 0f);
                    Vector3 along = new Vector3(way.z, .4f - 1.2f * t, -way.x);
                    fx.Along(FxShape.Shard, at, along, .26f, .13f, FxCanvas.Ink, .6f * (1f - t * t), 1f);
                    fx.Along(FxShape.Shard, at, along, .22f, .10f, i % 2 == 0 ? dark : light, 1f - t * t, 1f);
                }
                // ...and small splinters fly.
                Burst(FxShape.Shard, seed, age, chest, 14, 3f, 2.6f, 6f, Life, .08f, 1.7f, light, dark, 1f);
            });
        }

        /// <summary>The magazine changes over at once: a ring closes on the muzzle, with a cross in it.</summary>
        void Rounds(Cast c)
        {
            const float Life = .4f;
            Play(Life, age =>
            {
                Vector3 hand;
                bool mine = view.IsLocal(c.casterId);
                if (!Muzzle(c.casterId, c.aim, out hand))
                {
                    return;
                }
                float size = mine ? .32f : 1f;
                float t = age / Life;
                Hoop(hand, c.aim, size * Mathf.Lerp(.62f, .17f, Out(t)), .035f * size, c.look.main, 1f - t * t);
                Hoop(hand, c.aim, size * Mathf.Lerp(.40f, .10f, Out(t)), .018f * size, Color.white, 1f - t * t);
                Cross(hand + fx.Up * (.34f * size), .15f * size, AbilityLooks.Heal, Mathf.Clamp01(t * 8f) * (1f - t * t));
            });
        }

        /// <summary>Where a gun ends: in his own view, low and to the right, small.</summary>
        bool Muzzle(int id, Vector3 aim, out Vector3 muzzle)
        {
            muzzle = Vector3.zero;
            if (view.IsLocal(id))
            {
                muzzle = fx.Eye + aim * .95f + fx.Right * .30f - fx.Up * .24f;
                return true;
            }
            if (!ChestOf(id, out Vector3 chest))
            {
                return false;
            }
            muzzle = chest + new Vector3(0f, .12f, 0f) + aim * .75f;
            return true;
        }

        /// <summary>A ring standing across a line.</summary>
        void Hoop(Vector3 at, Vector3 way, float radius, float halfWidth, Color color, float alpha)
        {
            Vector3 u = Vector3.Cross(Vector3.up, way).normalized;
            Vector3 w = Vector3.Cross(way, u).normalized;
            const int Steps = 24;
            Vector3 before = at + w * radius;
            for (int i = 1; i <= Steps; i++)
            {
                float angle = (float)i / Steps * 2f * Mathf.PI;
                Vector3 now = at + (u * Mathf.Sin(angle) + w * Mathf.Cos(angle)) * radius;
                Vector3 inward = (at - (now + before) * .5f).normalized * halfWidth;
                Color32 tint = FxCanvas.Tint(color, alpha, .8f);
                fx.Quad(before + inward, now + inward, now - inward, before - inward, FxShape.Beam, tint, tint);
                before = now;
            }
        }

        /// <summary>One healing round: a ring at the muzzle, a hollow teal capsule, and crosses when it heals someone.</summary>
        public void HealShot(int shooterId, Vector3 origin, Vector3 end, bool heals)
        {
            Vector3 aim = (end - origin).normalized;
            if (!Muzzle(shooterId, aim, out Vector3 muzzle))
            {
                return;
            }
            Color teal = AbilityLooks.Current.Ability("mender_rounds").main;
            Color pale = new Color(.88f, 1f, .96f);
            float size = view.IsLocal(shooterId) ? .30f : 1f;
            float flight = Mathf.Clamp((end - muzzle).magnitude / 70f, .05f, .22f);
            int seed = seeds++;
            Play(flight + .5f, age =>
            {
                float ring = 1f - age / .16f;
                if (ring > 0f)
                {
                    Hoop(muzzle, aim, .20f * size * (1.25f - .25f * ring), .035f * size, teal, ring);
                }
                if (age < flight)
                {
                    Vector3 head = Vector3.Lerp(muzzle, end, age / flight);
                    float thin = Mathf.Clamp01((head - fx.Eye).magnitude / 4f);
                    Vector3 tail = head - aim * Mathf.Min(.42f, (head - muzzle).magnitude);
                    Vector3 off = Vector3.Cross(aim, head - fx.Eye).normalized * (.055f * thin);
                    fx.Line(tail, head, .10f * thin, FxCanvas.Ink, .35f, .35f, 1f);
                    fx.Line(tail + off, head + off, .022f * thin, teal, 1f, 1f, .9f);
                    fx.Line(tail - off, head - off, .022f * thin, teal, 1f, 1f, .9f);
                    fx.Sprite(FxShape.Soft, head, .10f * thin, 0f, pale, 1f, .8f);
                    fx.Line(tail - aim * .9f, tail, .03f * thin, teal, 0f, .7f, .5f);
                    return;
                }
                float after = age - flight;
                Flash(after, .14f, end - aim * .1f, heals ? .55f : .25f, teal);
                if (!heals)
                {
                    return;
                }
                for (int i = 0; i < 4; i++)
                {
                    float turn = (i + .5f * Rand(seed, i)) / 4f * 2f * Mathf.PI;
                    Vector3 at = end + (fx.Right * Mathf.Cos(turn) + fx.Up * (Mathf.Sin(turn) * .8f)) * (.18f + .35f * Out(after / .3f)) + new Vector3(0f, .5f * after, 0f);
                    Cross(at, .10f + .05f * Rand(seed, i + 9), AbilityLooks.Heal, Fade(after, .5f, .3f));
                }
            });
        }

        void Cross(Vector3 at, float size, Color color, float alpha)
        {
            fx.Sprite(FxShape.Plus, at, size * 1.35f, 0f, FxCanvas.Ink, alpha * .55f, 1f);
            fx.Sprite(FxShape.Plus, at, size, 0f, color, alpha, 1f);
        }

        /// <summary>A healing round jumping from one teammate to the next.</summary>
        public void Ricochet(Vector3 from, Vector3 to)
        {
            Play(.35f, age =>
            {
                float left = 1f - age / .35f;
                fx.InkLine(from, to, .06f, AbilityLooks.Heal, left);
                Cross(Vector3.Lerp(from, to, Out(age / .2f)), .17f, AbilityLooks.Heal, left);
            });
        }

        // ============================================================================
        // Rigger
        // ============================================================================

        /// <summary>Smoke and leaves where someone goes into a cloak or comes out of it.</summary>
        public void Vanish(int id, Color color)
        {
            if (!ChestOf(id, out Vector3 chest))
            {
                return;
            }
            Vanish(chest, color);
        }

        public void Vanish(Vector3 chest, Color color)
        {
            int seed = seeds++;
            Play(.8f, age =>
            {
                float t = age / .8f;
                Puffs(seed, age, .8f, chest - new Vector3(0f, .6f, 0f), .55f, 9, .55f, Color.Lerp(color, FxCanvas.Ink, .55f), .75f);
                for (int i = 0; i < 12; i++)
                {
                    float turn = i / 12f * 2f * Mathf.PI + age * 9f;
                    float far = .35f + .55f * Out(t);
                    Vector3 at = chest + new Vector3(Mathf.Sin(turn) * far, -.8f + 1.8f * Rand(seed, i) + .7f * age, Mathf.Cos(turn) * far);
                    fx.Sprite(FxShape.Leaf, at, .15f, turn + age * 5f, i % 3 == 0 ? Color.white : color, 1f - t, 1f);
                }
            });
        }

        /// <summary>The needle goes in: a bright pulse at the forearm that runs up the arm. The speed lines follow while it lasts.</summary>
        void Stim(Cast c)
        {
            int seed = seeds++;
            Vector3 flat = new Vector3(c.aim.x, 0f, c.aim.z).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, flat);
            Play(.5f, age =>
            {
                if (view.IsLocal(c.casterId) || view.Unseen(c.casterId) || !ChestOf(c.casterId, out Vector3 chest))
                {
                    return;
                }
                float t = age / .5f;
                Vector3 arm = chest + flat * .38f + right * .12f + new Vector3(0f, -.02f, 0f);
                Vector3 shoulder = chest + right * .34f + new Vector3(0f, .32f, 0f);
                Vector3 pulse = Vector3.Lerp(arm, shoulder, Out(t));
                Flash(age, .18f, arm, .55f, c.look.second);
                fx.Sprite(FxShape.Soft, pulse, .30f * (1f - .4f * t), 0f, c.look.main, 1f - t * t, .6f);
                fx.Curve(arm, Vector3.Lerp(arm, pulse, .5f) + right * .14f, pulse, .022f, c.look.second, .1f * (1f - t), 1f - t, .5f);
                Burst(FxShape.Soft, seed, age, arm, 10, 2.4f, 2f, 5f, .4f, .028f, 5f, Color.white, c.look.main, .6f);
                for (int i = 0; i < 6; i++)
                {
                    Vector3 from = arm - flat * (.1f + .9f * Out(t)) + right * ((Rand(seed, i) - .5f) * .7f) + new Vector3(0f, (Rand(seed, i + 9) - .5f) * .6f, 0f);
                    fx.Line(from, from - flat * .5f, .035f, c.look.main, .9f * (1f - t), 0f, .8f);
                }
            });
        }

        /// <summary>A splash of violet on the floor, a broken ring as far as it can catch someone, and ribbons round the one it caught.</summary>
        void Hush(Cast c)
        {
            foreach (Vector3 point in c.points)
            {
                const float Flight = .14f;
                Vector3 at = point;
                GroundPatch patch = GroundPatch.Measure(view.Ground(point), c.radius);
                int seed = seeds++;
                Throw(c, at, Flight);
                Play(Flight + .8f, sinceThrown =>
                {
                    float age = sinceThrown - Flight;
                    if (age < 0f)
                    {
                        return;
                    }
                    float left = Fade(age, .7f, .4f);
                    fx.Dashes(patch, c.radius, .10f, 0f, 1f, FxCanvas.Ink, .5f * left, 1f);
                    fx.Dashes(patch, c.radius, .055f, 0f, 1f, c.look.main, left, 1f);
                    // Rays lying on the floor, longer and shorter.
                    float grown = Out(age / .12f);
                    fx.Flat(FxShape.Soft, patch.center, 0f, 1.5f * grown, 1.5f * grown, c.look.main, .75f * left, .5f);
                    for (int i = 0; i < 18; i++)
                    {
                        float turn = (i + .6f * Rand(seed, i)) / 18f;
                        float far = (.7f + .8f * Rand(seed, i + 20)) * grown;
                        fx.Line(patch.At(turn, .1f, .05f), patch.At(turn, far, .05f + .10f * Rand(seed, i + 40)), .06f, i % 3 == 0 ? c.look.second : c.look.main, left, 0f, .7f);
                    }
                    GroundFlash(age, .12f, patch.center, .8f, c.look.second);
                    Burst(FxShape.Shard, seed, age, patch.center + new Vector3(0f, .1f, 0f), 9, 2f, 3.4f, 10f, .5f, .07f, 1.4f, new Color(.30f, .22f, .38f), c.look.main, 1f);
                    if (c.targets.Length == 0 || view.IsLocal(c.targets[0]) || !ChestOf(c.targets[0], out Vector3 chest))
                    {
                        return;
                    }
                    // It jumps from the splash to the one it caught.
                    Vector3 feet = chest - new Vector3(0f, .95f, 0f);
                    fx.Curve(patch.center + new Vector3(0f, .1f, 0f), Vector3.Lerp(patch.center, feet, .5f) + new Vector3(0f, .5f, 0f), feet, .06f, c.look.main, left, left * .6f, .8f);
                    // Small strokes around the head as the power goes out.
                    float t = Mathf.Clamp01(age / .35f);
                    for (int i = 0; i < 8; i++)
                    {
                        float turn = (i + .5f) / 8f * 2f * Mathf.PI;
                        Vector3 way = fx.Right * Mathf.Cos(turn) + fx.Up * Mathf.Sin(turn);
                        Vector3 head = chest + new Vector3(0f, .55f, 0f);
                        fx.Streak(head + way * (.45f + .3f * t), head + way * (.75f + .4f * t), .028f, c.look.second, 1f - t, .9f);
                    }
                    float pop = Mathf.Lerp(.95f, .42f, Out(age / .18f));
                    Vector3 sign = chest + new Vector3(0f, 1.22f, 0f);
                    float seen = Fade(age, .45f, .15f);
                    fx.Sprite(FxShape.Slashed, sign, pop * 1.12f, 0f, FxCanvas.Ink, .6f * seen, 1f);
                    fx.Sprite(FxShape.Slashed, sign, pop, 0f, c.look.second, seen, 1f);
                });
            }
        }

        // ============================================================================
        // Gashrak
        // ============================================================================

        void Leap(Cast c)
        {
            Follow(c.casterId, c.fuse, .45f, .9f, 0f, .34f, c.look.main, .55f);
            Follow(c.casterId, c.fuse, .45f, .9f, 0f, .10f, c.look.second, .2f);
            foreach (Vector3 point in c.points)
            {
                GroundPatch patch = GroundPatch.Measure(view.Ground(point), c.radius);
                int seed = seeds++;
                Play(c.fuse + 1.1f, age =>
                {
                    if (age < c.fuse)
                    {
                        Warn(c, patch, age);
                        return;
                    }
                    Quake(c, patch, seed, age - c.fuse);
                });
            }
        }

        void Quake(Cast c, GroundPatch patch, int seed, float age)
        {
            const float Life = 1.1f;
            Color stone = new Color(.50f, .40f, .31f);
            float left = Fade(age, Life, .7f);
            float grown = Out(age / .13f);
            Vector3 low = patch.center + new Vector3(0f, .2f, 0f);
            // The floor glows where the axe went in, and all of the ring shows how far it reached.
            fx.Flat(FxShape.Soft, patch.center, 0f, patch.radius * .62f, patch.radius * .62f, c.look.main, .75f * left * left, .35f);
            GroundFlash(age, .14f, low, 1.1f, c.look.second);
            float ring = patch.radius * grown;
            fx.Arc(patch, ring - .05f, .20f, 0f, 1f, FxCanvas.Ink, .40f * left, 1f);
            fx.Arc(patch, ring - .05f, .16f, 0f, 1f, c.look.main, .55f * left, .5f);
            fx.Arc(patch, ring - .05f, .055f, 0f, 1f, c.look.second, left, .8f);
            // Light licking up off the ring.
            for (int i = 0; i < 30; i++)
            {
                float turn = (i + .7f * Rand(seed, i + 300)) / 30f;
                float tall = (.20f + .45f * Rand(seed, i + 340)) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / (.35f + .4f * Rand(seed, i + 380))));
                Vector3 foot = patch.At(turn, ring, 0f);
                fx.Line(foot, patch.At(turn + .012f, ring + .15f, tall), .06f, c.look.main, left, 0f, .5f);
            }
            // Cracks from the blow: broken lines, wide and bright at the middle.
            const int Cracks = 13;
            const int Bends = 4;
            for (int i = 0; i < Cracks; i++)
            {
                float turn = (i + .6f * Rand(seed, i)) / Cracks;
                float reach = patch.radius * (.45f + .45f * Rand(seed, i + 30)) * grown;
                Vector3 before = patch.At(turn, .1f, .05f);
                for (int k = 1; k <= Bends; k++)
                {
                    float share = (float)k / Bends;
                    Vector3 now = patch.At(turn + (Rand(seed, i * 10 + k) - .5f) * .07f, reach * share, .05f);
                    float width = .13f * (1.15f - share);
                    fx.Line(before, now, width * 1.9f, FxCanvas.Ink, .8f * left, .8f * left, 1f);
                    fx.Line(before, now, width, c.look.main, left, left * (1.1f - share), .5f);
                    fx.Line(before, now, width * .4f, c.look.second, left, left * (1.1f - share), .5f);
                    before = now;
                }
            }
            Burst(FxShape.Chunk, seed, age, low, 16, 5.5f, 8.5f, 15f, 1.05f, .19f, 0f, stone, stone, 1f);
            Burst(FxShape.Chunk, seed + 700, age, low, 14, 7f, 6f, 15f, .9f, .09f, 0f, stone, stone, 1f);
            Burst(FxShape.Soft, seed + 900, age, low, 16, 7f, 7f, 12f, .6f, .035f, 4f, c.look.second, c.look.main, .5f);
            Puffs(seed, age, 1f, low, patch.radius * .95f, 12, .6f, new Color(.80f, .70f, .55f), .5f);
        }

        /// <summary>A small hand axe, spinning, on the end of a bright curved streak.</summary>
        void AxeThrow(Cast c)
        {
            foreach (Vector3 point in c.points)
            {
                Vector3 to = point;
                bool hit = c.targets.Length > 0;
                float flight = Mathf.Clamp((to - c.hand).magnitude / 60f, .10f, .35f);
                float height = .045f * (to - c.hand).magnitude;
                Quaternion face = Quaternion.LookRotation((to - c.hand).normalized);
                int seed = seeds++;
                Play(flight + .45f, age =>
                {
                    const int Pieces = 16;
                    float head = Mathf.Clamp01(age / flight);
                    float tail = Mathf.Clamp01((age - .20f) / flight);
                    float left = Mathf.Clamp01(1f - (age - flight) / .22f);
                    Vector3 at = OnArc(c.hand, to, height, head);
                    for (int strand = 0; strand < 3; strand++)
                    {
                        band.Clear();
                        strengths.Clear();
                        for (int i = 0; i <= Pieces; i++)
                        {
                            float share = (float)i / Pieces;
                            float t = Mathf.Lerp(strand == 0 ? tail : tail + (head - tail) * .25f * strand, head, share);
                            Vector3 off = fx.Up * ((strand - 1) * .13f * Mathf.Sin(share * Mathf.PI));
                            band.Add(OnArc(c.hand, to, height, t) + off);
                            strengths.Add(share * left);
                        }
                        float near = Mathf.Clamp01((at - fx.Eye).magnitude / 5f);
                        fx.Ribbon(band, strengths, (strand == 1 ? .15f : .07f) * near, c.look.main, .55f);
                        fx.Ribbon(band, strengths, (strand == 1 ? .05f : .02f) * near, c.look.second, .7f);
                    }
                    float after = age - flight;
                    if (after < 0f || !hit && after < .3f)
                    {
                        float spin = after < 0f ? age * 1500f : flight * 1500f;
                        fx.Sprite(FxShape.Soft, at, after < 0f ? .42f : 0f, 0f, c.look.main, .7f, .2f);
                        view.ShowProp(c, c.look.prop, at, face * Quaternion.Euler(spin, 0f, 0f), .8f);
                    }
                    if (after >= 0f)
                    {
                        Flash(after, .14f, to, hit ? 1f : .5f, c.look.second);
                        Burst(hit ? FxShape.Star : FxShape.Shard, seed, after, to, hit ? 8 : 5, 4f, 3f, 8f, .42f, .13f, 0f, c.look.second, c.look.main, 1f);
                    }
                });
            }
        }

        /// <summary>The roar: gold light thrown up around him and one ring over the floor.</summary>
        void Rage(Cast c)
        {
            int seed = seeds++;
            Play(.8f, age =>
            {
                if (!ChestOf(c.casterId, out Vector3 chest))
                {
                    return;
                }
                Vector3 feet = chest - new Vector3(0f, 1.1f, 0f);
                Shockwave(GroundPatch.Flat(feet, 3f), age, .45f, c.look.main, .16f);
                if (view.IsLocal(c.casterId))
                {
                    return;
                }
                float left = Fade(age, .8f, .45f);
                float up = Out(age / .6f);
                for (int i = 0; i < 7; i++)
                {
                    float turn = i / 7f + .8f * age;
                    float low = -1f + .9f * up * Rand(seed, i + 10);
                    fx.Swirl(chest, .75f + .35f * up, .55f + .25f * up, low, low + 1.2f * up + .2f, turn, .34f, .13f, c.look.main, left * .9f, .45f);
                    fx.Swirl(chest, .75f + .35f * up, .55f + .25f * up, low, low + 1.2f * up + .2f, turn, .32f, .04f, c.look.second, left, .6f);
                }
                Burst(FxShape.Soft, seed, age, feet + new Vector3(0f, .3f, 0f), 18, 2.2f, 6f, 1f, .75f, .035f, 4f, c.look.second, c.look.main, .5f);
                float t = age / .4f;
                for (int i = 0; i < 10 && t < 1f; i++)
                {
                    float turn = i / 10f * 2f * Mathf.PI;
                    Vector3 way = fx.Right * Mathf.Cos(turn) + fx.Up * Mathf.Sin(turn);
                    Vector3 head = chest + new Vector3(0f, .6f, 0f);
                    fx.Streak(head + way * (.45f + .6f * t), head + way * (.9f + 1f * t), .05f, c.look.second, 1f - t, .8f);
                }
            });
        }

        // ============================================================================
        // Skulk
        // ============================================================================

        void Shrapnel(Cast c)
        {
            Color fire = new Color(1f, .81f, .45f);
            Color blaze = new Color(1f, .55f, .16f);
            Color stone = new Color(.42f, .37f, .33f);
            foreach (Vector3 point in c.points)
            {
                Vector3 to = point;
                GroundPatch patch = GroundPatch.Measure(view.Ground(point), c.radius);
                float flight = Mathf.Min(.25f, c.fuse * .5f);
                int seed = seeds++;
                Throw(c, to, flight);
                Play(c.fuse + .7f, age =>
                {
                    if (age < c.fuse)
                    {
                        Warn(c, patch, age);
                        if (age >= flight)
                        {
                            float shake = 1f + .25f * Mathf.Sin(age * 60f) * (age / c.fuse);
                            view.ShowProp(patch, c.look.prop, patch.center + new Vector3(0f, .16f, 0f), Quaternion.Euler(0f, seed * 40f, 0f), shake);
                            fx.Sprite(FxShape.Glint, patch.center + new Vector3(0f, .4f, 0f), .25f + .1f * shake, age * 9f, c.look.second, 1f, .3f);
                        }
                        return;
                    }
                    float after = age - c.fuse;
                    Vector3 low = patch.center + new Vector3(0f, .35f, 0f);
                    GroundFlash(after, .16f, low, c.radius * .42f, fire);
                    fx.Flat(FxShape.Soft, patch.center, 0f, c.radius * .8f, c.radius * .8f, fire, Fade(after, .4f, .35f), .3f);
                    Shockwave(patch, after, .30f, fire, .14f);
                    // Spikes of fire straight out from the middle, as far as the blast reaches, and stones with them.
                    float far = c.radius * Out(after / .10f);
                    float left = Fade(after, .32f, .22f);
                    for (int i = 0; i < 22 && after < .32f; i++)
                    {
                        float turn = (i + .7f * Rand(seed, i)) / 22f;
                        float rise = 1.7f * Rand(seed, i + 50) * Rand(seed, i + 70);
                        float end = far * (.65f + .35f * Rand(seed, i + 90));
                        float start = end * Mathf.Clamp01(after / .28f) * .7f;
                        Vector3 tip = patch.At(turn, end, .15f + rise);
                        Vector3 back = patch.At(turn, start, .15f + rise * start / Mathf.Max(.01f, end));
                        fx.Line(back, tip, .13f, blaze, left, 0f, .6f);
                        fx.Line(back, tip, .05f, fire, left, 0f, .4f);
                    }
                    Burst(FxShape.Chunk, seed, after, low, 16, 6f, 6f, 13f, .75f, .13f, 0f, stone, stone, 1f);
                    Burst(FxShape.Soft, seed + 90, after, low, 18, 7f, 5f, 11f, .5f, .03f, 5f, fire, blaze, .4f);
                    Puffs(seed, after, .7f, low, c.radius * .5f, 6, .55f, new Color(.62f, .54f, .42f), .42f);
                });
            }
        }

        /// <summary>
        /// Broad lime strokes that meet in the one he cuts, with a white cut at the end. When he hits nobody, one stroke
        /// across as far as the knife reaches.
        /// </summary>
        void Knife(Cast c)
        {
            const float Life = .40f;
            Vector3 flat = new Vector3(c.aim.x, 0f, c.aim.z).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, flat);
            bool own = view.IsLocal(c.casterId);
            // Below his own eyes, so the strokes go under the middle of the view.
            Vector3 hand = c.hand + new Vector3(0f, own ? -.25f : 0f, 0f);
            float reach = c.def.targeting.range;
            int seed = seeds++;
            Play(Life, age =>
            {
                float left = Fade(age, Life, .28f);
                bool hit = c.targets.Length > 0 && ChestOf(c.targets[0], out Vector3 chest);
                Vector3 to = c.hand + flat * reach * .8f - right * .9f;
                if (hit)
                {
                    ChestOf(c.targets[0], out chest);
                    to = chest + new Vector3(0f, .22f, 0f) - flat * .25f;
                }
                float head = Out(age / .10f);
                float tail = Mathf.Clamp01((age - .10f) / .30f);
                Stroke(hand - flat * .45f + right * .55f - new Vector3(0f, .45f, 0f), hand + flat * .7f + right * .75f - new Vector3(0f, .55f, 0f), to, tail, head, .20f, left, c.look);
                Stroke(hand - flat * .15f + right * .35f - new Vector3(0f, .35f, 0f), hand + flat * .7f + right * .45f - new Vector3(0f, .35f, 0f), to, tail, head, .10f, left, c.look);
                Stroke(hand - flat * .1f - right * .35f + new Vector3(0f, .25f, 0f), hand + flat * .8f - right * .25f + new Vector3(0f, .55f, 0f), to, tail, head, .08f, left, c.look);
                if (!hit || age < .07f)
                {
                    return;
                }
                float after = age - .07f;
                float shut = Fade(after, .22f, .18f);
                Vector3 cut = (fx.Right * .7f + fx.Up) * .52f;
                Flash(after, .12f, to, .6f, c.look.main);
                fx.Streak(to + cut, to - cut, .10f * shut, FxCanvas.Ink, .6f * shut, 1f);
                fx.Streak(to + cut, to - cut, .055f * shut, Color.white, shut, .6f);
                Burst(FxShape.Soft, seed, after, to, 10, 3.5f, 3f, 9f, .32f, .03f, 5f, Color.white, c.look.main, .7f);
            });
        }

        /// <summary>One curved stroke of a blade: a wide soft band with a white line in it, running from tail to head.</summary>
        void Stroke(Vector3 from, Vector3 bend, Vector3 to, float tail, float head, float halfWidth, float alpha, AbilityLook look)
        {
            const int Pieces = 18;
            band.Clear();
            strengths.Clear();
            for (int i = 0; i <= Pieces; i++)
            {
                float share = (float)i / Pieces;
                float t = Mathf.Lerp(tail, head, share);
                band.Add(Vector3.Lerp(Vector3.Lerp(from, bend, t), Vector3.Lerp(bend, to, t), t));
                strengths.Add(Mathf.Sin(Mathf.PI * Mathf.Clamp(.08f + .84f * share, 0f, 1f)) * alpha);
            }
            fx.Ribbon(band, strengths, halfWidth * 1.25f, FxCanvas.Ink, .30f);
            fx.Ribbon(band, strengths, halfWidth, look.main, .75f);
            fx.Ribbon(band, strengths, halfWidth * .28f, Color.white, .8f);
        }

        /// <summary>
        /// A kill that paid off. The jungle's gift: amber pieces fly from what he finished into his bag, and he heals. The
        /// knife's: a notch cut over his head.
        /// </summary>
        public void Reward(int id, int victimId, int notches, bool heals, Color color)
        {
            const float Life = 1f;
            Color amber = new Color(1f, .70f, .28f);
            Color pale = new Color(1f, .92f, .62f);
            bool found = ChestOf(victimId, out Vector3 from);
            int seed = seeds++;
            Play(Life, age =>
            {
                if (view.IsLocal(id) || view.Unseen(id) || !ChestOf(id, out Vector3 chest))
                {
                    return;
                }
                float left = Fade(age, Life, .4f);
                if (notches > 0)
                {
                    Vector3 at = chest + new Vector3(0f, 1.35f + .3f * Out(age / .4f), 0f);
                    fx.InkLine(at - fx.Right * .28f - fx.Up * .22f, at + fx.Right * .28f + fx.Up * .22f, .07f, Color.white, left);
                }
                if (!heals)
                {
                    return;
                }
                Vector3 bag = chest - new Vector3(0f, .30f, 0f);
                if (found)
                {
                    Vector3 bend = Vector3.Lerp(from, bag, .5f) + new Vector3(0f, 1.1f, 0f);
                    fx.Curve(from, bend, bag, .035f, amber, .15f * left, .8f * left, .5f);
                    for (int i = 0; i < 9; i++)
                    {
                        float t = (age - i * .05f) / .45f;
                        if (t <= 0f || t >= 1f)
                        {
                            continue;
                        }
                        Vector3 at = Vector3.Lerp(Vector3.Lerp(from, bend, t), Vector3.Lerp(bend, bag, t), t) + new Vector3(Rand(seed, i) - .5f, Rand(seed, i + 9) - .5f, Rand(seed, i + 18) - .5f) * .28f;
                        float size = .075f + .05f * Rand(seed, i + 27);
                        Vector3 way = new Vector3(Mathf.Sin(age * 6f + i), 1f, Mathf.Cos(age * 5f + i));
                        fx.Along(FxShape.Shard, at, way, size * 1.7f, size * 1.9f, FxCanvas.Ink, .55f, 1f);
                        fx.Along(FxShape.Shard, at, way, size * 1.35f, size * 1.5f, i % 3 == 0 ? pale : amber, 1f, 1f);
                    }
                    if (age > .4f)
                    {
                        Flash(age - .4f, .3f, bag, .30f, amber);
                    }
                }
                for (int i = 0; i < 4; i++)
                {
                    float t = Mathf.Clamp01((age - .15f - i * .08f) / .7f);
                    if (t > 0f && t < 1f)
                    {
                        Cross(chest + fx.Right * ((Rand(seed, i + 50) - .5f) * 1.1f) + new Vector3(0f, -.1f + 1f * t, 0f), .13f, AbilityLooks.Heal, Mathf.Sin(t * Mathf.PI));
                    }
                }
            });
        }

        // ============================================================================
        // Bolete
        // ============================================================================

        /// <summary>A pitted spore with a tail like a comet. It swells for a second, then a dark violet cloud rolls out along the floor.</summary>
        void Rot(Cast c)
        {
            Color glow = Color.Lerp(c.look.main, Color.white, .35f);
            foreach (Vector3 point in c.points)
            {
                Vector3 to = point;
                GroundPatch patch = GroundPatch.Measure(view.Ground(point), c.radius);
                float flight = Mathf.Min(.35f, c.fuse * .5f);
                int seed = seeds++;
                Throw(c, to, flight);
                Play(c.fuse + 1.4f, age =>
                {
                    if (age < flight)
                    {
                        Comet(seed, c.hand, to, age, flight, c.look.main);
                    }
                    if (age < c.fuse)
                    {
                        Warn(c, patch, age);
                        if (age >= flight)
                        {
                            float t = (age - flight) / (c.fuse - flight);
                            float swell = 1f + .8f * t + .08f * Mathf.Sin(age * 30f);
                            Vector3 core = patch.center + new Vector3(0f, .2f, 0f);
                            fx.Sprite(FxShape.Soft, core, .8f * swell, 0f, c.look.main, .6f + .3f * Mathf.Sin(age * 30f), .3f);
                            view.ShowProp(patch, c.look.prop, core, Quaternion.identity, swell);
                        }
                        return;
                    }
                    RotCloud(c, patch, seed, age - c.fuse, glow);
                });
            }
        }

        void Comet(int seed, Vector3 from, Vector3 to, float age, float flight, Color color)
        {
            float height = .10f * (to - from).magnitude;
            float head = age / flight;
            Vector3 at = OnArc(from, to, height, head);
            fx.Sprite(FxShape.Soft, at, .48f * Mathf.Clamp01((at - fx.Eye).magnitude / 4f), 0f, color, .9f, .3f);
            for (int i = 0; i < 6; i++)
            {
                band.Clear();
                strengths.Clear();
                const int Pieces = 10;
                float tail = Mathf.Max(0f, head - (.20f + .20f * Rand(seed, i)));
                for (int k = 0; k <= Pieces; k++)
                {
                    float share = (float)k / Pieces;
                    float wave = Mathf.Sin(share * 7f + i * 1.3f + age * 25f) * .10f * (1f - share);
                    Vector3 off = fx.Up * (wave + (i - 2.5f) * .06f * (1.2f - share));
                    band.Add(OnArc(from, to, height, Mathf.Lerp(tail, head, share)) + off);
                    strengths.Add(share * Mathf.Clamp01((band[k] - fx.Eye).magnitude / 4f));
                }
                fx.Ribbon(band, strengths, .075f, i % 2 == 0 ? color : Color.Lerp(color, FxCanvas.Ink, .45f), .75f);
            }
        }

        void RotCloud(Cast c, GroundPatch patch, int seed, float age, Color glow)
        {
            const float Life = 1.4f;
            float left = Fade(age, Life, .8f);
            float reach = c.radius * Out(age / .22f);
            Color dark = c.look.second;
            Color side = c.friend ? AbilityLooks.Friend : AbilityLooks.Foe;
            fx.Dashes(patch, c.radius - .05f, .13f, 0f, 1f, FxCanvas.Ink, .5f * left, 1f);
            fx.Dashes(patch, c.radius - .05f, .06f, 0f, 1f, side, .9f * left, 1f);
            fx.Fill(patch, 0f, reach, dark, .55f * left, .30f * left, 1f);
            fx.Flat(FxShape.Soft, patch.center, 0f, reach * .75f, reach * .75f, c.look.main, .8f * left, .3f);
            GroundFlash(age, .13f, patch.center, 1f, glow);
            // It hugs the floor: flat clouds, dark below and lit above.
            for (int i = 0; i < 22; i++)
            {
                float turn = i * .381966f + .10f * age;
                float far = reach * Mathf.Sqrt((i + .5f) / 22f) * .92f;
                float size = (.45f + .35f * Rand(seed, i)) * (.6f + .4f * Out(age / .3f));
                Vector3 at = patch.At(turn, far, .12f + .22f * Rand(seed, i + 30));
                fx.Along(FxShape.Puff, at, Vector3.up, size * .55f, size * 1.25f, i % 3 == 0 ? c.look.main : dark, .75f * left, 1f);
            }
            // Curls that rise off it and roll over at the tip.
            for (int i = 0; i < 9; i++)
            {
                float turn = (i + .6f * Rand(seed, i + 60)) / 9f + age * .16f;
                float far = reach * (.45f + .5f * Rand(seed, i + 70));
                float tall = (.55f + .65f * Rand(seed, i + 80)) * Out(age / .4f);
                Curl(patch.At(turn, far, .05f), patch.At(turn + .06f, far, 0f) - patch.At(turn, far, 0f), tall, left, i % 3 == 0 ? c.look.main : dark);
            }
            for (int i = 0; i < 12; i++)
            {
                float t = Mathf.Repeat(age * .9f + Rand(seed, i + 90), 1f);
                fx.Sprite(FxShape.Soft, patch.At(Rand(seed, i + 100), reach * Rand(seed, i + 110), .2f + 1.1f * t), .045f, 0f, glow, (1f - t) * left, .5f);
            }
        }

        /// <summary>A wisp that climbs, leans over and rolls up at the end.</summary>
        void Curl(Vector3 foot, Vector3 way, float tall, float alpha, Color color)
        {
            const int Pieces = 16;
            way = way.normalized;
            band.Clear();
            strengths.Clear();
            Vector3 at = foot;
            float angle = 1.45f;
            for (int i = 0; i <= Pieces; i++)
            {
                float share = (float)i / Pieces;
                band.Add(at);
                strengths.Add((1f - .75f * share) * alpha);
                at += (way * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)) * (tall * 1.7f / Pieces * (1.15f - .7f * share));
                angle -= .05f + .75f * share * share;
            }
            fx.Ribbon(band, strengths, .15f, FxCanvas.Ink, .35f);
            fx.Ribbon(band, strengths, .12f, color, .95f);
        }

        /// <summary>Golden threads flowing from his hand to a teammate's shoulder.</summary>
        void Frenzy(Cast c)
        {
            foreach (int id in c.targets)
            {
                int target = id;
                int seed = seeds++;
                Play(.9f, age =>
                {
                    if (!ChestOf(target, out Vector3 chest))
                    {
                        return;
                    }
                    float left = Fade(age, .9f, .4f);
                    Vector3 shoulder = chest + new Vector3(0f, .40f, 0f);
                    if (target != c.casterId)
                    {
                        const int Pieces = 26;
                        Vector3 way = shoulder - c.hand;
                        Vector3 across = Vector3.Cross(Vector3.up, way).normalized;
                        float reach = Out(age / .25f);
                        for (int i = 0; i < 4; i++)
                        {
                            band.Clear();
                            strengths.Clear();
                            for (int k = 0; k <= Pieces; k++)
                            {
                                float share = (float)k / Pieces;
                                float t = share * reach;
                                float loose = Mathf.Sin(Mathf.PI * share);
                                Vector3 off = Vector3.up * (Mathf.Sin(t * 8f - age * 9f + i * 1.4f) * .20f * loose) + across * (Mathf.Cos(t * 6f - age * 7f + i * 2f) * .20f * loose);
                                band.Add(c.hand + way * t + off);
                                strengths.Add((.45f + .55f * share) * left * Mathf.Clamp01((band[k] - fx.Eye).magnitude / 2.5f));
                            }
                            fx.Ribbon(band, strengths, i < 2 ? .065f : .035f, c.look.main, .65f);
                            fx.Ribbon(band, strengths, i < 2 ? .022f : .012f, c.look.second, .7f);
                        }
                        for (int i = 0; i < 9; i++)
                        {
                            float t = Mathf.Repeat(age * 1.6f + Rand(seed, i), 1f);
                            if (t < reach)
                            {
                                fx.Sprite(FxShape.Soft, c.hand + way * t + new Vector3(0f, (Rand(seed, i + 20) - .5f) * .5f, 0f), .04f, 0f, c.look.second, left, .5f);
                            }
                        }
                        if (!view.IsLocal(c.casterId))
                        {
                            fx.Sprite(FxShape.Soft, c.hand, .30f, 0f, c.look.main, left, .3f);
                        }
                    }
                    float after = age - .2f;
                    if (after > 0f && !view.IsLocal(target))
                    {
                        Flash(after, .2f, shoulder, .7f, c.look.main);
                        Burst(FxShape.Soft, seed, after, shoulder, 14, 2f, 4f, 5f, .6f, .035f, 4f, c.look.second, c.look.main, .6f);
                    }
                });
            }
        }

        // ============================================================================
        // Nocturne
        // His flying claw and his slash are drawn by AbilityView.
        // ============================================================================

        void Bats(Cast c)
        {
            if (!ChestOf(c.casterId, out Vector3 start))
            {
                return;
            }
            int seed = seeds++;
            if (view.IsLocal(c.casterId))
            {
                // Through his own eyes: big wings beat past at both sides and red lines fly by. The middle stays clear.
                Play(.55f, age =>
                {
                    float left = Fade(age, .55f, .18f) * Mathf.Clamp01(age * 14f);
                    Camera cam = Camera.main;
                    float high = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
                    float wide = high * cam.aspect;
                    Vector3 ahead = Vector3.Cross(fx.Right, fx.Up);
                    for (int i = 0; i < 12; i++)
                    {
                        float side = i % 2 == 0 ? 1f : -1f;
                        float t = Mathf.Repeat(age * 1.9f + Rand(seed, i + 110), 1f);
                        float row = (i / 2 + .5f) / 6f * 2f - 1f;
                        float near = Mathf.Lerp(3.2f, 1.3f, t);
                        Vector3 off = fx.Right * (side * wide * Mathf.Lerp(.58f, 1.02f, t)) + fx.Up * (high * row * Mathf.Lerp(.75f, 1f, t));
                        float size = i < 6 ? .46f : .26f;
                        Bat(fx.Eye + (ahead + off) * near, size, age * 22f + i * 1.7f, left * Mathf.Clamp01(Mathf.Sin(t * Mathf.PI) * 2.5f), c.look, side * -.25f);
                    }
                    for (int i = 0; i < 18; i++)
                    {
                        float side = i % 2 == 0 ? 1f : -1f;
                        float t = Mathf.Repeat(age * 3.2f + Rand(seed, i + 150), 1f);
                        Vector3 way = fx.Right * (side * wide) + fx.Up * (high * (Rand(seed, i + 170) * 2.2f - 1.1f));
                        float from = Mathf.Lerp(.72f, 1.1f, t);
                        fx.Line(fx.Eye + (ahead + way * from) * 1.2f, fx.Eye + (ahead + way * (from + .24f)) * 1.2f, .009f + .008f * Rand(seed, i), c.look.second, 0f, .85f * left, .5f);
                    }
                });
            }
            for (int i = 0; i < 5; i++)
            {
                Follow(c.casterId, .5f, .30f + .15f * Rand(i, 4), .45f + .27f * i, (Rand(i, 5) - .5f) * .8f, .07f, i % 2 == 0 ? c.look.second : c.look.main, .85f);
            }
            Play(.9f, age =>
            {
                // Some of the swarm scatters from where he was.
                float t = age / .9f;
                for (int i = 0; i < 12; i++)
                {
                    float turn = (i + Rand(seed, i)) / 12f * 2f * Mathf.PI;
                    float far = (1.2f + 1.6f * Rand(seed, i + 30)) * Out(t);
                    Vector3 at = start + new Vector3(Mathf.Sin(turn) * far, -.5f + 1.2f * Rand(seed, i + 60) + 1.5f * t, Mathf.Cos(turn) * far);
                    Bat(at, .26f, age * 26f + i, 1f - t * t, c.look, 0f);
                }
                Puffs(seed, age, .6f, start, .5f, 6, .5f, c.look.main, .8f);
            });
        }

        void Bat(Vector3 at, float size, float beat, float alpha, AbilityLook look, float lean)
        {
            DrawBat(fx, at, size, beat, alpha, look, lean);
        }

        /// <summary>A bat with beating wings: a black body and arms, blood-red skin, and a thin bright edge so it shows against the dark too.</summary>
        public static void DrawBat(FxCanvas fx, Vector3 at, float size, float beat, float alpha, AbilityLook look, float lean)
        {
            float wings = .55f + .45f * Mathf.Abs(Mathf.Sin(beat));
            Vector3 up = fx.Up * Mathf.Cos(lean) + fx.Right * Mathf.Sin(lean);
            fx.Along(FxShape.Bat, at, up, size * 1.07f, size * 1.05f * wings + .012f, look.second, alpha, 1f);
            fx.Along(FxShape.Bat, at, up, size, size * wings, look.main, alpha, 1f);
            fx.Along(FxShape.Wing, at, up, size, size * wings, WingRed, alpha, 1f);
        }

        static readonly Color WingRed = new Color(.72f, .06f, .17f);

        /// <summary>The blood gathering in his hand before the claw flies.</summary>
        public void WindUp(int id, Vector3 aim, float seconds, Color color)
        {
            int seed = seeds++;
            Play(Mathf.Max(.1f, seconds), age =>
            {
                if (!ChestOf(id, out Vector3 chest))
                {
                    return;
                }
                float t = age / Mathf.Max(.1f, seconds);
                Vector3 hand = chest + aim * .6f + new Vector3(0f, .15f, 0f);
                fx.Sprite(FxShape.Soft, hand, .2f + .4f * t, 0f, color, .9f, .6f);
                for (int i = 0; i < 10; i++)
                {
                    float turn = Rand(seed, i) * 2f * Mathf.PI;
                    float far = (1f - t) * (.5f + .5f * Rand(seed, i + 20));
                    Vector3 way = fx.Right * Mathf.Cos(turn) + fx.Up * Mathf.Sin(turn);
                    fx.Along(FxShape.Drop, hand + way * far, way, .13f, .07f, color, 1f, 1f);
                }
            });
        }

        /// <summary>The claw closed on someone: a burst, and their blood runs to him.</summary>
        public void Grabbed(int targetId, int casterId, Color color)
        {
            int seed = seeds++;
            Drag(targetId);
            Play(.5f, age =>
            {
                if (ChestOf(targetId, out Vector3 chest))
                {
                    Flash(age, .12f, chest, .9f, color);
                    Burst(FxShape.Drop, seed, age, chest, 12, 3.5f, 4f, 12f, .5f, .10f, 1.4f, color, color, 1f);
                }
            });
            Drain(targetId, casterId, color);
        }

        /// <summary>Dust and grit behind the feet of someone who is pulled along the floor.</summary>
        void Drag(int id)
        {
            Color dust = new Color(.82f, .72f, .57f);
            int seed = seeds++;
            Trail trail = new Trail();
            const float Record = .7f;
            const float Keep = .5f;
            Play(Record + Keep, age =>
            {
                if (age < Record && ChestOf(id, out Vector3 chest))
                {
                    Vector3 feet = chest - new Vector3(0f, 1f, 0f);
                    if (trail.points.Count == 0 || (feet - trail.points[trail.points.Count - 1]).sqrMagnitude > .06f)
                    {
                        trail.points.Add(feet);
                        trail.times.Add(age);
                    }
                }
                // The first point is where they stood, not yet pulled.
                for (int i = 1; i < trail.points.Count; i++)
                {
                    float t = (age - trail.times[i]) / Keep;
                    if (t >= 1f)
                    {
                        continue;
                    }
                    Vector3 at = trail.points[i] + new Vector3((Rand(seed, i) - .5f) * .5f, .12f + .4f * t, (Rand(seed, i + 40) - .5f) * .5f);
                    fx.Sprite(FxShape.Puff, at, .22f + .30f * Out(t), i + t, dust, .60f * (1f - t), .85f);
                    Vector3 hop = trail.points[i] + new Vector3((Rand(seed, i + 80) - .5f) * .9f, .05f + 1.6f * t * (1f - t), (Rand(seed, i + 120) - .5f) * .9f);
                    fx.Sprite(FxShape.Chunk, hop, .05f, i * 2f, new Color(.45f, .38f, .32f), 1f - t, 1f);
                }
            });
        }

        void Sweep(Cast c)
        {
            foreach (int id in c.targets)
            {
                Drain(id, c.casterId, c.look.main);
            }
        }

        // ============================================================================
        // Anything without a look of its own (test abilities, new ones)
        // ============================================================================

        void Plain(Cast c)
        {
            foreach (Vector3 point in c.points)
            {
                Vector3 to = point;
                if (c.def.targeting.shape == Shapes.Sphere)
                {
                    GroundPatch patch = GroundPatch.Measure(view.Ground(point), c.radius);
                    bool hurts = c.def.targeting.affects == Affects.Enemies;
                    Play(.5f, age =>
                    {
                        Rim(fx, patch, c.radius, c.friend, hurts, 1f, c.look.main, Fade(age, .5f, .3f));
                        Shockwave(patch, age, .35f, c.look.main, .14f);
                    });
                }
                else if (c.def.targeting.shape == Shapes.Ray)
                {
                    Play(.3f, age => fx.InkLine(c.hand, to, .05f, c.look.main, Fade(age, .3f, .3f)));
                }
            }
        }

        /// <summary>A ward or a mine going off: a quick pop.</summary>
        public void Pop(Vector3 at, FxShape shape, Color color)
        {
            int seed = seeds++;
            Play(.45f, age =>
            {
                float t = age / .45f;
                fx.Sprite(shape, at, .5f + .5f * Out(t), 0f, color, 1f - t, .8f);
                Burst(FxShape.Shard, seed, age, at, 9, 3f, 2f, 6f, .45f, .1f, 1.4f, Color.white, color, 1f);
            });
        }
    }
}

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
        /// teeth mean that standing here hurts. The bright part runs down with the time that is left.
        /// </summary>
        public static void Rim(FxCanvas fx, GroundPatch patch, float radius, bool friend, bool hurts, float left, Color hero, float alpha)
        {
            Color side = friend ? AbilityLooks.Friend : AbilityLooks.Foe;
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

        /// <summary>Drops running from someone to the hero who takes their health.</summary>
        void Drain(int fromId, int toId, Color color)
        {
            int seed = seeds++;
            const float Life = .7f;
            Play(Life, age =>
            {
                if (!ChestOf(fromId, out Vector3 from) || !ChestOf(toId, out Vector3 to))
                {
                    return;
                }
                for (int i = 0; i < 7; i++)
                {
                    float t = (age - i * .045f) / (Life - .3f);
                    if (t <= 0f || t >= 1f)
                    {
                        continue;
                    }
                    Vector3 bend = new Vector3(Rand(seed, i) - .5f, .5f + .6f * Rand(seed, i + 20), Rand(seed, i + 40) - .5f) * (4f * t * (1f - t) * .7f);
                    Vector3 at = Vector3.Lerp(from, to, t * t) + bend;
                    fx.Along(FxShape.Drop, at, from - to, .19f, .13f, FxCanvas.Ink, .5f, 1f);
                    fx.Along(FxShape.Drop, at, from - to, .15f, .09f, color, 1f, .9f);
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

        void Slam(Cast c)
        {
            Vector3 facing = new Vector3(c.aim.x, 0f, c.aim.z).normalized;
            Vector3 along = new Vector3(facing.z, 0f, -facing.x);
            float half = c.wallWidth * .5f;
            foreach (Vector3 point in c.points)
            {
                Vector3 floor = view.Ground(point);
                int seed = seeds++;
                Play(1f, age =>
                {
                    for (int i = 0; i < 9; i++)
                    {
                        float at = Mathf.Lerp(-half, half, i / 8f);
                        float late = age - Mathf.Abs(at) * .06f;
                        if (late > 0f)
                        {
                            Puffs(seed + i, late, 1f, floor + along * at, .8f, 3, .45f, new Color(.78f, .74f, .68f), .55f);
                        }
                    }
                    float left = 1f - age / .3f;
                    if (left > 0f)
                    {
                        Vector3 reach = along * (half * Out(age / .25f));
                        fx.Streak(floor - reach, floor + reach, .22f, c.look.second, left, .3f);
                    }
                });
            }
        }

        // ============================================================================
        // Mender
        // ============================================================================

        void Purge(Cast c)
        {
            Vector3 middle = view.Ground(FeetOf(c.casterId, c.points.Length > 0 ? c.points[0] : c.hand));
            GroundPatch patch = GroundPatch.Measure(middle, c.radius);
            int seed = seeds++;
            const float Grow = .38f;
            Play(1f, age =>
            {
                float t = Mathf.Clamp01(age / Grow);
                float reach = c.radius * Out(t);
                float left = Fade(age, 1f, .55f);
                fx.Arc(patch, reach, .24f, 0f, 1f, FxCanvas.Ink, .5f * left, 1f);
                fx.Arc(patch, reach, .14f, 0f, 1f, c.look.main, left, 1f);
                fx.Curtain(patch, reach, 1.5f * left, c.look.main, .55f * left, .35f);
                fx.Fill(patch, 0f, reach, c.look.main, 0f, .20f * left, .6f);
                for (int i = 0; i < 16; i++)
                {
                    Vector3 at = patch.At((i + .5f) / 16f, reach, .4f + 1.3f * age + .5f * Rand(seed, i));
                    fx.Sprite(FxShape.Glint, at, .20f, 0f, Color.white, left, .4f);
                }
            });
            foreach (int id in c.targets)
            {
                Cleansed(id, c.look.main);
            }
        }

        /// <summary>A ring that sweeps up a body and carries the dirt off it.</summary>
        void Cleansed(int id, Color color)
        {
            int seed = seeds++;
            const float Life = .7f;
            Play(Life + .1f, age =>
            {
                if (!ChestOf(id, out Vector3 chest) || view.IsLocal(id))
                {
                    return;
                }
                float t = Mathf.Clamp01((age - .1f) / Life);
                GroundPatch ring = GroundPatch.Flat(chest + new Vector3(0f, Mathf.Lerp(-1.1f, 1.0f, Out(t)), 0f), .6f);
                float left = 1f - t * t;
                fx.Arc(ring, .55f, .13f, 0f, 1f, FxCanvas.Ink, .45f * left, 1f);
                fx.Arc(ring, .55f, .08f, 0f, 1f, color, left, .9f);
                fx.Curtain(ring, .55f, -.6f, color, .45f * left, .2f);
                Burst(FxShape.Shard, seed, Mathf.Max(0f, age - .1f), chest, 8, 2.2f, 3f, 3f, Life, .11f, 1.5f, new Color(.45f, .22f, .55f), new Color(.2f, .1f, .25f), 1f);
            });
        }

        void Rounds(Cast c)
        {
            const float Life = .6f;
            Play(Life, age =>
            {
                if (!ChestOf(c.casterId, out Vector3 chest))
                {
                    return;
                }
                // Small and low in his own view, where the gun is.
                bool mine = view.IsLocal(c.casterId);
                float size = mine ? .3f : 1f;
                Vector3 hand = mine ? fx.Eye + c.aim * .9f + fx.Right * .32f - fx.Up * .28f : chest + c.aim * .45f;
                float t = age / Life;
                for (int i = 0; i < 6; i++)
                {
                    float turn = i / 6f * 2f * Mathf.PI + age * 7f;
                    float far = size * Mathf.Lerp(.75f, .05f, t * t);
                    Vector3 at = hand + (fx.Right * Mathf.Cos(turn) + fx.Up * Mathf.Sin(turn)) * far;
                    Cross(at, .15f * size, c.look.main, Mathf.Clamp01(t * 6f));
                }
                if (age > Life * .75f)
                {
                    Flash(age - Life * .75f, Life * .25f, hand, .5f * size, c.look.main);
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

        void Stim(Cast c)
        {
            Play(.55f, age =>
            {
                if (view.IsLocal(c.casterId) || view.Unseen(c.casterId) || !ChestOf(c.casterId, out Vector3 chest))
                {
                    return;
                }
                float t = age / .55f;
                GroundPatch ring = GroundPatch.Flat(chest - new Vector3(0f, 1.1f, 0f), 1.3f);
                Shockwave(ring, age, .4f, c.look.main, .12f);
                for (int i = 0; i < 3; i++)
                {
                    Vector3 at = chest + new Vector3(0f, -.7f + i * .5f + 1.1f * Out(t), 0f);
                    fx.Sprite(FxShape.Chevron, at, .62f, 0f, FxCanvas.Ink, .5f * (1f - t), 1f);
                    fx.Sprite(FxShape.Chevron, at, .52f, 0f, i == 1 ? c.look.second : c.look.main, 1f - t, 1f);
                }
            });
        }

        void Hush(Cast c)
        {
            foreach (Vector3 point in c.points)
            {
                Vector3 at = point;
                GroundPatch patch = GroundPatch.Measure(view.Ground(point), c.radius);
                Throw(c, at, .12f);
                Play(.75f, age =>
                {
                    // Everything rushes in: it takes sound away instead of throwing something out.
                    float t = Mathf.Clamp01(age / .32f);
                    float left = Fade(age, .75f, .4f);
                    float reach = c.radius * (1f - t * t);
                    Rim(fx, patch, c.radius, c.friend, false, 1f, c.look.main, left);
                    if (t < 1f)
                    {
                        fx.Arc(patch, reach, .20f, 0f, 1f, c.look.main, 1f, .9f);
                        fx.Fill(patch, reach, c.radius, c.look.main, .5f, .05f, .8f);
                        for (int i = 0; i < 18; i++)
                        {
                            Vector3 rim = patch.At(i / 18f, reach, .5f + .9f * Rand(3, i));
                            Vector3 inward = patch.At(i / 18f, reach * .7f, .5f + .9f * Rand(3, i));
                            fx.Line(rim, inward, .05f, c.look.second, 0f, 1f, .6f);
                        }
                    }
                    Vector3 sign = patch.center + new Vector3(0f, 1.3f, 0f);
                    if (c.targets.Length > 0 && ChestOf(c.targets[0], out Vector3 chest))
                    {
                        sign = chest + new Vector3(0f, .45f, 0f);
                        fx.InkLine(at, chest, .05f, c.look.main, left);
                    }
                    if (c.targets.Length == 0 || !view.IsLocal(c.targets[0]))
                    {
                        float pop = Mathf.Lerp(1.1f, .46f, Out(age / .2f));
                        fx.Sprite(FxShape.Mute, sign, pop * 1.08f, 0f, FxCanvas.Ink, .6f * left, 1f);
                        fx.Sprite(FxShape.Mute, sign, pop, 0f, c.look.second, left, 1f);
                    }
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
            float left = Fade(age, Life, .6f);
            Vector3 low = patch.center + new Vector3(0f, .2f, 0f);
            GroundFlash(age, .14f, low, .9f, c.look.second);
            Shockwave(patch, age, .3f, c.look.main, .28f);
            // Cracks in the floor, as long as the landing reaches.
            const int Cracks = 9;
            const int Bends = 5;
            float grown = Out(age / .15f);
            for (int i = 0; i < Cracks; i++)
            {
                float turn = (i + .6f * Rand(seed, i)) / Cracks;
                Vector3 before = patch.At(turn, .2f, .05f);
                for (int k = 1; k <= Bends; k++)
                {
                    float far = patch.radius * grown * k / Bends;
                    Vector3 now = patch.At(turn + (Rand(seed, i * 10 + k) - .5f) * .05f, far, .05f);
                    float width = .13f * (1f - (float)k / (Bends + 1));
                    fx.Line(before, now, width * 2.2f, FxCanvas.Ink, .85f * left, .85f * left, 1f);
                    fx.Line(before, now, width * .8f, c.look.main, left * left, left * left, .4f);
                    before = now;
                }
            }
            Burst(FxShape.Shard, seed, age, low, 16, 5f, 8f, 16f, .9f, .16f, 1.2f, new Color(.45f, .38f, .30f), new Color(.30f, .25f, .20f), 1f);
            Puffs(seed, age, 1f, low, patch.radius * .85f, 10, .6f, new Color(.80f, .72f, .58f), .6f);
        }

        void AxeThrow(Cast c)
        {
            foreach (Vector3 point in c.points)
            {
                Vector3 to = point;
                bool hit = c.targets.Length > 0;
                float flight = Mathf.Clamp((to - c.hand).magnitude / 90f, .08f, .3f);
                Quaternion face = Quaternion.LookRotation((to - c.hand).normalized);
                int seed = seeds++;
                Play(flight + .4f, age =>
                {
                    float head = Mathf.Clamp01(age / flight);
                    float tail = Mathf.Clamp01((age - .14f) / flight);
                    Vector3 at = Vector3.Lerp(c.hand, to, head);
                    Vector3 end = Vector3.Lerp(c.hand, to, tail);
                    if (tail < 1f)
                    {
                        fx.Line(end, at, .24f, c.look.main, 0f, .8f, .6f);
                        fx.Line(end, at, .08f, c.look.second, 0f, 1f, .3f);
                    }
                    float after = age - flight;
                    if (after < 0f || !hit && after < .3f)
                    {
                        float spin = after < 0f ? age * 1500f : flight * 1500f;
                        view.ShowProp(c, c.look.prop, at, face * Quaternion.Euler(spin, 0f, 0f), 1f);
                    }
                    if (after < 0f && head < .97f)
                    {
                        // The spin, seen as a disc of light around the blade.
                        fx.Sprite(FxShape.Glint, at, .5f, age * 40f, c.look.second, .6f, .1f);
                    }
                    if (after >= 0f)
                    {
                        Flash(after, .14f, to, hit ? 1.1f : .5f, c.look.second);
                        Burst(hit ? FxShape.Star : FxShape.Shard, seed, after, to, hit ? 8 : 5, 4f, 3f, 8f, .4f, .13f, 0f, c.look.second, c.look.main, 1f);
                    }
                });
            }
        }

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
                GroundPatch ring = GroundPatch.Flat(feet, 3f);
                Shockwave(ring, age, .45f, c.look.second, .2f);
                Shockwave(ring, Mathf.Max(0f, age - .16f), .45f, c.look.main, .14f);
                if (view.IsLocal(c.casterId))
                {
                    return;
                }
                Burst(FxShape.Flame, seed, age, feet + new Vector3(0f, .3f, 0f), 14, 2.4f, 5f, 0f, .7f, .26f, 1.6f, c.look.second, c.look.main, .7f);
                // The roar: short lines thrown out around the head.
                float t = age / .4f;
                for (int i = 0; i < 10 && t < 1f; i++)
                {
                    float turn = i / 10f * 2f * Mathf.PI;
                    Vector3 way = fx.Right * Mathf.Cos(turn) + fx.Up * Mathf.Sin(turn);
                    Vector3 head = chest + new Vector3(0f, .6f, 0f);
                    fx.Streak(head + way * (.45f + .6f * t), head + way * (.9f + 1f * t), .11f, FxCanvas.Ink, .5f * (1f - t), 1f);
                    fx.Streak(head + way * (.45f + .6f * t), head + way * (.9f + 1f * t), .06f, c.look.second, 1f - t, .9f);
                }
            });
        }

        // ============================================================================
        // Skulk
        // ============================================================================

        void Shrapnel(Cast c)
        {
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
                    GroundFlash(after, .13f, low, c.radius * .3f, c.look.second);
                    Shockwave(patch, after, .28f, c.look.main, .18f);
                    // Scrap flying straight out, as far as the blast reaches.
                    float far = Mathf.Min(c.radius, after * 26f);
                    float left = Fade(after, .35f, .2f);
                    for (int i = 0; i < 22 && after < .35f; i++)
                    {
                        float turn = (i + .7f * Rand(seed, i)) / 22f;
                        float rise = .15f + .9f * Rand(seed, i + 50);
                        Vector3 tip = patch.At(turn, far, rise * far / c.radius + .2f);
                        Vector3 back = patch.At(turn, Mathf.Max(0f, far - 1.1f), rise * Mathf.Max(0f, far - 1.1f) / c.radius + .2f);
                        fx.Line(back, tip, .05f, c.look.main, 0f, left, .5f);
                        fx.Along(FxShape.Shard, tip, tip - back, .2f, .13f, FxCanvas.Ink, .7f * left, 1f);
                        fx.Along(FxShape.Shard, tip, tip - back, .15f, .09f, i % 2 == 0 ? c.look.second : c.look.main, left, 1f);
                    }
                    Puffs(seed, after, .7f, low, c.radius * .5f, 6, .6f, new Color(.25f, .28f, .20f), .5f);
                });
            }
        }

        /// <summary>One thick crescent, high to low. Nocturne's sweep is three thin ones, so the two never look alike.</summary>
        void Knife(Cast c)
        {
            const int Steps = 26;
            const float Life = .42f;
            Vector3 flat = new Vector3(c.aim.x, 0f, c.aim.z).normalized;
            float facing = Mathf.Atan2(flat.x, flat.z) / (2f * Mathf.PI);
            float half = c.def.targeting.spreadDegrees * .5f / 360f;
            float reach = c.def.targeting.range;
            GroundPatch arc = GroundPatch.Flat(c.hand, reach);
            int seed = seeds++;
            Play(Life, age =>
            {
                float head = Out(age / .13f);
                float left = Fade(age, Life, .26f);
                Color32 edge = FxCanvas.Tint(c.look.main, left, .85f);
                Color32 inside = FxCanvas.Tint(c.look.main, 0f, 0f);
                band.Clear();
                strengths.Clear();
                float lastThick = 0f;
                for (int i = 0; i <= Steps; i++)
                {
                    float t = (float)i / Steps * head;
                    float turn = facing + Mathf.Lerp(half, -half, t);
                    float thick = .95f * Mathf.Sin(Mathf.PI * i / Steps) * (.35f + .65f * left);
                    // It leans, so it is a blade's path from the side and from behind his own eyes too.
                    Vector3 outer = arc.At(turn, reach, .55f - 1.1f * t);
                    Vector3 inner = arc.At(turn, reach - thick, .55f - 1.1f * t - thick * .45f);
                    if (i > 0)
                    {
                        Vector3 lastInner = arc.At(facing + Mathf.Lerp(half, -half, (i - 1f) / Steps * head), reach - lastThick, .55f - 1.1f * (i - 1f) / Steps * head - lastThick * .45f);
                        fx.Quad(lastInner, band[i - 1], outer, inner, FxShape.Solid, inside, edge);
                    }
                    lastThick = thick;
                    band.Add(outer);
                    strengths.Add(Mathf.Sin(Mathf.PI * i / Steps) * left);
                }
                fx.Ribbon(band, strengths, .11f, FxCanvas.Ink, 1f);
                fx.Ribbon(band, strengths, .055f, c.look.second, .9f);
                if (c.targets.Length > 0 && ChestOf(c.targets[0], out Vector3 chest))
                {
                    Vector3 cut = (fx.Right * .8f + fx.Up) * .75f;
                    fx.Streak(chest + cut, chest - cut, .20f * left, FxCanvas.Ink, .6f * left, 1f);
                    fx.Streak(chest + cut, chest - cut, .13f * left, c.look.main, left, .9f);
                    fx.Streak(chest + cut, chest - cut, .05f * left, Color.white, left, .5f);
                    Burst(FxShape.Shard, seed, age, chest, 9, 3.5f, 3f, 8f, .42f, .10f, 1.5f, c.look.second, c.look.main, 1f);
                }
            });
        }

        /// <summary>A kill that paid off: leaves for the jungle's gift, and a notch cut for the knife.</summary>
        public void Reward(int id, int notches, Color color)
        {
            int seed = seeds++;
            Play(.9f, age =>
            {
                if (view.IsLocal(id) || view.Unseen(id) || !ChestOf(id, out Vector3 chest))
                {
                    return;
                }
                float left = Fade(age, .9f, .4f);
                if (notches > 0)
                {
                    Vector3 at = chest + new Vector3(0f, 1.35f + .3f * Out(age / .4f), 0f);
                    fx.InkLine(at - fx.Right * .28f - fx.Up * .22f, at + fx.Right * .28f + fx.Up * .22f, .07f, Color.white, left);
                }
                Burst(FxShape.Leaf, seed, age, chest, 10, 2f, 3.5f, 3f, .9f, .13f, 0f, color, color, 1f);
            });
        }

        // ============================================================================
        // Bolete
        // ============================================================================

        void Rot(Cast c)
        {
            foreach (Vector3 point in c.points)
            {
                Vector3 to = point;
                GroundPatch patch = GroundPatch.Measure(view.Ground(point), c.radius);
                float flight = Mathf.Min(.35f, c.fuse * .5f);
                int seed = seeds++;
                Throw(c, to, flight);
                Play(c.fuse + 1.2f, age =>
                {
                    if (age < c.fuse)
                    {
                        Warn(c, patch, age);
                        if (age >= flight)
                        {
                            float t = (age - flight) / (c.fuse - flight);
                            float swell = 1f + .8f * t + .08f * Mathf.Sin(age * 30f);
                            view.ShowProp(patch, c.look.prop, patch.center + new Vector3(0f, .2f, 0f), Quaternion.identity, swell);
                            Burst(FxShape.Soft, seed, Mathf.Repeat(age, .5f), patch.center + new Vector3(0f, .4f, 0f), 6, .8f, 1.6f, 0f, .5f, .07f, 0f, c.look.main, c.look.main, .9f);
                        }
                        return;
                    }
                    float after = age - c.fuse;
                    float left = Fade(after, 1.2f, .7f);
                    Vector3 low = patch.center + new Vector3(0f, .3f, 0f);
                    Rim(fx, patch, c.radius, c.friend, false, 0f, c.look.main, left);
                    fx.Fill(patch, 0f, c.radius, c.look.second, .35f * left, .15f * left, 1f);
                    Puffs(seed, after, 1.2f, low, c.radius * .85f, 16, .85f, c.look.main, .6f);
                    Puffs(seed + 500, after, 1f, low, c.radius * .6f, 8, .7f, c.look.second, .6f);
                    Burst(FxShape.Drop, seed, after, low, 14, 5f, 6f, 13f, .8f, .11f, 1.3f, c.look.main, c.look.second, 1f);
                    float pop = 1f - after / .5f;
                    if (pop > 0f)
                    {
                        fx.Sprite(FxShape.Skull, low + new Vector3(0f, 1.1f + .4f * after, 0f), .62f, 0f, FxCanvas.Ink, .6f * pop, 1f);
                        fx.Sprite(FxShape.Skull, low + new Vector3(0f, 1.1f + .4f * after, 0f), .55f, 0f, c.look.main, pop, 1f);
                    }
                });
            }
        }

        void Frenzy(Cast c)
        {
            foreach (int id in c.targets)
            {
                int target = id;
                int seed = seeds++;
                Play(.8f, age =>
                {
                    if (!ChestOf(target, out Vector3 chest))
                    {
                        return;
                    }
                    float left = Fade(age, .8f, .4f);
                    if (target != c.casterId)
                    {
                        // Spores on a thread from Bolete to the teammate.
                        const int Beads = 14;
                        float reach = Out(age / .25f);
                        for (int i = 0; i <= Beads; i++)
                        {
                            float t = (float)i / Beads;
                            if (t <= reach)
                            {
                                Vector3 at = OnArc(c.hand, chest, .6f, t);
                                fx.Sprite(FxShape.Soft, at, .15f, 0f, FxCanvas.Ink, .4f * left, 1f);
                                fx.Sprite(FxShape.Soft, at, .13f, 0f, c.look.main, left, .8f);
                            }
                        }
                    }
                    float after = age - .15f;
                    if (after > 0f && !view.IsLocal(target))
                    {
                        Shockwave(GroundPatch.Flat(chest - new Vector3(0f, 1.1f, 0f), 1.5f), after, .4f, c.look.main, .14f);
                        Burst(FxShape.Mushroom, seed, after, chest, 7, 2.4f, 4f, 7f, .6f, .16f, 0f, c.look.main, c.look.second, 1f);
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
                // Through his own eyes: wings beating past the edges of the view.
                Play(.6f, age =>
                {
                    float left = Fade(age, .6f, .2f);
                    for (int i = 0; i < 12; i++)
                    {
                        float turn = (i + Rand(seed, i + 90)) / 12f * 2f * Mathf.PI;
                        float t = Mathf.Repeat(age * 2.2f + Rand(seed, i + 110), 1f);
                        Vector3 off = (fx.Right * Mathf.Cos(turn) * 1.5f + fx.Up * Mathf.Sin(turn)) * Mathf.Lerp(.75f, 1.05f, t);
                        Vector3 at = fx.Eye + Vector3.Cross(fx.Right, fx.Up) * Mathf.Lerp(2.6f, 1.1f, t) + off;
                        Bat(at, .15f, age * 28f + i, left * Mathf.Sin(t * Mathf.PI), c.look);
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
                    Bat(at, .24f, age * 26f + i, 1f - t * t, c.look);
                }
                Puffs(seed, age, .6f, start, .5f, 6, .5f, c.look.main, .8f);
            });
        }

        /// <summary>A bat with beating wings: dark, with a blood-red edge so it shows against the dark too.</summary>
        void Bat(Vector3 at, float size, float beat, float alpha, AbilityLook look)
        {
            DrawBat(fx, at, size, beat, alpha, look.main, look.second);
        }

        public static void DrawBat(FxCanvas fx, Vector3 at, float size, float beat, float alpha, Color dark, Color edge)
        {
            float wings = .55f + .45f * Mathf.Abs(Mathf.Sin(beat));
            fx.Along(FxShape.Bat, at, fx.Up, size * 1.16f, size * 1.16f * wings + .03f, edge, alpha, 1f);
            fx.Along(FxShape.Bat, at, fx.Up, size, size * wings, dark, alpha, 1f);
        }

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

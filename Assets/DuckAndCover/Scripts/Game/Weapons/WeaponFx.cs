using System.Collections.Generic;
using DuckAndCover.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace DuckAndCover.Game
{
    /// <summary>
    /// Every weapon effect on screen: muzzle flashes, tracers, impacts, spores and blade streaks. All of it is
    /// one mesh of camera-facing quads, rebuilt each frame and drawn with one material, so a full fight is one
    /// draw call. What an effect is made of comes from fx.json; this only moves and draws it.
    /// </summary>
    public class WeaponFx : MonoBehaviour
    {
        const int MaxParticles = 1500;
        const int BeamCell = 7;
        const float NearestDepth = 0.05f;
        // A tracer is never thinner or thicker than this on screen (half width, per metre from the eye), so a
        // shooter can follow a shot across the map and the end next to the gun does not fill the view.
        const float ThinnestStreak = 0.0088f;
        const float ThickestStreak = 0.0172f;
        const float TraceWidth = 0.55f;
        const float TraceStrength = 0.95f;
        // Seen from behind the gun, the near end is most of the line on screen: keep it bright.
        const float TailStrength = 0.75f;
        // The coloured edge covers part of what is behind it, so it also shows against a bright wall.
        const float EdgeCover = 0.7f;
        const float CoreWidth = 0.5f;
        // A wide, soft light around the line, so the eye catches a shot and can follow it.
        const float GlowWidth = 3.4f;
        const float GlowStrength = 0.42f;
        // The front of a shot is a glowing point: from behind the gun it is what the eye follows.
        const int SoftCell = 0;
        const float HeadSize = 3.2f;
        const float HeadStrength = 0.9f;

        struct Particle
        {
            public FxEmit emit;
            /// <summary>In the camera's space for a flash on the player's own weapon, else in the world.</summary>
            public bool onCamera;
            public Vector3 position;
            public Vector3 velocity;
            public float gravity;
            public float size;
            public float life;
            public float age;
            public float angle;
            public float spin;
        }

        struct Beam
        {
            public FxBeam look;
            public Vector3 from;
            public Vector3 to;
            public float age;
            /// <summary>The mark it leaves when it gets there, or null.</summary>
            public string mark;
        }

        private readonly List<Particle> particles = new List<Particle>();
        private readonly List<Beam> beams = new List<Beam>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> triangles = new List<int>();
        private Mesh mesh;
        private Transform cam;
        private uint seed = 2463534242;

        public static WeaponFx Create(Transform parent)
        {
            GameObject go = new GameObject("WeaponFx");
            go.transform.SetParent(parent, false);
            WeaponFx fx = go.AddComponent<WeaponFx>();
            fx.Build();
            return fx;
        }

        void Build()
        {
            Shader shader = Resources.Load<Shader>(HeroWeaponArt.Folder + "WeaponFx");
            Texture2D atlas = Resources.Load<Texture2D>(HeroWeaponArt.Folder + "fx_atlas");
            if (shader == null || atlas == null)
            {
                Debug.LogError("Duck and Cover: the weapon effect shader or its sprites are missing from Resources/" + HeroWeaponArt.Folder);
                return;
            }
            mesh = new Mesh { name = "Weapon effects" };
            mesh.MarkDynamic();
            Material material = new Material(shader);
            material.name = "Weapon effects";
            material.SetTexture("_MainTex", atlas);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer rend = gameObject.AddComponent<MeshRenderer>();
            rend.sharedMaterial = material;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        public void Clear()
        {
            particles.Clear();
            beams.Clear();
        }

        // ============================================================================
        // Starting effects
        // ============================================================================

        /// <summary>An effect in the world, thrown toward <paramref name="direction"/>.</summary>
        public void Emit(string id, Vector3 position, Vector3 direction)
        {
            Spawn(id, position, direction, 1f, false);
        }

        /// <summary>An effect that rides on the player's own weapon, placed in the camera's space.</summary>
        public void EmitOnCamera(string id, Vector3 position, float scale)
        {
            Spawn(id, position, Vector3.forward, scale, true);
        }

        void Spawn(string id, Vector3 position, Vector3 direction, float scale, bool onCamera)
        {
            FxEffect effect = string.IsNullOrEmpty(id) ? null : WeaponLooks.Current.Effect(id);
            if (effect == null || mesh == null)
            {
                return;
            }
            Quaternion aim = direction.sqrMagnitude < 0.000001f ? Quaternion.identity : Quaternion.LookRotation(direction);
            foreach (FxEmit emit in effect.emits)
            {
                for (int i = 0; i < emit.count && particles.Count < MaxParticles; i++)
                {
                    float off = emit.spread * Mathf.Deg2Rad * Mathf.Sqrt(Next());
                    float around = Next() * 2f * Mathf.PI;
                    Vector3 way = aim * new Vector3(Mathf.Sin(off) * Mathf.Cos(around), Mathf.Sin(off) * Mathf.Sin(around), Mathf.Cos(off));
                    Vector3 shift = new Vector3(Next() * 2f - 1f, Next() * 2f - 1f, Next() * 2f - 1f) * emit.jitter;
                    particles.Add(new Particle
                    {
                        emit = emit,
                        onCamera = onCamera,
                        position = position + (aim * new Vector3(0f, 0f, emit.along) + shift) * scale,
                        velocity = way * (emit.speed * Vary() * scale),
                        gravity = emit.gravity * scale,
                        size = emit.size * scale * (emit.count > 1 ? Vary() : 1f),
                        life = emit.life * Vary(),
                        angle = Next() * 2f * Mathf.PI,
                        spin = emit.spin * Mathf.Deg2Rad * (Next() < 0.5f ? 1f : -1f),
                    });
                }
            }
        }

        /// <summary>A tracer from the weapon to where the shot landed. The mark appears when the tracer arrives.</summary>
        public void Shoot(FxBeam look, Vector3 from, Vector3 to, string mark)
        {
            if (look.width > 0f && look.speed > 0f && mesh != null)
            {
                beams.Add(new Beam { look = look, from = from, to = to, mark = mark });
            }
            else if (!string.IsNullOrEmpty(mark))
            {
                Emit(mark, to, from - to);
            }
        }

        // Its own small generator: looks only, and no other code's random numbers move because of it.
        float Next()
        {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            return (seed & 0xFFFFFF) / 16777216f;
        }

        float Vary()
        {
            return 0.75f + 0.5f * Next();
        }

        // ============================================================================
        // Every frame
        // CombatView calls Begin, lets others add their streaks, then calls End.
        // ============================================================================

        public void Begin(Camera view)
        {
            if (mesh == null)
            {
                return;
            }
            cam = view.transform;
            vertices.Clear();
            uvs.Clear();
            colors.Clear();
            triangles.Clear();
            float dt = Time.deltaTime;
            StepBeams(dt);
            StepParticles(dt);
        }

        public void End()
        {
            if (mesh == null)
            {
                return;
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            // The quads are in world space all over the map: never cull them.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(20000f, 20000f, 20000f));
        }

        void StepBeams(float dt)
        {
            for (int i = beams.Count - 1; i >= 0; i--)
            {
                Beam beam = beams[i];
                beam.age += dt;
                Vector3 along = beam.to - beam.from;
                float length = along.magnitude;
                float head = beam.look.speed * beam.age;
                if (head >= length && !string.IsNullOrEmpty(beam.mark))
                {
                    Emit(beam.mark, beam.to, -along);
                    beam.mark = null;
                }
                beams[i] = beam;
                float tail = head - beam.look.length;
                if (length < 0.05f || (tail >= length && beam.age >= beam.look.trace))
                {
                    beams.RemoveAt(i);
                    continue;
                }
                Vector3 way = along * (1f / length);
                Vector3 reached = beam.from + way * Mathf.Min(length, head);
                if (beam.age < beam.look.trace)
                {
                    float left = 1f - beam.age / beam.look.trace;
                    float strength = beam.look.alpha * TraceStrength * left;
                    Line(beam.from, reached, beam.look.width, TraceWidth, beam.look.tint, strength * TailStrength, strength, EdgeCover);
                }
                if (tail < length)
                {
                    Streak(beam.look, beam.from + way * Mathf.Max(0f, tail), reached);
                }
            }
        }

        void StepParticles(float dt)
        {
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                Particle p = particles[i];
                p.age += dt;
                if (p.age >= p.life)
                {
                    particles[i] = particles[particles.Count - 1];
                    particles.RemoveAt(particles.Count - 1);
                    continue;
                }
                p.velocity = p.velocity * Mathf.Exp(-p.emit.drag * dt) + Vector3.down * (p.gravity * dt);
                p.position += p.velocity * dt;
                p.angle += p.spin * dt;
                particles[i] = p;
                DrawParticle(p);
            }
        }

        void DrawParticle(Particle p)
        {
            FxEmit emit = p.emit;
            float t = p.age / p.life;
            float size = p.size * (1f + (emit.grow - 1f) * (1f - (1f - t) * (1f - t)));
            float strength = emit.alpha;
            if (emit.glow)
            {
                strength *= Mathf.Min(1f, (1f - t) * 1.6f);
            }
            else
            {
                strength *= (1f - t) * Mathf.Min(1f, t * 12f + 0.4f);
            }

            Vector3 at = p.onCamera ? cam.TransformPoint(p.position) : p.position;
            Vector3 toEye = at - cam.position;
            if (toEye.sqrMagnitude < NearestDepth * NearestDepth)
            {
                return;
            }

            Vector3 right = cam.right;
            Vector3 up = cam.up;
            Vector3 u = (right * Mathf.Cos(p.angle) + up * Mathf.Sin(p.angle)) * size;
            Vector3 w = (up * Mathf.Cos(p.angle) - right * Mathf.Sin(p.angle)) * size;
            if (emit.sprite == "plus")
            {
                u = right * size;
                w = up * size;
            }
            else if (emit.stretch > 0f)
            {
                Vector3 velocity = p.onCamera ? cam.TransformDirection(p.velocity) : p.velocity;
                Vector3 sight = toEye.normalized;
                Vector3 across = velocity - sight * Vector3.Dot(velocity, sight);
                if (across.sqrMagnitude > 0.0001f)
                {
                    across = across.normalized;
                    u = across * (size * emit.stretch);
                    w = Vector3.Cross(across, sight) * size;
                }
            }
            Color32 tint = Tint(Color.Lerp(emit.from, emit.end, t), strength, emit.glow);
            Quad(at - u - w, at + u - w, at + u + w, at - u + w, emit.cell, tint, tint);
        }

        /// <summary>A streak from tail to head: a soft glow, a coloured edge and a white-hot core, brightest at the head.</summary>
        public void Streak(FxBeam look, Vector3 tail, Vector3 head)
        {
            Line(tail, head, look.width, GlowWidth, look.tint, look.alpha * GlowStrength * TailStrength, look.alpha * GlowStrength, 0f);
            Line(tail, head, look.width, 1f, look.tint, look.alpha * TailStrength, look.alpha, EdgeCover);
            Line(tail, head, look.width, CoreWidth, Color.Lerp(look.tint, Color.white, 0.75f), look.alpha * TailStrength, look.alpha, 0f);
            Head(head, look);
        }

        // ============================================================================
        // The path of a throw
        // A line along the arc, brighter toward its end, and a ring where it lands.
        // ============================================================================

        const int PathSteps = 40;
        const float PathWidth = 0.8f;
        const float LandingRadius = 0.6f;
        const int LandingSides = 28;
        const float DashShare = 0.58f;
        const float FootprintStrength = 0.3f;

        /// <summary>
        /// Draws the path of a throw as dashes. <paramref name="fromHand"/> is how far the hand is from the eye it is aimed from,
        /// <paramref name="reach"/> the radius of the burst to show on the ground (small = just the landing mark).
        /// </summary>
        public void ThrowPath(FxBeam look, Vector3 origin, Vector3 velocity, float gravity, float seconds, Vector3 fromHand, float joinSeconds, bool lands, Vector3 landing, Vector3 normal, float strength, float reach)
        {
            if (mesh == null || cam == null)
            {
                return;
            }
            Vec3 start = origin.ToVec3();
            Vec3 way = velocity.ToVec3();
            Vector3 from = origin + fromHand;
            for (int i = 1; i <= PathSteps; i++)
            {
                float t = seconds * i / PathSteps;
                Vector3 to = ThrowArc.At(start, way, gravity, t).ToVector3() + fromHand * Mathf.Clamp01(1f - t / joinSeconds);
                PathLine(from, Vector3.Lerp(from, to, DashShare), look, strength * Mathf.Lerp(0.35f, 1f, (float)i / PathSteps));
                from = to;
            }
            if (!lands)
            {
                return;
            }
            Quaternion lie = Quaternion.FromToRotation(Vector3.up, normal);
            Vector3 centre = landing + normal * 0.03f;
            float radius = Mathf.Max(LandingRadius, reach);
            Vector3 before = centre + lie * new Vector3(radius, 0f, 0f);
            for (int i = 1; i <= LandingSides; i++)
            {
                float around = i * 2f * Mathf.PI / LandingSides;
                Vector3 next = centre + lie * new Vector3(Mathf.Cos(around) * radius, 0f, Mathf.Sin(around) * radius);
                PathLine(before, next, look, strength);
                before = next;
            }
            if (reach > LandingRadius)
            {
                Vector3 u = lie * Vector3.right * radius;
                Vector3 w = lie * Vector3.forward * radius;
                Color32 fill = Tint(look.tint, FootprintStrength, true);
                Quad(centre - u - w, centre + u - w, centre + u + w, centre - u + w, SoftCell, fill, fill);
            }
            Head(centre, look);
        }

        void PathLine(Vector3 a, Vector3 b, FxBeam look, float strength)
        {
            Line(a, b, look.width, GlowWidth, look.tint, strength * GlowStrength, strength * GlowStrength, 0f);
            Line(a, b, look.width, PathWidth, look.tint, strength, strength, EdgeCover);
        }

        void Head(Vector3 at, FxBeam look)
        {
            if (mesh == null || cam == null || Vector3.Distance(at, cam.position) < NearestDepth)
            {
                return;
            }
            float size = WidthAt(at, look.width) * HeadSize;
            Vector3 u = cam.right * size;
            Vector3 w = cam.up * size;
            Color32 tint = Tint(Color.Lerp(look.tint, Color.white, 0.35f), look.alpha * HeadStrength, true);
            Quad(at - u - w, at + u - w, at + u + w, at - u + w, SoftCell, tint, tint);
        }

        void Line(Vector3 tail, Vector3 head, float width, float share, Color color, float tailStrength, float headStrength, float cover)
        {
            if (mesh == null || cam == null)
            {
                return;
            }
            Vector3 side = Vector3.Cross(head - tail, head - cam.position);
            if (side.sqrMagnitude < 0.0000001f)
            {
                return;
            }
            side = side.normalized;
            Vector3 tailSide = side * (WidthAt(tail, width) * share);
            Vector3 headSide = side * (WidthAt(head, width) * share);
            Color32 start = Tint(color, tailStrength, true);
            Color32 end = Tint(color, headStrength, true);
            start.a = (byte)(255f * Mathf.Clamp01(tailStrength * cover));
            end.a = (byte)(255f * Mathf.Clamp01(headStrength * cover));
            Quad(tail - tailSide, head - headSide, head + headSide, tail + tailSide, BeamCell, start, end);
        }

        float WidthAt(Vector3 point, float width)
        {
            float distance = Vector3.Distance(point, cam.position);
            return Mathf.Clamp(width, distance * ThinnestStreak, distance * ThickestStreak);
        }

        /// <summary>One slice of the light a blade leaves behind it, between two moments of its swing.</summary>
        public void Ribbon(Vector3 rootBefore, Vector3 tipBefore, Vector3 rootNow, Vector3 tipNow, Color tint, float before, float now)
        {
            if (mesh != null)
            {
                Quad(rootBefore, rootNow, tipNow, tipBefore, BeamCell, Tint(tint, before, true), Tint(tint, now, true));
            }
        }

        // The shader adds colour and covers with alpha, so light has no alpha and smoke has both.
        static Color32 Tint(Color color, float strength, bool glow)
        {
            // Strength is meant as a share of the light, and the shader reads these as sRGB.
            float level = Mathf.Pow(Mathf.Clamp01(strength), 1f / 2.2f);
            return new Color(color.r * level, color.g * level, color.b * level, glow ? 0f : strength);
        }

        // a and d are the start of the sprite, b and c its end.
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int cell, Color32 start, Color32 end)
        {
            int first = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            float left = (cell % 4) * 0.25f;
            float bottom = cell < 4 ? 0.5f : 0f;
            // Half a texel in, so a neighbouring sprite never bleeds over the edge.
            const float Inset = 0.002f;
            uvs.Add(new Vector2(left + Inset, bottom + Inset));
            uvs.Add(new Vector2(left + 0.25f - Inset, bottom + Inset));
            uvs.Add(new Vector2(left + 0.25f - Inset, bottom + 0.5f - Inset));
            uvs.Add(new Vector2(left + Inset, bottom + 0.5f - Inset));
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
    }
}

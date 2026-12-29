using System.Collections.Generic;
using DuckAndCover.Core;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>
    /// Draws how neutral camp guards attack, from the server's events: the tell while one winds up (it leans
    /// back and its weapon lights), the shot or ground wave it lets go, and Rootjaw's slam. The slam's
    /// warning is read from the camp's state, so someone who joins in the middle of it sees the time that is
    /// really left: a double rim round the pit at once, roots lighting from the boss outwards, everything
    /// white in the last half second, then spikes. Placeholder shapes until the creature models are in.
    /// Nothing here decides anything.
    /// </summary>
    public class GuardAttackView : MonoBehaviour
    {
        static readonly Color Pink = new Color(1.00f, 0.36f, 0.75f);
        static readonly Color White = new Color(1.00f, 0.95f, 0.95f);
        static readonly Color Ivory = new Color(0.96f, 0.88f, 0.70f);
        static readonly Color Water = new Color(0.72f, 0.97f, 0.93f);
        static readonly Color Root = new Color(0.27f, 0.12f, 0.22f);

        const float FollowThrough = 0.18f;
        const float WhiteSeconds = 0.5f;
        const float SpikeSeconds = 0.45f;

        sealed class Tell
        {
            public string typeId;
            public float age, seconds;
            public GameObject glow;
        }

        sealed class Flying
        {
            public GameObject go;
            public string typeId;
            public Vector3 at, dir;
            public float speed, left, sinceSpike, halfWidth;
        }

        sealed class Slam
        {
            public GameObject root;
            public Vector3 center;
            public float radius, left, seconds;
            public int unitId;
            public readonly List<GameObject> strips = new List<GameObject>();
            public readonly List<float> reach = new List<float>();
            public readonly List<GameObject> whites = new List<GameObject>();
        }

        readonly Dictionary<int, Tell> tells = new Dictionary<int, Tell>();
        readonly Dictionary<int, float> struck = new Dictionary<int, float>();
        readonly Dictionary<int, Flying> shots = new Dictionary<int, Flying>();
        readonly Dictionary<string, Slam> slams = new Dictionary<string, Slam>();
        readonly List<int> scratch = new List<int>();
        readonly List<string> names = new List<string>();
        SessionClient client;

        void OnDestroy() => Bind(null);

        void Bind(SessionClient next)
        {
            if (client == next) return;
            if (client != null)
            {
                client.Events.Unsubscribe(OnEvent);
                client.SnapshotReceived -= OnSnapshot;
            }
            client = next;
            foreach (var t in tells.Values) Remove(t.glow);
            foreach (var s in shots.Values) Remove(s.go);
            foreach (var s in slams.Values) Remove(s.root);
            tells.Clear();
            shots.Clear();
            slams.Clear();
            struck.Clear();
            if (client != null)
            {
                client.Events.Subscribe(OnEvent);
                client.SnapshotReceived += OnSnapshot;
            }
        }

        static void Remove(GameObject go)
        {
            if (go != null) Destroy(go);
        }

        void OnEvent(GameEvent e)
        {
            switch (e)
            {
                case GuardWindupEvent up:
                    EndTell(up.unitId, false);
                    tells[up.unitId] = new Tell { typeId = up.typeId, seconds = Mathf.Max(0.05f, up.seconds), glow = BuildGlow(up.typeId) };
                    break;
                case GuardWindupCancelledEvent off:
                    EndTell(off.unitId, false);
                    break;
                case UnitDestroyedEvent gone:
                    EndTell(gone.unitId, false);
                    break;
                case GuardShotEvent shot:
                    EndTell(shot.unitId, true);
                    Launch(shot);
                    break;
                case GuardShotEndedEvent end:
                    if (shots.TryGetValue(end.shotId, out var f))
                    {
                        Remove(f.go);
                        shots.Remove(end.shotId);
                    }
                    if (end.hitPlayerId >= 0) Spark(end.at.ToVector3());
                    break;
                case CampSlammedEvent slam:
                    Land(slam);
                    break;
            }
        }

        void Update()
        {
            var runner = SessionRunner.Instance;
            Bind(runner == null ? null : runner.Client);
            if (client == null) return;
            float dt = Time.deltaTime;
            var units = UnitView.Instance;

            foreach (var pair in tells)
            {
                var t = pair.Value;
                t.age += dt;
                float k = Mathf.Clamp01(t.age / t.seconds);
                if (units == null || !units.Drawn(pair.Key, out var feet, out float yaw, out float height)) { t.glow.SetActive(false); continue; }
                units.Lean(pair.Key, -14f * k, -0.10f * height * k);
                PlaceGlow(t, feet, yaw, height, k);
            }

            // The blow itself: a quick lean forward, then back to standing.
            scratch.Clear();
            scratch.AddRange(struck.Keys);
            foreach (int id in scratch)
            {
                float left = struck[id] - dt;
                if (left <= 0f) struck.Remove(id);
                else struck[id] = left;
                float k = Mathf.Clamp01(left / FollowThrough);
                if (units != null) units.Lean(id, 22f * k, 0.35f * k);
            }

            foreach (var s in shots.Values) Fly(s, dt);
            foreach (var s in slams.Values) Warn(s, dt, units);
        }

        // ---- Tells ----

        void EndTell(int unitId, bool strikes)
        {
            if (tells.TryGetValue(unitId, out var t))
            {
                Remove(t.glow);
                tells.Remove(unitId);
            }
            if (strikes) struck[unitId] = FollowThrough;
            else if (UnitView.Instance != null) UnitView.Instance.Lean(unitId, 0f, 0f);
        }

        /// <summary>What lights up: a muzzle, a back spine, a beak, a fist or a tusk.</summary>
        GameObject BuildGlow(string typeId)
        {
            var root = new GameObject("GuardTell");
            root.transform.SetParent(transform, false);
            switch (typeId)
            {
                case LaneRuleset.CampGuard:
                    Shard(root.transform, "Spine", Vector3.zero, Quaternion.identity, new Vector3(0.2f, 0.8f, 0.2f), White);
                    break;
                case LaneRuleset.CampRunner:
                    Shard(root.transform, "Beak", Vector3.zero, Ahead, new Vector3(0.14f, 0.6f, 0.14f), Water);
                    break;
                case LaneRuleset.CampBrute:
                    Glow(root.transform, PrimitiveType.Sphere, "Fist", Vector3.zero, Vector3.one * 0.6f, Pink);
                    break;
                case LaneRuleset.CampBoss:
                    Shard(root.transform, "Tusk", Vector3.zero, Ahead, new Vector3(0.4f, 1.6f, 0.4f), Ivory);
                    Shard(root.transform, "Tip", Vector3.forward * 1.0f, Ahead, new Vector3(0.3f, 0.7f, 0.3f), White);
                    break;
                default:
                    Glow(root.transform, PrimitiveType.Sphere, "Muzzle", Vector3.zero, Vector3.one * 0.3f, Pink);
                    Glow(root.transform, PrimitiveType.Sphere, "Core", Vector3.forward * 0.1f, Vector3.one * 0.2f, White);
                    break;
            }
            return root;
        }

        static void PlaceGlow(Tell t, Vector3 feet, float yaw, float height, float k)
        {
            var facing = Quaternion.Euler(0f, yaw, 0f);
            Vector3 at;
            var turn = Quaternion.identity;
            switch (t.typeId)
            {
                case LaneRuleset.CampGuard: // the spine tips up and forward
                    at = new Vector3(0f, 0.95f * height, -0.1f * height);
                    turn = Quaternion.Euler(-50f + 90f * k, 0f, 0f);
                    break;
                case LaneRuleset.CampRunner: // the neck folds back
                    at = new Vector3(0f, (0.85f - 0.2f * k) * height, (0.35f - 0.2f * k) * height);
                    break;
                case LaneRuleset.CampBrute: // the fist goes back and up
                    at = new Vector3(0.42f * height, (0.4f + 0.45f * k) * height, (0.2f - 0.5f * k) * height);
                    break;
                case LaneRuleset.CampBoss: // the tusk dips, then draws back
                    at = new Vector3(0.22f * height, (0.6f - 0.35f * k) * height, (0.25f - 0.1f * k) * height);
                    turn = Quaternion.Euler(-25f * k, -20f * k, 0f);
                    break;
                default: // the arm cannon charges
                    at = new Vector3(0.18f * height, 0.6f * height, 0.45f * height);
                    break;
            }
            t.glow.transform.position = feet + facing * at;
            t.glow.transform.rotation = facing * turn;
            t.glow.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 1f, k);
        }

        // ---- Shots ----

        static bool IsWave(string typeId) =>
            typeId == LaneRuleset.CampRunner || typeId == LaneRuleset.CampBrute || typeId == LaneRuleset.CampBoss;

        void Launch(GuardShotEvent shot)
        {
            var rules = SessionRunner.Instance == null ? null : SessionRunner.Instance.ClientRules;
            var attack = rules == null ? new GuardAttackDef() : rules.lanes.GuardAttack(shot.typeId);
            var root = new GameObject("GuardShot " + shot.shotId);
            root.transform.SetParent(transform, false);
            var f = new Flying
            {
                go = root, typeId = shot.typeId, at = shot.from.ToVector3(), dir = shot.direction.ToVector3(),
                speed = shot.speed, left = shot.range, halfWidth = attack.halfWidth,
            };
            if (shot.typeId == LaneRuleset.CampGuard)
            {
                Shard(root.transform, "Quill", Vector3.back * 0.35f, Ahead, new Vector3(0.2f, 0.9f, 0.2f), Pink);
                Shard(root.transform, "Core", Vector3.forward * 0.1f, Ahead, new Vector3(0.14f, 0.5f, 0.14f), White);
                Glow(root.transform, PrimitiveType.Cube, "Trail", Vector3.back * 0.9f, new Vector3(0.04f, 0.04f, 1.2f), Pink);
            }
            else if (IsWave(shot.typeId))
            {
                // A crest of shards across the whole width that can hit, swept back at the ends.
                bool water = shot.typeId == LaneRuleset.CampRunner;
                float w = attack.halfWidth, tall = water ? 0.7f : 0.8f + w * 0.5f;
                for (int i = -2; i <= 2; i++)
                {
                    float off = Mathf.Abs(i) * 0.5f;
                    Shard(root.transform, "Crest", new Vector3(i * w * 0.45f, -0.1f, -0.35f * off), Quaternion.Euler(water ? 50f : 28f, 0f, -14f * i),
                        new Vector3(0.16f + w * 0.3f, tall * (1f - 0.4f * off), 0.16f + w * 0.2f), water ? Water : i % 2 == 0 ? Ivory : White);
                }
            }
            else
            {
                Glow(root.transform, PrimitiveType.Cube, "Pulse", Vector3.zero, new Vector3(0.12f, 0.12f, 0.8f), Pink);
                Glow(root.transform, PrimitiveType.Sphere, "Core", Vector3.forward * 0.35f, Vector3.one * 0.2f, White);
            }
            if (f.dir.sqrMagnitude < 1e-6f) f.dir = Vector3.forward;
            Pose(f);
            shots[shot.shotId] = f;
        }

        void Fly(Flying f, float dt)
        {
            if (f.go == null || f.left <= 0f) return;
            float step = Mathf.Min(f.left, f.speed * dt);
            f.at += f.dir * step;
            f.left -= step;
            if (f.left <= 0f) { f.go.SetActive(false); return; }
            Pose(f);
            if (f.typeId != LaneRuleset.CampBrute && f.typeId != LaneRuleset.CampBoss) return;
            // The heavy blows throw up stone behind them.
            f.sinceSpike += step;
            if (f.sinceSpike < 0.7f) return;
            f.sinceSpike = 0f;
            float side = Mathf.Sin(f.at.x * 7f + f.at.z * 11f) * f.halfWidth * 0.7f;
            var spike = Shard(transform, "GuardSpike", f.go.transform.position + f.go.transform.rotation * new Vector3(side, -0.1f, -0.3f),
                f.go.transform.rotation * Quaternion.Euler(25f, 40f, side * 40f), new Vector3(0.3f, 0.75f, 0.3f), f.typeId == LaneRuleset.CampBoss ? Pink : Ivory);
            Destroy(spike, 0.3f);
        }

        /// <summary>Bolts are drawn on their line; waves run along the floor under it.</summary>
        static void Pose(Flying f)
        {
            Vector3 at = f.at, facing = f.dir;
            if (IsWave(f.typeId))
            {
                facing.y = 0f;
                if (facing.sqrMagnitude < 1e-6f) facing = Vector3.forward;
                if (PhysicsWorld.Cast(f.at.ToVec3(), new Vec3(0f, -1f, 0f), 6f, out var floor)) at = floor.point.ToVector3();
                else at += Vector3.down;
            }
            f.go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing));
        }

        void Spark(Vector3 at)
        {
            var spark = Glow(transform, PrimitiveType.Sphere, "GuardHit", at, Vector3.one * 0.26f, White);
            Destroy(spark, 0.1f);
            var ring = Glow(transform, PrimitiveType.Cube, "GuardHit", at, new Vector3(0.6f, 0.05f, 0.05f), Pink);
            ring.transform.rotation = Quaternion.Euler(0f, 45f, 35f);
            Destroy(ring, 0.12f);
        }

        // ---- Rootjaw's slam ----

        /// <summary>The camps say when a slam is coming and how long is left; a warning that stopped (the boss fell) goes.</summary>
        void OnSnapshot()
        {
            var lanes = client.Snapshot == null ? null : client.Snapshot.lanes;
            names.Clear();
            if (lanes != null)
                foreach (var c in lanes.camps)
                {
                    if (c.slamIn <= 0f) continue;
                    names.Add(c.id);
                    if (!slams.TryGetValue(c.id, out var s))
                    {
                        var def = CampOnMap(c.id);
                        if (def == null) continue;
                        slams[c.id] = s = BuildSlam(def);
                    }
                    s.left = c.slamIn;
                    s.seconds = Mathf.Max(0.1f, c.slamSeconds);
                }
            foreach (var id in new List<string>(slams.Keys))
            {
                if (names.Contains(id)) continue;
                StopSlam(id);
            }
        }

        void StopSlam(string campId)
        {
            if (!slams.TryGetValue(campId, out var s)) return;
            Remove(s.root);
            if (UnitView.Instance != null) UnitView.Instance.Lean(s.unitId, 0f, 0f);
            slams.Remove(campId);
        }

        static CampDef CampOnMap(string id)
        {
            var map = MapScene.Current;
            if (map == null) return null;
            foreach (var c in map.camps) if (c.id == id) return c;
            return null;
        }

        /// <summary>The boss among the units, nearest the pit's middle.</summary>
        int BossNear(Vector3 center)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            if (client.Snapshot.units != null)
                foreach (var u in client.Snapshot.units)
                {
                    if (u.typeId != LaneRuleset.CampBoss) continue;
                    float d = (u.position.ToVector3() - center).sqrMagnitude;
                    if (d < bestDist) { bestDist = d; best = u.id; }
                }
            return best;
        }

        Slam BuildSlam(CampDef def)
        {
            var center = def.pad.ToVector3();
            var s = new Slam { center = center, radius = def.pitRadius, unitId = BossNear(center) };
            s.root = new GameObject("Slam " + def.id);
            s.root.transform.SetParent(transform, false);
            s.root.transform.position = center;

            // The rim is exactly where the slam stops, with a second line just inside it.
            Rim(s, def.pitRadius, 0.16f, Pink);
            Rim(s, def.pitRadius - 0.45f, 0.08f, White);

            const int Roots = 12;
            for (int i = 0; i < Roots; i++)
            {
                float angle = 360f * (i + 0.35f * Mathf.Sin(i * 5.1f)) / Roots;
                Vector3 from = Spot(angle, 1.2f);
                int steps = Mathf.Max(3, Mathf.CeilToInt(def.pitRadius / 2f));
                for (int k = 1; k <= steps; k++)
                {
                    float r = Mathf.Lerp(1.2f, def.pitRadius - 0.5f, k / (float)steps);
                    Vector3 to = Spot(angle + 9f * Mathf.Sin(i * 3.7f + k * 2.3f), r);
                    float thick = Mathf.Lerp(0.34f, 0.12f, k / (float)steps);
                    Strip(s, from, to, thick, r);
                    if (k > 1 && k < steps)
                        Strip(s, to, Spot(angle + (k % 2 == 0 ? 16f : -16f), Mathf.Min(def.pitRadius - 0.6f, r + 1.6f)), thick * 0.55f, r + 1.2f);
                    from = to;
                }
            }
            return s;
        }

        static Vector3 Spot(float degrees, float radius) => Quaternion.Euler(0f, degrees, 0f) * new Vector3(0f, 0f, radius);

        void Rim(Slam s, float radius, float thick, Color color)
        {
            int parts = Mathf.CeilToInt(radius * 4.5f);
            for (int i = 0; i < parts; i++)
            {
                Vector3 a = Spot(360f * i / parts, radius), b = Spot(360f * (i + 1) / parts, radius);
                Line(s.root.transform, a, b, thick, 0.07f, color);
            }
        }

        /// <summary>One piece of root: dark bark, a pink vein that lights as the warning reaches it, and a white one for the end.</summary>
        void Strip(Slam s, Vector3 from, Vector3 to, float thick, float reach)
        {
            var piece = new GameObject("Root");
            piece.transform.SetParent(s.root.transform, false);
            var bark = Paint.Block(piece.transform, "Bark", (from + to) * 0.5f, new Vector3(thick * 1.7f, 0.05f, (to - from).magnitude + thick), Root, false);
            bark.transform.localRotation = Quaternion.LookRotation(to - from);
            Line(piece.transform, from, to, thick, 0.05f, Pink);
            var white = Line(piece.transform, from, to, thick * 0.6f, 0.075f, White);
            white.SetActive(false);
            piece.SetActive(false);
            s.strips.Add(piece);
            s.reach.Add(reach);
            s.whites.Add(white);
        }

        static GameObject Line(Transform parent, Vector3 from, Vector3 to, float thick, float up, Color color)
        {
            var go = Glow(parent, PrimitiveType.Cube, "Vein", (from + to) * 0.5f + Vector3.up * up, new Vector3(thick, 0.04f, (to - from).magnitude + thick * 0.5f), color);
            go.transform.localRotation = Quaternion.LookRotation(to - from);
            return go;
        }

        void Warn(Slam s, float dt, UnitView units)
        {
            s.left = Mathf.Max(0f, s.left - dt);
            float k = 1f - Mathf.Clamp01(s.left / s.seconds);
            float front = s.radius * Mathf.Clamp01(k / 0.6f);
            bool last = s.left <= WhiteSeconds;
            for (int i = 0; i < s.strips.Count; i++)
            {
                bool on = s.reach[i] <= front + 0.01f || k >= 0.6f;
                if (s.strips[i].activeSelf != on) s.strips[i].SetActive(on);
                if (s.whites[i].activeSelf != last) s.whites[i].SetActive(last);
            }
            // It rears up, then drops its crown in the last half second.
            if (units != null) units.Lean(s.unitId, last ? Mathf.Lerp(20f, -30f, s.left / WhiteSeconds) : -30f * Mathf.Clamp01(k * 3f), 0f);
        }

        void Land(CampSlammedEvent slam)
        {
            StopSlam(slam.campId);
            struck[slam.unitId] = FollowThrough;
            var root = new GameObject("SlamSpikes");
            root.transform.SetParent(transform, false);
            root.transform.position = slam.center.ToVector3();
            int rings = Mathf.Max(2, Mathf.RoundToInt(slam.radius / 2.4f));
            for (int r = 1; r <= rings; r++)
            {
                float radius = slam.radius * (r - 0.35f) / rings;
                int count = 5 + r * 4;
                for (int i = 0; i < count; i++)
                {
                    float wobble = Mathf.Sin(i * 12.9f + r * 4.1f);
                    float tall = 1.0f + 0.5f * wobble;
                    Vector3 at = Spot(360f * (i + 0.3f * wobble) / count, radius);
                    Spike(root.transform, at, tall, 18f * wobble, i * 47f);
                }
            }
            foreach (int id in slam.heroes)
                if (CombatView.Instance != null && CombatView.Instance.DrawnFeet(id, out var feet))
                    for (int i = 0; i < 6; i++) Spike(root.transform, feet - root.transform.position + Spot(i * 60f, 0.55f), 1.5f, 24f, i * 60f + 90f);
            Destroy(root, SpikeSeconds);
        }

        static void Spike(Transform parent, Vector3 at, float tall, float tilt, float turn)
        {
            var turned = Quaternion.Euler(0f, turn, tilt);
            Shard(parent, "Spike", at + Vector3.down * 0.15f, turned, new Vector3(0.42f, tall * 1.25f, 0.42f), Pink);
            Shard(parent, "SpikeTip", at + turned * (Vector3.up * tall * 0.55f), turned, new Vector3(0.26f, tall * 0.6f, 0.26f), White);
        }

        // ---- Glowing shapes ----

        static readonly Dictionary<Color32, Texture2D> pixels = new Dictionary<Color32, Texture2D>();

        /// <summary>A shape that lights itself, so a warning reads the same in sun and shade.</summary>
        static GameObject Glow(Transform parent, PrimitiveType type, string name, Vector3 at, Vector3 size, Color color)
        {
            var go = Paint.Shape(type, parent, name, at, size, color, false);
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = Lit(color);
            return go;
        }

        static Material Lit(Color color)
        {
            Color32 key = color;
            if (!pixels.TryGetValue(key, out var pixel) || pixel == null)
            {
                pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                pixel.name = "GuardGlow " + key;
                pixel.SetPixel(0, 0, color);
                pixel.Apply();
                pixels[key] = pixel;
            }
            return Paint.Textured(pixel, true);
        }

        /// <summary>Points a shard, which stands on its lower tip, along its parent's facing.</summary>
        static readonly Quaternion Ahead = Quaternion.Euler(90f, 0f, 0f);
        static Mesh shard;

        /// <summary>A four-sided crystal, pointed at both ends and widest a third of the way up, 1 m tall before <paramref name="size"/>.</summary>
        static GameObject Shard(Transform parent, string name, Vector3 at, Quaternion turn, Vector3 size, Color color)
        {
            if (shard == null) shard = BuildShard();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = turn;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = shard;
            go.AddComponent<MeshRenderer>().sharedMaterial = Lit(color);
            return go;
        }

        static Mesh BuildShard()
        {
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            Vector3 top = Vector3.up, bottom = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = Spot(90f * i, 0.5f) + Vector3.up * 0.33f, b = Spot(90f * (i + 1), 0.5f) + Vector3.up * 0.33f;
                foreach (var p in new[] { a, b, top, b, a, bottom })
                {
                    triangles.Add(points.Count);
                    points.Add(p);
                    uvs.Add(new Vector2(0.5f, 0.5f));
                }
            }
            var mesh = new Mesh { name = "GuardShard" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using DuckAndCover.Core;
using DuckAndCover.Game;
using UnityEngine;

namespace AbilityPreview
{
    /// <summary>A clip being played: the real rules on a loopback session, watched by a player who only looks on.</summary>
    class Stage
    {
        public const float Dt = .05f;
        public const int Enemy3 = 103;
        static readonly int[] Everyone = { 1, 2, 3, 101, 102, 103 };
        public readonly HeroHarness H;
        public readonly LoopbackNetwork Net = new LoopbackNetwork();
        public readonly SessionHost Host;
        public readonly SessionClient Watcher;
        public readonly Clip Clip;
        public readonly Dictionary<int, string> Heroes = new Dictionary<int, string>();
        public readonly Dictionary<int, Vec3> Before = new Dictionary<int, Vec3>();
        /// <summary>What a body is doing: which clip, since when, from which second in it.</summary>
        public readonly Dictionary<int, (string move, float since, float from)> Moves = new Dictionary<int, (string, float, float)>();
        readonly List<Push> pushes = new List<Push>();
        readonly Dictionary<int, Vec3> walks = new Dictionary<int, Vec3>();
        public float Now;

        class Push { public int id; public Vec3 from, by; public float lift, seconds, age; }

        public Stage(Clip clip)
        {
            Clip = clip;
            Heroes[HeroHarness.A1] = clip.hero;
            if (clip.friendHero != "") Heroes[HeroHarness.A2] = clip.friendHero;
            if (clip.enemyHero != "") Heroes[HeroHarness.B1] = clip.enemyHero;
            if (clip.enemy2Hero != "") Heroes[HeroHarness.B2] = clip.enemy2Hero;
            if (clip.enemy3Hero != "") Heroes[Enemy3] = clip.enemy3Hero;
            H = new HeroHarness(Heroes, 3);
            H.Map.Wall(new Vec3(0f, -.5f, 0f), new Vec3(400f, 1f, 400f));
            foreach (var w in clip.walls) H.Map.Wall(new Vec3(w[0], w[1], w[2]), new Vec3(w[3], w[4], w[5]));
            Host = new SessionHost(H.Match, H.Events, Net);
            Net.Host = Host;
            // The test harness has already handed out ids 1 to 3 and 101 to 103.
            typeof(SessionHost).GetField("nextPlayerId", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(Host, 50);
            H.Combat.Attach(Host);
            H.Heroes.Attach(Host);
            Watcher = Net.Connect("Watcher", "watcher", clip.foe ? TeamId.B : TeamId.A);
            Net.Pump();
            if (!Watcher.IsWelcomed) throw new Exception("the watcher could not join: " + Watcher.RefusedReason);
            if (clip.own || clip.sides) typeof(SessionClient).GetProperty("PlayerId").SetValue(Watcher, 1);
            H.Events.Subscribe(OnEvent);
            foreach (int id in Everyone) H.Place(id, 150f + id, 150f);
            H.Place(1, 0f, 0f);
            if (clip.friendHero != "") H.Place(2, clip.friend[0], clip.friend[1]);
            if (clip.enemyHero != "") Face(101, clip.enemy);
            if (clip.enemy2Hero != "") Face(102, clip.enemy2);
            if (clip.enemy3Hero != "") Face(Enemy3, clip.enemy3);
            H.M(1).yaw = Yaw(clip.aim[0], clip.aim[2]);
            foreach (string up in clip.upgrades)
                if (!H.Heroes.ApplyUpgrade(1, clip.hero, up).IsAccepted) throw new Exception("no upgrade " + up);
            Physics.World = H.Map;
        }

        static float Yaw(float x, float z) => MathF.Atan2(x, z) * 180f / MathF.PI;

        void Face(int id, float[] at)
        {
            H.Place(id, at[0], at[1]);
            H.M(id).yaw = Yaw(-at[0], -at[1]);
        }

        public void Hurt(int id, float share) => H.Unit(id).health = H.Stat(id, StatIds.MaxHealth) * share;

        /// <summary>Something for a cleanse to take off: a bleed and a poison an enemy would have given.</summary>
        public void Poison(int id, int from)
        {
            H.Abilities.ApplyStatus(id, "skulk_bleed", from);
            H.Abilities.ApplyStatus(id, "bolete_poison", from);
        }

        /// <summary>Walk sideways or backwards from now on, always looking at the caster.</summary>
        public void FaceCaster(int id) => facing.Add(id);
        readonly HashSet<int> facing = new HashSet<int>();

        public void Walk(int id, float x, float z) => walks[id] = new Vec3(x, 0f, z);

        readonly Dictionary<int, float> nextShot = new Dictionary<int, float>();
        public void Shoot(int id, float t, float from, float to, int at = HeroHarness.A1)
        {
            if (t < from || t > to || (nextShot.TryGetValue(id, out float next) && t < next)) return;
            nextShot[id] = t + .35f;
            if (id == HeroHarness.A1) Moves[id] = ("fire", Now, 0f);
            H.FireAt(id, H.ChestOf(at == id ? HeroHarness.B1 : at));
        }

        /// <summary>The enemy's shots wear whatever stands in the world down, from whole to gone between two moments.</summary>
        public void Wear(float t, float from, float to)
        {
            foreach (var o in H.Abilities.State.objects.ToArray())
            {
                float over = o.health - o.def.health * (1f - Math.Max(0f, (t - from) / (to - from)));
                if (o.def.health > 0f && over > 0f) H.Abilities.DamageObject(o.id, over + 1e-3f, HeroHarness.B1);
            }
        }

        void OnEvent(GameEvent e)
        {
            if (e is PushedEvent p)
            {
                var m = H.M(p.targetId);
                var dir = p.direction;
                if (p.mode != PushDirections.Aim && p.mode != PushDirections.Leap && dir.Magnitude < 1e-3f) dir = m.position - p.origin;
                dir.y = 0f;
                pushes.RemoveAll(x => x.id == p.targetId);
                pushes.Add(new Push { id = p.targetId, from = m.position, by = dir.Magnitude < 1e-3f ? Vec3.Zero : dir.Normalized * p.distance, lift = p.lift, seconds = Math.Max(.05f, p.seconds) });
            }
        }

        /// <summary>Where the caster looks: at the clip's aim, or still on the way there while a throw is held.</summary>
        public Vec3 AimAt(float t)
        {
            float still = Clip.hold <= 0f ? 0f : Math.Min(1f, Math.Max(0f, (-t - .7f) / (Clip.hold - .7f)));
            return (new Vec3(Clip.aim[0] - Clip.sweep * still, Clip.aim[1], Clip.aim[2]) - H.Eye(1)).Normalized;
        }

        /// <summary>Hold the throw or not. Only the caster's own machine knows, so the other team's film shows nothing.</summary>
        public void Hold(float t)
        {
            var local = CombatView.Instance.Local;
            bool holding = Clip.hold > 0f && t >= -Clip.hold && t < -1e-3f && !Clip.foe;
            local.ThrowSlot = holding ? H.Unit(1).slots.FindIndex(s => s.abilityId == Clip.ability) : -1;
            local.Eye = H.Eye(1);
            local.Aim = AimAt(t);
        }

        public void Use()
        {
            int slot = H.Unit(1).slots.FindIndex(s => s.abilityId == Clip.ability);
            var result = H.Combat.Apply(new UseAbilityCommand { playerId = 1, slot = slot, abilityId = "", aimOrigin = H.Eye(1), aimDirection = AimAt(0f), tick = H.S.tick });
            if (!result.IsAccepted) Console.WriteLine("  REFUSED " + Clip.id + " slot " + slot + ": " + result.reason);
        }

        public void Tick()
        {
            foreach (int id in Heroes.Keys) Before[id] = H.M(id).position;
            foreach (var p in pushes)
            {
                p.age += Dt;
                float t = Math.Min(1f, p.age / p.seconds);
                var at = p.from + p.by * t;
                at.y = p.lift * 4f * t * (1f - t);
                H.M(p.id).position = at;
            }
            pushes.RemoveAll(p => p.age >= p.seconds);
            foreach (var w in walks)
            {
                if (pushes.Any(p => p.id == w.Key)) continue;
                H.M(w.Key).position += w.Value * Dt;
                if (!facing.Contains(w.Key)) H.M(w.Key).yaw = Yaw(w.Value.x, w.Value.z);
            }
            foreach (int id in Heroes.Keys)
            {
                bool walking = walks.ContainsKey(id);
                if (walking && (!Moves.TryGetValue(id, out var m) || m.move != "run") ) Moves[id] = ("run", Now, 0f);
                if (!walking && Moves.TryGetValue(id, out var r) && r.move == "run") Moves.Remove(id);
            }
            walks.Clear();
            Host.Tick();
            Net.Pump();
            foreach (int id in Everyone) H.Combat.History.Record(id, H.S.tick, H.M(id).Pose(H.S.IsAlive(id)));
        }
    }

    static class Preview
    {
        const int Fps = 30;
        /// <summary>Seconds shown before the key is pressed.</summary>
        const float Lead = .4f;

        /// <summary>preview [output folder] [clip ids...]; "stills" as the last word lists nothing but checks every clip runs.</summary>
        static int Main(string[] args)
        {
            string output = args[0];
            Resources.Root = Path.Combine(Repo.Root, "Assets", "DuckAndCover", "Data", "Resources");
            foreach (var clip in Clips.All())
            {
                if (args.Length > 1 && !args.Skip(1).Any(a => clip.id == a || clip.id.StartsWith(a + "_") || clip.hero == a)) continue;
                Film(clip, Path.Combine(output, clip.id));
            }
            return 0;
        }

        static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(target, null);

        static void Film(Clip clip, string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            GameObject.All.Clear();
            var stage = new Stage(clip);
            for (int i = 0; i < 4; i++) stage.Tick();
            clip.setup?.Invoke(stage);
            SessionRunner.Instance.Client = stage.Watcher;
            SessionRunner.Instance.ClientRules = stage.H.Combat.Rules;
            var eye = new Vector3(clip.camera[0], clip.camera[1], clip.camera[2]);
            var cam = Camera.main = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(new Vector3(clip.look[0], clip.look[1], clip.look[2]) - eye));
            var view = new GameObject("AbilityView").AddComponent<AbilityView>();
            cam.fieldOfView = clip.fov;
            Call(view, "Awake");

            using var bin = new BinaryWriter(File.Create(file + ".bin"));
            var scene = new Writer(bin);
            var frames = new List<object>();
            float lead = Lead + clip.hold;
            int count = (int)((lead + clip.seconds) * Fps);
            float toTick = 0f;
            bool used = false;
            for (int f = 0; f < count; f++)
            {
                float t = f / (float)Fps - lead;
                stage.Now = t;
                Time.deltaTime = 1f / Fps;
                Time.time += Time.deltaTime;
                UnityEngine.Object.DestroyDue();
                toTick -= Time.deltaTime;
                while (toTick <= 1e-4f)
                {
                    if (!used && t >= -1e-3f)
                    {
                        used = true;
                        stage.Use();
                    }
                    if (used) clip.each?.Invoke(stage, t);
                    stage.Tick();
                    toTick += Stage.Dt;
                }
                float blend = 1f - toTick / Stage.Dt;
                var bodies = new List<object>();
                foreach (var h in stage.Heroes)
                {
                    int id = h.Key;
                    var m = stage.H.M(id);
                    var at = Vector3.Lerp(stage.Before[id].ToVector3(), m.position.ToVector3(), blend);
                    CombatView.Instance.Feet[id] = at;
                    var unit = stage.H.Unit(id);
                    bool friend = (id < 100) != clip.foe;
                    string move = "idle";
                    float time = t + lead + id * .37f;
                    if (id == 1 && t > -clip.moveAt && !stage.Moves.ContainsKey(1)) { move = clip.move; time = t + clip.moveAt; }
                    if (stage.Moves.TryGetValue(id, out var now)) { move = now.move; time = t - now.since + now.from; }
                    bool seen = true;
#if !BEFORE
                    // As CombatView hides them.
                    seen = !(unit.HasStatus("vampire_bat_form") || (unit.stealthed && !friend));
#else
                    seen = true; // a cloaked enemy was drawn in full from within 5 m
#endif
                    if (!stage.H.S.IsAlive(id) || clip.own && id == 1) seen = false;
                    bodies.Add(new { id, hero = h.Value, x = at.x, y = at.y, z = at.z, m.yaw, move, time, seen, friend, revealed = CombatView.Instance.Revealed.TryGetValue(id, out float nearer) ? nearer : 0f, sheen = CombatView.Instance.Sheens.TryGetValue(id, out var sheen) ? new[] { sheen.color.r, sheen.color.g, sheen.color.b, sheen.alone ? 1f : 0f } : null, health = unit.health / stage.H.Stat(id, StatIds.MaxHealth) });
                }
                if (clip.own)
                {
                    CombatView.Instance.Local.Yaw = stage.H.M(1).yaw;
                    eye = CombatView.Instance.Feet[1] + Vector3.up * 1.6f;
                    var to = new Vector3(clip.aim[0], 1.2f, clip.aim[2]);
                    cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(clip.hold > 0f ? stage.AimAt(t).ToVector3() : new Vector3(to.x, 0f, to.z).normalized + Vector3.down * .12f));
                }
                stage.Hold(t);
                Call(view, "Update");
                Call(view, "LateUpdate");
                var ahead = eye + cam.transform.forward;
                frames.Add(new { t, eye = new[] { eye.x, eye.y, eye.z }, ahead = new[] { ahead.x, ahead.y, ahead.z }, bodies, draws = scene.Draws() });
            }
            var head = new { clip.id, clip.hero, clip.ability, clip.foe, fps = Fps, clip.camera, clip.look, clip.fov, clip.walls, meshes = scene.Meshes, textures = scene.Textures, frames };
            File.WriteAllText(file + ".json", JsonSerializer.Serialize(head));
            Console.WriteLine(clip.id + ": " + count + " frames");
            SessionRunner.Instance.Client = null;
            Call(view, "Update");
            CombatView.Instance.Feet.Clear();
            CombatView.Instance.Revealed.Clear();
            CombatView.Instance.Sheens.Clear();
        }
    }

    /// <summary>Writes what is on show each frame. Meshes go in the file once; the effect meshes every frame.</summary>
    class Writer
    {
        readonly BinaryWriter bin;
        readonly Dictionary<Mesh, int> known = new Dictionary<Mesh, int>();
        public readonly List<object> Meshes = new List<object>();
        public readonly List<object> Textures = new List<object>();
        readonly Dictionary<Texture2D, int> textures = new Dictionary<Texture2D, int>();

        public Writer(BinaryWriter bin) { this.bin = bin; }

        static float[] Floats(Vector3 v) => new[] { v.x, v.y, v.z };

        public List<object> Draws()
        {
            var list = new List<object>();
            foreach (var go in GameObject.All)
            {
                var filter = go.GetComponent<MeshFilter>();
                var rend = go.GetComponent<MeshRenderer>();
                if (filter == null || rend == null || !rend.enabled || !go.Shown) continue;
                var mesh = filter.sharedMesh;
                var t = go.transform;
                if (mesh.colors.Count > 0 || mesh.name.StartsWith("AbilityFx"))
                {
                    if (mesh.vertices.Count == 0) continue;
                    list.Add(new { fx = mesh.name, mesh = Write(mesh), texture = Texture(rend.sharedMaterial.texture) });
                    continue;
                }
                object id = mesh.name.StartsWith("#") ? mesh.name : (object)Known(mesh);
                var m = rend.sharedMaterial;
                var q = t.rotation;
                list.Add(new { mesh = id, p = Floats(t.position), q = new[] { q.x, q.y, q.z, q.w }, s = Floats(t.lossyScale), c = new[] { m.color.r, m.color.g, m.color.b }, texture = Texture(m.texture), m.glow });
            }
            return list;
        }

        int Known(Mesh m)
        {
            if (known.TryGetValue(m, out int id)) return id;
            known[m] = id = Meshes.Count;
            Meshes.Add(Write(m));
            return id;
        }

        int Texture(Texture2D t)
        {
            if (t == null) return -1;
            if (textures.TryGetValue(t, out int id)) return id;
            textures[t] = id = Textures.Count;
            if (t.file != null) Textures.Add(new { t.file });
            else
            {
                long at = bin.BaseStream.Position;
                foreach (var c in t.pixels) { Color32 b = c; bin.Write(b.r); bin.Write(b.g); bin.Write(b.b); bin.Write((byte)255); }
                Textures.Add(new { t.width, t.height, at });
            }
            return id;
        }

        object Write(Mesh m)
        {
            while (bin.BaseStream.Position % 4 != 0) bin.Write((byte)0);
            long at = bin.BaseStream.Position;
            foreach (var v in m.vertices) { bin.Write(v.x); bin.Write(v.y); bin.Write(v.z); }
            bool hasNormals = m.normals.Count == m.vertices.Count, hasColors = m.colors.Count == m.vertices.Count;
            if (hasNormals) foreach (var v in m.normals) { bin.Write(v.x); bin.Write(v.y); bin.Write(v.z); }
            foreach (var v in m.uvs) { bin.Write(v.x); bin.Write(v.y); }
            if (hasColors) foreach (var c in m.colors) { bin.Write(c.r); bin.Write(c.g); bin.Write(c.b); bin.Write(c.a); }
            foreach (int i in m.triangles) bin.Write(i);
            return new { at, vertices = m.vertices.Count, indices = m.triangles.Count, hasNormals, hasColors };
        }
    }
}

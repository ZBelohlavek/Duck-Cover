using System.Collections.Generic;
using DuckAndCover.Core;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>
    /// Draws what abilities do, from what the server sends (WP11); it decides nothing. The drawing is in Game/Abilities:
    /// <see cref="AbilityCasts"/> (the moment of use), <see cref="AbilityObjects"/> (what stays in the world) and
    /// <see cref="HeroStates"/> (what shows on a hero), all into one mesh through <see cref="FxCanvas"/>, with colours
    /// from Resources/AbilityFx/looks.json. This class feeds them events and state, places the small models they ask
    /// for, and draws Nocturne's flying claw (Grasping Claw's hook on its tether) and the slash of his Crimson Sweep.
    ///
    /// Walls get a collider on the players' layer, so this machine's player bumps into them while the
    /// map's rays (<see cref="PhysicsWorld"/>) skip them: the rules keep their own copy for shots.
    /// </summary>
    public class AbilityView : MonoBehaviour
    {
        sealed class Placed
        {
            public GameObject go;
            public TeamId team;
            /// <summary>A wall's collider, rescaled as it opens out. It is never drawn: AbilityObjects draws the wall.</summary>
            public Transform wall;
            public float drawnWidth;
            /// <summary>For an object with a look of its own; null for one drawn with plain blocks.</summary>
            public AbilityObjects.Shown shown;
        }

        /// <summary>A small model an effect asks for each frame it is needed; the ones nobody asked for go away.</summary>
        sealed class Prop
        {
            public GameObject go;
            public string piece;
            public bool wanted;
        }

        const float StruckSeconds = 0.18f;

        readonly FxCanvas fx = new FxCanvas(), over = new FxCanvas();
        readonly Dictionary<object, Prop> props = new Dictionary<object, Prop>();
        readonly List<object> goneProps = new List<object>();
        AbilityCasts casts;
        AbilityObjects things;
        HeroStates states;
        Mesh fxMesh, overMesh;

        readonly Dictionary<int, Placed> placed = new Dictionary<int, Placed>();
        readonly List<int> scratch = new List<int>();
        /// <summary>Whose gun was loaded with healing rounds last frame.</summary>
        readonly HashSet<int> healing = new HashSet<int>();
        SessionClient client;

        void Awake()
        {
            casts = new AbilityCasts(this, fx);
            things = new AbilityObjects(this, fx);
            states = new HeroStates(this, fx, over);
            var sheet = FxShapes.Build();
            fxMesh = Layer("AbilityFx", sheet);
            overMesh = Layer("AbilityFxThroughWalls", sheet);
        }

        /// <summary>A mesh drawn with one of the two ability shaders, under this object.</summary>
        Mesh Layer(string shaderName, Texture2D sheet)
        {
            var shader = Resources.Load<Shader>(AbilityLooks.Folder + shaderName);
            if (shader == null)
            {
                Debug.LogError("Duck and Cover: the shader " + shaderName + " is missing from Resources/" + AbilityLooks.Folder);
                return null;
            }
            var go = new GameObject(shaderName);
            go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = shaderName };
            mesh.MarkDynamic();
            var material = new Material(shader) { name = shaderName };
            material.SetTexture("_MainTex", sheet);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterial = material;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return mesh;
        }

        void OnDestroy() => Bind(null);

        void Bind(SessionClient next)
        {
            if (client == next) return;
            if (client != null) client.Events.Unsubscribe(OnEvent);
            client = next;
            foreach (var p in placed.Values) if (p.go != null) Destroy(p.go);
            placed.Clear();
            foreach (var h in hooks.Values) if (h.go != null) Destroy(h.go);
            hooks.Clear();
            slashes.Clear();
            foreach (var prop in props.Values) if (prop.go != null) Destroy(prop.go);
            props.Clear();
            casts.Clear();
            if (client != null) client.Events.Subscribe(OnEvent);
        }

        void Update()
        {
            var runner = SessionRunner.Instance;
            Bind(runner == null ? null : runner.Client);
            var snapshot = client == null ? null : client.Snapshot;
            var state = snapshot == null ? null : snapshot.abilities;
            if (state == null) return;
            DrawHooks(Time.deltaTime);
            DrawSlashes(Time.deltaTime);

            scratch.Clear();
            scratch.AddRange(placed.Keys);
            foreach (var o in state.objects)
            {
                scratch.Remove(o.id);
                if (!placed.TryGetValue(o.id, out var p))
                {
                    p = new Placed { team = o.team };
                    p.go = Build(o, p);
                    placed[o.id] = p;
                }
                Refresh(o, p);
            }
            foreach (int gone in scratch)
            {
                if (placed[gone].go != null) Destroy(placed[gone].go);
                placed.Remove(gone);
            }
        }

        // ---- Effects ----

        /// <summary>After every body and the camera have moved: fill the meshes again from what is going on now.</summary>
        void LateUpdate()
        {
            var cam = Camera.main;
            var snapshot = client == null ? null : client.Snapshot;
            if (cam == null || fxMesh == null || overMesh == null) return;
            float dt = Time.deltaTime;
            fx.Begin(cam.transform.position, cam.transform.rotation);
            over.Begin(cam.transform.position, cam.transform.rotation);
            foreach (var prop in props.Values) prop.wanted = false;
            if (snapshot != null && snapshot.abilities != null)
            {
                foreach (var p in placed.Values) if (p.shown != null) DrawPlaced(p, dt);
                states.Tick(dt);
                healing.Clear();
                foreach (var unit in snapshot.abilities.units)
                {
                    var weapons = snapshot.Weapons(unit.playerId);
                    bool heals = weapons != null && weapons.healRounds > 0;
                    if (heals) healing.Add(unit.playerId);
                    if (unit.playerId != client.PlayerId) states.Draw(unit, IsFriend(TeamOf(unit.playerId)), heals);
                }
                casts.Draw(dt);
                foreach (var h in hooks.Values) DrawTether(h);
                foreach (var slash in slashes) DrawSlash(slash);
                DrawHeldThrow(snapshot);
            }
            DropUnwantedProps();
            fx.Write(fxMesh);
            over.Write(overMesh);
        }

        void DrawPlaced(Placed p, float dt)
        {
            var s = p.shown;
            s.age += dt;
            s.left -= dt;
            s.struck = Mathf.Max(0f, s.struck - dt / StruckSeconds);
            for (int i = s.hits.Count - 1; i >= 0; i--)
            {
                s.hits[i] += new Vector3(0f, 0f, dt);
                if (s.hits[i].z >= AbilityObjects.HitSeconds) s.hits.RemoveAt(i);
            }
            s.position = p.go.transform.position;
            s.facing = p.go.transform.rotation;
            if (s.look.style == "wall")
            {
                int damage = AbilityObjects.SteelDamage(s.state);
                if (s.damage >= 0 && damage > s.damage) casts.Crack(s.position, s.facing, s.state.def.width, s.state.def.height);
                s.damage = damage;
            }
            if (s.state.followId >= 0) s.patch = GroundPatch.Flat(s.position, s.state.radius);
            things.Draw(s);
        }

        /// <summary>
        /// Show a model from Resources/EnvArt this frame. <paramref name="key"/> is whoever asks: the same one next
        /// frame moves the model instead of making another, and with another piece swaps it.
        /// </summary>
        public void ShowProp(object key, string piece, Vector3 position, Quaternion rotation, float scale) => ShowProp(key, piece, position, rotation, Vector3.one * scale);

        public GameObject ShowProp(object key, string piece, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            if (!props.TryGetValue(key, out var prop) || prop.piece != piece)
            {
                if (prop != null && prop.go != null) Destroy(prop.go);
                prop = new Prop { piece = piece, go = EnvArt.Place(transform, piece, position, rotation, Vector3.one) };
                props[key] = prop;
            }
            prop.wanted = true;
            if (prop.go == null) return null;
            prop.go.transform.SetPositionAndRotation(position, rotation);
            prop.go.transform.localScale = scale;
            return prop.go;
        }

        void DropUnwantedProps()
        {
            goneProps.Clear();
            foreach (var pair in props) if (!pair.Value.wanted) goneProps.Add(pair.Key);
            foreach (var key in goneProps)
            {
                if (props[key].go != null) Destroy(props[key].go);
                props.Remove(key);
            }
        }

        public bool IsLocal(int id) => client != null && id == client.PlayerId;

        /// <summary>A cloaked enemy: nothing but the shimmer may show where they are.</summary>
        public bool Unseen(int id)
        {
            var snapshot = client == null ? null : client.Snapshot;
            var unit = snapshot == null || snapshot.abilities == null ? null : snapshot.abilities.Unit(id);
            return unit != null && unit.stealthed && !IsFriend(TeamOf(id));
        }

        /// <summary>On this player's team. With no team yet it is team A's view, as the overhead bars have it.</summary>
        bool IsFriend(TeamId team) => team == (client.Team == TeamId.None ? TeamId.A : client.Team);

        TeamId TeamOf(int id)
        {
            if (UnitIds.IsUnit(id))
            {
                var unit = client.Snapshot == null ? null : client.Snapshot.Unit(id);
                return unit == null ? TeamId.None : unit.team;
            }
            var p = client.State == null ? null : client.State.Player(id);
            return p == null ? TeamId.None : p.team;
        }

        // ---- Placed objects ----

        static Color TeamColor(TeamId team) => PlaceholderBody.ColorFor(team);

        /// <summary>
        /// Objects that move or grow: a shield or drone follows the body it rides on as drawn on this
        /// machine (the local player's own body, or another's between state copies), and a wall that
        /// opens out is rescaled to its width now.
        /// </summary>
        void Refresh(ObjectState o, Placed p)
        {
            if (p.go == null || o.def == null) return;
            if (p.shown != null)
            {
                // Its own clock runs between state copies; follow the server's when they drift apart.
                p.shown.state = o;
                if (Mathf.Abs(p.shown.age - o.age) > 0.15f) p.shown.age = o.age;
                if (Mathf.Abs(p.shown.left - o.timeLeft) > 0.15f) p.shown.left = o.timeLeft;
            }
            var view = CombatView.Instance;
            if (o.followId >= 0 && view != null && view.DrawnFeet(o.followId, out Vector3 feet))
            {
                Vector3 facing = o.facing.ToVector3();
                if (client != null && o.followId == client.PlayerId && view.Local != null) facing = Quaternion.Euler(0f, view.Local.Yaw, 0f) * Vector3.forward;
                facing.y = 0f;
                if (facing.sqrMagnitude < 1e-6f) facing = Vector3.forward;
                facing = facing.normalized;
                p.go.transform.position = feet + facing * o.def.followAhead + Vector3.up * o.def.followRise;
                p.go.transform.rotation = Quaternion.LookRotation(facing);
            }
            float width = o.Width;
            if (p.wall != null && Mathf.Abs(width - p.drawnWidth) > 1e-3f)
            {
                p.drawnWidth = width;
                var ws = p.wall.localScale;
                p.wall.localScale = new Vector3(width, ws.y, ws.z);
            }
        }

        GameObject Build(ObjectState o, Placed p)
        {
            var root = new GameObject("Object " + o.id + " " + o.defId);
            root.transform.SetParent(transform, false);
            Color team = TeamColor(o.team);
            Vector3 at = o.position.ToVector3();
            var def = o.def ?? new ObjectDef();
            var look = AbilityLooks.Current.Object(o.defId);
            if (look.style != "")
            {
                bool mine = client != null && (o.followId >= 0 ? o.followId : -1) == client.PlayerId;
                p.shown = new AbilityObjects.Shown { state = o, look = look, friend = IsFriend(o.team), mine = mine, age = o.age, left = o.timeLeft };
            }

            if (def.width > 0f && def.height > 0f)
            {
                Vector3 facing = o.facing.ToVector3();
                facing.y = 0f;
                if (facing.sqrMagnitude < 1e-6f) facing = Vector3.forward;
                root.transform.position = at;
                root.transform.rotation = Quaternion.LookRotation(facing.normalized);
                float width = o.Width;
                var wall = Paint.Block(root.transform, "Wall", new Vector3(0f, def.height * 0.5f, 0f),
                    new Vector3(width, def.height, ObjectDef.SolidDepth), team, def.blocksMovement);
                wall.layer = PhysicsWorld.PlayerLayer;
                var solid = wall.GetComponent<Renderer>();
                if (solid != null) solid.enabled = p.shown == null || (look.style == "wall" && !EnvArt.Has(look.prop));
                p.wall = wall.transform;
                p.drawnWidth = width;
                return root;
            }

            if (p.shown != null)
            {
                root.transform.position = def.hitRadius > 0f ? at : GroundUnder(at);
                p.shown.patch = GroundPatch.Measure(root.transform.position, o.radius);
                return root;
            }

            if (def.hitRadius > 0f)
            {
                // A drone: a ball with a ring around it, at its spot (not on the floor).
                root.transform.position = at;
                float d = def.hitRadius * 2f;
                Paint.Shape(PrimitiveType.Sphere, root.transform, "Body", Vector3.zero, Vector3.one * d, Color.Lerp(team, Color.white, 0.3f), false);
                Paint.Block(root.transform, "Ring", Vector3.zero, new Vector3(d * 1.6f, d * 0.12f, d * 1.6f), Color.Lerp(team, Color.black, 0.4f), false);
                Paint.Block(root.transform, "Eye", new Vector3(0f, 0f, def.hitRadius * 0.9f), Vector3.one * d * 0.25f, Color.white, false);
                return root;
            }

            root.transform.position = GroundUnder(at);
            if (def.trigger == Triggers.Proximity)
            {
                Paint.Shape(PrimitiveType.Cylinder, root.transform, "Mine", new Vector3(0f, 0.05f, 0f), new Vector3(0.45f, 0.05f, 0.45f), team, false);
                Paint.Block(root.transform, "Light", new Vector3(0f, 0.12f, 0f), Vector3.one * 0.1f, Color.white, false);
            }
            else if (def.trigger == Triggers.Pulse && def.maxTargets == 1)
            {
                Paint.Block(root.transform, "Base", new Vector3(0f, 0.2f, 0f), new Vector3(0.5f, 0.4f, 0.5f), Color.Lerp(team, Color.black, 0.4f), false);
                Paint.Block(root.transform, "Head", new Vector3(0f, 0.55f, 0f), new Vector3(0.32f, 0.26f, 0.32f), team, false);
                Paint.Block(root.transform, "Barrel", new Vector3(0f, 0.57f, 0.25f), new Vector3(0.07f, 0.07f, 0.35f), Color.Lerp(team, Color.black, 0.6f), false);
            }
            else if (def.trigger == Triggers.Pulse)
            {
                float r = Mathf.Max(0.5f, o.radius);
                Paint.Shape(PrimitiveType.Cylinder, root.transform, "Field", new Vector3(0f, 0.02f, 0f), new Vector3(r * 2f, 0.01f, r * 2f), Color.Lerp(team, Color.white, 0.55f), false);
                Paint.Shape(PrimitiveType.Cylinder, root.transform, "Core", new Vector3(0f, 0.15f, 0f), new Vector3(0.3f, 0.15f, 0.3f), team, false);
            }
            else Paint.Block(root.transform, "Object", new Vector3(0f, 0.2f, 0f), Vector3.one * 0.4f, team, false);
            return root;
        }

        /// <summary>The map under a point (up to a few metres down), so things sit on the floor here even if the rules place them in the air.</summary>
        public static Vector3 GroundUnder(Vector3 at)
        {
            if (Physics.Raycast(at + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 6f, PhysicsWorld.GeometryMask, QueryTriggerInteraction.Ignore))
                return hit.point;
            return at;
        }

        public Vector3 Ground(Vector3 at) => GroundUnder(at);

        // ---- Hooks ----

        /// <summary>Seconds a claw takes to come home after a miss, and the longest it stays on someone it caught.</summary>
        const float HookReturnSeconds = 0.25f, HookHoldSeconds = 0.8f;
        /// <summary>How far behind the claw's palm its wrist is.</summary>
        const float WristMetres = 0.2f;
        static readonly Color ClawColor = new Color(0.62f, 0.05f, 0.09f);
        static readonly Color BloodColor = new Color(0.86f, 0.10f, 0.22f), BloodDark = new Color(0.36f, 0.02f, 0.06f), BloodShine = new Color(1f, 0.52f, 0.58f);

        sealed class Hook
        {
            public GameObject go;
            public Transform claw;
            public int ownerId, targetId = -1;
            public Vector3 at, direction;
            public float speed, metresLeft;
            public bool ended;
            /// <summary>After it ended: seconds until it is gone (coming home, or holding who it caught).</summary>
            public float left;
            /// <summary>Seconds since it closed on someone.</summary>
            public float held;
        }

        readonly Dictionary<int, Hook> hooks = new Dictionary<int, Hook>();
        readonly List<int> goneHooks = new List<int>();

        void ThrowHook(HookThrownEvent thrown)
        {
            var root = new GameObject("Hook " + thrown.hookId);
            root.transform.SetParent(transform, false);
            var claw = new GameObject("Claw").transform;
            claw.SetParent(root.transform, false);
            var open = EnvArt.Place(claw, "VampireClawOpen", Vector3.zero, Quaternion.identity, Vector3.one);
            if (open == null) Paint.Block(claw, "Palm", Vector3.zero, new Vector3(0.34f, 0.12f, 0.5f), ClawColor, false);
            var h = new Hook
            {
                go = root, claw = claw, ownerId = thrown.playerId, at = thrown.origin.ToVector3(),
                direction = thrown.direction.ToVector3(), speed = thrown.speed, metresLeft = thrown.range,
            };
            hooks[thrown.hookId] = h;
            Place(h);
        }

        void EndHook(HookEndedEvent ended)
        {
            if (!hooks.TryGetValue(ended.hookId, out var h)) return;
            h.ended = true;
            h.at = ended.point.ToVector3();
            h.targetId = ended.targetId;
            h.left = ended.targetId >= 0 ? HookHoldSeconds : HookReturnSeconds;
            // On whoever it caught, the claw comes apart into the strands that wind around them.
            if (ended.targetId >= 0) h.claw.gameObject.SetActive(false);
        }

        /// <summary>Fly the claws between the server's two events: out along the aim, then home, or on whoever they caught until the drag is done.</summary>
        void DrawHooks(float dt)
        {
            goneHooks.Clear();
            foreach (var pair in hooks)
            {
                var h = pair.Value;
                if (!h.ended)
                {
                    float step = Mathf.Min(h.speed * dt, h.metresLeft);
                    h.metresLeft -= step;
                    h.at += h.direction * step;
                }
                else
                {
                    if (h.targetId >= 0 && ChestOf(h.targetId, out Vector3 chest))
                    {
                        Vector3 back = HandOf(h) - chest;
                        h.at = chest + back.normalized * Mathf.Min(0.35f, back.magnitude);
                    }
                    else if (h.targetId >= 0) h.left = 0f; // they went down
                    else h.at = Vector3.Lerp(h.at, HandOf(h), Mathf.Clamp01(dt / Mathf.Max(0.01f, h.left)));
                    h.left -= dt;
                    h.held += dt;
                    if (h.left <= 0f) { goneHooks.Add(pair.Key); continue; }
                }
                Place(h);
            }
            foreach (int id in goneHooks)
            {
                if (hooks[id].go != null) Destroy(hooks[id].go);
                hooks.Remove(id);
            }
        }

        /// <summary>The claw where it is now, pointing away from the hand.</summary>
        void Place(Hook h)
        {
            Vector3 along = h.at - HandOf(h);
            h.claw.SetPositionAndRotation(h.at, Quaternion.LookRotation(along.magnitude > 0.05f ? along.normalized : h.direction));
        }

        /// <summary>
        /// The cord of blood from his hand to the claw's wrist. Once it has someone it splits near them into four strands, and
        /// each winds around the body.
        /// </summary>
        void DrawTether(Hook h)
        {
            Vector3 hand = HandOf(h);
            Vector3 along = h.at - hand;
            if (along.magnitude < 0.1f) return;
            Vector3 way = along.normalized, across = Vector3.Cross(Vector3.up, way).normalized;
            if (h.targetId < 0 || !ChestOf(h.targetId, out Vector3 chest))
            {
                Vector3 wrist = h.at - way * Mathf.Min(WristMetres, along.magnitude);
                Cord(hand, Vector3.Lerp(hand, wrist, 0.5f) + Vector3.up * (0.05f * along.magnitude * Mathf.Sin(Time.time * 21f)) * 0.3f, wrist, 0.075f, 1f);
                return;
            }
            float wound = 1f - Mathf.Clamp01(1f - h.held / 0.14f), alpha = Mathf.Clamp01(h.left / 0.12f);
            Vector3 fork = Vector3.Lerp(hand, chest, 0.55f);
            if (along.magnitude > 0.7f) Cord(hand, Vector3.Lerp(hand, fork, 0.5f) + Vector3.up * 0.04f, fork, 0.075f, alpha);
            float facing = Mathf.Atan2(-way.x, -way.z) / (2f * Mathf.PI);
            for (int i = 0; i < 4; i++)
            {
                float height = -0.42f + 0.28f * i + 0.02f * Mathf.Sin(Time.time * 9f + i), side = i % 2 == 0 ? 1f : -1f, radius = i == 3 ? 0.40f : 0.46f;
                Vector3 near = chest - way * radius + Vector3.up * height;
                if (along.magnitude > 0.7f) Cord(fork, Vector3.Lerp(fork, near, 0.5f) + Vector3.up * (0.22f * (i - 1.2f)) + across * (0.16f * side), near, 0.05f, alpha);
                // Around the body once and a bit, leaning, thick as an arm.
                float turns = 1.3f * wound * side;
                fx.Swirl(chest, radius, radius * 0.94f, height - 0.05f, height + 0.13f, facing, turns, 0.100f, BloodDark, alpha, 1f);
                fx.Swirl(chest, radius, radius * 0.94f, height - 0.05f, height + 0.13f, facing, turns, 0.076f, BloodColor, alpha, 1f);
                fx.Swirl(chest, radius, radius * 0.94f, height - 0.02f, height + 0.16f, facing, turns, 0.016f, BloodShine, alpha, 0.8f);
            }
        }

        void Cord(Vector3 a, Vector3 bend, Vector3 b, float halfWidth, float alpha)
        {
            fx.Curve(a, bend, b, halfWidth * 1.3f, BloodDark, alpha, alpha, 1f);
            fx.Curve(a, bend, b, halfWidth, BloodColor, alpha, alpha, 1f);
            Vector3 lit = fx.Up * (halfWidth * 0.35f);
            fx.Curve(a + lit, bend + lit, b + lit, halfWidth * 0.2f, BloodShine, alpha, alpha, 0.8f);
        }

        /// <summary>The thrower's left hand, held out along the throw.</summary>
        Vector3 HandOf(Hook h)
        {
            var view = CombatView.Instance;
            if (view == null || !view.DrawnFeet(h.ownerId, out Vector3 feet)) return h.at;
            Vector3 flat = new Vector3(h.direction.x, 0f, h.direction.z);
            flat = flat.sqrMagnitude < 1e-6f ? Vector3.forward : flat.normalized;
            Vector3 left = new Vector3(-flat.z, 0f, flat.x);
            return feet + Vector3.up * 1.3f + flat * 0.45f + left * 0.25f;
        }

        /// <summary>The chest of a player or unit as drawn here (units: as last sent). False when they are gone.</summary>
        public bool ChestOf(int id, out Vector3 chest)
        {
            chest = Vector3.zero;
            if (!UnitIds.IsUnit(id))
            {
                var view = CombatView.Instance;
                if (view == null || !view.DrawnFeet(id, out Vector3 feet)) return false;
                chest = feet + Vector3.up * 1.1f;
                return true;
            }
            var units = client == null || client.Snapshot == null ? null : client.Snapshot.units;
            if (units == null) return false;
            foreach (var u in units)
                if (u.id == id) { chest = u.position.ToVector3() + Vector3.up; return true; }
            return false;
        }

        // ---- Slashes ----

        const string CrimsonSweep = "vampire_sweep";
        /// <summary>
        /// The slash starts at his right and is this much later at his left, takes this long to reach its edge,
        /// and fades out there over this long. Its damage is dealt when he swings, so it has to be quick.
        /// </summary>
        const float SlashAcrossSeconds = 0.1f, SlashOutSeconds = 0.18f, SlashFadeSeconds = 0.26f;
        const float SlashStartMetres = 0.8f;
        const int SlashPieces = 40;
        static readonly Color SlashEdge = new Color(1f, 0.87f, 0.90f);

        sealed class Slash
        {
            public Vector3 from;
            public Quaternion facing;
            /// <summary>How far each step across the arc gets before the slash's edge or a wall.</summary>
            public float[] reach;
            public float halfArc, age;
        }

        readonly List<Slash> slashes = new List<Slash>();

        /// <summary>A crimson slash over the arc the sweep damages (its reach and width with talents applied).</summary>
        void ThrowSlash(AbilityUsedEvent used, TargetingDef t)
        {
            Vector3 flat = used.aimDirection.ToVector3();
            flat.y = 0f;
            flat = flat.sqrMagnitude < 1e-6f ? Vector3.forward : flat.normalized;
            var s = new Slash { from = used.aimOrigin.ToVector3(), facing = Quaternion.LookRotation(flat), halfArc = t.spreadDegrees * 0.5f, reach = new float[SlashPieces + 1] };
            for (int i = 0; i <= SlashPieces; i++)
            {
                Vector3 dir = s.facing * (SlashTurn(s, i) * Vector3.forward);
                s.reach[i] = Physics.Raycast(s.from, dir, out RaycastHit wall, t.range, PhysicsWorld.GeometryMask, QueryTriggerInteraction.Ignore) ? wall.distance : t.range;
            }
            slashes.Add(s);
        }

        /// <summary>The direction of a step across the arc: from his right (positive turn) to his left, the way his arm swings.</summary>
        static Quaternion SlashTurn(Slash s, int step) => Quaternion.Euler(0f, Mathf.Lerp(s.halfArc, -s.halfArc, step / (float)SlashPieces), 0f);

        void DrawSlashes(float dt)
        {
            for (int i = slashes.Count - 1; i >= 0; i--)
            {
                slashes[i].age += dt;
                if (slashes[i].age >= SlashAcrossSeconds + SlashOutSeconds + SlashFadeSeconds) slashes.RemoveAt(i);
            }
        }

        /// <summary>A point of the slash: chest high beside him, dropping to the knees at its edge, so it is seen from above and lies over whoever it hits.</summary>
        static Vector3 OnSlash(Slash s, int step, float metres) =>
            s.from + s.facing * (SlashTurn(s, step) * (Vector3.forward * metres)) + Vector3.down * Mathf.Lerp(0.45f, 1.15f, metres / 5f);

        /// <summary>One wide crescent: a thin pale cutting edge, and behind it a wash of blood over everything it has passed.</summary>
        void DrawSlash(Slash s)
        {
            float fade = 1f - Mathf.Clamp01((s.age - SlashAcrossSeconds - SlashOutSeconds) / SlashFadeSeconds);
            Vector3 lastEdge = Vector3.zero, lastBack = Vector3.zero, lastInner = Vector3.zero;
            float lastShape = 0f;
            for (int i = 0; i <= SlashPieces; i++)
            {
                float across = i / (float)SlashPieces, t = Mathf.Clamp01((s.age - SlashAcrossSeconds * across) / SlashOutSeconds);
                float at = Mathf.Lerp(Mathf.Min(SlashStartMetres, s.reach[i]), s.reach[i], t);
                float shape = t <= 0f ? 0f : Mathf.Sqrt(Mathf.Sin(Mathf.PI * Mathf.Clamp(across, 0.02f, 0.98f)));
                Vector3 edge = OnSlash(s, i, at), back = OnSlash(s, i, Mathf.Max(0.3f, at - 1.5f * shape)), inner = OnSlash(s, i, 0.3f);
                if (i > 0 && (shape > 0f || lastShape > 0f))
                {
                    float a = lastShape * fade, b = shape * fade;
                    Color32 washA = FxCanvas.Tint(BloodColor, 0.75f * a, 0.75f), washB = FxCanvas.Tint(BloodColor, 0.75f * b, 0.75f);
                    Color32 farA = FxCanvas.Tint(BloodColor, 0.26f * a, 0.6f), farB = FxCanvas.Tint(BloodColor, 0.26f * b, 0.6f), none = FxCanvas.Tint(BloodColor, 0f, 0f);
                    // d and a take the first colour, b and c the second.
                    fx.Quad(lastBack, lastEdge, edge, back, FxShape.Solid, a > b ? farA : farB, a > b ? washA : washB);
                    fx.Quad(lastInner, lastBack, back, inner, FxShape.Solid, none, a > b ? farA : farB);
                    // Streaks in the wash, where the blood runs thicker.
                    for (int k = 0; k < 4; k++)
                    {
                        float share = 0.14f + 0.21f * k + 0.05f * Mathf.Sin(across * 14f + k * 2f);
                        fx.Line(Vector3.Lerp(lastEdge, lastBack, share), Vector3.Lerp(edge, back, share), 0.05f, BloodDark, 0.6f * a, 0.6f * b, 1f);
                    }
                    fx.Line(lastEdge, edge, 0.16f, BloodColor, 0.9f * a, 0.9f * b, 0.6f);
                    fx.Line(lastEdge, edge, 0.055f * Mathf.Max(a, b), SlashEdge, a, b, 0.8f);
                }
                lastEdge = edge;
                lastBack = back;
                lastInner = inner;
                lastShape = shape;
            }
        }

        // ---- Events ----

        void OnEvent(GameEvent e)
        {
            switch (e)
            {
                case AbilityUsedEvent used:
                    Landed(used);
                    break;
                case HookThrownEvent thrown:
                    ThrowHook(thrown);
                    break;
                case HookEndedEvent ended:
                    if (ended.targetId >= 0 && hooks.TryGetValue(ended.hookId, out var hook)) casts.Grabbed(ended.targetId, hook.ownerId, ClawColor);
                    EndHook(ended);
                    break;
                case AbilityCastStartedEvent cast:
                    if (!IsLocal(cast.playerId)) casts.WindUp(cast.playerId, cast.aimDirection.ToVector3(), cast.castTime, AbilityLooks.Current.Ability(cast.abilityId).main);
                    break;
                case HealRoundBouncedEvent bounce:
                    casts.Ricochet(bounce.from.ToVector3(), bounce.to.ToVector3());
                    break;
                case StealthChangedEvent stealth:
                    // Going in, the cast itself draws the smoke; the player's own is in the HUD.
                    if (!stealth.stealthed && !IsLocal(stealth.playerId)) casts.Vanish(stealth.playerId, AbilityLooks.Current.Status("rigger_cloaked").main);
                    break;
                case ObjectDamagedEvent hit:
                    if (placed.TryGetValue(hit.objectId, out var struck) && struck.shown != null) struck.shown.struck = 1f;
                    break;
                case ShotFiredEvent shot:
                    for (int i = 0; i < shot.ends.Length; i++) StopOnObject(shot.origin.ToVector3(), shot.ends[i].ToVector3());
                    if (healing.Contains(shot.playerId) && shot.ends.Length > 0 && !Unseen(shot.playerId))
                    {
                        int hitId = shot.hitPlayers.Length > 0 ? shot.hitPlayers[0] : -1;
                        casts.HealShot(shot.playerId, shot.origin.ToVector3(), shot.ends[0].ToVector3(), hitId >= 0 && TeamOf(hitId) == TeamOf(shot.playerId));
                    }
                    break;
                case ProjectileExplodedEvent burst:
                    StopOnObject(burst.point.ToVector3(), burst.point.ToVector3());
                    break;
                case StatusEndedEvent ended:
                    if (ended.reason == "cleansed" && !Unseen(ended.targetId)) casts.Peeled(ended.targetId);
                    break;
                case StatusBlockedEvent blocked:
                    if (ChestOf(blocked.targetId, out Vector3 warded)) casts.Pop(warded, FxShape.Shield, AbilityLooks.Friend);
                    break;
                case KillRewardEvent reward:
                    casts.Reward(reward.playerId, reward.victimId, reward.notches, reward.abilityId == "skulk_jungle_stalker", AbilityLooks.Current.Ability(reward.abilityId).main);
                    break;
                case ObjectRemovedEvent removed:
                    if (placed.TryGetValue(removed.objectId, out var gone) && gone.go != null) Gone(gone, removed.reason, removed.byPlayerId);
                    break;
                case ObjectTriggeredEvent triggered:
                    // Mines only: fields pulse twice a second, and show it themselves.
                    var def = HeroData.Abilities.Object(triggered.defId);
                    if (def != null && def.trigger == Triggers.Proximity) casts.Pop(triggered.position.ToVector3(), FxShape.Glint, Color.white);
                    break;
            }
        }

        /// <summary>A shot that ended on a shield or a wall marks the spot. Whose shots stop there is the server's business: this only looks at where they did.</summary>
        void StopOnObject(Vector3 origin, Vector3 end)
        {
            const float Near = 0.12f;
            foreach (var p in placed.Values)
            {
                if (p.wall == null || p.shown == null || p.go == null) continue;
                var t = p.go.transform;
                Vector3 local = Quaternion.Inverse(t.rotation) * (end - t.position);
                var def = p.shown.state.def;
                if (Mathf.Abs(local.z) > ObjectDef.SolidDepth * 0.5f + Near || Mathf.Abs(local.x) > p.drawnWidth * 0.5f + Near || local.y < -Near || local.y > def.height + Near) continue;
                Vector3 back = (origin - end).sqrMagnitude < 1e-4f ? Vector3.up : (origin - end).normalized;
                if (p.shown.look.style == "wall") casts.SteelSpark(end, back);
                else p.shown.hits.Add(new Vector3(local.x, local.y, 0f));
                return;
            }
        }

        /// <summary>An object is over: steel goes back into the floor or, shot to pieces, falls apart; a broken shield splits, anything else that was destroyed pops.</summary>
        void Gone(Placed p, string reason, int byId)
        {
            Vector3 at = p.go.transform.position;
            string style = p.shown == null ? "" : p.shown.look.style;
            if (style == "wall")
            {
                var def = p.shown.state.def;
                Vector3 away = p.go.transform.rotation * Vector3.forward;
                if (reason == "destroyed")
                {
                    // The pieces fall on the far side from whoever broke it.
                    if (ChestOf(byId, out Vector3 breaker) && Vector3.Dot(at - breaker, away) < 0f) away = -away;
                    casts.Shatter(p.shown.look.prop + "Broken", at, p.go.transform.rotation, AbilityObjects.SteelSize(def), def.height, def.width, away);
                    return;
                }
                casts.Retract(p.shown.look.prop + AbilityObjects.SteelStage(p.shown.state), at, p.go.transform.rotation, AbilityObjects.SteelSize(def), def.height, def.width);
            }
            else if (reason != "destroyed") return;
            else if (style == "shield") casts.Split(at, p.go.transform.rotation, p.drawnWidth, p.shown.state.def.height, p.shown.friend ? AbilityLooks.Friend : AbilityLooks.Foe);
            else casts.Pop(at, FxShape.Broken, Color.white);
        }

        /// <summary>An ability was used: hand its effect the numbers it has now, upgrades included.</summary>
        void Landed(AbilityUsedEvent used)
        {
            var lib = HeroData.Abilities;
            var baseDef = lib.Ability(used.abilityId);
            if (baseDef == null || used.points == null) return;
            var snapshot = client.Snapshot;
            var unit = snapshot == null || snapshot.abilities == null ? null : snapshot.abilities.Unit(used.playerId);
            var resolved = AbilityParams.Resolve(baseDef, unit == null ? new List<AbilityParamChange>() : unit.changes, lib);
            var def = resolved.def;
            if (def.id == CrimsonSweep) ThrowSlash(used, def.targeting);

            var cast = new AbilityCasts.Cast
            {
                look = AbilityLooks.Current.Ability(def.id), def = def, casterId = used.playerId, friend = IsFriend(TeamOf(used.playerId)),
                aim = used.aimDirection.ToVector3(), targets = used.targets ?? new int[0], points = new Vector3[used.points.Length],
                radius = def.targeting.radius * (unit == null ? 1f : Mathf.Max(0f, unit.stats.Get(StatIds.AbilityRadius))),
            };
            for (int i = 0; i < used.points.Length; i++) cast.points[i] = used.points[i].ToVector3();
            cast.hand = ThrowingHand(used.aimOrigin.ToVector3(), cast.aim);
            foreach (var effect in def.effects)
            {
                if (effect.tag != "" && !resolved.enabled.Contains(effect.tag)) continue;
                cast.fuse = Mathf.Max(cast.fuse, effect.delay);
                if (effect.kind == EffectKinds.Push && effect.direction == PushDirections.Aim) cast.dash = effect.duration;
                if (effect.kind == EffectKinds.Push && effect.direction == PushDirections.Away && effect.delay <= 0f) cast.pushes = true;
                if (effect.kind == EffectKinds.Spawn && resolved.objects.TryGetValue(effect.objectId, out var spawned)) cast.wallWidth = spawned.width;
            }
            casts.Start(cast);
        }

        /// <summary>Thrown from the hand: below the eyes and to the right of them.</summary>
        static Vector3 ThrowingHand(Vector3 eye, Vector3 aim)
        {
            Vector3 right = Vector3.Cross(Vector3.up, aim).normalized;
            return eye + Vector3.down * 0.3f + right * 0.28f + aim * 0.4f;
        }

        // ---- The throw in this player's hand ----

        /// <summary>
        /// While this player holds a throw: where it will land, worked out as the server will. Nobody else is sent
        /// anything, so nobody else sees it.
        /// </summary>
        void DrawHeldThrow(MatchSnapshot snapshot)
        {
            var view = CombatView.Instance;
            var local = view == null ? null : view.Local;
            var rules = SessionRunner.Instance.ClientRules;
            if (local == null || rules == null || !local.HeldThrow(out int slot, out Vec3 origin, out Vec3 aim)) return;
            var unit = snapshot.abilities.Unit(client.PlayerId);
            var baseDef = unit == null || slot >= unit.slots.Count ? null : HeroData.Abilities.Ability(unit.slots[slot].abilityId);
            if (baseDef == null || !baseDef.holdToAim) return;

            var resolved = AbilityParams.Resolve(baseDef, unit.changes, HeroData.Abilities);
            float wider = Mathf.Max(0f, unit.stats.Get(StatIds.AbilityRadius)), after = 0f;
            foreach (var spawned in resolved.objects.Values) after = Mathf.Max(after, spawned.radius * wider);
            Vector3 spot = AimSpot.Find(resolved.def.targeting, rules, origin, aim, (Vec3 from, Vec3 way, float max, out HitInfo hit) => InTheWay(snapshot, rules, from, way, max, out hit)).ToVector3();
            casts.Aim(AbilityLooks.Current.Ability(baseDef.id), ThrowingHand(origin.ToVector3(), aim.ToVector3()), spot, resolved.def.targeting.radius * wider, after);
        }

        /// <summary>
        /// What stops this player's throw: the map, enemy barriers and drones, and anyone standing in the way. A cloaked
        /// enemy is left out, or the circle would give them away.
        /// </summary>
        bool InTheWay(MatchSnapshot snapshot, Ruleset rules, Vec3 from, Vec3 way, float max, out HitInfo hit)
        {
            bool any = PhysicsWorld.Cast(from, way, max, out hit);
            if (any) max = hit.distance;
            var mine = TeamOf(client.PlayerId);
            if (SolidObjects.Raycast(snapshot.abilities.objects, from, way, max, o => o.team == mine && mine != TeamId.None && !rules.friendlyFire, out var solid))
            {
                hit = solid;
                max = solid.distance;
                any = true;
            }
            foreach (var body in snapshot.motion)
            {
                if (IsLocal(body.playerId) || Unseen(body.playerId) || !CombatView.Instance.DrawnFeet(body.playerId, out Vector3 feet)) continue;
                any |= Closer(rules, new BodyPose(feet.ToVec3(), body.crouched), from, way, ref max, ref hit);
            }
            foreach (var body in snapshot.units)
            {
                var kind = rules.UnitKind(body.typeId);
                any |= Closer(rules, new BodyPose(body.position, false, true, kind == null ? 1f : kind.size), from, way, ref max, ref hit);
            }
            return any;
        }

        static bool Closer(Ruleset rules, BodyPose pose, Vec3 from, Vec3 way, ref float max, ref HitInfo hit)
        {
            if (!Hitboxes.Raycast(rules, pose, from, way, max, out float distance, out _)) return false;
            max = distance;
            hit = new HitInfo { kind = HitKind.Player, point = from + way * distance, distance = distance, playerId = -1, deviceId = -1, cell = SurfaceCell.None };
            return true;
        }
    }
}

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
            foreach (var s in slashes) if (s.go != null) Destroy(s.go);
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
                foreach (var unit in snapshot.abilities.units)
                {
                    if (unit.playerId == client.PlayerId) continue;
                    var weapons = snapshot.Weapons(unit.playerId);
                    states.Draw(unit, IsFriend(TeamOf(unit.playerId)), weapons != null && weapons.healRounds > 0);
                }
                casts.Draw(dt);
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
            s.position = p.go.transform.position;
            s.facing = p.go.transform.rotation;
            if (s.state.followId >= 0) s.patch = GroundPatch.Flat(s.position, s.state.radius);
            things.Draw(s);
        }

        /// <summary>
        /// Show a model from Resources/EnvArt this frame. <paramref name="key"/> is whoever asks: the same one next
        /// frame moves the model instead of making another.
        /// </summary>
        public void ShowProp(object key, string piece, Vector3 position, Quaternion rotation, float scale)
        {
            if (!props.TryGetValue(key, out var prop))
            {
                prop = new Prop { piece = piece, go = EnvArt.Place(transform, piece, position, rotation, Vector3.one) };
                props[key] = prop;
            }
            prop.wanted = true;
            if (prop.go == null) return;
            prop.go.transform.SetPositionAndRotation(position, rotation);
            prop.go.transform.localScale = Vector3.one * scale;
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
                if (solid != null) solid.enabled = p.shown == null;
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
        static readonly Color TetherColor = new Color(0.40f, 0.02f, 0.05f);

        sealed class Hook
        {
            public GameObject go, open, closed;
            public Transform claw, tether, strands;
            public int ownerId, targetId = -1;
            public Vector3 at, direction;
            public float speed, metresLeft;
            public bool ended;
            /// <summary>After it ended: seconds until it is gone (coming home, or holding who it caught).</summary>
            public float left;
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
            var closed = EnvArt.Place(claw, "VampireClawClosed", Vector3.zero, Quaternion.identity, Vector3.one);
            if (closed != null) closed.SetActive(false);
            if (open == null) Paint.Block(claw, "Palm", Vector3.zero, new Vector3(0.34f, 0.12f, 0.5f), ClawColor, false);
            var tether = Paint.Block(root.transform, "Tether", Vector3.zero, Vector3.one, TetherColor, false).transform;
            var h = new Hook
            {
                go = root, open = open, closed = closed, claw = claw, tether = tether, ownerId = thrown.playerId, at = thrown.origin.ToVector3(),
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
            if (ended.targetId < 0) return;
            if (h.closed != null)
            {
                if (h.open != null) h.open.SetActive(false);
                h.closed.SetActive(true);
            }
            h.strands = BuildStrands(h.go.transform);
        }

        /// <summary>Five tilted loops of blood round whoever is entangled, centred on the chest.</summary>
        static Transform BuildStrands(Transform parent)
        {
            const int Loops = 5, Pieces = 10;
            const float Radius = 0.42f;
            var strands = new GameObject("Strands").transform;
            strands.SetParent(parent, false);
            for (int i = 0; i < Loops; i++)
            {
                var loop = new GameObject("Loop" + i).transform;
                loop.SetParent(strands, false);
                loop.localPosition = new Vector3(0f, -0.6f + 0.25f * i, 0f);
                loop.localRotation = Quaternion.Euler(i % 2 == 0 ? 14f : -14f, 0f, i % 2 == 0 ? -8f : 10f);
                for (int k = 0; k < Pieces; k++)
                {
                    var turn = Quaternion.Euler(0f, 360f * k / Pieces, 0f);
                    var piece = Paint.Block(loop, "Piece", turn * (Vector3.forward * Radius), new Vector3(0.29f, 0.05f, 0.05f), k % 2 == 0 ? ClawColor : TetherColor, false);
                    piece.transform.localRotation = turn;
                }
            }
            return strands;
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
                        // The claw grips the near side of them, and the strands go round the body.
                        Vector3 back = HandOf(h) - chest;
                        h.at = chest + back.normalized * Mathf.Min(0.35f, back.magnitude);
                        if (h.strands != null) h.strands.position = chest;
                    }
                    else if (h.targetId >= 0) h.left = 0f; // they went down
                    else h.at = Vector3.Lerp(h.at, HandOf(h), Mathf.Clamp01(dt / Mathf.Max(0.01f, h.left)));
                    h.left -= dt;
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

        /// <summary>The claw where it is now, pointing away from the hand, with the tether stretched between them.</summary>
        void Place(Hook h)
        {
            Vector3 hand = HandOf(h);
            Vector3 along = h.at - hand;
            var turn = Quaternion.LookRotation(along.magnitude > 0.05f ? along.normalized : h.direction);
            h.claw.SetPositionAndRotation(h.at, turn);
            // The tether joins at the claw's wrist, behind the palm.
            float length = along.magnitude - WristMetres;
            h.tether.gameObject.SetActive(length > 0.05f);
            h.tether.SetPositionAndRotation(hand + along.normalized * (length * 0.5f), turn);
            h.tether.localScale = new Vector3(0.05f, 0.05f, Mathf.Max(0.05f, length));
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
        /// and thins out there over this long. Its damage is dealt when he swings, so it has to be quick.
        /// </summary>
        const float SlashAcrossSeconds = 0.1f, SlashOutSeconds = 0.18f, SlashFadeSeconds = 0.2f;
        const float SlashStartMetres = 0.8f;
        const int SlashPieces = 16;
        static readonly float[] ClawHeights = { -0.75f, -0.5f, -0.25f }; // from the eyes: three claws, chest high

        sealed class Slash
        {
            public GameObject go;
            public Transform[] pieces;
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
            var root = new GameObject("Slash " + used.playerId);
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(used.aimOrigin.ToVector3(), Quaternion.LookRotation(flat));
            var s = new Slash { go = root, halfArc = t.spreadDegrees * 0.5f, reach = new float[SlashPieces], pieces = new Transform[SlashPieces * ClawHeights.Length] };
            for (int i = 0; i < SlashPieces; i++)
            {
                Vector3 dir = root.transform.rotation * (SlashTurn(s, i) * Vector3.forward);
                s.reach[i] = Physics.Raycast(root.transform.position, dir, out RaycastHit wall, t.range, PhysicsWorld.GeometryMask, QueryTriggerInteraction.Ignore) ? wall.distance : t.range;
                for (int c = 0; c < ClawHeights.Length; c++)
                    s.pieces[i * ClawHeights.Length + c] = Paint.Block(root.transform, "Claw" + c, Vector3.zero, Vector3.one, c == 1 ? ClawColor : TetherColor, false).transform;
            }
            slashes.Add(s);
            PlaceSlash(s);
        }

        /// <summary>The direction of a step across the arc: from his right (positive turn) to his left, the way his arm swings.</summary>
        static Quaternion SlashTurn(Slash s, int step) => Quaternion.Euler(0f, Mathf.Lerp(s.halfArc, -s.halfArc, (step + 0.5f) / SlashPieces), 0f);

        void DrawSlashes(float dt)
        {
            for (int i = slashes.Count - 1; i >= 0; i--)
            {
                var s = slashes[i];
                s.age += dt;
                if (s.age < SlashAcrossSeconds + SlashOutSeconds + SlashFadeSeconds) { PlaceSlash(s); continue; }
                Destroy(s.go);
                slashes.RemoveAt(i);
            }
        }

        void PlaceSlash(Slash s)
        {
            for (int i = 0; i < SlashPieces; i++)
            {
                float t = s.age - SlashAcrossSeconds * i / (SlashPieces - 1);
                float at = Mathf.Lerp(Mathf.Min(SlashStartMetres, s.reach[i]), s.reach[i], Mathf.Clamp01(t / SlashOutSeconds));
                float thin = 1f - Mathf.Clamp01((t - SlashOutSeconds) / SlashFadeSeconds);
                float width = 2f * at * s.halfArc * Mathf.Deg2Rad / SlashPieces * 1.1f;
                var turn = SlashTurn(s, i);
                for (int c = 0; c < ClawHeights.Length; c++)
                {
                    var p = s.pieces[i * ClawHeights.Length + c];
                    p.gameObject.SetActive(t >= 0f && thin > 0f);
                    p.localPosition = turn * (Vector3.forward * at) + Vector3.up * ClawHeights[c];
                    p.localRotation = turn;
                    p.localScale = new Vector3(width, 0.09f * thin, 0.3f * thin);
                }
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
                case StatusBlockedEvent blocked:
                    if (ChestOf(blocked.targetId, out Vector3 warded)) casts.Pop(warded, FxShape.Shield, AbilityLooks.Friend);
                    break;
                case KillRewardEvent reward:
                    casts.Reward(reward.playerId, reward.notches, AbilityLooks.Current.Ability(reward.abilityId).main);
                    break;
                case ObjectRemovedEvent removed:
                    if (removed.reason == "destroyed" && placed.TryGetValue(removed.objectId, out var broken) && broken.go != null)
                        casts.Pop(broken.go.transform.position + Vector3.up * (broken.shown != null && broken.wall != null ? 1.3f : 0f), FxShape.Broken, Color.white);
                    break;
                case ObjectTriggeredEvent triggered:
                    // Mines only: fields pulse twice a second, and show it themselves.
                    var def = HeroData.Abilities.Object(triggered.defId);
                    if (def != null && def.trigger == Triggers.Proximity) casts.Pop(triggered.position.ToVector3(), FxShape.Glint, Color.white);
                    break;
            }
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

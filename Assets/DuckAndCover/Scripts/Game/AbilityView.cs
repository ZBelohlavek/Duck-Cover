using System.Collections.Generic;
using DuckAndCover.Core;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>
    /// Draws what abilities do, from what the server sends (WP11): the objects heroes place
    /// (barriers and gates as walls in the owner's team colour, fields as discs on the ground, mines,
    /// sentries, drones as balls; shields and drones that ride on a hero follow the body drawn here), a flash where an ability lands (a disc for areas, a beam for rays), wind-ups, and
    /// mines going off, and hooks (Nocturne's Grasping Claw) flying out on a tether and dragging in who they caught, and the slash of his Crimson Sweep. Placeholder art; it decides nothing.
    ///
    /// Walls get a collider on the players' layer, so this machine's player bumps into them while the
    /// map's rays (<see cref="PhysicsWorld"/>) skip them: the rules keep their own copy for shots.
    /// </summary>
    public class AbilityView : MonoBehaviour
    {
        const float FlashSeconds = 0.35f;

        sealed class Placed
        {
            public GameObject go;
            public TeamId team;
            /// <summary>A wall's panel and top edge, rescaled as it opens out.</summary>
            public Transform wall, frame;
            public float drawnWidth;
        }

        readonly Dictionary<int, Placed> placed = new Dictionary<int, Placed>();
        readonly List<int> scratch = new List<int>();
        SessionClient client;
        Transform flashes;

        void Awake()
        {
            flashes = new GameObject("AbilityFlashes").transform;
            flashes.SetParent(transform, false);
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
                if (p.frame != null)
                {
                    var fs = p.frame.localScale;
                    p.frame.localScale = new Vector3(width + 0.1f, fs.y, fs.z);
                }
            }
        }

        GameObject Build(ObjectState o, Placed p)
        {
            var root = new GameObject("Object " + o.id + " " + o.defId);
            root.transform.SetParent(transform, false);
            Color team = TeamColor(o.team);
            Vector3 at = o.position.ToVector3();
            var def = o.def ?? new ObjectDef();

            if (def.width > 0f && def.height > 0f)
            {
                Vector3 facing = o.facing.ToVector3();
                facing.y = 0f;
                if (facing.sqrMagnitude < 1e-6f) facing = Vector3.forward;
                root.transform.position = at;
                root.transform.rotation = Quaternion.LookRotation(facing.normalized);
                float width = o.Width;
                var wall = Paint.Block(root.transform, "Wall", new Vector3(0f, def.height * 0.5f, 0f),
                    new Vector3(width, def.height, ObjectDef.SolidDepth), Color.Lerp(team, Color.white, def.followOwner ? 0.5f : 0.25f), def.blocksMovement);
                wall.layer = PhysicsWorld.PlayerLayer;
                var frame = Paint.Block(root.transform, "Frame", new Vector3(0f, def.height, 0f), new Vector3(width + 0.1f, 0.12f, ObjectDef.SolidDepth + 0.1f), team, false);
                p.wall = wall.transform;
                p.frame = frame.transform;
                // Your own raised shield stands a metre in front of your eyes: draw only its top edge
                // so you can still see what you are blocking (a placeholder for a see-through shield).
                if (client != null && o.followId == client.PlayerId)
                {
                    var r = wall.GetComponent<Renderer>();
                    if (r != null) r.enabled = false;
                }
                p.drawnWidth = width;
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

            root.transform.position = Ground(at);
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
        static Vector3 Ground(Vector3 at)
        {
            if (Physics.Raycast(at + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 6f, PhysicsWorld.GeometryMask, QueryTriggerInteraction.Ignore))
                return hit.point;
            return at;
        }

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
        bool ChestOf(int id, out Vector3 chest)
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

        // ---- Flashes ----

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
                    EndHook(ended);
                    break;
                case AbilityCastStartedEvent cast:
                {
                    Vector3 at = cast.aimOrigin.ToVector3() + cast.aimDirection.ToVector3() * 0.8f;
                    var glow = Paint.Shape(PrimitiveType.Sphere, flashes, "WindUp", at, Vector3.one * 0.35f, Color.Lerp(TeamColorOf(cast.playerId), Color.white, 0.5f), false);
                    Destroy(glow, Mathf.Max(0.1f, cast.castTime));
                    break;
                }
                case HealRoundBouncedEvent bounce:
                {
                    // A healing round jumping between teammates: a short green streak.
                    Vector3 from = bounce.from.ToVector3(), to = bounce.to.ToVector3();
                    Vector3 along = to - from;
                    if (along.magnitude < 0.05f) break;
                    var streak = Paint.Block(flashes, "Ricochet", (from + to) * 0.5f, new Vector3(0.05f, 0.05f, along.magnitude), new Color(0.40f, 0.95f, 0.55f), false);
                    streak.transform.rotation = Quaternion.LookRotation(along);
                    Destroy(streak, FlashSeconds * 0.6f);
                    break;
                }
                case ObjectTriggeredEvent triggered:
                {
                    var blast = Paint.Shape(PrimitiveType.Sphere, flashes, "Triggered", triggered.position.ToVector3(), Vector3.one * 1.2f, Color.white, false);
                    Destroy(blast, 0.12f);
                    break;
                }
            }
        }

        Color TeamColorOf(int playerId)
        {
            var p = client == null || client.State == null ? null : client.State.Player(playerId);
            return TeamColor(p == null ? TeamId.A : p.team);
        }

        void Landed(AbilityUsedEvent used)
        {
            var lib = HeroData.Abilities;
            var baseDef = lib.Ability(used.abilityId);
            if (baseDef == null || used.points == null) return;
            var snapshot = client.Snapshot;
            var unit = snapshot == null || snapshot.abilities == null ? null : snapshot.abilities.Unit(used.playerId);
            var def = unit == null ? baseDef : AbilityParams.Resolve(baseDef, unit.changes, lib).def;
            Color color = Color.Lerp(TeamColorOf(used.playerId), Color.white, 0.35f);
            var t = def.targeting;

            if (def.id == CrimsonSweep) ThrowSlash(used, t);
            else if (t.shape == Shapes.Sphere)
            {
                float scale = unit == null ? 1f : Mathf.Max(0f, unit.stats.Get(StatIds.AbilityRadius));
                float r = Mathf.Max(0.3f, t.radius * scale);
                foreach (var p in used.points)
                {
                    var disc = Paint.Shape(PrimitiveType.Cylinder, flashes, "Area " + def.id, Ground(p.ToVector3()) + Vector3.up * 0.04f,
                        new Vector3(r * 2f, 0.01f, r * 2f), color, false);
                    Destroy(disc, FlashSeconds);
                }
            }
            else if (t.shape == Shapes.Ray)
            {
                Vector3 from = used.aimOrigin.ToVector3() + Vector3.down * 0.2f;
                foreach (var p in used.points)
                {
                    Vector3 to = p.ToVector3();
                    Vector3 along = to - from;
                    float length = along.magnitude;
                    if (length < 0.05f) continue;
                    var beam = Paint.Block(flashes, "Beam " + def.id, (from + to) * 0.5f, new Vector3(0.06f, 0.06f, length), color, false);
                    beam.transform.rotation = Quaternion.LookRotation(along);
                    Destroy(beam, FlashSeconds * 0.6f);
                }
            }
        }
    }
}

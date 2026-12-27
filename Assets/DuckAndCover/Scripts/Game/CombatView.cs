using System.Collections.Generic;
using DuckAndCover.Core;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>
    /// Draws the fight on this machine from what the server sends: a body for every other player
    /// (moved smoothly between state copies), tracers, projectiles and explosions. It also owns the
    /// <see cref="LocalPlayer"/>. Nothing here decides anything; it only shows state and events.
    /// </summary>
    public class CombatView : MonoBehaviour
    {
        public static CombatView Instance { get; private set; }

        sealed class Body
        {
            public PlaceholderBody view;
            public TeamId team;
            public Vector3 from, to;
            public float yawFrom, yawTo;
            public bool crouched;
            public bool hasPose;
        }

        /// <summary>A projectile the server is flying: a thrown bomb (a model) or a dart (a streak).</summary>
        sealed class Flying
        {
            public GameObject go;
            public WeaponLook look;
            public Vector3 position;
            public Vector3 velocity;
            public float gravity;
            /// <summary>From the real path to the hand that threw it; shrinks to nothing over the first moments.</summary>
            public Vector3 fromHand;
            public float age;

            public Vector3 Drawn => position + fromHand * Mathf.Clamp01(1f - age / JoinPathSeconds);
        }

        /// <summary>A spear bolt on its way to where the shot landed, then stuck there for a moment. Looks only.</summary>
        sealed class Bolt
        {
            public GameObject go;
            public WeaponLook look;
            public Vector3 from, to;
            public float age;
            public bool sticks;
        }

        sealed class Swing
        {
            public Vector3 center, forward;
            public float reach, halfArc, age, side;
            public WeaponLook look;
        }

        /// <summary>A swing's mark on someone, waiting for the axe to get there.</summary>
        struct Blow
        {
            public WeaponLook look;
            public int id;
            public Vector3 from;
            public float left;
        }

        const float JoinPathSeconds = 0.25f;
        const float SwingSeconds = 0.16f;
        const float SwingFadeSeconds = 0.12f;
        const float BombTurnsPerSecond = 1.2f;

        readonly Dictionary<int, Body> bodies = new Dictionary<int, Body>();
        readonly Dictionary<int, Flying> projectiles = new Dictionary<int, Flying>();
        readonly List<int> scratch = new List<int>();
        SessionClient client;
        LocalPlayer local;
        readonly List<Bolt> bolts = new List<Bolt>();
        readonly List<Swing> swings = new List<Swing>();
        readonly List<Blow> blows = new List<Blow>();
        Transform effects;
        WeaponFx fx;

        int fromTick, toTick;
        float arrivedAt, interval = 0.1f;

        /// <summary>The server tick the bodies on screen are drawn at (between the last two state copies).</summary>
        public int RenderTick => toTick <= 0 ? 0 : Mathf.RoundToInt(Mathf.Lerp(fromTick, toTick, Blend));

        float Blend => Mathf.Clamp01((Time.unscaledTime - arrivedAt) / Mathf.Max(0.01f, interval));

        public LocalPlayer Local => local;

        /// <summary>
        /// Where a player's feet are drawn right now: the local player's own body, or another player's
        /// body between state copies. False if they aren't shown.
        /// </summary>
        public bool DrawnFeet(int playerId, out Vector3 feet)
        {
            feet = Vector3.zero;
            if (client != null && playerId == client.PlayerId && local != null && local.Active)
            {
                feet = local.transform.position;
                return true;
            }
            if (!bodies.TryGetValue(playerId, out var b) || b.view == null || !b.view.gameObject.activeSelf) return false;
            feet = Vector3.Lerp(b.from, b.to, Blend);
            return true;
        }

        void Awake()
        {
            Instance = this;
            effects = new GameObject("Effects").transform;
            effects.SetParent(transform, false);
            fx = WeaponFx.Create(transform);
            local = LocalPlayer.Create(this);
            local.transform.SetParent(transform, false);
            gameObject.AddComponent<AbilityView>(); // what abilities do (WP11)
            gameObject.AddComponent<FlagView>(); // the Flag Rush flag (WP21)
            gameObject.AddComponent<UnitView>(); // minions, camp guards and Bastion bars (WP19)
        }

        void OnDestroy()
        {
            Bind(null);
            if (Instance == this) Instance = null;
        }

        void Bind(SessionClient next)
        {
            if (client == next) return;
            if (client != null)
            {
                client.Events.Unsubscribe(OnEvent);
                client.SnapshotReceived -= OnSnapshot;
            }
            client = next;
            foreach (var b in bodies.Values) if (b.view != null) Destroy(b.view.gameObject);
            bodies.Clear();
            foreach (var p in projectiles.Values) if (p.go != null) Destroy(p.go);
            projectiles.Clear();
            foreach (var bolt in bolts) if (bolt.go != null) Destroy(bolt.go);
            bolts.Clear();
            swings.Clear();
            blows.Clear();
            fx.Clear();
            fromTick = toTick = 0;
            if (client != null)
            {
                client.Events.Subscribe(OnEvent);
                client.SnapshotReceived += OnSnapshot;
            }
            if (local != null) local.Bind(client);
            if (client == null) ResetCamera();
        }

        static void ResetCamera()
        {
            var cam = Camera.main;
            if (cam != null) cam.transform.SetPositionAndRotation(MapScene.OverviewPosition, MapScene.OverviewRotation);
        }

        void Update()
        {
            var runner = SessionRunner.Instance;
            Bind(runner == null ? null : runner.Client);
            if (client == null || client.Snapshot == null || runner.ClientRules == null) return;

            var snapshot = client.Snapshot;
            var cam = Camera.main;
            float k = Blend;
            // Bars are green for this player's team and red for the other; with no team yet, team A's view.
            var meNow = snapshot.match.Player(client.PlayerId);
            TeamId myTeam = meNow == null || meNow.team == TeamId.None ? TeamId.A : meNow.team;
            foreach (var pair in bodies)
            {
                var b = pair.Value;
                var p = snapshot.match.Player(pair.Key);
                bool show = b.hasPose && p != null && p.alive && p.connected;
                var unit = snapshot.abilities == null ? null : snapshot.abilities.Unit(pair.Key);
                Vector3 feet = Vector3.Lerp(b.from, b.to, k);
                if (show && unit != null && unit.stealthed && Hidden(snapshot, p.team, feet, runner.ClientRules)) show = false;
                if (b.view.gameObject.activeSelf != show) b.view.gameObject.SetActive(show);
                if (!show) continue;
                b.view.Pose(feet, Mathf.LerpAngle(b.yawFrom, b.yawTo, k), b.crouched);
                var held = snapshot.Weapons(pair.Key);
                b.view.Weapon.Show(LookOf(held == null ? "" : held.CurrentId, pair.Key));
                var motion = snapshot.Motion(pair.Key);
                b.view.Weapon.Tick(held != null && held.Reloading, motion != null && motion.sprinting);
                float max = unit == null ? 1f : Mathf.Max(1f, unit.stats.Get(StatIds.MaxHealth));
                var progress = snapshot.progression == null ? null : snapshot.progression.Player(pair.Key);
                b.view.ShowBar(unit == null ? 1f : unit.health / max, myTeam == p.team, progress == null ? 1 : progress.level, cam);
            }

            // Out of the fight (waiting to respawn, or not deployed yet): watch from above.
            if (local != null && !local.Active) ResetCamera();
        }

        /// <summary>After every camera and body has moved: the weapon in hand, what is in flight, and the effects.</summary>
        void LateUpdate()
        {
            var cam = Camera.main;
            if (client == null || cam == null) return;
            float dt = Time.deltaTime;
            fx.Begin(cam);
            local.DrawWeapon(cam, fx);
            if (local.Aiming) DrawThrowPath(local.Aimed);
            foreach (var f in projectiles.Values) Fly(f, dt);
            for (int i = bolts.Count - 1; i >= 0; i--)
                if (!FlyBolt(bolts[i], dt)) bolts.RemoveAt(i);
            for (int i = swings.Count - 1; i >= 0; i--)
                if (!DrawSwing(swings[i], dt)) swings.RemoveAt(i);
            for (int i = blows.Count - 1; i >= 0; i--)
                if (Lands(i, dt)) blows.RemoveAt(i);
            fx.End();
        }

        void Fly(Flying f, float dt)
        {
            Vector3 v0 = f.velocity;
            f.velocity = v0 + Vector3.down * (f.gravity * dt);
            f.position += (v0 + f.velocity) * (0.5f * dt);
            f.age += dt;
            Vector3 at = f.Drawn;
            if (f.go != null)
            {
                f.go.transform.position = at;
                float yaw = Mathf.Atan2(f.velocity.x, f.velocity.z) * Mathf.Rad2Deg;
                f.go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(f.age * 360f * BombTurnsPerSecond, 0f, 0f);
                fx.Emit(f.look.trail, at, Vector3.up);
            }
            else
            {
                float length = Mathf.Min(f.look.beam.length, f.velocity.magnitude * f.age);
                fx.Streak(f.look.beam, at - f.velocity.normalized * length, at);
            }
        }

        static bool FlyBolt(Bolt bolt, float dt)
        {
            bolt.age += dt;
            Vector3 along = bolt.to - bolt.from;
            float flight = along.magnitude / bolt.look.beam.speed;
            bool done = bolt.age >= flight + (bolt.sticks ? bolt.look.modelLife : 0f);
            if (done) Destroy(bolt.go);
            else bolt.go.transform.position = Vector3.Lerp(bolt.from, bolt.to, bolt.age / Mathf.Max(0.001f, flight));
            return !done;
        }

        WeaponLook LookOf(string weaponId, int playerId)
        {
            var state = client == null || client.Snapshot == null ? null : client.Snapshot.Weapons(playerId);
            return WeaponLooks.Current.ForWeapon(weaponId, state != null && state.healRounds > 0);
        }

        /// <summary>The body holding a weapon, if it is on screen.</summary>
        HeldWeapon HeldBy(int playerId) =>
            bodies.TryGetValue(playerId, out var b) && b.view != null && b.view.gameObject.activeSelf && b.view.Weapon.Look != null ? b.view.Weapon : null;

        /// <summary>
        /// A cloaked player is drawn for their own team, and for an enemy only within the shimmer range of
        /// this machine's player (so a cloak can't stand on top of someone unseen).
        /// </summary>
        bool Hidden(MatchSnapshot snapshot, TeamId team, Vector3 feet, Ruleset rules)
        {
            var me = snapshot.match.Player(client.PlayerId);
            if (me == null || me.team == team) return false;
            if (local == null || !local.Active) return true;
            return (feet - local.transform.position).sqrMagnitude > rules.stealthShimmerRange * rules.stealthShimmerRange;
        }

        void OnSnapshot()
        {
            var snapshot = client.Snapshot;
            var runner = SessionRunner.Instance;
            if (snapshot == null || runner == null || runner.ClientRules == null) return;

            float now = Time.unscaledTime;
            if (toTick > 0 && snapshot.tick > toTick) interval = Mathf.Clamp(now - arrivedAt, 0.02f, 0.3f);
            fromTick = toTick > 0 ? toTick : snapshot.tick;
            toTick = snapshot.tick;
            arrivedAt = now;

            scratch.Clear();
            scratch.AddRange(bodies.Keys);
            foreach (var m in snapshot.motion)
            {
                if (m.playerId == client.PlayerId) continue;
                var p = snapshot.match.Player(m.playerId);
                if (p == null) continue;
                scratch.Remove(m.playerId);
                if (!bodies.TryGetValue(m.playerId, out var b) || b.team != p.team)
                {
                    if (b != null && b.view != null) Destroy(b.view.gameObject);
                    b = new Body { team = p.team };
                    b.view = PlaceholderBody.Create("Player " + m.playerId, p.team, runner.ClientRules, snapshot.IsDummy(m.playerId));
                    b.view.transform.SetParent(transform, false);
                    bodies[m.playerId] = b;
                }
                Vector3 at = m.position.ToVector3();
                // Carry on from where the body is drawn now; a jump too big to be a step is a teleport.
                bool snap = !b.hasPose || (at - b.to).sqrMagnitude > 36f;
                b.from = snap ? at : b.to;
                b.yawFrom = snap ? m.yaw : b.yawTo;
                b.to = at;
                b.yawTo = m.yaw;
                b.crouched = m.crouched;
                b.hasPose = true;
            }
            foreach (int gone in scratch)
            {
                if (bodies[gone].view != null) Destroy(bodies[gone].view.gameObject);
                bodies.Remove(gone);
            }
        }

        void OnEvent(GameEvent e)
        {
            switch (e)
            {
                case ShotFiredEvent shot:
                {
                    if (shot.playerId == client.PlayerId) break; // drawn already, the moment it was fired
                    var look = LookOf(shot.weaponId, shot.playerId);
                    Vector3 from = Fired(shot.playerId, shot.origin.ToVector3() + Vector3.down * 0.15f);
                    if (shot.ends.Length > 0) fx.Emit(look.flash, from, shot.ends[0].ToVector3() - from);
                    var runner = SessionRunner.Instance;
                    var weapon = runner == null || runner.Weapons == null ? null : runner.Weapons.Weapon(shot.weaponId);
                    for (int i = 0; i < shot.ends.Length; i++)
                    {
                        bool onBody = i < shot.hitPlayers.Length && shot.hitPlayers[i] >= 0;
                        // A shot that ended at the weapon's full range hit nothing.
                        bool landed = onBody || weapon == null || Vec3.Distance(shot.origin, shot.ends[i]) < weapon.range - 0.1f;
                        DrawShot(look, from, shot.ends[i].ToVector3(), landed, onBody);
                    }
                    break;
                }
                case MeleeSwungEvent swung:
                {
                    var look = LookOf(swung.weaponId, swung.playerId);
                    bool mine = swung.playerId == client.PlayerId;
                    float wait = WeaponView.ContactSeconds;
                    if (mine) wait = swung.hitIds.Length > 0 ? local.SwingStrikes() : 0f;
                    foreach (int id in swung.hitIds) blows.Add(new Blow { look = look, id = id, from = swung.origin.ToVector3(), left = wait });
                    if (mine) break; // the swing itself is in the player's own hands
                    Fired(swung.playerId, Vector3.zero);
                    StartSwing(look, swung);
                    break;
                }
                case ProjectileLaunchedEvent launched:
                    Launch(launched);
                    break;
                case ProjectileExplodedEvent boom:
                {
                    Vector3 back = Vector3.up;
                    if (projectiles.TryGetValue(boom.projectileId, out var f))
                    {
                        if (boom.splashRadius <= 0f) back = -f.velocity;
                        if (f.go != null) Destroy(f.go);
                        projectiles.Remove(boom.projectileId);
                    }
                    fx.Emit(LookOf(boom.weaponId, boom.ownerId).hit, boom.point.ToVector3(), back);
                    if (boom.directHit >= 0) fx.Emit(WeaponLooks.BodyHit, boom.point.ToVector3(), back);
                    break;
                }
            }
        }

        /// <summary>Another player's weapon goes off: play it on their body. Returns the end of the weapon, or a stand-in when they aren't drawn.</summary>
        Vector3 Fired(int playerId, Vector3 unseen)
        {
            var held = HeldBy(playerId);
            if (held == null) return unseen;
            held.Fire();
            return held.Muzzle;
        }

        void Launch(ProjectileLaunchedEvent launched)
        {
            var look = LookOf(launched.weaponId, launched.ownerId);
            var f = new Flying { look = look, position = launched.origin.ToVector3(), velocity = launched.velocity.ToVector3(), gravity = launched.gravity };
            if (launched.ownerId == client.PlayerId)
            {
                if (local.Active && !local.freeCamera) f.fromHand = local.Muzzle - f.position;
                local.DrawFlash(fx, look);
            }
            else
            {
                Vector3 hand = Fired(launched.ownerId, f.position);
                f.fromHand = hand - f.position;
                fx.Emit(look.flash, hand, f.velocity);
            }
            if (look.model != "dart") f.go = WeaponPart(look, "Projectile " + launched.projectileId, f.Drawn);
            projectiles[launched.projectileId] = f;
        }

        /// <summary>The flying part of a weapon's model (a bolt, a bomb) as an object of its own.</summary>
        GameObject WeaponPart(WeaponLook look, string name, Vector3 position)
        {
            var art = HeroWeaponArt.Get(look.art);
            if (art == null || !art.parts.TryGetValue(look.model, out var mesh)) return null;
            var go = new GameObject(name);
            go.transform.SetParent(effects, false);
            go.transform.position = position;
            // The mesh sits where the hand holds it: centre it, so it turns about itself.
            var model = new GameObject("Model");
            model.transform.SetParent(go.transform, false);
            model.transform.localPosition = -mesh.bounds.center;
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            model.AddComponent<MeshRenderer>().sharedMaterial = art.material;
            return go;
        }

        /// <summary>One ray of a shot: its tracer (or bolt), and the mark where it lands, if it does.</summary>
        void DrawShot(WeaponLook look, Vector3 from, Vector3 to, bool landed, bool onBody)
        {
            Vector3 back = from - to;
            // On a body the mark shows at once: it tells the shooter that the shot counted.
            fx.Shoot(look.beam, from, to, landed && !onBody ? look.hit : null);
            if (landed && onBody) fx.Emit(look.hit, to, back);
            if (onBody && !look.Heals) fx.Emit(WeaponLooks.BodyHit, to, back);
            if (string.IsNullOrEmpty(look.model) || back.sqrMagnitude < 0.01f) return;
            var go = WeaponPart(look, "Bolt", from);
            if (go == null) return;
            go.transform.rotation = Quaternion.LookRotation(to - from);
            bolts.Add(new Bolt { go = go, look = look, from = from, to = to, sticks = landed && !onBody });
        }

        void MeleeHit(WeaponLook look, int targetId, Vector3 swinger)
        {
            if (!DrawnFeet(targetId, out Vector3 feet))
            {
                var unit = client.Snapshot == null ? null : client.Snapshot.Unit(targetId);
                if (unit == null) return;
                feet = unit.position.ToVector3();
            }
            Vector3 chest = feet + Vector3.up * 1.1f;
            Vector3 back = swinger - chest;
            Vector3 at = chest + back.normalized * 0.35f;
            fx.Emit(look.hit, at, back);
            fx.Emit(WeaponLooks.BodyHit, at, back);
        }

        /// <summary>
        /// The local player's own shot, drawn the moment the trigger is pulled: each pellet goes to
        /// the first wall or the first body (as drawn right now) it would reach. The server's answer
        /// decides the damage. Healing rounds stop on teammates too.
        /// </summary>
        public void DrawOwnShot(WeaponDef def, Vec3 origin, Vec3 direction, bool healing)
        {
            var runner = SessionRunner.Instance;
            var rules = runner == null ? null : runner.ClientRules;
            if (rules == null) return;
            var look = WeaponLooks.Current.ForWeapon(def.id, healing);
            Vector3 muzzle = local.Muzzle;
            local.DrawFlash(fx, look);
            for (int i = 0; i < def.pellets; i++)
            {
                Vec3 d = SpreadPattern.Direction(direction, i, def.pellets, def.spreadDegrees);
                bool landed = PhysicsWorld.Cast(origin, d, def.range, out var wall);
                float reach = landed ? wall.distance : def.range;
                bool onBody = HitsBody(rules, origin, d, healing, ref reach);
                DrawShot(look, muzzle, (origin + d * reach).ToVector3(), landed || onBody, onBody);
            }
        }

        /// <summary>Whether the ray meets a body as it is drawn now, enemies only unless <paramref name="everyone"/>. Shortens <paramref name="reach"/> to it.</summary>
        bool HitsBody(Ruleset rules, Vec3 origin, Vec3 d, bool everyone, ref float reach)
        {
            bool found = false;
            float k = Blend;
            foreach (var pair in bodies)
            {
                var b = pair.Value;
                if (b.view == null || !b.view.gameObject.activeSelf) continue;
                if (!rules.friendlyFire && !everyone && b.team == client.Team) continue;
                var pose = new BodyPose(Vector3.Lerp(b.from, b.to, k).ToVec3(), b.crouched);
                if (Hitboxes.Raycast(rules, pose, origin, d, reach, out float hit, out _)) { reach = hit; found = true; }
            }
            if (UnitView.Instance != null && UnitView.Instance.Raycast(rules, client.Team, origin, d, reach, out float unitHit)) { reach = unitHit; found = true; }
            return found;
        }

        /// <summary>The arc of the throw the player is aiming, flown with the server's own steps so it ends where the bomb will land.</summary>
        void DrawThrowPath(WeaponDef def)
        {
            var runner = SessionRunner.Instance;
            var rules = runner == null ? null : runner.ClientRules;
            if (rules == null) return;
            Vec3 origin = local.Eye;
            Vec3 velocity = def.ThrowDirection(MoveMath.AimDirection(local.Yaw, local.Pitch)) * def.projectileSpeed;
            bool lands = ThrowArc.Trace(origin, velocity, def.projectileGravity, runner.Settings.TickSeconds, rules.projectileMaxSeconds,
                (Vec3 from, Vec3 d, float length, out HitInfo hit) => StopsThrow(rules, from, d, length, out hit), out var landing, out float seconds);
            Vector3 eye = origin.ToVector3();
            fx.ThrowPath(WeaponLooks.Current.ForWeapon(def.id).beam, eye, velocity.ToVector3(), def.projectileGravity, seconds,
                local.Muzzle - eye, JoinPathSeconds, lands, landing.point.ToVector3(), landing.normal.ToVector3());
        }

        bool StopsThrow(Ruleset rules, Vec3 from, Vec3 d, float length, out HitInfo hit)
        {
            float reach = length;
            bool found = PhysicsWorld.Cast(from, d, reach, out hit);
            if (found) reach = hit.distance;
            // Barriers and drones the other team has put down stop it too.
            var placed = client.Snapshot == null || client.Snapshot.abilities == null ? null : client.Snapshot.abilities.objects;
            if (SolidObjects.Raycast(placed, from, d, reach, o => o.team == client.Team && !rules.friendlyFire, out var solid))
            {
                hit = solid;
                reach = solid.distance;
                found = true;
            }
            if (!HitsBody(rules, from, d, false, ref reach)) return found;
            hit = new HitInfo { kind = HitKind.Player, point = from + d * reach, normal = Vec3.Up, distance = reach, playerId = -1, deviceId = -1, cell = SurfaceCell.None };
            return true;
        }

        bool Lands(int i, float dt)
        {
            var blow = blows[i];
            blow.left -= dt;
            blows[i] = blow;
            if (blow.left > 0f) return false;
            MeleeHit(blow.look, blow.id, blow.from);
            return true;
        }

        void StartSwing(WeaponLook look, MeleeSwungEvent swung)
        {
            Vector3 forward = swung.direction.ToVector3();
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f) return;
            swings.Add(new Swing
            {
                look = look, center = swung.origin.ToVector3() + Vector3.down * 0.35f, forward = forward.normalized, reach = Mathf.Max(0.5f, swung.reach),
                halfArc = Mathf.Min(swung.arcDegrees, 160f) * 0.5f, age = SwingSeconds * 0.5f - WeaponView.ContactSeconds, side = swings.Count % 2 == 0 ? 1f : -1f,
            });
        }

        /// <summary>Another player's swing: a band of light that follows the blade across the arc and fades behind it.</summary>
        bool DrawSwing(Swing swing, float dt)
        {
            swing.age += dt;
            if (swing.age > SwingSeconds + SwingFadeSeconds) return false;
            const int Slices = 14;
            for (int i = 0; i < Slices; i++)
            {
                float a = i / (float)Slices, b = (i + 1) / (float)Slices;
                float before = SwingGlow(swing, a), now = SwingGlow(swing, b);
                if (before <= 0f && now <= 0f) continue;
                fx.Ribbon(SwingPoint(swing, a, 0.6f), SwingPoint(swing, a, 1f), SwingPoint(swing, b, 0.6f), SwingPoint(swing, b, 1f), swing.look.sweepTint, before, now);
            }
            return true;
        }

        static float SwingGlow(Swing swing, float along)
        {
            float since = swing.age - along * SwingSeconds;
            return since < 0f ? 0f : swing.look.sweepAlpha * Mathf.Clamp01(1f - since / SwingFadeSeconds);
        }

        static Vector3 SwingPoint(Swing swing, float along, float out01)
        {
            float angle = Mathf.Lerp(-swing.halfArc, swing.halfArc, along) * swing.side;
            return swing.center + Quaternion.Euler(0f, angle, 0f) * swing.forward * (swing.reach * out01) + Vector3.down * (0.3f * along);
        }
    }
}

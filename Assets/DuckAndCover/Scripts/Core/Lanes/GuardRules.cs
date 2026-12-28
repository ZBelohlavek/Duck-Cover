using System;
using System.Collections.Generic;

namespace DuckAndCover.Core
{
    /// <summary>
    /// How the living guards of a neutral camp fight. A camp keeps one score of who has hurt it (a point
    /// for each point of health taken from any of its guards), and every guard goes for the hero at the
    /// top of it, whichever team they are on. Before anyone has hurt it, that is the hero nearest the pad.
    ///
    /// Attacks are shown before they land. A guard winds up (turning with its target), then lets go a shot
    /// that flies straight at where the target's chest is at that moment: it never turns, map geometry and
    /// raised shields stop it, and it can only hurt the hero it was meant for. A new top scorer changes the
    /// next attack, never one already started. Guards built to hit up close (Reedrunner, Mossback, Rootjaw)
    /// work the same way: their blow runs on along the ground as a wide, slower wave, so every guard
    /// reaches as far as its kind's attackRange.
    ///
    /// Rootjaw also slams its pit (<see cref="CampDef.pitRadius"/>): after a warning, every living hero of
    /// either team inside is hurt once, whoever it was fighting and whatever they stand behind.
    /// Guards don't leave their spots.
    /// </summary>
    public sealed class GuardRules
    {
        sealed class Fight
        {
            public readonly Dictionary<int, float> threat = new Dictionary<int, float>();
            public int leader = -1;
            public bool engaged;
            /// <summary>Seconds without anyone to fight.</summary>
            public float idle;
            /// <summary>Seconds until the next slam's warning starts, while engaged.</summary>
            public float nextSlam;
            /// <summary>Seconds after a slam in which the boss does nothing.</summary>
            public float recover;
        }

        sealed class Windup { public int target; public float left; }

        sealed class Shot
        {
            public int id, guard, target;
            public Vec3 at, dir;
            public float speed, left, halfWidth, damage;
        }

        readonly MatchRules match;
        readonly CombatServer combat;
        readonly WaveRules waves;
        readonly IGameEvents events;
        readonly LaneRuleset rules;
        readonly Dictionary<CampState, Fight> fights = new Dictionary<CampState, Fight>();
        readonly Dictionary<int, float> cooldown = new Dictionary<int, float>();
        readonly Dictionary<int, Windup> windups = new Dictionary<int, Windup>();
        readonly List<Shot> shots = new List<Shot>();
        int nextShotId = 1;

        MatchState M => match.State;
        UnitRules Units => combat.Units;

        public GuardRules(MatchRules match, CombatServer combat, WaveRules waves, IGameEvents events, LaneRuleset rules)
        {
            this.match = match;
            this.combat = combat;
            this.waves = waves;
            this.events = events;
            this.rules = rules;
        }

        /// <summary>The hero a camp's guards are after, or -1.</summary>
        public int Leader(CampState c) => fights.TryGetValue(c, out var f) ? f.leader : -1;

        /// <summary>How much a hero has hurt a camp in this fight.</summary>
        public float Threat(CampState c, int playerId) =>
            fights.TryGetValue(c, out var f) && f.threat.TryGetValue(playerId, out float t) ? t : 0f;

        /// <summary>A hero took <paramref name="amount"/> health off one of the camp's guards.</summary>
        public void OnGuardHurt(CampState c, int playerId, float amount)
        {
            if (amount <= 0f) return;
            var f = FightOf(c);
            f.threat.TryGetValue(playerId, out float had);
            f.threat[playerId] = had + amount;
        }

        /// <summary>Fresh guards (or none left): the camp forgets the last fight.</summary>
        public void Reset(CampState c)
        {
            foreach (int g in c.guardIds) { cooldown.Remove(g); windups.Remove(g); }
            fights.Remove(c);
            c.slamIn = c.slamSeconds = 0f;
        }

        /// <summary>One tick of a camp whose guards are up.</summary>
        public void Tick(CampState c, CampDef d, float dt)
        {
            var f = FightOf(c);
            Forget(f);
            f.leader = PickLeader(c, d, f);

            int boss = Slammer(c, d);
            bool anyone = f.leader >= 0 || (boss >= 0 && InPit(d).Count > 0);
            if (anyone)
            {
                f.idle = 0f;
                if (!f.engaged)
                {
                    f.engaged = true;
                    f.nextSlam = rules.slamFirstSeconds;
                    // Guards don't all strike on the same beat.
                    for (int i = 0; i < c.guardIds.Length; i++) cooldown[c.guardIds[i]] = i * rules.guardStaggerSeconds;
                }
            }
            else
            {
                f.idle += dt;
                if (f.idle >= rules.guardForgetSeconds && c.slamIn <= 0f)
                {
                    f.threat.Clear();
                    f.engaged = false;
                }
            }

            TickSlam(c, d, f, boss, anyone, dt);
            foreach (int g in c.guardIds) TickGuard(c, d, f, g, dt);
        }

        Fight FightOf(CampState c)
        {
            if (!fights.TryGetValue(c, out var f)) fights[c] = f = new Fight();
            return f;
        }

        // ---- Who they go for ----

        /// <summary>The dead and the disconnected lose their place.</summary>
        void Forget(Fight f)
        {
            foreach (int id in new List<int>(f.threat.Keys))
            {
                var p = M.Player(id);
                if (p == null || !p.connected || !M.IsAlive(id)) f.threat.Remove(id);
            }
        }

        /// <summary>
        /// The top scorer among heroes some guard could hit now. A tie keeps the one they are on, then goes to
        /// the nearest to the pad, then to the lower id.
        /// </summary>
        int PickLeader(CampState c, CampDef d, Fight f)
        {
            int best = -1;
            float bestThreat = 0f, bestDist = 0f;
            foreach (var p in M.players)
            {
                if (!CanFight(d, p.id)) continue;
                f.threat.TryGetValue(p.id, out float threat);
                float dist = LaneDef.Flat(waves.PlayerFeet(p.id) - d.pad).Magnitude;
                if (best >= 0)
                {
                    if (threat < bestThreat) continue;
                    if (threat == bestThreat && best == f.leader) continue;
                    if (threat == bestThreat && p.id != f.leader && (dist > bestDist || (dist == bestDist && p.id > best))) continue;
                }
                bool reached = false;
                foreach (int g in c.guardIds) if (Reaches(g, p.id)) { reached = true; break; }
                if (!reached) continue;
                best = p.id;
                bestThreat = threat;
                bestDist = dist;
            }
            return best;
        }

        /// <summary>A living, connected hero near the camp whom the guards can see (not cloaked).</summary>
        bool CanFight(CampDef d, int id)
        {
            var p = M.Player(id);
            if (p == null || p.team == TeamId.None || !p.connected || !M.IsAlive(id) || combat.Movement.Motion(id) == null) return false;
            if (combat.Damage.IsHidden(id)) return false;
            return LaneDef.Flat(waves.PlayerFeet(id) - d.pad).Magnitude <= rules.guardLeash;
        }

        /// <summary>In this guard's reach, chest to chest, with nothing in the way.</summary>
        bool Reaches(int guard, int id)
        {
            var u = Units.Unit(guard);
            if (u == null || !u.alive) return false;
            var def = Units.Library.Unit(u.typeId);
            if (def == null || def.attackDamage <= 0f) return false;
            return Vec3.Distance(waves.BodyChest(id), waves.BodyChest(guard)) <= def.attackRange && waves.CanHit(guard, id);
        }

        // ---- Windups ----

        void TickGuard(CampState c, CampDef d, Fight f, int g, float dt)
        {
            var u = Units.Unit(g);
            if (u == null || !u.alive)
            {
                windups.Remove(g);
                return;
            }
            float cd = cooldown.TryGetValue(g, out var had) ? Math.Max(0f, had - dt) : 0f;
            cooldown[g] = cd;
            var def = Units.Library.Unit(u.typeId);
            if (def == null || def.attackDamage <= 0f) return;
            var attack = rules.GuardAttack(u.typeId);

            if (windups.TryGetValue(g, out var w))
            {
                if (!CanFight(d, w.target) || !Reaches(g, w.target))
                {
                    windups.Remove(g);
                    cooldown[g] = rules.guardRetrySeconds;
                    Publish(new GuardWindupCancelledEvent { campId = c.id, unitId = g });
                    return;
                }
                Face(u, w.target);
                w.left -= dt;
                if (w.left > 1e-4f) return;
                windups.Remove(g);
                Release(c, u, def, attack, w.target);
                return;
            }

            if (cd > 1e-4f || f.leader < 0 || !Reaches(g, f.leader)) return;
            // The boss does one thing at a time: no blow that would still be coming when the slam's warning starts.
            if (Slammer(c, d) == g && (c.slamIn > 0f || f.recover > 0f || f.nextSlam <= attack.windupSeconds)) return;
            Face(u, f.leader);
            cooldown[g] = def.attackSeconds;
            windups[g] = new Windup { target = f.leader, left = attack.windupSeconds };
            Publish(new GuardWindupEvent { campId = c.id, unitId = g, typeId = u.typeId, targetId = f.leader, seconds = attack.windupSeconds });
        }

        void Face(UnitState u, int target)
        {
            var to = LaneDef.Flat(waves.PlayerFeet(target) - u.position);
            if (to.Magnitude > 1e-4f) u.yaw = WaveRules.Yaw(to);
        }

        // ---- Shots ----

        void Release(CampState c, UnitState u, UnitDef def, GuardAttackDef attack, int target)
        {
            Vec3 from = waves.BodyChest(u.id);
            Vec3 to = waves.BodyChest(target) - from;
            var s = new Shot
            {
                id = nextShotId++, guard = u.id, target = target, at = from,
                dir = to.Magnitude < 1e-4f ? Vec3.Forward : to.Normalized,
                speed = attack.shotSpeed, left = def.attackRange, halfWidth = attack.halfWidth, damage = def.attackDamage,
            };
            shots.Add(s);
            Publish(new GuardShotEvent
            {
                campId = c.id, shotId = s.id, unitId = u.id, typeId = u.typeId, from = from, direction = s.dir, speed = s.speed, range = s.left,
            });
        }

        /// <summary>Every shot in the air, from any camp. Call once a tick, before the camps.</summary>
        public void TickShots(float dt)
        {
            foreach (var s in shots.ToArray())
            {
                float step = Math.Min(s.speed * dt, s.left);
                float open = Units.ClearFlight(s.guard, s.at, s.dir, step);
                if (Touches(s, open, out float along))
                {
                    End(s, along, s.target);
                    combat.Damage.Damage(s.guard, s.target, s.damage, LaneRuleset.AttackId);
                    continue;
                }
                if (open < step - 1e-4f || s.left - step <= 1e-4f) { End(s, open, -1); continue; }
                s.at += s.dir * step;
                s.left -= step;
            }
        }

        void End(Shot s, float along, int hit)
        {
            shots.Remove(s);
            Publish(new GuardShotEndedEvent { shotId = s.id, at = s.at + s.dir * along, hitPlayerId = hit });
        }

        /// <summary>Does the shot brush its target within the next <paramref name="step"/> metres, with nothing between the two?</summary>
        bool Touches(Shot s, float step, out float along)
        {
            along = 0f;
            var m = combat.Movement.Motion(s.target);
            if (m == null || !M.IsAlive(s.target)) return false;
            Vec3 feet = m.position, flat = LaneDef.Flat(s.dir);
            Vec3 to = LaneDef.Flat(feet - s.at);
            float run = flat.Magnitude;
            along = run < 1e-4f ? 0f : Math.Max(0f, Math.Min(step, Vec3.Dot(to, flat) / (run * run)));
            Vec3 at = s.at + s.dir * along;
            if (LaneDef.Flat(feet - at).Magnitude > s.halfWidth + combat.Rules.torsoRadius) return false;
            float height = m.crouched ? combat.Rules.crouchHeight : combat.Rules.standHeight;
            if (at.y < feet.y - s.halfWidth || at.y > feet.y + height + s.halfWidth) return false;
            // A wide wave mustn't reach round a corner or a raised shield.
            Vec3 side = waves.BodyChest(s.target) - at;
            float len = side.Magnitude;
            return len < 1e-3f || Units.ClearFlight(s.guard, at, side / len, len) >= len - 1e-3f;
        }

        // ---- The slam ----

        /// <summary>The living guard that slams the pit, or -1 where the map marks no pit.</summary>
        int Slammer(CampState c, CampDef d)
        {
            if (d.pitRadius <= 0f) return -1;
            foreach (int g in c.guardIds)
            {
                var u = Units.Unit(g);
                if (u != null && u.alive && u.typeId == LaneRuleset.CampBoss) return g;
            }
            return -1;
        }

        /// <summary>
        /// The living heroes of both teams in a camp's pit, in id order. Being in the air doesn't help; being on
        /// a lower floor (the lane under Breakwater's shelf) does. Cloaked heroes count.
        /// </summary>
        public List<int> InPit(CampDef d)
        {
            var ids = new List<int>();
            if (d.pitRadius <= 0f) return ids;
            foreach (var p in M.players)
            {
                if (p.team == TeamId.None || !p.connected || !M.IsAlive(p.id)) continue;
                var m = combat.Movement.Motion(p.id);
                if (m == null || m.position.y < d.pad.y - rules.pitDepth) continue;
                if (LaneDef.Flat(m.position - d.pad).Magnitude <= d.pitRadius) ids.Add(p.id);
            }
            ids.Sort();
            return ids;
        }

        void TickSlam(CampState c, CampDef d, Fight f, int boss, bool anyone, float dt)
        {
            if (boss < 0 || !f.engaged)
            {
                c.slamIn = c.slamSeconds = 0f;
                return;
            }
            f.recover = Math.Max(0f, f.recover - dt);
            f.nextSlam -= dt;
            if (c.slamIn > 0f)
            {
                c.slamIn -= dt;
                if (c.slamIn > 1e-4f) return;
                c.slamIn = c.slamSeconds = 0f;
                f.recover = rules.slamRecoverSeconds;
                var hit = InPit(d);
                Publish(new CampSlammedEvent { campId = c.id, unitId = boss, center = d.pad, radius = d.pitRadius, heroes = hit.ToArray() });
                foreach (int id in hit) combat.Damage.Damage(boss, id, rules.slamDamage, LaneRuleset.SlamId);
                return;
            }
            if (f.nextSlam > 1e-4f || !anyone) return;
            f.nextSlam = Math.Max(f.nextSlam, 0f) + rules.slamEverySeconds;
            c.slamSeconds = c.slamIn = rules.SlamWarning(d.pitRadius, combat.Rules.sprintSpeed);
            Publish(new CampSlamWarningEvent { campId = c.id, unitId = boss, center = d.pad, radius = d.pitRadius, seconds = c.slamIn });
        }

        void Publish(GameEvent e)
        {
            e.tick = M.tick;
            events.Publish(e);
        }
    }
}

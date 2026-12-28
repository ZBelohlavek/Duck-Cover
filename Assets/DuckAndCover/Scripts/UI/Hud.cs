using System.Collections.Generic;
using DuckAndCover.Core;
using DuckAndCover.Game;
using UnityEngine;

namespace DuckAndCover.UI
{
    /// <summary>
    /// The fighting HUD. Each frame it reads the latest state, the local player and the events since the last one into
    /// a <see cref="HudModel"/>, and <see cref="HudView"/> draws that. It decides nothing. This file holds the player's
    /// own readouts; Hud.Match.cs the score header, each mode's line and the feed.
    /// </summary>
    public sealed partial class Hud : MonoBehaviour
    {
        static readonly string[] Keys = { Core.AbilityKeys.E, Core.AbilityKeys.F, Core.AbilityKeys.X };

        Canvas canvas;
        HudView view;
        readonly HudModel model = new HudModel();
        SessionClient client;
        float fightingSince = -1f;
        bool visorChecked;

        // What just happened to the player, by Time.time.
        float healedAt = -10f, hurtAt = -10f, healthBefore, lastHealth = -1f;
        int hurtBy = -1;
        string hit;
        float hitAt = -10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (NetSmoke.Arg("-duckSmoke") != null) return; // the network smoke test draws nothing
            var go = new GameObject("Hud");
            DontDestroyOnLoad(go);
            go.AddComponent<Hud>();
        }

        void Awake()
        {
            canvas = UIKit.Canvas("HudCanvas", transform, 10);
            view = new HudView(canvas.transform);
        }

        void OnDestroy() => Bind(null);

        void Bind(SessionClient next)
        {
            if (client == next) return;
            if (client != null) client.Events.Unsubscribe(OnEvent);
            client = next;
            feed.Clear();
            ForgetFight();
            if (client != null) client.Events.Subscribe(OnEvent);
        }

        /// <summary>Drop what belongs to one life: a new body starts with no old hits, healing or damage on show.</summary>
        void ForgetFight()
        {
            healedAt = hurtAt = hitAt = -10f;
            lastHealth = -1f;
            hurtBy = -1;
            hit = null;
        }

        void OnEvent(GameEvent e)
        {
            int me = client.PlayerId;
            switch (e)
            {
                case HealedEvent healed when healed.targetId == me && healed.amount > 0f:
                    healedAt = Time.time;
                    break;
                case DamagedEvent hurt when hurt.targetId == me:
                    if (hurt.attackerId >= 0 && hurt.attackerId != me) hurtBy = hurt.attackerId;
                    break;
            }
            AddToFeed(e);
        }

        void LateUpdate()
        {
            UIKit.KeepInFront(canvas);
            if (canvas.enabled == ScreenshotDirector.HideHud) canvas.enabled = !ScreenshotDirector.HideHud;
            var runner = SessionRunner.Instance;
            Bind(runner == null ? null : runner.Client);

            var snapshot = client == null ? null : client.Snapshot;
            var me = client == null ? null : client.Me;
            var local = LocalPlayer.Instance;
            bool fighting = snapshot != null && me != null && me.alive && local != null && local.Active;
            if (model.fighting && !fighting) ForgetFight();
            model.fighting = fighting;

            ReadFeed();
            ReadHeader(snapshot, me);
            model.message = CenterMessage(snapshot, me);
            if (fighting)
            {
                var unit = snapshot.abilities == null ? null : snapshot.abilities.Unit(me.id);
                ReadVitals(snapshot, me, unit, local, runner);
                ReadWeapon(snapshot, me, local, runner);
                ReadSlots(snapshot, me, unit, runner);
                ReadStatus(snapshot, me, unit);
                ReadReticle(snapshot, me, unit, local, runner);
                ReadChoice(snapshot, me, local, runner);
            }
            view.Show(model);
            if (fighting) CheckVisor();
        }

        /// <summary>
        /// Once a second into the first fight, log whether the visor's line work is being built (the
        /// capture's log shows it), and warn if a graphic holds shapes that Unity never asked to draw.
        /// </summary>
        void CheckVisor()
        {
            if (visorChecked) return;
            if (fightingSince < 0f) fightingSince = Time.unscaledTime;
            if (Time.unscaledTime - fightingSince < 1f) return;
            visorChecked = true;
            var g = view.Frame;
            var r = g.canvasRenderer;
            string line = "Duck and Cover: visor check, edge " + g.VertexCount + " corners, " + g.MeshBuilds + " mesh builds, active " +
                          g.isActiveAndEnabled + ", cull " + r.cull + ", materials " + r.materialCount + ", inherited alpha " + r.GetInheritedAlpha() + ".";
            if (g.VertexCount > 0 && g.MeshBuilds == 0) Debug.LogWarning(line);
            else Debug.Log(line);
        }

        // ---- The player ----

        void ReadVitals(MatchSnapshot snapshot, PlayerState me, HeroUnit unit, LocalPlayer local, SessionRunner runner)
        {
            var hero = HeroData.Catalog.Resolve(me.heroId);
            model.heroId = me.heroId;
            model.heroName = hero == null ? "" : hero.displayName.ToUpperInvariant();
            model.health = unit == null ? 0f : unit.health;
            model.maxHealth = unit == null ? 1f : Mathf.Max(1f, unit.stats.Get(StatIds.MaxHealth));

            model.stolen = unit == null ? 0f : Stolen(HeroData.Abilities, unit, out _);

            // Health that fell since the last look: show the cells it took and where it came from.
            if (lastHealth >= 0f && model.health < lastHealth - 0.5f)
            {
                healthBefore = lastHealth;
                hurtAt = Time.time;
                model.hurtFrom = DirectionOf(snapshot, hurtBy, local);
            }
            lastHealth = model.health;
            model.healthBefore = healthBefore;
            model.sinceHurt = Time.time - hurtAt;
            model.sinceHealed = Time.time - healedAt;

            var progression = runner.ClientRules.progression == null ? new ProgressionRuleset() : runner.ClientRules.progression;
            var prog = snapshot.progression == null ? null : snapshot.progression.Player(me.id);
            model.level = me.level;
            var need = progression.xpToReach;
            model.xp = model.xpNeeded = 0f;
            if (me.level < progression.maxLevel && need != null && me.level >= 1 && me.level < need.Length)
            {
                model.xpNeeded = need[me.level] - need[me.level - 1];
                model.xp = Mathf.Clamp((prog == null ? 0f : prog.xp) - need[me.level - 1], 0f, model.xpNeeded);
            }
        }

        /// <summary>Where someone is from where the player looks: degrees counter-clockwise from straight ahead, or NaN.</summary>
        static float DirectionOf(MatchSnapshot snapshot, int attackerId, LocalPlayer local)
        {
            if (attackerId < 0) return float.NaN;
            Vec3 at;
            var motion = snapshot.Motion(attackerId);
            if (motion != null) at = motion.position;
            else
            {
                var unit = snapshot.Unit(attackerId);
                if (unit == null) return float.NaN;
                at = unit.position;
            }
            Vector3 d = at.ToVector3() - local.transform.position;
            if (d.x * d.x + d.z * d.z < 0.01f) return float.NaN;
            var cam = Camera.main;
            Vector3 f = cam == null ? Vector3.forward : cam.transform.forward;
            return (Mathf.Atan2(f.x, f.z) - Mathf.Atan2(d.x, d.z)) * Mathf.Rad2Deg;
        }

        void ReadWeapon(MatchSnapshot snapshot, PlayerState me, LocalPlayer local, SessionRunner runner)
        {
            model.weapon = local.WeaponName.ToUpperInvariant();
            model.noAmmo = local.NoAmmo;
            model.ammo = local.Ammo;
            model.magazine = local.Magazine;
            model.healRounds = local.HealRounds;
            model.reloading = local.Reloading;
            var state = snapshot.Weapons(me.id);
            var def = state == null || runner.Weapons == null ? null : runner.Weapons.Weapon(state.CurrentId);
            model.gauge = def == null ? WeaponGauge.Dots : WeaponGauges.For(def.id, def.kind == WeaponKind.Melee, model.magazine);
            model.swing = local.ShotBeat;
            model.reloadLeft = state == null ? 0f : state.reloadLeft;
            model.reloadShare = def == null || def.reloadSeconds <= 0f ? 0f : 1f - Mathf.Clamp01(state.reloadLeft / def.reloadSeconds);
        }

        // ---- The ability slots ----

        /// <summary>The ability in each slot with the player's upgrades in it, or null.</summary>
        readonly AbilityDef[] slotDefs = new AbilityDef[3];

        void ReadSlots(MatchSnapshot snapshot, PlayerState me, HeroUnit unit, SessionRunner runner)
        {
            var lib = HeroData.Abilities;
            var rules = runner.ClientRules;
            bool basePassive = unit != null && !string.IsNullOrEmpty(unit.passiveId);
            bool blocked = unit != null && (unit.HasStatus(AbilityLibrary.SilenceStatus) || unit.HasStatus(AbilityLibrary.StunStatus));
            model.showsRoundKind = false;
            for (int i = 0; i < Keys.Length; i++)
            {
                model.slots[i] = default; // SlotState.Empty
                slotDefs[i] = null;
                if (unit == null) continue;
                // A hero with a base passive shows it in F's place.
                int at = Core.AbilityKeys.SlotFor(Keys[i], unit.slots.Count, basePassive);
                var slot = at >= 0 && at < unit.slots.Count ? unit.slots[at] : null;
                var baseDef = slot == null ? null : lib.Ability(slot.abilityId);
                if (baseDef == null)
                {
                    var passive = basePassive && Keys[i] == Core.AbilityKeys.F ? lib.Ability(unit.passiveId) : null;
                    if (passive != null) model.slots[i] = new SlotModel { state = SlotState.Passive, abilityId = passive.id, title = passive.displayName.ToUpperInvariant() };
                    continue;
                }
                var resolved = AbilityParams.Resolve(baseDef, unit.changes, lib, rules.minCooldownSeconds);
                var def = resolved.def;
                slotDefs[i] = def;
                model.slots[i] = ReadSlot(snapshot, me, unit, slot, def, Keys[i], blocked && !def.breaksControl, rules);
                var shield = def.held ? lib.HeldObject(def) : null;
                if (shield != null) model.slots[i].strengthMax = resolved.objects.TryGetValue(shield.id, out var changed) ? changed.health : shield.health;
                foreach (var effect in def.effects)
                    if (effect.kind == EffectKinds.HealRounds && resolved.IsOn(effect)) model.showsRoundKind = true;
            }
        }

        static SlotModel ReadSlot(MatchSnapshot snapshot, PlayerState me, HeroUnit unit, AbilitySlotState slot, AbilityDef def, string key, bool blocked, Ruleset rules)
        {
            var s = new SlotModel
            {
                key = key, abilityId = def.id, title = def.displayName.ToUpperInvariant(),
                charges = slot.charges, maxCharges = Mathf.Max(1, def.charges),
                strength = def.held ? Mathf.Clamp01(slot.raised ? ShieldShare(snapshot, slot) : slot.reserve) : 0f,
                notches = Mathf.Min(slot.notches, def.maxNotches), maxNotches = def.maxNotches,
                broken = def.held && !slot.raised && slot.charges <= 0,
            };

            float rate = Mathf.Max(0.01f, AbilityRunner.RechargeRate(unit.stats.Get(StatIds.CooldownRate), def.cooldown, rules.abilityCooldownFloor));
            float wait = slot.charges > 0 ? 0f : slot.rechargeLeft / rate;
            if (blocked) s.state = SlotState.Blocked;
            else if (def.held && slot.raised) s.state = SlotState.Held;
            else if (slot.casting) s.state = SlotState.Active;
            else if (slot.charges > 0) s.state = SlotState.Ready;
            else if (Running(snapshot, me.id, unit, slot, def, out float left, out float total) && left < wait)
            {
                // Its effect on the player ends before it is back, so its time shows first and the wait after it.
                s.state = SlotState.Active;
                s.left = left;
                s.total = total;
            }
            else
            {
                s.state = SlotState.Cooldown;
                s.left = Mathf.Max(0.1f, wait); // never 0.0 while it can't be used
                s.total = def.cooldown / rate;
            }
            return s;
        }

        /// <summary>
        /// The longest effect an ability still has running on the player who used it: a status it put on them (a cloak,
        /// a rage) or something of theirs that follows them (the repair drone).
        /// </summary>
        static bool Running(MatchSnapshot snapshot, int me, HeroUnit unit, AbilitySlotState slot, AbilityDef def, out float left, out float total)
        {
            left = slot.activeLeft;
            total = def.duration;
            foreach (var effect in def.effects)
            {
                if (effect.affects != Affects.Self || string.IsNullOrEmpty(effect.status)) continue;
                var status = unit.Status(effect.status);
                if (status == null || status.sourceId != me || status.timeLeft <= left) continue;
                left = status.timeLeft;
                total = status.duration;
            }
            foreach (var obj in snapshot.abilities.objects)
            {
                if (obj.ownerId != me || obj.abilityId != def.id || obj.def == null || !obj.def.followOwner || obj.def.lifetime <= 0f || obj.timeLeft <= left) continue;
                left = obj.timeLeft;
                total = obj.def.lifetime;
            }
            return left > 0.05f;
        }

        /// <summary>A raised held ability's object health as a share of full.</summary>
        static float ShieldShare(MatchSnapshot snapshot, AbilitySlotState slot)
        {
            var obj = snapshot.abilities == null ? null : snapshot.abilities.Object(slot.heldObjectId);
            return obj == null || obj.def == null || obj.def.health <= 0f ? slot.reserve : obj.health / obj.def.health;
        }

        // ---- The status line ----

        /// <summary>
        /// What the player needs to know about themselves or their target, most pressing first: blocked, seen by the
        /// enemy, their own mark on someone, hidden, the ambush window.
        /// </summary>
        void ReadStatus(MatchSnapshot snapshot, PlayerState me, HeroUnit unit)
        {
            var list = model.status;
            list.Clear();
            if (unit == null) return;
            var lib = HeroData.Abilities;
            var stun = unit.Status(AbilityLibrary.StunStatus);
            var silence = unit.Status(AbilityLibrary.SilenceStatus);
            if (stun != null) list.Add(new StatusModel { text = "STUNNED", left = stun.timeLeft, kind = StatusKind.Blocked });
            else if (silence != null) list.Add(new StatusModel { text = "SILENCED", left = silence.timeLeft, kind = StatusKind.Blocked });

            var seen = Reveal(lib, unit, -1);
            if (seen != null) list.Add(new StatusModel { text = "YOU ARE " + lib.Status(seen.statusId).displayName.ToUpperInvariant(), left = seen.timeLeft, kind = StatusKind.Danger });

            StatusInstance mine = null;
            foreach (var other in snapshot.abilities.units)
            {
                if (other.playerId == me.id || other.health <= 0f) continue;
                var mark = Reveal(lib, other, me.id);
                if (mark != null && (mine == null || mark.timeLeft > mine.timeLeft)) mine = mark;
            }
            if (mine != null) list.Add(new StatusModel { text = lib.Status(mine.statusId).displayName.ToUpperInvariant(), left = mine.timeLeft, kind = StatusKind.Target });

            if (unit.stealthed) list.Add(new StatusModel { text = "CLOAKED", kind = StatusKind.Plain });
            else if (unit.ambushLeft > 0f) list.Add(new StatusModel { text = "AMBUSH", left = unit.ambushLeft, kind = StatusKind.Warning });

            float stolen = Stolen(lib, unit, out float stolenLeft);
            if (stolen > 0f) list.Add(new StatusModel { text = "STOLEN +" + Mathf.RoundToInt(stolen), left = stolenLeft, kind = StatusKind.Plain });
        }

        /// <summary>Maximum health the player has taken from others for a while (a status of their own that adds it), and when the first of it goes back.</summary>
        static float Stolen(AbilityLibrary lib, HeroUnit unit, out float left)
        {
            float sum = 0f;
            left = 0f;
            foreach (var s in unit.statuses)
            {
                var def = lib.Status(s.statusId);
                if (def == null || def.negative || s.sourceId != unit.playerId) continue;
                foreach (var m in def.stats)
                {
                    if (m == null || m.stat != StatIds.MaxHealth || m.op != ModOp.Add || m.value <= 0f) continue;
                    sum += m.value * s.stacks * (def.scaleWithStrength ? s.strength : 1f);
                    if (left <= 0f || s.timeLeft < left) left = s.timeLeft;
                }
            }
            return sum;
        }

        /// <summary>A mark on someone that shows them through walls, from one player (or from anyone, with -1), or null.</summary>
        static StatusInstance Reveal(AbilityLibrary lib, HeroUnit unit, int sourceId)
        {
            foreach (var s in unit.statuses)
            {
                if (sourceId >= 0 && s.sourceId != sourceId) continue;
                var def = lib.Status(s.statusId);
                if (def != null && def.reveal && def.negative) return s;
            }
            return null;
        }

        // ---- The reticle ----

        /// <summary>How far away a melee hero's reticle still notices an enemy (metres): past the swing, so it can say "not yet".</summary>
        const float MeleeNotice = 25f;

        readonly AimProbe aim = new AimProbe();

        void ReadReticle(MatchSnapshot snapshot, PlayerState me, HeroUnit unit, LocalPlayer local, SessionRunner runner)
        {
            model.reticle = PickReticle(snapshot, me, unit, local, runner);
            model.aim = AimView.Fraction;

            // A kill stays up over the hits that follow it.
            if (local.LastHitAt > hitAt)
            {
                string now = local.LastHitEliminated ? ReticleStates.Kill : local.LastHitWasHead ? ReticleStates.HeadHit : ReticleStates.Hit;
                bool running = Time.time - hitAt < HudView.HitSeconds(hit);
                if (!running || Rank(now) >= Rank(hit))
                {
                    hit = now;
                    hitAt = local.LastHitAt;
                }
            }
            model.hit = hit;
            model.sinceHit = Time.time - hitAt;
        }

        /// <summary>
        /// The one reticle to draw, most pressing first: what the player's own state says about firing, then what would
        /// land from here, then the enemy under the aim. A state the hero has no drawing for is passed over.
        /// </summary>
        string PickReticle(MatchSnapshot snapshot, PlayerState me, HeroUnit unit, LocalPlayer local, SessionRunner runner)
        {
            var state = snapshot.Weapons(me.id);
            var weapon = state == null || runner.Weapons == null ? null : runner.Weapons.Weapon(state.CurrentId);
            if (unit == null || weapon == null) return ReticleStates.Normal;

            for (int i = 0; i < model.slots.Length; i++)
                if (model.slots[i].state == SlotState.Held && slotDefs[i].blocksWeapon && Drawn(ReticleStates.ShieldUp)) return ReticleStates.ShieldUp;

            // The weapon is down in a sprint: no word on targets until it can fire.
            bool looking = !local.Sprinting && aim.Look(snapshot, runner.ClientRules, me.id, me.team);
            float reach = weapon.Reach * Mathf.Max(0.1f, unit.stats.Get(StatIds.WeaponRange));
            bool melee = weapon.kind == WeaponKind.Melee;
            DrawnBody body = default;
            bool any = looking && aim.Ahead(melee ? Mathf.Max(MeleeNotice, reach) : reach, out body);
            var target = !any || body.playerId < 0 ? null : snapshot.abilities.Unit(body.playerId);

            if (local.HealRounds && Drawn(ReticleStates.HealingRounds))
            {
                bool hurt = target != null && !aim.IsEnemy(body) && target.health > 0f && target.health < target.stats.Get(StatIds.MaxHealth) - 0.5f;
                return hurt && Drawn(ReticleStates.WoundedAlly) ? ReticleStates.WoundedAlly : ReticleStates.HealingRounds;
            }
            if (unit.stealthed && Drawn(ReticleStates.Cloaked)) return ReticleStates.Cloaked;
            if (unit.ambushLeft > 0f && Drawn(ReticleStates.Ambush)) return ReticleStates.Ambush;
            if (!looking) return ReticleStates.Normal;

            if (melee && Drawn(ReticleStates.InReach) && aim.SwingReaches(reach, weapon.arcDegrees)) return ReticleStates.InReach;
            for (int i = 0; i < slotDefs.Length; i++)
            {
                var def = slotDefs[i];
                string cue = def == null ? null : ReticleStates.ForAbility(def.id);
                if (cue == null || !Drawn(cue)) continue;
                // A teammate to help only matters when the help is ready; an enemy's distance always does.
                if (def.targeting.affects != Affects.Enemies && model.slots[i].state != SlotState.Ready) continue;
                if (aim.AbilityReaches(def.targeting, def.targeting.radius * Mathf.Max(0f, unit.stats.Get(StatIds.AbilityRadius)))) return cue;
            }

            if (!any || !aim.IsEnemy(body)) return ReticleStates.Normal;
            return target != null && Drawn(ReticleStates.Marked) && Reveal(HeroData.Abilities, target, -1) != null ? ReticleStates.Marked : ReticleStates.OnEnemy;
        }

        bool Drawn(string state) => HudArt.HasReticle(model.heroId, state);

        static int Rank(string state) => state == ReticleStates.Kill ? 2 : state == ReticleStates.HeadHit ? 1 : 0;

        // ---- The upgrade on offer ----

        void ReadChoice(MatchSnapshot snapshot, PlayerState me, LocalPlayer local, SessionRunner runner)
        {
            int level = LocalPlayer.PendingLevel(snapshot, me.id, runner.ClientRules.progression);
            var hero = level > 0 ? HeroData.Catalog.Resolve(me.heroId) : null;
            var offer = hero == null ? null : hero.Level(level);
            model.choice = offer != null && offer.options != null && offer.options.Length >= 2 && !ScreenshotDirector.HideTraits;
            if (!model.choice) return;
            model.choiceLevel = level;
            model.choiceKind = "UPGRADE";
            for (int i = 0; i < 2; i++)
            {
                var u = hero.Upgrade(offer.options[i]);
                model.choiceNames[i] = u == null ? "?" : u.displayName;
                model.choiceTexts[i] = u == null ? "" : u.description;
                if (i == 0 && u != null) model.choiceKind = u.kind.ToUpperInvariant();
            }
            model.choiceHeld = local.ChoiceHeld;
            model.choiceProgress = local.ChoiceProgress;
        }
    }
}

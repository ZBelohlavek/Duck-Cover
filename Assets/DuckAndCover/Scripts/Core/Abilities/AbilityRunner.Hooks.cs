using System;
using System.Collections.Generic;

namespace DuckAndCover.Core
{
    // Hooks (Shapes.Hook): thrown along the aim, they fly tick by tick and land the ability on the first one they catch.
    public sealed partial class AbilityRunner
    {
        void ThrowHook(HeroUnit unit, int slotIndex, AbilityDef def)
        {
            var s = unit.slots[slotIndex];
            // It leaves his hand where he is now, wherever the wind-up took him; the aim is the one he gave.
            Vec3 origin = s.aimOrigin;
            if (TryGetPosition(unit.playerId, out var now)) origin += now - s.castFrom;
            var hook = new HookState
            {
                id = State.nextHookId++, ownerId = unit.playerId, team = Match.Player(unit.playerId).team,
                slot = slotIndex, abilityId = def.id, position = origin, direction = s.aimDirection, metresLeft = def.targeting.range,
            };
            State.hooks.Add(hook);
            Publish(new HookThrownEvent
            {
                hookId = hook.id, playerId = hook.ownerId, abilityId = hook.abilityId,
                origin = hook.position, direction = hook.direction, speed = def.targeting.speed, range = def.targeting.range,
            });
        }

        void TickHooks(float dt)
        {
            foreach (var hook in State.hooks.ToArray())
            {
                if (!State.hooks.Contains(hook)) continue; // its owner went down to an earlier one
                var unit = State.Unit(hook.ownerId);
                if (unit == null || hook.slot >= unit.slots.Count || unit.slots[hook.slot].abilityId != hook.abilityId) { EndHook(hook, "gone"); continue; }
                var ability = Resolved(unit, hook.abilityId);
                var t = ability.def.targeting;
                float step = Math.Min(hook.metresLeft, t.speed * dt);
                var area = Catch(hook, t, step, out bool stopped);
                hook.position = area.point;
                hook.metresLeft -= step;

                int target = area.targets.Length > 0 ? area.targets[0] : -1;
                if (target >= 0 || stopped)
                {
                    EndHook(hook, target >= 0 ? "caught" : "blocked", target);
                    RunEffects(unit, unit.slots[hook.slot], ability, new List<EffectArea> { area });
                }
                else if (hook.metresLeft <= Epsilon) EndHook(hook, "missed");
            }
        }

        /// <summary>
        /// The next stretch of a hook's flight: who or what it runs into first, and the point it gets to.
        /// The line itself catches any part of a body; its width catches a body it passes within the radius
        /// of (from the middle of it, head to feet), unless a wall or barrier stands between.
        /// </summary>
        EffectArea Catch(HookState hook, TargetingDef t, float step, out bool stopped)
        {
            var area = new EffectArea { point = hook.position + hook.direction * step };
            stopped = false;
            float reach = step;
            if (CastRay(hook.ownerId, hook.position, hook.direction, step, Match.tick, out var hit, id => !CanCatch(hook, t, id)) && hit.kind != HitKind.Nothing)
            {
                reach = hit.distance;
                area.point = hit.point;
                if (hit.kind == HitKind.Player && CanCatch(hook, t, hit.playerId)) area.targets = new[] { hit.playerId };
                else
                {
                    stopped = true;
                    if (hit.kind == HitKind.Device && CanHitObject(t.affects, hook.team, State.Object(hit.deviceId))) area.objects = new[] { hit.deviceId };
                }
            }

            float radius = t.radius * Math.Max(0f, Combat.Stat(hook.ownerId, StatIds.AbilityRadius));
            int samples = Math.Max(1, (int)Math.Ceiling(reach / Math.Max(0.05f, radius * 0.5f)));
            for (int i = 0; i <= samples; i++)
            {
                Vec3 at = hook.position + hook.direction * (reach * i / samples);
                int id = Brushed(hook, t, at, radius);
                if (id < 0) continue;
                stopped = false;
                return new EffectArea { point = at, targets = new[] { id } };
            }
            return area;
        }

        /// <summary>Who the hook catches at a point beside its line: the nearest it can see, ties to the lower id. -1 for nobody.</summary>
        int Brushed(HookState hook, TargetingDef t, Vec3 at, float radius)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            foreach (int id in world.PlayersInSphere(at, radius + Rules.standHeight * 0.5f, Match.tick))
            {
                if (!CanCatch(hook, t, id) || !TryGetPosition(id, out var feet)) continue;
                float d = Vec3.Distance(new Vec3(feet.x, at.y, feet.z), at);
                if (d > radius || at.y < feet.y || at.y > feet.y + Rules.standHeight) continue;
                if (world is ICasterQuery caster ? !caster.HasLineOfSightFor(hook.ownerId, at, id, Match.tick)
                    : world is ILineOfSightQuery los && !los.HasLineOfSight(at, id, Match.tick)) continue;
                if (best >= 0 && (d > bestDist || d == bestDist && id > best)) continue;
                best = id;
                bestDist = d;
            }
            return best;
        }

        bool CanCatch(HookState hook, TargetingDef t, int id) => Combat.IsAlive(id) && Matches(t.affects, hook.ownerId, hook.team, id);

        void EndHook(HookState hook, string reason, int targetId = -1)
        {
            if (!State.hooks.Remove(hook)) return;
            Publish(new HookEndedEvent { hookId = hook.id, playerId = hook.ownerId, abilityId = hook.abilityId, point = hook.position, targetId = targetId, reason = reason });
        }

        void DropHooksOf(int ownerId)
        {
            foreach (var hook in State.hooks.FindAll(h => h.ownerId == ownerId)) EndHook(hook, "ownerDown");
        }
    }
}

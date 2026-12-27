using System;

namespace DuckAndCover.Core
{
    /// <summary>
    /// Whether a swing or an ability would reach one body if it were used now, for drawing the reticle's cues on the
    /// player's own machine. It asks the same questions as the rules (WeaponRules' swing, AbilityRunner's targeting)
    /// but decides nothing: AimCueTests keeps the two in step. Line of sight is the caller's to check.
    /// </summary>
    public static class AimCues
    {
        /// <summary>A melee weapon's swing (<see cref="WeaponKind.Melee"/>): the chest within the reach and the arc, seen level.</summary>
        public static bool Sweeps(Ruleset rules, Vec3 eye, Vec3 aim, BodyPose body, float reach, float arcDegrees)
        {
            Vec3 chest = Hitboxes.Chest(rules, body);
            return Math.Abs(chest.y - eye.y) <= rules.meleeReachUp && InArc(eye, aim, chest, reach + rules.bodyRadius, arcDegrees);
        }

        /// <summary>
        /// An aimed ability. <paramref name="radius"/> is its radius with the caster's stats in it, and
        /// <paramref name="clear"/> how far the aim runs before something stops it (a wall, a barrier and, for an area
        /// that lands where the aim does, a body).
        /// </summary>
        public static bool Reaches(Ruleset rules, TargetingDef t, float radius, Vec3 eye, Vec3 aim, float clear, BodyPose body)
        {
            float reach = Math.Min(t.range, clear);
            if (t.shape == Shapes.Self) return false;
            if (t.shape == Shapes.Arc)
                return Math.Abs(body.position.y - eye.y) <= rules.standHeight + 0.5f && InArc(eye, aim, body.position, t.range + rules.bodyRadius, t.spreadDegrees);
            if (t.shape == Shapes.Sphere)
                return Vec3.Distance(Hitboxes.Chest(rules, body), t.origin == Origins.AimPoint ? eye + aim * reach : eye) <= radius;

            // Anything that flies along the aim: a hit on the body, or passing its middle within the radius.
            if (Hitboxes.Raycast(rules, body, eye, aim, reach, out _, out _)) return true;
            if (radius <= 0f) return false;
            int samples = Math.Max(1, (int)Math.Ceiling(reach / Math.Max(0.05f, radius * 0.5f)));
            for (int i = 0; i <= samples; i++)
            {
                Vec3 at = eye + aim * (reach * i / samples), feet = body.position;
                if (at.y < feet.y || at.y > feet.y + rules.standHeight) continue;
                if (Flat(at - feet).Magnitude <= radius) return true;
            }
            return false;
        }

        static Vec3 Flat(Vec3 v) => new Vec3(v.x, 0f, v.z);

        static bool InArc(Vec3 eye, Vec3 aim, Vec3 at, float reach, float arcDegrees)
        {
            Vec3 flat = Flat(at - eye), level = Flat(aim);
            float d = flat.Magnitude;
            if (d > reach) return false;
            if (d < 1e-3f || arcDegrees >= 360f) return true;
            level = level.Magnitude < 1e-4f ? Vec3.Forward : level.Normalized;
            double angle = Math.Acos(Math.Max(-1f, Math.Min(1f, Vec3.Dot(flat / d, level)))) * 180.0 / Math.PI;
            return angle <= arcDegrees * 0.5f;
        }
    }
}

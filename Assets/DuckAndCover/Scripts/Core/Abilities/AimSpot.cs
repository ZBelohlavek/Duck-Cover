using System;

namespace DuckAndCover.Core
{
    /// <summary>
    /// Where an aimed area (<see cref="Origins.AimPoint"/>) lands. The rules place it with this, and a player
    /// holding a throw sees the spot it works out, so the circle on screen is where the ability will go.
    /// </summary>
    public static class AimSpot
    {
        /// <summary>The nearest thing in the way from <paramref name="origin"/> along <paramref name="dir"/>, as the caster's shots see it.</summary>
        public delegate bool Ray(Vec3 origin, Vec3 dir, float max, out HitInfo hit);

        /// <summary>The first thing the aim meets within the range, or the end of the range in the air.</summary>
        public static Vec3 Find(TargetingDef t, Ruleset rules, Vec3 origin, Vec3 dir, Ray cast)
        {
            Vec3 spot = cast(origin, dir, t.range, out var land) && land.kind != HitKind.Nothing ? land.point : origin + dir * t.range;
            return t.ground ? Ground(rules, origin, spot, cast) : spot;
        }

        /// <summary>
        /// The floor below an aimed point: a little back toward the caster (off a wall it hit), then straight
        /// down, up to <see cref="Ruleset.groundProbeMetres"/>. Nothing below: the point as it is.
        /// </summary>
        static Vec3 Ground(Ruleset rules, Vec3 origin, Vec3 point, Ray cast)
        {
            Vec3 back = new Vec3(origin.x - point.x, 0f, origin.z - point.z);
            float len = back.Magnitude;
            if (len > 1e-4f) point += back / len * Math.Min(len, rules.groundProbeBack);
            Vec3 start = point + Vec3.Up * 0.05f;
            if (cast(start, -Vec3.Up, rules.groundProbeMetres, out var floor) && floor.kind != HitKind.Nothing && floor.kind != HitKind.Player)
                return floor.point;
            return point;
        }
    }
}

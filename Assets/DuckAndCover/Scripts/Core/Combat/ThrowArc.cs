using System;

namespace DuckAndCover.Core
{
    /// <summary>
    /// How a projectile flies. The server moves projectiles with it, and a player holding a throw sees the path
    /// it works out, so the arc on screen ends where the throw will land.
    /// </summary>
    public static class ThrowArc
    {
        /// <summary>Whether something is in the way from <paramref name="from"/> along <paramref name="dir"/> within <paramref name="length"/>.</summary>
        public delegate bool Ray(Vec3 from, Vec3 dir, float length, out HitInfo hit);

        /// <summary>One step of flight: returns the new position, and gravity pulls on the velocity.</summary>
        public static Vec3 Step(Vec3 position, ref Vec3 velocity, float gravity, float dt)
        {
            Vec3 before = velocity;
            velocity = before - Vec3.Up * (gravity * dt);
            return position + (before + velocity) * (0.5f * dt);
        }

        /// <summary>Where the projectile is after <paramref name="seconds"/> with nothing in the way.</summary>
        public static Vec3 At(Vec3 origin, Vec3 velocity, float gravity, float seconds) =>
            origin + velocity * seconds - Vec3.Up * (0.5f * gravity * seconds * seconds);

        /// <summary>
        /// Flies the projectile in the server's own steps until it meets something or runs out of time.
        /// Returns whether it met something; <paramref name="hit"/> is where, and <paramref name="seconds"/> when.
        /// </summary>
        public static bool Trace(Vec3 origin, Vec3 velocity, float gravity, float tickSeconds, float maxSeconds, Ray blocked, out HitInfo hit, out float seconds)
        {
            hit = HitInfo.Miss;
            seconds = 0f;
            float dt = Math.Max(0.005f, tickSeconds);
            Vec3 at = origin;
            while (seconds < maxSeconds)
            {
                Vec3 next = Step(at, ref velocity, gravity, dt);
                Vec3 step = next - at;
                float length = step.Magnitude;
                if (length > 1e-5f && blocked(at, step / length, length, out hit))
                {
                    seconds += dt * Vec3.Distance(at, hit.point) / length;
                    return true;
                }
                at = next;
                seconds += dt;
            }
            hit.point = at;
            return false;
        }
    }
}

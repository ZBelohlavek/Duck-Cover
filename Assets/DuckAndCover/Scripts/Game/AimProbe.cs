using System.Collections.Generic;
using DuckAndCover.Core;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>A body as it is drawn on this machine now: a player (their id), or a minion, creature or Bastion (-1).</summary>
    public struct DrawnBody
    {
        public int playerId;
        public TeamId team;
        public BodyPose pose;
    }

    /// <summary>
    /// What this player is aiming at, for drawing the reticle only. It knows the bodies drawn on this machine and
    /// nothing else: enemies who aren't drawn (cloaked, out of the fight), stand behind a wall or are off the screen
    /// don't count, so the reticle never gives away more than the picture does.
    /// </summary>
    public sealed class AimProbe
    {
        readonly List<DrawnBody> bodies = new List<DrawnBody>();
        MatchSnapshot snapshot;
        Ruleset rules;
        TeamId myTeam;
        Camera cam;
        Vec3 eye, aim;

        /// <summary>Take this frame's bodies and aim. False when there is nothing to aim with.</summary>
        public bool Look(MatchSnapshot now, Ruleset ruleset, int myId, TeamId team)
        {
            bodies.Clear();
            snapshot = now;
            rules = ruleset;
            myTeam = team;
            cam = Camera.main;
            var view = CombatView.Instance;
            if (view == null || cam == null || snapshot == null || rules == null) return false;
            eye = cam.transform.position.ToVec3();
            aim = cam.transform.forward.ToVec3();
            foreach (var motion in snapshot.motion)
            {
                if (motion.playerId == myId || !view.DrawnFeet(motion.playerId, out var feet)) continue;
                var player = snapshot.match.Player(motion.playerId);
                if (player != null) bodies.Add(new DrawnBody { playerId = motion.playerId, team = player.team, pose = new BodyPose(feet.ToVec3(), motion.crouched) });
            }
            if (UnitView.Instance != null) UnitView.Instance.AddDrawn(bodies);
            return true;
        }

        /// <summary>The first body under the reticle within some metres, with nothing in between. A body in front hides whoever stands behind it.</summary>
        public bool Ahead(float reach, out DrawnBody body)
        {
            body = default;
            reach = Clear(reach);
            bool any = false;
            foreach (var b in bodies)
            {
                if (!Hitboxes.Raycast(rules, b.pose, eye, aim, reach, out float hit, out _) || hit > reach) continue;
                reach = hit;
                body = b;
                any = true;
            }
            return any;
        }

        public bool IsEnemy(DrawnBody b) => b.team != myTeam;

        /// <summary>Whether a melee swing now would reach an enemy in view.</summary>
        public bool SwingReaches(float reach, float arcDegrees)
        {
            foreach (var b in bodies)
                if (IsEnemy(b) && AimCues.Sweeps(rules, eye, aim, b.pose, reach, arcDegrees) && InView(b)) return true;
            return false;
        }

        /// <summary>Whether an ability used now would reach someone in view: an enemy, or a teammate when it is meant for them.</summary>
        public bool AbilityReaches(TargetingDef t, float radius)
        {
            bool allies = t.affects == Affects.Allies || t.affects == Affects.AlliesAndSelf;
            float clear = Clear(t.range);
            // An area opens on the first body in the way; something thrown passes the ones it isn't meant for.
            if (t.shape == Shapes.Sphere)
                foreach (var b in bodies)
                    if (Hitboxes.Raycast(rules, b.pose, eye, aim, clear, out float hit, out _) && hit < clear) clear = hit;
            foreach (var b in bodies)
                if (IsEnemy(b) != allies && AimCues.Reaches(rules, t, radius, eye, aim, clear, b.pose) && InView(b)) return true;
            return false;
        }

        /// <summary>How far the aim runs before the map or an enemy barrier stops it.</summary>
        float Clear(float reach) => Blocked(aim, reach, out float distance) ? distance : reach;

        bool Blocked(Vec3 direction, float reach, out float distance)
        {
            distance = reach;
            if (PhysicsWorld.Cast(eye, direction, reach, out var wall)) distance = wall.distance;
            var objects = snapshot.abilities == null ? null : snapshot.abilities.objects;
            if (SolidObjects.Raycast(objects, eye, direction, distance, o => o.team == myTeam && !rules.friendlyFire, out var barrier, true)) distance = barrier.distance;
            return distance < reach;
        }

        /// <summary>On the screen with a clear line to their chest.</summary>
        bool InView(DrawnBody b)
        {
            Vec3 chest = Hitboxes.Chest(rules, b.pose), to = chest - eye;
            float d = to.Magnitude;
            if (d < 0.05f) return true;
            Vector3 at = cam.WorldToViewportPoint(chest.ToVector3());
            if (at.z <= 0f || at.x < 0f || at.x > 1f || at.y < 0f || at.y > 1f) return false;
            return !Blocked(to / d, d - 0.01f, out _);
        }
    }
}

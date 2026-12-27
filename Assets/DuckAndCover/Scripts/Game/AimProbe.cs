using DuckAndCover.Core;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>
    /// What this player's reticle rests on, for drawing the reticle only: the first body along the aim as it is drawn
    /// on this machine, with nothing of the map in between. Enemies who aren't drawn (cloaked, out of the fight)
    /// don't count, so the reticle never gives away more than the picture does.
    /// </summary>
    public static class AimProbe
    {
        /// <summary>
        /// Whether an enemy (a player, minion or camp creature) is under the reticle within <paramref name="reach"/>
        /// metres. <paramref name="playerId"/> is the enemy player, or -1 for a minion or creature.
        /// </summary>
        public static bool EnemyAhead(MatchSnapshot snapshot, Ruleset rules, int myId, TeamId myTeam, float reach, out int playerId)
        {
            playerId = -1;
            var view = CombatView.Instance;
            var cam = Camera.main;
            if (view == null || cam == null || snapshot == null || rules == null || reach <= 0f) return false;
            Vec3 origin = cam.transform.position.ToVec3(), direction = cam.transform.forward.ToVec3();
            if (PhysicsWorld.Cast(origin, direction, reach, out var wall)) reach = wall.distance;
            bool enemy = false;
            foreach (var motion in snapshot.motion)
            {
                if (motion.playerId == myId || !view.DrawnFeet(motion.playerId, out var feet)) continue;
                var player = snapshot.match.Player(motion.playerId);
                if (player == null) continue;
                var pose = new BodyPose(feet.ToVec3(), motion.crouched);
                if (!Hitboxes.Raycast(rules, pose, origin, direction, reach, out float hit, out _) || hit > reach) continue;
                // A teammate in front hides whoever stands behind them.
                reach = hit;
                enemy = player.team != myTeam;
                playerId = enemy ? motion.playerId : -1;
            }
            if (UnitView.Instance != null && UnitView.Instance.Raycast(rules, myTeam, origin, direction, reach, out _))
            {
                enemy = true;
                playerId = -1;
            }
            return enemy;
        }
    }
}

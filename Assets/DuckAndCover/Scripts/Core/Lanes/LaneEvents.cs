namespace DuckAndCover.Core
{
    // Rule events of the Lanes module (WP15). Minion shots and guard hits show up as DamagedEvent with
    // abilityId LaneRuleset.AttackId, Rootjaw's slam with LaneRuleset.SlamId; minions and guards coming and going as UnitSpawnedEvent and
    // UnitDestroyedEvent.

    /// <summary>A team's wave left its end of a lane.</summary>
    public sealed class WaveSpawnedEvent : GameEvent
    {
        public TeamId team;
        public string laneId;
        /// <summary>Counts from 1 for each team.</summary>
        public int wave;
        public int[] unitIds;
        /// <summary>A Juggernaut walks with this wave.</summary>
        public bool juggernaut;
    }

    /// <summary>A camp's guards are all down: its pad can be taken.</summary>
    public sealed class CampOpenedEvent : GameEvent
    {
        public string campId;
        public CampKind kind;
    }

    /// <summary>A team took a camp. <see cref="heroes"/> got its reward (helpers for experience, the heroes on the pad for speed).</summary>
    public sealed class CampTakenEvent : GameEvent
    {
        public string campId;
        public CampKind kind;
        public TeamId team;
        public int[] heroes;
        /// <summary>Seconds until its guards are back.</summary>
        public float respawnSeconds;
    }

    /// <summary>A camp's guards are back.</summary>
    public sealed class CampRespawnedEvent : GameEvent
    {
        public string campId;
        public CampKind kind;
    }

    /// <summary>A hero's camp boost ran out (or was replaced by a fresh one, which comes with its own CampTakenEvent).</summary>
    public sealed class CampBoostEndedEvent : GameEvent
    {
        public int playerId;
        public CampKind kind;
    }

    // ---- Camp guards' attacks. For drawing only: what they did comes as DamagedEvent. ----

    /// <summary>A camp guard starts an attack on a hero: it lets go after <see cref="seconds"/> unless it is cancelled.</summary>
    public sealed class GuardWindupEvent : GameEvent
    {
        public string campId;
        public int unitId;
        public string typeId;
        public int targetId;
        public float seconds;
    }

    /// <summary>The guard lost its target (gone, hidden, behind cover) before it let go.</summary>
    public sealed class GuardWindupCancelledEvent : GameEvent
    {
        public string campId;
        public int unitId;
    }

    /// <summary>A guard let go: the shot (or a blow's wave) flies straight, chest height to chest height, for at most <see cref="range"/> metres.</summary>
    public sealed class GuardShotEvent : GameEvent
    {
        public string campId;
        public int shotId;
        public int unitId;
        public string typeId;
        public Vec3 from;
        public Vec3 direction;
        public float speed;
        public float range;
    }

    /// <summary>A guard's shot hit its hero, hit something solid or ran out.</summary>
    public sealed class GuardShotEndedEvent : GameEvent
    {
        public int shotId;
        public Vec3 at;
        /// <summary>The hero it hit, or -1.</summary>
        public int hitPlayerId;
    }

    /// <summary>
    /// Rootjaw rears up: everyone inside the pit when <see cref="seconds"/> have passed is hurt. The
    /// time left also rides in <see cref="CampSnapshot.slamIn"/>, which drops to 0 if the boss falls first.
    /// </summary>
    public sealed class CampSlamWarningEvent : GameEvent
    {
        public string campId;
        public int unitId;
        public Vec3 center;
        public float radius;
        public float seconds;
    }

    /// <summary>Rootjaw's slam landed on these heroes (none if everyone got out).</summary>
    public sealed class CampSlammedEvent : GameEvent
    {
        public string campId;
        public int unitId;
        public Vec3 center;
        public float radius;
        public int[] heroes;
    }
}

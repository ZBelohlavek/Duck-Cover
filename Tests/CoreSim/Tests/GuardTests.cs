using System;
using System.Collections.Generic;
using System.Linq;
using DuckAndCover.Core;

/// <summary>Camp guards: who they go for, attacks that show before they land, and Rootjaw's slam.</summary>
static class GuardTests
{
    const int A1 = CombatHarness.A1, A2 = CombatHarness.A2, B1 = CombatHarness.B1, B2 = CombatHarness.B2;
    const float X = 60f, Z = -40f, Pit = 10f;

    static CampDef Camp(string id, CampKind kind, float x = X, float z = Z) =>
        new CampDef { id = id, kind = kind, pad = new Vec3(x, 0f, z), pitRadius = kind == CampKind.Juggernaut ? Pit : 0f };

    /// <summary>One camp, everyone parked far away, and heroes who shrug off damage unless a test says otherwise.</summary>
    static LaneHarness One(CampKind kind, Action<Ruleset> change = null)
    {
        var r = CombatHarness.QuickRules();
        change?.Invoke(r);
        var h = new LaneHarness(new List<CampDef> { Camp("c", kind) }, r, waves: false);
        foreach (var p in h.H.S.players) Tough(h, p.id);
        return h;
    }

    static void Tough(LaneHarness h, int id)
    {
        h.H.Combat.Damage.AddModifiers(id, "test", new[] { new StatModifier(StatIds.MaxHealth, ModOp.Add, 100000f) });
        h.H.Unit(id).health = 100000f;
    }

    static CampState C(LaneHarness h) => h.L.State.Camp("c");
    static void Put(LaneHarness h, int id, float dx, float dz, float y = 0f) => h.H.Place(id, X + dx, Z + dz, y);
    static void Hurt(LaneHarness h, int by, int guardIndex, float amount) => h.H.Combat.Damage.Damage(by, C(h).guardIds[guardIndex], amount, "test");
    static List<DamagedEvent> Hits(LaneHarness h, int id, string ability = LaneRuleset.AttackId) =>
        h.H.Of<DamagedEvent>().Where(d => d.targetId == id && d.abilityId == ability).ToList();

    /// <summary>The first windup from now on.</summary>
    static GuardWindupEvent NextWindup(LaneHarness h)
    {
        h.H.Forget();
        for (int i = 0; i < 200; i++)
        {
            h.Tick();
            var w = h.H.Of<GuardWindupEvent>().FirstOrDefault();
            if (w != null) return w;
        }
        return null;
    }

    [Test]
    static void DamageRangeAndPaceStayAsTheyWere()
    {
        var r = new LaneRuleset();
        void Kind(string id, float damage, float seconds, float range)
        {
            var u = r.units.Single(k => k.id == id);
            Check.Near(damage, u.attackDamage, id + " damage");
            Check.Near(seconds, u.attackSeconds, id + " seconds");
            Check.Near(range, u.attackRange, id + " range");
            Check.Equal(id, r.guardAttacks.Single(a => a.unit == id).unit, id + " has an attack");
        }
        Kind(LaneRuleset.CampGuard, 15f, 1f, 12f);
        Kind(LaneRuleset.CampBrute, 20f, 1.2f, 12f);
        Kind(LaneRuleset.CampRunner, 8f, 0.6f, 10f);
        Kind(LaneRuleset.CampHusk, 12f, 1f, 12f);
        Kind(LaneRuleset.CampBoss, 70f, 1.4f, 12f);
        Check.True(r.slamDamage < 70f, "the slam hits an area, so softer than the single-target blow");

        // A hero who stands still takes what they took before: one hit each attackSeconds.
        var h = One(CampKind.Juggernaut, x => x.lanes.slamFirstSeconds = 1000f);
        Put(h, A1, 0f, 9f);
        h.Run(2f);
        h.H.Forget();
        h.Run(14f);
        var hits = Hits(h, A1);
        Check.True(Math.Abs(hits.Count - 10) <= 1, "ten hits in 14 s: " + hits.Count);
        Check.True(hits.All(d => d.amount == 70f), "of 70");
    }

    [Test]
    static void EveryGuardGoesForWhoeverHurtTheCampMost()
    {
        var h = One(CampKind.Experience);
        Put(h, A1, 0f, 6f);
        Put(h, B1, 0f, -7f);
        Hurt(h, A1, 0, 12f);
        Hurt(h, B1, 1, 45f); // different guards, one score
        h.Run(4f);
        var ups = h.H.Of<GuardWindupEvent>();
        Check.True(ups.Select(w => w.unitId).Distinct().Count() == 3, "all three attack");
        Check.True(ups.All(w => w.targetId == B1), "all of them the enemy who hurt the camp most, not the nearer hero");
        Check.True(Hits(h, B1).Count > 0 && Hits(h, A1).Count == 0, "and only B1 is hit");
        Check.Near(45f, h.L.Camps.Guards.Threat(C(h), B1), "a point for each point of health");
    }

    [Test]
    static void ANewLeaderChangesTheNextAttackNotTheOneComing()
    {
        var h = One(CampKind.Juggernaut);
        Put(h, A1, 0f, 6f);
        Put(h, B1, 0f, -7f);
        Hurt(h, B1, 0, 45f);
        var first = NextWindup(h);
        Check.Equal(B1, first.targetId, "B1 leads");
        Hurt(h, A1, 0, 60f);
        h.Run(1.2f);
        Check.Equal(1, Hits(h, B1).Count, "the blow already coming still lands on B1");
        Check.Equal(0, Hits(h, A1).Count, "not on A1");
        Check.Equal(A1, NextWindup(h).targetId, "the next one is for A1");
        Hurt(h, B1, 0, 15f); // 60 each
        h.Run(0.1f);
        Check.Equal(A1, h.L.Camps.Guards.Leader(C(h)), "a tie keeps the hero they are on");
    }

    [Test]
    static void CampsKeepSeparateScoresAndForget()
    {
        var h = new LaneHarness(new List<CampDef> { Camp("c", CampKind.Experience), Camp("d", CampKind.Experience, X, 40f) }, waves: false);
        foreach (var p in h.H.S.players) Tough(h, p.id);
        Put(h, A1, 0f, 6f);
        Hurt(h, A1, 0, 30f);
        h.Tick();
        Check.Near(0f, h.L.Camps.Guards.Threat(h.L.State.Camp("d"), A1), "the other camp doesn't care");
        h.Park();
        h.Run(2f);
        Check.Near(30f, h.L.Camps.Guards.Threat(C(h), A1), "still remembered");
        h.Run(1f);
        Check.Near(0f, h.L.Camps.Guards.Threat(C(h), A1), "forgotten after a while with nobody there");
    }

    [Test]
    static void TheUnhurtCampGoesForTheNearestAndSkipsTheDeadAndTheCloaked()
    {
        var h = One(CampKind.Experience);
        Put(h, B1, 0f, 5f);
        Put(h, A1, 0f, -8f);
        h.Tick();
        Check.Equal(B1, h.L.Camps.Guards.Leader(C(h)), "nearest to the pad");
        h.H.Unit(B1).stealthed = true;
        Check.True(h.H.Combat.Damage.IsHidden(B1), "cloaked");
        Hurt(h, B2, 0, 500f);
        h.L.Tick(CombatHarness.Dt);
        Check.Equal(A1, h.L.Camps.Guards.Leader(C(h)), "a cloaked hero is skipped, and so is a top scorer who is out of reach");
        h.H.Match.EliminatePlayer(A1, -1);
        h.H.Unit(B1).stealthed = true;
        h.L.Tick(CombatHarness.Dt);
        Check.Equal(-1, h.L.Camps.Guards.Leader(C(h)), "nobody left");
    }

    [Test]
    static void AttacksAreShownThenFlyAndCanBeDodged()
    {
        foreach (CampKind kind in Enum.GetValues(typeof(CampKind)))
        {
            var h = One(kind);
            Put(h, A1, 0f, 8f);
            var w = NextWindup(h);
            var attack = h.L.Rules.GuardAttack(w.typeId);
            float before = h.H.Health(A1);
            h.Run(w.seconds - 0.1f);
            Check.Near(before, h.H.Health(A1), kind + ": nothing lands during the windup", 0.5f);
            // Every guard lets go at where A1 is; A1 is somewhere else when it gets there.
            for (int i = 0; i < 20 && h.H.Of<GuardShotEvent>().Count == 0; i++) h.Tick();
            var shot = h.H.Of<GuardShotEvent>().First();
            Check.Near(attack.shotSpeed, shot.speed, kind + ": its speed");
            Put(h, A1, 6f, 8f);
            for (int i = 0; i < 40 && h.H.Of<GuardShotEndedEvent>().All(e => e.shotId != shot.shotId); i++) h.Tick();
            Check.Equal(-1, h.H.Of<GuardShotEndedEvent>().First(e => e.shotId == shot.shotId).hitPlayerId, kind + ": it doesn't turn after A1");
        }
    }

    [Test]
    static void AShotOnlyHurtsTheHeroItWasMeantFor()
    {
        var h = One(CampKind.Juggernaut);
        Put(h, B1, 0f, 9f);
        Hurt(h, B1, 0, 50f);
        Put(h, A1, 0f, 5f); // right in the way
        h.Run(1.2f);
        Check.Equal(1, Hits(h, B1).Count, "through A1 to B1");
        Check.Equal(0, Hits(h, A1).Count, "A1 is untouched");
    }

    [Test]
    static void CoverStopsBothTheWindupAndTheShot()
    {
        var h = One(CampKind.Juggernaut);
        Put(h, A1, 0f, 8f);
        Check.True(NextWindup(h) != null, "winding up");
        h.H.Map.Wall(new Vec3(X, 1.5f, Z + 5f), new Vec3(4f, 3f, 0.5f));
        h.Run(2f);
        Check.Equal(1, h.H.Of<GuardWindupCancelledEvent>().Count, "it gives up on a hero behind cover");
        Check.Equal(0, h.H.Of<GuardShotEvent>().Count, "without letting go");

        h = One(CampKind.Juggernaut);
        Put(h, A1, 0f, 10f);
        NextWindup(h);
        while (h.H.Of<GuardShotEvent>().Count == 0) h.Tick();
        h.H.Map.Wall(new Vec3(X, 1.5f, Z + 6f), new Vec3(4f, 3f, 0.5f));
        h.Run(0.8f);
        var end = h.H.Of<GuardShotEndedEvent>().First();
        Check.Equal(-1, end.hitPlayerId, "a wall stops the shot");
        Check.Near(Z + 5.75f, end.at.z, "at the wall", 0.1f);
    }

    [Test]
    static void NobodyInheritsAnothersAttack()
    {
        var h = One(CampKind.Juggernaut);
        Put(h, A1, 0f, 6f);
        Put(h, B1, 0f, -7f);
        Hurt(h, A1, 0, 50f);
        Check.Equal(A1, NextWindup(h).targetId, "after A1");
        h.H.Match.EliminatePlayer(A1, -1);
        h.Run(0.1f);
        Check.Equal(1, h.H.Of<GuardWindupCancelledEvent>().Count, "A1 is gone, so the blow is called off");
        h.Run(0.3f);
        Check.Equal(B1, h.H.Of<GuardWindupEvent>().Last().targetId, "a fresh windup for B1");
        Check.Equal(0, h.H.Of<GuardShotEvent>().Count, "which has to run its course first");
    }

    [Test]
    static void ADeadGuardFinishesNothing()
    {
        var h = One(CampKind.Juggernaut);
        Put(h, A1, 0f, 6f);
        NextWindup(h);
        Hurt(h, A1, 0, 100000f);
        h.Run(2f);
        Check.Equal(0, h.H.Of<GuardShotEvent>().Count, "no blow from a dead boss");
        Check.Equal(CampPhase.Open, C(h).phase, "the pad is open");
    }

    // ---- Rootjaw's slam ----

    [Test]
    static void TheSlamHitsEveryoneInThePitOnce()
    {
        var h = One(CampKind.Juggernaut);
        Put(h, A1, 0f, 5f);                 // fighting it
        Put(h, A2, 0f, Pit - 0.01f);        // on the rim
        Put(h, B1, -4f, 0f, 1.5f);          // jumping, and not part of the fight
        Put(h, B2, 0f, Pit + 0.01f);        // just outside
        h.H.Map.Wall(new Vec3(X, 1.5f, Z - 40f), new Vec3(4f, 3f, 0.5f));
        int minion = h.H.Combat.Units.Spawn(LaneRuleset.Scrapper, TeamId.A, new Vec3(X + 3f, 0f, Z));
        h.H.Forget();
        h.Run(7.9f);
        Check.Equal(0, h.H.Of<CampSlamWarningEvent>().Count, "not before 8 s");
        h.Run(0.2f);
        var warn = h.H.Of<CampSlamWarningEvent>().Single();
        Check.Near(2f, warn.seconds, "two seconds of warning");
        Check.Near(Pit, warn.radius, "round the whole pit");
        Check.True(C(h).slamIn > 1.8f, "clients read the time left from the camp");
        h.H.Forget();
        h.Run(1.8f);
        Check.Equal(0, h.H.Of<CampSlammedEvent>().Count, "not yet");
        Check.Equal(0, h.H.Of<GuardWindupEvent>().Count, "and no blow while it rears up");
        h.Run(0.2f);
        Check.True(h.H.Of<CampSlammedEvent>().Single().heroes.SequenceEqual(new[] { A1, A2, B1 }), "both teams, in the fight or not");
        foreach (int id in new[] { A1, A2, B1 })
        {
            Check.Equal(1, Hits(h, id, LaneRuleset.SlamId).Count, "one hit on " + id);
            Check.Near(60f, Hits(h, id, LaneRuleset.SlamId)[0].amount, "of 60");
        }
        Check.Equal(0, Hits(h, B2, LaneRuleset.SlamId).Count, "outside is safe");
        Check.Near(150f, h.H.Health(minion), "minions are left alone");
        h.H.Forget();
        h.Run(9.8f);
        Check.Equal(0, h.H.Of<CampSlamWarningEvent>().Count, "12 s from warning to warning");
        h.Run(0.3f);
        Check.Equal(1, h.H.Of<CampSlamWarningEvent>().Count, "and again");
    }

    [Test]
    static void TheSlamIgnoresCoverAndMissesTheFloorBelow()
    {
        var h = One(CampKind.Juggernaut);
        Put(h, A1, 0f, 5f);
        Put(h, B1, 0f, -7f);
        Put(h, B2, 7f, 0f, -4f); // the lane under the shelf
        h.H.Map.Wall(new Vec3(X, 1.5f, Z - 4f), new Vec3(6f, 3f, 0.5f));
        h.Run(10.1f);
        Check.Equal(1, Hits(h, B1, LaneRuleset.SlamId).Count, "roots come up behind the wall");
        Check.Equal(0, Hits(h, B2, LaneRuleset.SlamId).Count, "not on the floor below");
    }

    [Test]
    static void LeavingThePitOrKillingTheBossSavesYou()
    {
        var h = One(CampKind.Juggernaut);
        Put(h, A1, 0f, 5f);
        h.Run(9.5f);
        Check.Equal(1, h.H.Of<CampSlamWarningEvent>().Count, "warned");
        Put(h, A1, 0f, 11f);
        h.Run(1f);
        Check.Equal(1, h.H.Of<CampSlammedEvent>().Count, "it lands");
        Check.Equal(0, Hits(h, A1, LaneRuleset.SlamId).Count, "on nobody");

        h = One(CampKind.Juggernaut);
        Put(h, A1, 0f, 5f);
        h.Run(9.5f);
        Hurt(h, A1, 0, 100000f);
        h.Run(1f);
        Check.Equal(0, h.H.Of<CampSlammedEvent>().Count, "no slam from a dead boss");
        Check.Near(0f, C(h).slamIn, "and the warning is gone");
    }

    [Test]
    static void TheSlamClockStartsOverWhenEveryoneLeaves()
    {
        var h = One(CampKind.Juggernaut);
        Put(h, A1, 0f, 5f);
        h.Run(6f);
        h.Park();
        h.Run(3f);
        Check.Equal(0, h.H.Of<CampSlamWarningEvent>().Count, "it doesn't slam an empty pit");
        Put(h, A1, 0f, 5f);
        h.H.Forget();
        h.Run(7.8f);
        Check.Equal(0, h.H.Of<CampSlamWarningEvent>().Count, "eight seconds again");
        h.Run(0.4f);
        Check.Equal(1, h.H.Of<CampSlamWarningEvent>().Count, "then the warning");
    }

    [Test]
    static void EveryPitCanBeSprintedOutOf()
    {
        var r = Ruleset.Default;
        foreach (float pit in new[] { 10f, 16f })
            foreach (float sprint in new[] { r.sprintSpeed, 6.5f })
                Check.True(r.lanes.SlamWarning(pit, sprint) * sprint >= pit, "from the middle of a " + pit + " m pit at " + sprint + " m/s");
        var boss = Breakwater.Build().camps.Single(c => c.kind == CampKind.Juggernaut);
        Check.Near(10f, boss.pitRadius, "Breakwater marks its pit");
        Check.True(r.lanes.slamDamage < AbilityRulesTests.LowestMaxHealth(out _) * 0.5f + 1e-3f, "and the slam alone is under half the lightest hero");
    }

    [Test]
    static void AttacksAndSlamCrossTheWire()
    {
        var shot = new GuardShotEvent { campId = "c", shotId = 4, unitId = 20001, typeId = LaneRuleset.CampBoss, from = new Vec3(1f, 2f, 3f), direction = Vec3.Forward, speed = 18f, range = 12f };
        var slam = new CampSlammedEvent { campId = "c", unitId = 20001, center = new Vec3(1f, 2f, 3f), radius = 10f, heroes = new[] { 1, 101 } };
        T Copy<T>(T e) where T : GameEvent => (T)((EventMessage)WireCodec.Decode(WireCodec.Encode(new EventMessage { gameEvent = e }))).gameEvent;
        Check.Near(18f, Copy(shot).speed, "the shot");
        Check.Equal(2, Copy(slam).heroes.Length, "the slam");
        var h = One(CampKind.Juggernaut);
        Put(h, A1, 0f, 5f);
        h.Run(9f);
        var snap = h.H.Match.TakeSnapshot();
        h.L.FillSnapshot(snap);
        var copy = ((SnapshotMessage)WireCodec.Decode(WireCodec.Encode(new SnapshotMessage { snapshot = snap }))).snapshot;
        Check.Near(1f, copy.lanes.camps[0].slamIn, "someone who joins mid-warning sees the time left", 0.1f);
    }

    // ---- What it means for a fight ----

    /// <summary>
    /// dotnet run --project Tests/CoreSim -- report guards: damage a second one hero takes from each full camp,
    /// near it and further out, standing still and walking from side to side, beside what the guards in
    /// reach dealt when their hits were instant (whether the hero moved or not).
    /// </summary>
    public static int Report(string[] args)
    {
        Console.WriteLine("Damage a second to one hero over 40 s, Rootjaw's slam included");
        Console.WriteLine("camp        from pad  instant hits  standing  strafing");
        foreach (CampKind kind in Enum.GetValues(typeof(CampKind)))
            foreach (float away in new[] { 5f, 8f })
            {
                float instant = 0f;
                float Taken(bool strafe)
                {
                    var h = One(kind);
                    float walk = h.H.R.walkSpeed, t = 0f;
                    Put(h, A1, 0f, away);
                    instant = 0f;
                    foreach (int g in C(h).guardIds)
                    {
                        var u = h.H.Combat.Units.Unit(g);
                        var def = h.H.Combat.Units.Library.Unit(u.typeId);
                        if (Vec3.Distance(Hitboxes.Chest(h.H.R, u.Pose()), h.H.ChestOf(A1)) <= def.attackRange) instant += def.attackDamage / def.attackSeconds;
                    }
                    h.H.Forget();
                    h.Run(40f, () =>
                    {
                        t += CombatHarness.Dt;
                        float s = t * walk % 10f; // out and back over 5 m
                        if (strafe) Put(h, A1, (s < 5f ? s : 10f - s) - 2.5f, away);
                    });
                    return h.H.Of<DamagedEvent>().Where(d => d.targetId == A1).Sum(d => d.amount) / 40f;
                }
                float still = Taken(false), moving = Taken(true);
                Console.WriteLine(kind.ToString().PadRight(12) + (away + " m").PadLeft(8) + instant.ToString("0.0").PadLeft(14) + still.ToString("0.0").PadLeft(10) + moving.ToString("0.0").PadLeft(10));
            }
        return 0;
    }
}

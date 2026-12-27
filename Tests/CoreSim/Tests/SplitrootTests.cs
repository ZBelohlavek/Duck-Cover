using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using DuckAndCover.Core;

/// <summary>
/// Splitroot Basin, the second Overrun map: the validator, how closely it follows the blueprint it was drawn
/// from (docs/maps/splitroot-blueprint.json, its own list of tests included), and waves walking it.
/// </summary>
static class SplitrootTests
{
    static LaneMapReport Validate(MapDef map) => LaneMapValidator.Check(map, null, Splitroot.CheckSettings());

    [Test]
    static void SplitrootPassesValidator()
    {
        var report = Validate(Splitroot.Build());
        foreach (var e in report.errors) Check.Fail(e);
        Check.True(report.Ok, "Splitroot is valid");
        Check.True(report.longestSight <= report.laneLength / 3f, "no look down more than a third of the lane (" + report.longestSight.ToString("0") + " m)");
    }

    /// <summary>
    /// The lane check samples the centre line only. This lane is straight, so look from its whole width: a line
    /// down either edge must not run from base to base.
    /// </summary>
    [Test]
    public static void NobodySeesFarDownTheLaneFromAnywhereOnIt()
    {
        const float limit = 64f;
        var map = Splitroot.Build();
        var spots = new List<Vec3>();
        for (float z = -62f; z <= 62f; z += 4f)
            for (float x = -8.5f; x <= 8.5f; x += 1.7f)
                spots.Add(new Vec3(x, 1.62f, z));
        float longest = 0f;
        string where = "";
        foreach (var a in spots)
            foreach (var b in spots)
            {
                float far = Vec3.Distance(a, b);
                if (b.z <= a.z || far <= limit || far <= longest || !MapValidator.Clear(map, a, b, false)) continue;
                longest = far;
                where = a + " to " + b;
            }
        Check.True(longest <= limit, "no look over " + limit + " m along the lane (" + longest.ToString("0") + " m, " + where + ")");
    }

    [Test]
    static void SplitrootIsPickedForOverrun()
    {
        Check.Equal(Splitroot.Id, MapCatalog.MapIdForMode("overrun", Splitroot.Id), "Overrun plays it when the host asks");
        Check.Equal(Breakwater.Id, MapCatalog.MapIdForMode("overrun"), "Breakwater stays the usual map");
        Check.Equal(Breakwater.Id, MapCatalog.MapIdForMode("overrun", "nowhere"), "and the fallback");
        Check.Equal(GantryYard.Id, MapCatalog.MapIdForMode("flag_rush", Splitroot.Id), "Flag Rush can't be played on it");
        Check.Equal("Splitroot Basin", MapCatalog.DisplayName(Splitroot.Id), "its menu name");
        var map = MapCatalog.ById(Splitroot.Id);
        Check.True(map != null && map.IsLaneMap, "found by id, with a lane");
        Check.Equal(0, ModeDef.Overrun().Validate(map.ToMatchMap()).Count, "Overrun runs on it");
        var h = new OverrunHarness(map: map);
        Check.Equal(Splitroot.Id, h.S.mapId, "the match state names the map, so joiners build it");
    }

    [Test]
    static void CoverHidesACrouchedHero()
    {
        var r = Ruleset.Default;
        foreach (var b in Splitroot.Build().blocks.Where(b => b.kind == BlockKind.LowCover || b.kind == BlockKind.Crate))
        {
            Check.True(b.size.y >= r.crouchHeight, b.name + " hides a crouched hero");
            if (b.kind == BlockKind.LowCover) Check.True(MoveMath.CanVault(r, b.size.y) && b.size.y < r.eyeHeight - 0.25f, b.name + " can be shot over and vaulted");
        }
    }

    // ---- The blueprint ----

    /// <summary>The blueprint file's floor: a union of rectangles, discs and sweeps (rounded polylines).</summary>
    sealed class Blueprint
    {
        public readonly JsonElement root;
        readonly List<(float x, float z, float w, float d)> rects = new List<(float, float, float, float)>();
        readonly List<(float x, float z, float r)> discs = new List<(float, float, float)>();
        readonly List<(float r, List<Vec3> pts)> sweeps = new List<(float, List<Vec3>)>();

        public Blueprint()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !Directory.Exists(Path.Combine(dir, "docs", "maps"))) dir = Path.GetDirectoryName(dir);
            root = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "docs", "maps", "splitroot-blueprint.json"))).RootElement;
            var floor = root.GetProperty("floor");
            foreach (var r in floor.GetProperty("rectangles").EnumerateArray()) { var a = At(r, "at"); var s = At(r, "size"); rects.Add((a.x, a.z, s.x, s.z)); }
            foreach (var d in floor.GetProperty("disks").EnumerateArray()) { var a = At(d, "at"); discs.Add((a.x, a.z, d.GetProperty("r").GetSingle())); }
            foreach (var s in floor.GetProperty("sweeps").EnumerateArray())
                sweeps.Add((s.GetProperty("width").GetSingle() * 0.5f, s.GetProperty("points").EnumerateArray().Select(Point).ToList()));
        }

        public static Vec3 Point(JsonElement e) => new Vec3(e[0].GetSingle(), 0f, e[1].GetSingle());
        public static Vec3 At(JsonElement e, string name) => Point(e.GetProperty(name));

        /// <summary>Metres inside the floor (positive) or outside it (negative), near enough: the deepest of the shapes.</summary>
        public float Inside(float x, float z)
        {
            float best = float.MinValue;
            foreach (var r in rects) best = Math.Max(best, Math.Min(r.w * 0.5f - Math.Abs(x - r.x), r.d * 0.5f - Math.Abs(z - r.z)));
            foreach (var d in discs) best = Math.Max(best, d.r - (float)Math.Sqrt((x - d.x) * (x - d.x) + (z - d.z) * (z - d.z)));
            foreach (var s in sweeps) best = Math.Max(best, s.r - new ArtPath("measure", 1f) { points = s.pts }.DistanceTo(x, z));
            return best;
        }
    }

    [Test]
    static void FloorFollowsTheBlueprint()
    {
        var map = Splitroot.Build();
        var plan = new Blueprint();
        var walls = map.blocks.Where(b => b.name.StartsWith("Jungle")).ToList();
        var ours = map.routes.Where(r => r.kind == RouteKind.SideRoute).ToList();
        int blocked = 0, opened = 0, inside = 0;
        string firstBlocked = "", firstOpened = "";
        for (float x = -89.5f; x < 90f; x += 1f)
            for (float z = -54.5f; z < 55f; z += 1f)
            {
                var g = Splitroot.B(x, z);
                bool wall = walls.Any(b => g.x > b.Min.x && g.x < b.Max.x && g.z > b.Min.z && g.z < b.Max.z);
                float deep = plan.Inside(x, z);
                if (deep > 0f) inside++;
                // The walls are 2 m tiles, so an edge may sit up to about a tile's half diagonal off the drawing.
                if (deep > 1.4f && wall) { blocked++; firstBlocked = "(" + x + ", " + z + ")"; }
                bool added = ours.Any(r => new ArtPath("m", 1f) { points = r.points }.DistanceTo(g.x, g.z) < r.width * 0.5f + 1.5f)
                    || Math.Abs(Math.Abs(x) - 73f) < 5.1f && z < -14f && z > -18f                       // side gate
                    || Math.Abs(Math.Abs(x) - 62f) < 6.5f && Math.Abs(z + 39f) < 6.5f                       // room round the launch pad
                    || Math.Abs(Math.Abs(x) - 26f) < 4.1f && z > 9f && z < 13f                             // temple pocket
                    || Math.Abs(Math.Abs(x) - 35f) < 5.1f && z > 13f && z < 15f;                           // temple gate jambs
                if (deep < -1.4f && !wall && !added) { opened++; firstOpened = "(" + x + ", " + z + ")"; }
            }
        Check.True(inside > 5000, "the blueprint's floor was read (" + inside + " m2)");
        Check.Equal(0, blocked, "square metres of the blueprint's floor walled up, last " + firstBlocked);
        Check.Equal(0, opened, "square metres open that the blueprint blocks, last " + firstOpened);
    }

    [Test]
    static void PiecesStandWhereTheBlueprintPutsThem()
    {
        var map = Splitroot.Build();
        var plan = new Blueprint().root;
        bool Same(Vec3 a, Vec3 b) => Vec3.Distance(a, b) < 0.01f;
        foreach (var c in plan.GetProperty("camps").EnumerateArray())
        {
            var at = Blueprint.At(c, "at");
            var ours = map.camps.FirstOrDefault(o => Same(o.pad, Splitroot.B(at.x, at.z)));
            Check.True(ours != null, "camp " + c.GetProperty("id").GetString());
            if (ours == null) continue;
            Check.Equal(c.GetProperty("padR").GetSingle(), ours.padRadius, ours.id + "'s pad");
            foreach (var o in c.GetProperty("offsets").EnumerateArray())
            {
                var spot = at + Blueprint.Point(o);
                Check.True(ours.guardSpots.Any(g => Same(g, Splitroot.B(spot.x, spot.z))), ours.id + " has a guard at " + spot);
            }
        }
        Check.Equal(plan.GetProperty("camps").GetArrayLength(), map.camps.Count, "camps");
        foreach (var p in plan.GetProperty("pads").EnumerateArray())
        {
            Vec3 at = Blueprint.At(p, "at"), land = Blueprint.At(p, "land");
            Check.True(map.launchPads.Any(o => Same(o.center, Splitroot.B(at.x, at.z)) && Same(o.landing, Splitroot.B(land.x, land.z))), "launch pad " + p.GetProperty("id").GetString());
        }
        foreach (var s in plan.GetProperty("solids").EnumerateArray().Where(s => s.GetProperty("asset").GetString().EndsWith("bastion")))
        {
            var at = Blueprint.At(s, "at");
            Check.True(map.bastions.Any(b => Same(b.position, Splitroot.B(at.x, at.z))), s.GetProperty("id").GetString());
        }
        foreach (var t in plan.GetProperty("teams").EnumerateArray())
        {
            var spawns = t.GetProperty("id").GetString() == "blue" ? map.spawnsA : map.spawnsB;
            foreach (var h in t.GetProperty("heroSpawns").EnumerateArray())
            {
                var at = Blueprint.Point(h);
                Check.True(spawns.Any(o => Same(o.position, Splitroot.B(at.x, at.z))), "a hero spawn at " + at);
            }
            var wave = Blueprint.At(t, "waveSpawn");
            var lane = map.lanes[0];
            float start = spawns == map.spawnsA ? lane.waveInset : lane.Length - lane.waveInset;
            Check.True(Same(lane.PointAt(start), Splitroot.B(wave.x, wave.z)), "waves form up at " + wave);
        }
    }

    [Test]
    static void TheBossPitOpensOnlyAtItsTwoSides()
    {
        var map = Splitroot.Build();
        var pit = map.camps.First(c => c.kind == CampKind.Juggernaut).pad;
        float Seconds(MapDef m)
        {
            var nav = new MapNav(m, Ruleset.Default, true);
            return nav.TravelFrom(pit).seconds[nav.J(0f) * nav.width + nav.I(0f)];
        }
        Check.False(float.IsInfinity(Seconds(map)), "the pit can be reached");
        MapBlock Plug(float s) => new MapBlock("Plug" + s, BlockKind.Wall, new Vec3(pit.x, 3f, 18f * s), new Vec3(14f, 6f, 1f));
        map.blocks.Add(Plug(1f));
        Check.False(float.IsInfinity(Seconds(map)), "with one side blocked, the other still leads in");
        map.blocks.Add(Plug(-1f));
        Check.True(float.IsInfinity(Seconds(map)), "with both sides blocked there is no way in");
    }

    [Test]
    static void AWideHeroFitsEveryPath()
    {
        // The walk grid again with every wall grown by 0.75 m (Bulwark's shoulders and some): spawn to everywhere.
        var map = Splitroot.Build();
        var fat = new MapDef { halfX = map.halfX, halfZ = map.halfZ };
        const float grow = 0.75f;
        foreach (var b in map.blocks)
            fat.blocks.Add(b.kind == BlockKind.Ground || !b.Solid ? b : new MapBlock(b.name, b.kind, b.center, b.size + new Vec3(grow * 2f, 0f, grow * 2f), b.shift));
        foreach (bool shifted in new[] { false, true })
        {
            var nav = new MapNav(fat, Ruleset.Default, shifted);
            foreach (var home in new[] { map.spawnsA[0].position, map.spawnsB[4].position })
            {
                var f = nav.TravelFrom(home);
                void Reach(string what, Vec3 p) => Check.False(float.IsInfinity(f.seconds[nav.J(p.z) * nav.width + nav.I(p.x)]), what + " from " + home);
                foreach (var c in map.camps) Reach(c.id + " camp", c.pad);
                foreach (var p in map.launchPads) { Reach(p.name, p.center); Reach(p.name + "'s landing", p.landing); }
                foreach (var r in map.routes)
                    if (shifted || r.kind != RouteKind.SideRoute)
                        for (int i = 0; i < r.points.Count; i++) Reach(r.name + " point " + i, r.points[i]);
            }
        }
        // Six metres clear between the temple gate's jambs, four under its lintel.
        MapBlock low = map.Block("TempleGateJambLowA"), high = map.Block("TempleGateJambHighA"), lintel = map.Block("TempleGateLintelA");
        Check.Equal(6f, high.Min.z - low.Max.z, "temple gate width");
        Check.Equal(4f, lintel.Min.y, "temple gate height");
    }

    // ---- Waves ----

    /// <summary>A match on Splitroot with waves and the real cover standing in the lane.</summary>
    static OverrunHarness WithWalls()
    {
        var map = Splitroot.Build();
        var h = new OverrunHarness(waves: true, map: map);
        foreach (var b in map.blocks)
            if (b.kind != BlockKind.Ground && b.Solid && Math.Abs(b.center.x) - b.size.x * 0.5f < 11f) h.Map.Wall(b.center, b.size);
        return h;
    }

    static List<UnitState> Minions(OverrunHarness h, TeamId team) => h.Units.Living().Where(u => u.team == team && h.Overrun.Rules.IsMinion(u.typeId)).ToList();

    [Test]
    static void WavesMeetAtTheMiddle()
    {
        var h = WithWalls();
        float widest = 0f, nearestA = -99f, nearestB = 99f;
        var fought = false;
        h.Run(45f, () =>
        {
            foreach (var u in Minions(h, TeamId.A)) { widest = Math.Max(widest, Math.Abs(u.position.x)); if (!fought) nearestA = Math.Max(nearestA, u.position.z); }
            foreach (var u in Minions(h, TeamId.B)) { widest = Math.Max(widest, Math.Abs(u.position.x)); if (!fought) nearestB = Math.Min(nearestB, u.position.z); }
            if (h.Of<DamagedEvent>().Count > 0) fought = true;
        });
        Check.True(fought, "the first waves met");
        Check.Near(0f, nearestA + nearestB, "as far from one base as from the other (" + nearestA + ", " + nearestB + ")", 0.6f);
        Check.True(widest < 9f, "and nobody left the lane (" + widest.ToString("0.0") + " m off its middle)");
    }

    [Test]
    static void WavesPushPastTheForwardBastionToTheCore()
    {
        // Each way, with the other side's waves cleared as they come: they stop at the Forward Bastion until it
        // falls, then reach the Core and break its shield (killing it takes heroes too, as on Breakwater).
        foreach (var team in new[] { TeamId.A, TeamId.B })
        {
            var h = WithWalls();
            var enemy = team.Other();
            float side = team == TeamId.A ? 1f : -1f, furthestBefore = -99f, widest = 0f, coreLeast = float.MaxValue, nearest = 99f;
            var core = h.Bastion(enemy, BastionTier.Core);
            h.Run(210f, () =>
            {
                foreach (var u in Minions(h, enemy)) h.Units.Remove(u.id);
                foreach (var u in Minions(h, team))
                {
                    widest = Math.Max(widest, Math.Abs(u.position.x));
                    nearest = Math.Min(nearest, Vec3.Distance(u.position, core.position));
                    if (h.Bastion(enemy, BastionTier.Forward).alive) furthestBefore = Math.Max(furthestBefore, u.position.z * side);
                }
                coreLeast = Math.Min(coreLeast, core.shield);
            });
            Check.False(h.Bastion(enemy, BastionTier.Forward).alive, team + "'s waves destroy the Forward Bastion");
            Check.True(h.Overrun.State.GateOpen(enemy), "which opens that base's side gate");
            Check.True(nearest < 5f, "Wardens reach the Core (" + nearest.ToString("0.0") + " m)");
            Check.True(coreLeast < core.maxShield * 0.5f, "and wear its shield down (to " + coreLeast.ToString("0") + ")");
            Check.True(furthestBefore < 41f, "no minion walked past the Forward Bastion while it stood (" + furthestBefore.ToString("0.0") + ")");
            Check.True(widest < 9f, "nor off the lane (" + widest.ToString("0.0") + ")");
        }
    }

    // ---- Report: dotnet run --project Tests/CoreSim -- report splitroot [out.svg] ----

    public static int Report(string[] args) => BreakwaterTests.ReportOn(Splitroot.Build(), Splitroot.CheckSettings(), args);
}

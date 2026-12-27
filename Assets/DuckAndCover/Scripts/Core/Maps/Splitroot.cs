using System;
using System.Collections.Generic;

namespace DuckAndCover.Core
{
    /// <summary>
    /// Splitroot Basin, the second Overrun map: one straight lane between two bases with a jungle on each
    /// side, 110 m by 180 m. Drawn from the blueprint Zach brought (docs/maps/splitroot-blueprint.json) and
    /// built with Breakwater's lane, camp, Bastion and side gate rules.
    ///
    /// The blueprint has its lane along x (blue west, orange east, north up). The game's lane maps run
    /// along z with team A at the -z end, so <see cref="B"/> turns every blueprint point a quarter turn: its
    /// east is our +z, its north is our -x. Everything below is written in blueprint coordinates, for the
    /// blue (team A) half; the mirror makes team B's.
    ///
    /// - The lane: 18 m wide, straight, with a round court at the middle. The Forward Bastion stands 5 m off
    ///   the centre line so waves pass it.
    /// - North jungle: up through a temple gate to an experience camp, along the flank to mid-lane, and into
    ///   the walled boss pit (Rootjaw, the Juggernaut camp), which opens only at its two sides.
    /// - South jungle: the long way round past a damage camp to one shared speed camp in a shallow pond, with
    ///   a cut to the lane near the middle and a launch pad that throws you back toward your own base.
    ///
    /// Where it differs from the blueprint, and why: the Forward Bastion's fall opens a side gate from the
    /// south jungle into the base (the Overrun rule, and otherwise a base has one way in); a wall screens the
    /// hero spawns from the lane; tall cover on the lane keeps the sight lines under a third of it, as on
    /// Breakwater; and there is more cover in the lane and the clearings. Walls are 2 m tiles, so the edges
    /// of the paths step by up to about a metre from the drawing.
    /// </summary>
    public static class Splitroot
    {
        public const string Id = "splitroot";
        public const float HalfX = 55f, HalfZ = 90f;
        public const float LaneWidth = 18f;
        public const float PathWidth = 6f, PitEntryWidth = 7f, SideRouteWidth = 5.5f;
        /// <summary>The lane line ends this far from the middle: where a wave stops to fight the enemy Core.</summary>
        public const float LaneEnd = 67f;
        /// <summary>Waves form up this far from the middle, in front of their own Core.</summary>
        public const float WaveStart = 62f;
        public const float FillHeight = Breakwater.FillHeight;
        public const float CoverHeight = Breakwater.CoverHeight;
        const float TallCover = 2.6f;
        const float Tile = 2f;
        const int MaxRun = 4;
        const float OuterHeight = 9f;
        /// <summary>A wall tile is left out when at least this share of it is path, lane or clearing.</summary>
        const float OpenShare = 0.36f;

        /// <summary>A blueprint point (x east, z north) in the game: the lane along z, north to the west.</summary>
        public static Vec3 B(float x, float z) => new Vec3(-z, 0f, x);

        /// <summary>
        /// What <see cref="LaneMapValidator"/> should expect here that differs from Breakwater: one shared speed
        /// camp on the middle line, launch pads out in the jungle, Bastions beside the lane rather than on
        /// it, and Overrun only (a base has one way in until its side gate opens, so no Flag Rush).
        /// </summary>
        public static LaneMapCheckSettings CheckSettings() => new LaneMapCheckSettings
        {
            bastionOffLane = 6f,
            speedCamps = 1,
            launchPadsFromPlaza = false,
            flagRush = false,
        };

        public static MapDef Build()
        {
            var m = new MapDef
            {
                id = Id,
                displayName = "Splitroot Basin",
                halfX = HalfX,
                halfZ = HalfZ,
                symmetry = MapSymmetry.MirrorZ,
                laneWidth = LaneWidth,
                shiftDescription = "A gate from the south jungle into each base opens when that base's Forward Bastion falls.",
                overviewPosition = new Vec3(98f, 92f, -58f),
                overviewTarget = new Vec3(0f, 0f, -8f),
                theme = "jungle_moon",
            };

            // ---- The lane ----
            var lane = new LaneDef { id = "lane", leash = 8f, waveInset = LaneEnd - WaveStart };
            lane.points.Add(B(-LaneEnd, 0f));
            lane.points.Add(B(0f, 0f));
            lane.points.Add(B(LaneEnd, 0f));
            m.lanes.Add(lane);
            m.paths.Add(new ArtPath("causeway", LaneWidth, B(-73f, 0f), B(73f, 0f)));

            // ---- Routes (heroes only): the blueprint's sweeps, joined into the routes a hero walks ----
            Route(m, "NorthJungle", RouteKind.Jungle, PathWidth, true,
                B(-35f, 6f), B(-35f, 18f), B(-39f, 25f), B(-34f, 25f), B(-25f, 23f), B(-15f, 16f), B(0f, 13f));
            Route(m, "PitRoute", RouteKind.Loop, PitEntryWidth, true,
                B(-45f, 32f), B(-39f, 39f), B(-29f, 36f), B(-17f, 35f), B(0f, 35f));
            Route(m, "NorthMid", RouteKind.CutThrough, PathWidth, false, B(0f, 13f), B(0f, 6f));
            PairRoute(m, "ExperienceBranch", RouteKind.Branch, PathWidth, B(-39f, 25f), B(-45f, 32f));
            PairRoute(m, "PitLink", RouteKind.Loop, PathWidth, B(-39f, 25f), B(-31f, 31f), B(-29f, 36f));
            Route(m, "SouthJungle", RouteKind.Jungle, PathWidth, true,
                B(-38f, -6f), B(-38f, -11f), B(-53f, -16f), B(-59f, -24f), B(-62f, -33f), B(-62f, -39f), B(-53f, -42f),
                B(-45f, -39f), B(-32f, -39f), B(-22f, -38f), B(-12f, -41f), B(0f, -41f));
            PairRoute(m, "SouthCut", RouteKind.CutThrough, PathWidth,
                B(-22f, -38f), B(-27f, -36f), B(-27f, -31f), B(-23f, -23f), B(-13f, -15f), B(-13f, -6f));
            PairRoute(m, "DamageLoop", RouteKind.Loop, PathWidth, B(-45f, -39f), B(-38f, -30f), B(-27f, -31f));
            // Ours, not the blueprint's: from the south jungle to the base's side gate, shut until the Forward Bastion falls.
            PairRoute(m, "SideRoute", RouteKind.SideRoute, SideRouteWidth, B(-59f, -24f), B(-68f, -23f), B(-73f, -19.5f), B(-73f, -11f));

            // ---- Open ground: the blueprint's discs (west half and middle; the mirror does the east) ----
            var discs = new List<(Vec3 at, float r)>
            {
                (B(0f, 0f), 11f),        // mid court
                (B(0f, 35f), 16f),       // boss pit
                (B(0f, -41f), 10f),      // speed shallows
                (B(-73f, 0f), 15f),      // base
                (B(-45f, 32f), 9f),      // experience camp
                (B(-38f, -30f), 9f),     // damage camp
                (B(-62f, -39f), 5f),     // round the launch pad, so you can walk past it without being thrown
            };
            bool Open(float x, float z)
            {
                z = -Math.Abs(z); // the blueprint's west half is ours at -z
                if (Math.Abs(x) < LaneWidth * 0.5f && z > -73f) return true;
                foreach (var d in discs)
                    if ((x - d.at.x) * (x - d.at.x) + (z - d.at.z) * (z - d.at.z) < d.r * d.r) return true;
                foreach (var r in m.routes)
                    if (new ArtPath("trail", r.width) { points = r.points }.DistanceTo(x, z) < r.width * 0.5f) return true;
                return false;
            }
            // Wall tiles that something else stands in: the two gates and the temple ruin beside the lane.
            var taken = new List<(float x0, float x1, float z0, float z1)>
            {
                (-15f, -13f, -40f, -30f),  // temple gate, in the north jungle's mouth
                (15f, 17f, -78f, -68f),    // side gate
                (-13f, -9f, -30f, -22f),   // a pocket off the lane with the broken temple wall at its back
            };

            // ---- The jungle fill: 2 m tiles merged into runs of up to 8 m along x, in mirrored pairs ----
            int cols = (int)Math.Round(HalfX * 2f / Tile), half = (int)Math.Round(HalfZ / Tile);
            for (int j = 0; j < half; j++)
            {
                float z = -HalfZ + (j + 0.5f) * Tile;
                bool Filled(int i)
                {
                    float x = -HalfX + (i + 0.5f) * Tile;
                    foreach (var t in taken) if (x > t.x0 && x < t.x1 && z > t.z0 && z < t.z1) return false;
                    return OpenPart(Open, x, z) < OpenShare;
                }
                int run = 0;
                for (int i = 0; i < cols;)
                {
                    if (!Filled(i)) { i++; continue; }
                    string style = StyleAt(-HalfX + (i + 0.5f) * Tile, z);
                    int k = i + 1;
                    while (k < cols && k - i < MaxRun && Filled(k) && StyleAt(-HalfX + (k + 0.5f) * Tile, z) == style) k++;
                    float sx = (k - i) * Tile;
                    Pair(m, "Jungle" + j + "_" + (run++), BlockKind.Wall, -HalfX + i * Tile + sx * 0.5f, z, sx, FillHeight, Tile, 0f, style);
                    i = k;
                }
            }

            // ---- Floor and outer walls ----
            m.blocks.Add(new MapBlock("Ground", BlockKind.Ground, new Vec3(0f, -0.5f, 0f), new Vec3(HalfX * 2f, 1f, HalfZ * 2f)));
            m.blocks.Add(Box("OuterWallEast", BlockKind.Wall, HalfX + 0.25f, 0f, 0.5f, OuterHeight, HalfZ * 2f + 1f, 0f, "rocks"));
            m.blocks.Add(Box("OuterWallWest", BlockKind.Wall, -HalfX - 0.25f, 0f, 0.5f, OuterHeight, HalfZ * 2f + 1f, 0f, "rocks"));
            Pair(m, "OuterWallEnd", BlockKind.Wall, 0f, -HalfZ - 0.25f, HalfX * 2f + 1f, OuterHeight, 0.5f);

            // ---- Bases: spawns behind a screen wall, the Core, the side gate ----
            for (int s = -2; s <= 2; s++)
            {
                var spot = new SpawnPoint(2f * s, 0f, -82f, 0f);
                m.spawnsA.Add(spot);
                m.spawnsB.Add(MapDef.Mirror(spot));
            }
            Pair(m, "SpawnPad", BlockKind.Decal, 0f, -82f, 11f, 0.02f, 3f);
            Pair(m, "SpawnScreen", BlockKind.Wall, 0f, -79f, 13f, 4f, 1f);
            Bastion(m, BastionTier.Core, B(-73f, 0f));
            Pair(m, "BaseLowNorth", BlockKind.LowCover, -9f, -66f, 3f, CoverHeight, 0.5f);
            Pair(m, "BaseLowSouth", BlockKind.LowCover, 9f, -66f, 3f, CoverHeight, 0.5f);
            Pair(m, "SideGate", BlockKind.Shutter, 16f, -73f, 1f, 4f, 6f, 0f, "", ShiftRole.RemovedOnShift);
            Gate(m, "SideGate", 16f, -73f, false);

            // ---- The lane: Forward Bastion, temple gate, and cover ----
            Bastion(m, BastionTier.Forward, B(-37f, 5f));
            Gate(m, "TempleGate", -14f, -35f, true);
            Pair(m, "TempleRuin", BlockKind.Wall, -12f, -26f, 2f, 3f, 8f, 0f, "templeruin");
            // The blueprint's pieces. It gives the two low walls by mid a half turn; here each side gets both,
            // turned across the lane so they cover you from fire along it.
            Pair(m, "LaneCrate", BlockKind.Crate, -7.25f, -52f, 1.5f, 1.5f, 1.5f);
            Pair(m, "LaneStack", BlockKind.Crate, 7f, -53f, 1.6f, TallCover, 2f);
            Pair(m, "LaneRock", BlockKind.LowCover, 7.5f, -24f, 2f, CoverHeight, 2f, 0f, "rocks");
            Pair(m, "MidLowNorth", BlockKind.LowCover, -5f, -13f, 3f, CoverHeight, 0.5f);
            Pair(m, "MidLowSouth", BlockKind.LowCover, 5f, -13f, 3f, CoverHeight, 0.5f);
            // Ours. The lane is dead straight, so without these you could see and shoot from base to base. Two long rocks
            // reach in from the edges, one from each side, and the tall pieces between them close the slanted looks:
            // nobody on the lane sees more than about 60 m along it. Waves walk round them all.
            Pair(m, "EdgeRockNorth", BlockKind.Wall, -5.75f, -21f, 6.5f, TallCover, 1.5f, 0f, "rocks");
            Pair(m, "EdgeRockSouth", BlockKind.Wall, 5.25f, -28f, 7.5f, TallCover, 1.5f, 0f, "rocks");
            Pair(m, "LaneWallMid", BlockKind.Wall, -0.5f, -16.5f, 4f, TallCover, 1.5f, 0f, "rocks");
            Pair(m, "LaneWallForward", BlockKind.Wall, 2f, -36f, 4f, TallCover, 1f, 0f, "rocks");
            Pair(m, "LaneRockBase", BlockKind.Wall, 1f, -49f, 2.5f, TallCover, 2.5f, 0f, "rocks");
            Pair(m, "LaneStackBase", BlockKind.Crate, -2f, -54f, 1.6f, TallCover, 1.6f);
            Pair(m, "LaneStackForward", BlockKind.Crate, -1.5f, -31.5f, 2f, TallCover, 2f);
            Pair(m, "LaneStackMiddle", BlockKind.Crate, 2f, -22f, 2f, TallCover, 2f);
            Pair(m, "MidStack", BlockKind.Crate, 5f, -7f, 1.6f, TallCover, 1.6f);
            Pair(m, "MidRock", BlockKind.LowCover, -6.5f, -6.5f, 2f, CoverHeight, 2f, 0f, "rocks");

            // Practice dummies stand on the lane just past the middle on B's side, facing A's half.
            m.dummies.Add(new SpawnPoint(-2f, 0f, 6f, 180f));
            m.dummies.Add(new SpawnPoint(2f, 0f, 8f, 180f));
            m.dummies.Add(new SpawnPoint(0f, 0f, 11f, 180f));

            // ---- Camps: six. Guards stand on the blueprint's spots; the damage camp keeps our Mossback and its two
            // Thornbacks (the blueprint has the Mossback alone). ----
            m.camps.Add(Camp("Juggernaut", CampKind.Juggernaut, B(0f, 35f), B(0f, 35f)));
            m.camps.Add(Camp("Speed", CampKind.Speed, B(0f, -41f), B(-2f, -41f), B(0f, -40f), B(2f, -41f)));
            CampPair(m, "Experience", CampKind.Experience, B(-45f, 32f), B(-43f, 32f), B(-45f, 33f), B(-47f, 32f));
            CampPair(m, "Damage", CampKind.Damage, B(-38f, -30f), B(-38f, -30f), B(-40.5f, -28.5f), B(-35.5f, -28.5f));

            // Things to fight round in the clearings.
            Pair(m, "PitRuin", BlockKind.Wall, -45f, -8f, 1.5f, 3f, 7f, 0f, "templeruin");
            Pair(m, "PitLow", BlockKind.LowCover, -27f, -7f, 2f, CoverHeight, 2f, 0f, "rocks");
            Pair(m, "ExperienceRock", BlockKind.Wall, -37f, -49f, 2f, 2.4f, 2f, 0f, "rocks");
            Pair(m, "DamageRock", BlockKind.Wall, 25.5f, -42f, 2f, 2.4f, 2f, 0f, "rocks");
            Pair(m, "DamageLow", BlockKind.LowCover, 25f, -33.5f, 2f, CoverHeight, 2f, 0f, "rocks");
            Pair(m, "PondRock", BlockKind.LowCover, 47f, -4.5f, 2f, CoverHeight, 2f, 0f, "rocks");
            Pair(m, "PondRockNear", BlockKind.LowCover, 34.5f, -4f, 2f, CoverHeight, 2f, 0f, "rocks");

            // ---- Launch pads: from the far corner of the south jungle over the trees to the path below the base ----
            var pad = new LaunchPad("LaunchA", TeamId.A, B(-62f, -39f), B(-53f, -16f), 12f, 2f, 1.5f);
            m.launchPads.Add(pad);
            m.launchPads.Add(new LaunchPad("LaunchB", TeamId.B, MapDef.Mirror(pad.center), MapDef.Mirror(pad.landing), pad.apexHeight, pad.seconds, pad.radius));

            // ---- Ways into a base: the lane mouth, and the side gate once it is open ----
            foreach (var team in new[] { TeamId.A, TeamId.B })
            {
                float s = team == TeamId.A ? -1f : 1f;
                m.entrances.Add(new MapEntrance { name = "LaneMouth" + team, team = team, position = new Vec3(0f, 0f, 58f * s), halfWidth = LaneWidth * 0.5f });
            }

            // ---- The bases as zones. Overrun doesn't play on them, but the match rules want a zone set on every map. ----
            m.zones.Add(new MapZone { id = new ZoneId(Breakwater.BaseA), set = "bases", label = "Base A", center = B(-65f, 0f), radius = 4.5f, startOwner = TeamId.A });
            m.zones.Add(new MapZone { id = new ZoneId(Breakwater.BaseB), set = "bases", label = "Base B", center = B(65f, 0f), radius = 4.5f, startOwner = TeamId.B });

            // ---- Art: the temple quarter round the boss pit, and painted floors ----
            m.artRegions.Add(new ArtRegion("jungle_temple", B(0f, 53f).x, -19f, B(0f, 17f).x, 19f));
            m.floors.Add(new ArtFloor("court", B(0f, 0f), 11f));
            m.floors.Add(new ArtFloor("pit", B(0f, 35f), 16f));
            m.floors.Add(new ArtFloor("pond", B(0f, -41f), 10f));
            foreach (float s in new[] { -1f, 1f }) m.floors.Add(new ArtFloor("court", new Vec3(0f, 0f, 73f * s), 15f));
            return m;
        }

        // ---- Helpers ----

        /// <summary>How much of the wall tile centred on (x, z) is open ground, 0 to 1.</summary>
        static float OpenPart(Func<float, float, bool> open, float x, float z)
        {
            const int n = 8;
            int hits = 0;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (open(x + ((i + 0.5f) / n - 0.5f) * Tile, z + ((j + 0.5f) / n - 0.5f) * Tile)) hits++;
            return hits / (float)(n * n);
        }

        /// <summary>Rocks round the boss pit, the middle of the lane, the pond and the gates; tree line elsewhere (art only).</summary>
        static string StyleAt(float x, float z)
        {
            float Near(Vec3 p) => (float)Math.Sqrt((x - p.x) * (x - p.x) + (z - p.z) * (z - p.z));
            bool rocks = Near(B(0f, 35f)) < 21f || Near(B(0f, 0f)) < 17f || Near(B(0f, -41f)) < 14f
                || Near(B(-35f, 15f)) < 8f || Near(B(-73f, -16f)) < 8f || Near(B(-45f, -9f)) < 5f;
            return rocks ? "rocks" : "treeline";
        }

        static void Route(MapDef m, string name, RouteKind kind, float width, bool mirrorTail, params Vec3[] half)
        {
            var r = new MapRoute { name = name, kind = kind, width = width };
            r.points.AddRange(half);
            if (mirrorTail)
                for (int i = half.Length - 2; i >= 0; i--) r.points.Add(MapDef.Mirror(half[i]));
            m.routes.Add(r);
            m.paths.Add(new ArtPath("trail", width, r.points.ToArray()));
        }

        static void PairRoute(MapDef m, string name, RouteKind kind, float width, params Vec3[] pts)
        {
            Route(m, name + "A", kind, width, false, pts);
            Route(m, name + "B", kind, width, false, Array.ConvertAll(pts, MapDef.Mirror));
        }

        static void Bastion(MapDef m, BastionTier tier, Vec3 at)
        {
            m.bastions.Add(new MapBastion { team = TeamId.A, tier = tier, position = at, radius = 2.5f });
            m.bastions.Add(new MapBastion { team = TeamId.B, tier = tier, position = MapDef.Mirror(at), radius = 2.5f });
        }

        static CampDef Camp(string id, CampKind kind, Vec3 pad, params Vec3[] guards)
        {
            var c = new CampDef { id = id, kind = kind, pad = pad, padRadius = 4f };
            c.guardSpots.AddRange(guards);
            return c;
        }

        static void CampPair(MapDef m, string id, CampKind kind, Vec3 pad, params Vec3[] guards)
        {
            var a = Camp(id + "A", kind, pad, guards);
            a.half = TeamId.A;
            var b = Camp(id + "B", kind, MapDef.Mirror(pad), Array.ConvertAll(guards, MapDef.Mirror));
            b.half = TeamId.B;
            m.camps.Add(a);
            m.camps.Add(b);
        }

        /// <summary>
        /// The modelled temple gate and its mirror twin: a 6 m opening, 4 m clear under the lintel, a 2 m jamb
        /// each side. <paramref name="deep"/>: 2 m deep, filling the wall tiles it stands in; else 1 m, for a gate with a shutter.
        /// </summary>
        static void Gate(MapDef m, string name, float x, float z, bool deep)
        {
            float d = deep ? 2f : 1f;
            Pair(m, name + "Lintel", BlockKind.Wall, x, z, d, FillHeight - 4f, 6f, 4f, "templegate");
            Pair(m, name + "JambLow", BlockKind.Wall, x, z - 4f, d, FillHeight, 2f, 0f, "templegate_jamb");
            Pair(m, name + "JambHigh", BlockKind.Wall, x, z + 4f, d, FillHeight, 2f, 0f, "templegate_jamb");
        }

        static MapBlock Box(string name, BlockKind kind, float x, float z, float sx, float sy, float sz, float bottom = 0f, string style = "", ShiftRole shift = ShiftRole.None) =>
            new MapBlock(name, kind, new Vec3(x, bottom + sy * 0.5f, z), new Vec3(sx, sy, sz), shift) { style = style };

        /// <summary>A piece in team A's half and its mirror twin, named ...A and ...B.</summary>
        static void Pair(MapDef m, string name, BlockKind kind, float x, float z, float sx, float sy, float sz, float bottom = 0f, string style = "", ShiftRole shift = ShiftRole.None)
        {
            var a = Box(name + "A", kind, x, z, sx, sy, sz, bottom, style, shift);
            m.blocks.Add(a);
            m.blocks.Add(MapDef.Mirror(a, name + "B"));
        }
    }
}

using System;
using System.Collections.Generic;
using DuckAndCover.Core;

/// <summary>Walls and cover standing side by side should not look alike, and varying them must not move them out of their boxes.</summary>
static class PieceVarietyTests
{
    [Test]
    static void NeighboursNeverShareModelAndPaint()
    {
        // Four walls side by side in depth and thirty long, the way the jungle stacks them.
        for (int seed = 0; seed < 20; seed++)
        {
            var variety = new PieceVariety(seed);
            var looks = new PieceLook[4, 30];
            for (int row = 0; row < 4; row++)
                for (int i = 0; i < 30; i++)
                    looks[row, i] = variety.Next("hedge", i * 4f, row * 2f, 3, 3, 4, false);
            for (int row = 0; row < 4; row++)
                for (int i = 0; i < 30; i++)
                {
                    if (i > 0) Check.False(Same(looks[row, i], looks[row, i - 1]), "seed " + seed + " row " + row + " wall " + i + " matches the one before it");
                    if (row > 0) Check.False(Same(looks[row, i], looks[row - 1, i]), "seed " + seed + " row " + row + " wall " + i + " matches the one behind it");
                }
        }
    }

    static bool Same(PieceLook a, PieceLook b) => a.shape == b.shape && a.coat == b.coat;

    [Test]
    static void OneModelStillDiffersFromItsNeighbour()
    {
        // The pieces with a single model and paint still turn, mirror or bend differently.
        var variety = new PieceVariety(5);
        var last = variety.Next("ruin", 0f, 0f, 1, 1, 4, false);
        for (int i = 1; i < 40; i++)
        {
            var look = variety.Next("ruin", i * 3f, 0f, 1, 1, 4, false);
            Check.True(look.turn != last.turn || look.mirror != last.mirror || look.bend != last.bend, "piece " + i + " stands like the one before it");
            Check.True(look.turn == 0 || look.turn == 2, "a long piece only turns end for end");
            last = look;
        }
    }

    [Test]
    static void VarietyIsTheSameOnEveryMachine()
    {
        PieceVariety a = new PieceVariety(11), b = new PieceVariety(11), other = new PieceVariety(12);
        int differs = 0;
        for (int i = 0; i < 60; i++)
        {
            var one = a.Next("rock", i * 2f, i % 3, 3, 3, 4, true);
            Check.Equal(one, b.Next("rock", i * 2f, i % 3, 3, 3, 4, true), "piece " + i);
            if (!Same(one, other.Next("rock", i * 2f, i % 3, 3, 3, 4, true))) differs++;
        }
        Check.True(differs > 10, "another seed gives another map");
    }

    [Test]
    static void EveryModelAndPaintGetsUsed()
    {
        var variety = new PieceVariety(3);
        var count = new Dictionary<int, int>();
        for (int i = 0; i < 90; i++)
        {
            var look = variety.Next("wall", (i % 10) * 6f, (i / 10) * 6f, 3, 3, 4, false);
            int key = look.shape * 3 + look.coat;
            count[key] = (count.TryGetValue(key, out int n) ? n : 0) + 1;
        }
        Check.Equal(9, count.Count, "kinds of wall in use");
        foreach (var n in count.Values) Check.True(n >= 5 && n <= 16, "each kind is used about as often: " + n);
    }

    [Test]
    static void BendingStaysInTheBox()
    {
        var half = new Vec3(2f, 6.5f, 1f);
        for (int bend = 0; bend < 4; bend++)
            for (int x = -20; x <= 20; x++)
                for (int y = 0; y <= 20; y++)
                    for (int z = -10; z <= 10; z++)
                    {
                        var p = new Vec3(x / 10f, 6.5f * y / 20f, z / 10f);
                        var q = PieceVariety.Bend(p, half, bend, 1f);
                        Check.True(Math.Abs(q.x) <= 2.0001f && Math.Abs(q.z) <= 1.0001f && q.y >= -0.0001f && q.y <= 6.5001f, "bend " + bend + " leaves the box at " + p.x + " " + p.y + " " + p.z);
                        if (bend == 0) Check.Equal(p, q, "bend 0 changes nothing");
                        if (y == 0) Check.Near(0f, q.y, "the foot stays on the floor");
                        if (y == 20) Check.True(q.y >= 6.5f * 0.954f, "the top sinks by at most 4.5%");
                        if (Math.Abs(x) == 20) Check.Near(p.x, q.x, "the ends stay where runs join");
                        if (Math.Abs(z) == 10) Check.True(Math.Abs(q.z) >= 0.9399f, "the faces draw in by at most 6%");
                        // No folds: the next point along each axis stays the next point.
                        Check.True(PieceVariety.Bend(p + new Vec3(0.01f, 0f, 0f), half, bend, 1f).x > q.x, "no fold along the length");
                        Check.True(PieceVariety.Bend(p + new Vec3(0f, 0.01f, 0f), half, bend, 1f).y > q.y, "no fold upwards");
                    }
    }
}

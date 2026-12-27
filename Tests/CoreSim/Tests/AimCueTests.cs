using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using DuckAndCover.Core;
using static HeroHarness;

/// <summary>
/// The reticle's cues (<see cref="AimCues"/>) say the same as the rules: at many spots around the player, a cue is on
/// exactly when the swing or ability used there reaches the enemy or teammate.
/// </summary>
static class AimCueTests
{
    const int Spots = 160;

    /// <summary>Spots around a player at the origin, thickest around the edge of a reach, with the aim a little off the one standing there.</summary>
    static void Around(HeroHarness h, int other, float reach, string what, Func<Vec3, bool> cue, Func<Vec3, bool> lands, int slips = 0)
    {
        var random = new Random(7);
        int on = 0, off = 0, wrong = 0;
        string first = "";
        for (int i = 0; i < Spots; i++)
        {
            double around = (random.NextDouble() - 0.5) * Math.PI, far = reach * (0.4 + 0.9 * random.NextDouble());
            h.Place(A1, 0f, 0f);
            h.Place(other, (float)(Math.Sin(around) * far), (float)(Math.Cos(around) * far));
            // Far enough that nothing from the last spot still runs.
            h.Run(1.2f);
            h.Place(A1, 0f, 0f);
            h.Place(other, (float)(Math.Sin(around) * far), (float)(Math.Cos(around) * far));
            h.Tick();
            Vec3 at = h.ChestOf(other) - h.Eye(A1);
            var aim = i % 2 == 0 ? Vec3.Forward : (at.Normalized + new Vec3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, 0f) * Math.Min(0.4f, 3f / reach)).Normalized;
            bool said = cue(aim), did = lands(aim);
            if (said != did && wrong++ == 0) first = ", first at spot " + i + " (" + far.ToString("0.00") + " m): the cue says " + said + ", the rules " + did;
            if (did) on++; else off++;
        }
        Check.True(wrong <= slips, what + ": the cue and the rules differ at " + wrong + " of " + Spots + " spots" + first);
        Check.True(on >= 10 && off >= 10, what + ": tried spots on both sides of the edge (" + on + " in, " + off + " out)");
    }

    static void Ability(string hero, string other, int who, string abilityId)
    {
        var h = who == A2 ? new HeroHarness(new System.Collections.Generic.Dictionary<int, string> { [A1] = hero, [A2] = other }) : With(A1, hero, who, other);
        var t = h.ResolvedDef(A1, abilityId).def.targeting;
        int slot = h.Unit(A1).slots.FindIndex(s => s.abilityId == abilityId);
        Around(h, who, t.range + t.radius, abilityId,
            aim =>
            {
                float clear = t.range;
                var body = h.M(who).Pose(true);
                if (t.shape == Shapes.Sphere && Hitboxes.Raycast(h.R, body, h.Eye(A1), aim, clear, out float hit, out _)) clear = hit;
                return AimCues.Reaches(h.R, t, t.radius * h.Stat(A1, StatIds.AbilityRadius), h.Eye(A1), aim, clear, body);
            },
            aim =>
            {
                var s = h.Unit(A1).slots[slot];
                s.charges = 1;
                s.rechargeLeft = 0f;
                h.Unit(who).health = h.Combat.Damage.MaxHealth(who);
                h.Unit(who).statuses.Clear();
                h.Forget();
                h.Use(A1, slot, aim);
                h.Run(1f); // a wind-up and a flight take a moment
                return h.Of<DamagedEvent>().Any(e => e.targetId == who && e.attackerId == A1) || h.Of<StatusAppliedEvent>().Any(e => e.targetId == who && e.sourceId == A1);
            },
            // Something in flight is checked tick by tick on the host, so its very edge can fall either way.
            t.shape == Shapes.Arc || t.shape == Shapes.Sphere ? 0 : 5);
    }

    [Test]
    static void InReachMeansTheAxeLands()
    {
        var h = With(A1, "warchief", B1, "bulwark");
        var axe = h.Combat.Weapons.Library.Weapon("greataxe");
        Around(h, B1, axe.range, "the axe",
            aim => AimCues.Sweeps(h.R, h.Eye(A1), aim, h.M(B1).Pose(true), axe.range * h.Stat(A1, StatIds.WeaponRange), axe.arcDegrees),
            aim =>
            {
                h.Unit(B1).health = h.Combat.Damage.MaxHealth(B1);
                h.Forget();
                Check.True(h.FireAt(A1, h.Eye(A1) + aim * 2f).IsAccepted, "swing");
                h.Run(0.6f); // a swing may take a moment to land
                var swung = h.Last<MeleeSwungEvent>();
                return swung != null && swung.hitIds.Contains(B1);
            });
    }

    [Test]
    static void KnifeRangeMeansTheKnifeLands() => Ability("skulk", "bulwark", B1, "skulk_knife");

    [Test]
    static void ClawRangeMeansTheClawCatches() => Ability("vampire", "bulwark", B1, "vampire_grasp");

    [Test]
    static void FrenzyTargetMeansTheTeammateGetsIt() => Ability("bolete", "lancer", A2, "bolete_frenzy");

    [Test]
    static void TheCannonsRingShowsWhereItsPelletsGo()
    {
        const float fieldOfView = 78f; // MapScene's camera, seen from top to bottom
        var shotgun = StarterWeapons.Library().Weapon("shotgun");
        string file = Path.Combine(Repo.Root, "Assets", "DuckAndCover", "Data", "Resources", "Hud", "Reticles", "bulwark.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        var dots = doc.RootElement.EnumerateArray().First(r => r.GetProperty("state").GetString() == "normal").GetProperty("shapes").EnumerateArray()
            .Where(s => s.GetProperty("type").GetString() == "dot").Select(s => (x: s.GetProperty("x").GetSingle(), y: s.GetProperty("y").GetSingle())).ToList();
        Check.Equal(shotgun.pellets - 1, dots.Count, "a dot for every pellet but the middle one");
        double pixels = 540.0 / Math.Tan(fieldOfView * Math.PI / 360.0);
        for (int i = 1; i < shotgun.pellets; i++)
        {
            Vec3 d = SpreadPattern.Direction(Vec3.Forward, i, shotgun.pellets, shotgun.spreadDegrees);
            double x = d.x / d.z * pixels, y = d.y / d.z * pixels;
            Check.True(dots.Any(p => Math.Abs(p.x - x) < 2.0 && Math.Abs(p.y - y) < 2.0), "pellet " + i + " lands on a dot (" + x.ToString("0.0") + ", " + y.ToString("0.0") + ")");
        }
    }
}

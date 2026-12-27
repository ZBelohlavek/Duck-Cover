using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>The HUD's drawn art (Data/Resources/Hud): every ability has an icon and every reticle file can be drawn.</summary>
static class HudArtTests
{
    static string HudDir => Path.Combine(Repo.Root, "Assets", "DuckAndCover", "Data", "Resources", "Hud");
    static string ReticlesDir => Path.Combine(HudDir, "Reticles");

    static readonly string[] Confirms = { "hit", "head_hit", "kill" };

    /// <summary>"sight" is the aim view's mark: kept from the design sheet, drawn by nothing until a hero can aim.</summary>
    static readonly string[] States = { "normal", "on_enemy", "marked", "sight", "hit", "head_hit", "kill",
                                       "shield_up", "healing_rounds", "wounded_ally", "cloaked", "ambush", "in_reach", "knife_range", "claw_range", "frenzy_target" };

    static readonly Dictionary<string, string[]> ShapeKeys = new()
    {
        ["dot"] = new[] { "x", "y", "radius" },
        ["line"] = new[] { "x1", "y1", "x2", "y2", "width" },
        ["arc"] = new[] { "x", "y", "radius", "width", "from", "to" },
        ["polygon"] = new[] { "points" },
    };

    static IEnumerable<string> HeroIds() =>
        Directory.GetFiles(ProgressionHarness.HeroesDir, "*.json").Select(f => ProgressionHarness.LoadHero(f).id);

    [Test]
    static void EveryHeroAbilityHasAHudIcon()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(HudDir, "icons.json")));
        var icons = doc.RootElement.GetProperty("icons").EnumerateArray().ToList();
        var ids = icons.Select(i => i.GetProperty("id").GetString()).ToList();
        Check.Equal(ids.Count, ids.Distinct().Count(), "each ability has one icon");
        foreach (var icon in icons)
            Check.True(Regex.IsMatch(icon.GetProperty("path").GetString(), @"^M[-+0-9.,\sMLHVQCZ]+$"),
                       icon.GetProperty("id").GetString() + "'s path uses only the commands GlyphPath reads");

        foreach (var file in Directory.GetFiles(ProgressionHarness.HeroesDir, "*.json"))
        {
            var hero = ProgressionHarness.LoadHero(file);
            if (hero.id == "test_hero") continue;
            foreach (var ability in hero.abilities.Concat(new[] { hero.ultimateId, hero.passiveId }).Where(a => !string.IsNullOrEmpty(a)))
                Check.True(ids.Contains(ability), hero.id + "'s " + ability + " has an icon in Hud/icons.json");
        }
    }

    [Test]
    static void ReticleFilesCanBeDrawn()
    {
        var heroes = HeroIds().Append("shared").ToList();
        var seen = new HashSet<string>();
        foreach (var file in Directory.GetFiles(ReticlesDir, "*.json"))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            foreach (var reticle in doc.RootElement.EnumerateArray())
            {
                string hero = reticle.GetProperty("hero").GetString(), state = reticle.GetProperty("state").GetString();
                string where = Path.GetFileName(file) + " " + hero + "/" + state;
                Check.True(heroes.Contains(hero), where + ": the hero exists");
                Check.True(States.Contains(state), where + ": the state is one the HUD knows");
                Check.True(seen.Add(hero + "/" + state), where + ": is defined once");
                foreach (var shape in reticle.GetProperty("shapes").EnumerateArray())
                {
                    string type = shape.GetProperty("type").GetString();
                    Check.True(ShapeKeys.ContainsKey(type), where + ": shape type " + type + " can be drawn");
                    if (!ShapeKeys.TryGetValue(type, out var keys)) continue;
                    foreach (string key in keys) Check.True(shape.TryGetProperty(key, out _), where + ": a " + type + " has " + key);
                    if (shape.TryGetProperty("color", out var color))
                        Check.True(Regex.IsMatch(color.GetString(), "^#[0-9A-Fa-f]{6}$"), where + ": colours are #RRGGBB");
                }
            }
        }
        foreach (string state in Confirms.Append("normal")) Check.True(seen.Contains("shared/" + state), "shared.json has " + state + " for heroes without their own");
        foreach (string hero in seen.Select(s => s.Split('/')[0]).Distinct())
            Check.True(seen.Contains(hero + "/normal"), hero + " has a normal state for the others to fall back to");
        foreach (string hero in heroes.Where(h => h != "test_hero" && h != "shared"))
            foreach (string state in Confirms.Concat(new[] { "normal", "on_enemy" })) Check.True(seen.Contains(hero + "/" + state), hero + " has their own " + state);
    }
}

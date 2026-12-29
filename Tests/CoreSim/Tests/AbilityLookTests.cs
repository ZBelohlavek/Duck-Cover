using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>
/// Data/Resources/AbilityFx/looks.json: everything a hero can cast, place or give someone has a look, and
/// every look names a style, badge and model that Game/Abilities can draw.
/// </summary>
static class AbilityLookTests
{
    static string Assets => Path.Combine(Repo.Root, "Assets", "DuckAndCover");
    static string Data => Path.Combine(Assets, "Data", "Resources");
    static string Code(string file) => File.ReadAllText(Path.Combine(Assets, "Scripts", "Game", "Abilities", file));

    static List<JsonElement> Looks(string list)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Data, "AbilityFx", "looks.json")));
        return doc.RootElement.GetProperty(list).EnumerateArray().Select(e => e.Clone()).ToList();
    }

    static string Text(JsonElement e, string key) => e.GetProperty(key).GetString();

    static HashSet<string> Cases(string file) =>
        new HashSet<string>(Regex.Matches(Code(file), "case \"(\\w+)\"").Select(m => m.Groups[1].Value));

    /// <summary>Ids of one kind in the heroes' ability files (not the test hero's).</summary>
    static IEnumerable<string> HeroData(string list)
    {
        foreach (var file in Directory.GetFiles(Path.Combine(Data, "Abilities"), "*.json").Where(f => !Path.GetFileName(f).StartsWith("test_")))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            if (!doc.RootElement.TryGetProperty(list, out var items)) continue;
            foreach (var e in items.EnumerateArray()) yield return e.GetProperty("id").GetString();
        }
    }

    [Test]
    static void EverythingAHeroDoesHasALook()
    {
        foreach (var list in new[] { "abilities", "objects", "statuses" })
        {
            var ids = Looks(list).Select(e => Text(e, "id")).ToList();
            Check.Equal(ids.Count, ids.Distinct().Count(), list + " are each listed once");
            var inData = HeroData(list).ToList();
            Check.True(inData.Count > 0, "heroes have " + list);
            foreach (var id in inData) Check.True(ids.Contains(id), "a look for " + id + " in looks.json (" + list + ")");
        }
    }

    [Test]
    static void EveryLookNamesThingsTheGameCanDraw()
    {
        var shapes = Regex.Match(Code("FxShapes.cs"), @"enum FxShape\s*\{([^}]*)\}").Groups[1].Value.Split(',').Select(s => s.Trim()).ToHashSet();
        var casts = Cases("AbilityCasts.cs");
        var objects = Cases("AbilityObjects.cs");
        var bodies = Cases("HeroStates.cs");
        foreach (var e in Looks("abilities")) Check.True(casts.Contains(Text(e, "style")), Text(e, "id") + ": style '" + Text(e, "style") + "' is drawn by AbilityCasts");
        foreach (var e in Looks("objects")) Check.True(objects.Contains(Text(e, "style")), Text(e, "id") + ": style '" + Text(e, "style") + "' is drawn by AbilityObjects");
        foreach (var e in Looks("statuses"))
        {
            string id = Text(e, "id"), icon = Text(e, "icon"), body = Text(e, "body");
            Check.True(icon == "" || shapes.Contains(icon), id + ": badge '" + icon + "' is a shape");
            Check.True(body == "" || bodies.Contains(body), id + ": body effect '" + body + "' is drawn by HeroStates");
            Convert.ToInt32(Text(e, "color"), 16);
        }
        foreach (var e in Looks("abilities").Concat(Looks("objects")))
        {
            Convert.ToInt32(Text(e, "color"), 16);
            Convert.ToInt32(Text(e, "accent"), 16);
            string prop = Text(e, "prop");
            if (prop == "") continue;
            foreach (var end in new[] { ".bytes", ".bytes.meta", "_c.jpg", "_c.jpg.meta" })
                Check.True(File.Exists(Path.Combine(Data, "EnvArt", prop + end)), prop + end + " exists");
        }
    }
}

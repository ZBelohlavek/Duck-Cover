using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using DuckAndCover.Core;

/// <summary>
/// The weapon art in Data/Resources/HeroWeapons: every weapon a hero carries has a model, textures and
/// effects, and the binary files read back whole in the order Game/Weapons/HeroWeaponArt reads them.
/// </summary>
static class WeaponArtTests
{
    static string Dir => Path.Combine(Repo.Root, "Assets", "DuckAndCover", "Data", "Resources", "HeroWeapons");

    static readonly string[] Sprites = { "soft", "star", "spark", "puff", "ring", "plus", "splat", "beam" };

    [Test]
    static void EveryHeroWeaponHasALook()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Dir, "fx.json")));
        var effects = new HashSet<string>();
        foreach (var e in doc.RootElement.GetProperty("effects").EnumerateArray())
        {
            string id = e.GetProperty("id").GetString();
            Check.True(effects.Add(id), id + " is defined once");
            foreach (var emit in e.GetProperty("emits").EnumerateArray())
            {
                Check.True(Sprites.Contains(emit.GetProperty("sprite").GetString()), id + " uses a known sprite");
                Check.True(emit.GetProperty("life").GetSingle() <= 1f, id + " is over within a second");
                Convert.ToInt32(emit.GetProperty("color").GetString(), 16);
                Convert.ToInt32(emit.GetProperty("to").GetString(), 16);
            }
        }
        Check.True(effects.Contains("body_hit"), "the hit on a body");

        var looks = doc.RootElement.GetProperty("looks").EnumerateArray().ToList();
        foreach (var look in looks)
        {
            string id = look.GetProperty("id").GetString(), art = look.GetProperty("art").GetString();
            foreach (var key in new[] { "flash", "hit", "trail" })
            {
                string named = look.GetProperty(key).GetString();
                Check.True(named == "" || effects.Contains(named), id + " " + key + " '" + named + "' exists");
            }
            foreach (var end in new[] { ".bytes", "_c.jpg", "_n.jpg" })
                Check.True(File.Exists(Path.Combine(Dir, art + end)) && File.Exists(Path.Combine(Dir, art + end + ".meta")), art + end + " and its meta file");
            var beam = look.GetProperty("beam");
            if (beam.GetProperty("speed").GetSingle() > 0f)
                Check.True(beam.GetProperty("width").GetSingle() > 0f && beam.GetProperty("trace").GetSingle() >= 0.1f, id + " shows where its shots go");
            Check.Equal(3, look.GetProperty("hold").GetArrayLength(), id + " hold");
            Check.Equal(3, look.GetProperty("tilt").GetArrayLength(), id + " tilt");
        }
        foreach (var weapon in StarterWeapons.File().loadouts.SelectMany(l => l.weapons).Distinct())
            Check.True(looks.Any(l => l.GetProperty("weapon").GetString() == weapon), "a look for " + weapon);
    }

    [Test]
    static void TheModelsReadBackWhole()
    {
        var weapons = StarterWeapons.Library();
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Dir, "fx.json")));
        foreach (var look in doc.RootElement.GetProperty("looks").EnumerateArray())
        {
            string id = look.GetProperty("art").GetString(), model = look.GetProperty("model").GetString();
            using var r = new BinaryReader(new MemoryStream(File.ReadAllBytes(Path.Combine(Dir, id + ".bytes"))));
            Check.Equal("DCW1", Encoding.ASCII.GetString(r.ReadBytes(4)), id + " format");
            int vertices = r.ReadInt32(), triangles = r.ReadInt32();
            Check.True(vertices > 0 && vertices < 65000, id + " fits a 16-bit mesh, has " + vertices + " vertices");
            int widest = 0;
            bool finite = true, weighted = true;
            for (int i = 0; i < vertices; i++)
            {
                for (int k = 0; k < 8; k++) finite &= float.IsFinite(r.ReadSingle());
                var bone = r.ReadBytes(4);
                var weight = r.ReadBytes(4);
                widest = Math.Max(widest, bone.Max());
                weighted &= weight.Sum(w => (int)w) == 255;
            }
            Check.True(finite, id + " has no broken numbers");
            Check.True(weighted, id + " weights add up");
            bool inside = true;
            for (int i = 0; i < triangles * 3; i++) { int v = r.ReadInt32(); inside &= v >= 0 && v < vertices; }
            Check.True(inside, id + " triangles point at its vertices");
            int bones = r.ReadInt32();
            Check.True(widest < bones, id + " weights name its bones");
            for (int i = 0; i < bones; i++) { Name(r); r.ReadBytes(12); }
            var sockets = new List<string>();
            int socketCount = r.ReadInt32();
            for (int i = 0; i < socketCount; i++) { sockets.Add(Name(r)); r.ReadBytes(28); }
            Check.True(sockets.Contains("Muzzle"), id + " says where shots leave");
            if (look.GetProperty("sweepAlpha").GetSingle() > 0f) Check.True(sockets.Contains("Tip") && sockets.Contains("Base"), id + " says where its blade is");
            r.ReadBytes(48);
            var parts = new List<string>();
            int partCount = r.ReadInt32();
            for (int i = 0; i < partCount; i++) { parts.Add(Name(r)); r.ReadBytes(4 * r.ReadInt32()); }
            Check.True(parts.Contains("gun"), id + " has a weapon for the body");
            Check.True(model == "" || model == "dart" || parts.Contains(model), id + " has the part that flies");
            var clips = new List<string>();
            int clipCount = r.ReadInt32();
            for (int i = 0; i < clipCount; i++)
            {
                clips.Add(Name(r));
                float seconds = r.ReadSingle();
                Check.True(seconds > 0f, id + " clip length");
                // WeaponView leaves the first swing at 1.01 s for a carry home; the leap slams down 0.8 s in.
                if (id == "warchief" && (clips[i] == "fire" || clips[i] == "fire2" || clips[i] == "fire3")) Check.True(seconds > 1.01f, "the axe is still moving when the next swing is due");
                if (id == "warchief" && clips[i] == "leap") Check.True(seconds > 0.8f, "the leap goes on past its slam");
                int frames = r.ReadInt32();
                Check.True(frames >= 2, id + " clip frames");
                Check.Equal(frames * bones * 32, r.ReadBytes(frames * bones * 32).Length, id + " clip data");
            }
            Check.Equal(r.BaseStream.Length, r.BaseStream.Position, id + " ends where it should");
            Check.True(clips.Contains("idle"), id + " has a resting hold");
            Check.True(clips.Contains("run"), id + " has a sprint hold");
            Check.True(clips.Contains("fire"), id + " fires");
            // Every weapon has a right-mouse view. A thrown one only shows its path, and a swing leaves the aim pose, so those need no clips of their own.
            var weapon = weapons.Weapon(look.GetProperty("weapon").GetString());
            bool aims = look.TryGetProperty("aim", out var aim) && aim.GetProperty("zoom").GetSingle() >= 1f;
            Check.True(aims, id + " has an aim view");
            if (aims)
            {
                bool swings = weapon.kind == WeaponKind.Melee;
                Check.Equal(!weapon.Thrown, clips.Contains("sight"), id + " has an aim pose unless it is thrown");
                Check.Equal(!weapon.Thrown && !swings, clips.Contains("sight_fire"), id + " fires from its aim pose");
                Check.True(aim.GetProperty("zoom").GetSingle() <= 4f, id + " zoom");
                Check.True(aim.GetProperty("enter").GetSingle() > 0f && aim.GetProperty("exit").GetSingle() > 0f, id + " raises and lowers its sight");
            }
            if (weapon.id == "greataxe")
                foreach (string clip in new[] { "fire2", "fire3", "recover", "carry", "leap" }) Check.True(clips.Contains(clip), id + " has its clip " + clip);
            if (!weapon.NoAmmo()) Check.True(clips.Contains("reload"), id + " reloads");
        }
    }

    static string Name(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
}

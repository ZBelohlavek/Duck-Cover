using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using DuckAndCover.Game;
using UnityEngine;

namespace DuckAndCover.UI
{
    /// <summary>What a reticle can show. The names are the "state" of an entry in the reticle files.</summary>
    public static class ReticleStates
    {
        public const string Normal = "normal", OnEnemy = "on_enemy", Marked = "marked";
        /// <summary>The mark in the middle of a raised sight, in place of the three above.</summary>
        public const string Sight = "sight";
        /// <summary>What the player is doing: a raised shield that blocks firing, healing rounds loaded, hidden, the window after hiding.</summary>
        public const string ShieldUp = "shield_up", HealingRounds = "healing_rounds", Cloaked = "cloaked", Ambush = "ambush";
        /// <summary>What would land if it were used now: a heal on a hurt teammate, a melee swing, an ability (see <see cref="ForAbility"/>).</summary>
        public const string WoundedAlly = "wounded_ally", InReach = "in_reach", KnifeRange = "knife_range", ClawRange = "claw_range", FrenzyTarget = "frenzy_target";

        /// <summary>The cue for an ability that would reach someone, or null for an ability without one.</summary>
        public static string ForAbility(string abilityId) =>
            abilityId == "skulk_knife" ? KnifeRange : abilityId == "vampire_grasp" ? ClawRange : abilityId == "bolete_frenzy" ? FrenzyTarget : null;

        /// <summary>Drawn over the reticle for a moment when the server confirms a hit.</summary>
        public const string Hit = "hit", HeadHit = "head_hit", Kill = "kill";
    }

    /// <summary>
    /// One shape of a reticle, in pixels from the middle of a 1920 x 1080 screen (x right, y up), angles in degrees
    /// counter-clockwise from the right. <see cref="type"/> is "dot", "line", "arc" or "polygon".
    /// </summary>
    [Serializable]
    public class ReticleShape
    {
        public string type = "";
        public float x, y, x1, y1, x2, y2, radius, width;
        public float from, to;
        /// <summary>A polygon's corners as x, y, x, y (the files write pairs; <see cref="HudArt.ReadReticles"/> flattens them).</summary>
        public float[] points = new float[0];
        public bool filled;
        public string color = "#EBF5FA";
        public float alpha = 1f;
    }

    /// <summary>A hero's reticle in one state: a complete picture, not a layer to add to another state.</summary>
    [Serializable]
    public class ReticleDef
    {
        public string hero = "";
        public string state = "";
        public ReticleShape[] shapes = new ReticleShape[0];
    }

    /// <summary>
    /// The HUD's drawn art, all of it data: ability icons (Data/Resources/Hud/icons.json, by ability id) and
    /// reticles (Data/Resources/Hud/Reticles, one file per hero, by hero and state). Give a hero a reticle by adding
    /// a file; a state or hero without one falls back to the hero's normal state, then to shared.json.
    /// </summary>
    public static class HudArt
    {
        public const string Shared = "shared";

        [Serializable]
        class ReticleFile { public ReticleDef[] reticles = new ReticleDef[0]; }

        [Serializable]
        class IconDef
        {
            /// <summary>The ability's id.</summary>
            public string id = "";
            /// <summary>An SVG-style path about 50 units across, centred on 0, 0 (see <see cref="GlyphPath"/>).</summary>
            public string path = "";
            /// <summary>Screen pixels to one path unit when the slot is ready.</summary>
            public float scale = 1f;
            /// <summary>Above 0: the path is drawn as lines this wide instead of filled.</summary>
            public float stroke;
            /// <summary>Above 0: a filled dot this big in the middle.</summary>
            public float dot;
        }

        [Serializable]
        class IconFile { public IconDef[] icons = new IconDef[0]; }

        public sealed class Icon
        {
            public GlyphPath glyph;
            public float scale;
        }

        static Dictionary<string, Icon> icons;
        static Dictionary<string, ReticleDef> reticles;

        /// <summary>An ability's icon, or null when it has none.</summary>
        public static Icon IconFor(string abilityId)
        {
            if (icons == null) LoadIcons();
            return abilityId != null && icons.TryGetValue(abilityId, out var icon) ? icon : null;
        }

        /// <summary>The reticle to draw for a hero in a state, or null (a hit state nobody has drawn).</summary>
        public static ReticleDef Reticle(string heroId, string state)
        {
            if (reticles == null) LoadReticles();
            if (reticles.TryGetValue(Key(heroId, state), out var own)) return own;
            bool confirms = state == ReticleStates.Hit || state == ReticleStates.HeadHit || state == ReticleStates.Kill;
            if (!confirms && reticles.TryGetValue(Key(heroId, ReticleStates.Normal), out var normal)) return normal;
            if (reticles.TryGetValue(Key(Shared, state), out var shared)) return shared;
            return !confirms && reticles.TryGetValue(Key(Shared, ReticleStates.Normal), out var last) ? last : null;
        }

        /// <summary>Whether a hero has their own drawing for a state.</summary>
        public static bool HasReticle(string heroId, string state)
        {
            if (reticles == null) LoadReticles();
            return reticles.ContainsKey(Key(heroId, state));
        }

        static string Key(string heroId, string state) => heroId + "/" + state;

        static void LoadIcons()
        {
            icons = new Dictionary<string, Icon>();
            var file = Resources.Load<TextAsset>("Hud/icons");
            var data = file == null ? null : JsonUtility.FromJson<IconFile>(file.text);
            if (data == null) { Debug.LogError("Duck and Cover: Resources/Hud/icons.json is missing or can't be read."); return; }
            foreach (var def in data.icons)
            {
                try
                {
                    var glyph = GlyphPath.Parse(def.path, def.stroke);
                    if (def.dot > 0f) glyph.With(GlyphPath.Parse(Disc(def.dot)));
                    icons[def.id] = new Icon { glyph = glyph, scale = def.scale };
                }
                catch (FormatException e)
                {
                    Debug.LogError("Duck and Cover: the icon for " + def.id + " can't be read: " + e.Message);
                }
            }
        }

        static string Disc(float r)
        {
            var path = new System.Text.StringBuilder();
            foreach (var p in VisorGraphic.Regular(0f, 0f, r, 16, 0f))
                path.Append(path.Length == 0 ? "M" : "L").Append(p.x.ToString("0.###", CultureInfo.InvariantCulture)).Append(' ').Append(p.y.ToString("0.###", CultureInfo.InvariantCulture));
            return path.Append('Z').ToString();
        }

        static void LoadReticles()
        {
            reticles = new Dictionary<string, ReticleDef>();
            foreach (var file in Resources.LoadAll<TextAsset>("Hud/Reticles") ?? new TextAsset[0])
                foreach (var def in ReadReticles(file.text)) reticles[Key(def.hero, def.state)] = def;
            if (!reticles.ContainsKey(Key(Shared, ReticleStates.Normal))) Debug.LogError("Duck and Cover: Resources/Hud/Reticles/shared.json is missing or has no normal state.");
        }

        /// <summary>
        /// Read a reticle file: a plain JSON list, as the design specs give it. JsonUtility reads neither a bare list
        /// nor lists inside lists, so the list gets a name and a polygon's corner pairs are run together first.
        /// </summary>
        public static ReticleDef[] ReadReticles(string json)
        {
            string flat = Regex.Replace(json, "\"points\"\\s*:\\s*\\[(?:[^\\[\\]]|\\[[^\\[\\]]*\\])*\\]",
                                        m => "\"points\":[" + m.Value.Substring(m.Value.IndexOf('[')).Replace("[", "").Replace("]", "") + "]");
            var file = JsonUtility.FromJson<ReticleFile>("{\"reticles\":" + flat + "}");
            return file == null || file.reticles == null ? new ReticleDef[0] : file.reticles;
        }

        // ---- Drawing a reticle ----

        /// <summary>How much wider the dark edge under a line is, so it reads on bright stone and sky.</summary>
        const float InkExtra = 2.7f;

        /// <summary>Draw a reticle; with an <paramref name="other"/>, only the shapes both have (<paramref name="shared"/>) or only its own.</summary>
        public static void Draw(VisorGraphic g, ReticleDef reticle, float cx, float cy, ReticleDef other = null, bool shared = false)
        {
            if (reticle == null) return;
            var shapes = other == null ? reticle.shapes : Array.FindAll(reticle.shapes, s => Array.Exists(other.shapes, o => Same(s, o)) == shared);
            // Every dark edge goes under every light line.
            foreach (var s in shapes) Draw(g, s, cx, cy, true);
            foreach (var s in shapes) Draw(g, s, cx, cy, false);
        }

        static bool Same(ReticleShape a, ReticleShape b)
        {
            if (a.type != b.type || a.x != b.x || a.y != b.y || a.x1 != b.x1 || a.y1 != b.y1 || a.x2 != b.x2 || a.y2 != b.y2) return false;
            if (a.radius != b.radius || a.width != b.width || a.from != b.from || a.to != b.to || a.filled != b.filled) return false;
            if (a.color != b.color || a.alpha != b.alpha || a.points.Length != b.points.Length) return false;
            for (int i = 0; i < a.points.Length; i++)
                if (a.points[i] != b.points[i]) return false;
            return true;
        }

        static void Draw(VisorGraphic g, ReticleShape s, float cx, float cy, bool ink)
        {
            Color c = ink ? UITheme.WithAlpha(UITheme.Ink, 0.96f * s.alpha) : UITheme.WithAlpha(UITheme.Hex(s.color), s.alpha);
            float width = ink ? s.width + InkExtra : s.width;
            switch (s.type)
            {
                case "dot":
                    g.Dot(cx + s.x, cy + s.y, ink ? s.radius + InkExtra * 0.5f : s.radius, c);
                    break;
                case "line":
                    g.Segment(new Vector2(cx + s.x1, cy + s.y1), new Vector2(cx + s.x2, cy + s.y2), width, c, 0f, true);
                    break;
                case "arc":
                    float sweep = Mathf.Repeat(s.to - s.from, 360f);
                    g.Arc(cx + s.x, cy + s.y, s.radius, width, s.from, s.from + (sweep < 0.01f ? 360f : sweep), c, 0f, sweep >= 0.01f);
                    break;
                case "polygon":
                    var corners = new Vector2[s.points.Length / 2];
                    for (int i = 0; i < corners.Length; i++) corners[i] = new Vector2(cx + s.points[i * 2], cy + s.points[i * 2 + 1]);
                    if (corners.Length < 3) break;
                    if (ink) g.Line(corners, (s.filled ? 0f : s.width) + InkExtra, c, true, 0f);
                    else if (s.filled) g.Fill(corners, c);
                    else g.Line(corners, s.width, c, true, 0f);
                    break;
            }
        }
    }
}

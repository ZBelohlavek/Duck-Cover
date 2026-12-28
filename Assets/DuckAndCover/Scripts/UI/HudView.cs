using System.Collections.Generic;
using System.Globalization;
using DuckAndCover.Game;
using UnityEngine;
using UnityEngine.UI;

namespace DuckAndCover.UI
{
    /// <summary>
    /// Draws the fighting HUD as a display inside the hero's helmet: thin glowing lines, slanted shapes and faint
    /// tinted glass, no solid boxes. It takes a <see cref="HudModel"/> and knows nothing of the match. The layout
    /// is one for every hero and measured in a 1920 x 1080 layer from the bottom left; a hero changes only its
    /// colour, icons (<see cref="HudArt"/>) and reticle. Team colours stay on whatever is about teams.
    /// Each part remembers what it last drew and is rebuilt only when that changes.
    /// This file holds the visor, the reticle, the match header, the feed and the message; HudView.Fight.cs the
    /// player's own readouts.
    /// </summary>
    public sealed partial class HudView
    {
        const float MidX = 960f, MidY = 540f;

        readonly RectTransform visor, fight;
        readonly VisorGraphic shade, frame, reticleLines, sightLines, steadyLines, hitLines, messageLines;
        readonly Text message;
        object frameKey, reticleKey, sightKey, steadyKey, hitKey;

        /// <summary>The visor's edge, for the check that the line work is being drawn.</summary>
        public VisorGraphic Frame => frame;

        public HudView(Transform canvas)
        {
            visor = UIKit.Layer(canvas, "Visor");
            fight = UIKit.Layer(visor, "Fight");
            shade = UIKit.Lines(fight, "Shade");
            frame = UIKit.Lines(fight, "Frame");
            BuildVitals(fight);
            BuildWeapon(fight);
            BuildSlots(fight);
            BuildStatus(fight);
            BuildChoice(fight);
            BuildHeader(visor);
            BuildFeed(visor);
            messageLines = UIKit.Lines(visor, "MessageBrackets");
            Bracket(messageLines, MidX, 700f, 330f, 34f, UITheme.Visor);
            messageLines.Commit();
            message = UIKit.Type(visor, "Message", MidX, 684f, 0, Face.Display, 48, UITheme.Text);
            reticleLines = UIKit.Lines(fight, "Reticle");
            sightLines = UIKit.Lines(fight, "Sight");
            steadyLines = UIKit.Lines(fight, "SightAndReticle");
            hitLines = UIKit.Lines(fight, "HitMarker");
        }

        public void Show(HudModel m)
        {
            SetActive(fight, m.fighting);
            message.text = m.message;
            SetActive(messageLines, m.message != "");
            ShowHeader(m);
            ShowFeed(m);
            // Looking through a sight, the visor's edge and the score's line work step back a little.
            Color calm = new Color(1f, 1f, 1f, m.fighting ? 1f - 0.15f * Mathf.Clamp01(m.aim) : 1f);
            frame.color = calm;
            headerLines.color = calm;
            if (!m.fighting) return;
            DrawFrame(m.heroId);
            ShowVitals(m);
            ShowWeapon(m);
            for (int i = 0; i < m.slots.Length; i++) ShowSlot(i, m.slots[i], UITheme.ForHero(m.heroId));
            ShowStatus(m);
            ShowChoice(m);
            ShowReticle(m);
        }

        static void SetActive(Component part, bool on)
        {
            if (part.gameObject.activeSelf != on) part.gameObject.SetActive(on);
        }

        /// <summary>Whether a part's inputs differ from the last time it was drawn (and remember them).</summary>
        static bool Changed(ref object last, object now)
        {
            if (now.Equals(last)) return false;
            last = now;
            return true;
        }

        static Color A(Color c, float alpha) => UITheme.WithAlpha(c, alpha);

        /// <summary>A bright line with the soft light a projection throws around it.</summary>
        const float Glow = 6f;

        /// <summary>Tinted glass in a slanted shape: darker at the top and bottom, clearer between.</summary>
        static void Glass(VisorGraphic g, float x, float y, float width, float height, float slant)
        {
            Color top = A(UITheme.Hex("#101D35"), 0.82f), middle = A(UITheme.Hex("#0B2031"), 0.56f), bottom = A(UITheme.Hex("#071520"), 0.80f);
            g.Shaded(x, y, width, height, slant, (0f, bottom), (0.5f, middle), (1f, top));
        }

        // ---- The visor ----

        void DrawFrame(string heroId)
        {
            if (!Changed(ref frameKey, heroId)) return;
            var g = shade;
            g.Clear();
            Color hero = UITheme.ForHero(heroId), k = UITheme.Tint;
            // The helmet darkens toward its rim, most at the foot where the readouts are; the middle stays clear.
            g.Shaded(0f, 0f, 1920f, 269f, 0f, (0f, A(k, 0.84f)), (0.22f, A(k, 0.60f)), (0.62f, A(k, 0.28f)), (1f, A(k, 0f)));
            g.Shaded(0f, 837f, 1920f, 243f, 0f, (0f, A(k, 0f)), (0.55f, A(k, 0.33f)), (1f, A(k, 0.59f)));
            g.Strip(0f, 1080f, (0f, A(k, 0.304f)), (162f, A(k, 0f)));
            g.Strip(0f, 1080f, (1758f, A(k, 0f)), (1920f, A(k, 0.304f)));
            g.Commit();

            g = frame;
            g.Clear();
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? 1f : -1f, o = side == 0 ? 0f : 1920f;
                Vector2 P(float x, float y) => new Vector2(o + s * x, y);
                Color edge = A(hero, 0.72f), light = A(UITheme.Visor, 0.56f);
                g.Line(new[] { P(313f, 1055f), P(114f, 1010f), P(34f, 902f), P(34f, 734f) }, 1.7f, edge, false, Glow);
                g.Line(new[] { P(34f, 356f), P(34f, 210f), P(69f, 138f) }, 1.7f, edge, false, Glow);
                g.Line(new[] { P(185f, 39f), P(259f, 24f), P(580f, 24f) }, 1.7f, edge, false, Glow);
                g.Line(new[] { P(268f, 1038f), P(123f, 1005f), P(42f, 898f), P(42f, 846f) }, 1.05f, light, false, 0f);
                g.Line(new[] { P(42f, 305f), P(42f, 214f), P(52f, 192f) }, 1.05f, light, false, 0f);
                g.Segment(P(266f, 31f), P(475f, 31f), 1.05f, light, 0f);
                // Brighter stretches where the edge catches the light.
                Color bright = A(UITheme.Visor, 0.85f);
                g.Segment(P(34f, 734f), P(34f, 792f), 1.7f, bright, Glow);
                g.Segment(P(34f, 298f), P(34f, 356f), 1.7f, bright, Glow);
                g.Segment(P(76f, 958.7f), P(107f, 1000.5f), 1.7f, bright, Glow);
                g.Segment(P(259f, 24f), P(306f, 24f), 1.7f, bright, Glow);
                for (int i = 0; i <= 8; i++)
                {
                    float y = 692f - 38f * i, length = i == 4 ? 24f : i % 2 == 0 ? 14f : 7f;
                    g.Segment(P(34f, y), P(34f + length, y), i == 4 ? 2f : 1.25f, A(UITheme.Visor, i == 4 ? 0.70f : 0.46f), 0f);
                }
                g.Line(new[] { P(44f, 545f), P(50f, 540f), P(44f, 535f) }, 1.25f, A(UITheme.Visor, 0.70f), false, 0f);
            }
            g.Commit();
        }

        // ---- The reticle ----

        void ShowReticle(HudModel m)
        {
            // The sight's mark takes over from the hip reticle, one gone before the other comes; what the two have in
            // common stays put. A state that says something about firing (a raised shield, healing rounds) or about
            // what would land keeps its own reticle.
            bool aims = m.reticle == ReticleStates.Normal || m.reticle == ReticleStates.OnEnemy || m.reticle == ReticleStates.Marked;
            bool sighted = m.aim > 0f && aims && HudArt.HasReticle(m.heroId, ReticleStates.Sight);
            var hip = HudArt.Reticle(m.heroId, m.reticle);
            var sight = sighted ? HudArt.Reticle(m.heroId, ReticleStates.Sight) : null;
            ShowMark(reticleLines, ref reticleKey, hip, sight, false, sighted ? 1f - Mathf.Clamp01((m.aim - 0.3f) / 0.2f) : 1f);
            ShowMark(sightLines, ref sightKey, sight, hip, false, sighted ? Mathf.Clamp01((m.aim - 0.5f) / 0.2f) : 0f);
            ShowMark(steadyLines, ref steadyKey, sight, hip, true, sighted ? 1f : 0f);
            // A confirmed hit: full strength for a moment, then it fades; it never grows or moves.
            float hold = m.hit == ReticleStates.Kill ? 0.14f : m.hit == ReticleStates.HeadHit ? 0.09f : 0.06f;
            float fade = m.hit == ReticleStates.Kill ? 0.14f : m.hit == ReticleStates.HeadHit ? 0.09f : 0.08f;
            float alpha = m.hit == null ? 0f : 1f - Mathf.Clamp01((m.sinceHit - hold) / fade);
            SetActive(hitLines, alpha > 0f);
            if (alpha <= 0f) return;
            if (Changed(ref hitKey, (m.heroId, m.hit)))
            {
                hitLines.Clear();
                HudArt.Draw(hitLines, HudArt.Reticle(m.heroId, m.hit), MidX, MidY);
                hitLines.Commit();
            }
            hitLines.color = new Color(1f, 1f, 1f, alpha);
        }

        /// <summary>Draw the shapes of a reticle that <paramref name="other"/> shares, or those it doesn't, at one strength.</summary>
        static void ShowMark(VisorGraphic g, ref object key, ReticleDef reticle, ReticleDef other, bool shared, float alpha)
        {
            SetActive(g, alpha > 0f);
            if (alpha <= 0f) return;
            g.color = new Color(1f, 1f, 1f, alpha);
            if (!Changed(ref key, (reticle, other))) return;
            g.Clear();
            HudArt.Draw(g, reticle, MidX, MidY, other, shared);
            g.Commit();
        }

        /// <summary>How long a confirmed hit stays up, so a lesser one doesn't cut it short.</summary>
        public static float HitSeconds(string hit) => hit == ReticleStates.Kill ? 0.28f : hit == ReticleStates.HeadHit ? 0.18f : 0.14f;

        // ---- The match header ----

        RectTransform header;
        VisorGraphic headerLines, goalLines, zoneLines, bastionLines;
        Text clock, goal, scoreA, scoreB;
        readonly List<Text> zoneLetters = new List<Text>(), bastionNames = new List<Text>(), bastionNotes = new List<Text>();
        object headerKey, goalKey, zoneKey, bastionKey;
        const float GoalY = 935f, ZoneY = 902f;
        static readonly float[] BastionX = { 707f, 875f, 1045f, 1213f };

        void BuildHeader(Transform layer)
        {
            header = UIKit.Rect(layer, "Header", Vector2.zero, Vector2.zero, new Vector2(1920f, 1080f));
            headerLines = UIKit.Lines(header, "Rails");
            goalLines = UIKit.Lines(header, "GoalGlass");
            zoneLines = UIKit.Lines(header, "Zones");
            bastionLines = UIKit.Lines(header, "Bastions");
            clock = UIKit.Type(header, "Clock", MidX, 1003f, 0, Face.Display, 31, UITheme.Text, 1f);
            scoreA = UIKit.Type(header, "ScoreA", 867f, 964f, 0, Face.DisplayItalic, 39, UITheme.TeamA, 1.5f);
            scoreB = UIKit.Type(header, "ScoreB", 1053f, 964f, 0, Face.DisplayItalic, 39, UITheme.TeamB, 1.5f);
            goal = UIKit.Type(header, "Goal", MidX, GoalY, 0, Face.Display, 20, UITheme.Text, 1.5f);
            for (int i = 0; i < BastionX.Length; i++)
            {
                bastionNames.Add(UIKit.Type(header, "Bastion" + i, BastionX[i], 898f, 0, Face.Display, 17, UITheme.Text, 1f));
                bastionNotes.Add(UIKit.Type(header, "BastionNote" + i, BastionX[i] + 74f, 898f, 1, Face.Display, 15, UITheme.TextDim, 0.5f));
            }
        }

        void ShowHeader(HudModel m)
        {
            SetActive(header, m.header);
            if (!m.header) return;
            clock.text = m.clock;
            clock.color = m.clockColor;
            scoreA.text = m.scoreA.ToString(CultureInfo.InvariantCulture);
            scoreB.text = m.scoreB.ToString(CultureInfo.InvariantCulture);
            if (Changed(ref headerKey, (m.scoreA, m.scoreB, m.scoreToWin))) DrawRails(m);

            goal.text = m.goal;
            goal.color = m.goalColor;
            if (Changed(ref goalKey, m.goal))
            {
                goalLines.Clear();
                float half = m.goal == "" ? 0f : Mathf.Max(158f, UIKit.WidthOf(goal) * 0.5f + 36f);
                Color k = UITheme.Hex("#03101F");
                if (half > 0f) goalLines.Strip(925f, 960f, (MidX - half, A(k, 0.15f)), (MidX, A(k, 0.42f)), (MidX + half, A(k, 0.15f)));
                goalLines.Commit();
            }
            ShowZones(m);
            ShowBastions(m);
        }

        void DrawRails(HudModel m)
        {
            var g = headerLines;
            g.Clear();
            // The clock's hexagon, a second one inside it.
            var hex = VisorGraphic.Hexagon(MidX, 1014f, 88f, 96f);
            g.Fill(hex, A(UITheme.Hex("#0B1B2E"), 0.74f));
            g.Line(hex, 1.7f, UITheme.Visor, true, Glow);
            g.Line(VisorGraphic.Hexagon(MidX, 1014f, 78f, 85f), 0.95f, A(UITheme.Visor, 0.45f), true, 0f);

            for (int side = 0; side < 2; side++)
            {
                // Blue on the left, orange on the right, whichever team the player is on. The sides mirror.
                float s = side == 0 ? -1f : 1f;
                Color team = side == 0 ? UITheme.TeamA : UITheme.TeamB;
                Vector2 P(float fromMiddle, float y) => new Vector2(MidX + s * fromMiddle, y);
                float inner = 57f, outer = 285f;
                Color top = A(UITheme.Hex("#101D35"), 0.82f), middle = A(UITheme.Hex("#0B2031"), 0.56f);
                var rail = new[] { P(inner, 999f), P(outer - 15f, 999f), P(outer, 1029f), P(inner + 8f, 1029f) };
                g.Quad(rail[0], rail[1], rail[2], rail[3], middle, middle, top, top);
                g.Fill(rail, A(team, 0.14f));
                g.Line(rail, 1.6f, team, true, Glow);
                for (int i = 0; i < 3; i++)
                    g.Segment(P(outer - 3f + i * 8f, 1001f), P(outer + 9f + i * 8f, 1028f), 2f, A(team, 0.95f - i * 0.17f), 0f);
                g.Segment(P(outer - 45f, 1014f), P(outer - 41f, 1022f), 1.3f, A(team, 0.6f), 0f);
                g.Segment(P(outer - 37f, 1014f), P(outer - 33f, 1022f), 1.3f, A(team, 0.6f), 0f);

                // Progress runs outward from the clock. A short race counts in cells, a long one fills smoothly.
                int score = side == 0 ? m.scoreA : m.scoreB, toWin = Mathf.Max(1, m.scoreToWin);
                const float start = 63f, length = 205f, y0 = 1003f, y1 = 1009f;
                int cells = toWin <= 12 ? toWin : 1;
                float gap = cells > 1 ? 4f : 0f, cell = (length - gap * (cells - 1)) / cells;
                float filled = Mathf.Clamp01(score / (float)toWin) * cells;
                for (int i = 0; i < cells; i++)
                {
                    float from = start + i * (cell + gap), part = Mathf.Clamp01(filled - i);
                    g.Fill(new[] { P(from, y0), P(from + cell, y0), P(from + cell + 3f, y1), P(from + 3f, y1) }, A(UITheme.Tint, 0.92f));
                    if (part > 0f) g.Fill(new[] { P(from, y0), P(from + cell * part, y0), P(from + cell * part + 3f, y1), P(from + 3f, y1) }, team, 3f);
                }
            }
            g.Commit();
        }

        /// <summary>A diamond for each live zone in its owner's colour, with an arc for a capture under way; a red rim when contested.</summary>
        void ShowZones(HudModel m)
        {
            while (zoneLetters.Count < m.zones.Count)
                zoneLetters.Add(UIKit.Type(header, "Zone" + zoneLetters.Count, 0f, 0f, 0, Face.Display, 20, UITheme.Text));
            int hash = m.zones.Count;
            foreach (var z in m.zones)
                hash = (hash, z.letter, z.owner, z.contested, Mathf.RoundToInt(z.progress * 360f), z.progressColor).GetHashCode();
            if (!Changed(ref zoneKey, hash)) return;
            var g = zoneLines;
            g.Clear();
            for (int i = 0; i < zoneLetters.Count; i++)
            {
                if (i >= m.zones.Count) { zoneLetters[i].text = ""; continue; }
                var z = m.zones[i];
                float x = MidX + (i - (m.zones.Count - 1) * 0.5f) * 58f;
                g.Fill(VisorGraphic.Regular(x, ZoneY, 21f, 4, 90f), A(UITheme.Tint, 0.73f));
                g.Fill(VisorGraphic.Regular(x, ZoneY, 19f, 4, 90f), z.owned ? A(z.owner, 0.88f) : A(UITheme.TextDim, 0.26f));
                g.Line(VisorGraphic.Regular(x, ZoneY, 21f, 4, 90f), z.contested ? 2f : 1.2f, z.contested ? UITheme.Danger : A(UITheme.Visor, 0.73f), true, 3f);
                if (z.progress > 0.001f && z.progress < 0.999f) g.Arc(x, ZoneY, 25.5f, 3.5f, 90f, 90f - 360f * z.progress, z.progressColor, 3f);
                zoneLetters[i].text = z.letter;
                UIKit.Place(zoneLetters[i], Face.Display, x, 895f);
            }
            g.Commit();
        }

        /// <summary>Overrun: a card per Bastion in the order they stand along the lane, health above and shield below.</summary>
        void ShowBastions(HudModel m)
        {
            int hash = m.bastions.Count;
            foreach (var b in m.bastions)
                hash = (hash, b.name, b.note, b.alive, Mathf.RoundToInt(b.health * 244f), Mathf.RoundToInt(b.shield * 244f), b.noteColor).GetHashCode();
            if (!Changed(ref bastionKey, hash)) return;
            var g = bastionLines;
            g.Clear();
            for (int i = 0; i < bastionNames.Count; i++)
            {
                if (i >= m.bastions.Count) { bastionNames[i].text = bastionNotes[i].text = ""; continue; }
                var b = m.bastions[i];
                float cx = BastionX[i], x = cx - 82.5f, dim = b.alive ? 1f : 0.35f;
                Glass(g, x, 867f, 154f, 51f, 11f);
                g.Line(VisorGraphic.Slanted(x, 867f, 154f, 51f, 11f), 1.2f, A(b.team, dim), true, b.alive ? 4f : 0f);
                bastionNames[i].text = b.name;
                bastionNames[i].color = A(UITheme.Text, b.alive ? 1f : 0.5f);
                bastionNotes[i].text = b.note;
                bastionNotes[i].color = b.noteColor;
                // With a note beside it the name moves to the card's left.
                bool noted = b.note != "";
                UIKit.Place(bastionNames[i], Face.Display, noted ? cx - 66f + UIKit.WidthOf(bastionNames[i]) * 0.5f : cx, 898f);
                if (b.alive)
                {
                    Track(g, cx - 62f, 885f, b.health, b.team);
                    Track(g, cx - 63.5f, 874f, b.shield, UITheme.Visor);
                }
                else g.Segment(new Vector2(cx - 58f, 872f), new Vector2(cx + 58f, 892f), 2f, A(b.team, 0.6f), 0f);
            }
            g.Commit();
        }

        static void Track(VisorGraphic g, float x, float y, float share, Color c)
        {
            var track = VisorGraphic.Slanted(x, y, 122f, 7f, 1.5f);
            g.Fill(track, A(UITheme.Tint, 0.95f));
            g.Line(track, 0.7f, A(UITheme.Visor, 0.95f), true, 0f);
            share = Mathf.Clamp01(share);
            if (share > 0f) g.Fill(VisorGraphic.Slanted(x, y, 122f * share, 7f, 1.5f), c);
        }

        // ---- Who took down whom ----

        /// <summary>The most lines the feed shows; the oldest goes first, well before it reaches the upgrade panel.</summary>
        public const int FeedLines = 4;
        const float FeedRight = 1858f, FeedY = 972f, FeedStep = 38f, FeedNameWidth = 190f;
        VisorGraphic feedLines;
        readonly Text[] feedAttackers = new Text[FeedLines], feedVictims = new Text[FeedLines];
        static readonly GlyphPath Knockout = GlyphPath.Parse(
            "M-14 1L-6 -4H2L7 -9L14 -8L10 -3L4 1L-1 1L3 6L0 10L-6 3L-12 5Z M-13 -9L-9 -5 M-7 -10L-6 -6Z M7 3L13 9L11 11L5 6Z");
        object feedKey;

        void BuildFeed(Transform layer)
        {
            feedLines = UIKit.Lines(layer, "Feed");
            for (int i = 0; i < FeedLines; i++)
            {
                feedAttackers[i] = UIKit.Type(layer, "Attacker" + i, 0f, 0f, 1, Face.DisplayItalic, 21, UITheme.Text, 0.5f);
                feedVictims[i] = UIKit.Type(layer, "Victim" + i, FeedRight, FeedY - i * FeedStep, 1, Face.DisplayItalic, 21, UITheme.Text, 0.5f);
            }
        }

        void ShowFeed(HudModel m)
        {
            int hash = m.feed.Count;
            foreach (var line in m.feed) hash = (hash, line.attacker, line.victim, line.attackerColor, line.victimColor).GetHashCode();
            if (!Changed(ref feedKey, hash)) return;
            var g = feedLines;
            g.Clear();
            for (int i = 0; i < FeedLines; i++)
            {
                bool shown = i < m.feed.Count;
                var line = shown ? m.feed[i] : default;
                float y = FeedY - i * FeedStep;
                bool takedown = shown && !string.IsNullOrEmpty(line.attacker);
                feedVictims[i].color = line.victimColor;
                Shorten(feedVictims[i], shown ? line.victim : "", takedown ? FeedNameWidth : 520f);
                feedAttackers[i].color = line.attackerColor;
                Shorten(feedAttackers[i], takedown ? line.attacker : "", FeedNameWidth);
                if (!shown) continue;
                float left = FeedRight - UIKit.WidthOf(feedVictims[i]);
                if (takedown)
                {
                    float glyph = left - 26f;
                    UIKit.Place(feedAttackers[i], Face.DisplayItalic, glyph - 26f, y);
                    left = glyph - 26f - UIKit.WidthOf(feedAttackers[i]);
                    g.Strip(y - 8f, y + 24f, (left - 70f, A(UITheme.Tint, 0f)), (left, A(UITheme.Tint, 0.62f)), (FeedRight + 1f, A(UITheme.Tint, 0.48f)), (FeedRight + 30f, A(UITheme.Tint, 0f)));
                    g.Glyph(Knockout, glyph, y + 8f, 1f, UITheme.Text);
                }
                else g.Strip(y - 8f, y + 24f, (left - 70f, A(UITheme.Tint, 0f)), (left, A(UITheme.Tint, 0.62f)), (FeedRight + 1f, A(UITheme.Tint, 0.48f)), (FeedRight + 30f, A(UITheme.Tint, 0f)));
            }
            g.Commit();
        }

        /// <summary>Set a line's text, cut with dots where it would run past <paramref name="width"/>.</summary>
        static void Shorten(Text label, string text, float width)
        {
            label.text = text ?? "";
            for (int keep = label.text.Length - 1; keep > 1 && UIKit.WidthOf(label) > width; keep--) label.text = text.Substring(0, keep).TrimEnd() + "...";
        }

        /// <summary>Two angled brackets either side of a point, like the corners of a sight.</summary>
        static void Bracket(VisorGraphic g, float cx, float cy, float halfWidth, float halfHeight, Color c)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                float edge = cx + s * halfWidth, inside = edge - s * 16f;
                g.Line(new[] { new Vector2(inside, cy + halfHeight), new Vector2(edge, cy + halfHeight - 12f), new Vector2(edge, cy - halfHeight + 12f), new Vector2(inside, cy - halfHeight) }, 1.6f, c, false, Glow);
            }
        }
    }
}

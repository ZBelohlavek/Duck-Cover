using System.Globalization;
using DuckAndCover.Game;
using UnityEngine;
using UnityEngine.UI;

namespace DuckAndCover.UI
{
    /// <summary>The weapon, bottom right: its name, what is left in it in the hero's own way (see <see cref="WeaponGauge"/>), and the reload.</summary>
    public sealed partial class HudView
    {
        const float AmmoRight = 1753f, RoundsRight = 1829f, RoundsY = 185f, RoundsWidth = 270f;
        const float OrbX = 1786f, OrbY = 142f, CapX = 1793f, CapY = 139f;
        const float ReloadRight = 1650f, ReloadTop = 103f;
        /// <summary>Room the reload's words give the round kind's plate.</summary>
        const float KindRoom = 218f;
        const int SwingBeats = 11;
        /// <summary>The part of a swing's beat in which the axe is on its way out; the rest brings it back.</summary>
        const float SwingOut = 0.4f;
        const string CapIcon = "bolete_bloom";

        VisorGraphic rounds, reload, roundKind;
        Text ammoText, magazineText, weaponText, reloadText, kindText, orbText, swingText, capText, capTime;
        object roundsKey, reloadKey, kindKey;

        void BuildWeapon(Transform f)
        {
            var rule = UIKit.Lines(f, "WeaponRule");
            Color line = A(UITheme.Visor, 0.83f);
            rule.Line(new[] { new Vector2(1446f, 73f), new Vector2(1626f, 73f), new Vector2(1638f, 85f), new Vector2(1836f, 85f) }, 1.65f, line, false, 4f);
            rule.Fill(VisorGraphic.Regular(1632f, 79f, 4f, 4, 90f), UITheme.Visor, 3f);
            rule.Commit();
            rounds = UIKit.Lines(f, "Rounds");
            reload = UIKit.Lines(f, "Reload");
            roundKind = UIKit.Lines(f, "RoundKind");
            ammoText = UIKit.Type(f, "Ammo", AmmoRight, 109f, 1, Face.DisplayItalic, 77, UITheme.Text, 2.5f);
            magazineText = UIKit.Type(f, "Magazine", 1830f, 111f, 1, Face.DisplayItalic, 32, UITheme.TextDim);
            weaponText = UIKit.Type(f, "Weapon", 1834f, 54f, 1, Face.DisplayItalic, 21, UITheme.Text, 1f);
            reloadText = UIKit.Type(f, "ReloadText", ReloadRight, 125f, 1, Face.Display, 21, UITheme.Text, 1f);
            kindText = UIKit.Type(f, "RoundKindText", 1541f, 126f, 0, Face.DisplayItalic, 23, UITheme.Text);
            orbText = UIKit.Type(f, "OrbCount", OrbX - 1f, 126f, 0, Face.DisplayItalic, 46, UITheme.Text);
            swingText = UIKit.Type(f, "Swing", 1830f, 109f, 1, Face.DisplayItalic, 44, UITheme.Text);
            capText = UIKit.Type(f, "Cap", 1728f, 125f, 1, Face.DisplayItalic, 37, UITheme.Text);
            capTime = UIKit.Type(f, "CapTime", 1728f, 99f, 1, Face.DisplayItalic, 22, UITheme.Visor);
        }

        void ShowWeapon(HudModel m)
        {
            weaponText.text = m.weapon;
            int mag = Mathf.Max(1, m.magazine);
            bool counts = !m.noAmmo && m.gauge != WeaponGauge.Cap && m.gauge != WeaponGauge.Swing;
            bool low = counts && m.ammo * 4 <= mag;
            Color live = counts && m.ammo <= 0 ? UITheme.Danger : low ? UITheme.Warning : m.healRounds ? UITheme.Health : UITheme.Visor;
            // What moves in the drawing: the swing's beats, or the ball or mushroom on its way back.
            bool regrows = m.reloading && (m.gauge == WeaponGauge.Orb || m.gauge == WeaponGauge.Cap);
            int step = m.gauge == WeaponGauge.Swing ? Mathf.FloorToInt(SwingBeats * Mathf.Clamp01(m.swing) + 0.001f) : regrows ? Mathf.RoundToInt(m.reloadShare * 120f) : -1;
            bool swingingOut = m.gauge == WeaponGauge.Swing && m.swing < SwingOut;
            if (Changed(ref roundsKey, (m.gauge, m.ammo, mag, m.noAmmo, live, m.heroId, (step, swingingOut, m.reloading))))
            {
                string count = counts ? m.ammo.ToString(CultureInfo.InvariantCulture) : "";
                bool orb = m.gauge == WeaponGauge.Orb;
                Color tone = live == UITheme.Visor ? UITheme.Text : live;
                ammoText.text = orb ? "" : count;
                orbText.text = orb && !m.reloading ? count : "";
                ammoText.color = tone;
                orbText.color = tone;
                magazineText.text = counts ? "/ " + mag.ToString(CultureInfo.InvariantCulture) : "";
                UIKit.Place(magazineText, Face.DisplayItalic, orb ? 1724f : 1830f, orb ? 131f : 111f);
                swingText.text = m.gauge != WeaponGauge.Swing ? "" : step >= SwingBeats ? "READY" : swingingOut ? "SWING" : "RECOVER";
                rounds.Clear();
                Color hero = UITheme.ForHero(m.heroId);
                switch (m.gauge)
                {
                    case WeaponGauge.Orb: DrawOrb(m.noAmmo ? 1 : mag, m.noAmmo ? 1 : m.ammo, live, hero, m.reloading ? m.reloadShare : 1f); break;
                    case WeaponGauge.Cap: DrawCap(m.reloading ? m.reloadShare : m.ammo > 0 ? 1f : 0f, hero); break;
                    case WeaponGauge.Swing: DrawSwing(step, hero); break;
                    case WeaponGauge.Shells when counts: DrawShells(mag, m.ammo, live); break;
                    case WeaponGauge.Marks when counts: DrawMarks(mag, m.ammo, live); break;
                    default: if (counts) DrawDots(mag, m.ammo, live); break;
                }
                rounds.Commit();
            }
            bool cap = m.gauge == WeaponGauge.Cap;
            capText.text = !cap ? "" : m.reloading ? "GROWING" : m.ammo > 0 ? "READY" : "PRESS R";
            capTime.text = cap && m.reloading && m.reloadLeft > 0f ? Tenths(m.reloadLeft) : "";
            ShowRoundKind(m);
            ShowReload(m, counts, low);
        }

        void ShowReload(HudModel m, bool counts, bool low)
        {
            float room = m.showsRoundKind ? KindRoom : 0f;
            reloadText.text = !counts ? "" : m.reloading ? "RELOADING" : m.ammo <= 0 ? "PRESS R" : "";
            bool warn = !m.reloading && low && m.ammo > 0;
            if (!Changed(ref reloadKey, (counts && m.reloading, warn, m.reloading ? Mathf.RoundToInt(m.reloadShare * 316f) : 0, room, m.gauge))) return;
            UIKit.Place(reloadText, Face.Display, ReloadRight - room, 125f);
            var g = reload;
            g.Clear();
            if (counts && m.reloading)
            {
                float left = 1490f - room;
                g.Fill(VisorGraphic.Slanted(left, ReloadTop, 158f, 6f, 2f), A(UITheme.Tint, 0.75f));
                g.Line(VisorGraphic.Slanted(left, ReloadTop, 158f, 6f, 2f), 1f, UITheme.TextDim, true, 0f);
                float share = Mathf.Clamp01(m.reloadShare);
                if (share > 0f) g.Fill(VisorGraphic.Slanted(left, ReloadTop, 158f * share, 6f, 2f), UITheme.Visor, 4f);
            }
            if (warn) Warning(g, m.showsRoundKind ? 1426f : 1634f, m.showsRoundKind ? 133f : 151f, 20f);
            g.Commit();
        }

        /// <summary>Which rounds are in: two arrowheads for damage, a cross for healing.</summary>
        void ShowRoundKind(HudModel m)
        {
            kindText.text = !m.showsRoundKind ? "" : m.healRounds ? "HEAL" : "DAMAGE";
            if (!Changed(ref kindKey, (m.showsRoundKind, m.healRounds, m.heroId))) return;
            var g = roundKind;
            g.Clear();
            if (m.showsRoundKind)
            {
                Color hero = UITheme.ForHero(m.heroId);
                var plate = VisorGraphic.Slanted(1448f, 115f, 157f, 36f, 9f);
                g.Fill(plate, A(UITheme.Tint, 0.92f));
                g.Line(plate, 1.6f, m.healRounds ? hero : UITheme.Visor, true, 3f);
                if (m.healRounds)
                {
                    g.Segment(new Vector2(1463f, 133f), new Vector2(1487f, 133f), 7f, hero, 0f);
                    g.Segment(new Vector2(1475f, 121f), new Vector2(1475f, 145f), 7f, hero, 0f);
                }
                else
                    for (int i = 0; i < 2; i++)
                        g.Line(new[] { new Vector2(1464f + i * 11f, 144f), new Vector2(1475f + i * 11f, 133f), new Vector2(1464f + i * 11f, 122f) }, 3.4f, UITheme.Text, false, 0f);
            }
            g.Commit();
        }

        // ---- What is left, one drawing for each kind of weapon. All run right to left, spent ones hollow. ----

        /// <summary>A dot for each round. Magazines past 40 share 20 dots.</summary>
        void DrawDots(int magazine, int ammo, Color live)
        {
            int marks = magazine <= 40 ? magazine : 20;
            int full = magazine == marks ? ammo : Mathf.CeilToInt(ammo * marks / (float)magazine);
            float pitch = marks > 1 ? Mathf.Min(10f, RoundsWidth / (marks - 1)) : 10f, size = pitch / 10f;
            for (int i = 0; i < marks; i++)
            {
                float x = RoundsRight - pitch * i;
                rounds.Dot(x, RoundsY, 4.15f * size, A(UITheme.Tint, 0.69f));
                if (i < full) rounds.Dot(x, RoundsY, 3.7f * size, live, 3f);
                else rounds.Ring(x, RoundsY, 3.1f * size, 1.35f, A(UITheme.TextDim, 0.79f));
            }
        }

        void DrawShells(int magazine, int ammo, Color live)
        {
            float pitch = magazine > 1 ? Mathf.Min(25f, RoundsWidth / (magazine - 1)) : 25f, size = pitch / 25f;
            for (int i = 0; i < magazine; i++)
            {
                float x = 1826f - pitch * i;
                rounds.Dot(x, RoundsY, 8.1f * size, A(UITheme.Tint, 0.83f));
                if (i < ammo) rounds.Dot(x, RoundsY, 6.6f * size, live, 3f);
                else rounds.Ring(x, RoundsY, 5.9f * size, 1.8f, A(UITheme.TextDim, 0.9f));
            }
        }

        void DrawMarks(int magazine, int ammo, Color live)
        {
            float pitch = magazine > 1 ? Mathf.Min(15f, 338f / (magazine - 1)) : 15f, slant = Mathf.Min(3f, 0.22f * pitch), width = 0.74f * pitch - slant;
            for (int i = 0; i < magazine; i++)
            {
                var mark = VisorGraphic.Slanted(1826f - pitch * i - 0.37f * pitch, RoundsY - 7f, width, 13f, slant);
                rounds.Line(mark, 2.2f, A(UITheme.Tint, 0.86f), true, 0f);
                if (i < ammo) rounds.Fill(mark, live, 3f);
                else
                {
                    rounds.Fill(mark, A(UITheme.Tint, 0.86f));
                    rounds.Line(mark, 1.1f, A(UITheme.TextDim, 0.86f), true, 0f);
                }
            }
        }

        /// <summary>A ball of blood in a ring of darts, spent from the end. A reload crushes it to nothing, then it gathers again.</summary>
        void DrawOrb(int darts, int left, Color live, Color hero, float reloaded)
        {
            float size = reloaded >= 1f ? 1f : reloaded < 0.2f ? 1f - reloaded / 0.2f : Mathf.SmoothStep(0f, 1f, (reloaded - 0.35f) / 0.65f);
            rounds.Dot(OrbX, OrbY, 45f, A(UITheme.Tint, 0.72f));
            if (size > 0.02f)
            {
                rounds.Dot(OrbX, OrbY, 34f * size, A(hero, 0.67f));
                rounds.Arc(OrbX, OrbY, 34f * size, 1.5f, 0f, 360f, UITheme.Text, 0f);
            }
            rounds.Arc(OrbX, OrbY, 46f, 1.75f, 0f, 360f, A(hero, 0.93f), 3f);
            float step = 360f / darts, gap = darts > 1 ? step * 0.14f : 0f;
            Color lit = live == UITheme.Visor ? UITheme.Text : live;
            for (int i = 0; i < darts; i++)
            {
                float from = 90f - step * (i + 1) + gap, to = 90f - step * i - gap;
                if (i < left) rounds.Arc(OrbX, OrbY, 41f, 5.8f, from, to, lit, 0f);
                else rounds.Arc(OrbX, OrbY, 41f, 1.5f, from, to, A(UITheme.TextDim, 0.7f), 0f);
            }
        }

        /// <summary>The one bomb: a mushroom that grows back, with a ring that closes as it does.</summary>
        void DrawCap(float grown, Color hero)
        {
            rounds.Dot(CapX, CapY, 41f, A(UITheme.Tint, 0.77f));
            rounds.Arc(CapX, CapY, 41f, 2.1f, 0f, 360f, UITheme.TextDim, 0f);
            if (grown > 0f) rounds.Arc(CapX, CapY, 41f, 4.5f, 90f - 360f * Mathf.Clamp01(grown), 90f, hero, grown >= 1f ? 4f : 0f);
            var icon = HudArt.IconFor(CapIcon);
            if (icon != null) rounds.Glyph(icon.glyph, CapX, CapY, icon.scale * (0.51f + 0.49f * Mathf.Clamp01(grown)), UITheme.Text);
        }

        /// <summary>Time to the next swing, not ammunition: a beat lights at a time up to the end stop.</summary>
        void DrawSwing(int lit, Color hero)
        {
            for (int i = 0; i < SwingBeats; i++)
            {
                var beat = VisorGraphic.Slanted(1608f + 20f * i, 165f, 13f, 12f, 4f);
                rounds.Fill(beat, i < lit ? A(hero, 0.96f) : A(UITheme.Tint, 0.8f), i < lit ? 3f : 0f);
                rounds.Line(beat, 1.1f, UITheme.TextDim, true, 0f);
            }
            rounds.Segment(new Vector2(1831f, 161f), new Vector2(1825f, 189f), 3.1f, UITheme.Text, 0f);
        }
    }
}

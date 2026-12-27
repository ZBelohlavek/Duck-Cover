using System.Globalization;
using DuckAndCover.Game;
using UnityEngine;
using UnityEngine.UI;

namespace DuckAndCover.UI
{
    /// <summary>The player's own readouts: level and health, the weapon, the ability slots, the status line and the upgrade on offer.</summary>
    public sealed partial class HudView
    {
        static string Tenths(float seconds) => (Mathf.CeilToInt(seconds * 10f - 0.001f) * 0.1f).ToString("0.0", CultureInfo.InvariantCulture);
        static string Whole(float v) => Mathf.RoundToInt(v).ToString("#,0", CultureInfo.InvariantCulture);

        // ---- Level and health ----

        /// <summary>Each health cell is this many points, so heroes with more health get a longer bar.</summary>
        const float HealthPerCell = 25f;
        /// <summary>Health at or below this share of the maximum turns red with a warning sign.</summary>
        const float LowHealth = 0.25f;
        const float HurtHold = 0.20f, HurtGone = 0.46f, ArrowHold = 0.12f, ArrowGone = 0.40f, HealShown = 0.36f;
        const float BadgeX = 117f, BadgeY = 117f, HealthX = 199f, HealthY = 108f;
        /// <summary>The bar never grows past this, so the health number stays clear of the ability slots.</summary>
        const float WidestBar = 340f;

        VisorGraphic badge, bar, barEffects;
        Text levelText, xpText, heroName, healthTag, healthText, healthMax;
        object badgeKey, barKey;
        bool effectsDrawn;

        void BuildVitals(Transform f)
        {
            badge = UIKit.Lines(f, "LevelBadge");
            bar = UIKit.Lines(f, "Health");
            barEffects = UIKit.Lines(f, "HealthEffects");
            UIKit.Type(f, "LevelTag", BadgeX, 131f, 0, Face.Label, 12, UITheme.TextDim, 1.5f, "LEVEL");
            levelText = UIKit.Type(f, "Level", BadgeX, 89f, 0, Face.DisplayItalic, 51, UITheme.Text);
            UIKit.Type(f, "XpTag", HealthX, 75f, -1, Face.Label, 15, UITheme.Visor, 1.5f, "XP");
            xpText = UIKit.Type(f, "Xp", 237f, 75f, -1, Face.Display, 19, UITheme.TextDim, 0.5f);
            heroName = UIKit.Type(f, "Hero", HealthX, 160f, -1, Face.DisplayItalic, 26, UITheme.Text, 1f);
            healthTag = UIKit.Type(f, "HealthTag", 0f, 160f, -1, Face.Label, 13, UITheme.TextDim, 1.5f, "HEALTH");
            healthText = UIKit.Type(f, "HealthText", 0f, 107f, -1, Face.DisplayItalic, 61, UITheme.Health, 2f);
            healthMax = UIKit.Type(f, "HealthMax", 0f, 109f, -1, Face.DisplayItalic, 26, UITheme.Text, 0.8f);
        }

        void ShowVitals(HudModel m)
        {
            Color hero = UITheme.ForHero(m.heroId);
            bool top = m.xpNeeded <= 0f;
            float share = top ? 1f : Mathf.Clamp01(m.xp / m.xpNeeded);
            if (Changed(ref badgeKey, (m.heroId, m.level, Mathf.RoundToInt(share * 360f), Mathf.RoundToInt(m.xp), Mathf.RoundToInt(m.xpNeeded))))
            {
                levelText.text = m.level.ToString(CultureInfo.InvariantCulture);
                xpText.text = top ? "MAX" : Whole(m.xp) + " / " + Whole(m.xpNeeded);
                DrawBadge(share, hero);
            }

            float max = Mathf.Max(1f, m.maxHealth), hp = Mathf.Clamp(m.health, 0f, max);
            int cells = Mathf.Max(1, Mathf.CeilToInt(max / HealthPerCell - 0.001f));
            float pitch = Mathf.Min(28f, (WidestBar - 4f) / cells), width = pitch * cells + 4f;
            bool low = hp <= max * LowHealth;
            if (Changed(ref barKey, (m.heroId, m.heroName, Mathf.CeilToInt(hp), Mathf.RoundToInt(max))))
            {
                heroName.text = m.heroName;
                DrawBar(hp, max, cells, pitch, low ? UITheme.Danger : UITheme.Health, hero);
                float q = HealthX + width + 17f;
                healthText.text = Mathf.CeilToInt(hp).ToString(CultureInfo.InvariantCulture);
                healthText.color = low ? UITheme.Danger : UITheme.Health;
                healthMax.text = "/ " + Mathf.RoundToInt(max).ToString(CultureInfo.InvariantCulture);
                UIKit.Place(healthTag, Face.Label, q + 1f, 160f);
                UIKit.Place(healthText, Face.DisplayItalic, q - 4f, 107f);
                UIKit.Place(healthMax, Face.DisplayItalic, q + 4f + UIKit.WidthOf(healthText), 109f);
            }
            DrawBarEffects(m, hp, max, pitch, width, low);
        }

        void DrawBadge(float share, Color hero)
        {
            var g = badge;
            g.Clear();
            g.Arc(BadgeX, BadgeY, 59f, 3.5f, 0f, 360f, A(UITheme.TextDim, 0.35f), 0f);
            if (share > 0f) g.Arc(BadgeX, BadgeY, 59f, 4.75f, 90f, 90f - 360f * share, A(UITheme.Visor, 0.97f), Glow, share < 1f);
            g.Arc(BadgeX, BadgeY, 64f, 1.4f, 6f, 73f, A(hero, 0.70f), 0f);
            g.Arc(BadgeX, BadgeY, 64f, 1.4f, 186f, 255f, A(hero, 0.70f), 0f);
            var hex = VisorGraphic.Hexagon(BadgeX, BadgeY, 86f, 99f);
            g.Fill(hex, A(UITheme.Hex("#101D35"), 0.80f));
            g.Fill(hex, A(hero, 0.10f));
            g.Line(hex, 2.25f, hero, true, Glow);
            g.Line(new[] { hex[5] + new Vector2(5f, -3f), hex[0] + new Vector2(0f, -6f), hex[1] + new Vector2(-5f, -3f) }, 1f, A(UITheme.Visor, 0.77f), false, 0f);
            g.Commit();
        }

        /// <summary>A slanted cell's corners between two shares of its width.</summary>
        static Vector2[] Cell(float left, float pitch, float from, float to)
        {
            float w = pitch * 20f / 28f, slant = pitch * 7f / 28f;
            return VisorGraphic.Slanted(left + w * from, HealthY, w * (to - from), 26f, slant);
        }

        void DrawBar(float hp, float max, int cells, float pitch, Color fill, Color hero)
        {
            var g = bar;
            g.Clear();
            for (int i = 0; i < cells; i++)
            {
                float left = HealthX + pitch * i, holds = Mathf.Min(HealthPerCell, max - i * HealthPerCell);
                float part = Mathf.Clamp01((hp - i * HealthPerCell) / holds);
                var cell = Cell(left, pitch, 0f, 1f);
                if (part < 1f)
                {
                    g.Fill(cell, A(UITheme.Tint, 0.90f));
                    g.Fill(cell, A(UITheme.TextDim, 0.17f));
                    g.Line(cell, 1.3f, A(UITheme.TextDim, 0.90f), true, 0f);
                }
                if (part > 0f) g.Fill(Cell(left, pitch, 0f, part), fill, part >= 1f ? 5f : 0f);
            }
            // Three slashes in the hero's colour after the name, and a hairline to the bar's end.
            float x = Mathf.Max(293f, HealthX + UIKit.WidthOf(heroName) + 14f), end = HealthX + pitch * cells + 4f;
            for (int i = 0; i < 3; i++) g.Fill(VisorGraphic.Slanted(x + i * 8f, 161f, 4.5f, 13f, 3f), A(hero, 1f - i * 0.24f));
            if (end > x + 32f) g.Segment(new Vector2(x + 32f, 166f), new Vector2(end, 166f), 1.4f, A(UITheme.Visor, 0.58f), 0f);
            g.Commit();
        }

        /// <summary>What just happened to the player's health: cells lost, healing, where a hit came from, and the low warning.</summary>
        void DrawBarEffects(HudModel m, float hp, float max, float pitch, float width, bool low)
        {
            bool healing = m.sinceHealed < HealShown, hurt = m.sinceHurt < HurtGone;
            bool any = low || healing || hurt;
            if (!any && !effectsDrawn) return;
            effectsDrawn = any;
            var g = barEffects;
            g.Clear();
            float At(float points) => HealthX + pitch * points / HealthPerCell;
            if (hurt)
            {
                float fade = 1f - Mathf.Clamp01((m.sinceHurt - HurtHold) / (HurtGone - HurtHold));
                float before = Mathf.Min(m.healthBefore, max);
                for (int i = Mathf.FloorToInt(hp / HealthPerCell); i * HealthPerCell < before; i++)
                {
                    float from = Mathf.Clamp01(hp / HealthPerCell - i), to = Mathf.Clamp01(before / HealthPerCell - i);
                    if (to > from) g.Fill(Cell(HealthX + pitch * i, pitch, from, to), A(UITheme.Danger, 0.66f * fade));
                }
                g.Segment(new Vector2(205f, 103f), new Vector2(HealthX + width - 6f, 103f), 3f, A(UITheme.Danger, fade), 4f);
            }
            else if (healing)
            {
                g.Segment(new Vector2(203f, 103f), new Vector2(At(hp) + 6f, 103f), 2f, A(UITheme.Health, 0.86f), 4f);
                float t = m.sinceHealed / HealShown, rise = 10f * t;
                float x = Mathf.Min(At(hp), HealthX + width - 40f);
                for (int i = 0; i < 3; i++)
                {
                    float px = x + (i - 1) * 31f, py = (i == 1 ? 153f : 146f) + rise;
                    Color plus = A(UITheme.Health, 1f - t);
                    g.Segment(new Vector2(px - 5f, py), new Vector2(px + 5f, py), 2f, plus, 3f);
                    g.Segment(new Vector2(px, py - 5f), new Vector2(px, py + 5f), 2f, plus, 3f);
                }
            }
            if (low) Warning(g, 186f, 127f, 20f);
            if (m.sinceHurt < ArrowGone && !float.IsNaN(m.hurtFrom))
            {
                // Beside the health number, or above it when a long bar leaves no room before the slots.
                float textEnd = HealthX + width + 21f + UIKit.WidthOf(healthText) + UIKit.WidthOf(healthMax);
                bool beside = textEnd < 640f;
                float cx = beside ? textEnd + 30f : textEnd - 60f, cy = beside ? 121f : 206f;
                float alpha = 0.97f * (1f - Mathf.Clamp01((m.sinceHurt - ArrowHold) / (ArrowGone - ArrowHold)));
                float a = m.hurtFrom * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                Vector2 P(float x, float y) => new Vector2(cx + x * cos - y * sin, cy + x * sin + y * cos);
                Vector2 l = P(-34f, -1f), tip = P(0f, 19f), r = P(34f, -1f), notch = P(0f, 6f);
                g.Line(new[] { l, tip, r, notch }, 2.8f, A(UITheme.Tint, alpha), true, 0f);
                g.Fill(new[] { l, tip, notch }, A(UITheme.Danger, alpha));
                g.Fill(new[] { r, tip, notch }, A(UITheme.Danger, alpha));
            }
            g.Commit();
        }

        /// <summary>A small warning triangle.</summary>
        static void Warning(VisorGraphic g, float cx, float cy, float size)
        {
            float h = size * 0.5f;
            var triangle = new[] { new Vector2(cx - h, cy - h * 0.85f), new Vector2(cx + h, cy - h * 0.85f), new Vector2(cx, cy + h * 0.9f) };
            g.Fill(triangle, A(UITheme.Tint, 0.85f));
            g.Line(triangle, 1.5f, UITheme.Warning, true, 3f);
            g.Segment(new Vector2(cx, cy - h * 0.12f), new Vector2(cx, cy + h * 0.38f), 1.7f, UITheme.Warning, 0f);
            g.Dot(cx, cy - h * 0.5f, 1.1f, UITheme.Warning);
        }

        // ---- The weapon ----

        const float AmmoRight = 1753f, RoundsRight = 1829f, RoundsY = 185f, RoundsWidth = 270f;
        VisorGraphic rounds, reload;
        Text ammoText, magazineText, weaponText, reloadText;
        object roundsKey, reloadKey;

        void BuildWeapon(Transform f)
        {
            var rule = UIKit.Lines(f, "WeaponRule");
            Color line = A(UITheme.Visor, 0.83f);
            rule.Line(new[] { new Vector2(1446f, 73f), new Vector2(1626f, 73f), new Vector2(1638f, 85f), new Vector2(1836f, 85f) }, 1.65f, line, false, 4f);
            rule.Fill(VisorGraphic.Regular(1632f, 79f, 4f, 4, 90f), UITheme.Visor, 3f);
            rule.Commit();
            rounds = UIKit.Lines(f, "Rounds");
            reload = UIKit.Lines(f, "Reload");
            ammoText = UIKit.Type(f, "Ammo", AmmoRight, 109f, 1, Face.DisplayItalic, 77, UITheme.Text, 2.5f);
            magazineText = UIKit.Type(f, "Magazine", 1830f, 111f, 1, Face.DisplayItalic, 32, UITheme.TextDim);
            weaponText = UIKit.Type(f, "Weapon", 1834f, 54f, 1, Face.DisplayItalic, 21, UITheme.Text, 1f);
            reloadText = UIKit.Type(f, "ReloadText", 1650f, 125f, 1, Face.Display, 21, UITheme.Text, 1f);
        }

        void ShowWeapon(HudModel m)
        {
            weaponText.text = m.weapon;
            int mag = Mathf.Max(1, m.magazine);
            bool low = m.ammo * 4 <= mag;
            Color live = m.ammo <= 0 ? UITheme.Danger : low ? UITheme.Warning : m.healRounds ? UITheme.Health : UITheme.Visor;
            if (Changed(ref roundsKey, (m.ammo, mag, m.noAmmo, live)))
            {
                ammoText.text = m.noAmmo ? "" : m.ammo.ToString(CultureInfo.InvariantCulture);
                ammoText.color = live == UITheme.Visor ? UITheme.Text : live;
                magazineText.text = m.noAmmo ? "" : "/ " + mag.ToString(CultureInfo.InvariantCulture);
                DrawRounds(m.noAmmo ? 0 : mag, m.ammo, live);
            }
            string says = m.noAmmo ? "" : m.reloading ? "RELOADING" : m.ammo <= 0 ? "PRESS R" : m.healRounds ? "HEALING ROUNDS" : "";
            reloadText.text = says;
            reloadText.color = m.healRounds && !m.reloading ? UITheme.Health : UITheme.Text;
            bool warn = !m.noAmmo && !m.reloading && low && m.ammo > 0;
            if (!Changed(ref reloadKey, (m.reloading && !m.noAmmo, warn && says == "", m.reloading ? Mathf.RoundToInt(m.reloadShare * 316f) : 0))) return;
            var g = reload;
            g.Clear();
            if (m.reloading && !m.noAmmo)
            {
                g.Fill(VisorGraphic.Slanted(1490f, 103f, 158f, 6f, 2f), A(UITheme.Tint, 0.75f));
                g.Line(VisorGraphic.Slanted(1490f, 103f, 158f, 6f, 2f), 1f, UITheme.TextDim, true, 0f);
                float share = Mathf.Clamp01(m.reloadShare);
                if (share > 0f) g.Fill(VisorGraphic.Slanted(1490f, 103f, 158f * share, 6f, 2f), UITheme.Visor, 4f);
            }
            if (warn && says == "") Warning(g, 1634f, 151f, 20f);
            g.Commit();
        }

        /// <summary>A mark for each round, spent ones hollow, right to left. Magazines past 40 share 20 marks.</summary>
        void DrawRounds(int magazine, int ammo, Color live)
        {
            var g = rounds;
            g.Clear();
            int marks = magazine <= 40 ? magazine : 20;
            int full = magazine <= 0 ? 0 : magazine == marks ? ammo : Mathf.CeilToInt(ammo * marks / (float)magazine);
            float pitch = marks > 1 ? Mathf.Min(10f, RoundsWidth / (marks - 1)) : 10f, size = pitch / 10f;
            for (int i = 0; i < marks; i++)
            {
                float x = RoundsRight - pitch * i;
                g.Dot(x, RoundsY, 4.15f * size, A(UITheme.Tint, 0.69f));
                if (i < full) g.Dot(x, RoundsY, 3.7f * size, live, 3f);
                else g.Ring(x, RoundsY, 3.1f * size, 1.35f, A(UITheme.TextDim, 0.79f));
            }
            g.Commit();
        }

        // ---- The ability slots ----

        const float SlotWidth = 118f, SlotHeight = 68f, SlotSlant = 12f, SlotBottom = 72f, SlotPitch = 158f;
        const int CooldownSize = 39;

        sealed class Slot
        {
            public VisorGraphic lines;
            public Text key, big, small, name, extra;
            public object drawn;
        }
        readonly Slot[] slots = new Slot[3];

        void BuildSlots(Transform f)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                float cx = SlotX(i);
                slots[i] = new Slot
                {
                    lines = UIKit.Lines(f, "Ability" + i),
                    key = UIKit.Type(f, "AbilityKey" + i, cx - 39f, 145f, 0, Face.DisplayItalic, 22, UITheme.Text),
                    big = UIKit.Type(f, "AbilityTime" + i, cx, 94f, 0, Face.DisplayItalic, CooldownSize, UITheme.Text),
                    small = UIKit.Type(f, "AbilityNote" + i, cx, 79f, 0, Face.Display, 17, UITheme.Visor, 1f),
                    name = UIKit.Type(f, "AbilityName" + i, cx, 46f, 0, Face.Display, 20, UITheme.Text, 0.45f),
                    extra = UIKit.Type(f, "AbilityExtra" + i, cx + 54f, 118f, 1, Face.Display, 17, UITheme.Visor),
                };
            }
        }

        static float SlotX(int i) => MidX + (i - 1) * SlotPitch;

        /// <summary>The corners of a slot's lower part, up to a share of its height.</summary>
        static Vector2[] SlotShape(float cx, float share = 1f) =>
            VisorGraphic.Slanted(cx - 65f, SlotBottom, SlotWidth, SlotHeight * share, SlotSlant * share);

        void ShowSlot(int i, SlotModel m, Color hero)
        {
            var s = slots[i];
            float cx = SlotX(i);
            string big = m.state == SlotState.Cooldown ? Tenths(m.left) : "";
            float share = m.state == SlotState.Held || m.state == SlotState.Ready ? m.strength : m.total > 0f ? Mathf.Clamp01(m.left / m.total) : 0f;
            string small = m.state == SlotState.Held ? "HELD" : m.state == SlotState.Passive ? "PASSIVE" : m.state == SlotState.Active ? (m.left > 0f ? Tenths(m.left) : "CAST") : "";
            if (!Changed(ref s.drawn, (m.state, m.abilityId, m.key, m.title, (big, small, m.extra), Mathf.RoundToInt(share * 226f), (m.charges, m.maxCharges)))) return;

            var g = s.lines;
            g.Clear();
            bool empty = m.state == SlotState.Empty, blocked = m.state == SlotState.Blocked;
            s.key.text = empty || m.state == SlotState.Passive ? "" : m.key;
            s.big.text = big;
            s.small.text = small;
            s.small.color = m.state == SlotState.Passive ? UITheme.Text : UITheme.Visor;
            s.extra.text = empty || blocked ? "" : m.extra ?? "";
            UIKit.Fit(s.name, Face.Display, empty ? "" : m.title, cx, 46f, 164f, 20, 16);
            if (empty) { g.Commit(); return; }

            // The well: midnight glass, washed with the hero's colour, dark just outside its edge.
            var shape = SlotShape(cx);
            Color midnight = UITheme.Hex("#0F2342");
            g.Line(shape, 6f, A(UITheme.Tint, 0.45f), true, 0f);
            g.Shaded(cx - 65f, SlotBottom, SlotWidth, SlotHeight, SlotSlant,
                     (0f, A(UITheme.Hex("#1E3657"), 0.68f)), (0.23f, A(UITheme.Hex("#172C4D"), 0.50f)), (1f, A(midnight, 0.62f)));
            g.Fill(shape, A(hero, blocked || m.state == SlotState.Cooldown ? 0.03f : m.state == SlotState.Ready ? 0.145f : 0.22f));

            if (m.state == SlotState.Cooldown && share > 0f)
            {
                // The wait drains like a tank; its surface breaks where it would cross the number.
                g.Fill(SlotShape(cx, share), A(hero, 0.39f));
                float y = SlotBottom + SlotHeight * share, left = cx - 65f + SlotSlant * share, right = left + SlotWidth;
                Color surface = A(UITheme.Visor, 0.85f);
                if (y > 88f && y < 126f)
                {
                    g.Segment(new Vector2(left, y), new Vector2(cx - 34f, y), 1.55f, surface, 3f);
                    g.Segment(new Vector2(cx + 34f, y), new Vector2(right, y), 1.55f, surface, 3f);
                }
                else g.Segment(new Vector2(left, y), new Vector2(right, y), 1.55f, surface, 3f);
            }

            Color rim = blocked ? A(hero, 0.75f) : hero;
            g.Line(shape, 1.7f, rim, true, blocked || m.state == SlotState.Cooldown ? 3f : 7f);
            // Elbows at two opposite corners.
            Vector2 a = shape[3], b = shape[1];
            g.Line(new[] { a + new Vector2(28f, 0f), a, a + (shape[0] - a) * 0.3f }, 2.6f, rim, false, 0f);
            g.Line(new[] { b + new Vector2(-28f, 0f), b, b + (shape[2] - b) * 0.3f }, 2.6f, rim, false, 0f);
            g.Line(VisorGraphic.Slanted(cx - 60f, SlotBottom + 4f, SlotWidth - 8f, SlotHeight - 8f, SlotSlant * 60f / 68f), 0.9f, A(hero, 0.42f), true, 0f);

            if (s.key.text != "")
            {
                var cap = VisorGraphic.Slanted(cx - 55f, 139f, 27f, 27f, 5f);
                g.Fill(cap, A(UITheme.Tint, 0.97f));
                g.Fill(cap, A(hero, 0.30f));
                g.Line(cap, 1.5f, hero, true, 3f);
            }

            var icon = HudArt.IconFor(m.abilityId);
            void Draw(float y, float scale, Color c)
            {
                if (icon != null) g.Glyph(icon.glyph, cx, y, icon.scale * scale, c);
                else g.Fill(VisorGraphic.Regular(cx, y, 13f * scale, 4, 90f), c); // nobody has drawn this one
            }
            Color light = UITheme.Visor;
            switch (m.state)
            {
                case SlotState.Ready:
                    Draw(106f, 1f, UITheme.Text);
                    g.Segment(shape[0], shape[1], 2.5f, A(hero, 0.96f), 7f);
                    g.Segment(new Vector2(cx - 44f, 81f), new Vector2(cx - 31f, 81f), 1.5f, A(light, 0.83f), 0f);
                    if (m.maxCharges <= 1 && string.IsNullOrEmpty(m.extra)) g.Segment(new Vector2(cx + 30f, 131f), new Vector2(cx + 43f, 131f), 1.5f, A(light, 0.83f), 0f);
                    // A shield that took damage and isn't whole again yet.
                    if (m.strength > 0f && m.strength < 0.999f) Rail(g, cx, m.strength, hero);
                    break;
                case SlotState.Held:
                    Draw(112f, 0.72f, UITheme.Text);
                    g.Segment(shape[0], shape[1], 2.5f, light, Glow);
                    g.Segment(shape[3], shape[2], 2.5f, light, Glow);
                    Rail(g, cx, m.strength, hero);
                    break;
                case SlotState.Active:
                    Draw(112f, 0.72f, UITheme.Text);
                    g.Segment(shape[3], shape[2], 2.5f, light, Glow);
                    if (m.left > 0f) Rail(g, cx, share, hero);
                    break;
                case SlotState.Passive:
                    Draw(113f, 0.75f, hero);
                    for (int side = -1; side <= 1; side += 2)
                        for (int k = 0; k < 2; k++)
                            g.Segment(new Vector2(cx + side * 44f + k * 5f - 4f, 99f), new Vector2(cx + side * 44f + k * 5f, 107f), 1.4f, hero, 0f);
                    break;
                case SlotState.Blocked:
                    Hatch(g, cx);
                    Draw(106f, 0.86f, A(UITheme.TextDim, 0.37f));
                    g.Segment(new Vector2(cx - 25f, 85f), new Vector2(cx + 25f, 127f), 7f, A(UITheme.Tint, 0.8f), 0f, true);
                    g.Segment(new Vector2(cx - 25f, 85f), new Vector2(cx + 25f, 127f), 4.4f, UITheme.TextDim, 0f, true);
                    Lock(g, cx + 34f, 92f);
                    break;
            }
            if (m.maxCharges > 1 && !blocked)
                for (int c = 0; c < m.maxCharges; c++)
                {
                    float x = cx + 46f - 14f * (m.maxCharges - 1 - c);
                    if (c < m.charges) g.Fill(VisorGraphic.Regular(x, 125f, 5f, 4, 90f), light, 3f);
                    else g.Line(VisorGraphic.Regular(x, 125f, 5f, 4, 90f), 1.3f, UITheme.TextDim, true, 0f);
                }
            g.Commit();
        }

        /// <summary>The strip along a slot's foot: time or strength left.</summary>
        static void Rail(VisorGraphic g, float cx, float share, Color hero)
        {
            g.Segment(new Vector2(cx - 62f, 76f), new Vector2(cx + 51f, 76f), 2.4f, A(hero, 0.53f), 0f);
            share = Mathf.Clamp01(share);
            if (share > 0f) g.Segment(new Vector2(cx - 62f, 76f), new Vector2(cx - 62f + 113f * share, 76f), 2.4f, UITheme.Visor, 4f);
        }

        /// <summary>Slanted hatching across a slot, kept inside its slanted sides.</summary>
        static void Hatch(VisorGraphic g, float cx)
        {
            const float lean = 0.625f; // 32 degrees from upright
            float side = SlotSlant / SlotHeight;
            for (float at = -58f - SlotHeight * lean; at < 53f; at += 8f)
            {
                // A line x = at + lean * h over the slot's height h, cut where it leaves the sides x = -65 or 53 + side * h.
                float low = Mathf.Max(0f, (-65f - at) / (lean - side)), high = Mathf.Min(SlotHeight, (53f - at) / (lean - side));
                if (high - low < 3f) continue;
                g.Segment(new Vector2(cx + at + lean * low, SlotBottom + low), new Vector2(cx + at + lean * high, SlotBottom + high), 1f, A(UITheme.TextDim, 0.18f), 0f);
            }
        }

        static void Lock(VisorGraphic g, float cx, float cy)
        {
            var hex = VisorGraphic.Hexagon(cx, cy, 27f, 31f);
            g.Fill(hex, A(UITheme.Tint, 0.95f));
            g.Line(hex, 1.5f, UITheme.TextDim, true, 0f);
            g.Arc(cx, cy + 1f, 4f, 1.7f, 0f, 180f, UITheme.Text, 0f);
            g.Fill(VisorGraphic.Slanted(cx - 6f, cy - 8f, 12f, 9f, 0f), UITheme.Text);
            g.Segment(new Vector2(cx, cy - 5f), new Vector2(cx, cy - 2.5f), 1.6f, UITheme.Tint, 0f);
        }

        // ---- The status line ----

        const int StatusRows = 2;
        const float StatusY = 192f, StatusStep = 40f;
        VisorGraphic statusLines;
        readonly Text[] statusTexts = new Text[StatusRows], statusTimes = new Text[StatusRows];
        object statusKey;

        void BuildStatus(Transform f)
        {
            statusLines = UIKit.Lines(f, "Status");
            for (int i = 0; i < StatusRows; i++)
            {
                statusTexts[i] = UIKit.Type(f, "StatusText" + i, MidX, StatusY + i * StatusStep, -1, Face.Display, 20, UITheme.Text, 1.5f);
                statusTimes[i] = UIKit.Type(f, "StatusTime" + i, MidX, StatusY + i * StatusStep, -1, Face.DisplayItalic, 22, UITheme.Visor);
            }
        }

        static Color ColorOf(StatusKind kind) => kind == StatusKind.Warning ? UITheme.Warning : kind == StatusKind.Danger ? UITheme.Danger : kind == StatusKind.Blocked ? UITheme.TextDim : UITheme.Visor;

        void ShowStatus(HudModel m)
        {
            int hash = m.status.Count;
            foreach (var s in m.status) hash = (hash, s.text, s.kind, Mathf.CeilToInt(s.left * 10f)).GetHashCode();
            if (!Changed(ref statusKey, hash)) return;
            var g = statusLines;
            g.Clear();
            for (int i = 0; i < StatusRows; i++)
            {
                if (i >= m.status.Count) { statusTexts[i].text = statusTimes[i].text = ""; continue; }
                var s = m.status[i];
                Color tone = ColorOf(s.kind);
                float y = StatusY + i * StatusStep, middle = y + 7f;
                bool sign = s.kind == StatusKind.Target || s.kind == StatusKind.Danger || s.kind == StatusKind.Blocked;
                statusTexts[i].text = s.text;
                statusTexts[i].color = s.kind == StatusKind.Warning || s.kind == StatusKind.Danger ? tone : UITheme.Text;
                statusTimes[i].text = s.left > 0f ? Tenths(s.left) : "";
                statusTimes[i].color = tone;
                // Laid out around the middle: sign, words, time. The time's room is fixed so the line doesn't jitter.
                float words = UIKit.WidthOf(statusTexts[i]), time = s.left > 0f ? 46f : 0f, mark = sign ? 36f : 0f;
                float left = MidX - (mark + words + time) * 0.5f, right = left + mark + words + time;
                UIKit.Place(statusTexts[i], Face.Display, left + mark, y);
                UIKit.Place(statusTimes[i], Face.DisplayItalic, left + mark + words + 14f, y);
                Color k = UITheme.Tint;
                if (s.kind == StatusKind.Blocked)
                {
                    float w = right - left + 36f;
                    Glass(g, left - 23f, y - 10f, w, 34f, 10f);
                    g.Line(VisorGraphic.Slanted(left - 23f, y - 10f, w, 34f, 10f), 1.1f, UITheme.TextDim, true, 0f);
                    float x = left + 10f;
                    g.Segment(new Vector2(x - 6.5f, middle - 6.5f), new Vector2(x + 6.5f, middle + 6.5f), 2f, UITheme.TextDim, 0f);
                    g.Segment(new Vector2(x - 6.5f, middle + 6.5f), new Vector2(x + 6.5f, middle - 6.5f), 2f, UITheme.TextDim, 0f);
                    continue;
                }
                g.Strip(y - 9f, y + 23f, (left - 40f, A(k, 0f)), (left - 10f, A(k, 0.34f)), (MidX, A(k, 0.46f)), (right + 10f, A(k, 0.34f)), (right + 40f, A(k, 0f)));
                g.Segment(new Vector2(left - 34f, y - 5f), new Vector2(left - 14f, y - 5f), 1.6f, A(tone, 0.9f), 3f);
                g.Segment(new Vector2(right + 14f, y + 19f), new Vector2(right + 34f, y + 19f), 1.6f, A(tone, 0.9f), 3f);
                if (sign) g.Glyph(Target, left + 13f, middle, 0.6f, tone);
            }
            g.Commit();
        }

        static readonly GlyphPath Target = GlyphPath.Parse("M-20 -7V-17H-10 M10 -17H20V-7 M20 7V17H10 M-10 17H-20V7 M0 -10L10 0L0 10L-10 0Z", 3.3f)
            .With(GlyphPath.Parse("M0 -4L4 0L0 4L-4 0Z"));

        // ---- The upgrade on offer ----

        const float ChoiceTop = 724f, OptionPitch = 103f, OptionLean = 13f, BodyLine = 21f;
        const int BodySize = 17;
        RectTransform choice;
        VisorGraphic choiceGlass, choiceHold;
        Text choiceHeader, choicePrompt;
        readonly Text[] choiceNames = new Text[2], choiceTexts = new Text[2], choiceKeys = new Text[2], choiceHolds = new Text[2];
        readonly Vector2[] optionAt = new Vector2[2];
        object choiceKey, choiceHoldKey;

        void BuildChoice(Transform f)
        {
            choice = UIKit.Rect(f, "Choice", Vector2.zero, Vector2.zero, new Vector2(1920f, 1080f));
            choiceGlass = UIKit.Lines(choice, "ChoiceGlass");
            choiceHold = UIKit.Lines(choice, "ChoiceHold");
            choiceHeader = UIKit.Type(choice, "ChoiceLevel", 1430f, 696f, -1, Face.DisplayItalic, 24, UITheme.Visor, 1f);
            choicePrompt = UIKit.Type(choice, "ChoicePrompt", 1530f, 696f, -1, Face.Display, 20, UITheme.Text, 1f);
            for (int i = 0; i < 2; i++)
            {
                choiceKeys[i] = UIKit.Type(choice, "ChoiceKey" + i, 0f, 0f, 0, Face.DisplayItalic, 26, UITheme.Text, 0f, i == 0 ? "Z" : "V");
                choiceHolds[i] = UIKit.Type(choice, "ChoiceHold" + i, 0f, 0f, -1, Face.Label, 12, UITheme.TextDim, 0.5f, "HOLD");
                choiceNames[i] = UIKit.Type(choice, "ChoiceName" + i, 0f, 0f, -1, Face.Display, 26, UITheme.Text);
                choiceTexts[i] = UIKit.Type(choice, "ChoiceText" + i, 0f, 0f, -1, Face.Body, BodySize, UITheme.TextDim);
                choiceTexts[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                choiceTexts[i].rectTransform.sizeDelta = new Vector2(392f, 90f);
            }
        }

        void ShowChoice(HudModel m)
        {
            SetActive(choice, m.choice);
            if (!m.choice) return;
            Color hero = UITheme.ForHero(m.heroId);
            if (Changed(ref choiceKey, (m.heroId, m.choiceLevel, m.choiceKind, m.choiceNames[0], m.choiceNames[1], (m.choiceTexts[0], m.choiceTexts[1])))) DrawChoice(m, hero);
            if (!Changed(ref choiceHoldKey, (m.choiceHeld, Mathf.RoundToInt(m.choiceProgress * 74f), m.choiceLevel, m.heroId))) return;
            var g = choiceHold;
            g.Clear();
            if (m.choiceHeld >= 0 && m.choiceHeld < 2 && m.choiceProgress > 0f)
            {
                Vector2 o = optionAt[m.choiceHeld];
                g.Fill(VisorGraphic.Slanted(o.x - 3f, o.y - 39f, 37f, 39f, 8f), A(hero, 0.25f));
                g.Segment(new Vector2(o.x - 3f, o.y - 39f), new Vector2(o.x - 3f + 37f * Mathf.Clamp01(m.choiceProgress), o.y - 39f), 3.5f, UITheme.Visor, 5f);
            }
            g.Commit();
        }

        void DrawChoice(HudModel m, Color hero)
        {
            choiceHeader.text = "LEVEL " + m.choiceLevel.ToString(CultureInfo.InvariantCulture);
            choicePrompt.text = "CHOOSE A " + m.choiceKind;
            UIKit.Place(choicePrompt, Face.Display, 1430f + UIKit.WidthOf(choiceHeader) + 16f, 696f);

            // Lay the two options out, each as tall as its description needs, before the glass behind them.
            float y = 661f;
            for (int i = 0; i < 2; i++)
            {
                float x = 1420f - OptionLean * i;
                optionAt[i] = new Vector2(x, y);
                choiceNames[i].text = m.choiceNames[i];
                choiceTexts[i].text = m.choiceTexts[i];
                UIKit.Place(choiceKeys[i], Face.DisplayItalic, x + 19f, y - 29f);
                UIKit.Place(choiceHolds[i], Face.Label, x - 3f, y - 59f);
                UIKit.Place(choiceNames[i], Face.Display, x + 60f, y - 25f);
                UIKit.Place(choiceTexts[i], Face.Body, x + 60f, y - 52f);
                int lines = Mathf.Max(1, Mathf.RoundToInt(choiceTexts[i].preferredHeight / BodyLine));
                y -= OptionPitch + (lines - 1) * BodyLine;
            }
            float bottom = y + 3f;

            var g = choiceGlass;
            g.Clear();
            Color k = UITheme.Tint;
            g.Strip(bottom, ChoiceTop, (1311f, A(k, 0f)), (1440f, A(k, 0.62f)), (1900f, A(k, 0.48f)), (1920f, A(k, 0.40f)));
            Color rail = A(UITheme.Visor, 0.86f);
            g.Segment(new Vector2(1406f, ChoiceTop), new Vector2(1882f, ChoiceTop), 1.4f, rail, 4f);
            g.Segment(new Vector2(1385f, bottom), new Vector2(1851f, bottom), 1.4f, rail, 4f);
            g.Segment(new Vector2(1424f, 681f), new Vector2(1878f, 681f), 1.4f, A(UITheme.Visor, 0.6f), 0f);
            float end = 1430f + UIKit.WidthOf(choiceHeader) + 16f + UIKit.WidthOf(choicePrompt) + 18f;
            g.Line(new[] { new Vector2(1424f, 687f), new Vector2(end, 687f), new Vector2(end + 14f, 701f), new Vector2(1882f, 701f) }, 1.2f, A(hero, 0.68f), false, 3f);
            for (int i = 0; i < 2; i++)
            {
                float x = optionAt[i].x, top = optionAt[i].y;
                var cap = VisorGraphic.Slanted(x - 3f, top - 39f, 37f, 39f, 8f);
                g.Fill(cap, A(UITheme.Tint, 0.9f));
                g.Fill(cap, A(hero, 0.25f));
                g.Line(cap, 1.7f, hero, true, Glow);
                float foot = (i == 0 ? optionAt[1].y : y) + 26f;
                if (i == 0) g.Segment(new Vector2(x - 3f, foot), new Vector2(x + 440f, foot), 1f, A(UITheme.Visor, 0.40f), 0f);
            }
            g.Commit();
        }
    }
}

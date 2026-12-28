using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DuckAndCover.Core;
using DuckAndCover.Game;
using DuckAndCover.UI;
using SkiaSharp;
using UnityEngine;

namespace HudPreviewTool
{
    /// <summary>
    /// Draws the HUD to pictures without Unity, for checking its look on a machine that has none. It runs the game's own
    /// HudView on made-up matches. Unity's text and blending differ a little, so a real capture still has the last word.
    ///
    ///   dotnet run --project Tools/hudpreview -- outFolder [--background picture] [--only name] [--scale 1]
    /// </summary>
    static class Program
    {
        static int Main(string[] args)
        {
            string folder = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : "Logs/hudpreview";
            string Option(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            string only = Option("--only"), behind = Option("--background");
            int scale = int.Parse(Option("--scale") ?? "1");
            Directory.CreateDirectory(folder);
            using var background = behind == null ? null : SKBitmap.Decode(behind);
            if (behind != null && background == null) { Console.WriteLine("Can't read the picture " + behind); return 1; }
            foreach (var (name, model, bars) in Scenes.All())
            {
                if (only != null && !name.Contains(only)) continue;
                var root = new GameObject("Screen", typeof(RectTransform));
                root.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
                foreach (var bar in bars)
                {
                    var at = new GameObject("Head", typeof(RectTransform));
                    at.transform.SetParent(root.transform, false);
                    at.GetComponent<RectTransform>().anchoredPosition = new Vector2(bar.x - 960f, bar.y - 540f);
                    OverheadBar.Create(at.transform, default, 198f, 0).Show(bar.health, bar.friendly, bar.level, null);
                }
                new HudView(root.transform).Show(model);
                Save(root, background, scale, Path.Combine(folder, name + ".png"));
            }
            if (only == null || "reticles".Contains(only)) Save(ReticleSheet(), background, Math.Max(2, scale), Path.Combine(folder, "reticles.png"));
            if (only == null || "icons".Contains(only)) Save(IconSheet(), background, Math.Max(2, scale), Path.Combine(folder, "icons.png"));
            Console.WriteLine(Debug.Problems == 0 ? "HUD PREVIEW DONE" : "HUD PREVIEW FAILED: " + Debug.Problems + " problems");
            return Debug.Problems == 0 ? 0 : 1;
        }

        static void Save(GameObject root, SKBitmap background, int scale, string file)
        {
            using var picture = Painter.Paint(root.transform, background, scale, new Color(0.30f, 0.38f, 0.36f));
            using (var image = SKImage.FromBitmap(picture))
            using (var data = image.Encode(SKEncodedImageFormat.Png, 90))
            using (var stream = File.Create(file)) data.SaveTo(stream);
            Console.WriteLine(file);
        }

        /// <summary>Every hero's reticle in every state: a column a hero, at twice its size in play.</summary>
        static GameObject ReticleSheet()
        {
            var root = new GameObject("Screen", typeof(RectTransform));
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            var heroes = new (string id, string name, string[] own)[]
            {
                ("lancer", "LANCER", new[] { ReticleStates.Marked }), ("bulwark", "BULWARK", new[] { ReticleStates.ShieldUp }),
                ("mender", "MENDER", new[] { ReticleStates.HealingRounds, ReticleStates.WoundedAlly }), ("rigger", "RIGGER", new[] { ReticleStates.Cloaked, ReticleStates.Ambush }),
                ("warchief", "GASHRAK", new[] { ReticleStates.InReach }), ("skulk", "SKULK", new[] { ReticleStates.KnifeRange }),
                ("bolete", "BOLETE", new[] { ReticleStates.FrenzyTarget }), ("vampire", "NOCTURNE", new[] { ReticleStates.ClawRange }),
            };
            for (int i = 0; i < heroes.Length; i++)
            {
                var (id, name, own) = heroes[i];
                float x = 120f + i * 240f;
                Label(root, x, 1040f, name, 34, UITheme.ForHero(id));
                float y = 965f;
                foreach (string state in new[] { ReticleStates.Normal, ReticleStates.OnEnemy, ReticleStates.Hit, ReticleStates.HeadHit, ReticleStates.Kill }.Concat(own).Append(ReticleStates.Sight))
                {
                    var g = UIKit.Lines(root.transform, state);
                    bool confirms = state == ReticleStates.Hit || state == ReticleStates.HeadHit || state == ReticleStates.Kill;
                    HudArt.Draw(g, HudArt.Reticle(id, confirms ? ReticleStates.OnEnemy : state), x, y);
                    if (confirms) HudArt.Draw(g, HudArt.Reticle(id, state), x, y);
                    g.Commit();
                    if (!HudArt.HasReticle(id, state)) Debug.LogError(id + " has no reticle for " + state);
                    Label(root, x, y - 71f, state.Replace('_', ' ').ToUpperInvariant(), 17, UITheme.Text);
                    y -= 125f;
                }
            }
            return root;
        }

        /// <summary>Every hero's ability icons in E, F, X order: a column a hero, at twice their size in play.</summary>
        static GameObject IconSheet()
        {
            var root = new GameObject("Screen", typeof(RectTransform));
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            var heroes = new (string id, string name, string[] abilities)[]
            {
                ("lancer", "LANCER", new[] { "lancer_slip", "lancer_mark", "lancer_firebomb" }), ("bulwark", "BULWARK", new[] { "bulwark_rampart", "bulwark_drone", "bulwark_bulkhead" }),
                ("mender", "MENDER", new[] { "mender_canister", "mender_purge", "mender_rounds" }), ("rigger", "RIGGER", new[] { "rigger_cloak", "rigger_stim", "rigger_hush" }),
                ("warchief", "GASHRAK", new[] { "warchief_leap", "warchief_axe_throw", "warchief_rage" }), ("skulk", "SKULK", new[] { "skulk_shrapnel", "skulk_jungle_stalker", "skulk_knife" }),
                ("bolete", "BOLETE", new[] { "bolete_bloom", "bolete_rot", "bolete_frenzy" }), ("vampire", "NOCTURNE", new[] { "vampire_grasp", "vampire_bats", "vampire_sweep" }),
            };
            for (int i = 0; i < heroes.Length; i++)
            {
                var (id, name, abilities) = heroes[i];
                float x = 120f + i * 240f;
                Label(root, x, 900f, name, 34, UITheme.ForHero(id));
                for (int k = 0; k < abilities.Length; k++)
                {
                    float y = 760f - k * 250f;
                    var g = UIKit.Lines(root.transform, abilities[k]);
                    var plate = VisorGraphic.Slanted(x - 105f, y - 66f, 192f, 132f, 18f);
                    g.Fill(plate, UITheme.WithAlpha(UITheme.Tint, 0.92f));
                    g.Fill(plate, UITheme.WithAlpha(UITheme.ForHero(id), 0.15f));
                    g.Line(plate, 2f, UITheme.ForHero(id), true, 0f);
                    var icon = HudArt.IconFor(abilities[k]);
                    if (icon == null) Debug.LogError(abilities[k] + " has no icon");
                    else g.Glyph(icon.glyph, x, y, icon.scale * 2f, UITheme.Text);
                    g.Commit();
                    Label(root, x, y - 100f, abilities[k].Substring(abilities[k].IndexOf('_') + 1).Replace('_', ' ').ToUpperInvariant(), 20, UITheme.Text);
                }
            }
            return root;
        }

        static void Label(GameObject root, float x, float y, string text, int size, Color color) =>
            UIKit.Type(root.transform, "Label", x, y, 0, Face.Display, size, color).text = text;
    }

    struct Bar { public float x, y, health; public bool friendly; public int level; }

    static class Scenes
    {
        static readonly Bar[] TwoHeads =
        {
            new Bar { x = 949f, y = 750f, health = 250f / 300f, level = 5 }, new Bar { x = 587f, y = 670f, health = 0.75f, friendly = true, level = 4 },
        };

        public static IEnumerable<(string, HudModel, Bar[])> All()
        {
            yield return ("01-lancer", Lancer(), TwoHeads);
            yield return ("02-low", Low(), TwoHeads);
            yield return ("03-hurt", Hurt(), TwoHeads);
            yield return ("04-silenced", Silenced(), TwoHeads);
            yield return ("05-choice", Choice(), TwoHeads);
            yield return ("06-bulwark-overrun", Bulwark(), TwoHeads);
            yield return ("07-skulk-flag", Skulk(), TwoHeads);
            yield return ("08-mender", Mender(), TwoHeads);
            yield return ("09-rigger", Rigger(), TwoHeads);
            yield return ("10-gashrak", Gashrak(), TwoHeads);
            yield return ("11-bolete", Bolete(), TwoHeads);
            yield return ("12-nocturne", Nocturne(), TwoHeads);
            foreach (float aim in new[] { 0.4f, 0.6f, 1f }) yield return ("13-lancer-aim-" + (int)(aim * 100f), Aiming(aim), TwoHeads);
            yield return ("14-bulwark-aim-50", Bracing(), TwoHeads);
            yield return ("15-bulwark-broken", Broken(), TwoHeads);
            yield return ("16-mender-damage", MenderDamage(), TwoHeads);
            yield return ("16-mender-reload", Reloading(Mender(), false, 0.55f, 1.4f), TwoHeads);
            yield return ("17-gashrak-swing", Swinging(), TwoHeads);
            yield return ("18-bolete-growing", Reloading(Bolete(), false, 0.45f, 0.9f), TwoHeads);
            yield return ("20-two-charges", TwoCharges(), TwoHeads);
            yield return ("19-nocturne-reload", Reloading(Nocturne(), false, 0.6f, 1.6f), TwoHeads);
        }

        static SlotModel Ready(string key, string id, string title) => new SlotModel { state = SlotState.Ready, key = key, abilityId = id, title = title, charges = 1, maxCharges = 1 };
        static SlotModel Wait(string key, string id, string title, float left, float total) => new SlotModel { state = SlotState.Cooldown, key = key, abilityId = id, title = title, left = left, total = total, maxCharges = 1 };
        static SlotModel Runs(string key, string id, string title, float left, float total) => new SlotModel { state = SlotState.Active, key = key, abilityId = id, title = title, left = left, total = total, maxCharges = 1 };

        static ZoneModel Zone(string letter, TeamId owner, float progress = 0f, TeamId by = TeamId.None, bool contested = false) => new ZoneModel
        {
            letter = letter, owner = UITheme.ForTeam(owner), owned = owner != TeamId.None, progress = progress, progressColor = UITheme.ForTeam(by), contested = contested,
        };

        static HudModel Hero(string id, string name, float health, float max, string weapon, int ammo, int magazine, SlotModel e, SlotModel f, SlotModel x)
        {
            var m = new HudModel
            {
                fighting = true, heroId = id, heroName = name, level = 5, xp = 160f, xpNeeded = 240f, health = health, maxHealth = max,
                weapon = weapon, ammo = ammo, magazine = magazine, header = true, clock = "09:42", scoreA = 312, scoreB = 268, scoreToWin = 1000,
                goal = "KING OF THE HILL // 1000",
            };
            m.gauge = id == "bulwark" ? WeaponGauge.Shells : id == "mender" || id == "rigger" || id == "skulk" ? WeaponGauge.Marks :
                      id == "warchief" ? WeaponGauge.Swing : id == "bolete" ? WeaponGauge.Cap : id == "vampire" ? WeaponGauge.Orb : WeaponGauge.Dots;
            m.slots[0] = e;
            m.slots[1] = f;
            m.slots[2] = x;
            m.zones.Add(Zone("A", TeamId.None, 0.58f, TeamId.B));
            m.feed.Add(new FeedModel { attacker = "SKULK", attackerColor = UITheme.TeamA, victim = "RIGGER", victimColor = UITheme.TeamB });
            return m;
        }

        /// <summary>The design's own screenshot, number for number.</summary>
        static HudModel Lancer()
        {
            var m = Hero("lancer", "LANCER", 150f, 200f, "RIFLE", 20, 28, Ready("E", "lancer_slip", "SLIP"), Wait("F", "lancer_mark", "TRACER MARK", 4.9f, 14f), Ready("X", "lancer_firebomb", "INCENDIARY GRENADE"));
            m.goal = "CAPTURE AND HOLD // 1000";
            m.zones.Clear();
            m.zones.Add(Zone("A", TeamId.A));
            m.zones.Add(Zone("B", TeamId.None, 0.58f, TeamId.B));
            m.zones.Add(Zone("C", TeamId.B));
            m.reticle = ReticleStates.OnEnemy;
            return m;
        }

        /// <summary>The sight on its way up, with a head hit while it is fully there. The picture behind doesn't zoom.</summary>
        static HudModel Aiming(float aim)
        {
            var m = Lancer();
            m.aim = aim;
            if (aim < 1f) return m;
            m.hit = ReticleStates.HeadHit;
            m.sinceHit = 0.02f;
            return m;
        }

        /// <summary>Halfway up, only what Bulwark's reticle and sight have in common shows: the dots and the ring.</summary>
        static HudModel Bracing()
        {
            var m = Bulwark();
            m.slots[0] = Ready("E", "bulwark_rampart", "RAMPART");
            m.reticle = ReticleStates.OnEnemy;
            m.aim = 0.5f;
            return m;
        }

        static HudModel Low()
        {
            var m = Lancer();
            m.health = 29f;
            m.ammo = 4;
            m.reticle = ReticleStates.Marked;
            m.status.Add(new StatusModel { text = "MARKED", left = 2.1f, kind = StatusKind.Target });
            m.hit = ReticleStates.HeadHit;
            m.sinceHit = 0.02f;
            return m;
        }

        static HudModel Hurt()
        {
            var m = Lancer();
            m.health = 100f;
            m.healthBefore = 150f;
            m.sinceHurt = 0.05f;
            m.hurtFrom = 90f;
            m.ammo = 0;
            m.reloading = true;
            m.reloadShare = 0.58f;
            m.reticle = ReticleStates.Normal;
            m.hit = ReticleStates.Kill;
            m.sinceHit = 0.05f;
            return m;
        }

        static HudModel Silenced()
        {
            var m = Lancer();
            m.health = 135f;
            m.sinceHealed = 0.12f;
            for (int i = 0; i < 3; i++) m.slots[i].state = SlotState.Blocked;
            m.status.Add(new StatusModel { text = "SILENCED", left = 1.8f, kind = StatusKind.Blocked });
            m.status.Add(new StatusModel { text = "YOU ARE MARKED", left = 3.4f, kind = StatusKind.Danger });
            m.hit = ReticleStates.Hit;
            m.sinceHit = 0.02f;
            return m;
        }

        static HudModel Choice()
        {
            var m = Lancer();
            m.choice = true;
            m.choiceLevel = 8;
            m.choiceKind = "TALENT";
            m.choiceNames[0] = "Thermite";
            m.choiceNames[1] = "Clinging Fire";
            m.choiceTexts[0] = "Your weapons deal 5% more damage.";
            m.choiceTexts[1] = "Incendiary Grenade's fire reaches 1 m further, and enemies keep burning for 3 seconds after they leave it.";
            m.choiceHeld = 0;
            m.choiceProgress = 25f / 37f;
            for (int i = 0; i < 3; i++) m.feed.Insert(0, new FeedModel { victim = i == 0 ? "TEAM B DESTROYED TEAM A'S FORWARD" : "ZACH WENT DOWN", victimColor = i == 0 ? UITheme.TeamB : UITheme.TeamA });
            return m;
        }

        static HudModel Bulwark()
        {
            var held = new SlotModel { state = SlotState.Held, key = "E", abilityId = "bulwark_rampart", title = "RAMPART", strength = 0.7f, strengthMax = 900f, charges = 1, maxCharges = 1 };
            var m = Hero("bulwark", "BULWARK", 260f, 300f, "SHOTGUN", 4, 6, held, Runs("F", "bulwark_drone", "PATCH DRONE", 6.8f, 10f), Ready("X", "bulwark_bulkhead", "BULKHEAD"));
            m.zones.Clear();
            m.scoreA = 1;
            m.scoreB = 0;
            m.scoreToWin = 2;
            m.goal = "BRING YOUR MINIONS TO THE ENEMY FORWARD";
            Color a = UITheme.TeamA, b = UITheme.TeamB;
            m.bastions.Add(new BastionModel { name = "CORE", note = "SEALED", noteColor = UITheme.TextDim, team = a, alive = true, health = 1f, shield = 1f });
            m.bastions.Add(new BastionModel { name = "FORWARD", note = "OPEN", noteColor = UITheme.Warning, team = a, alive = true, health = 0.74f, shield = 0.5f });
            m.bastions.Add(new BastionModel { name = "FORWARD", note = "DOWN", noteColor = UITheme.TextDim, team = b });
            m.bastions.Add(new BastionModel { name = "CORE", note = "", team = b, alive = true, health = 0.53f, shield = 0.2f });
            m.healthBefore = 290f;
            m.sinceHurt = 0.05f;
            m.hurtFrom = -60f;
            m.reticle = ReticleStates.ShieldUp;
            return m;
        }

        static HudModel Broken()
        {
            var m = Bulwark();
            var e = Wait("E", "bulwark_rampart", "RAMPART", 3.2f, 5f);
            e.strengthMax = 900f;
            e.broken = true;
            m.slots[0] = e;
            m.reticle = ReticleStates.Normal;
            m.ammo = 1;
            return m;
        }

        static HudModel Reloading(HudModel m, bool healing, float share, float seconds)
        {
            m.healRounds = healing;
            m.reticle = ReticleStates.Normal;
            m.reloading = true;
            m.ammo = 0;
            m.reloadShare = share;
            m.reloadLeft = seconds * (1f - share);
            return m;
        }

        static HudModel Swinging()
        {
            var m = Gashrak();
            m.swing = 0.36f;
            return m;
        }

        static HudModel Skulk()
        {
            var knife = Ready("X", "skulk_knife", "SERRATED KNIFE");
            knife.notches = 4;
            knife.maxNotches = 10;
            var m = Hero("skulk", "SKULK", 200f, 200f, "SPEARGUN", 14, 20, Ready("E", "skulk_shrapnel", "SHRAPNEL CHARGE"),
                         new SlotModel { state = SlotState.Passive, abilityId = "skulk_jungle_stalker", title = "JUNGLE STALKER" }, knife);
            m.zones.Clear();
            m.scoreA = 3;
            m.scoreB = 2;
            m.scoreToWin = 5;
            m.goal = "YOU HAVE THE FLAG: NO SPRINTING, TAKE IT TO THEIR BASE";
            m.goalColor = UITheme.TeamA;
            m.level = 20;
            m.xpNeeded = 0f;
            m.reticle = ReticleStates.KnifeRange;
            return m;
        }

        static HudModel Mender()
        {
            var m = Hero("mender", "MENDER", 180f, 200f, "MENDING SIDEARM", 13, 18, Wait("E", "mender_canister", "MENDING CANISTER", 12.6f, 14f), Ready("F", "mender_purge", "PURGE"), Wait("X", "mender_rounds", "MENDING ROUNDS", 3.2f, 6f));
            m.healRounds = true;
            m.showsRoundKind = true;
            m.reticle = ReticleStates.WoundedAlly;
            return m;
        }

        static HudModel Rigger()
        {
            var m = Hero("rigger", "RIGGER", 200f, 200f, "SMG", 31, 40, Runs("E", "rigger_cloak", "CLOAK", 3.2f, 5f), Ready("F", "rigger_stim", "COMBAT STIM"), Ready("X", "rigger_hush", "HUSH GRENADE"));
            m.status.Add(new StatusModel { text = "AMBUSH", left = 2.1f, kind = StatusKind.Warning });
            m.reticle = ReticleStates.Ambush;
            return m;
        }

        /// <summary>No hero has an ability with two charges yet; this keeps their marks checked.</summary>
        static HudModel TwoCharges()
        {
            var m = Rigger();
            m.slots[2] = Ready("X", "demo_two_charges", "TWO CHARGES (TEST)");
            m.slots[2].maxCharges = 2;
            return m;
        }

        static HudModel MenderDamage()
        {
            var m = Mender();
            m.healRounds = false;
            m.reticle = ReticleStates.Normal;
            return m;
        }

        static HudModel Gashrak()
        {
            var m = Hero("warchief", "GASHRAK", 200f, 275f, "GREATAXE", 0, 0, Ready("E", "warchief_leap", "WAR LEAP"), Ready("F", "warchief_axe_throw", "AXE THROW"), Ready("X", "warchief_rage", "RAGE"));
            m.noAmmo = true;
            m.reticle = ReticleStates.InReach;
            return m;
        }

        static HudModel Bolete() => Hero("bolete", "BOLETE", 200f, 200f, "SPORE BOMBS", 1, 1, Ready("E", "bolete_bloom", "BLOOM CAP"), Ready("F", "bolete_rot", "ROT SPORE"), Ready("X", "bolete_frenzy", "FRENZY CAP"));

        /// <summary>The longest health bar in the game: 250 and three stolen helpings of 30.</summary>
        static HudModel Nocturne()
        {
            var m = Hero("vampire", "NOCTURNE", 275f, 310f, "BLOOD DARTS", 11, 16, Ready("E", "vampire_grasp", "GRASPING CLAW"), Ready("F", "vampire_bats", "BAT SWARM"), Ready("X", "vampire_sweep", "CRIMSON SWEEP"));
            m.stolen = 60f;
            m.status.Add(new StatusModel { text = "STOLEN +60", left = 18.4f, kind = StatusKind.Plain });
            return m;
        }
    }
}

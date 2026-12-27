using System;
using System.Collections.Generic;
using System.Linq;
using DuckAndCover.Core;

namespace AbilityPreview
{
    /// <summary>One filmed ability: who stands where, what is pressed when, and where the camera is.</summary>
    class Clip
    {
        public string id;
        public string hero, ability;
        /// <summary>The clip the hero's body plays, and the second in it that belongs to the key press.</summary>
        public string move;
        public float moveAt;
        public float seconds = 3f;
        /// <summary>Film it as the other team sees it.</summary>
        public bool foe;
        /// <summary>Film it through the eyes of the hero using it.</summary>
        public bool own;
        /// <summary>Seconds the key is held before it is let go (a throw that is aimed first), and how far left of the aim it starts.</summary>
        public float hold, sweep;
        public string[] upgrades = new string[0];
        public string friendHero = "", enemyHero = "lancer", enemy2Hero = "", enemy3Hero = "";
        public float[] friend = { 2.2f, .5f }, enemy = { 0f, 7f }, enemy2 = { 1.8f, 8f }, enemy3 = { -2.2f, 2.2f };
        /// <summary>x, height and z the ability is aimed at, from the caster (who stands at 0, 0 and looks along z).</summary>
        public float[] aim = { 0f, 1.1f, 7f };
        public float[] camera = { 5.5f, 3.2f, -3.5f }, look = { 0f, .8f, 4f };
        public float fov = 34f;
        /// <summary>His own view of it (what only he is shown), but filmed from the side with him in it.</summary>
        public bool sides;
        /// <summary>Boxes: centre and size.</summary>
        public float[][] walls = new float[0][];
        public Action<Stage> setup;
        public Action<Stage, float> each;
    }

    static class Clips
    {
        static Clip With(Clip c, Action<Clip> change) { change(c); return c; }

        public static List<Clip> All()
        {
            var list = new List<Clip>
            {
                new Clip { id = "lancer_slip", hero = "lancer", ability = "lancer_slip", move = "slip", moveAt = .1f, seconds = 1.8f, enemyHero = "", aim = new[] { 1f, 1.5f, .25f }, camera = new[] { 2.5f, 2.4f, -6f }, look = new[] { 2.6f, .8f, .5f } },
                new Clip { id = "lancer_mark", hero = "lancer", ability = "lancer_mark", move = "tracer_mark", moveAt = .35f, seconds = 3.6f, enemyHero = "rigger", enemy = new[] { -1.2f, 8f }, aim = new[] { -1.2f, 1.1f, 8f }, camera = new[] { 3.2f, 2.5f, -3.2f }, look = new[] { .1f, .9f, 5f },
                    walls = new[] { new[] { 2.6f, 1.25f, 7f, 3f, 2.5f, .5f } }, each = (s, t) => { if (t > .9f && t < 2.3f) s.Walk(HeroHarness.B1, 2.9f, 0f); } },
                new Clip { id = "lancer_firebomb", hero = "lancer", ability = "lancer_firebomb", move = "grenade", moveAt = 1f, seconds = 4.2f, enemyHero = "skulk", enemy = new[] { .8f, 7.5f }, aim = new[] { 0f, 0f, 7f }, each = (s, t) => { if (t > 1.5f && t < 2.6f) s.Walk(HeroHarness.B1, 3f, -.6f); } },

                new Clip { id = "bulwark_rampart", hero = "bulwark", ability = "bulwark_rampart", move = "rampart", moveAt = .5f, seconds = 3.2f, enemy = new[] { 0f, 9f }, camera = new[] { 5f, 2.6f, -3.4f }, look = new[] { 0f, 1.1f, 2.5f }, each = (s, t) => s.Shoot(HeroHarness.B1, t, 1.1f, 2.6f) },
                new Clip { id = "bulwark_drone", hero = "bulwark", ability = "bulwark_drone", move = "drone", moveAt = 1.2f, seconds = 3.2f, enemyHero = "", camera = new[] { 1.6f, 2.4f, 5.4f }, look = new[] { 0f, 1.6f, 0f }, setup = s => s.Hurt(HeroHarness.A1, .4f) },
                new Clip { id = "bulwark_bulkhead", hero = "bulwark", ability = "bulwark_bulkhead", move = "bulkhead", moveAt = 1.1f, seconds = 3.6f, enemy = new[] { 1f, 11f }, aim = new[] { 0f, 0f, 5.5f }, camera = new[] { 6f, 3.6f, -3.6f }, look = new[] { 0f, 1.1f, 4.5f }, each = (s, t) => s.Shoot(HeroHarness.B1, t, 1.2f, 3f) },

                new Clip { id = "mender_canister", hero = "mender", ability = "mender_canister", move = "mending_canister", moveAt = .8f, seconds = 3.6f, enemyHero = "", friendHero = "lancer", friend = new[] { .9f, 5.6f }, aim = new[] { 0f, 0f, 5f }, look = new[] { 0f, .8f, 3.4f }, setup = s => s.Hurt(HeroHarness.A2, .35f) },
                new Clip { id = "mender_purge", hero = "mender", ability = "mender_purge", move = "purge", moveAt = .7f, seconds = 2.4f, enemyHero = "skulk", friendHero = "lancer", enemy = new[] { 3f, 9f }, friend = new[] { -1.6f, 3.4f }, look = new[] { 0f, .8f, 1.8f }, camera = new[] { 6f, 4f, -5f }, setup = s => s.Poison(HeroHarness.A2, HeroHarness.B1) },
                new Clip { id = "mender_rounds", hero = "mender", ability = "mender_rounds", move = "mending_rounds", moveAt = .3f, seconds = 3f, enemyHero = "", friendHero = "bulwark", friend = new[] { 0f, 6f }, camera = new[] { 3.6f, 2.2f, -2f }, look = new[] { 0f, 1.2f, 2.8f }, setup = s => s.Hurt(HeroHarness.A2, .3f), each = (s, t) => { if (t > .9f) s.Shoot(HeroHarness.A1, t, .9f, 3f, HeroHarness.A2); } },

                new Clip { id = "rigger_cloak", hero = "rigger", ability = "rigger_cloak", move = "cloak", moveAt = .8f, seconds = 3.6f, enemyHero = "", camera = new[] { 1.5f, 2f, -5f }, look = new[] { 1f, 1f, 1f }, each = (s, t) => { if (t > 1f) s.Walk(HeroHarness.A1, 1.1f, .8f); if (t > 3f) s.Shoot(HeroHarness.A1, t, 3f, 3.05f); } },
                new Clip { id = "rigger_stim", hero = "rigger", ability = "rigger_stim", move = "combat_stim", moveAt = .8f, seconds = 2.8f, enemyHero = "", camera = new[] { 1.8f, 1.9f, 4.4f }, look = new[] { .7f, 1f, .2f }, each = (s, t) => { if (t > 1f) s.Walk(HeroHarness.A1, 1.2f, .2f); } },
                new Clip { id = "rigger_hush", hero = "rigger", ability = "rigger_hush", move = "hush_grenade", moveAt = .9f, seconds = 3f, enemyHero = "mender", enemy = new[] { .3f, 6.5f }, aim = new[] { 0f, .9f, 6f } },

                new Clip { id = "warchief_leap", hero = "warchief", ability = "warchief_leap", move = "war_leap", moveAt = .45f, seconds = 3.4f, enemyHero = "lancer", enemy = new[] { 1.2f, 8.4f }, aim = new[] { 0f, 0f, 7.5f }, camera = new[] { 7f, 4.2f, -2.4f }, look = new[] { 0f, 1f, 5f } },
                new Clip { id = "warchief_axe_throw", hero = "warchief", ability = "warchief_axe_throw", move = "axe_throw", moveAt = .8f, seconds = 2.6f, enemyHero = "rigger" },
                new Clip { id = "warchief_rage", hero = "warchief", ability = "warchief_rage", move = "rage", moveAt = .7f, seconds = 3f, enemyHero = "", camera = new[] { 1.6f, 1.9f, 4.8f }, look = new[] { 0f, 1.1f, 0f } },

                new Clip { id = "skulk_shrapnel", hero = "skulk", ability = "skulk_shrapnel", move = "shrapnel", moveAt = .8f, seconds = 2.6f, enemyHero = "bulwark", enemy = new[] { 1f, 7f }, aim = new[] { 0f, 0f, 6f } },
                new Clip { id = "skulk_knife", hero = "skulk", ability = "skulk_knife", move = "knife", moveAt = .35f, seconds = 2.6f, enemyHero = "lancer", enemy = new[] { 0f, 1.9f }, aim = new[] { 0f, 1.1f, 1.9f }, camera = new[] { 3.6f, 1.9f, -1f }, look = new[] { 0f, 1f, 1f } },

                new Clip { id = "bolete_bloom", hero = "bolete", ability = "bolete_bloom", move = "bloom", moveAt = .8f, seconds = 3.6f, enemyHero = "", friendHero = "warchief", friend = new[] { 1f, 5.4f }, aim = new[] { 0f, 0f, 5f }, look = new[] { 0f, .8f, 3.4f }, setup = s => s.Hurt(HeroHarness.A2, .35f) },
                new Clip { id = "bolete_rot", hero = "bolete", ability = "bolete_rot", move = "rot", moveAt = .8f, seconds = 3.6f, enemyHero = "bulwark", enemy2Hero = "lancer", enemy = new[] { 1.2f, 7.2f }, enemy2 = new[] { -1.4f, 6.2f }, aim = new[] { 0f, 0f, 6.5f } },
                new Clip { id = "bolete_frenzy", hero = "bolete", ability = "bolete_frenzy", move = "frenzy", moveAt = .8f, seconds = 3f, enemyHero = "", friendHero = "lancer", friend = new[] { 0f, 5f }, aim = new[] { 0f, 1.1f, 5f }, camera = new[] { 4f, 2.4f, -1f }, look = new[] { 0f, 1f, 3.6f } },

                new Clip { id = "vampire_bats", hero = "vampire", ability = "vampire_bats", move = "idle", seconds = 1.9f, enemyHero = "", aim = new[] { 1f, 1.5f, .25f }, camera = new[] { 3.2f, 2.4f, -6.4f }, look = new[] { 3.4f, .9f, .5f } },
                new Clip { id = "vampire_grasp", hero = "vampire", ability = "vampire_grasp", move = "grasp", moveAt = 0f, seconds = 2.8f, enemyHero = "mender", enemy = new[] { 0f, 9f }, aim = new[] { 0f, 1.1f, 9f }, camera = new[] { 5f, 2.8f, -2.5f }, look = new[] { 0f, .9f, 4f } },
                new Clip { id = "vampire_sweep", hero = "vampire", ability = "vampire_sweep", move = "sweep", moveAt = .37f, seconds = 2f, enemyHero = "lancer", enemy2Hero = "skulk", enemy = new[] { -.8f, 3.6f }, enemy2 = new[] { 1.4f, 3f }, aim = new[] { 0f, 1.1f, 4f }, camera = new[] { 3.6f, 3f, -3.4f }, look = new[] { 0f, .9f, 2.4f }, setup = s => s.Hurt(HeroHarness.A1, .5f) },
            };
            // What the other team sees, for everything that has a side.
            foreach (string id in new[] { "lancer_firebomb", "bulwark_rampart", "bulwark_bulkhead", "mender_canister", "rigger_cloak", "warchief_leap", "skulk_shrapnel", "bolete_rot", "bolete_bloom" })
                list.Add(With(All1(id, list), c => { c.id = id + "_foe"; c.foe = true; }));
            // Straight at the front of his shield and his wall.
            foreach (var c in list)
                if (c.id == "bulwark_rampart_foe" || c.id == "bulwark_bulkhead_foe") { c.camera = new[] { 3f, 2.2f, 12.5f }; c.look = new[] { 0f, 1.1f, 3f }; }
            foreach (string id in new[] { "lancer_slip", "lancer_mark", "lancer_firebomb", "bulwark_rampart", "bulwark_bulkhead", "mender_purge", "mender_rounds", "rigger_cloak", "warchief_leap", "warchief_axe_throw", "warchief_rage", "skulk_knife", "bolete_frenzy", "vampire_bats", "vampire_sweep" })
                list.Add(With(All1(id, list), c => { c.id = id + "_own"; c.own = true; c.fov = 60f; }));
            list.Add(With(All1("vampire_sweep", list), c => { c.id = "vampire_aura"; c.upgrades = new[] { "vampire_blood_aura" }; c.enemy3Hero = "rigger"; c.seconds = 4f; }));
            list.Add(With(All1("lancer_slip", list), c => { c.id = "lancer_repulse"; c.upgrades = new[] { "lancer_repulse", "lancer_firewalk" }; c.enemyHero = "rigger"; c.enemy = new[] { -1.5f, 1.5f }; c.seconds = 3f; }));
            // Lancer from the same side as the panels of his design sheet.
            list.Add(With(All1("lancer_slip", list), c => { c.id = "lancer_slip_sheet"; c.aim = new[] { 1f, 1.5f, 0f }; c.camera = new[] { 3.2f, 1.25f, -6.6f }; c.look = new[] { 3.2f, 1f, 0f }; c.fov = 32f; }));
            list.Add(With(All1("lancer_slip_sheet", list), c => { c.id = "lancer_slip_foe"; c.foe = true; }));
            list.Add(With(All1("lancer_mark", list), c => { c.id = "lancer_mark_sheet"; c.own = true; c.fov = 50f; c.enemyHero = "bulwark"; c.enemy = new[] { -1.2f, 6f }; c.aim = new[] { -1.2f, 1.1f, 6f }; c.seconds = 6f;
                c.walls = new[] { new[] { 1.8f, 1.7f, 5f, 2.6f, 3.4f, .8f } }; c.each = (s, t) => { if (t > .7f && t < 1.45f || t > 2.9f && t < 3.7f) { s.Walk(HeroHarness.B1, 1.7f, 0f); } s.FaceCaster(HeroHarness.B1); }; }));
            list.Add(With(All1("lancer_firebomb", list), c => { c.id = "lancer_firebomb_sheet"; c.enemyHero = ""; c.camera = new[] { 8.5f, 6f, 1.5f }; c.look = new[] { 0f, .2f, 5.4f }; c.fov = 44f; c.each = null; c.seconds = 6f; }));
            // Holding the grenade: the thrower sees where it will land, the other team sees nothing until it flies.
            list.Add(With(All1("lancer_firebomb", list), c => { c.id = "lancer_firebomb_aim"; c.own = true; c.fov = 60f; c.hold = 2.4f; c.sweep = 5f; c.aim = new[] { 0f, 0f, 9f }; c.enemy = new[] { 1.4f, 10f }; c.each = null;
                c.walls = new[] { new[] { -6.5f, 1.25f, 10f, 3f, 2.5f, 1f } }; }));
            list.Add(With(All1("lancer_firebomb_aim", list), c => { c.id = "lancer_firebomb_aim_side"; c.hold = 2.4f; c.sweep = 5f; c.fov = 40f; c.camera = new[] { 8.5f, 5f, -1f }; c.look = new[] { -.6f, .3f, 6f }; c.sides = true; }));
            list.Add(With(All1("lancer_firebomb_aim_side", list), c => { c.id = "lancer_firebomb_aim_foe"; c.hold = 2.4f; c.sweep = 5f; c.foe = true; }));
            return list;
        }

        static Clip All1(string id, List<Clip> from)
        {
            var c = from.First(x => x.id == id);
            return new Clip
            {
                id = c.id, hero = c.hero, ability = c.ability, move = c.move, moveAt = c.moveAt, seconds = c.seconds, upgrades = c.upgrades, friendHero = c.friendHero, enemyHero = c.enemyHero,
                enemy2Hero = c.enemy2Hero, friend = c.friend, enemy = c.enemy, enemy2 = c.enemy2, aim = c.aim, camera = c.camera, look = c.look, fov = c.fov, walls = c.walls, setup = c.setup, each = c.each,
            };
        }
    }
}

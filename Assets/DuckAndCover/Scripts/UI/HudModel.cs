using System.Collections.Generic;
using UnityEngine;

namespace DuckAndCover.UI
{
    /// <summary>What an ability slot shows. When several are true the first in this order wins.</summary>
    public enum SlotState { Empty, Passive, Blocked, Held, Active, Cooldown, Ready }

    public struct SlotModel
    {
        public SlotState state;
        public string key, title, abilityId;
        /// <summary>Seconds left, and out of how many (a cooldown, or an effect that is running).</summary>
        public float left, total;
        /// <summary>A held ability's strength (a shield's health), 0 to 1. Shown while held, and while it isn't full.</summary>
        public float strength;
        public int charges, maxCharges;
        /// <summary>A small extra beside the slot's icon ("+9" for the knife's notches), or null.</summary>
        public string extra;
    }

    /// <summary>One line above the ability slots: an effect on the player or on their target, with its time left.</summary>
    public struct StatusModel
    {
        public string text;
        /// <summary>Seconds left; 0 or less shows none.</summary>
        public float left;
        public StatusKind kind;
    }

    public enum StatusKind { Plain, Target, Warning, Danger, Blocked }

    public struct ZoneModel
    {
        public string letter;
        public Color owner;
        public bool owned, contested;
        /// <summary>Capture under way, 0 to 1, and whose.</summary>
        public float progress;
        public Color progressColor;
    }

    public struct BastionModel
    {
        public string name, note;
        public Color team, noteColor;
        public bool alive;
        public float health, shield;
    }

    public struct FeedModel
    {
        /// <summary>A takedown: who and whom. Or a plain line in <see cref="victim"/> with no <see cref="attacker"/>.</summary>
        public string attacker, victim;
        public Color attackerColor, victimColor;
    }

    /// <summary>
    /// Everything the fighting HUD draws, as plain values. <see cref="Hud"/> fills it from the match each frame,
    /// <see cref="HudView"/> draws it, and Tools/hudpreview fills it by hand to picture the HUD without Unity.
    /// </summary>
    public class HudModel
    {
        /// <summary>The local player is alive and playing: show the visor, vitals, weapon and slots.</summary>
        public bool fighting;

        // The hero.
        public string heroId = "", heroName = "";
        public int level = 1;
        /// <summary>Experience since this level began, and how much this level takes. 0 needed = the top level.</summary>
        public float xp, xpNeeded;
        public float health, maxHealth = 1f;
        /// <summary>Seconds since health came back, and since it was lost (large = long ago).</summary>
        public float sinceHealed = 99f, sinceHurt = 99f;
        /// <summary>Health before the latest loss.</summary>
        public float healthBefore;
        /// <summary>Where the latest hit came from: degrees counter-clockwise from straight ahead, or NaN when unknown.</summary>
        public float hurtFrom = float.NaN;

        // The weapon.
        public string weapon = "";
        public int ammo, magazine;
        /// <summary>The weapon spends nothing: no count and no rounds.</summary>
        public bool noAmmo;
        public bool healRounds, reloading;
        public float reloadShare;

        public readonly SlotModel[] slots = new SlotModel[3];
        public readonly List<StatusModel> status = new List<StatusModel>();

        // The reticle.
        public string reticle = ReticleStates.Normal;
        /// <summary>How far the player's sight is up (0..1, see <see cref="AimView"/>); the reticle gives way to the hero's sight mark.</summary>
        public float aim;
        /// <summary>The latest confirmed hit's state, or null, and seconds since it.</summary>
        public string hit;
        public float sinceHit = 99f;

        // The upgrade on offer.
        public bool choice;
        public int choiceLevel;
        public string choiceKind = "";
        public readonly string[] choiceNames = { "", "" }, choiceTexts = { "", "" };
        /// <summary>Which option's key is held (0, 1, or -1) and how far the hold is, 0 to 1.</summary>
        public int choiceHeld = -1;
        public float choiceProgress;

        // The match.
        public bool header;
        public string clock = "";
        public Color clockColor = Color.white;
        public int scoreA, scoreB, scoreToWin = 1;
        public string goal = "";
        public Color goalColor = Color.white;
        public readonly List<ZoneModel> zones = new List<ZoneModel>();
        /// <summary>A's Core, A's Forward, B's Forward, B's Core; empty outside Overrun.</summary>
        public readonly List<BastionModel> bastions = new List<BastionModel>();

        /// <summary>Newest first.</summary>
        public readonly List<FeedModel> feed = new List<FeedModel>();
        /// <summary>A message in the middle of the screen (a countdown).</summary>
        public string message = "";
    }
}

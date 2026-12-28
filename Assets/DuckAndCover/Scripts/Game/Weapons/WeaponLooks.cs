using System;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>One burst of sprites in an effect. Sizes are metres, angles degrees, colours sRGB hex.</summary>
    [Serializable]
    public class FxEmit
    {
        public string sprite = "soft";
        public int count = 1;
        public string color = "ffffff";
        public string to = "ffffff";
        public float alpha = 1f;
        /// <summary>Adds light to what is behind it; off, it covers it (smoke, spores).</summary>
        public bool glow = true;
        public float size = 0.1f;
        public float grow = 1f;
        public float life = 0.1f;
        public float speed;
        public float spread;
        public float gravity;
        public float drag;
        /// <summary>Above 0 the sprite lies along its flight and is this many times longer than wide.</summary>
        public float stretch;
        public float spin;
        public float along;
        public float jitter;

        [NonSerialized] public int cell;
        [NonSerialized] public Color from, end;
    }

    [Serializable]
    public class FxEffect
    {
        public string id = "";
        public FxEmit[] emits = new FxEmit[0];
    }

    [Serializable]
    public class FxBeam
    {
        public string color = "ffffff";
        public float width;
        public float length;
        public float speed;
        public float alpha;
        /// <summary>Seconds a faint line from muzzle to impact stays after the shot; 0 for none.</summary>
        public float trace;

        [NonSerialized] public Color tint;
    }

    /// <summary>
    /// A weapon's aim view (right mouse). To give a hero one, set zoom here (1 = the view stays as it is) and add a "sight" clip
    /// (and "sight_fire") to its art. If there is something to look through, its middle belongs on the camera's line of sight.
    /// </summary>
    [Serializable]
    public class WeaponAim
    {
        /// <summary>How much closer the world looks. 0 = no aim view, 1 = an aim view without zoom.</summary>
        public float zoom;
        /// <summary>The eye goes right up to a ring or scope, so the weapon must hold still round the crosshair.</summary>
        public bool eyepiece;
        /// <summary>Seconds to bring the sight up, and to lower it.</summary>
        public float enter = 0.16f;
        public float exit = 0.13f;
        /// <summary>Size of the muzzle flash while aiming, so it doesn't cover the target.</summary>
        public float flash = 1f;
    }

    /// <summary>How one weapon looks when it is held and fired: its model, its effects and where a body holds it.</summary>
    [Serializable]
    public class WeaponLook
    {
        public string id = "";
        public string art = "";
        public string weapon = "";
        public string flash = "";
        public string hit = "";
        public FxBeam beam = new FxBeam();
        /// <summary>What flies: a part of the weapon model, "dart" for a streak, or empty.</summary>
        public string model = "";
        public float modelLife;
        public string trail = "";
        public string sweep = "ffffff";
        public float sweepAlpha;
        public float[] hold = new float[3];
        public float[] tilt = new float[3];

        /// <summary>The right mouse button's view through the sight. Only looks: it changes nothing about the shots.</summary>
        public WeaponAim aim = new WeaponAim();

        [NonSerialized] public Color sweepTint;

        /// <summary>The look of a weapon while it holds healing rounds.</summary>
        public bool Heals { get; set; }
        public Vector3 Hold => new Vector3(hold[0], hold[1], hold[2]);
        public Quaternion Tilt => Quaternion.Euler(tilt[0], tilt[1], tilt[2]);
    }

    /// <summary>Data/Resources/HeroWeapons/fx.json: every weapon's look and every effect, by id.</summary>
    [Serializable]
    public class WeaponLooks
    {
        public const string BodyHit = "body_hit";
        const string HealSuffix = "_heal";
        static readonly string[] Sprites = { "soft", "star", "spark", "puff", "ring", "plus", "splat", "beam" };

        public FxEffect[] effects = new FxEffect[0];
        public WeaponLook[] looks = new WeaponLook[0];

        static WeaponLooks current;

        public static WeaponLooks Current
        {
            get
            {
                if (current == null)
                {
                    current = Load();
                }
                return current;
            }
        }

        static WeaponLooks Load()
        {
            TextAsset file = Resources.Load<TextAsset>(HeroWeaponArt.Folder + "fx");
            if (file == null)
            {
                Debug.LogError("Duck and Cover: Resources/" + HeroWeaponArt.Folder + "fx.json is missing.");
                return new WeaponLooks();
            }

            WeaponLooks loaded = JsonUtility.FromJson<WeaponLooks>(file.text);
            foreach (FxEffect effect in loaded.effects)
            {
                foreach (FxEmit emit in effect.emits)
                {
                    emit.cell = Mathf.Max(0, Array.IndexOf(Sprites, emit.sprite));
                    emit.from = Hex(emit.color);
                    emit.end = Hex(emit.to);
                }
            }
            foreach (WeaponLook look in loaded.looks)
            {
                look.Heals = look.id.EndsWith(HealSuffix, StringComparison.Ordinal);
                look.beam.tint = Hex(look.beam.color);
                look.sweepTint = Hex(look.sweep);
            }
            return loaded;
        }

        /// <summary>The look of a weapon in the rules. An unknown weapon gets the first look (the rifle).</summary>
        public WeaponLook ForWeapon(string weaponId, bool healing = false)
        {
            foreach (WeaponLook look in looks)
            {
                if (look.weapon == weaponId && look.Heals == healing)
                {
                    return look;
                }
            }
            if (healing)
            {
                return ForWeapon(weaponId);
            }
            return looks.Length > 0 ? looks[0] : new WeaponLook();
        }

        public FxEffect Effect(string id)
        {
            foreach (FxEffect effect in effects)
            {
                if (effect.id == id)
                {
                    return effect;
                }
            }
            return null;
        }

        static Color Hex(string hex)
        {
            int value = Convert.ToInt32(hex, 16);
            return new Color((value >> 16 & 255) / 255f, (value >> 8 & 255) / 255f, (value & 255) / 255f);
        }
    }
}

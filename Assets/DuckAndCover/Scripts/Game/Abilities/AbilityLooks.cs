using System;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>How one ability, or one thing an ability places, looks. Colours are sRGB hex.</summary>
    [Serializable]
    public class AbilityLook
    {
        public string id = "";
        /// <summary>The effect that plays (AbilityCasts, AbilityObjects). Empty picks one by the ability's shape.</summary>
        public string style = "";
        public string color = "ffffff";
        public string accent = "ffffff";
        /// <summary>A model in Resources/EnvArt, or empty.</summary>
        public string prop = "";

        [NonSerialized] public Color main = Color.white;
        [NonSerialized] public Color second = Color.white;
    }

    /// <summary>How a status shows on the hero who has it: a badge over the head and something on the body.</summary>
    [Serializable]
    public class StatusLook
    {
        public string id = "";
        /// <summary>A FxShape for the badge, or empty for none.</summary>
        public string icon = "";
        public string color = "ffffff";
        /// <summary>The effect on the body (HeroStates), or empty.</summary>
        public string body = "";

        [NonSerialized] public Color main = Color.white;
        [NonSerialized] public FxShape shape;
    }

    /// <summary>Data/Resources/AbilityFx/looks.json: every ability, placed object and status, by id.</summary>
    [Serializable]
    public class AbilityLooks
    {
        public const string Folder = "AbilityFx/";

        // The edge of an area says who it is for. These are the same for every hero.
        public static readonly Color Friend = new Color(.62f, .93f, 1f);
        public static readonly Color Foe = new Color(1f, .32f, .28f);
        public static readonly Color Heal = new Color(.40f, .95f, .55f);

        public AbilityLook[] abilities = new AbilityLook[0];
        public AbilityLook[] objects = new AbilityLook[0];
        public StatusLook[] statuses = new StatusLook[0];

        private static AbilityLooks current;

        public static AbilityLooks Current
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

        static AbilityLooks Load()
        {
            TextAsset file = Resources.Load<TextAsset>(Folder + "looks");
            if (file == null)
            {
                Debug.LogError("Duck and Cover: Resources/" + Folder + "looks.json is missing.");
                return new AbilityLooks();
            }
            AbilityLooks loaded = JsonUtility.FromJson<AbilityLooks>(file.text);
            foreach (AbilityLook look in loaded.abilities)
            {
                look.main = Hex(look.color);
                look.second = Hex(look.accent);
            }
            foreach (AbilityLook look in loaded.objects)
            {
                look.main = Hex(look.color);
                look.second = Hex(look.accent);
            }
            foreach (StatusLook look in loaded.statuses)
            {
                look.main = Hex(look.color);
                if (look.icon != "")
                {
                    look.shape = (FxShape)Enum.Parse(typeof(FxShape), look.icon);
                }
            }
            return loaded;
        }

        public AbilityLook Ability(string id)
        {
            return Find(abilities, id);
        }

        public AbilityLook Object(string id)
        {
            return Find(objects, id);
        }

        /// <summary>The look of a status, or null for one that shows nothing.</summary>
        public StatusLook Status(string id)
        {
            foreach (StatusLook look in statuses)
            {
                if (look.id == id)
                {
                    return look;
                }
            }
            return null;
        }

        static AbilityLook Find(AbilityLook[] looks, string id)
        {
            foreach (AbilityLook look in looks)
            {
                if (look.id == id)
                {
                    return look;
                }
            }
            return new AbilityLook { id = id };
        }

        static Color Hex(string hex)
        {
            int value = Convert.ToInt32(hex, 16);
            return new Color((value >> 16 & 255) / 255f, (value >> 8 & 255) / 255f, (value & 255) / 255f);
        }
    }
}

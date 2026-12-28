using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>The cuts of type the HUD uses.</summary>
    public enum Face
    {
        /// <summary>Barlow Condensed Bold: numbers and titles.</summary>
        Display,
        /// <summary>Barlow Condensed Bold Italic: key letters, the hero's name, slanted numbers.</summary>
        DisplayItalic,
        /// <summary>Barlow Condensed Medium: running text on the pick screen.</summary>
        Plain,
        /// <summary>Inter Bold: tiny labels.</summary>
        Label,
        /// <summary>Inter Regular: descriptions.</summary>
        Body,
    }

    /// <summary>
    /// The type shared by the HUD, the pick screen and the bars drawn over heads. Barlow Condensed and Inter ship in
    /// Data/Resources/Fonts (both under the SIL Open Font License, its text beside them). If they are missing,
    /// a squared face installed with the system stands in (Bahnschrift on Windows), else Unity's built-in font.
    /// </summary>
    public static class DisplayFont
    {
        static readonly string[] Files = { "BarlowCondensed-Bold", "BarlowCondensed-BoldItalic", "BarlowCondensed-Medium", "Inter-Bold", "Inter-Regular" };
        static readonly string[] Wanted = { "Bahnschrift", "Bahnschrift SemiBold", "DIN Alternate", "Roboto Condensed", "DejaVu Sans Condensed" };
        static readonly Font[] loaded = new Font[Files.Length];
        static Font standIn;

        public static Font Font => Get(Face.Display);

        public static Font Get(Face face)
        {
            int i = (int)face;
            if (loaded[i] == null)
            {
                loaded[i] = Resources.Load<Font>("Fonts/" + Files[i]);
                if (loaded[i] == null)
                {
                    Debug.LogWarning("Duck and Cover: the font Fonts/" + Files[i] + " is missing; using a system font.");
                    if (standIn == null) standIn = StandIn();
                    loaded[i] = standIn;
                }
            }
            return loaded[i];
        }

        /// <summary>How far the top of a line of text sits above its baseline, as a share of the font size (from the font files).</summary>
        public static float Ascent(Face face) => face == Face.Label || face == Face.Body ? 1984f / 2048f : 1f;

        static Font StandIn()
        {
            try
            {
                var installed = Font.GetOSInstalledFontNames();
                if (installed != null)
                    foreach (var want in Wanted)
                        if (System.Array.IndexOf(installed, want) >= 0)
                        {
                            var os = Font.CreateDynamicFontFromOSFont(want, 32);
                            if (os != null) return os;
                        }
            }
            catch (System.Exception)
            {
                // Some platforms can't list system fonts; the built-in font is fine.
            }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
    }
}

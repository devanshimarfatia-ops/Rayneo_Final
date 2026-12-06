using System.Collections.Generic;
using UnityEngine;

namespace RayneoIdle.UI
{
    /// <summary>The System's moods (GDD 3.3, P3.8): each line in the text table names one.</summary>
    public enum SystemFace
    {
        Neutral,  // [・_・]   helpful
        Look,     // [・_・]→  helpful, eyes to the right (leads the head turn)
        Think,    // [・.・]…  helpful, thinking
        Worried,  // [・_・;]  helpful, a drop of sweat
        Pro,      // [￣^￣]   professional, right after an outburst ("Ahem.")
        Cry,      // (╥﹏╥)   emotional
        Excited,  // (ﾉ≧∀≦)ﾉ excited
        Happy,    // (˙▿˙)    excited, calm
        Shock,    // (ﾟДﾟ)    shocked
        Cat,      // (=^･ω･^=) slips out for one frame, once (hint at Meme)
    }

    /// <summary>
    /// Pixel-art versions of the System's kaomoji faces (P3-R1 fallback, used from the start: the glasses' font was not
    /// checked for the half-width Japanese and math glyphs, so the faces are drawn, not typed). 14 x 10 texels each,
    /// RayNeo cyan lines ('S'), secondary gray-cyan details ('I'), green tears ('A'). Brackets = calm faces,
    /// round parentheses = emotional faces, as in the kaomoji. The kaomoji strings stay in the line table
    /// (Onboarding.SystemLines) for voicing and for a later text version.
    /// </summary>
    public static class SystemFaces
    {
        public const int Width = 14, Height = 10;

        /// <summary>Kaomoji of each face (as written in P3.8).</summary>
        public static string Kaomoji(SystemFace f)
        {
            switch (f)
            {
                case SystemFace.Look: return "[・_・]→";
                case SystemFace.Think: return "[・.・]…";
                case SystemFace.Worried: return "[・_・;]";
                case SystemFace.Pro: return "[￣^￣]";
                case SystemFace.Cry: return "(╥﹏╥)";
                case SystemFace.Excited: return "(ﾉ≧∀≦)ﾉ";
                case SystemFace.Happy: return "(˙▿˙)";
                case SystemFace.Shock: return "(ﾟДﾟ)";
                case SystemFace.Cat: return "(=^･ω･^=)";
                default: return "[・_・]";
            }
        }

        /// <summary>Face for a kaomoji string (SystemLineView.Say callers pass text faces); unknown = Neutral.</summary>
        public static SystemFace FromKaomoji(string kaomoji)
        {
            if (string.IsNullOrEmpty(kaomoji)) return SystemFace.Neutral;
            foreach (SystemFace f in System.Enum.GetValues(typeof(SystemFace)))
                if (Kaomoji(f) == kaomoji) return f;
            return SystemFace.Neutral;
        }

        private static readonly Dictionary<SystemFace, Texture2D> cache = new Dictionary<SystemFace, Texture2D>();

        public static Texture2D Texture(SystemFace f)
        {
            if (!cache.TryGetValue(f, out var t) || t == null) cache[f] = t = PixelCanvas.FromSprite(Sprite(f));
            return t;
        }

        public static string[] Sprite(SystemFace f)
        {
            switch (f)
            {
                case SystemFace.Look: return Look;
                case SystemFace.Think: return Think;
                case SystemFace.Worried: return Worried;
                case SystemFace.Pro: return Pro;
                case SystemFace.Cry: return Cry;
                case SystemFace.Excited: return Excited;
                case SystemFace.Happy: return Happy;
                case SystemFace.Shock: return Shock;
                case SystemFace.Cat: return Cat;
                default: return Neutral;
            }
        }

        // ---- sprites, top row first, 14 x 10 ----
        private static readonly string[] Neutral =
        {
            "SS..........SS",
            "S............S",
            "S............S",
            "S..SS....SS..S",
            "S..SS....SS..S",
            "S............S",
            "S............S",
            "S....SSSS....S",
            "S............S",
            "SS..........SS",
        };

        private static readonly string[] Look =
        {
            "SS..........SS",
            "S............S",
            "S............S",
            "S...SS....SS.S",
            "S...SS....SS.S",
            "S............S",
            "S............S",
            "S.....SSSS...S",
            "S............S",
            "SS..........SS",
        };

        private static readonly string[] Think =
        {
            "SS..........SS",
            "S............S",
            "S............S",
            "S..SS....SS..S",
            "S..SS....SS..S",
            "S............S",
            "S............S",
            "S.....SS.....S",
            "S.......I.I.IS",
            "SS..........SS",
        };

        private static readonly string[] Worried =
        {
            "SS..........SS",
            "S..........I.S",
            "S..........I.S",
            "S..SS....SS..S",
            "S..SS....SS..S",
            "S............S",
            "S............S",
            "S....SSSS....S",
            "S............S",
            "SS..........SS",
        };

        private static readonly string[] Pro =
        {
            "SS..........SS",
            "S............S",
            "S............S",
            "S.SSSS..SSSS.S",
            "S............S",
            "S............S",
            "S.....SS.....S",
            "S....S..S....S",
            "S............S",
            "SS..........SS",
        };

        private static readonly string[] Cry =
        {
            "..S........S..",
            ".S..........S.",
            "S.SSSS..SSSS.S",
            "S..A......A..S",
            "S..A......A..S",
            "S..A......A..S",
            "S............S",
            "S...S.S.S.S..S",
            ".S...S.S.S..S.",
            "..S........S..",
        };

        private static readonly string[] Excited =
        {
            "..S........S..",
            ".S..........S.",
            "S..S......S..S",
            "S...S....S...S",
            "S..S......S..S",
            "S............S",
            "S....SSSS....S",
            "S....S..S....S",
            ".S....SS....S.",
            "..S........S..",
        };

        private static readonly string[] Happy =
        {
            "..S........S..",
            ".S..........S.",
            "S............S",
            "S...S....S...S",
            "S............S",
            "S............S",
            "S....SSSS....S",
            "S.....SS.....S",
            ".S..........S.",
            "..S........S..",
        };

        private static readonly string[] Shock =
        {
            "..S........S..",
            ".S..........S.",
            "S..SS....SS..S",
            "S..SS....SS..S",
            "S............S",
            "S....SSSS....S",
            "S....S..S....S",
            "S....S..S....S",
            ".S...SSSS...S.",
            "..S........S..",
        };

        private static readonly string[] Cat =
        {
            "...S......S...",
            "..S.S....S.S..",
            ".S..........S.",
            "S...S....S...S",
            "S............S",
            "SII........IIS",
            "S....S.S.S...S",
            "S.....S.S....S",
            ".SII......IIS.",
            "..SSSSSSSSSS..",
        };
    }
}

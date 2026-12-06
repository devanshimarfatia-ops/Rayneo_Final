using UnityEngine;

namespace RayneoIdle.UI
{
    /// <summary>
    /// P3-W6 placeholder art and layout for buildings and landmarks on the treasure map (2D line art, RayNeo palette:
    /// S = cyan, I = gray-cyan, A = green). The team replaces the sprites with final art (S-W3); the layout stays.
    ///
    /// Layout in map texels (origin bottom-left of the 140 x 100 map image, like the aim pointer):
    /// plot 1 lower left, plot 2 top center, plot 3 lower right, the landmark in the center between the left and right
    /// chest areas (GDD 6.3: "one landmark in the center of the island"). All four boxes are on land and clear of the
    /// three chest areas; TrashView keeps its pieces clear of them too.
    /// </summary>
    public static class BuildingArt
    {
        public const int BuildingW = 14, BuildingH = 12;
        public const int LandmarkW = 14, LandmarkH = 16;

        /// <summary>Plot boxes in map texels, index = plot (0 passive coins, 1 exploration, 2 real-work coins).</summary>
        public static readonly Rect[] PlotRects =
        {
            new Rect(43, 32, BuildingW, BuildingH),
            new Rect(63, 64, BuildingW, BuildingH),
            new Rect(84, 32, BuildingW, BuildingH),
        };

        /// <summary>Landmark box in map texels (island center, between chest areas 1 and 2).</summary>
        public static readonly Rect LandmarkRect = new Rect(64, 46, LandmarkW, LandmarkH);

        /// <summary>All building boxes (3 plots + landmark), for placement checks (trash keeps clear).</summary>
        public static Rect[] AllRects => new[] { PlotRects[0], PlotRects[1], PlotRects[2], LandmarkRect };

        // ------------------------------------------------------------------ sprites (top row first, 14 x 12)

        /// <summary>Building sprites [age][plot].</summary>
        public static readonly string[][][] Buildings =
        {
            // ---- Wilderness Age ----
            new[]
            {
                new[] // Campfire
                {
                    "..............",
                    "......A.......",
                    ".....AA.......",
                    ".....A.A......",
                    "....A..A.A....",
                    "....A...AA....",
                    "....A....A....",
                    ".....AAAA.....",
                    "..S........S..",
                    "...SS....SS...",
                    ".....SSSS.....",
                    "...SS....SS...",
                },
                new[] // Lookout Tree
                {
                    "......SS......",
                    "....SS..SS....",
                    "...S......S...",
                    "...S......S...",
                    "....SS..SS....",
                    "......SS......",
                    "..IIIISSIIII..",
                    "......SS......",
                    "......SS......",
                    "......SS......",
                    "......SS......",
                    "....SSSSSS....",
                },
                new[] // Shelter
                {
                    "..............",
                    "..............",
                    "......SS......",
                    ".....S..S.....",
                    "....S....S....",
                    "...S......S...",
                    "..S........S..",
                    ".S....AA....S.",
                    "S.....AA.....S",
                    "S.....AA.....S",
                    "S.....AA.....S",
                    "SSSSSSSSSSSSSS",
                },
            },
            // ---- Stone Age ----
            new[]
            {
                new[] // Stone Hearth
                {
                    "..............",
                    "......A.......",
                    ".....A.A......",
                    ".....A..A.....",
                    "....A...A.....",
                    "....AAAAA.....",
                    "..SSSSSSSSSS..",
                    "..S..S..S..S..",
                    "..SSSSSSSSSS..",
                    "..S...S...SS..",
                    "..S...S...SS..",
                    "SSSSSSSSSSSSSS",
                },
                new[] // Cairn Lookout
                {
                    "......SS......",
                    ".....S..S.....",
                    "......SS......",
                    ".....SSSS.....",
                    "....S....S....",
                    ".....SSSS.....",
                    "...SSSSSSSS...",
                    "..S........S..",
                    "...SSSSSSSS...",
                    "..SSSSSSSSSS..",
                    ".S..........S.",
                    "SSSSSSSSSSSSSS",
                },
                new[] // Stone Hut
                {
                    "..............",
                    ".....SSSS.....",
                    "...SS....SS...",
                    "..S........S..",
                    ".S..........S.",
                    ".SSSSSSSSSSSS.",
                    ".S..S....S..S.",
                    ".SSSS.AA.SSSS.",
                    ".S..S.AA.S..S.",
                    ".SSSS.AA.SSSS.",
                    ".S..S.AA.S..S.",
                    "SSSSSSSSSSSSSS",
                },
            },
            // ---- Iron Age ----
            new[]
            {
                new[] // Forge
                {
                    "..........I...",
                    ".........I....",
                    "..........I...",
                    ".........SSS..",
                    ".........S.S..",
                    "..SSSSSSSS.S..",
                    "..S........S..",
                    "..S..AAAA..S..",
                    "..S..A..A..S..",
                    "..S..AAAA..S..",
                    "..S........S..",
                    "SSSSSSSSSSSSSS",
                },
                new[] // Watchtower
                {
                    "....SSSSSS....",
                    "....S.SS.S....",
                    "....SSSSSS....",
                    ".....S..S.....",
                    ".....S..S.....",
                    ".....SSSS.....",
                    ".....S..S.....",
                    ".....S..S.....",
                    ".....SSSS.....",
                    "....S....S....",
                    "...S......S...",
                    "SSSSSSSSSSSSSS",
                },
                new[] // Workshop
                {
                    "..............",
                    "...SSSSSSSS...",
                    "..S........S..",
                    ".SSSSSSSSSSSS.",
                    ".S..........S.",
                    ".S..A.A.....S.",
                    ".S.AAAAA..SS.S",
                    ".S..A.A...SS.S",
                    ".S.AAAAA.....S",
                    ".S..A.A......S",
                    ".S...........S",
                    "SSSSSSSSSSSSSS",
                },
            },
            // ---- Gunpowder Age ----
            new[]
            {
                new[] // Windmill
                {
                    "S...........S.",
                    ".S.........S..",
                    "..S.......S...",
                    "...S.SSS.S....",
                    "....SSASS.....",
                    "...S.SSS.S....",
                    "..S.S...S.S...",
                    ".S..S...S..S..",
                    "....S...S.....",
                    "...S..A..S....",
                    "...S..A..S....",
                    "SSSSSSSSSSSSSS",
                },
                new[] // Signal Tower
                {
                    "......SAAAA...",
                    "......SAAA....",
                    "......SAAAA...",
                    "......S.......",
                    ".....SSS......",
                    ".....S.S......",
                    "....SSSSS.....",
                    "....S.S.S.....",
                    "...SSSSSSS....",
                    "...S..S..S....",
                    "..S...S...S...",
                    "SSSSSSSSSSSSSS",
                },
                new[] // Guild Hall
                {
                    "......SAA.....",
                    "......SA......",
                    "......S.......",
                    ".....SSS......",
                    "...SS...SS....",
                    ".SS.......SS..",
                    "SSSSSSSSSSSSSS",
                    "S.S.S.S..S.S.S",
                    "S.S.S.SAAS.S.S",
                    "S.S.S.SAAS.S.S",
                    "S.S.S.SAAS.S.S",
                    "SSSSSSSSSSSSSS",
                },
            },
            // ---- Cyber-Interstellar Age ----
            new[]
            {
                new[] // Fusion Core
                {
                    "..............",
                    "....SSSSSS....",
                    "...S......S...",
                    "..S..AAAA..S..",
                    "..S.A....A.S..",
                    "..S.A.AA.A.S..",
                    "..S.A.AA.A.S..",
                    "..S.A....A.S..",
                    "..S..AAAA..S..",
                    "...S......S...",
                    "....SSSSSS....",
                    "SSSSSSSSSSSSSS",
                },
                new[] // Star Beacon
                {
                    "......A.......",
                    "....A.A.A.....",
                    "......A.......",
                    "......S.......",
                    ".....SSS......",
                    "....S.S.S.....",
                    "......S.......",
                    ".....S.S......",
                    "....S...S.....",
                    "...S.....S....",
                    "..S.......S...",
                    "SSSSSSSSSSSSSS",
                },
                new[] // Data Office
                {
                    "...SSSSSSSS...",
                    "...S......S...",
                    "...S.AA.AAS...",
                    "...S......S...",
                    "...S.AA.AAS...",
                    "...S......S...",
                    "...S.AA.AAS...",
                    "...S......S...",
                    "...S.AA.AAS...",
                    "...S......S...",
                    "...S..SS..S...",
                    "SSSSSSSSSSSSSS",
                },
            },
        };

        /// <summary>Landmark sprites (14 x 16), index = the age the landmark moved the island into (0 = none).</summary>
        public static readonly string[][] Landmarks =
        {
            null,
            new[] // Stone Circle (Stone Age)
            {
                "..............",
                "..............",
                "..............",
                "..............",
                "..SSSSSSSSSS..",
                "..S.S....S.S..",
                "..SSS....SSS..",
                "..S.S....S.S..",
                "..S.S.AA.S.S..",
                "..S.S.AA.S.S..",
                "..SSS.AA.SSS..",
                "SSS.SSSSSS.SSS",
                "S.S.S....S.S.S",
                "S.S.S....S.S.S",
                "SSSSSSSSSSSSSS",
                "..............",
            },
            new[] // Bell Tower (Iron Age)
            {
                "......SS......",
                ".....S..S.....",
                "....S....S....",
                "....SSSSSS....",
                "....S.AA.S....",
                "....SAAAAS....",
                "....S.AA.S....",
                "....SSSSSS....",
                "....S....S....",
                "....S.SS.S....",
                "....S.SS.S....",
                "....S....S....",
                "...SSSSSSSS...",
                "...S......S...",
                "SSSSSSSSSSSSSS",
                "..............",
            },
            new[] // Fortress Gate (Gunpowder Age)
            {
                "......SAAA....",
                "......SAA.....",
                "S.S...S...S.S.",
                "SSS...S...SSS.",
                "S.SSSSSSSSS.S.",
                "S...........S.",
                "S...SSSSS...S.",
                "S..S.....S..S.",
                "S..S..A..S..S.",
                "S..S..A..S..S.",
                "S..S.....S..S.",
                "S..S.....S..S.",
                "S..S.....S..S.",
                "SSSSSSSSSSSSS.",
                "..............",
                "..............",
            },
            new[] // Launch Spire (Cyber-Interstellar Age)
            {
                "......SS......",
                ".....S..S.....",
                ".....S..S.....",
                ".....SAAS.....",
                ".....S..S.....",
                ".....SAAS.....",
                ".....S..S.....",
                "....SS..SS....",
                "....S.AA.S....",
                "...SS....SS...",
                "...S.S..S.S...",
                "..S..S..S..S..",
                ".S...SAAS...S.",
                "S....S..S....S",
                "SSSSSSSSSSSSSS",
                "..............",
            },
        };

        /// <summary>Building sprite of an age on a plot (cached texture).</summary>
        public static Texture2D Building(int age, int plot)
        {
            age = Mathf.Clamp(age, 0, Buildings.Length - 1);
            return PixelCanvas.FromSpriteCached(Buildings[age][Mathf.Clamp(plot, 0, 2)]);
        }

        /// <summary>Landmark sprite for an age (null for the Wilderness Age).</summary>
        public static Texture2D Landmark(int age) =>
            age <= 0 ? null : PixelCanvas.FromSpriteCached(Landmarks[Mathf.Min(age, Landmarks.Length - 1)]);

        private static Texture2D emptyPlot, emptyLandmark;

        /// <summary>Empty plot: dashed gray-cyan outline (the player sees where buildings go).</summary>
        public static Texture2D EmptyPlot
        {
            get
            {
                if (emptyPlot != null) return emptyPlot;
                var pc = new PixelCanvas(BuildingW, BuildingH);
                pc.Clear();
                pc.DashedRect(0, 0, BuildingW, BuildingH, 2, 2, Palette.Secondary);
                return emptyPlot = pc.ToTexture();
            }
        }

        /// <summary>Empty landmark plot (Wilderness Age): a small dashed cross-marked square.</summary>
        public static Texture2D EmptyLandmark
        {
            get
            {
                if (emptyLandmark != null) return emptyLandmark;
                var pc = new PixelCanvas(LandmarkW, LandmarkH);
                pc.Clear();
                pc.DashedRect(1, 1, LandmarkW - 2, LandmarkW - 2, 2, 2, Palette.Secondary);
                pc.Line(5, 5, 8, 8, Palette.Secondary);
                pc.Line(5, 8, 8, 5, Palette.Secondary);
                return emptyLandmark = pc.ToTexture();
            }
        }
    }
}

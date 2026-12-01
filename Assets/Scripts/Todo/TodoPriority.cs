using System;
using UnityEngine;

namespace RayneoIdle.Todo
{
    /// <summary>To-do priority. Saved as int: never reorder.</summary>
    public enum TodoPriority { Low = 0, Normal = 1, High = 2 }

    /// <summary>Where a to-do comes from.</summary>
    public enum TodoSource { System = 0, Notion = 1 }

    /// <summary>Priority of a voice (system To-do app) to-do. The system app has no priority field, so the game keeps it.</summary>
    [Serializable]
    public class TodoPriorityEntry
    {
        public long key;
        public int priority;
    }

    public static class TodoPriorities
    {
        /// <summary>True: also show text markers ("!! " High, "~ " Low) next to the colors.</summary>
        public static bool UseSymbols = false;

        /// <summary>Text marker before the to-do; empty unless UseSymbols (priority is shown by color).</summary>
        public static string Marker(TodoPriority p) =>
            !UseSymbols ? "" : p == TodoPriority.High ? "!! " : p == TodoPriority.Low ? "~ " : "";

        // Priority colors. Waveguide display: bright, saturated colors only (dark = see-through), red is kept for
        // destructive warnings, green for focus / coins. High = amber, Normal = the RayNeo cyan (Palette.Main),
        // Low = the dimmed gray-cyan (Palette.Secondary).
        public static readonly Color32 HighColor = new Color32(0xFF, 0xC8, 0x3D, 0xFF);
        public static readonly Color32 NormalColor = new Color32(0x4D, 0xE2, 0xFF, 0xFF);
        public static readonly Color32 LowColor = new Color32(0x7F, 0xA8, 0xB8, 0xFF);

        public static Color32 ColorOf(TodoPriority p) => p == TodoPriority.High ? HighColor : p == TodoPriority.Low ? LowColor : NormalColor;

        /// <summary>"#RRGGBB" for rich text (&lt;color=...&gt;).</summary>
        public static string HexOf(TodoPriority p)
        {
            var c = ColorOf(p);
            return $"#{c.r:X2}{c.g:X2}{c.b:X2}";
        }

        public static string Label(TodoPriority p) => p == TodoPriority.High ? "High" : p == TodoPriority.Low ? "Low" : "Normal";

        public static TodoPriority Raise(TodoPriority p) => p == TodoPriority.High ? p : p + 1;
        public static TodoPriority Lower(TodoPriority p) => p == TodoPriority.Low ? p : p - 1;

        /// <summary>
        /// Notion select value -> priority. Accepts the configured names and common ones
        /// (High / Urgent / P1, Low / P3 / P4). Anything else (or empty) = Normal.
        /// </summary>
        public static TodoPriority FromName(string name, string highName, string lowName)
        {
            if (string.IsNullOrWhiteSpace(name)) return TodoPriority.Normal;
            string n = name.Trim();
            if (Eq(n, highName) || Eq(n, "High") || Eq(n, "Urgent") || Eq(n, "P1")) return TodoPriority.High;
            if (Eq(n, lowName) || Eq(n, "Low") || Eq(n, "P3") || Eq(n, "P4")) return TodoPriority.Low;
            return TodoPriority.Normal;
        }

        private static bool Eq(string a, string b) => !string.IsNullOrEmpty(b) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
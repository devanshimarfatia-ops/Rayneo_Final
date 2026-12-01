using System;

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
        /// <summary>Short text marker shown before the to-do ("!! " = High, "" = Normal, "~ " = Low).</summary>
        public static string Marker(TodoPriority p) => p == TodoPriority.High ? "!! " : p == TodoPriority.Low ? "~ " : "";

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

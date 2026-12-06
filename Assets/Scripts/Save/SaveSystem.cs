using System;
using System.IO;
using UnityEngine;

namespace RayneoIdle.Save
{
    /// <summary>
    /// W2: JSON save per slot in Application.persistentDataPath.
    /// Writes go to a temp file first and then replace the real file, so a kill mid-write keeps the old save.
    /// The previous good save is kept as .bak and used when the main file is unreadable.
    /// </summary>
    public static class SaveSystem
    {
        private const string LogTag = "[SaveSystem]";

        /// <summary>Real game slot (D10).</summary>
        public const int MainSlot = 0;
        /// <summary>Demo Mode slot: demo never writes the real save (9.2b).</summary>
        public const int DemoSlot = 1;

        /// <summary>Aim test scene (AimTest.unity): its own slot, never the real save.</summary>
        public const int AimTestSlot = 2;

        public static string PathFor(int slot) => Path.Combine(Application.persistentDataPath, $"save_slot{slot}.json");

        public static bool Exists(int slot) => File.Exists(PathFor(slot)) || File.Exists(PathFor(slot) + ".bak");

        /// <summary>Loads a slot. Returns null when there is no save (fresh install / after Reset).</summary>
        public static SaveData Load(int slot)
        {
            string path = PathFor(slot);
            var data = TryRead(path) ?? TryRead(path + ".bak");
            if (data == null) return null;

            Migrate(data);
            return data;
        }

        /// <summary>
        /// Brings a loaded save up to SaveData.CurrentVersion (also fills blocks missing in old saves).
        /// v1 -> v2 (P3-W2 map sidebar upgrades): the Coin Rate level is kept as it is (it now pays +10/h per level
        /// and has no cap); exploration and luck start at level 0 (JsonUtility leaves missing fields at 0).
        /// v2 -> v3 (P3-W5 manual + auto exploration): auto exploration is owned if the chest search was already on.
        /// v3 -> v4 (P3-W6 buildings and ages): Wilderness Age, three empty plots.
        /// </summary>
        public static void Migrate(SaveData data)
        {
            if (data == null) return;
            data.idle ??= new Idle.IdleState();
            if (data.version < 2)
            {
                data.idle.coinRateLevel = Math.Max(0, data.idle.coinRateLevel);
                data.idle.explorationLevel = Math.Max(0, data.idle.explorationLevel);
                data.idle.luckLevel = Math.Max(0, data.idle.luckLevel);
                Debug.Log($"{LogTag} migrate v{data.version} -> v2: Coin Rate level {data.idle.coinRateLevel} kept, " +
                          $"exploration {data.idle.explorationLevel}, luck {data.idle.luckLevel}");
            }
            if (data.version < 3)
            {
                // P3-W5 decision: a save that was already past the onboarding (chest search on) explored automatically
                // before manual exploration existed, so it keeps doing so: auto exploration counts as owned (nothing
                // the player had is taken away, GDD E2; the GDD timeline has it bought on day 1). A save still in the
                // onboarding starts with manual exploration like a new player.
                data.idle.autoExplore = data.idle.chestSearchActive;
                data.idle.tripActive = false;
                Debug.Log($"{LogTag} migrate -> v3: auto exploration {(data.idle.autoExplore ? "owned (search was on)" : "not owned")}");
            }
            if (data.version < 4)
            {
                // P3-W6: buildings and ages are new. JsonUtility leaves idle.age at 0 (Wilderness Age); plots are
                // normalized below (all empty).
                Debug.Log($"{LogTag} migrate -> v4: Wilderness Age, no buildings");
            }
            // Every version: 3 building plots (old saves have no array; a short one keeps what it has).
            if (data.idle.plots == null || data.idle.plots.Length < Idle.IdleCore.PlotCount)
            {
                var plots = new int[Idle.IdleCore.PlotCount];
                if (data.idle.plots != null) Array.Copy(data.idle.plots, plots, data.idle.plots.Length);
                data.idle.plots = plots;
            }
            data.idle.age = Math.Max(0, data.idle.age);
            data.version = SaveData.CurrentVersion;
            data.cards ??= new Cards.CardCollectionState();
            data.island ??= new Island.IslandState();
            data.rewardedTodoTimestamps ??= new System.Collections.Generic.List<long>();
            if (data.zoneNames == null || data.zoneNames.Length < 3) data.zoneNames = new[] { "Work", "Bedroom", "Kitchen" };
            data.profile ??= new Profile.ProfileState();
        }

        public static void Write(int slot, SaveData data)
        {
            string path = PathFor(slot);
            string tmp = path + ".tmp";
            try
            {
                data.savedUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                File.WriteAllText(tmp, JsonUtility.ToJson(data));
                if (File.Exists(path)) File.Copy(path, path + ".bak", true);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e)
            {
                Debug.LogError($"{LogTag} write slot {slot} failed: {e.Message}");
            }
        }

        /// <summary>Reset (D10): deletes the slot and its backup.</summary>
        public static void Delete(int slot)
        {
            string path = PathFor(slot);
            foreach (var p in new[] { path, path + ".bak", path + ".tmp" })
            {
                try { if (File.Exists(p)) File.Delete(p); }
                catch (Exception e) { Debug.LogError($"{LogTag} delete {p} failed: {e.Message}"); }
            }
            Debug.Log($"{LogTag} slot {slot} deleted");
        }

        private static SaveData TryRead(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return null;
                return JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{LogTag} read {path} failed: {e.Message}");
                return null;
            }
        }
    }
}

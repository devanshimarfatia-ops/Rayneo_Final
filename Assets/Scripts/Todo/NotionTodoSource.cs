using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace RayneoIdle.Todo
{
    /// <summary>Notion connection settings (notion.json). Never commit a file with a real token.</summary>
    [Serializable]
    public class NotionConfig
    {
        /// <summary>Internal integration secret ("ntn_...").</summary>
        public string token = "";
        /// <summary>The database id (from its link). The data source id is looked up from it.</summary>
        public string databaseId = "";
        /// <summary>Optional: the data source id, if known (skips the lookup).</summary>
        public string dataSourceId = "";
        /// <summary>Title property. Empty = the database's title property, whatever its name.</summary>
        public string titleProperty = "";
        public string doneProperty = "Done";
        /// <summary>"checkbox" (Done ticked = finished) or "status" (status name == doneValue = finished).</summary>
        public string doneType = "checkbox";
        public string doneValue = "Done";
        /// <summary>Select property with the priority. Empty = no priority sync.</summary>
        public string priorityProperty = "Priority";
        public string highValue = "High";
        public string normalValue = "Normal";
        public string lowValue = "Low";
        /// <summary>Select property with the zone (an anchor name, e.g. "Work"). Empty = zone from a "(Work)-" title prefix.</summary>
        public string zoneProperty = "Zone";
        /// <summary>Seconds between automatic syncs.</summary>
        public float pollSeconds = 60f;
        /// <summary>True: to-dos added by voice in the game are also created in Notion (and appear there).</summary>
        public bool voiceToNotion = true;
        /// <summary>True: after the copy is in Notion, the voice original is deleted from the RayNeo To-do app
        /// (Notion becomes the one list). False: it stays there too (the game still shows it only once).</summary>
        public bool removeVoiceCopy = true;

        public bool IsValid => !string.IsNullOrWhiteSpace(token) &&
                               (!string.IsNullOrWhiteSpace(databaseId) || !string.IsNullOrWhiteSpace(dataSourceId));
    }

    /// <summary>An open Notion task as the game keeps it (also the offline cache).</summary>
    [Serializable]
    public class NotionTask
    {
        public string pageId;
        public string title;
        public string zoneName;
        public string priorityName;
        /// <summary>Stable negative key from the page id (rewards, focus); never collides with system timestamps.</summary>
        public long key;
    }

    [Serializable]
    internal class NotionCache
    {
        public List<NotionTask> tasks = new List<NotionTask>();
    }

    /// <summary>
    /// Notion as a second to-do source (next to the voice / system To-do app), for adding tasks by hand and
    /// setting their priority on a phone or laptop. Uses an internal integration token (no sign-in on the glasses).
    ///
    /// Setup: config file notion.json. Device: Application.persistentDataPath/notion.json (adb push). Editor:
    /// the project folder (next to Assets) as notion.local.json. Without a valid file the source stays off.
    ///
    /// Triggers:
    ///   Start + every pollSeconds (+ RequestSync from the To-do panel) -> query the open tasks (async, never
    ///   blocks a frame); the result replaces Tasks, is cached to disk (offline start) and fires OnTasksChanged.
    ///   SetDone / SetPriority (ZoneTodoService) -> local change at once + PATCH the page; on failure LastError
    ///   is set and the next sync restores the real state.
    ///   CreateTask (ZoneTodoService, after a voice create) -> POST /v1/pages into the data source; the new
    ///   task is added to Tasks at once.
    /// API: Notion-Version 2025-09-03 (databases contain data sources; queries go to /v1/data_sources/{id}/query).
    /// </summary>
    public class NotionTodoSource : MonoBehaviour
    {
        private const string LogTag = "[Notion]";
        private const string Api = "https://api.notion.com/v1/";
        private const string ApiVersion = "2025-09-03";

        public NotionConfig Config { get; private set; }
        public bool Configured => Config != null && Config.IsValid;
        public bool Syncing { get; private set; }
        public string LastError { get; private set; }
        /// <summary>Realtime (Time.realtimeSinceStartup) of the last successful sync, -1 = never.</summary>
        public float LastSyncTime { get; private set; } = -1f;

        public IReadOnlyList<NotionTask> Tasks => tasks;
        public event Action OnTasksChanged;

        private List<NotionTask> tasks = new List<NotionTask>();
        private string dataSourceId;
        private string titlePropertyName; // detected on the first sync (or from the config)
        private float nextSync;

        private static string ConfigPath =>
#if UNITY_EDITOR
            Path.Combine(Application.dataPath, "..", "notion.local.json");
#else
            Path.Combine(Application.persistentDataPath, "notion.json");
#endif
        private static string CachePath => Path.Combine(Application.persistentDataPath, "notion_cache.json");

        private void Awake()
        {
            LoadConfig();
            if (!Configured) return;
            dataSourceId = Config.dataSourceId;
            LoadCache();
        }

        private void Update()
        {
            if (!Configured || Syncing || Time.realtimeSinceStartup < nextSync) return;
            StartCoroutine(Sync());
        }

        // Trigger: back from another app (system voice screen, glasses taken off) -> sync soon.
        private void OnApplicationFocus(bool focus)
        {
            if (focus) nextSync = Mathf.Min(nextSync, Time.realtimeSinceStartup + 2f);
        }

        /// <summary>Sync now (To-do panel open, "Sync Notion" row). Ignored while a sync runs.</summary>
        public void RequestSync()
        {
            if (Configured && !Syncing) StartCoroutine(Sync());
        }

        /// <summary>"synced 2 min ago" / "syncing..." / the last error, for the To-do panel.</summary>
        public string StatusText
        {
            get
            {
                if (!Configured) return "not set up";
                if (Syncing) return "syncing...";
                if (!string.IsNullOrEmpty(LastError)) return "offline: " + LastError;
                if (LastSyncTime < 0) return tasks.Count > 0 ? "cached" : "waiting";
                int min = Mathf.FloorToInt((Time.realtimeSinceStartup - LastSyncTime) / 60f);
                return min < 1 ? "synced just now" : $"synced {min} min ago";
            }
        }

        // ---------------------------------------------------------------- writes

        /// <summary>Marks the task done in Notion; it disappears from the game at once.</summary>
        public void SetDone(NotionTask task)
        {
            if (task == null) return;
            tasks.RemoveAll(t => t.pageId == task.pageId);
            SaveCache();
            OnTasksChanged?.Invoke();
            string value = Config.doneType == "status"
                ? $"{{\"status\":{{\"name\":{MiniJson.Quote(Config.doneValue)}}}}}"
                : "{\"checkbox\":true}";
            StartCoroutine(Patch(task.pageId, $"{{\"properties\":{{{MiniJson.Quote(Config.doneProperty)}:{value}}}}}"));
        }

        /// <summary>Writes the priority select in Notion (and locally at once).</summary>
        public void SetPriority(NotionTask task, TodoPriority priority)
        {
            if (task == null || string.IsNullOrEmpty(Config.priorityProperty)) return;
            string name = priority == TodoPriority.High ? Config.highValue : priority == TodoPriority.Low ? Config.lowValue : Config.normalValue;
            task.priorityName = name;
            SaveCache();
            OnTasksChanged?.Invoke();
            StartCoroutine(Patch(task.pageId,
                $"{{\"properties\":{{{MiniJson.Quote(Config.priorityProperty)}:{{\"select\":{{\"name\":{MiniJson.Quote(name)}}}}}}}}}"));
        }

        public TodoPriority PriorityOf(NotionTask t) => TodoPriorities.FromName(t.priorityName, Config?.highValue, Config?.lowValue);

        // ---------------------------------------------------------------- sync

        private IEnumerator Sync()
        {
            Syncing = true;
            nextSync = Time.realtimeSinceStartup + Mathf.Max(15f, Config.pollSeconds);

            yield return EnsureDataSource();
            if (string.IsNullOrEmpty(dataSourceId)) { Syncing = false; yield break; }

            string filter = Config.doneType == "status"
                ? $"{{\"property\":{MiniJson.Quote(Config.doneProperty)},\"status\":{{\"does_not_equal\":{MiniJson.Quote(Config.doneValue)}}}}}"
                : $"{{\"property\":{MiniJson.Quote(Config.doneProperty)},\"checkbox\":{{\"equals\":false}}}}";

            var result = new List<NotionTask>();
            string cursor = null;
            for (int page = 0; page < 5; page++) // at most 500 open tasks
            {
                string req = "{\"page_size\":100,\"filter\":" + filter + (cursor != null ? ",\"start_cursor\":" + MiniJson.Quote(cursor) : "") + "}";
                string body = null;
                yield return Send("POST", $"data_sources/{dataSourceId}/query", req, r => body = r);
                var json = MiniJson.Parse(body);
                var results = MiniJson.List(json, "results");
                if (results == null) { Syncing = false; yield break; } // LastError set by Send
                foreach (var r in results)
                {
                    var t = ParsePage(r);
                    if (t != null) result.Add(t);
                }
                if (!(MiniJson.Get(json, "has_more") is bool more) || !more) break;
                cursor = MiniJson.Str(json, "next_cursor");
                if (cursor == null) break;
            }

            tasks = result;
            LastError = null;
            LastSyncTime = Time.realtimeSinceStartup;
            Syncing = false;
            SaveCache();
            Debug.Log($"{LogTag} synced {tasks.Count} open tasks");
            OnTasksChanged?.Invoke();
        }

        // One-time: database id -> its (first) data source id.
        private IEnumerator EnsureDataSource()
        {
            if (!string.IsNullOrEmpty(dataSourceId)) yield break;
            string body = null;
            yield return Send("GET", "databases/" + Config.databaseId, null, r => body = r);
            var sources = MiniJson.List(MiniJson.Parse(body), "data_sources");
            dataSourceId = sources != null && sources.Count > 0 ? MiniJson.Str(sources[0], "id") : null;
            if (string.IsNullOrEmpty(dataSourceId) && string.IsNullOrEmpty(LastError))
                LastError = "database not found (shared with the integration?)";
        }

        // ---------------------------------------------------------------- create

        /// <summary>
        /// Creates an open task in the Notion database (title, optional Zone and Priority selects).
        /// onDone(true) when Notion accepted it; the task is then already in Tasks.
        /// </summary>
        public void CreateTask(string title, string zoneName, TodoPriority priority, Action<bool> onDone)
        {
            if (!Configured || string.IsNullOrWhiteSpace(title)) { onDone?.Invoke(false); return; }
            StartCoroutine(Create(title.Trim(), zoneName, priority, onDone));
        }

        private IEnumerator Create(string title, string zoneName, TodoPriority priority, Action<bool> onDone)
        {
            yield return EnsureDataSource();
            if (string.IsNullOrEmpty(dataSourceId)) { onDone?.Invoke(false); yield break; }

            string titleProp = !string.IsNullOrEmpty(Config.titleProperty) ? Config.titleProperty
                             : !string.IsNullOrEmpty(titlePropertyName) ? titlePropertyName : "Name";
            var props = new StringBuilder();
            props.Append(MiniJson.Quote(titleProp)).Append(":{\"title\":[{\"text\":{\"content\":").Append(MiniJson.Quote(title)).Append("}}]}");
            if (!string.IsNullOrEmpty(Config.priorityProperty) && priority != TodoPriority.Normal)
            {
                string pName = priority == TodoPriority.High ? Config.highValue : Config.lowValue;
                props.Append(',').Append(MiniJson.Quote(Config.priorityProperty)).Append(":{\"select\":{\"name\":").Append(MiniJson.Quote(pName)).Append("}}");
            }
            if (!string.IsNullOrEmpty(Config.zoneProperty) && !string.IsNullOrWhiteSpace(zoneName))
                props.Append(',').Append(MiniJson.Quote(Config.zoneProperty)).Append(":{\"select\":{\"name\":").Append(MiniJson.Quote(zoneName)).Append("}}");

            string json = "{\"parent\":{\"type\":\"data_source_id\",\"data_source_id\":" + MiniJson.Quote(dataSourceId) +
                          "},\"properties\":{" + props + "}}";
            string body = null;
            yield return Send("POST", "pages", json, r => body = r);
            var created = body != null ? ParsePage(MiniJson.Parse(body)) : null;
            if (created == null) { onDone?.Invoke(false); yield break; }

            tasks.RemoveAll(t => t.pageId == created.pageId);
            tasks.Add(created);
            SaveCache();
            Debug.Log($"{LogTag} created \"{created.title}\"");
            OnTasksChanged?.Invoke();
            onDone?.Invoke(true);
        }

        private NotionTask ParsePage(object page)
        {
            string id = MiniJson.Str(page, "id");
            var props = MiniJson.Obj(page, "properties");
            if (id == null || props == null) return null;

            // Title: the configured property, or the one of type "title".
            object titleProp = null;
            if (!string.IsNullOrEmpty(Config.titleProperty)) props.TryGetValue(Config.titleProperty, out titleProp);
            if (titleProp == null)
                foreach (var kv in props)
                    if (MiniJson.Str(kv.Value, "type") == "title") { titleProp = kv.Value; titlePropertyName = kv.Key; break; }
            var sb = new StringBuilder();
            var parts = MiniJson.List(titleProp, "title");
            if (parts != null) foreach (var p in parts) sb.Append(MiniJson.Str(p, "plain_text"));
            string title = sb.ToString().Trim();
            if (title.Length == 0) return null; // empty rows in the database

            return new NotionTask
            {
                pageId = id,
                title = title,
                zoneName = SelectName(props, Config.zoneProperty),
                priorityName = SelectName(props, Config.priorityProperty),
                key = KeyOf(id),
            };
        }

        // Select (or status) value name of a property, null if missing / empty.
        private static string SelectName(Dictionary<string, object> props, string property)
        {
            if (string.IsNullOrEmpty(property) || !props.TryGetValue(property, out var p)) return null;
            return MiniJson.Str(p, "select", "name") ?? MiniJson.Str(p, "status", "name");
        }

        /// <summary>FNV-1a 64 of the page id, as a negative number (system to-do keys are positive timestamps).</summary>
        public static long KeyOf(string pageId)
        {
            ulong h = 14695981039346656037UL;
            foreach (char c in pageId.Replace("-", "")) { h ^= c; h *= 1099511628211UL; }
            return -(long)(h & 0x7FFFFFFFFFFFFFFFUL) - 1;
        }

        // ---------------------------------------------------------------- http

        private IEnumerator Patch(string pageId, string json)
        {
            bool ok = false;
            yield return Send("PATCH", "pages/" + pageId, json, r => ok = r != null);
            if (!ok) nextSync = Time.realtimeSinceStartup + 5f; // re-read the real state soon
        }

        // onDone gets the response body, or null on any failure (LastError is set).
        private IEnumerator Send(string method, string path, string json, Action<string> onDone)
        {
            using (var req = new UnityWebRequest(Api + path, method))
            {
                if (json != null)
                {
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                    req.SetRequestHeader("Content-Type", "application/json");
                }
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Authorization", "Bearer " + Config.token);
                req.SetRequestHeader("Notion-Version", ApiVersion);
                req.timeout = 15;
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    string msg = MiniJson.Str(MiniJson.Parse(req.downloadHandler?.text), "message") ?? req.error;
                    LastError = Short(msg);
                    Debug.LogWarning($"{LogTag} {method} {path} failed ({req.responseCode}): {msg}");
                    onDone(null);
                    yield break;
                }
                onDone(req.downloadHandler.text);
            }
        }

        private static string Short(string s) => string.IsNullOrEmpty(s) ? "error" : s.Length <= 40 ? s : s.Substring(0, 39) + "…";

        // ---------------------------------------------------------------- files

        private void LoadConfig()
        {
            try
            {
                if (!File.Exists(ConfigPath))
                {
                    Debug.Log($"{LogTag} no config at {ConfigPath}: Notion off");
                    return;
                }
                Config = JsonUtility.FromJson<NotionConfig>(File.ReadAllText(ConfigPath));
                if (!Configured) Debug.LogWarning($"{LogTag} config incomplete (token + databaseId needed)");
                else Debug.Log($"{LogTag} config loaded");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{LogTag} could not read {ConfigPath}: {e.Message}");
                Config = null;
            }
        }

        private void LoadCache()
        {
            try
            {
                if (!File.Exists(CachePath)) return;
                var c = JsonUtility.FromJson<NotionCache>(File.ReadAllText(CachePath));
                if (c?.tasks != null) tasks = c.tasks;
            }
            catch (Exception e) { Debug.LogWarning($"{LogTag} cache unreadable: {e.Message}"); }
        }

        private void SaveCache()
        {
            try { File.WriteAllText(CachePath, JsonUtility.ToJson(new NotionCache { tasks = tasks })); }
            catch (Exception e) { Debug.LogWarning($"{LogTag} cache not saved: {e.Message}"); }
        }
    }
}
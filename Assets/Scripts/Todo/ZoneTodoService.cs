using System;
using System.Collections.Generic;
using System.Linq;
using RayneoIdle.Game;
using RayneoIdle.Zones;
using UnityEngine;

namespace RayneoIdle.Todo
{
    /// <summary>A system todo as the game shows it.</summary>
    public struct ZoneTodo
    {
        /// <summary>Key: system to-do = creation timestamp; Notion task = NotionTodoSource.KeyOf(page id) (negative).</summary>
        public long timestamp;
        public TodoZone zone;
        /// <summary>Text without the "(Zone)-" prefix.</summary>
        public string displayText;
        /// <summary>System to-do only.</summary>
        public RemoteTodo raw;
        public TodoPriority priority;
        public TodoSource source;
        /// <summary>Notion task only.</summary>
        public NotionTask notion;
    }

    /// <summary>
    /// W7 zone -> To-do glue.
    /// - Current zone comes ONLY from ModeManager.OnModeChanged (never from the detector), so detection can be swapped.
    /// - Todos live in the system To-do app (SystemTodoClient). The zone is a text prefix (D3, see ZoneTag).
    /// - Visible list = todos of the current zone, plus General todos (if showGeneralInsideZones).
    ///   Outside any zone (AppMode.Default) only General todos show.
    /// - New todo: StartVoiceCreate() opens the system voice screen; our app pauses. On resume the list is
    ///   re-read and any new timestamp is renamed to "(Zone)-text" with todoEdit (unless the zone is General).
    /// - Finish: todoSetFinished + IdleCore.RewardTodo(), paid once per todo timestamp (saved list).
    /// - Notion (NotionTodoSource, optional): open tasks of a Notion database are merged into the same list.
    ///   Zone = the task's Zone select (anchor name) or a "(Zone)-" title prefix; priority = its Priority select.
    ///   Finishing ticks Done in Notion.
    /// - Priority: Notion tasks keep it in Notion; voice to-dos in SaveData.todoPriorities. The list is sorted
    ///   High -> Normal -> Low, oldest first inside a priority. The reward is scaled by priority (IdleConfig:
    ///   todoHighMultiplier for the first todoHighBonusPerDay High finishes of a day, todoLowMultiplier).
    /// </summary>
    public class ZoneTodoService : MonoBehaviour
    {
        private const string LogTag = "[ZoneTodo]";

        [Tooltip("Optional. If empty, found in the scene. Without a ModeManager the zone is always General.")]
        [SerializeField] private ModeManager modeManager;

        [Tooltip("Show General (untagged) todos while inside a zone too. Off = a zone shows only its own todos.")]
        [SerializeField] private bool showGeneralInsideZones = true;

        [Tooltip("Write the (Zone)- prefix with todoEdit after a voice create. Off if todoEdit fails on device.")]
        [SerializeField] private bool tagNewTodos = true;

        public TodoZone CurrentZone { get; private set; } = TodoZone.General;

        /// <summary>Todos visible in the current zone, oldest first.</summary>
        public IReadOnlyList<ZoneTodo> Visible => visible;

        public bool WaitingForVoice => voiceSnapshot != null;

        /// <summary>(new zone)</summary>
        public event Action<TodoZone> OnZoneChanged;
        /// <summary>Visible list was rebuilt (zone change, refresh, create, finish).</summary>
        public event Action OnListChanged;
        /// <summary>A todo created through the voice flow came back (already tagged).</summary>
        public event Action<ZoneTodo> OnTodoCreated;
        /// <summary>(todo, coins paid; 0 if it had been paid before)</summary>
        public event Action<ZoneTodo, double> OnTodoFinished;
        /// <summary>The voice flow returned without a new todo (cancelled, no network, not understood).</summary>
        public event Action OnVoiceCreateFailed;

        private readonly List<ZoneTodo> visible = new List<ZoneTodo>();
        private List<RemoteTodo> unfinished = new List<RemoteTodo>();
        private HashSet<long> voiceSnapshot; // timestamps before startTodo; null = not waiting
        private TodoZone voiceZone;

        private bool modeBound;
        private NotionTodoSource notion;

        /// <summary>The Notion source (always present; Configured = false without notion.json).</summary>
        public NotionTodoSource Notion => notion;

        private void Awake()
        {
            notion = GetComponent<NotionTodoSource>();
            if (notion == null) notion = gameObject.AddComponent<NotionTodoSource>();
            notion.OnTasksChanged += RebuildVisible;
            notion.OnTasksChanged += UploadPendingVoiceTodos; // a sync worked = online: retry waiting uploads
        }

        private void OnEnable()
        {
            BindModeManager();
            Refresh();
        }

        // AnchorZoneBootstrap creates the ModeManager in its own Awake; Awake order between objects is not
        // defined, so try again in Start when it was not there yet in OnEnable.
        private void Start() => BindModeManager();

        private void BindModeManager()
        {
            if (modeBound) return;
            if (modeManager == null) modeManager = FindObjectOfType<ModeManager>();
            if (modeManager == null) return;
            modeManager.OnModeChanged += HandleModeChanged;
            modeBound = true;
            if (modeManager.CurrentMode != AppMode.Default) SetZone(MapMode(modeManager.CurrentMode));
        }

        private void OnDisable()
        {
            if (modeManager != null && modeBound) modeManager.OnModeChanged -= HandleModeChanged;
            modeBound = false;
        }

        // Trigger: ModeManager confirmed a zone enter / exit.
        private void HandleModeChanged(AppMode previous, AppMode current) => SetZone(MapMode(current));

        public static TodoZone MapMode(AppMode mode)
        {
            switch (mode)
            {
                case AppMode.Work: return TodoZone.Work;
                case AppMode.Bedroom: return TodoZone.Bedroom;
                case AppMode.Kitchen: return TodoZone.Kitchen;
                default: return TodoZone.General;
            }
        }

        /// <summary>Also usable as the manual fallback (R1: pick the zone from a list if anchors do not persist).</summary>
        public void SetZone(TodoZone zone)
        {
            if (zone == CurrentZone) return;
            CurrentZone = zone;
            Debug.Log($"{LogTag} zone -> {zone}");
            RebuildVisible();
            OnZoneChanged?.Invoke(zone);
        }

        // ------------------------------------------------------------------ list

        /// <summary>Current anchor slot names (save data), or the defaults without a session.</summary>
        public IReadOnlyList<string> Names =>
            GameSession.Instance != null && GameSession.Instance.Data.zoneNames != null ? GameSession.Instance.Data.zoneNames : ZoneTag.DefaultNames;

        /// <summary>Name the player gave the zone's anchor slot ("To-do" area header, panel titles).</summary>
        public string ZoneDisplayName(TodoZone zone)
        {
            int slot = ZoneTag.ToSlot(zone);
            if (slot < 0) return "General";
            var n = Names;
            return slot < n.Count && !string.IsNullOrWhiteSpace(n[slot]) ? n[slot] : ZoneTag.DefaultNames[slot];
        }

        /// <summary>
        /// Renames an anchor slot and rewrites the "(Name)-" prefix of that slot's open todos with todoEdit,
        /// so they stay in the zone. Returns the cleaned name that was stored.
        /// </summary>
        public string RenameSlot(int slot, string newName)
        {
            var session = GameSession.Instance;
            newName = ZoneTag.Clean(newName);
            if (session == null || slot < 0 || slot > 2 || string.IsNullOrEmpty(newName)) return null;

            var oldNames = (string[])session.Data.zoneNames.Clone();
            session.Data.zoneNames[slot] = newName;
            session.Save();

            var zone = ZoneTag.FromSlot(slot);
            int retagged = 0;
            foreach (var t in SystemTodoClient.GetUnfinished())
            {
                // Strip the prefix with the OLD names, then add the new one. (Device test 4: formatting with the new
                // names could not see the old prefix, so renames stacked: "(Work)-(Study)-(Office)-text".)
                if (ZoneTag.Parse(t.text, oldNames, out string body) != zone) continue;
                string text = ZoneTag.Format(zone, ZoneTag.StripAllPrefixes(body), session.Data.zoneNames);
                if (text != t.text && SystemTodoClient.EditText(t, text)) retagged++;
            }
            Debug.Log($"{LogTag} slot {slot + 1} renamed to {newName}, {retagged} todos retagged");
            Refresh();
            OnZoneChanged?.Invoke(CurrentZone); // names changed: headers redraw
            return newName;
        }

        /// <summary>Re-reads the system To-do list (blocking binder call, a few ms).</summary>
        public void Refresh()
        {
            unfinished = SystemTodoClient.GetUnfinished();
            RebuildVisible();
        }

        /// <summary>Refresh + ask Notion for a sync (async; the list updates again when it arrives).</summary>
        public void RefreshAll()
        {
            Refresh();
            notion?.RequestSync();
        }

        private bool ShowInCurrentZone(TodoZone zone) =>
            zone == CurrentZone || (zone == TodoZone.General && (CurrentZone == TodoZone.General || showGeneralInsideZones));

        private void RebuildVisible()
        {
            var all = new List<ZoneTodo>();
            var uploaded = GameSession.Instance?.Data.notionUploadedVoice;
            foreach (var t in unfinished)
            {
                // Already copied to Notion: the Notion copy is shown instead (no duplicate).
                if (uploaded != null && notion != null && notion.Configured && uploaded.Contains(t.timestamp)) continue;
                var zone = ZoneTag.Parse(t.text, Names, out string body);
                if (ShowInCurrentZone(zone))
                    all.Add(new ZoneTodo { timestamp = t.timestamp, zone = zone, displayText = body, raw = t,
                                           priority = SavedPriority(t.timestamp), source = TodoSource.System });
            }
            if (notion != null && notion.Configured)
            {
                foreach (var n in notion.Tasks)
                {
                    // Zone: the Zone select (anchor name or default name), else a "(Zone)-" title prefix.
                    var zone = ZoneTag.Parse(n.title, Names, out string body);
                    if (!string.IsNullOrWhiteSpace(n.zoneName)) zone = ZoneFromName(n.zoneName);
                    if (ShowInCurrentZone(zone))
                        all.Add(new ZoneTodo { timestamp = n.key, zone = zone, displayText = body, priority = notion.PriorityOf(n),
                                               source = TodoSource.Notion, notion = n });
                }
            }
            // High first; inside a priority voice to-dos oldest first, then Notion in database order (stable sort).
            visible.Clear();
            visible.AddRange(all.Select((t, i) => (t, i))
                                .OrderByDescending(x => x.t.priority)
                                .ThenBy(x => x.t.source == TodoSource.System ? x.t.timestamp : long.MaxValue)
                                .ThenBy(x => x.i)
                                .Select(x => x.t));
            OnListChanged?.Invoke();
        }

        /// <summary>Anchor name ("Desk", "Work", ...) to zone; unknown names = General.</summary>
        private TodoZone ZoneFromName(string name)
        {
            var z = ZoneTag.Parse($"({name})-x", Names, out _);
            return z;
        }

        // ------------------------------------------------------------------ priority

        private TodoPriority SavedPriority(long key)
        {
            var list = GameSession.Instance?.Data.todoPriorities;
            if (list == null) return TodoPriority.Normal;
            var e = list.Find(p => p.key == key);
            return e != null ? (TodoPriority)e.priority : TodoPriority.Normal;
        }

        /// <summary>Sets a to-do's priority: written to Notion for Notion tasks, saved in the game for voice to-dos.</summary>
        public void SetPriority(ZoneTodo todo, TodoPriority priority)
        {
            if (todo.source == TodoSource.Notion)
            {
                notion.SetPriority(todo.notion, priority); // fires OnTasksChanged -> RebuildVisible
                return;
            }
            var session = GameSession.Instance;
            if (session == null) return;
            session.Data.todoPriorities ??= new List<TodoPriorityEntry>();
            var list = session.Data.todoPriorities;
            list.RemoveAll(p => p.key == todo.timestamp);
            if (priority != TodoPriority.Normal) list.Add(new TodoPriorityEntry { key = todo.timestamp, priority = (int)priority });
            session.Save();
            RebuildVisible();
        }

        /// <summary>High finishes left today that still get the High multiplier.</summary>
        public int HighBonusLeftToday
        {
            get
            {
                var s = GameSession.Instance;
                if (s == null) return 0;
                int used = s.Data.highBonusDay == Today ? s.Data.highBonusCount : 0;
                return Mathf.Max(0, s.Config.todoHighBonusPerDay - used);
            }
        }

        private static string Today => DateTime.Now.ToString("yyyy-MM-dd");

        // Reward multiplier for a finish; uses up one daily High bonus.
        private double TakeMultiplier(TodoPriority p, GameSession s)
        {
            var cfg = s.Config;
            if (p == TodoPriority.Low) return cfg.todoLowMultiplier;
            if (p != TodoPriority.High) return 1.0;
            if (s.Data.highBonusDay != Today) { s.Data.highBonusDay = Today; s.Data.highBonusCount = 0; }
            if (s.Data.highBonusCount >= cfg.todoHighBonusPerDay) return 1.0; // cap reached: pays like Normal
            s.Data.highBonusCount++;
            return cfg.todoHighMultiplier;
        }

        // ------------------------------------------------------------------ create (voice)

        /// <summary>Opens the system voice-create screen. The new todo is tagged with the zone at this moment.</summary>
        public bool StartVoiceCreate()
        {
            var before = SystemTodoClient.GetUnfinished();
            voiceSnapshot = new HashSet<long>();
            foreach (var t in before) voiceSnapshot.Add(t.timestamp);
            voiceZone = CurrentZone;

            if (SystemTodoClient.StartVoiceCreate())
            {
                Debug.Log($"{LogTag} voice create started (zone {voiceZone})");
#if UNITY_EDITOR
                CompleteVoiceCreate(); // Editor fake adds the item at once; there is no pause
#endif
                return true;
            }
            voiceSnapshot = null;
            OnVoiceCreateFailed?.Invoke();
            return false;
        }

        // Trigger: app resumes after the system voice screen (pause false / focus true).
        private void OnApplicationPause(bool paused)
        {
            if (!paused && voiceSnapshot != null) CompleteVoiceCreate();
        }

        private void OnApplicationFocus(bool focus)
        {
            if (focus && voiceSnapshot != null) CompleteVoiceCreate();
        }

        // ------------------------------------------------------------------ voice text capture (anchor rename)

        /// <summary>
        /// Free speech is not available on X3 Pro (Android SpeechRecognizer is a stub), so a spoken anchor name
        /// is captured through the system To-do voice flow: a temporary todo is created, its text is returned to
        /// <paramref name="onText"/> (null when nothing came back), and the todo is deleted again. Needs network.
        /// </summary>
        public bool StartVoiceCapture(Action<string> onText)
        {
            captureCallback = onText;
            if (StartVoiceCreate()) return true;
            captureCallback = null;
            return false;
        }

        private Action<string> captureCallback;

        private void CompleteVoiceCreate()
        {
            var snapshot = voiceSnapshot;
            voiceSnapshot = null;
            var now = SystemTodoClient.GetUnfinished();

            RemoteTodo created = null;
            foreach (var t in now)
                if (!snapshot.Contains(t.timestamp) && (created == null || t.timestamp > created.timestamp)) created = t;

            // Capture mode: hand the text over and delete the temporary todo (it is not a real task).
            if (captureCallback != null)
            {
                var cb = captureCallback;
                captureCallback = null;
                if (created != null && !SystemTodoClient.Delete(created.timestamp))
                    Debug.LogWarning($"{LogTag} could not delete the temporary todo {created.timestamp}");
                Debug.Log($"{LogTag} voice capture: {(created != null ? created.text : "(nothing)")}");
                Refresh();
                cb(created?.text);
                return;
            }

            if (created == null)
            {
                Debug.Log($"{LogTag} voice create returned with no new todo");
                unfinished = now;
                RebuildVisible();
                OnVoiceCreateFailed?.Invoke();
                return;
            }

            if (tagNewTodos && voiceZone != TodoZone.General)
            {
                string tagged = ZoneTag.Format(voiceZone, created.text, Names);
                if (SystemTodoClient.EditText(created, tagged)) created.text = tagged;
                else Debug.LogWarning($"{LogTag} todoEdit failed, todo stays General: {created.text}");
            }

            Refresh();
            var zone = ZoneTag.Parse(created.text, Names, out string body);
            var item = new ZoneTodo { timestamp = created.timestamp, zone = zone, displayText = body, raw = created };
            Debug.Log($"{LogTag} created [{zone}] {body}");
            OnTodoCreated?.Invoke(item);

            // Trigger: a voice to-do was created -> also create it in Notion (when set up), so both lists match.
            var session = GameSession.Instance;
            if (session != null && notion != null && notion.Configured && notion.Config.voiceToNotion)
            {
                session.Data.notionPendingUploads ??= new List<long>();
                if (!session.Data.notionPendingUploads.Contains(created.timestamp)) session.Data.notionPendingUploads.Add(created.timestamp);
                session.Save();
                UploadPendingVoiceTodos();
            }
        }

        // ------------------------------------------------------------------ voice -> Notion

        private readonly HashSet<long> uploading = new HashSet<long>();

        /// <summary>
        /// Copies waiting voice to-dos to Notion (text without the zone prefix, Zone = the anchor name, Priority).
        /// On success the voice original is hidden in the game and, with removeVoiceCopy, deleted from the RayNeo
        /// To-do app. Offline: the to-do stays waiting and the next successful sync retries it.
        /// </summary>
        private void UploadPendingVoiceTodos()
        {
            var session = GameSession.Instance;
            if (session == null || notion == null || !notion.Configured || !notion.Config.voiceToNotion) return;
            var pending = session.Data.notionPendingUploads;
            if (pending == null || pending.Count == 0) return;

            foreach (long ts in pending.ToArray())
            {
                if (uploading.Contains(ts)) continue;
                var t = unfinished.Find(u => u.timestamp == ts);
                if (t == null) { pending.Remove(ts); continue; } // finished or deleted before it could be copied

                var zone = ZoneTag.Parse(t.text, Names, out string body);
                string zoneName = zone == TodoZone.General ? null : ZoneDisplayName(zone);
                var priority = SavedPriority(ts);
                uploading.Add(ts);
                notion.CreateTask(body, zoneName, priority, ok =>
                {
                    uploading.Remove(ts);
                    if (!ok) { Debug.LogWarning($"{LogTag} could not copy to Notion yet: {body}"); return; }
                    pending.Remove(ts);
                    session.Data.notionUploadedVoice ??= new List<long>();
                    session.Data.notionUploadedVoice.Add(ts);
                    session.Data.todoPriorities?.RemoveAll(p => p.key == ts); // priority now lives in Notion
                    if (notion.Config.removeVoiceCopy && !SystemTodoClient.Delete(ts))
                        Debug.LogWarning($"{LogTag} voice copy not deleted (stays hidden in the game): {body}");
                    session.Save();
                    Debug.Log($"{LogTag} copied to Notion: {body}");
                    Refresh();
                });
            }
            session.Save();
        }

        // ------------------------------------------------------------------ finish

        /// <summary>Marks the todo finished (system app or Notion) and pays the To-do reward once, scaled by priority.</summary>
        public double Finish(ZoneTodo todo)
        {
            if (todo.source == TodoSource.Notion)
            {
                if (notion == null || todo.notion == null) return -1;
                notion.SetDone(todo.notion); // optimistic: removed from the list at once, PATCH in the background
            }
            else if (!SystemTodoClient.SetFinished(todo.timestamp))
            {
                Debug.LogWarning($"{LogTag} todoSetFinished failed for {todo.timestamp}");
                return -1;
            }

            double paid = 0;
            var session = GameSession.Instance;
            if (session != null)
            {
                var rewarded = session.Data.rewardedTodoTimestamps;
                if (!rewarded.Contains(todo.timestamp))
                {
                    rewarded.Add(todo.timestamp);
                    paid = session.Core.RewardTodo(TakeMultiplier(todo.priority, session));
                    session.Data.todoPriorities?.RemoveAll(p => p.key == todo.timestamp);
                    session.Save();
                }
            }

            Debug.Log($"{LogTag} finished [{todo.zone}] {todo.displayText} ({todo.priority}, {todo.source}), +{paid}");
            Refresh();
            OnTodoFinished?.Invoke(todo, paid);
            return paid;
        }
    }
}
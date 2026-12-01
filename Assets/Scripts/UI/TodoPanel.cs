using System.Collections.Generic;
using RayneoIdle.GameInput;
using RayneoIdle.Todo;
using UnityEngine;

namespace RayneoIdle.UI
{
    /// <summary>
    /// W7 To-do panel: the to-dos of the current zone (ZoneTodoService.Visible: voice + Notion, High first),
    /// under a few action rows:
    ///   "+ New to-do (voice)"  tap = system voice create (startTodo)
    ///   "Notion"               tap = sync now (only when notion.json is set up); shows the sync status
    /// On a to-do: tap = finish (+To-do reward x priority, toast by HUD); swipe sideways = priority
    /// (Next = higher, Prev = lower; written to Notion for Notion tasks). Swipe up / down moves the focus,
    /// the list scrolls by <see cref="VisibleRows"/>.
    /// </summary>
    public class TodoPanel : PanelBase
    {
        private const int VisibleRows = 6;

        public override string Name => "Todo";
        public override string Hint
        {
            get
            {
                if (todos == null || focus < ActionRows || focus - ActionRows >= todos.Visible.Count) return "Tap: select   Swipe up/down: move   Double tap: back";
                return $"Tap: done   Swipe sideways: priority ({TodoPriorities.Label(FocusedTodo.priority)})   Double tap: back";
            }
        }

        private ZoneTodoService todos;
        private UnityEngine.UI.Text title, emptyText;
        private readonly List<Row> rows = new List<Row>();
        private int focus;   // 0.. ActionRows-1 = action rows, then the to-dos
        private int scroll;  // first item index shown

        private bool NotionOn => todos != null && todos.Notion != null && todos.Notion.Configured;
        private int ActionRows => NotionOn ? 2 : 1;
        private int ItemCount => ActionRows + (todos != null ? todos.Visible.Count : 0);
        private ZoneTodo FocusedTodo => todos.Visible[focus - ActionRows];

        protected override void Build()
        {
            todos = Object.FindObjectOfType<ZoneTodoService>();
            title = Title("To-do");
            for (int i = 0; i < VisibleRows; i++) rows.Add(CreateRow(i));
            emptyText = UiFactory.CreateText(root, "Empty", UiFactory.AuxFont, Palette.Secondary, TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(Pad + 32, -Pad - 48 - RowHeight * 2.5f), new Vector2(400, RowHeight));
            if (todos != null)
            {
                todos.OnListChanged += () => { if (IsOpen) Refresh(); };
                todos.OnZoneChanged += _ => { if (IsOpen) Refresh(); };
                todos.OnVoiceCreateFailed += () => hud.Toast("No new to-do");
                todos.OnTodoCreated += t => hud.Toast("To-do added");
            }
        }

        public override void Open()
        {
            focus = 0;
            scroll = 0;
            todos?.RefreshAll(); // system list now, Notion in the background
            base.Open();
        }

        public override void Tick()
        {
            // The Notion row shows a live status ("syncing...", "synced 2 min ago").
            if (NotionOn && Time.frameCount % 30 == 0) Refresh();
        }

        public override void Refresh()
        {
            if (todos == null)
            {
                title.text = "To-do";
                emptyText.text = "To-do service missing";
                foreach (var r in rows) r.Hide();
                return;
            }

            string zone = todos.CurrentZone == TodoZone.General ? "" : $"  {todos.ZoneDisplayName(todos.CurrentZone)}";
            title.text = $"To-do{zone}   High bonus {todos.HighBonusLeftToday}/{session.Config.todoHighBonusPerDay}";
            focus = Mathf.Clamp(focus, 0, ItemCount - 1);
            if (focus < scroll) scroll = focus;
            if (focus >= scroll + VisibleRows) scroll = focus - VisibleRows + 1;

            for (int i = 0; i < VisibleRows; i++)
            {
                int item = scroll + i;
                if (item >= ItemCount) { rows[i].Hide(); continue; }
                bool f = focus == item;
                if (item == 0) rows[i].Set(todos.WaitingForVoice ? "+ Listening..." : "+ New to-do (voice)", f, Palette.Secondary);
                else if (item == 1 && NotionOn) rows[i].Set($"Notion: {todos.Notion.StatusText}  (tap: sync)", f, Palette.Secondary);
                else
                {
                    var t = todos.Visible[item - ActionRows];
                    string zoneTag = t.zone == TodoZone.General || t.zone == todos.CurrentZone ? "" : $"  ({t.zone})";
                    string src = t.source == TodoSource.Notion ? "  [N]" : "";
                    // Priority = text color (amber High, cyan Normal, gray Low); it stays when focused, the
                    // focus is shown by the row marker.
                    Color c = TodoPriorities.ColorOf(t.priority);
                    rows[i].Set(TodoPriorities.Marker(t.priority) + Shorten(t.displayText, 28) + zoneTag + src, f, c);
                    rows[i].text.color = c;
                }
            }
            emptyText.text = ItemCount == ActionRows ? (NotionOn ? "No to-dos here (add by voice or in Notion)" : "No to-dos here") : "";
        }

        protected override void OnAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.Up:
                    focus = Mathf.Max(0, focus - 1);
                    Refresh();
                    break;
                case GameAction.Down:
                    focus = Mathf.Min(ItemCount - 1, focus + 1);
                    Refresh();
                    break;
                case GameAction.Prev:
                case GameAction.Next:
                    // On a to-do: change its priority. On the action rows: move like up / down.
                    if (todos != null && focus >= ActionRows) ChangePriority(action == GameAction.Next);
                    else focus = Mathf.Clamp(focus + (action == GameAction.Next ? 1 : -1), 0, ItemCount - 1);
                    Refresh();
                    break;
                case GameAction.Confirm:
                    Confirm();
                    break;
            }
        }

        private void ChangePriority(bool raise)
        {
            var t = FocusedTodo;
            var p = raise ? TodoPriorities.Raise(t.priority) : TodoPriorities.Lower(t.priority);
            if (p == t.priority) return;
            long key = t.timestamp;
            todos.SetPriority(t, p);
            hud.Toast($"Priority: {TodoPriorities.Label(p)}");
            // The list re-sorts by priority: keep the focus on the same to-do.
            int idx = -1;
            for (int i = 0; i < todos.Visible.Count; i++) if (todos.Visible[i].timestamp == key) { idx = i; break; }
            if (idx >= 0) focus = ActionRows + idx;
        }

        private void Confirm()
        {
            if (todos == null) return;
            if (focus == 0)
            {
                if (!todos.StartVoiceCreate()) hud.Toast("Voice not available");
                Refresh();
                return;
            }
            if (focus == 1 && NotionOn)
            {
                todos.Notion.RequestSync();
                Refresh();
                return;
            }
            var todo = FocusedTodo;
            if (todos.Finish(todo) < 0) hud.Toast("Could not finish");
            // Finish refreshes the list; keep focus on the same position.
            Refresh();
        }

        private static string Shorten(string s, int max) => s.Length <= max ? s : s.Substring(0, max - 1) + "…";
    }
}
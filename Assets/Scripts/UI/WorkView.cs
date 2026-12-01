using RayneoIdle.GameInput;
using RayneoIdle.Todo;
using UnityEngine;

namespace RayneoIdle.UI
{
    /// <summary>
    /// Work mode of the main HUD (no separate screen). While on:
    ///   - the bottom toolbar slides down out of view (like an auto-hiding desktop taskbar) and the coin block,
    ///     demo badge, map arrow and chest bar hide;
    ///   - the to-do list on the left moves up to the top-left corner and shows up to 5 to-dos (High first),
    ///     the focused one in green with "&gt;". The center of the view stays empty.
    ///   MainHud does the layout (UpdateWorkLayout / UpdateZoneTodos); this class holds the state and the input.
    ///
    /// Triggers:
    ///   On : swipe DOWN on the main HUD, the optional hardware key (MainHud.workToggleKey), or a Pomodoro focus
    ///        start (IdleConfig.workViewDuringFocus).
    ///   Off: swipe UP, double tap (Back), the same hardware key, or the break after a focus that turned it on.
    ///   While on: swipe sideways = move between the to-dos, tap = finish the focused one (+coins, toast).
    ///   It lets all input through while the map is in view or a panel (e.g. a chest reward) is open.
    /// </summary>
    public class WorkView : IGameInputHandler
    {
        /// <summary>Todos = to-do list top left (focus mode). TimerOnly = only the Pomodoro countdown at the top.</summary>
        public enum Style { Todos, TimerOnly }

        private readonly MainHud hud;
        private readonly ZoneTodoService todos;

        public Style CurrentStyle { get; private set; }
        /// <summary>Opened from the Pomodoro panel: leaving goes back to that panel.</summary>
        public bool ReturnToPomodoro { get; private set; }

        public bool IsOpen { get; private set; }
        /// <summary>Turned on by a Pomodoro focus (its break turns it off again).</summary>
        public bool OpenedByFocus { get; private set; }
        /// <summary>Map in view or a panel shown: input passes through.</summary>
        public bool Passive { get; set; }
        /// <summary>Index of the focused to-do in ZoneTodoService.Visible.</summary>
        public int Focus { get; private set; }

        public WorkView(MainHud hud, ZoneTodoService todos)
        {
            this.hud = hud;
            this.todos = todos;
        }

        public void Open(bool byFocus, Style style = Style.Todos, bool returnToPomodoro = false)
        {
            OpenedByFocus = byFocus;
            if (IsOpen) return;
            IsOpen = true;
            CurrentStyle = style;
            ReturnToPomodoro = returnToPomodoro;
            Focus = 0;
            todos?.RefreshAll();
            InputAdapter.Instance?.Push(this);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            OpenedByFocus = false;
            ReturnToPomodoro = false;
            InputAdapter.Instance?.Pop(this);
        }

        public void ClampFocus()
        {
            int count = todos != null ? todos.Visible.Count : 0;
            Focus = Mathf.Clamp(Focus, 0, Mathf.Max(0, count - 1));
        }

        public bool HandleAction(GameAction action)
        {
            if (!IsOpen || Passive) return false;
            if (CurrentStyle == Style.TimerOnly) return HandleTimerAction(action);
            int count = todos != null ? todos.Visible.Count : 0;
            switch (action)
            {
                case GameAction.Up:
                case GameAction.Back:
                    hud.ExitWorkView();
                    return true;
                case GameAction.Prev: Focus = Mathf.Max(0, Focus - 1); return true;
                case GameAction.Next: Focus = Mathf.Min(Mathf.Max(0, count - 1), Focus + 1); return true;
                case GameAction.Confirm:
                    if (count == 0) { hud.Toast("Add to-dos in To-do or Notion"); return true; }
                    ClampFocus();
                    if (todos.Finish(todos.Visible[Focus]) < 0) hud.Toast("Could not finish");
                    return true;
            }
            return true; // Down etc.: already in work mode; nothing reaches the hidden toolbar
        }

        // Timer-only view: swipe up / double tap = back (to the Pomodoro panel), tap = start / pause / resume.
        private bool HandleTimerAction(GameAction action)
        {
            var p = Game.GameSession.Instance?.Pomodoro;
            switch (action)
            {
                case GameAction.Up:
                case GameAction.Back:
                    hud.ExitWorkView();
                    return true;
                case GameAction.Confirm:
                    if (p == null) return true;
                    if (p.IsIdle) { p.StartFocus(); hud.Toast("Focus started"); }
                    else if (p.IsPaused) { p.Resume(); hud.Toast("Back to it"); }
                    else if (!p.IsBreak) { p.Pause(); hud.Toast("Paused"); }
                    return true;
            }
            return true;
        }
    }
}
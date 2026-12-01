using System;
using System.Collections.Generic;
using RayneoIdle.Game;
using RayneoIdle.GameInput;
using RayneoIdle.Idle;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.UI
{
    /// <summary>
    /// W8 HUD, head-locked, 640x480 canvas zones (RayNeo spec):
    ///   top-left  = coins + coins/h        top-center = toasts (auto-hide)       top-right = demo badge
    ///   right edge = "look right" arrow to the map (shown while the map is out of view and a chest waits)
    ///   bottom    = toolbar of square pixel icons; swipe = focus, tap = open, label above the focused icon.
    /// Bottom toolbar is the base input handler; the map / panels push themselves above it.
    ///
    /// Toast triggers: launch settle (D4: 10 decimals), chest found, To-do reward, upgrade, demo on/off.
    /// </summary>
    public class MainHud : MonoBehaviour, IGameInputHandler
    {
        private const string LogTag = "[HUD]";

        [SerializeField] private float hudDistanceM = 2f;
        [Tooltip("Seconds a toast stays (spec: 2-3 s).")]
        [SerializeField] private float toastSeconds = 2.5f;
        [Tooltip("Seconds the arrow blinks on / off.")]
        [SerializeField] private float arrowBlinkSeconds = 0.6f;

        // ---- Toolbar layout (canvas px) ----
        private const float IconPxPerTexel = 4f;   // 12x12 icon -> 48 px
        private const float SlotPx = 56f;          // icon + 4 px padding each side
        private const float SlotGapPx = 12f;

        public enum ToolId { Anchors, Todo, Collection, Profile, Pomodoro, Settings }

        private class Tool
        {
            public ToolId id;
            public string label;
            public string[] icon;
            public RawImage frame;
            public RawImage image;
        }

        /// <summary>Fired when a toolbar item is confirmed and no built-in action handled it (panels hook in here).</summary>
        public event Action<ToolId> OnToolOpened;

        public ToolId FocusedTool => tools[focus].id;

        private GameSession session;
        private DemoMode demo;
        private TreasureMapView map;
        private RectTransform canvasRt, mainRt, toolbarRt;
        private Text coinsText, rateText, toastText, badgeText, labelText, arrowLabel;
        private RawImage arrow;
        private Texture2D frameFocusTex;
        /// <summary>Unfocused icons are multiplied by this (sand -> about ink brightness), focused = white (full).</summary>
        private static readonly Color DimIcon = new Color(0.78f, 0.78f, 0.78f, 1f);
        private readonly List<Tool> tools = new List<Tool>();
        private int focus;
        private float toastHideAt;
        private readonly Queue<string> toastQueue = new Queue<string>();

        private void Start()
        {
            session = GameSession.Instance;
            var head = UiFactory.FindHead();
            if (session == null || head == null)
            {
                Debug.LogError($"{LogTag} needs a GameSession and a head camera");
                enabled = false;
                return;
            }
            UiFactory.ApplyBlackClear(head.GetComponent<Camera>());
            demo = FindObjectOfType<DemoMode>();
            map = FindObjectOfType<TreasureMapView>();
            todoService = FindObjectOfType<Todo.ZoneTodoService>();

            Build(head);
            Subscribe();

            var input = InputAdapter.Instance;
            if (input != null) input.Push(this); // base handler: map / panels push above it

            // The launch settle is shown by the Start screen (offline earnings window), not as a toast.
        }

        private void OnDestroy()
        {
            if (InputAdapter.Instance != null) InputAdapter.Instance.Pop(this);
        }

        // ================================================================ build

        private void Build(Transform head)
        {
            canvasRt = UiFactory.CreateCanvas("HUD Canvas", head, new Vector2(UiFactory.CanvasWidthPx, UiFactory.CanvasHeightPx),
                hudDistanceM, head.GetComponent<Camera>());
            canvasRt.localPosition = new Vector3(0, 0, hudDistanceM);
            canvasRt.localRotation = Quaternion.identity;
            float m = UiFactory.MarginPx;

            // Everything except the toast lives in mainRt, hidden while the map is in view (the HUD is
            // head-locked and would otherwise draw over the map).
            mainRt = UiFactory.CreateRect(canvasRt, "Main", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(UiFactory.CanvasWidthPx, UiFactory.CanvasHeightPx));
            // Toolbar + map arrow: hidden while a panel is open (the panel uses the center and bottom zones).
            toolbarRt = UiFactory.CreateRect(mainRt, "Toolbar", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(UiFactory.CanvasWidthPx, UiFactory.CanvasHeightPx));

            // top-left: coins
            coinIcon = UiFactory.CreatePixelImage(mainRt, "Coin icon", PixelCanvas.FromSprite(PixelSprites.Coin), 3f,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(m, -m - 2));
            coinsText = UiFactory.CreateText(mainRt, "Coins", 24, Palette.Accent, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(m + 32, -m), new Vector2(320, 30));
            rateText = UiFactory.CreateText(mainRt, "Rate", UiFactory.AuxFont, Palette.Secondary, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(m + 32, -m - 30), new Vector2(200, 24));

            // top-center: toast (between the coin block and the badge)
            toastText = UiFactory.CreateText(canvasRt, "Toast", UiFactory.BodyFont, Palette.Accent, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -m), new Vector2(360, 60));

            // top-right: demo badge
            badgeText = UiFactory.CreateText(mainRt, "Demo badge", UiFactory.AuxFont, Palette.Main, TextAnchor.UpperRight,
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-m, -m), new Vector2(120, 24));
            // top-right, under the badge: running Pomodoro = clock icon + countdown (same pattern as the coin block:
            // pixel icon + number). Visible with the panel closed; hidden while the Pomodoro panel shows it.
            pomodoroText = UiFactory.CreateText(mainRt, "Pomodoro time", 24, Palette.Accent, TextAnchor.UpperRight,
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-m, -m - 28), new Vector2(84, 30));
            pomodoroIcon = UiFactory.CreatePixelImage(mainRt, "Pomodoro icon", PixelCanvas.FromSprite(PixelSprites.IconPomodoro), 2f,
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-m - 88, -m - 30));
            // Timer-only view (from the Pomodoro panel, swipe down): big countdown + phase line at the top center.
            timerBigText = UiFactory.CreateText(mainRt, "Timer big", 40, Palette.Accent, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -m), new Vector2(240, 50));
            timerPhaseText = UiFactory.CreateText(mainRt, "Timer phase", UiFactory.AuxFont, Palette.Secondary, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -m - 50), new Vector2(360, 24));
            timerBigText.enabled = timerPhaseText.enabled = false;

            // right edge: arrow to the map
            arrow = UiFactory.CreatePixelImage(toolbarRt, "Map arrow", PixelCanvas.FromSprite(PixelSprites.ArrowRight), 4f,
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-m, 0));
            arrowLabel = UiFactory.CreateText(toolbarRt, "Map arrow label", UiFactory.AuxFont, Palette.Accent, TextAnchor.MiddleRight,
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-m - 30, 0), new Vector2(120, 24));

            // bottom: toolbar. Unfocused icons: no frame, dimmed. Focused: full brightness + 4 px accent frame.
            var framePc = new PixelCanvas((int)(SlotPx / IconPxPerTexel), (int)(SlotPx / IconPxPerTexel));
            framePc.Clear();
            framePc.RectOutline(0, 0, framePc.Width, framePc.Height, Palette.Accent);
            frameFocusTex = framePc.ToTexture();

            // Dock = toolbar slots + label. Its own rect so work mode can slide it down (zone list and arrow stay).
            dockRt = UiFactory.CreateRect(toolbarRt, "Dock", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(UiFactory.CanvasWidthPx, UiFactory.CanvasHeightPx));
            dockGroup = dockRt.gameObject.AddComponent<CanvasGroup>();

            AddTool(ToolId.Anchors, "Anchors", PixelSprites.IconAnchor);
            AddTool(ToolId.Todo, "To-do", PixelSprites.IconTodo);
            AddTool(ToolId.Collection, "Collection", PixelSprites.IconChest);
            AddTool(ToolId.Profile, "Profile", PixelSprites.IconProfile);
            AddTool(ToolId.Pomodoro, "Pomodoro", PixelSprites.IconPomodoro);
            AddTool(ToolId.Settings, "Settings", PixelSprites.IconSettings);

            float total = tools.Count * SlotPx + (tools.Count - 1) * SlotGapPx;
            for (int i = 0; i < tools.Count; i++)
            {
                float x = -total / 2 + i * (SlotPx + SlotGapPx);
                tools[i].frame = UiFactory.CreatePixelImage(dockRt, $"Slot {tools[i].id}", frameFocusTex, IconPxPerTexel,
                    new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(x, m));
                tools[i].image = UiFactory.CreatePixelImage(dockRt, $"Icon {tools[i].id}", PixelCanvas.FromSprite(tools[i].icon), IconPxPerTexel,
                    new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(x + 4, m + 4));
            }
            // Bottom left, beside the toolbar: cue for focus mode (double chevron + "Focus"). In the dock, so it
            // slides away with it. Dim normally; green while a Pomodoro focus runs (the moment it is most useful).
            float dockHalf = (tools.Count * SlotPx + (tools.Count - 1) * SlotGapPx) / 2f;
            focusCueIcon = UiFactory.CreatePixelImage(dockRt, "Focus cue icon", PixelCanvas.FromSprite(ChevronDown), 3f,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-dockHalf - 52, m + 30));
            focusCueText = UiFactory.CreateText(dockRt, "Focus cue", UiFactory.AuxFont, Palette.Secondary, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-dockHalf - 52, m + 4), new Vector2(90, 24));
            focusCueText.text = "Focus";

            labelText = UiFactory.CreateText(dockRt, "Tool label", UiFactory.AuxFont, Palette.Main, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, m + SlotPx + 6), new Vector2(240, 24));
            // upper left, under the coins: current zone + its first todos (demo step 4: "shown at upper left").
            // In toolbarRt, so it hides while a panel uses the center zone.
            zoneHeader = UiFactory.CreateText(toolbarRt, "Zone", UiFactory.AuxFont, Palette.Accent, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(m, -m - 62), new Vector2(300, 24));
            zoneTodos = UiFactory.CreateText(toolbarRt, "Zone todos", UiFactory.AuxFont, Palette.Main, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(m, -m - 86), new Vector2(300, 80));
            zoneTodos.lineSpacing = 1.1f;

            // bottom center: chest search status + bar (moved here from the map, first device test).
            // On canvasRt so it stays while the map is in view; it then drops to the bottom row under the map.
            progressRt = UiFactory.CreateRect(canvasRt, "Progress", new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, ProgressAboveToolbarY), new Vector2(420, 20));
            progressText = UiFactory.CreateText(progressRt, "Progress text", UiFactory.AuxFont, Palette.Main, TextAnchor.MiddleRight,
                new Vector2(0.5f, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(210, 24));
            var barPc = new PixelCanvas((int)(BarWidthPx / 4), (int)(BarHeightPx / 4));
            barPc.Clear();
            barPc.RectOutline(0, 0, barPc.Width, barPc.Height, Palette.Secondary);
            UiFactory.CreatePixelImage(progressRt, "Bar frame", barPc.ToTexture(), 4f,
                new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0));
            var fillPc = new PixelCanvas(1, 1);
            fillPc.Set(0, 0, Palette.Main);
            barFill = UiFactory.CreatePixelImage(progressRt, "Bar fill", fillPc.ToTexture(), 1f,
                new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0));
            barFill.rectTransform.sizeDelta = new Vector2(0, BarHeightPx - 8);

            // Work mode: state + input (layout below in UpdateWorkLayout / UpdateZoneTodos).
            workView = new WorkView(this, todoService);

            SetFocus(0);
        }

        // ---- progress row layout (canvas px from the bottom) ----
        /// <summary>Above the tool label (label sits at 86..110).</summary>
        public const float ProgressAboveToolbarY = 118f;
        /// <summary>While the map is in view (canvas px from the bottom).</summary>
        public const float ProgressMapViewY = 368f; // map in view: the map fills the lower part, so the row goes ABOVE it (under the toasts)
        private const float BarWidthPx = 160f, BarHeightPx = 16f;

        private Text zoneHeader, zoneTodos, progressText;
        private RectTransform progressRt;
        private RawImage barFill;
        private Todo.ZoneTodoService todoService;

        private void UpdateZoneTodos()
        {
            if (todoService == null) { zoneHeader.text = ""; zoneTodos.text = ""; return; }
            var zone = todoService.CurrentZone;
            var list = todoService.Visible;
            float m = UiFactory.MarginPx;
            if (TimerOnly) { zoneHeader.text = ""; zoneTodos.text = ""; return; }
            if (WorkMode)
            {
                // Work mode: the list takes the top-left corner (coins are hidden), up to 5 rows, focus marked.
                zoneHeader.rectTransform.anchoredPosition = new Vector2(m, -m);
                zoneTodos.rectTransform.anchoredPosition = new Vector2(m, -m - 26);
                zoneTodos.rectTransform.sizeDelta = new Vector2(360, 140);
                zoneHeader.text = zone == Todo.TodoZone.General ? "To-do" : todoService.ZoneDisplayName(zone);
                workView.ClampFocus();
                int first = Mathf.Clamp(workView.Focus - 2, 0, Mathf.Max(0, list.Count - 5));
                var wb = new System.Text.StringBuilder();
                for (int i = first; i < list.Count && i < first + 5; i++)
                {
                    string s = list[i].displayText;
                    string line = Todo.TodoPriorities.Marker(list[i].priority) + (s.Length > 28 ? s.Substring(0, 27) + "…" : s);
                    // Priority = color (amber High, cyan Normal, gray Low); focus = "> " in front.
                    string hex = Todo.TodoPriorities.HexOf(list[i].priority);
                    wb.AppendLine($"<color={hex}>{(i == workView.Focus ? "> " : "- ")}{line}</color>");
                }
                if (list.Count == 0) wb.Append("<color=#7FA8B8>No to-dos here</color>");
                else if (list.Count > first + 5) wb.Append($"<color=#7FA8B8>+{list.Count - first - 5} more</color>");
                zoneTodos.text = wb.ToString().TrimEnd();
                return;
            }
            zoneHeader.rectTransform.anchoredPosition = new Vector2(m, -m - 62);
            zoneTodos.rectTransform.anchoredPosition = new Vector2(m, -m - 86);
            zoneTodos.rectTransform.sizeDelta = new Vector2(300, 80);
            zoneHeader.text = zone == Todo.TodoZone.General ? (list.Count > 0 ? "To-do" : "") : todoService.ZoneDisplayName(zone);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < list.Count && i < 3; i++)
            {
                string s = list[i].displayText;
                string hex = Todo.TodoPriorities.HexOf(list[i].priority);
                sb.AppendLine($"<color={hex}>- {Todo.TodoPriorities.Marker(list[i].priority)}{(s.Length > 24 ? s.Substring(0, 23) + "…" : s)}</color>");
            }
            if (list.Count > 3) sb.Append($"+{list.Count - 3} more");
            zoneTodos.text = sb.ToString().TrimEnd();
        }

        private void UpdateProgress(bool mapVisible)
        {
            // Map in view: the map shows its own progress row above it, so the HUD row hides (device test 4).
            bool show = map != null && map.ShowProgress && !panelOpen && !CardOpen && !mapVisible && !WorkMode;
            progressRt.gameObject.SetActive(show);
            if (!show) return;
            progressRt.anchoredPosition = new Vector2(0, mapVisible ? ProgressMapViewY : ProgressAboveToolbarY);
            progressText.text = map.StatusText;
            float inner = BarWidthPx - 8;
            barFill.rectTransform.sizeDelta = new Vector2(Mathf.Round(map.Progress01 * inner / 4f) * 4f, BarHeightPx - 8);
        }

        private Text pomodoroText;
        private RawImage pomodoroIcon;

        /// <summary>The Pomodoro panel is open (it shows the countdown itself, so the HUD copy hides).</summary>
        public bool PomodoroPanelOpen { get; set; }

        // Colors: focus = Accent (green, like the coins), break = Main, paused = Secondary + dimmed icon.
        private void UpdatePomodoro()
        {
            var p = session.Pomodoro;
            // Timer-only view: the big top-center countdown replaces the small top-right one.
            bool big = TimerOnly && !workView.Passive && p != null;
            timerBigText.enabled = timerPhaseText.enabled = big;
            if (big)
            {
                timerBigText.text = p.IsIdle ? $"{session.Config.pomodoroFocusMinutes:00}:00" : p.RemainingText;
                timerBigText.color = p.IsIdle || p.IsPaused ? (Color)Palette.Secondary : p.IsBreak ? (Color)Palette.Main : Palette.Accent;
                string phase = p.IsIdle ? "Ready   Tap: start" : p.IsPaused ? "Paused   Tap: resume"
                             : p.IsBreak ? "Break" : "Focus   Tap: pause";
                timerPhaseText.text = phase + "   Swipe up: back";
            }
            bool show = p != null && !p.IsIdle && !PomodoroPanelOpen && !CardOpen && !big;
            pomodoroText.enabled = show;
            pomodoroIcon.enabled = show;
            // Focus cue: green while a focus session runs.
            bool focusing = p != null && p.Phase == RayneoIdle.Pomodoro.PomodoroPhase.Focus && !p.IsPaused;
            focusCueText.color = focusing ? (Color)Palette.Accent : Palette.Secondary;
            focusCueIcon.color = focusing ? Color.white : DimIcon;
            if (!show) return;
            pomodoroText.text = p.RemainingText;
            pomodoroText.color = p.IsPaused ? (Color)Palette.Secondary : p.IsBreak ? (Color)Palette.Main : Palette.Accent;
            pomodoroIcon.color = p.IsPaused ? DimIcon : Color.white;
        }

        private void AddTool(ToolId id, string label, string[] icon) => tools.Add(new Tool { id = id, label = label, icon = icon });

        private void Subscribe()
        {
            var core = session.Core;
            core.OnChestFound += _ => Toast("Chest found");
            core.OnCoinRateUpgraded += lvl => Toast($"Coin Rate {lvl}: {core.CoinsPerHour:0}/h");
            core.OnCoinsAdded += (amount, src) => { if (src == CoinSource.Todo) Toast($"+{amount:0} coins"); };
            // (launch settle: StartScreen shows it before Start)
            session.OnStateReplaced += () => gainStart = -1f; // Reset / slot switch: drop the coin count-up
            if (demo != null) demo.OnActiveChanged += on => Toast(on ? "Demo mode on" : "Demo mode off");
            var pomodoro = session.Pomodoro;
            if (pomodoro != null)
            {
                // Short toasts like the rest of the HUD ("Chest found", "+320 coins").
                pomodoro.OnFocusCompleted += (_, coins) => { Toast("Focus done"); Toast($"+{coins:0} coins"); };
                pomodoro.OnPhaseStarted += p =>
                {
                    if (p == RayneoIdle.Pomodoro.PomodoroPhase.ShortBreak) Toast($"Break {session.Config.pomodoroShortBreakMinutes:0} min");
                    else if (p == RayneoIdle.Pomodoro.PomodoroPhase.LongBreak) Toast($"Long break {session.Config.pomodoroLongBreakMinutes:0} min");
                    // Trigger: focus starts -> work view; its break -> back to the normal HUD (only if focus opened it).
                    if (p == RayneoIdle.Pomodoro.PomodoroPhase.Focus && session.Config.workViewDuringFocus) EnterWorkView(true);
                    else if (p != RayneoIdle.Pomodoro.PomodoroPhase.Focus && workView.OpenedByFocus) ExitWorkView();
                };
                pomodoro.OnBreakCompleted += () => Toast("Break over");
            }
        }

        // ================================================================ runtime

        public void Toast(string message)
        {
            if (Time.unscaledTime < toastHideAt) toastQueue.Enqueue(message);
            else ShowToastNow(message);
        }

        private void ShowToastNow(string message)
        {
            toastText.text = message;
            toastHideAt = Time.unscaledTime + toastSeconds;
        }

        private void Update()
        {
            if (session == null) return;
            var core = session.Core;

            coinsText.text = CoinText(core.State.coins); // HUD shows whole coins, rounded down
            rateText.text = $"{core.CoinsPerHour:0}/h";
            badgeText.text = demo != null ? demo.BadgeText : "";

            if (Time.unscaledTime >= toastHideAt)
            {
                if (toastQueue.Count > 0) ShowToastNow(toastQueue.Dequeue());
                else toastText.text = "";
            }

            // Trigger: a chest waits (or the tutorial chest) and the map is not in view -> blink the arrow.
            bool chestWaiting = core.State.chestsWaiting > 0 || session.Island.State.spots.Exists(s => s.hasChest);
            bool mapVisible = map != null && map.InView;
            // Trigger: map in view -> hide everything but the toast (head-locked HUD would cover the map).
            if (mainRt.gameObject.activeSelf == mapVisible) mainRt.gameObject.SetActive(!mapVisible);
            // Arrow only, no text (Yaxin): also forced on by onboarding while it asks the user to look right.
            bool showArrow = map != null && (chestWaiting || ForceMapArrow) && !mapVisible
                             && Mathf.Repeat(Time.unscaledTime, arrowBlinkSeconds * 2) < arrowBlinkSeconds;
            arrow.enabled = showArrow && !WorkMode;
            arrowLabel.text = "";

            labelText.text = tools[focus].label;
            workView.Passive = mapVisible || panelOpen || CardOpen;
            HandleWorkKey();
            UpdateWorkLayout();
            UpdatePomodoro();
            UpdateZoneTodos();
            UpdateProgress(mapVisible);
        }

        /// <summary>Onboarding sets this while it asks the user to turn right to the map.</summary>
        public bool ForceMapArrow { get; set; }

        /// <summary>Onboarding intro / end card is showing: toolbar, zone list and progress row hide.</summary>
        public bool CardOpen { get; set; }

        private void SetFocus(int index)
        {
            focus = Mathf.Clamp(index, 0, tools.Count - 1); // clamped, not wrapped (same as the launcher)
            for (int i = 0; i < tools.Count; i++)
            {
                tools[i].frame.enabled = i == focus;
                tools[i].image.color = i == focus ? Color.white : DimIcon;
            }
        }

        /// <summary>Base input handler: toolbar focus + open.</summary>
        public bool HandleAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.Prev: SetFocus(focus - 1); return true;
                case GameAction.Next: SetFocus(focus + 1); return true;
                case GameAction.Confirm: Activate(tools[focus].id); return true;
                // Trigger: swipe down on the main HUD -> work mode (toolbar slides away, to-dos stay on the left).
                case GameAction.Down: EnterWorkView(); return true;
                default: return false;
            }
        }

        /// <summary>Runs a toolbar item. Panels (To-do, Collection, Settings) are separate modules hooked via OnToolOpened.</summary>
        public void Activate(ToolId id)
        {
            // Pomodoro is a real tool now (PomodoroPanel via PanelHost), no more "Coming soon".
            if (OnToolOpened != null) OnToolOpened.Invoke(id);
            else Toast("Coming soon");
        }

        public void FocusTool(ToolId id) => SetFocus(tools.FindIndex(t => t.id == id));

        /// <summary>Canvas x (from the bottom-center anchor) of a toolbar slot center: onboarding points at it.</summary>
        public float ToolSlotCenterX(ToolId id)
        {
            int i = tools.FindIndex(t => t.id == id);
            float total = tools.Count * SlotPx + (tools.Count - 1) * SlotGapPx;
            return -total / 2 + i * (SlotPx + SlotGapPx) + SlotPx / 2;
        }

        /// <summary>Canvas y just above the tool label: where onboarding draws its pointer.</summary>
        public float ToolPointerY => UiFactory.MarginPx + SlotPx + 32f;

        // ---- coin gain animation (Start screen after the offline earnings window) ----
        // Trigger: ShowCoinGain(before, gain). Phase 1 (CoinGainHoldSeconds): "before + gain". Phase 2
        // (CoinGainCountSeconds): the number counts up to the live balance. Then the normal display.
        public const float CoinGainHoldSeconds = 0.9f, CoinGainCountSeconds = 1.0f;
        private double gainBefore, gainAmount;
        private float gainStart = -1f;

        public void ShowCoinGain(double before, double gain)
        {
            gainBefore = before;
            gainAmount = gain;
            gainStart = Time.unscaledTime;
        }

        private string CoinText(double live)
        {
            if (gainStart < 0) return Math.Floor(live).ToString("N0");
            float t = Time.unscaledTime - gainStart;
            if (t < CoinGainHoldSeconds)
                return $"{Math.Floor(gainBefore):N0} + {(gainAmount < 1 ? gainAmount.ToString("0.00") : Math.Floor(gainAmount).ToString("N0"))}";
            float u = (t - CoinGainHoldSeconds) / CoinGainCountSeconds;
            if (u >= 1f) { gainStart = -1f; return Math.Floor(live).ToString("N0"); }
            float ease = 1f - (1f - u) * (1f - u);
            return Math.Floor(gainBefore + (live - gainBefore) * ease).ToString("N0");
        }

        /// <summary>Canvas that panels build into (head-locked, 640x480).</summary>
        public RectTransform PanelParent => canvasRt;

        /// <summary>Panel open: hide toolbar + map arrow (coins and toasts stay).</summary>
        public void SetPanelMode(bool panelOpen)
        {
            toolbarRt.gameObject.SetActive(!panelOpen && !CardOpen); // tutorial cards also need the space
            this.panelOpen = panelOpen;
        }

        // ================================================================ work view

        private RawImage coinIcon;
        private WorkView workView;
        private RawImage focusCueIcon;
        private Text focusCueText, timerBigText, timerPhaseText;

        /// <summary>Double chevron pointing down: "swipe down" cue.</summary>
        private static readonly string[] ChevronDown =
        {
            "A.....A",
            ".A...A.",
            "..A.A..",
            "...A...",
            "A.....A",
            ".A...A.",
            "..A.A..",
            "...A...",
        };

        /// <summary>Timer-only view is open (Pomodoro panel, swipe down).</summary>
        public bool TimerOnly => WorkMode && workView.CurrentStyle == WorkView.Style.TimerOnly;

        /// <summary>Pomodoro panel -> timer-only view (toolbar slides away, only the countdown at the top).</summary>
        public void EnterTimerView()
        {
            if (workView == null) return;
            if (WorkMode) workView.Close();
            workView.Open(false, WorkView.Style.TimerOnly, returnToPomodoro: true);
        }
        private RectTransform dockRt;
        private CanvasGroup dockGroup;
        private float dockY; // 0 = shown, DockHiddenY = slid down

        [Header("Work mode")]
        [Tooltip("Optional hardware button that toggles work mode (e.g. a button on the glasses, if Android reports " +
                 "it to apps). None = gestures only. Turn on Log Keys to see which KeyCode a button sends.")]
        [SerializeField] private KeyCode workToggleKey = KeyCode.None;
        [Tooltip("Logs every key / button the app receives ([HUD] key ...), to find the KeyCode for Work Toggle Key.")]
        [SerializeField] private bool logKeys = false;
        [Tooltip("Pixels per second the toolbar slides.")]
        [SerializeField] private float dockSlideSpeed = 700f;

        private float DockHiddenY => -(UiFactory.MarginPx + SlotPx + 40f);

        private void HandleWorkKey()
        {
            if (logKeys && Input.anyKeyDown)
                foreach (KeyCode k in System.Enum.GetValues(typeof(KeyCode)))
                    if (Input.GetKeyDown(k)) Debug.Log($"{LogTag} key {k}");
            if (workToggleKey == KeyCode.None || !Input.GetKeyDown(workToggleKey)) return;
            if (WorkMode) ExitWorkView(); else EnterWorkView();
        }

        /// <summary>The work view is open (minimal HUD while working).</summary>
        public bool WorkMode => workView != null && workView.IsOpen;

        /// <summary>Opens the work view. byFocus: opened by a Pomodoro focus start (its break closes it again).</summary>
        public void EnterWorkView(bool byFocus = false)
        {
            if (workView == null || WorkMode) return;
            workView.Open(byFocus);
            Toast("Focus mode: swipe up for the menu");
        }

        /// <summary>Leaves focus mode / timer view; from the timer view it goes back to the Pomodoro panel.</summary>
        public void ExitWorkView()
        {
            if (workView == null || !workView.IsOpen) return;
            bool backToPomodoro = workView.ReturnToPomodoro;
            workView.Close();
            if (backToPomodoro) Activate(ToolId.Pomodoro);
        }

        // Work mode: the dock slides down and fades out, then switches off (world-space canvases do not clip,
        // so a slid-out dock would still be drawn). Coin block, badge and chest bar hide; Pomodoro + toasts stay.
        private void UpdateWorkLayout()
        {
            bool work = WorkMode;
            float target = work ? DockHiddenY : 0f;
            if (!work && !dockRt.gameObject.activeSelf) dockRt.gameObject.SetActive(true);
            dockY = Mathf.MoveTowards(dockY, target, dockSlideSpeed * Time.unscaledDeltaTime);
            dockRt.anchoredPosition = new Vector2(0, dockY);
            dockGroup.alpha = 1f - Mathf.Clamp01(dockY / DockHiddenY);
            if (work && Mathf.Approximately(dockY, target) && dockRt.gameObject.activeSelf) dockRt.gameObject.SetActive(false);

            coinIcon.enabled = !work;
            coinsText.enabled = !work;
            rateText.enabled = !work;
            badgeText.enabled = !work;
            if (work) progressRt.gameObject.SetActive(false);

            // Toasts: top center normally; in work mode at the bottom (the dock's free space), clear of the list.
            var tr = toastText.rectTransform;
            var anchor = work ? new Vector2(0.5f, 0) : new Vector2(0.5f, 1);
            if (tr.anchorMin != anchor)
            {
                tr.anchorMin = tr.anchorMax = tr.pivot = anchor;
                tr.anchoredPosition = new Vector2(0, work ? UiFactory.MarginPx : -UiFactory.MarginPx);
                toastText.alignment = work ? TextAnchor.LowerCenter : TextAnchor.UpperCenter;
            }
        }

        private bool panelOpen;
    }
}
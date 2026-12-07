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
    ///   top-left  = clock HH:mm + coins + coins/h        top-center = toasts (auto-hide)       top-right = demo badge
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
            /// <summary>P3-W4 HUD reveal: hidden icons are not drawn, not focusable, not opened.</summary>
            public bool visible = true;
            /// <summary>Icon blinks until this time (it just joined the toolbar).</summary>
            public float blinkUntil = -1f;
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

            // top-left: clock (P3-W3), then coins on the same row. In mainRt, so it hides with the coins while the
            // map is in view and stays while a panel is open. Positions are set by ApplyClockLayout.
            clockText = UiFactory.CreateText(mainRt, "Clock", 24, Palette.Main, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(m, -m), new Vector2(ClockWidthPx, 30));
            coinIcon = UiFactory.CreatePixelImage(mainRt, "Coin icon", PixelCanvas.FromSprite(PixelSprites.Coin), 3f,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(m, -m - 2));
            coinsText = UiFactory.CreateText(mainRt, "Coins", 24, Palette.Accent, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(m + 32, -m), new Vector2(320, 30));
            rateText = UiFactory.CreateText(mainRt, "Rate", UiFactory.AuxFont, Palette.Secondary, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(m + 32, -m - 30), new Vector2(200, 24));
            ApplyClockLayout();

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
                tools[i].frame = UiFactory.CreatePixelImage(toolbarRt, $"Slot {tools[i].id}", frameFocusTex, IconPxPerTexel,
                    new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(x, m));
                tools[i].image = UiFactory.CreatePixelImage(toolbarRt, $"Icon {tools[i].id}", PixelCanvas.FromSprite(tools[i].icon), IconPxPerTexel,
                    new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(x + 4, m + 4));
            }
            labelText = UiFactory.CreateText(toolbarRt, "Tool label", UiFactory.AuxFont, Palette.Main, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, m + SlotPx + 6), new Vector2(240, 24));
            // Onboarding pointer: a blinking down arrow over the toolbar icon the System asks for (PointedTool).
            toolPointer = UiFactory.CreatePixelImage(toolbarRt, "Tool pointer", PixelCanvas.FromSprite(PixelSprites.ArrowDown), 4f,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero);
            toolPointer.enabled = false;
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

            SetFocus(0);
            // P3-W4 reveal state set before the HUD was built (the onboarding may start first).
            SetCoinsVisible(coinsVisible);
            SetZoneTodosVisible(zoneTodosVisible);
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
            zoneHeader.text = zone == Todo.TodoZone.General ? (list.Count > 0 ? "To-do" : "") : todoService.ZoneDisplayName(zone);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < list.Count && i < 3; i++)
            {
                string s = list[i].displayText;
                sb.AppendLine("- " + (s.Length > 24 ? s.Substring(0, 23) + "…" : s));
            }
            if (list.Count > 3) sb.Append($"+{list.Count - 3} more");
            zoneTodos.text = sb.ToString().TrimEnd();
        }

        private void UpdateProgress(bool mapVisible)
        {
            // Map in view: the map shows its own progress row above it, so the HUD row hides (device test 4).
            // Onboarding tool pointer shown (PointedTool): the row hides, it would sit right on the pointer arrow.
            bool show = map != null && map.ShowProgress && !panelOpen && !CardOpen && !mapVisible && !PointedTool.HasValue;
            progressRt.gameObject.SetActive(show);
            if (!show) return;
            progressRt.anchoredPosition = new Vector2(0, mapVisible ? ProgressMapViewY : ProgressAboveToolbarY);
            progressText.text = map.StatusText;
            float inner = BarWidthPx - 8;
            barFill.rectTransform.sizeDelta = new Vector2(Mathf.Round(map.Progress01 * inner / 4f) * 4f, BarHeightPx - 8);
        }

        // ---- HUD clock (P3-W3, GDD 5 "Clock" + 9.2): HH:mm local time at the upper left, before the coins ----
        // Not tappable (HUD text has no raycast target). Time comes from the game's injectable clock (UTC, the
        // glasses' system time; Demo Mode never changes it), shown in the glasses' local time zone.
        // Trigger: the text is rewritten only when the UTC minute changes (one string per minute, none per frame),
        // or right after the clock is shown again. A time zone change shows at the next minute.
        /// <summary>Clock box width (canvas px): "00:00" at 24 px bold is about 61 px wide.</summary>
        private const float ClockWidthPx = 64f;
        /// <summary>Gap between the clock and the coin icon (canvas px).</summary>
        private const float ClockGapPx = 12f;
        private Text clockText;
        private RawImage coinIcon;
        private long clockMinute = long.MinValue;
        private bool clockVisible = true;

        /// <summary>Clock shown at the upper left (default on; the onboarding may hide it until its to-do step).</summary>
        public bool ClockVisible => clockVisible;

        /// <summary>Text the clock currently shows ("" before the HUD is built or while hidden): for tests.</summary>
        public string ClockShownText => clockText != null && clockText.enabled ? clockText.text : "";

        /// <summary>
        /// Show / hide hook for the onboarding (P3-W4: "the clock and the to-do appear at the upper left").
        /// Hidden = the coin block moves back to the left edge. Safe to call before the HUD is built.
        /// </summary>
        public void SetClockVisible(bool visible)
        {
            if (clockVisible == visible) return;
            clockVisible = visible;
            clockMinute = long.MinValue; // shown again -> refresh at once
            ApplyClockLayout();
            UpdateClock();
        }

        /// <summary>Clock on: clock at the left margin, coin icon / coins / rate shifted right. Off: coins at the margin.</summary>
        private void ApplyClockLayout()
        {
            if (clockText == null) return; // not built yet: Build calls this
            float m = UiFactory.MarginPx;
            float x = clockVisible ? ClockWidthPx + ClockGapPx : 0f;
            clockText.enabled = clockVisible;
            coinIcon.rectTransform.anchoredPosition = new Vector2(m + x, -m - 2);
            coinsText.rectTransform.anchoredPosition = new Vector2(m + 32 + x, -m);
            rateText.rectTransform.anchoredPosition = new Vector2(m + 32 + x, -m - 30);
        }

        private void UpdateClock()
        {
            if (!clockVisible || clockText == null || session == null) return;
            long now = session.Core.Clock.UtcNowMs;
            long minute = now / 60000L;
            if (minute == clockMinute) return; // same minute: nothing to do (no allocation)
            clockMinute = minute;
            clockText.text = ClockText(now);
        }

        /// <summary>UTC ms since the Unix epoch -> "HH:mm" in the device's local time zone (24 h).</summary>
        public static string ClockText(long utcMs) =>
            DateTimeOffset.FromUnixTimeMilliseconds(utcMs).ToLocalTime().ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);

        private Text pomodoroText;
        private RawImage pomodoroIcon;

        /// <summary>The Pomodoro panel is open (it shows the countdown itself, so the HUD copy hides).</summary>
        public bool PomodoroPanelOpen { get; set; }

        // Colors: focus = Accent (green, like the coins), break = Main, paused = Secondary + dimmed icon.
        private void UpdatePomodoro()
        {
            var p = session.Pomodoro;
            bool show = p != null && !p.IsIdle && !PomodoroPanelOpen && !CardOpen;
            pomodoroText.enabled = show;
            pomodoroIcon.enabled = show;
            if (!show) return;
            pomodoroText.text = p.RemainingText;
            pomodoroText.color = p.IsPaused ? (Color)Palette.Secondary : p.IsBreak ? (Color)Palette.Main : Palette.Accent;
            pomodoroIcon.color = p.IsPaused ? DimIcon : Color.white;
        }

        private void AddTool(ToolId id, string label, string[] icon) => tools.Add(new Tool { id = id, label = label, icon = icon });

        // ---- HUD reveal (P3-W4, P3-D2: the HUD starts empty, each part appears when the System teaches it) ----
        // All parts are visible by default (a finished onboarding, tests without it). The onboarding sets them per step.
        private bool coinsVisible = true, zoneTodosVisible = true;
        /// <summary>Seconds a toolbar icon blinks when it joins the toolbar ("blinks once").</summary>
        private const float ToolBlinkSeconds = 1.2f;

        /// <summary>Coin icon, coin count and coins per hour at the upper left ("the coins appear with the first trash").</summary>
        public bool CoinsVisible => coinsVisible;
        public void SetCoinsVisible(bool visible)
        {
            coinsVisible = visible;
            if (coinIcon == null) return; // not built yet: Build applies it
            coinIcon.enabled = visible;
            coinsText.enabled = visible;
            rateText.enabled = visible;
        }

        /// <summary>Current zone name + its to-dos at the upper left (with the clock at the onboarding's to-do step).</summary>
        public bool ZoneTodosVisible => zoneTodosVisible;
        public void SetZoneTodosVisible(bool visible)
        {
            zoneTodosVisible = visible;
            if (zoneHeader == null) return;
            zoneHeader.enabled = visible;
            zoneTodos.enabled = visible;
        }

        public bool IsToolVisible(ToolId id) { var t = tools.Find(x => x.id == id); return t != null && t.visible; }

        /// <summary>Number of toolbar icons shown (tests).</summary>
        public int VisibleToolCount => tools.FindAll(t => t.visible).Count;

        /// <summary>
        /// Show / hide one toolbar icon. A newly shown icon blinks for ToolBlinkSeconds (blink = true). Hidden icons are
        /// skipped by the swipe focus and never opened. If the focused icon is hidden, the focus moves to a shown one.
        /// </summary>
        public void SetToolVisible(ToolId id, bool visible, bool blink = false)
        {
            var t = tools.Find(x => x.id == id);
            if (t == null) return;
            bool appeared = visible && !t.visible;
            t.visible = visible;
            if (appeared && blink) t.blinkUntil = Time.unscaledTime + ToolBlinkSeconds;
            if (tools.Count > 0 && tools[0].frame != null) SetFocus(focus); // a hidden focus moves to the nearest shown icon
        }

        /// <summary>Everything on (end or skip of the onboarding).</summary>
        public void ShowAllParts()
        {
            SetCoinsVisible(true);
            SetZoneTodosVisible(true);
            SetClockVisible(true);
            PointedTool = null;
            MapInfoSuppressed = false;
            foreach (var t in tools) t.visible = true;
            if (tools.Count > 0 && tools[0].frame != null) SetFocus(focus);
        }

        private void Subscribe()
        {
            var core = session.Core;
            core.OnChestFound += _ => Toast("Chest found");
            core.OnUpgraded += (kind, lvl) => Toast(UpgradeSidebar.BoughtToast(core, kind, lvl)); // P3-W2 sidebar upgrades
            core.OnCoinsAdded += (amount, src) => { if (src == CoinSource.Todo) Toast($"+{amount:0} coins"); };
            // (launch settle: StartScreen shows it before Start)
            session.OnStateReplaced += () => gainStart = -1f; // Reset / slot switch: drop the coin count-up
            if (demo != null) demo.OnActiveChanged += on => Toast(on ? "Demo mode on" : "Demo mode off");
            var pomodoro = session.Pomodoro;
            if (pomodoro != null)
            {
                // Short toasts like the rest of the HUD ("Chest found", "+320 coins").
                // coins = 0 when the daily cap (100 paid focus minutes) is used up.
                pomodoro.OnFocusCompleted += (_, coins) =>
                {
                    Toast("Focus done");
                    Toast(coins > 0 ? $"+{coins:N0} coins" : "Daily focus max reached");
                };
                pomodoro.OnPhaseStarted += p =>
                {
                    if (p == RayneoIdle.Pomodoro.PomodoroPhase.ShortBreak || p == RayneoIdle.Pomodoro.PomodoroPhase.LongBreak)
                        Toast($"{(p == RayneoIdle.Pomodoro.PomodoroPhase.LongBreak ? "Long break" : "Break")} {pomodoro.Minutes(p):0} min");
                };
                pomodoro.OnBreakCompleted += () => Toast("Break over");
            }
        }

        // ================================================================ runtime

        /// <summary>True while the System onboarding talks: toasts are dropped, not queued (set by OnboardingController).</summary>
        public bool ToastsMuted
        {
            get => toastsMuted;
            set
            {
                if (value && !toastsMuted) { toastQueue.Clear(); toastHideAt = 0; if (toastText != null) toastText.text = ""; } // drop what was waiting
                toastsMuted = value;
            }
        }
        private bool toastsMuted;

        /// <summary>The toast on screen now ("" = none).</summary>
        public string ToastShownText => toastText != null ? toastText.text : "";

        public void Toast(string message)
        {
            if (ToastsMuted) return;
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
            // Exploration income: auto ON -> the idle rate ("100/h"); manual -> what one search tap pays ("+1 / tap").
            rateText.text = core.AutoExplore ? $"{core.IdleCoinsPerHour:0}/h" : $"+{core.SearchCoins:0.#} / tap";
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
            bool showArrow = map != null && (chestWaiting || ForceMapArrow) && !mapVisible && !SuppressMapArrow
                             && Mathf.Repeat(Time.unscaledTime, arrowBlinkSeconds * 2) < arrowBlinkSeconds;
            arrow.enabled = showArrow;
            arrowLabel.text = "";

            labelText.text = tools[focus].visible ? tools[focus].label : "";
            ApplyToolLook(); // blinking icons that just joined the toolbar (P3-W4)
            UpdateToolPointer();
            UpdateClock();
            UpdatePomodoro();
            UpdateZoneTodos();
            UpdateProgress(mapVisible);
            UpdateMapInfo(mapVisible);
        }

        // ---- Onboarding tool pointer (device test 1, Yaxin 2026-12-06: tools are opened from the toolbar, never auto-opened) ----
        private RawImage toolPointer;
        /// <summary>Seconds of one pointer blink cycle and the part of it the arrow is shown (same as the old W11 pointer).</summary>
        private const float PointerCycleSeconds = 0.9f, PointerOnSeconds = 0.6f;

        /// <summary>
        /// Onboarding hook: the toolbar icon the System asks the player to open (null = none). While set, that icon
        /// blinks and a down arrow blinks above it. Trigger to show: the icon is visible and the toolbar is shown (no
        /// panel open, map not in view: both hide the toolbar).
        /// </summary>
        public ToolId? PointedTool { get; set; }

        private void UpdateToolPointer()
        {
            if (toolPointer == null) return;
            bool on = PointedTool.HasValue && IsToolVisible(PointedTool.Value)
                      && Mathf.Repeat(Time.unscaledTime, PointerCycleSeconds) < PointerOnSeconds;
            toolPointer.enabled = on;
            if (PointedTool.HasValue) toolPointer.rectTransform.anchoredPosition = new Vector2(ToolSlotCenterX(PointedTool.Value), ToolPointerY);
        }

        // ---- Clock, coins and zone ON the map (device test 1, Yaxin 2026-12-06: "左上角的时间，金钱，anchor，可以在地图上也放上") ----
        // The head-locked HUD hides while the map is in view (it would draw over the map), so the same three facts are
        // shown on the map canvas itself: one row above the map paper, over the map's progress row (world-locked with the
        // map, so it never covers the map or the sidebar). Left: clock + coin icon + coins. Right: the current zone name.
        // Each part follows the same reveal flag as the HUD (onboarding P3-D2).
        private RectTransform mapInfoRt;
        private Text mapClockText, mapCoinsText, mapZoneText;
        private RawImage mapCoinIcon;
        /// <summary>Row center above the map image's top edge (map image px; the progress row is at +30).</summary>
        private const float MapInfoAboveMapPx = 74f;
        /// <summary>Font of the row (same as the map's progress row: 26 at the map scale = ~18 px on the glasses).</summary>
        private const int MapInfoFont = 26;

        /// <summary>
        /// Onboarding hook: true while the System talks at the top of the view over the map (MapTop layout), where it
        /// would overlap the row. The row hides meanwhile.
        /// </summary>
        public bool MapInfoSuppressed { get; set; }

        /// <summary>Text the map row shows now ("" = hidden): "clock|coins|zone" for tests.</summary>
        public string MapInfoForTest => mapInfoRt != null && mapInfoRt.gameObject.activeSelf
            ? $"{(mapClockText.enabled ? mapClockText.text : "")}|{(mapCoinsText.enabled ? mapCoinsText.text : "")}|{mapZoneText.text}" : "";

        private void BuildMapInfo()
        {
            var parent = map.MapRect;
            mapInfoRt = UiFactory.CreateRect(parent, "Map info row", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0, MapInfoAboveMapPx), new Vector2(parent.sizeDelta.x, 36));
            mapClockText = UiFactory.CreateText(mapInfoRt, "Map clock", MapInfoFont, Palette.Main, TextAnchor.MiddleLeft,
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(80, 36));
            mapCoinIcon = UiFactory.CreatePixelImage(mapInfoRt, "Map coin icon", PixelCanvas.FromSprite(PixelSprites.Coin), 3f,
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero);
            mapCoinsText = UiFactory.CreateText(mapInfoRt, "Map coins", MapInfoFont, Palette.Accent, TextAnchor.MiddleLeft,
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(240, 36));
            mapZoneText = UiFactory.CreateText(mapInfoRt, "Map zone", MapInfoFont, Palette.Accent, TextAnchor.MiddleRight,
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(220, 36));
            Debug.Log("[HUD] map info row built (clock, coins, zone above the map)");
        }

        /// <summary>
        /// Trigger: the map is in view (TreasureMapView.InView), fully drawn, and the System is not talking at the top
        /// (MapInfoSuppressed) -> the row shows; otherwise it hides (the HUD's own top-left block is shown instead).
        /// </summary>
        private void UpdateMapInfo(bool mapVisible)
        {
            if (map == null || map.MapRect == null) return;
            if (mapInfoRt == null) BuildMapInfo();
            bool show = mapVisible && !MapInfoSuppressed && map.DrawProgress >= 1f
                        && (coinsVisible || clockVisible || zoneTodosVisible);
            if (mapInfoRt.gameObject.activeSelf != show) mapInfoRt.gameObject.SetActive(show);
            if (!show) return;

            // Left block: clock (when revealed), then coin icon + coins, packed from the left edge.
            float x = 0f;
            mapClockText.enabled = clockVisible;
            if (clockVisible)
            {
                mapClockText.text = clockText.text;
                mapClockText.rectTransform.anchoredPosition = new Vector2(x, 0);
                x += 80f + 8f;
            }
            mapCoinIcon.enabled = coinsVisible;
            mapCoinsText.enabled = coinsVisible;
            if (coinsVisible)
            {
                mapCoinIcon.rectTransform.anchoredPosition = new Vector2(x, 0);
                mapCoinsText.rectTransform.anchoredPosition = new Vector2(x + mapCoinIcon.rectTransform.sizeDelta.x + 8f, 0);
                mapCoinsText.text = coinsText.text;
            }
            // Right: the zone the player stands in (General = no zone, nothing shown).
            var zone = todoService != null ? todoService.CurrentZone : Todo.TodoZone.General;
            mapZoneText.text = zoneTodosVisible && zone != Todo.TodoZone.General ? todoService.ZoneDisplayName(zone) : "";
        }

        /// <summary>Onboarding sets this while it asks the user to turn right to the map.</summary>
        public bool ForceMapArrow { get; set; }

        /// <summary>P3-W4: the System frame leads the head turn with its own arrow, so the HUD arrow stays off.</summary>
        public bool SuppressMapArrow { get; set; }

        /// <summary>Onboarding intro / end card is showing: toolbar, zone list and progress row hide.</summary>
        public bool CardOpen { get; set; }

        private void SetFocus(int index)
        {
            focus = Mathf.Clamp(index, 0, tools.Count - 1); // clamped, not wrapped (same as the launcher)
            // P3-W4: a hidden icon cannot hold the focus -> nearest shown icon (right first, then left).
            if (!tools[focus].visible)
            {
                int right = NextVisible(focus, +1), left = NextVisible(focus, -1);
                if (right >= 0) focus = right; else if (left >= 0) focus = left;
            }
            ApplyToolLook();
        }

        /// <summary>Next shown icon from `from` in direction `step` (not wrapped), or -1.</summary>
        private int NextVisible(int from, int step)
        {
            for (int i = from + step; i >= 0 && i < tools.Count; i += step) if (tools[i].visible) return i;
            return -1;
        }

        private void ApplyToolLook()
        {
            bool blinkOff = Mathf.Repeat(Time.unscaledTime, 0.4f) >= 0.2f;
            for (int i = 0; i < tools.Count; i++)
            {
                var t = tools[i];
                // Blinks after joining the toolbar, and for as long as the onboarding points at it (PointedTool).
                bool blinking = t.blinkUntil > Time.unscaledTime || PointedTool == t.id;
                t.frame.enabled = t.visible && i == focus;
                t.image.enabled = t.visible && !(blinking && blinkOff);
                t.image.color = i == focus ? Color.white : DimIcon;
            }
        }

        /// <summary>Base input handler: toolbar focus + open.</summary>
        public bool HandleAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.Prev: { int n = NextVisible(focus, -1); if (n >= 0) SetFocus(n); return true; }
                case GameAction.Next: { int n = NextVisible(focus, +1); if (n >= 0) SetFocus(n); return true; }
                case GameAction.Confirm:
                    if (tools[focus].visible) Activate(tools[focus].id); // nothing shown yet (onboarding): nothing opens
                    return true;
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

        /// <summary>Toolbar label of a tool ("Collection", "Anchors" ...): onboarding hints.</summary>
        public string ToolLabel(ToolId id) { var t = tools.Find(x => x.id == id); return t != null ? t.label : id.ToString(); }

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

        private bool panelOpen;
    }
}
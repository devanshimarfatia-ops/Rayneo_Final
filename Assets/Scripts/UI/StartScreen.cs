using System;
using RayneoIdle.Game;
using RayneoIdle.GameInput;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.UI
{
    /// <summary>
    /// Launch flow (device test 3, Yaxin): every app launch shows this modal before the game HUD.
    ///   1. Offline earnings window (only when a save existed = a real exit, D4): time away, coins earned
    ///      (5 decimals; D4 said 10, shortened 2026-11-07), chests found. Tap -> 2.
    ///   2. Start screen: only the Start button + the coin counter. Coming from 1, the counter shows
    ///      "before + gain" and then counts up to the live balance (MainHud.ShowCoinGain). Tap -> game.
    /// Fresh install / after Reset: straight to 2 with 0 coins. Pauses (D4) never show this.
    /// Onboarding waits for <see cref="OnStarted"/>. The map is hidden while this is open; double tap does nothing.
    /// </summary>
    public class StartScreen : PanelBase
    {
        public override string Name => "Start";
        public override string Hint => showingSettle ? "Tap to continue" : "Tap: start";

        /// <summary>Start was pressed: the game (and onboarding) may begin.</summary>
        public event Action OnStarted;
        /// <summary>True once Start was pressed in this app session.</summary>
        public bool Started { get; private set; }

        private bool showingSettle;
        private RectTransform settleRt, startRt;
        private Text settleTitle, settleCoins, settleInfo;
        private TreasureMapView map;

        protected override void Build()
        {
            map = UnityEngine.Object.FindObjectOfType<TreasureMapView>();

            // ---- offline earnings ----
            settleRt = UiFactory.CreateRect(root, "Settle", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, PanelSize);
            settleTitle = UiFactory.CreateText(settleRt, "Title", 28, Palette.Main, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -36), new Vector2(PanelSize.x - 2 * Pad, 40));
            settleTitle.text = "While you were away";
            UiFactory.CreatePixelImage(settleRt, "Coin", PixelCanvas.FromSprite(PixelSprites.Coin), 5f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 46));
            settleCoins = UiFactory.CreateText(settleRt, "Coins", 30, Palette.Accent, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -12), new Vector2(PanelSize.x - 2 * Pad, 44));
            settleInfo = UiFactory.CreateText(settleRt, "Info", UiFactory.AuxFont, Palette.Secondary, TextAnchor.UpperCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(PanelSize.x - 2 * Pad, 84)); // 3 lines: away, chests, trash

            // ---- start ----
            // Device test (Yaxin 2026-12-06): the old Start box (three-box layout, 216 px tall from y -64) overlapped the
            // title. Now the title sits in the upper part and Start is a wide, short button well below it.
            startRt = UiFactory.CreateRect(root, "Start", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, PanelSize);
            titleText = UiFactory.CreateText(startRt, "GameTitle", 40, Palette.Main, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -TitleTopPx), new Vector2(PanelSize.x - 2 * Pad, TitleHeightPx));
            titleText.text = GameTitle;
            startButton = CreateButton(startRt, "StartButton");
            startButton.Place(0, -StartCenterPx, StartWidthPx); // center, from the panel top
            startButton.Set("Start", focused: true);
            startButton.text.fontSize = 28;
        }

        // Start screen layout (panel px from the top of the 576x336 panel): title 40 px font in a 52 px row from 70 px,
        // Start button 240 x 40 centered at 230 px -> 108 px of clear space between them.
        private const float TitleTopPx = 70f, TitleHeightPx = 52f, StartCenterPx = 230f, StartWidthPx = 240f;
        private Text titleText;
        private Button startButton;

        /// <summary>Tests: the title row ends above the Start button (no overlap), in panel px.</summary>
        public bool TitleClearsStartForTest => TitleTopPx + TitleHeightPx < StartCenterPx - ButtonH / 2
            && startButton != null && startButton.text.text == "Start";

        /// <summary>Game name on the start screen.</summary>
        public const string GameTitle = "Meanwhile";

        /// <summary>Called by PanelHost on launch.</summary>
        public void ShowOnLaunch(LaunchSettleInfo info)
        {
            showingSettle = info.hadSave;
            if (showingSettle)
            {
                // Only this window shows decimals.
                settleCoins.text = $"+{info.coins:F5}"; // 5 decimals (Yaxin 2026-11-07, was 10 in D4): a 10 s absence still shows
                string chests = info.chestsFound > 0 ? $"\n{info.chestsFound} chest{(info.chestsFound > 1 ? "s" : "")} found" : "";
                // P3-W1: trash that turned up while away (one per 30 min, max 48); full = exploring paused.
                string trash = info.trashFull ? "\nTrash everywhere - exploring paused"
                    : info.trashGrown > 0 ? $"\n{info.trashGrown} new trash" : "";
                // Exploration income: offline coins only with auto exploration ON; otherwise the window says so (0 coins).
                string rate = session.Core.AutoExplore ? $"{session.Core.IdleCoinsPerHour:0} coins/h" : "Auto explore off: no coins";
                settleInfo.text = $"Away {FormatAway(info.awaySeconds)}   {rate}{chests}{trash}";
                pendingGain = info.coins;
            }
            Open();
        }

        private double pendingGain;

        public override void Open()
        {
            base.Open();
            map?.SetHidden(true);
        }

        public override void Close()
        {
            base.Close();
            map?.SetHidden(false);
        }

        public override void Refresh()
        {
            settleRt.gameObject.SetActive(showingSettle);
            startRt.gameObject.SetActive(!showingSettle);
        }

        protected override bool OnBack() => true; // double tap does not skip the launch flow

        protected override void OnAction(GameAction action)
        {
            if (action != GameAction.Confirm) return;
            if (showingSettle)
            {
                // Trigger: tap on the earnings window -> Start screen with the coin count-up.
                showingSettle = false;
                double live = session.Core.State.coins;
                hud.ShowCoinGain(live - pendingGain, pendingGain);
                Refresh();
                return;
            }
            Started = true;
            Close();
            Debug.Log("[StartScreen] started");
            OnStarted?.Invoke();
        }

        public static string FormatAway(double seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours}h {t.Minutes}m";
            if (t.TotalMinutes >= 1) return $"{t.Minutes}m {t.Seconds}s";
            return $"{t.Seconds}s";
        }
    }
}

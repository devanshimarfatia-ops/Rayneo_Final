using RayneoIdle.Game;
using RayneoIdle.GameInput;
using RayneoIdle.Pomodoro;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.UI
{
    /// <summary>
    /// Pomodoro tool (toolbar, clock icon). Same layout language as Collection / Anchors:
    ///   Title "Pomodoro  n/4" (focus sessions done in this cycle).
    ///   Three boxes = the cycle: Focus / Break / Long break. Big = minutes (the running one counts down, green),
    ///   name = phase, status = Now / Paused / Next / after N. A pixel progress bar sits in the running box.
    ///   Button row under the boxes (Collection shop row): one wide button, or two side by side.
    ///     Idle   : [Start focus   +600 coins]  (full-session reward left today; "Daily max reached" at the cap)
    ///     Focus  : [Pause] [Stop]        Paused: [Resume] [Stop]        Break: [Skip break] [Stop]
    ///   Stop during a focus session is an early end (Phase 2 Scope P8), so it needs a second tap (ConfirmGate):
    ///     below 30% active -> red "No coins. Tap again" (GDD 3.3 warning); from 30% -> "+N coins? Tap again".
    /// Input: swipe moves between the buttons, tap presses, double tap closes (the timer keeps running and the
    /// HUD shows it at the top right).
    /// </summary>
    public class PomodoroPanel : PanelBase
    {
        public override string Name => "Pomodoro";
        public override string Hint => "Swipe: move   Tap: select   Double tap: back";

        /// <summary>Red only for destructive warnings (RayNeo spec), same value as SettingsPanel.</summary>
        private static readonly Color WarningRed = new Color32(0xE8, 0x7A, 0x6A, 0xFF);

        private static readonly PomodoroPhase[] BoxPhases = { PomodoroPhase.Focus, PomodoroPhase.ShortBreak, PomodoroPhase.LongBreak };

        private enum Cmd { None, Start, Pause, Resume, SkipBreak, Stop }

        private PomodoroSystem pomodoro;
        private Text title;
        private Box[] boxes;
        private Button[] buttons;
        private readonly Cmd[] cmds = new Cmd[2];
        private readonly ConfirmGate stopGate = new ConfirmGate(2, 5); // trigger: 2 taps within 5 s
        private int focus;
        private int gateStepShown;

        // Progress bar (moved into the running box): 4 px secondary outline + fill, HUD chest bar style.
        private const float BarWidthPx = 128f, BarHeightPx = 12f;
        private RawImage barFrame, barFill;
        private string lastBig;

        protected override void Build()
        {
            pomodoro = session.Pomodoro;
            title = Title("Pomodoro");
            boxes = CreateBoxes(root);

            var barPc = new PixelCanvas((int)(BarWidthPx / 4), (int)(BarHeightPx / 4));
            barPc.Clear();
            barPc.RectOutline(0, 0, barPc.Width, barPc.Height, Palette.Secondary);
            barFrame = UiFactory.CreatePixelImage(root, "Bar frame", barPc.ToTexture(), 4f,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), Vector2.zero);
            var fillPc = new PixelCanvas(1, 1);
            fillPc.Set(0, 0, new Color32(255, 255, 255, 255)); // white, tinted below (Accent running / Secondary paused)
            barFill = UiFactory.CreatePixelImage(barFrame.rectTransform, "Bar fill", fillPc.ToTexture(), 1f,
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 0));
            barFill.rectTransform.sizeDelta = new Vector2(0, BarHeightPx - 8);

            // Shop-row buttons (CollectionPanel): created on root, placed in Refresh.
            buttons = new[] { CreateButton(root, "Button 1"), CreateButton(root, "Button 2") };

            if (pomodoro != null) pomodoro.OnChanged += () => { if (IsOpen) Refresh(); };
        }

        public override void Open()
        {
            focus = 0;
            stopGate.Cancel();
            base.Open();
            hud.PomodoroPanelOpen = true; // the HUD timer would repeat what the panel shows
        }

        public override void Close()
        {
            base.Close();
            hud.PomodoroPanelOpen = false;
        }

        public override void Refresh()
        {
            if (pomodoro == null)
            {
                title.text = "Pomodoro  (not available)";
                foreach (var b in buttons) b.Hide();
                return;
            }
            int n = pomodoro.SessionsPerLongBreak;
            title.text = $"Pomodoro  {pomodoro.State.cycleCount}/{n}";

            // ---- buttons for the current state ----
            if (pomodoro.IsIdle) { cmds[0] = Cmd.Start; cmds[1] = Cmd.None; }
            else if (pomodoro.IsPaused) { cmds[0] = Cmd.Resume; cmds[1] = Cmd.Stop; }
            else if (pomodoro.IsBreak) { cmds[0] = Cmd.SkipBreak; cmds[1] = Cmd.Stop; }
            else { cmds[0] = Cmd.Pause; cmds[1] = Cmd.Stop; }
            int count = cmds[1] == Cmd.None ? 1 : 2;
            focus = Mathf.Clamp(focus, 0, count - 1);

            // Same row position and widths as the Collection shop row.
            const float rowY = -(BoxTop + 216f + 30f);
            if (count == 1)
            {
                buttons[1].Hide();
                buttons[0].Place(0, rowY, 400);
            }
            else
            {
                buttons[0].Place(-136, rowY, 256);
                buttons[1].Place(136, rowY, 256);
            }
            for (int i = 0; i < count; i++)
            {
                buttons[i].Set(Label(cmds[i]), focus == i);
                // Red only when stopping now pays nothing (destructive warning, RayNeo spec).
                if (cmds[i] == Cmd.Stop && stopGate.Step > 0 && pomodoro.EarlyEndCoinsNow <= 0)
                    buttons[i].text.color = WarningRed;
            }
            gateStepShown = stopGate.Step;

            // ---- boxes (static parts; the countdown is in Tick) ----
            for (int i = 0; i < 3; i++)
            {
                var b = boxes[i];
                var phase = BoxPhases[i];
                bool active = pomodoro.Phase == phase;
                b.SetFocused(false, BoxTex, BoxFocusTex); // focus frames belong to the buttons here
                b.name.text = phase == PomodoroPhase.Focus ? "Focus" : phase == PomodoroPhase.ShortBreak ? "Break" : "Long break";
                b.name.color = active ? (Color)Palette.Accent : Palette.Main;
                b.status.text = Status(phase, active, n);
                b.status.color = active ? (pomodoro.IsPaused ? (Color)Palette.Secondary : Palette.Accent) : Palette.Secondary;
            }

            // Bar inside the running box, under the name.
            int activeBox = System.Array.IndexOf(BoxPhases, pomodoro.Phase);
            barFrame.gameObject.SetActive(activeBox >= 0);
            if (activeBox >= 0)
            {
                barFrame.rectTransform.SetParent(boxes[activeBox].rt, false);
                barFrame.rectTransform.anchoredPosition = new Vector2(0, 70);
            }

            lastBig = null;
            Tick();
        }

        /// <summary>Every frame while shown (PanelHost): countdown, bar, Stop prompt timeout.</summary>
        public override void Tick()
        {
            if (pomodoro == null) return;

            // The Stop prompt closes by itself when the second tap does not come in time.
            stopGate.Update(Time.unscaledTime);
            if (stopGate.Step != gateStepShown) { Refresh(); return; }

            string running = pomodoro.RemainingText;
            if (running == lastBig) return;
            lastBig = running;

            for (int i = 0; i < 3; i++)
            {
                var phase = BoxPhases[i];
                bool active = pomodoro.Phase == phase;
                boxes[i].big.text = active ? running : Clock(pomodoro.LengthMs(phase));
                boxes[i].big.color = !active ? (Color)Palette.Main
                    : pomodoro.IsPaused ? (Color)Palette.Secondary : Palette.Accent;
            }
            float inner = BarWidthPx - 8;
            barFill.rectTransform.sizeDelta = new Vector2(Mathf.Round(pomodoro.Progress01 * inner / 4f) * 4f, BarHeightPx - 8);
            barFill.color = pomodoro.IsPaused ? (Color)Palette.Secondary : Palette.Accent;
        }

        protected override void OnAction(GameAction action)
        {
            int count = cmds[1] == Cmd.None ? 1 : 2;
            switch (action)
            {
                case GameAction.Prev:
                case GameAction.Up:
                    focus = Mathf.Max(0, focus - 1); stopGate.Cancel(); break;
                case GameAction.Next:
                case GameAction.Down:
                    focus = Mathf.Min(count - 1, focus + 1); stopGate.Cancel(); break;
                case GameAction.Confirm:
                    Run(cmds[Mathf.Clamp(focus, 0, count - 1)]); break;
            }
            Refresh();
        }

        private void Run(Cmd cmd)
        {
            if (pomodoro == null) return;
            switch (cmd)
            {
                case Cmd.Start:
                    pomodoro.StartFocus();
                    hud.Toast($"Focus {pomodoro.Minutes(PomodoroPhase.Focus):0} min");
                    break;
                case Cmd.Pause: pomodoro.Pause(); break;
                case Cmd.Resume: pomodoro.Resume(); break;
                case Cmd.SkipBreak: pomodoro.SkipBreak(); break;
                case Cmd.Stop:
                    // A running focus session is an early end (30% rule): confirm first. A break stops right away.
                    if (pomodoro.Phase == PomodoroPhase.Focus && !stopGate.Press(Time.unscaledTime)) break;
                    stopGate.Cancel();
                    double coins = pomodoro.Stop();
                    hud.Toast("Timer stopped");
                    if (coins > 0) hud.Toast($"+{coins:N0} coins");
                    focus = 0;
                    break;
            }
        }

        /// <summary>"25:00" (demo slot: the shortened length).</summary>
        private static string Clock(long ms)
        {
            long s = (ms + 999) / 1000;
            return $"{s / 60:00}:{s % 60:00}";
        }

        private string Status(PomodoroPhase phase, bool active, int n)
        {
            if (active) return pomodoro.IsPaused ? "Paused" : "Now";
            switch (phase)
            {
                case PomodoroPhase.Focus: return pomodoro.IsIdle ? "Next" : $"{pomodoro.State.cycleCount}/{n} done";
                case PomodoroPhase.ShortBreak: return "After focus";
                default: return $"After {n}";
            }
        }

        private string Label(Cmd cmd)
        {
            switch (cmd)
            {
                case Cmd.Start:
                    // Reward shown like the pack price; daily cap (100 paid focus minutes) reached -> no coins.
                    double reward = pomodoro.FullSessionCoins;
                    return reward > 0 ? $"Start focus   +{reward:N0} coins" : "Start focus   (daily max)";
                case Cmd.Pause: return "Pause";
                case Cmd.Resume: return "Resume";
                case Cmd.SkipBreak: return "Skip break";
                case Cmd.Stop:
                    if (stopGate.Step == 0) return "Stop";
                    double now = pomodoro.EarlyEndCoinsNow;
                    return now > 0 ? $"+{now:N0}? Tap again" : "No coins. Tap again";
                default: return "";
            }
        }
    }
}
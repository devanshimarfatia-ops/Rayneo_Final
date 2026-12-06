using System;
using RayneoIdle.Idle;

namespace RayneoIdle.Pomodoro
{
    public enum PomodoroPhase { Idle, Focus, ShortBreak, LongBreak }

    /// <summary>Pomodoro timer state, saved with the slot (SaveData.pomodoro).</summary>
    [Serializable]
    public class PomodoroState
    {
        public int phase;              // PomodoroPhase
        public bool paused;
        /// <summary>UTC ms when the running phase ends (ignored while paused).</summary>
        public long endUtcMs;
        /// <summary>Time left when paused (ms).</summary>
        public long pausedRemainingMs;
        /// <summary>Length of the current phase (ms), for the progress bar and the active share.</summary>
        public long phaseLengthMs;
        /// <summary>Configured minutes of the running focus session (reward base; demo speed does not change it).</summary>
        public double phaseMinutes;
        /// <summary>Focus sessions finished in the current cycle (0..sessionsPerLongBreak-1).</summary>
        public int cycleCount;
        /// <summary>Lifetime finished focus sessions (stats / QA).</summary>
        public int totalFocusSessions;
        /// <summary>Player preset (Settings): false = 25 / 5, true = "Long focus" 50 / 10.</summary>
        public bool longFocus;
        /// <summary>Local date (yyyyMMdd) that <see cref="rewardedMinutesToday"/> belongs to.</summary>
        public int rewardDay;
        /// <summary>Focus minutes already paid on <see cref="rewardDay"/> (daily cap).</summary>
        public double rewardedMinutesToday;
    }

    /// <summary>
    /// Pomodoro focus timer: FOCUS -> short BREAK -> FOCUS ..., every Nth break is long (IdleConfig.pomodoro*).
    /// Plain class owned by GameSession, like IdleCore / CardSystem. Wall-clock based (IGameClock), so it keeps
    /// running while the app is paused (glasses off, startTodo; D4: a pause is not an exit). Tick() catches up.
    ///
    /// Reward rules (Phase 2 Scope P8, GDD 3.3):
    ///   coins = active focus minutes x pomodoroCoinsPerFocusMinute (pauses do not count).
    ///   Full session: full reward. Early end (Stop, or a real app exit): pro rata if at least
    ///   pomodoroMinActiveShare (30%) of the session was active, otherwise nothing.
    ///   At most pomodoroDailyRewardMinutes paid focus minutes per local calendar day.
    ///
    /// Triggers:
    ///   StartFocus / Pause / Resume / SkipBreak / Stop  - PomodoroPanel buttons.
    ///   SetLongFocus                                    - Settings row; applies from the next phase.
    ///   Tick() every frame (GameSession.Update)          - a phase that reached its end finishes:
    ///     Focus end  -> reward, OnFocusCompleted, then the break starts by itself (pomodoroAutoStartBreak).
    ///     Break end  -> OnBreakCompleted, timer goes idle (the user starts the next focus).
    ///   SettleRealExit(exitUtcMs) at launch (GameSession) - the app was closed or killed: phases that ended
    ///     before the exit finish normally, a focus still running at the exit is an early end at exit time,
    ///     then the timer resets to idle (GDD: reopening the app resets it).
    /// Demo slot: phase lengths are divided by the demo multiplier (capped at pomodoroMaxDemoSpeed).
    /// </summary>
    public class PomodoroSystem
    {
        private readonly IdleCore core;
        private IdleConfig Config => core.Config;

        public PomodoroState State { get; private set; }

        public event Action<PomodoroPhase> OnPhaseStarted;
        /// <summary>(total finished focus sessions, coins paid; 0 when the daily cap is reached)</summary>
        public event Action<int, double> OnFocusCompleted;
        public event Action OnBreakCompleted;
        /// <summary>Any change (start, pause, resume, stop, finish, preset): UI redraws.</summary>
        public event Action OnChanged;

        public PomodoroSystem(IdleCore core, PomodoroState state)
        {
            this.core = core;
            State = state ?? new PomodoroState();
        }

        public void ReplaceState(PomodoroState state)
        {
            State = state ?? new PomodoroState();
            OnChanged?.Invoke();
        }

        // ---------------------------------------------------------------- read

        public PomodoroPhase Phase => (PomodoroPhase)State.phase;
        public bool IsIdle => Phase == PomodoroPhase.Idle;
        public bool IsPaused => !IsIdle && State.paused;
        public bool IsBreak => Phase == PomodoroPhase.ShortBreak || Phase == PomodoroPhase.LongBreak;
        public bool LongFocus => State.longFocus;

        public int SessionsPerLongBreak =>
            Math.Max(1, State.longFocus ? Config.pomodoroLongFocusSessionsPerLongBreak : Config.pomodoroSessionsPerLongBreak);

        /// <summary>Configured minutes of a phase for the current preset.</summary>
        public double Minutes(PomodoroPhase p)
        {
            switch (p)
            {
                case PomodoroPhase.Focus: return State.longFocus ? Config.pomodoroLongFocusMinutes : Config.pomodoroFocusMinutes;
                case PomodoroPhase.LongBreak: return Config.pomodoroLongBreakMinutes;
                default: return State.longFocus ? Config.pomodoroLongFocusBreakMinutes : Config.pomodoroShortBreakMinutes;
            }
        }

        public long RemainingMs => RemainingAt(core.Clock.UtcNowMs);

        private long RemainingAt(long utcMs)
        {
            if (IsIdle) return 0;
            if (State.paused) return Math.Max(0, State.pausedRemainingMs);
            return Math.Max(0, State.endUtcMs - utcMs);
        }

        public float Progress01 =>
            IsIdle || State.phaseLengthMs <= 0 ? 0f : 1f - (float)RemainingMs / State.phaseLengthMs;

        /// <summary>"24:13" (rounded up, so it never shows 00:00 while running).</summary>
        public string RemainingText
        {
            get
            {
                long s = (RemainingMs + 999) / 1000;
                return $"{s / 60:00}:{s % 60:00}";
            }
        }

        /// <summary>Length of a phase in ms (demo slot: divided by the demo multiplier, capped).</summary>
        public long LengthMs(PomodoroPhase p)
        {
            double speed = Math.Min(Math.Max(1.0, core.DemoMultiplier), Math.Max(1.0, Config.pomodoroMaxDemoSpeed));
            return (long)Math.Max(1000, Minutes(p) * 60000.0 / speed);
        }

        /// <summary>Focus minutes that can still be paid today (daily cap).</summary>
        public double RewardMinutesLeftToday
        {
            get
            {
                double used = State.rewardDay == Today(core.Clock.UtcNowMs) ? State.rewardedMinutesToday : 0;
                return Math.Max(0, Config.pomodoroDailyRewardMinutes - used);
            }
        }

        /// <summary>Coins a full focus session of the current preset would pay now (for the Start button).</summary>
        public double FullSessionCoins =>
            Math.Min(Minutes(PomodoroPhase.Focus), RewardMinutesLeftToday) * Config.pomodoroCoinsPerFocusMinute;

        /// <summary>Share (0..1) of the running focus session that has been active (pauses excluded).</summary>
        public double ActiveShare => ActiveShareAt(core.Clock.UtcNowMs);

        private double ActiveShareAt(long utcMs)
        {
            if (Phase != PomodoroPhase.Focus || State.phaseLengthMs <= 0) return 0;
            return Math.Min(1.0, Math.Max(0.0, 1.0 - (double)RemainingAt(utcMs) / State.phaseLengthMs));
        }

        /// <summary>Coins a Stop would pay right now (0 below the 30% share or at the daily cap).</summary>
        public double EarlyEndCoinsNow => CoinsFor(ActiveShare, false, core.Clock.UtcNowMs, out _);

        // ---------------------------------------------------------------- actions

        public void StartFocus() => StartPhase(PomodoroPhase.Focus, core.Clock.UtcNowMs);

        public void Pause()
        {
            if (IsIdle || State.paused) return;
            State.pausedRemainingMs = RemainingMs;
            State.paused = true;
            OnChanged?.Invoke();
        }

        public void Resume()
        {
            if (!IsPaused) return;
            State.endUtcMs = core.Clock.UtcNowMs + State.pausedRemainingMs;
            State.paused = false;
            OnChanged?.Invoke();
        }

        /// <summary>End the break early and start the next focus session.</summary>
        public void SkipBreak()
        {
            if (!IsBreak) return;
            StartFocus();
        }

        /// <summary>
        /// Stop the timer. A running focus session is an early end: pro rata coins at >= 30% active, else none.
        /// The cycle count stays. Returns the coins paid.
        /// </summary>
        public double Stop()
        {
            if (IsIdle) return 0;
            double coins = Phase == PomodoroPhase.Focus ? PayEarlyEnd(core.Clock.UtcNowMs) : 0;
            State.phase = (int)PomodoroPhase.Idle;
            State.paused = false;
            OnChanged?.Invoke();
            return coins;
        }

        /// <summary>Settings preset toggle. The running phase keeps its length; the next phase uses the new preset.</summary>
        public void SetLongFocus(bool on)
        {
            if (State.longFocus == on) return;
            State.longFocus = on;
            OnChanged?.Invoke();
        }

        /// <summary>Every frame (GameSession.Update). Finishes phases whose end time has passed (also after a pause).</summary>
        public void Tick() => CatchUp(core.Clock.UtcNowMs);

        /// <summary>
        /// Launch after a real exit (app closed or killed). exitUtcMs = last moment the app was known to run
        /// (IdleState.lastCreditUtcMs before the launch settle). Returns the coins paid for the cut-off session.
        /// </summary>
        public double SettleRealExit(long exitUtcMs)
        {
            if (IsIdle || exitUtcMs <= 0) return 0;
            CatchUp(exitUtcMs);                 // phases that ended before the exit finish normally
            if (IsIdle) return 0;
            double coins = Phase == PomodoroPhase.Focus ? PayEarlyEnd(exitUtcMs) : 0;
            State.phase = (int)PomodoroPhase.Idle;  // GDD 3.3: reopening the app resets the timer
            State.paused = false;
            OnChanged?.Invoke();
            return coins;
        }

        // ---------------------------------------------------------------- internals

        private void CatchUp(long nowUtcMs)
        {
            // At most a few steps per call: focus -> break -> idle.
            for (int i = 0; i < 3 && !IsIdle && !State.paused && nowUtcMs >= State.endUtcMs; i++)
                Finish(State.endUtcMs);
        }

        private void StartPhase(PomodoroPhase p, long startUtcMs)
        {
            State.phase = (int)p;
            State.paused = false;
            State.phaseMinutes = Minutes(p);
            State.phaseLengthMs = LengthMs(p);
            State.endUtcMs = startUtcMs + State.phaseLengthMs;
            OnPhaseStarted?.Invoke(p);
            OnChanged?.Invoke();
        }

        /// <summary>Early end at <paramref name="atUtcMs"/>: pays and books the minutes, no events.</summary>
        private double PayEarlyEnd(long atUtcMs)
        {
            double coins = CoinsFor(ActiveShareAt(atUtcMs), false, atUtcMs, out double minutes);
            Book(atUtcMs, minutes);
            return core.RewardPomodoro(coins);
        }

        /// <summary>
        /// Coins for a focus session that was active for <paramref name="share"/> of its length.
        /// Rule: complete = full; early end below pomodoroMinActiveShare = 0; else pro rata. Daily cap applies.
        /// </summary>
        private double CoinsFor(double share, bool complete, long atUtcMs, out double paidMinutes)
        {
            paidMinutes = 0;
            if (Phase != PomodoroPhase.Focus) return 0;
            if (!complete && share < Config.pomodoroMinActiveShare) return 0;
            // Saves from before 2026-11-30 have no phaseMinutes: fall back to the preset's focus length.
            double sessionMinutes = State.phaseMinutes > 0 ? State.phaseMinutes : Minutes(PomodoroPhase.Focus);
            double minutes = (complete ? 1.0 : share) * sessionMinutes;
            double used = State.rewardDay == Today(atUtcMs) ? State.rewardedMinutesToday : 0;
            paidMinutes = Math.Max(0, Math.Min(minutes, Config.pomodoroDailyRewardMinutes - used));
            return paidMinutes * Config.pomodoroCoinsPerFocusMinute;
        }

        private void Book(long atUtcMs, double minutes)
        {
            int day = Today(atUtcMs);
            if (State.rewardDay != day) { State.rewardDay = day; State.rewardedMinutesToday = 0; }
            State.rewardedMinutesToday += minutes;
        }

        /// <summary>Local calendar date of the glasses as yyyyMMdd (daily cap key).</summary>
        private static int Today(long utcMs)
        {
            var d = DateTimeOffset.FromUnixTimeMilliseconds(utcMs).ToLocalTime().Date;
            return d.Year * 10000 + d.Month * 100 + d.Day;
        }

        // endedUtcMs = when the phase really ended (may be in the past after a pause).
        private void Finish(long endedUtcMs)
        {
            if (Phase == PomodoroPhase.Focus)
            {
                State.totalFocusSessions++;
                State.cycleCount++;
                double coins = CoinsFor(1.0, true, endedUtcMs, out double minutes);
                Book(endedUtcMs, minutes);
                coins = core.RewardPomodoro(coins); // includes the plot 3 building bonus (P3-W6)
                bool longBreak = State.cycleCount >= SessionsPerLongBreak;
                if (longBreak) State.cycleCount = 0;
                OnFocusCompleted?.Invoke(State.totalFocusSessions, coins);

                if (Config.pomodoroAutoStartBreak)
                    StartPhase(longBreak ? PomodoroPhase.LongBreak : PomodoroPhase.ShortBreak, endedUtcMs);
                else
                {
                    State.phase = (int)PomodoroPhase.Idle;
                    OnChanged?.Invoke();
                }
            }
            else
            {
                State.phase = (int)PomodoroPhase.Idle;
                OnBreakCompleted?.Invoke();
                OnChanged?.Invoke();
            }
        }
    }
}

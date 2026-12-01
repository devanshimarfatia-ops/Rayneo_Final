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
        /// <summary>Length of the current phase (ms), for the progress bar.</summary>
        public long phaseLengthMs;
        /// <summary>Focus sessions finished in the current cycle (0..sessionsPerLongBreak-1).</summary>
        public int cycleCount;
        /// <summary>Lifetime finished focus sessions (stats / QA).</summary>
        public int totalFocusSessions;
    }

    /// <summary>
    /// Pomodoro focus timer: FOCUS -> short BREAK -> FOCUS ..., every Nth break is long (IdleConfig.pomodoro*).
    /// Plain class owned by GameSession, like IdleCore / CardSystem. Wall-clock based (IGameClock), so it keeps
    /// running while the app is paused (glasses off, startTodo) or closed; Tick() catches up.
    ///
    /// Triggers:
    ///   StartFocus / Pause / Resume / SkipBreak / Stop  - PomodoroPanel buttons.
    ///   Tick() every frame (GameSession.Update)          - a phase that reached its end finishes:
    ///     Focus end  -> IdleCore.RewardPomodoro() (+pomodoroReward coins), OnFocusCompleted, then the break
    ///                   starts by itself (pomodoroAutoStartBreak) or the timer goes idle.
    ///     Break end  -> OnBreakCompleted, timer goes idle (the user starts the next focus).
    /// Demo slot: phase lengths are divided by the demo income multiplier, so a session can be shown in class.
    /// </summary>
    public class PomodoroSystem
    {
        private readonly IdleCore core;
        private IdleConfig Config => core.Config;

        public PomodoroState State { get; private set; }

        public event Action<PomodoroPhase> OnPhaseStarted;
        /// <summary>(total finished focus sessions, coins paid)</summary>
        public event Action<int, double> OnFocusCompleted;
        public event Action OnBreakCompleted;
        /// <summary>Any change (start, pause, resume, stop, finish): UI redraws.</summary>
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
        public int SessionsPerLongBreak => Math.Max(1, Config.pomodoroSessionsPerLongBreak);

        public long RemainingMs
        {
            get
            {
                if (IsIdle) return 0;
                if (State.paused) return Math.Max(0, State.pausedRemainingMs);
                return Math.Max(0, State.endUtcMs - core.Clock.UtcNowMs);
            }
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

        /// <summary>Length of a phase in ms (demo slot: divided by the demo multiplier).</summary>
        public long LengthMs(PomodoroPhase p)
        {
            double minutes = p == PomodoroPhase.Focus ? Config.pomodoroFocusMinutes
                : p == PomodoroPhase.LongBreak ? Config.pomodoroLongBreakMinutes
                : Config.pomodoroShortBreakMinutes;
            double speed = Math.Max(1.0, core.DemoMultiplier);
            return (long)Math.Max(1000, minutes * 60000.0 / speed);
        }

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

        /// <summary>Stop the timer. An unfinished focus session pays nothing; the cycle count stays.</summary>
        public void Stop()
        {
            if (IsIdle) return;
            State.phase = (int)PomodoroPhase.Idle;
            State.paused = false;
            OnChanged?.Invoke();
        }

        /// <summary>Every frame (GameSession.Update). Finishes phases whose end time has passed (also after an absence).</summary>
        public void Tick()
        {
            // At most a few steps per call: focus -> break -> idle.
            for (int i = 0; i < 3 && !IsIdle && !State.paused && core.Clock.UtcNowMs >= State.endUtcMs; i++)
                Finish(State.endUtcMs);
        }

        // ---------------------------------------------------------------- internals

        private void StartPhase(PomodoroPhase p, long startUtcMs)
        {
            State.phase = (int)p;
            State.paused = false;
            State.phaseLengthMs = LengthMs(p);
            State.endUtcMs = startUtcMs + State.phaseLengthMs;
            OnPhaseStarted?.Invoke(p);
            OnChanged?.Invoke();
        }

        // endedUtcMs = when the phase really ended (may be in the past after an absence).
        private void Finish(long endedUtcMs)
        {
            if (Phase == PomodoroPhase.Focus)
            {
                State.totalFocusSessions++;
                State.cycleCount++;
                double coins = core.RewardPomodoro();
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

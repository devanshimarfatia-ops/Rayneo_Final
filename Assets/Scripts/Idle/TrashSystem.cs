using System;

namespace RayneoIdle.Idle
{
    /// <summary>Who cleared a piece of trash (feedback and logs; every clearer pays the same coins).</summary>
    public enum TrashClearer { Player, Pet, Debug }

    /// <summary>
    /// Trash state, saved with the slot (SaveData.trash). Plain fields so JsonUtility can save it.
    /// Old saves without this block load the defaults (empty island).
    /// </summary>
    [Serializable]
    public class TrashState
    {
        /// <summary>
        /// Which of the trashSlots fixed map spots hold a piece: bit i = slot i (48 slots fit in a long).
        /// The view maps slot i to a fixed, seeded map position, so pieces stay where they are across saves.
        /// </summary>
        public long occupiedMask;

        /// <summary>Game hours collected toward the next piece (0..trashGrowHours). Held at 0 while the island is full.</summary>
        public double growHours;

        // ---------- Lifetime stats (QA / playtest logs) ----------
        public int totalGrown;
        public int totalCleared;
    }

    /// <summary>
    /// P3-W1 trash system (GDD 5.2). Plain C#, no Unity: owned by GameSession like CardSystem / PomodoroSystem.
    ///
    /// Rules (numbers in IdleConfig, "Trash"):
    /// - Regrowth: one piece per trashGrowHours (0.5 h = 30 min) of game time, in a random free slot.
    ///   Driven by IdleCore: live ticks (x demo multiplier) and settles (launch, resume, Demo "Skip"; 1x, capped at
    ///   offlineCapHours). So trash also grows while the app is closed, and 24 h away = 48 pieces = full.
    /// - Full: trashCapacity pieces (48). While full, regrowth stops (progress held at 0) and IdleCore stops the chest
    ///   search (exploring paused). An offline settle that fills the island part-way pauses the search only for the rest
    ///   of that span (<see cref="Advance"/> returns the hours before the island filled up).
    /// - Clear: one piece = trashCoinsPerUnit coins, whoever clears it (player errand, pet, debug). Clearing a piece
    ///   from full resumes exploring at once; the next piece then grows trashGrowHours later.
    /// - Reset: a new TrashState (empty island) through GameSession.ResetSlot -> ReplaceState.
    ///
    /// API for later work items:
    /// - Onboarding (P3-W4): <see cref="SetPieces"/>(Config.trashStartPieces) puts 48 pieces on the island at the start.
    /// - Pets (P3-W7, PetSystem): claim a free slot with <see cref="TryReserve"/>(slot, TrashClearer.Pet), then
    ///   <see cref="Clear"/>(slot, TrashClearer.Pet) on arrival. The Player's tapped errands claim their slots too, so the
    ///   Player and pets never go for the same piece. Pets only work while the app is open (they sleep offline).
    /// </summary>
    public class TrashSystem
    {
        private readonly IdleCore core;
        private readonly IGameRandom random;
        private IdleConfig Config => core.Config;

        public TrashState State { get; private set; }

        /// <summary>Number of map slots (= the full count). Capped at 63 because the slots live in one long.</summary>
        public int Capacity => Math.Max(1, Math.Min(63, Config.trashCapacity));
        public int Count { get; private set; }
        public bool IsFull => Count >= Capacity;

        /// <summary>Game hours until the next piece grows (infinite while full).</summary>
        public double HoursToNextPiece => IsFull ? double.PositiveInfinity : Math.Max(0, Config.trashGrowHours - State.growHours);

        // ---------- Events ----------
        /// <summary>(slot) a piece grew in this slot.</summary>
        public event Action<int> OnGrown;
        /// <summary>(slot, who) a piece was cleared from this slot.</summary>
        public event Action<int, TrashClearer> OnCleared;
        /// <summary>(full) the island became full (true: exploring paused) or stopped being full (false: resumed).</summary>
        public event Action<bool> OnFullChanged;
        /// <summary>All slots changed at once (SetPieces, Fill, ReplaceState): views redraw everything.</summary>
        public event Action OnReset;

        public TrashSystem(IdleCore core, TrashState state, IGameRandom random)
        {
            this.core = core ?? throw new ArgumentNullException(nameof(core));
            this.random = random ?? new SystemGameRandom();
            ReplaceState(state);
        }

        /// <summary>Swap in a loaded / reset state (Reset, demo slot switch).</summary>
        public void ReplaceState(TrashState state)
        {
            State = state ?? new TrashState();
            State.occupiedMask &= AllMask;
            reservedByPlayer = reservedByPet = 0;
            Count = PopCount(State.occupiedMask);
            OnReset?.Invoke();
        }

        public bool IsOccupied(int slot) => slot >= 0 && slot < Capacity && (State.occupiedMask & (1L << slot)) != 0;

        // ---------- Reservations (P3-W7: the Player and pets never go for the same piece) ----------
        // Not saved: a reload starts with no errands and no pet walks. Cleared with the piece (Clear), and dropped for
        // every slot by ReplaceState / SetPieces (all slots change at once).
        private long reservedByPlayer, reservedByPet;

        /// <summary>True when the Player (a tapped errand) or a pet is already on the way to this piece.</summary>
        public bool IsReserved(int slot) => slot >= 0 && slot < 63 && ((reservedByPlayer | reservedByPet) & (1L << slot)) != 0;

        /// <summary>True when a pet is on the way to this piece (the Player cannot aim at it).</summary>
        public bool IsReservedByPet(int slot) => slot >= 0 && slot < 63 && (reservedByPet & (1L << slot)) != 0;

        /// <summary>A piece lies here and nobody is on the way to it (pets pick only these).</summary>
        public bool IsFree(int slot) => IsOccupied(slot) && !IsReserved(slot);

        /// <summary>
        /// Claim a piece for the Player (errand tapped) or a pet (walk started). False when the slot is empty or already
        /// claimed. Released by Clear, <see cref="Release"/> or a full redraw.
        /// </summary>
        public bool TryReserve(int slot, TrashClearer by)
        {
            if (!IsFree(slot)) return false;
            if (by == TrashClearer.Pet) reservedByPet |= 1L << slot;
            else reservedByPlayer |= 1L << slot;
            return true;
        }

        /// <summary>Drop a claim (walk given up). No-op when the slot is not claimed.</summary>
        public void Release(int slot)
        {
            if (slot < 0 || slot >= 63) return;
            reservedByPlayer &= ~(1L << slot);
            reservedByPet &= ~(1L << slot);
        }

        /// <summary>Drop every Player claim (trash view redrawn: its queued targets are gone).</summary>
        public void ReleasePlayerClaims() => reservedByPlayer = 0;

        /// <summary>Lowest slot with a piece nobody is on the way to, or -1.</summary>
        public int FirstFree()
        {
            for (int i = 0; i < Capacity; i++) if (IsFree(i)) return i;
            return -1;
        }

        /// <summary>Lowest occupied slot, or -1 when the island is clean.</summary>
        public int FirstOccupied()
        {
            for (int i = 0; i < Capacity; i++) if (IsOccupied(i)) return i;
            return -1;
        }

        // =====================================================================
        // Regrowth (called by IdleCore)
        // =====================================================================

        /// <summary>
        /// Trigger: IdleCore credited game hours (live tick or settle). Grows one piece per trashGrowHours collected.
        /// Returns the game hours of this span during which the island was NOT full (0 if it was full from the start),
        /// so IdleCore advances the chest search only for those hours.
        /// </summary>
        public double Advance(double gameHours)
        {
            if (gameHours <= 0) return 0;
            if (IsFull) { State.growHours = 0; return 0; }

            double grow = Math.Max(1e-6, Config.trashGrowHours);
            double before = State.growHours;
            int startCount = Count;
            State.growHours += gameHours;
            // Same tolerance idea as the chest search: many tiny frame steps can land just below the boundary.
            while (State.growHours >= grow - 1e-9 && !IsFull)
            {
                State.growHours = Math.Max(0, State.growHours - grow);
                GrowOne();
            }
            if (!IsFull) return gameHours;

            // Filled up inside this span: exploring ran only until the last piece grew.
            double hoursUntilFull = (Capacity - startCount) * grow - before;
            State.growHours = 0; // leftover regrowth is lost while full
            return Math.Max(0, Math.Min(gameHours, hoursUntilFull));
        }

        private void GrowOne()
        {
            int free = Capacity - Count;
            if (free <= 0) return;
            int pick = random.NextInt(free);
            for (int i = 0; i < Capacity; i++)
            {
                if (IsOccupied(i)) continue;
                if (pick-- > 0) continue;
                State.occupiedMask |= 1L << i;
                Count++;
                State.totalGrown++;
                OnGrown?.Invoke(i);
                if (IsFull) OnFullChanged?.Invoke(true);
                return;
            }
        }

        // =====================================================================
        // Clearing
        // =====================================================================

        /// <summary>
        /// Trigger: a piece was cleared (player errand arrives, pet picks it up, debug). Pays trashCoinsPerUnit through
        /// IdleCore (CoinSource.Trash). Returns the coins paid (0 if the slot was empty).
        /// </summary>
        public double Clear(int slot, TrashClearer by)
        {
            if (!IsOccupied(slot)) return 0;
            bool wasFull = IsFull;
            State.occupiedMask &= ~(1L << slot);
            Count--;
            Release(slot);
            State.totalCleared++;
            if (wasFull) State.growHours = 0; // regrowth restarts: next piece in trashGrowHours
            double coins = core.RewardTrash(1);
            OnCleared?.Invoke(slot, by);
            if (wasFull) OnFullChanged?.Invoke(false);
            return coins;
        }

        // =====================================================================
        // Setup / debug
        // =====================================================================

        /// <summary>
        /// Put exactly <paramref name="pieces"/> pieces on the island in random slots, regrowth progress back to 0.
        /// Onboarding start (P3-W4: Config.trashStartPieces), Settings test fill and tests. Pays nothing.
        /// </summary>
        public void SetPieces(int pieces)
        {
            bool wasFull = IsFull;
            pieces = Math.Max(0, Math.Min(Capacity, pieces));
            State.occupiedMask = 0;
            reservedByPlayer = reservedByPet = 0;
            Count = 0;
            State.growHours = 0;
            for (int n = 0; n < pieces; n++)
            {
                int free = Capacity - Count, pick = random.NextInt(free);
                for (int i = 0; i < Capacity; i++)
                {
                    if (IsOccupied(i) || pick-- > 0) continue;
                    State.occupiedMask |= 1L << i;
                    Count++;
                    break;
                }
            }
            OnReset?.Invoke();
            if (wasFull != IsFull) OnFullChanged?.Invoke(IsFull);
        }

        /// <summary>Test: fill the island (48 = 24 h worth).</summary>
        public void Fill() => SetPieces(Capacity);

        private long AllMask => Capacity >= 63 ? long.MaxValue : (1L << Capacity) - 1;

        private static int PopCount(long v)
        {
            int n = 0;
            while (v != 0) { v &= v - 1; n++; }
            return n;
        }
    }
}

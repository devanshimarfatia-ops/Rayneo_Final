using System;
using System.Collections.Generic;
using RayneoIdle.Idle;

namespace RayneoIdle.Profile
{
    /// <summary>Level and work progress of one owned pet (saved).</summary>
    [Serializable]
    public class PetLevel
    {
        public string id;
        /// <summary>1 = just bought. No cap.</summary>
        public int level = 1;
        /// <summary>Live game hours collected toward the next piece (0..interval; held full while there is no trash).</summary>
        public double workHours;
    }

    /// <summary>Saved pet levels (SaveData.pets, save v5). Ownership itself stays in ProfileState.unlocked ("Pet:id").</summary>
    [Serializable]
    public class PetState
    {
        public List<PetLevel> pets = new List<PetLevel>();
        /// <summary>Lifetime pieces cleared by pets (QA / playtest logs).</summary>
        public int totalCleared;
    }

    /// <summary>
    /// P3-W7 pets pick up trash (GDD 5.2, Prototype 3 Scope acceptance 7). Plain C#, owned by GameSession.
    ///
    /// Rules (numbers in IdleConfig, "Pets"):
    /// - Every pet bought in Profile > Pets works; several pets add up. A new pet starts at level 1.
    /// - Trigger (work): IdleCore.OnLiveTick = a live frame while the app is in the foreground. Each pet collects live game
    ///   hours (x demo multiplier) up to its interval = petClearMinutesLevel1 x petIntervalFactorPerLevel^(L-1) minutes.
    ///   With a full interval it claims a free piece (TrashSystem.TryReserve: never one the Player or another pet is
    ///   going for), the progress restarts at 0, and the map view walks it there; on arrival (CompletePickup) the piece is
    ///   cleared and pays trashCoinsPerUnit, like a Player errand. No trash = the pet waits with a full interval and goes as
    ///   soon as a piece turns up.
    /// - Offline: launch / resume / gap / Demo "Skip" settles never fire OnLiveTick, so pets clear nothing and collect no
    ///   progress while the app is closed (they sleep); trash still fills the island in 24 h.
    /// - Without a map view (smoke test scene) or if the view never reports the arrival, the pickup completes at once /
    ///   after petMaxWalkSeconds of real time.
    /// - Levels: level L+1 costs IdleConfig.PetLevelCost(L+1) (500 x 1.5^(L-1)), bought in Profile > Pets. No cap.
    /// </summary>
    public class PetSystem
    {
        private const string NoPet = "none";

        private readonly IdleCore core;
        private readonly TrashSystem trash;
        private readonly ProfileSystem profile;
        private IdleConfig Config => core.Config;

        public PetState State { get; private set; }

        /// <summary>Runtime walk of one pet (not saved: a reload starts with every pet beside the Player).</summary>
        private class Walk { public int slot = -1; public double seconds; }
        private readonly Dictionary<string, Walk> walks = new Dictionary<string, Walk>();

        /// <summary>
        /// Set by the map view while it can draw the walk: pickups then wait for <see cref="CompletePickup"/>.
        /// False (no view, smoke test) = the piece is cleared the moment the pet claims it.
        /// </summary>
        public bool HasWalker { get; set; }

        /// <summary>Optional target picker from the map view (petId -> slot, e.g. the nearest free piece; -1 = none).
        /// Must return a free slot (TrashSystem.IsFree). Null = lowest free slot.</summary>
        public Func<string, int> PickTarget { get; set; }

        // ---------- Events ----------
        /// <summary>(petId, slot) a pet claimed a piece and sets off (map view walks it there).</summary>
        public event Action<string, int> OnPickupStarted;
        /// <summary>(petId, slot, coins) a pet cleared a piece.</summary>
        public event Action<string, int, double> OnPickupDone;
        /// <summary>(petId, newLevel) level bought, or a new pet adopted (level 1).</summary>
        public event Action<string, int> OnLevelChanged;

        public PetSystem(IdleCore core, TrashSystem trash, ProfileSystem profile, PetState state)
        {
            this.core = core ?? throw new ArgumentNullException(nameof(core));
            this.trash = trash ?? throw new ArgumentNullException(nameof(trash));
            this.profile = profile ?? throw new ArgumentNullException(nameof(profile));
            core.OnLiveTick += Tick;
            trash.OnReset += DropWalks;                 // all slots changed (Reset, slot switch, test fill)
            trash.OnCleared += HandleTrashCleared;       // the Player / debug took a piece a pet was going for
            profile.OnBought += HandleBought;            // a pet bought in Profile starts at level 1
            ReplaceState(state);
        }

        /// <summary>Swap in a loaded / reset state (Reset, demo slot switch). Owned pets without an entry get level 1.</summary>
        public void ReplaceState(PetState state)
        {
            State = state ?? new PetState();
            State.pets ??= new List<PetLevel>();
            DropWalks();
            foreach (var c in ProfileSystem.Pets)
                if (Owns(c.id) && Find(c.id) == null) State.pets.Add(new PetLevel { id = c.id });
        }

        // =====================================================================
        // Queries
        // =====================================================================

        public bool Owns(string id)
        {
            if (id == null || id == NoPet) return false;
            var c = Array.Find(ProfileSystem.Pets, p => p.id == id);
            return c != null && profile.IsUnlocked(c);
        }

        /// <summary>Owned pets in catalog order (cat, dog, bird, turtle).</summary>
        public List<string> OwnedIds()
        {
            var ids = new List<string>();
            foreach (var c in ProfileSystem.Pets) if (Owns(c.id)) ids.Add(c.id);
            return ids;
        }

        public int OwnedCount => OwnedIds().Count;

        /// <summary>Level of a pet (0 = not owned).</summary>
        public int Level(string id) => Owns(id) ? Math.Max(1, Find(id)?.level ?? 1) : 0;

        /// <summary>Live game minutes per piece for this pet (infinity if not owned).</summary>
        public double MinutesPerPiece(string id) => Config.PetClearMinutesAt(Level(id));

        /// <summary>Price of the next level (owned pets only).</summary>
        public double NextLevelCost(string id) => Config.PetLevelCost(Level(id) + 1);

        /// <summary>Slot the pet is walking to, or -1.</summary>
        public int TargetOf(string id) => walks.TryGetValue(id, out var w) ? w.slot : -1;

        /// <summary>Work progress 0..1 toward the next piece.</summary>
        public double Progress01(string id)
        {
            var e = Find(id);
            double h = MinutesPerPiece(id) / 60.0;
            return e == null || double.IsInfinity(h) ? 0 : Math.Min(1, e.workHours / h);
        }

        private PetLevel Find(string id) => State.pets.Find(p => p.id == id);

        // =====================================================================
        // Levels
        // =====================================================================

        public enum LevelResult { Done, NotOwned, TooFewCoins }

        /// <summary>Trigger: tap on an owned pet in Profile > Pets. Spends the next level's price, level + 1.</summary>
        public LevelResult TryLevelUp(string id)
        {
            if (!Owns(id)) return LevelResult.NotOwned;
            var e = Find(id) ?? AddEntry(id);
            if (!core.TrySpend(Config.PetLevelCost(e.level + 1))) return LevelResult.TooFewCoins;
            e.level++;
            OnLevelChanged?.Invoke(id, e.level);
            return LevelResult.Done;
        }

        private PetLevel AddEntry(string id)
        {
            var e = new PetLevel { id = id };
            State.pets.Add(e);
            return e;
        }

        private void HandleBought(Cosmetic c)
        {
            if (c.kind != CosmeticKind.Pet || c.id == NoPet) return;
            if (Find(c.id) == null) AddEntry(c.id);
            OnLevelChanged?.Invoke(c.id, Level(c.id));
        }

        // =====================================================================
        // Work (live only)
        // =====================================================================

        /// <summary>
        /// Trigger: IdleCore.OnLiveTick (app in the foreground). Public for tests. Collects work progress for every owned
        /// pet, finishes walks that ran too long, and sends a pet with a full interval to a free piece.
        /// </summary>
        public void Tick(double realSeconds, double gameHours)
        {
            if (gameHours <= 0 && realSeconds <= 0) return;
            foreach (var e in State.pets)
            {
                if (!Owns(e.id)) continue;
                if (!walks.TryGetValue(e.id, out var w)) walks[e.id] = w = new Walk();

                // Walk in progress: the view reports the arrival; safety net after petMaxWalkSeconds.
                if (w.slot >= 0)
                {
                    w.seconds += realSeconds;
                    if (!trash.IsOccupied(w.slot)) { trash.Release(w.slot); w.slot = -1; }
                    else if (!HasWalker || w.seconds >= Config.petMaxWalkSeconds) CompletePickup(e.id);
                }

                double interval = MinutesPerPiece(e.id) / 60.0;
                e.workHours = Math.Min(interval, e.workHours + Math.Max(0, gameHours));
                if (w.slot >= 0 || e.workHours < interval - 1e-9) continue;

                // Full interval: claim a free piece (never one the Player or another pet is going for).
                int slot = PickTarget != null ? PickTarget(e.id) : trash.FirstFree();
                if (slot < 0 || !trash.TryReserve(slot, TrashClearer.Pet)) continue; // no trash: wait, ready
                e.workHours = 0;
                w.slot = slot;
                w.seconds = 0;
                OnPickupStarted?.Invoke(e.id, slot);
                if (!HasWalker) CompletePickup(e.id);
            }
        }

        /// <summary>
        /// Trigger: the map view's pet reached its piece (or the walk safety net). Clears it through TrashSystem.Clear
        /// (TrashClearer.Pet, pays trashCoinsPerUnit, resumes exploring if the island was full). Returns the coins.
        /// </summary>
        public double CompletePickup(string id)
        {
            if (!walks.TryGetValue(id, out var w) || w.slot < 0) return 0;
            int slot = w.slot;
            w.slot = -1;
            double coins = trash.Clear(slot, TrashClearer.Pet); // also releases the claim
            if (coins <= 0) { trash.Release(slot); return 0; }
            State.totalCleared++;
            OnPickupDone?.Invoke(id, slot, coins);
            return coins;
        }

        private void HandleTrashCleared(int slot, TrashClearer by)
        {
            if (by == TrashClearer.Pet) return;
            foreach (var w in walks.Values) if (w.slot == slot) w.slot = -1;
        }

        private void DropWalks()
        {
            foreach (var w in walks.Values) w.slot = -1;
        }
    }
}

using System;
using System.Collections.Generic;
using RayneoIdle.Idle;

namespace RayneoIdle.Profile
{
    /// <summary>Work progress of one owned pet (saved).</summary>
    [Serializable]
    public class PetLevel
    {
        public string id;
        /// <summary>
        /// Legacy per-pet level (save v5 / v6, P3-W7 first version). Since the 2026-12-06 review the level is the shared
        /// Pet upgrade (IdleState.petLevel); this field is only read by the v6 -> v7 migration.
        /// </summary>
        public int level = 1;
        /// <summary>Live game hours collected toward the next interval (0..interval; held full while the batch is not done).</summary>
        public double workHours;
        /// <summary>Pieces still to clear in the current interval's batch (0 = collecting work hours).</summary>
        public int piecesLeft;
    }

    /// <summary>Saved pet progress (SaveData.pets). Ownership stays in ProfileState.unlocked ("Pet:id"), the pet with the
    /// Player in ProfileState.pet, the Pet upgrade level in IdleState.petLevel.</summary>
    [Serializable]
    public class PetState
    {
        public List<PetLevel> pets = new List<PetLevel>();
        /// <summary>Lifetime pieces cleared by pets (QA / playtest logs).</summary>
        public int totalCleared;
    }

    /// <summary>
    /// Pets pick up trash (GDD 5.2; P3-W7, reworked by Yaxin's review decisions of 2026-12-06). Plain C#, owned by
    /// GameSession.
    ///
    /// Rules (numbers in IdleConfig, "Pets"; X and N are placeholders):
    /// - All four pets cost the same (looks only). Only ONE pet is with the Player: the one chosen in Profile > Pets
    ///   (ProfileState.pet; "No pet" allowed). Only that pet works and walks on the map; owned pets stay home.
    /// - Trigger (work): IdleCore.OnLiveTick = a live frame while the app is in the foreground. The pet collects live
    ///   game hours (x demo multiplier) up to one interval = petClearMinutes (X). A full interval gives a batch of
    ///   N = IdleConfig.PetPiecesAt(IdleState.petLevel) pieces ("N per X min"; the Pet upgrade on the map sidebar raises N).
    ///   The pet clears the batch one piece after the other: claim a free piece (TrashSystem.TryReserve: never one the
    ///   Player or another clearer is going for), the map view walks it there, on arrival (CompletePickup) the piece is
    ///   cleared and pays trashCoinsPerUnit, like a Player errand. When the batch is done the next interval starts.
    ///   No trash = the pet waits with its batch and goes as soon as a piece turns up.
    /// - Offline: launch / resume / gap / Demo "Skip" settles never fire OnLiveTick, so the pet clears nothing and
    ///   collects no progress while the app is closed (it sleeps); trash still fills the island in 24 h.
    /// - Switching pets keeps each pet's own progress; a walk of a pet that is sent home is dropped (claim released).
    /// - Without a map view (smoke test scene) or if the view never reports the arrival, the pickup completes at once /
    ///   after petMaxWalkSeconds of real time.
    /// </summary>
    public class PetSystem
    {
        private const string NoPet = "none";

        private readonly IdleCore core;
        private readonly TrashSystem trash;
        private readonly ProfileSystem profile;
        private IdleConfig Config => core.Config;

        public PetState State { get; private set; }

        /// <summary>Runtime walk of one pet (not saved: a reload starts with the pet beside the Player).</summary>
        private class Walk { public int slot = -1; public double seconds; }
        private readonly Dictionary<string, Walk> walks = new Dictionary<string, Walk>();
        private string lastActive;

        /// <summary>
        /// Set by the map view while it can draw the walk: pickups then wait for <see cref="CompletePickup"/>.
        /// False (no view, smoke test) = the piece is cleared the moment the pet claims it.
        /// </summary>
        public bool HasWalker { get; set; }

        /// <summary>Optional target picker from the map view (petId -> slot, e.g. the nearest free piece; -1 = none).
        /// Must return a free slot (TrashSystem.IsFree). Null = lowest free slot.</summary>
        public Func<string, int> PickTarget { get; set; }

        // ---------- Events ----------
        /// <summary>(petId, slot) the pet claimed a piece and sets off (map view walks it there).</summary>
        public event Action<string, int> OnPickupStarted;
        /// <summary>(petId, slot, coins) the pet cleared a piece.</summary>
        public event Action<string, int, double> OnPickupDone;
        /// <summary>(petId with the Player, or null) a pet was adopted or the pet with the Player changed. GameSession saves.</summary>
        public event Action<string> OnPetChanged;

        public PetSystem(IdleCore core, TrashSystem trash, ProfileSystem profile, PetState state)
        {
            this.core = core ?? throw new ArgumentNullException(nameof(core));
            this.trash = trash ?? throw new ArgumentNullException(nameof(trash));
            this.profile = profile ?? throw new ArgumentNullException(nameof(profile));
            core.OnLiveTick += Tick;
            trash.OnReset += DropWalks;                 // all slots changed (Reset, slot switch, test fill)
            trash.OnCleared += HandleTrashCleared;       // the Player / debug took a piece the pet was going for
            profile.OnBought += HandleBought;            // a pet adopted in Profile (BuyAndEquip also takes it along)
            profile.OnChanged += HandleProfileChanged;   // the pet with the Player may have changed
            ReplaceState(state);
        }

        /// <summary>Swap in a loaded / reset state (Reset, demo slot switch). Owned pets without an entry get one.</summary>
        public void ReplaceState(PetState state)
        {
            if (State != null) DropWalks(); // walks belong to the old state
            State = state ?? new PetState();
            State.pets ??= new List<PetLevel>();
            foreach (var c in ProfileSystem.Pets)
                if (Owns(c.id) && Find(c.id) == null) State.pets.Add(new PetLevel { id = c.id });
            lastActive = ActiveId;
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

        /// <summary>True once any pet is owned: the map sidebar then shows the Pet upgrade box.</summary>
        public bool AnyOwned => OwnedCount > 0;

        /// <summary>The pet with the Player (chosen in Profile and owned), or null ("No pet" / nothing owned).</summary>
        public string ActiveId
        {
            get
            {
                string id = profile.State.pet;
                return Owns(id) ? id : null;
            }
        }

        /// <summary>True if this pet is the one with the Player.</summary>
        public bool IsWithPlayer(string id) => id != null && id == ActiveId;

        /// <summary>Pet upgrade level (sidebar, shared by all pets).</summary>
        public int UpgradeLevel => core.State.petLevel;

        /// <summary>N: pieces per interval at the current Pet upgrade level.</summary>
        public int PiecesPerInterval => Config.PetPiecesAt(core.State.petLevel);

        /// <summary>X: live game minutes per interval (placeholder, IdleConfig.petClearMinutes).</summary>
        public double IntervalMinutes => Config.petClearMinutes;

        /// <summary>Slot the pet is walking to, or -1.</summary>
        public int TargetOf(string id) => walks.TryGetValue(id, out var w) ? w.slot : -1;

        /// <summary>Work progress 0..1 toward the next interval (held at 1 while a batch waits for trash).</summary>
        public double Progress01(string id)
        {
            var e = Find(id);
            if (e == null || !Owns(id)) return 0;
            double h = IntervalMinutes / 60.0;
            return h <= 0 ? 1 : Math.Min(1, e.workHours / h);
        }

        /// <summary>Pieces left in the pet's current batch (0 = collecting progress).</summary>
        public int PiecesLeft(string id) => Find(id)?.piecesLeft ?? 0;

        private PetLevel Find(string id) => State.pets.Find(p => p.id == id);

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
        }

        /// <summary>Trigger: Profile changed (equip / buy / state swap). Sends a pet that is no longer with the Player home.</summary>
        private void HandleProfileChanged()
        {
            string active = ActiveId;
            if (active == lastActive) return;
            foreach (var kv in walks)
                if (kv.Key != active && kv.Value.slot >= 0) { trash.Release(kv.Value.slot); kv.Value.slot = -1; }
            lastActive = active;
            if (active != null && Find(active) == null) AddEntry(active);
            OnPetChanged?.Invoke(active);
        }

        // =====================================================================
        // Work (live only)
        // =====================================================================

        /// <summary>
        /// Trigger: IdleCore.OnLiveTick (app in the foreground). Public for tests. Only the pet with the Player works:
        /// it collects progress, finishes a walk that ran too long, and with a batch to clear goes to a free piece.
        /// </summary>
        public void Tick(double realSeconds, double gameHours)
        {
            if (gameHours <= 0 && realSeconds <= 0) return;
            string id = ActiveId;
            if (id == null) return;
            var e = Find(id) ?? AddEntry(id);
            if (!walks.TryGetValue(id, out var w)) walks[id] = w = new Walk();

            // Walk in progress: the view reports the arrival; safety net after petMaxWalkSeconds.
            if (w.slot >= 0)
            {
                w.seconds += realSeconds;
                if (!trash.IsOccupied(w.slot)) { trash.Release(w.slot); w.slot = -1; }
                else if (!HasWalker || w.seconds >= Config.petMaxWalkSeconds) CompletePickup(id);
            }

            // Progress runs on while a batch is cleared (so the rate stays N per X min); a full interval with the last
            // batch done gives a new batch of N pieces. A batch still waiting (no trash) holds the progress at full.
            double interval = IntervalMinutes / 60.0;
            e.workHours += Math.Max(0, gameHours);
            if (e.piecesLeft <= 0 && e.workHours >= interval - 1e-9)
            {
                e.workHours = Math.Max(0, e.workHours - interval);
                e.piecesLeft = PiecesPerInterval;
            }
            if (e.workHours > interval) e.workHours = interval;
            // Batch: claim a free piece (never one the Player or another clearer is going for). With a map view the pet
            // walks to one piece at a time; without one every piece of the batch clears at once.
            while (e.piecesLeft > 0 && w.slot < 0)
            {
                int slot = PickTarget != null ? PickTarget(id) : trash.FirstFree();
                if (slot < 0 || !trash.TryReserve(slot, TrashClearer.Pet)) return; // no trash: wait with the batch
                e.piecesLeft--;
                w.slot = slot;
                w.seconds = 0;
                OnPickupStarted?.Invoke(id, slot);
                if (HasWalker) return;
                if (CompletePickup(id) <= 0) return; // nothing cleared (piece gone): try again next frame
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
            if (coins <= 0)
            {
                trash.Release(slot);
                var e = Find(id);
                if (e != null) e.piecesLeft++; // nothing cleared: the piece stays in the batch
                return 0;
            }
            State.totalCleared++;
            OnPickupDone?.Invoke(id, slot, coins);
            return coins;
        }

        private void HandleTrashCleared(int slot, TrashClearer by)
        {
            if (by == TrashClearer.Pet) return;
            foreach (var kv in walks)
            {
                if (kv.Value.slot != slot) continue;
                kv.Value.slot = -1;
                var e = Find(kv.Key);
                if (e != null) e.piecesLeft++; // the Player took it first: the pet still owes that piece
            }
        }

        private void DropWalks()
        {
            foreach (var kv in walks)
            {
                if (kv.Value.slot < 0) continue;
                kv.Value.slot = -1;
                var e = State?.pets?.Find(p => p.id == kv.Key);
                if (e != null) e.piecesLeft++;
            }
        }
    }
}

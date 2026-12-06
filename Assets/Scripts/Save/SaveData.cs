using System;
using RayneoIdle.Cards;
using RayneoIdle.Idle;

namespace RayneoIdle.Save
{
    /// <summary>
    /// One save slot (D10: MVP uses slot 0, Demo Mode uses its own slot). Saved as JSON with JsonUtility.
    /// Bump <see cref="CurrentVersion"/> when a field changes meaning, and migrate in SaveSystem.Load.
    /// Zone tags are not here: they live in the system To-do text (D3). Anchors have their own store.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        /// <summary>
        /// 1 = MVP / Prototype 2 (Coin Rate in Profile, 20-level cap). 2 = P3-W2: three uncapped upgrades on the map
        /// sidebar (idle.explorationLevel, idle.luckLevel added; the Coin Rate level is kept).
        /// 3 = P3-W5: manual + auto exploration (idle.autoExplore, idle.tripActive added; see SaveSystem.Migrate).
        /// 4 = P3-W6: buildings and ages (idle.age, idle.plots added; old saves start in the Wilderness Age, plots empty).
        /// 5 = P3-W7: pet levels (pets added; every pet an old save already owns starts at level 1).
        /// 6 = P3-W4: System-led onboarding. onboardingStep now holds an OnboardingSection (see SaveSystem.Migrate: a finished
        /// onboarding stays finished, an unfinished old one restarts the new flow); onboardingSeen, onboardingTrashCleared added.
        /// 7 =2026-12-06 review: one pet with the Player + the shared Pet upgrade (idle.petLevel; idle.autoExploreOff
        /// for the Auto ON / OFF switch). See SaveSystem.Migrate: the old per-pet levels become the Pet upgrade level.
        /// </summary>
        public const int CurrentVersion = 7;

        public int version = CurrentVersion;

        /// <summary>UTC ms of the last write (debug / QA only; income uses idle.lastCreditUtcMs).</summary>
        public long savedUtcMs;

        public IdleState idle = new IdleState();
        public CardCollectionState cards = new CardCollectionState();
        public Island.IslandState island = new Island.IslandState();

        /// <summary>
        /// System To-do timestamps already paid (W7). A todo pays once, even if it is set unfinished
        /// and finished again, or finished in the system app and seen again here.
        /// </summary>
        public System.Collections.Generic.List<long> rewardedTodoTimestamps = new System.Collections.Generic.List<long>();

        /// <summary>Anchor slot names (slot 1..3 = TodoZone Work / Bedroom / Kitchen). Used for the todo prefix (D3).</summary>
        public string[] zoneNames = { "Work", "Bedroom", "Kitchen" };

        /// <summary>
        /// Slot named by the player (any name confirmed in Anchors, even the default one). Device test 1: unnamed slots
        /// show only "Empty". Missing in older saves = all false; AnchorPanel then also counts a placed anchor or a
        /// non-default name as named (no version bump needed).
        /// </summary>
        public bool[] zoneNamed = new bool[3];

        /// <summary>Character looks and pet: equipped + bought (Profile tool).</summary>
        public Profile.ProfileState profile = new Profile.ProfileState();

        /// <summary>Trash on the island (P3-W1): occupied map slots + regrowth progress. Missing in old saves = empty island.</summary>
        public TrashState trash = new TrashState();

        /// <summary>Pet levels + work progress (P3-W7, save v5). Which pets are owned stays in profile.unlocked.</summary>
        public Profile.PetState pets = new Profile.PetState();

        /// <summary>Pomodoro timer (running phase, end time, cycle), so it survives pause / restart.</summary>
        public Pomodoro.PomodoroState pomodoro = new Pomodoro.PomodoroState();

        // ---------- Onboarding (P3-W4 System-led onboarding; W11 before save v6) ----------
        public bool onboardingDone;
        /// <summary>
        /// Section of the onboarding reached (Onboarding.OnboardingSection as int, append-only), so a kill mid-onboarding
        /// resumes at the start of that section with the System's welcome-back line (P3-D7).
        /// </summary>
        public int onboardingStep;
        /// <summary>The first opening line was shown (a relaunch after that is a resume, not a first start).</summary>
        public bool onboardingSeen;
        /// <summary>Trash pieces the Player cleared in the "clear 3 pieces" step (kept across a resume).</summary>
        public int onboardingTrashCleared;
        public bool tutorialChestOpened;
    }
}
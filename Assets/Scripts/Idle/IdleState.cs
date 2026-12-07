using System;

namespace RayneoIdle.Idle
{
    /// <summary>
    /// Everything IdleCore needs to resume. Plain public fields so JsonUtility can save it (W2).
    /// Coins are a double (D4): fractions are kept so a 10 s away settle is not lost.
    /// </summary>
    [Serializable]
    public class IdleState
    {
        public double coins;

        /// <summary>0 = not upgraded. Coins per hour = base + bonus * level. No cap (P3-W2).</summary>
        public int coinRateLevel;

        /// <summary>Exploration upgrade level (P3-W2): chest discovery time x 0.92 per level. Missing in old saves = 0.</summary>
        public int explorationLevel;

        /// <summary>Luck upgrade level (P3-W2): chest coin weight x 0.95 per level. Missing in old saves = 0.</summary>
        public int luckLevel;

        /// <summary>
        /// Pet upgrade level (review decision 2026-12-06, save v7): the pet with the Player clears
        /// IdleConfig.PetPiecesAt(level) pieces per interval. Shared by all pets (one pet at a time). Old saves: see
        /// SaveSystem.Migrate (v6 -> v7 maps the old per-pet levels).
        /// </summary>
        public int petLevel;

        // ---------- Buildings and ages (P3-W6, GDD 6.3) ----------
        /// <summary>Age of the island: 0 Wilderness, 1 Stone, 2 Iron, 3 Gunpowder, 4 Cyber-Interstellar. Missing in old saves = 0.</summary>
        public int age;

        /// <summary>
        /// What stands on each of the 3 building plots, as (age of the building + 1); 0 = empty plot. Index 0 = plot 1
        /// (passive coins), 1 = plot 2 (exploration), 2 = plot 3 (real-work coins). Stored +1 so a missing field / a new
        /// state reads as "empty". Read through BuildingSystem / IdleCore.PlotAge, which also handle null or short arrays.
        /// </summary>
        public int[] plots = new int[3];

        // ---------- Island search ----------
        /// <summary>
        /// False until onboarding ends; then exploring is open (manual trips, or the automatic search once
        /// <see cref="autoExplore"/> is owned).
        /// </summary>
        public bool chestSearchActive;

        /// <summary>
        /// Auto exploration owned (P3-W5, GDD 5.1: one-time purchase, 1,000 coins). False = manual exploration: the
        /// Player searches only while a trip the player started is running. Old saves: see SaveSystem.Migrate (v3).
        /// </summary>
        public bool autoExplore;

        /// <summary>
        /// Auto exploration switched OFF by the player (review decision 2026-12-06: once bought, the Auto column on the
        /// map toggles it ON / OFF; OFF = manual trips). Stored as "off" so saves without the field (bought before the
        /// toggle existed) load as ON. Ignored while <see cref="autoExplore"/> is not owned.
        /// </summary>
        public bool autoExploreOff;

        /// <summary>
        /// Old manual trip flag (P3-W5, before exploration income 2026-12-06). No longer used: a manual tap is one search,
        /// paid at once, and the chest timer runs on its own. Kept so old saves load; always cleared on load.
        /// </summary>
        public bool tripActive;

        /// <summary>Fraction of a coin left over from searches (coins are credited whole; "+N" shows what was paid).</summary>
        public double searchCoinCarry;

        /// <summary>Game hours since the last automatic search (0..autoSearchSeconds / 3600), live only.</summary>
        public double autoSearchHours;

        /// <summary>Chests found and waiting to be opened (0..chestSlots).</summary>
        public int chestsWaiting;

        /// <summary>Game hours searched toward the next chest (0..chestDiscoveryHours).</summary>
        public double chestSearchHours;

        // ---------- Time ----------
        /// <summary>UTC ms of the last time income was credited. 0 = never (fresh save).</summary>
        public long lastCreditUtcMs;

        // ---------- Lifetime stats (QA / playtest logs) ----------
        public double totalCoinsEarned;
        public int totalChestsFound;
        public int totalTodosRewarded;
    }
}

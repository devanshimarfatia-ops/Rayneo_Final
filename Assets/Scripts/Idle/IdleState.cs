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
        /// Manual trip running (P3-W5): the player sent the Player to a chest area; the search runs until that one chest
        /// is found, then the Player waits for the next tap. Ignored while <see cref="autoExplore"/> is owned.
        /// </summary>
        public bool tripActive;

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

using System;

namespace RayneoIdle.Idle
{
    /// <summary>
    /// Economy numbers for the idle loop. Defaults = MVP column of the economy workbook
    /// (Economy.xlsx, sheet Params, "MVP value"). Change numbers there first, then copy here.
    /// Plain serializable class so it can be edited on a MonoBehaviour / ScriptableObject in the Inspector.
    /// </summary>
    [Serializable]
    public class IdleConfig
    {
        // ---------- Exploration income (Yaxin 2026-12-06; Economy.xlsx Params rows 123-127, Long Run col BC) ----------
        // Exploring IS the income. One search pays searchCoins x (1 + coinRateSearchBonusPerLevel x Coin Rate level)
        // x (1 + plot 1 building bonus); the same for a manual tap and an automatic search.
        // - Manual: one tap on an explore area = one search, paid at once (no cooldown, no daily cap).
        // - Auto exploration: one search every autoSearchSeconds (36 s = 100 coins/h at base). It is the passive income:
        //   without auto (not bought or switched OFF) there is no idle income and no offline coins.

        /// <summary>Coins of one search at Coin Rate level 0, no building (V2_Search_Coins = 1).</summary>
        public double searchCoins = 1;

        /// <summary>Coin rate: +this x searchCoins per level (0.1 = +10% per search per level; Lv 10 = 2x).</summary>
        public double coinRateSearchBonusPerLevel = 0.1;

        /// <summary>Game seconds between two automatic searches (V2_Auto_Search_Sec = 36 -> 100 searches per hour).</summary>
        public double autoSearchSeconds = 36;

        /// <summary>Length of the Player's search action after a manual tap, real seconds (V2_Manual_Search_Sec = 1.5).
        /// Only the animation: the coins are paid at the tap.</summary>
        public double manualSearchSeconds = 1.5;

        /// <summary>Real time away that is still paid, in hours (offline and pause settle both use it). Offline coins =
        /// auto rate x min(away, offlineCapHours), only while auto exploration is owned AND ON.</summary>
        public double offlineCapHours = 24;

        // ---------- Player upgrades (P3-W2, GDD 6.2; economy v2 = Economy.xlsx Params rows 77+, Economy Design tab 4) ----------
        // Three upgrades on the map's right sidebar: coin rate, exploration, luck. NO level cap.
        // Cost of level L (1-based) = ROUND(baseCost * growth^(L-1), -1): exponential cost, even effect per level,
        // so every level pays back more slowly (soft cap). Exploration and luck never change the passive rate.

        /// <summary>Upgrade prices are rounded to the nearest multiple of this (Excel ROUND(x, -1)).</summary>
        public double upgradeCostRounding = 10;

        /// <summary>Coin rate level 1 price (v2: 500 = 5 h of base passive; the tutorial pays for it, P3-D3).</summary>
        public double coinRateBaseCost = 500;
        public double coinRateCostGrowth = 1.45;

        /// <summary>Exploration level 1 price.</summary>
        public double explorationBaseCost = 800;
        public double explorationCostGrowth = 1.5;
        /// <summary>Exploration effect: chest discovery time x this per level (5 h -> 4.6 h -> 4.23 h ...; never 0).</summary>
        public double explorationTimeFactorPerLevel = 0.92;

        /// <summary>Luck level 1 price.</summary>
        public double luckBaseCost = 1000;
        public double luckCostGrowth = 1.6;

        // ---------- Cheap early levels (device test 1, Yaxin 2026-12-06: "first upgrades cheaper, early levels ramp up slowly") ----------
        // PLACEHOLDER until the economy re-tune (Economy.xlsx still has the plain curve). Level L <= table length costs
        // table[L-1]; the last entry equals the base cost, and from there the old curve continues one level later:
        // level L > n costs ROUND(baseCost x growth^(L-n), -1) (coin rate: ... 220, 500, 730, 1,050 ...).
        // Empty table = the plain curve from level 1 (base x growth^(L-1)). Effects per level are unchanged.
        // P3-D3 still holds: the tutorial (chest 500 + duplicate 50 + trash 15) pays level 1 and several more.
        /// <summary>Coin rate prices of levels 1..5 (placeholder): 15 / 40 / 100 / 220 / 500, then x1.45 per level.</summary>
        public double[] coinRateEarlyCosts = { 15, 40, 100, 220, 500 };
        /// <summary>Exploration prices of levels 1..5 (placeholder, coin rate table x1.6 rounded): 20 / 60 / 160 / 350 / 800, then x1.5.</summary>
        public double[] explorationEarlyCosts = { 20, 60, 160, 350, 800 };
        /// <summary>Luck prices of levels 1..5 (placeholder, coin rate table x2): 30 / 80 / 200 / 440 / 1,000, then x1.6.</summary>
        public double[] luckEarlyCosts = { 30, 80, 200, 440, 1000 };
        /// <summary>
        /// Luck effect: the "coins" chest slot weight x this per level (never 0, so the worst chest is still 3 coin
        /// rewards). The freed weight goes to cards and packs (luckFreedToCardShare to cards, the rest to packs).
        /// </summary>
        public double luckCoinWeightFactorPerLevel = 0.95;
        /// <summary>Share of the weight freed by luck that goes to the card slot (v2: 80% cards, 20% packs).</summary>
        public double luckFreedToCardShare = 0.8;

        // ---------- To-do ----------
        /// <summary>Coins for finishing one To-do.</summary>
        public double todoReward = 320;

        // ---------- Pomodoro (focus timer tool, Phase 2 Scope P7 / P8, decided 2026-11-30) ----------
        // Default preset: 25 min focus / 5 min break, 15 min long break after every 4 focus sessions.
        /// <summary>Minutes of one focus session (default preset).</summary>
        public double pomodoroFocusMinutes = 25;
        /// <summary>Minutes of the break after a focus session (default preset).</summary>
        public double pomodoroShortBreakMinutes = 5;
        /// <summary>Minutes of the long break (both presets).</summary>
        public double pomodoroLongBreakMinutes = 15;
        /// <summary>Default preset: a long break after every N finished focus sessions.</summary>
        public int pomodoroSessionsPerLongBreak = 4;

        // "Long focus" preset (Settings): 50 min focus / 10 min break, long break after every 2 (same 100-min cycle).
        public double pomodoroLongFocusMinutes = 50;
        public double pomodoroLongFocusBreakMinutes = 10;
        public int pomodoroLongFocusSessionsPerLongBreak = 2;

        /// <summary>True: the break starts by itself when a focus session ends.</summary>
        public bool pomodoroAutoStartBreak = true;

        /// <summary>
        /// Coins per active focus minute (GDD 3.3 / Economy tab rule, unchanged from the full design):
        /// 25 min = 600 coins (6 h of base passive), 50 min = 1,200. Pauses do not count.
        /// </summary>
        public double pomodoroCoinsPerFocusMinute = 24;

        /// <summary>
        /// Early end (Stop during focus, or a real app exit): paid pro rata only when at least this share of the
        /// focus session was active. Below it: no coins, and the Stop button warns first.
        /// </summary>
        public double pomodoroMinActiveShare = 0.3;

        /// <summary>
        /// Rewarded focus minutes per local calendar day (= one 100-min cycle, max 2,400 coins). After that the
        /// timer still works but pays nothing. Guards against leaving the timer running without focusing.
        /// </summary>
        public double pomodoroDailyRewardMinutes = 100;

        /// <summary>
        /// Demo slot: phase lengths are divided by the demo multiplier, capped at this speed
        /// (60x: a 25-min focus takes 25 s; 1800x would make it 1 s). Rewards stay per configured minute.
        /// </summary>
        public double pomodoroMaxDemoSpeed = 60;

        // ---------- Trash (P3-W1, GDD 5.2; Economy tab: 48 a day, 5 coins each) ----------
        /// <summary>
        /// Coins per trash piece cleared (a 4-piece pile pays 4x), whoever clears it (player or pet).
        /// 48 trash a day (one per 30 min) x 5 = 240 coins, about 2.4 h of base passive income.
        /// </summary>
        public double trashCoinsPerUnit = 5;

        /// <summary>
        /// Regrowth trigger: one piece of trash turns up per this many game hours (0.5 = 30 min), live and offline.
        /// Live time counts x the demo multiplier; offline / pause time counts 1x, capped at offlineCapHours.
        /// </summary>
        public double trashGrowHours = 0.5;

        /// <summary>
        /// Full island = this many pieces (48 = 24 h x 2 per hour = the offline cap made visible). At this count
        /// regrowth stops and exploring (chest search) pauses until one piece is cleared. Max 63 (slots fit in a long).
        /// </summary>
        public int trashCapacity = 48;

        /// <summary>
        /// Pieces on the island when the onboarding opening starts (P3-D4: 48, exploring resumes after the first 3).
        /// Used by the System-led onboarding (P3-W4); a fresh save before that starts with an empty island.
        /// </summary>
        public int trashStartPieces = 48;

        // ---------- Pets (P3-W7, GDD 5.2; review decision 2026-12-06) ----------
        // Pets are the automatic trash clearing. All four pets cost the same (ProfileSystem.Pets: 1,500 each, looks only)
        // and only ONE pet is with the Player at a time (Profile > Pets: choose it, or "No pet"); only that pet walks on
        // the map and clears trash. Once any pet is owned, the map sidebar shows a fourth upgrade box "Pet" that raises
        // the NUMBER of pieces the pet clears per interval ("1 per X min" -> "N per X min"). Pets work ONLY while the app
        // is open (live ticks, x demo multiplier); offline / pause settles never move them (they sleep), so a day away
        // still fills the island.
        // PLACEHOLDERS (Yaxin 2026-12-06: "X, N use placeholder values first"): petClearMinutes, petPiecesPerLevel and
        // the Pet upgrade price formula below are not tuned yet; change them once the economy sheet has the new pet design.

        /// <summary>PLACEHOLDER X: minutes of live game time per clearing interval (60 = the old level-1 pet).</summary>
        public double petClearMinutes = 60;

        /// <summary>Pieces the pet clears per interval at Pet upgrade level 0 (N at level 0).</summary>
        public int petPiecesBase = 1;

        /// <summary>PLACEHOLDER step: extra pieces per interval for each Pet upgrade level (N = 1 + 1 x level).</summary>
        public int petPiecesPerLevel = 1;

        /// <summary>PLACEHOLDER price of Pet upgrade level 1; level L costs ROUND(500 x 1.5^(L-1), -1) like the other upgrades.</summary>
        public double petUpgradeBaseCost = 500;
        public double petUpgradeCostGrowth = 1.5;

        /// <summary>
        /// Safety net for the map walk (real seconds): if the map view never reports that a pet reached its piece
        /// (view hidden or missing), the pickup completes on its own after this long.
        /// </summary>
        public double petMaxWalkSeconds = 10;

        /// <summary>N = pieces per interval at a Pet upgrade level (petPiecesBase + petPiecesPerLevel x level).</summary>
        public int PetPiecesAt(int petLevel) => Math.Max(1, petPiecesBase + petPiecesPerLevel * Math.Max(0, petLevel));

        // ---------- Chests (island search) ----------
        /// <summary>Max chests waiting on the island (one per chest area). Search stops when all are full.</summary>
        public int chestSlots = 3;

        /// <summary>Game hours of searching to find one chest.</summary>
        public double chestDiscoveryHours = 5;

        /// <summary>Rewards rolled per chest.</summary>
        public int rewardsPerChest = 3;

        /// <summary>
        /// Roll weights per reward slot at luck 0: coins / one card / blind pack (percent, any scale).
        /// P3-W5: economy v2 (GDD 5.1, Economy Design tab 4) 70 / 25 / 5 (MVP was 73 / 22 / 5). The luck upgrade then
        /// shifts weight from coins to cards and packs (ChestSlotWeightsAt).
        /// </summary>
        public double slotWeightCoins = 70;
        public double slotWeightCard = 25;
        public double slotWeightPack = 5;

        /// <summary>Coins for a "coins" reward slot: FIXED 150 (v2; worst chest = 3 x 150 = 450; MVP was 100). Exploration
        /// income comes from searches (searchCoins), not from chests; the tutorial chest pays tutorialChestCoins (500).</summary>
        public double chestCoinReward = 150;

        // ---------- Exploration (P3-W5, GDD 5.1) ----------
        /// <summary>
        /// One-time price of auto exploration (GDD 5.1 / Economy Design tab 4: 1,000 coins, bought on day 1). Before it,
        /// every search is a manual tap on an explore area; after it (and while switched ON) the Player searches on its
        /// own every autoSearchSeconds, also offline (= the idle income). A manual and an automatic search pay the same.
        /// Chests have their own timer (5 h x 0.92^exploration level, plot 2 bonus), the same with or without auto: it runs
        /// while the app is open, and while it is closed only with auto ON. Taps do not speed it up.
        /// </summary>
        public double autoExploreCost = 1000;

        // ---------- Buildings and ages (P3-W6, GDD 6.3; Economy.xlsx Params rows 110-121, Long Run AO:BB) ----------
        // Five ages: Wilderness, Stone, Iron, Gunpowder, Cyber-Interstellar (index 0..4). Each age has three buildings on
        // fixed plots, one bonus kind per plot in every age: plot 1 passive coins, plot 2 exploration (chests found),
        // plot 3 real-work coins (to-dos and Pomodoro). A new age's building replaces the old one on its plot; its bonus
        // replaces the old bonus (always higher, so a new building never lowers a bonus, P3-D6).

        /// <summary>Price of one building per age (index = age): 500 / 2,500 / 3,500 / 5,000 / 8,000.</summary>
        public double[] buildingCosts = { 500, 2500, 3500, 5000, 8000 };

        /// <summary>Bonus of one building per age (index = age): +5% / 8% / 10% / 12% / 15% on its plot's kind.</summary>
        public double[] buildingBonuses = { 0.05, 0.08, 0.10, 0.12, 0.15 };

        /// <summary>
        /// Landmark prices (index = current age): buying landmark i moves the island from age i to age i+1 and unlocks
        /// that age's buildings. Stone 8,000 / Iron 30,000 / Gunpowder 45,000 / Cyber-Interstellar 70,000. The last age
        /// (index = landmarkCosts.Length) has no landmark.
        /// </summary>
        public double[] landmarkCosts = { 8000, 30000, 45000, 70000 };

        /// <summary>Number of ages (= landmarks + 1).</summary>
        public int AgeCount => landmarkCosts.Length + 1;

        /// <summary>Price of a building of an age (clamped to the table).</summary>
        public double BuildingCost(int age) => buildingCosts[Math.Max(0, Math.Min(age, buildingCosts.Length - 1))];

        /// <summary>Bonus (0.05 = +5%) of a building of an age; age &lt; 0 (empty plot) = 0.</summary>
        public double BuildingBonus(int age) => age < 0 ? 0 : buildingBonuses[Math.Min(age, buildingBonuses.Length - 1)];

        /// <summary>Price of the landmark that leaves an age; +infinity in the last age (nothing to buy).</summary>
        public double LandmarkCost(int age) => age >= 0 && age < landmarkCosts.Length ? landmarkCosts[age] : double.PositiveInfinity;

        // ---------- Tutorial chest (onboarding only, fixed contents) ----------
        public double tutorialChestCoins = 500;

        /// <summary>
        /// Real seconds the tutorial chest search takes (fixed onboarding delay, not the 5 h discovery time,
        /// not affected by Demo Mode). P3-W4: 6 s ("the bar fills in a few seconds, a short tutorial-only time").
        /// </summary>
        public double tutorialChestSearchSeconds = 6;

        // ---------- Cards ----------
        /// <summary>Cards in one blind pack.</summary>
        public int packSize = 5;

        /// <summary>
        /// Shop price of one blind pack (full-design value; the MVP draft had no shop, added after device test 4).
        /// Rule "packs never pay for packs": 5 Special duplicates (1,250) stay below this.
        /// </summary>
        public double packPrice = 3000;

        /// <summary>
        /// Rarity weights per card draw: Common / Treasured / Special (percent). Economy v2 (Economy Design tab 4,
        /// review decision 2026-12-06): 72 / 21 / 7 for the 54-card pool (18 per set); MVP was 60 / 30 / 10.
        /// </summary>
        public double rarityWeightCommon = 72;
        public double rarityWeightTreasured = 21;
        public double rarityWeightSpecial = 7;

        /// <summary>
        /// Special pity trigger: after this many draws in a row without a NEW Special, the next draw is a Special the
        /// player lacks (v2: 70; MVP was 25). No pity once every Special is owned.
        /// </summary>
        public int specialPityDraws = 70;

        /// <summary>Coins for a duplicate card: Common / Treasured / Special.</summary>
        public double duplicateCoinsCommon = 50;
        public double duplicateCoinsTreasured = 100;
        public double duplicateCoinsSpecial = 250;

        // ---------- Demo Mode (9.2b) ----------
        /// <summary>Income multipliers per demo tier (passive coins + chest search only, never time itself).</summary>
        public double[] demoIncomeMultipliers = { 1, 60, 1800 };

        /// <summary>Character animation speed per demo tier (capped so it stays readable).</summary>
        public double[] demoAnimationSpeeds = { 1, 2, 3 };

        // ---------- Derived values ----------
        /// <summary>Coins of one search at a Coin Rate level (no building bonus): searchCoins x (1 + 0.1 x level).</summary>
        public double SearchCoinsAt(int coinRateLevel) => searchCoins * (1 + coinRateSearchBonusPerLevel * Math.Max(0, coinRateLevel));

        /// <summary>Auto exploration income per game hour at a Coin Rate level (no building bonus): one search every
        /// autoSearchSeconds -> 100/h at level 0, +10/h per level (the old passive numbers).</summary>
        public double CoinsPerHourAt(int coinRateLevel) => SearchCoinsAt(coinRateLevel) * 3600.0 / autoSearchSeconds;

        /// <summary>
        /// Price of level <paramref name="level"/> (1-based) of an upgrade. No cap: every level has a price.
        /// Levels inside the early table (coinRateEarlyCosts ...) cost the table entry; after it the curve
        /// ROUND(base x growth^(L-n), -1) continues (n = table length; no table: n = 1, the plain v2 curve).
        /// Coin rate 15 / 40 / 100 / 220 / 500 / 730 / 1,050, exploration 20 / 60 / 160 / 350 / 800 / 1,200,
        /// luck 30 / 80 / 200 / 440 / 1,000 / 1,600 ...; Pet (no table) 500 / 750 / 1,130.
        /// </summary>
        public double UpgradeCost(UpgradeKind kind, int level)
        {
            double baseCost, growth;
            double[] early;
            switch (kind)
            {
                case UpgradeKind.Exploration: baseCost = explorationBaseCost; growth = explorationCostGrowth; early = explorationEarlyCosts; break;
                case UpgradeKind.Luck: baseCost = luckBaseCost; growth = luckCostGrowth; early = luckEarlyCosts; break;
                case UpgradeKind.Pet: baseCost = petUpgradeBaseCost; growth = petUpgradeCostGrowth; early = null; break; // placeholder
                default: baseCost = coinRateBaseCost; growth = coinRateCostGrowth; early = coinRateEarlyCosts; break;
            }
            level = Math.Max(1, level);
            int n = early != null && early.Length > 0 ? early.Length : 1;
            if (early != null && level <= early.Length) return early[level - 1];
            double raw = baseCost * Math.Pow(growth, level - n);
            return Math.Round(raw / upgradeCostRounding, MidpointRounding.AwayFromZero) * upgradeCostRounding;
        }

        /// <summary>Cost to buy Coin Rate level <paramref name="level"/> (1-based): the early table, then ROUND(500*1.45^(L-5), -1).</summary>
        public double CoinRateCost(int level) => UpgradeCost(UpgradeKind.CoinRate, level);

        /// <summary>Game hours of searching to find one chest at an exploration level (5 h x 0.92^L, never 0).</summary>
        public double ChestDiscoveryHoursAt(int explorationLevel) =>
            chestDiscoveryHours * Math.Pow(explorationTimeFactorPerLevel, Math.Max(0, explorationLevel));

        /// <summary>
        /// Chest slot roll weights at a luck level: coin weight x 0.95^L, the freed weight split between cards
        /// (luckFreedToCardShare) and packs. The total stays the same. Luck 0 = slotWeightCoins / Card / Pack.
        /// </summary>
        public ChestSlotWeights ChestSlotWeightsAt(int luckLevel)
        {
            double coins = slotWeightCoins * Math.Pow(luckCoinWeightFactorPerLevel, Math.Max(0, luckLevel));
            double freed = slotWeightCoins - coins;
            return new ChestSlotWeights(coins, slotWeightCard + freed * luckFreedToCardShare,
                slotWeightPack + freed * (1 - luckFreedToCardShare));
        }
    }

    /// <summary>
    /// Upgrades on the map's right sidebar (P3-W2, GDD 6.2). Order = sidebar order, top first. Pet (review decision
    /// 2026-12-06) = more trash pieces per pet interval; its box shows only once a pet is owned.
    /// </summary>
    public enum UpgradeKind { CoinRate = 0, Exploration = 1, Luck = 2, Pet = 3 }

    /// <summary>Roll weights of one chest reward slot (any scale): coins / one card / blind pack.</summary>
    public readonly struct ChestSlotWeights
    {
        public readonly double coins, card, pack;
        public ChestSlotWeights(double coins, double card, double pack) { this.coins = coins; this.card = card; this.pack = pack; }
        public double Total => coins + card + pack;
        public override string ToString() => $"{coins:0.##} / {card:0.##} / {pack:0.##}";
    }
}

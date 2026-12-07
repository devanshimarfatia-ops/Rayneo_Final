using System;

namespace RayneoIdle.Idle
{
    /// <summary>Why coins were added. HUD / logs can show different feedback per source.</summary>
    public enum CoinSource { Passive, Settle, Todo, Chest, Duplicate, Tutorial, Debug, Trash, Pomodoro }

    /// <summary>Why a settle ran (D4).</summary>
    public enum SettleReason
    {
        /// <summary>App start after a real exit (close / system kill): HUD shows the settle toast.</summary>
        Launch,
        /// <summary>Back from a pause (startTodo, screen off, glasses off): credited silently, no toast.</summary>
        Resume,
        /// <summary>Gap between two ticks was too long to be a frame (hitch / missed pause event).</summary>
        Gap,
        /// <summary>Demo "Skip offline N hours".</summary>
        DemoSkip,
    }

    /// <summary>
    /// W1 IdleCore: coins, passive income, Player upgrades (coin rate, exploration, luck), chest search, rewards, events.
    /// Plain C#: no Unity, no RayNeo SDK. All time comes from <see cref="IGameClock"/> (D9).
    ///
    /// Time rules:
    /// - Tick() runs every frame while the app is live. It pays real elapsed time x demo multiplier.
    /// - Settle() runs at launch and on resume. It pays real elapsed time at 1x, capped at offlineCapHours.
    ///   Demo multiplier never applies to time the app was not running (9.2b).
    /// - Elapsed time below 0 (system clock set back) counts as 0.
    /// </summary>
    public class IdleCore
    {
        /// <summary>
        /// Trigger for an automatic settle inside Tick(): if more than this many real seconds passed since the
        /// last credit, the gap is treated as a pause (1x, capped) instead of a live frame (x multiplier).
        /// Protects demo mode from paying 1800x for a pause whose OnApplicationPause event was missed.
        /// </summary>
        public const double MaxLiveTickGapSeconds = 2.0;

        /// <summary>Floating-point tolerance for "search reached the discovery time" (about 4 ms of game time).</summary>
        private const double SearchEpsilonHours = 1e-6;

        public IdleConfig Config { get; }
        public IdleState State { get; private set; }
        public IGameClock Clock { get; }

        /// <summary>Demo tier index into Config.demoIncomeMultipliers (0 = 1x). Not saved in the real slot.</summary>
        public int DemoTier { get; private set; }

        public double DemoMultiplier => Config.demoIncomeMultipliers[DemoTier];
        public double AnimationSpeed => Config.demoAnimationSpeeds[DemoTier];

        /// <summary>
        /// Coins of one search right now (exploration income, 2026-12-06): searchCoins x (1 + 0.1 x Coin Rate level)
        /// x (1 + plot 1 building bonus, P3-W6; the old passive bonus). The same for a manual tap and an automatic search.
        /// </summary>
        public double SearchCoins => Config.SearchCoinsAt(State.coinRateLevel) * (1 + PassiveBonus);

        /// <summary>Auto exploration rate per game hour (one search every autoSearchSeconds: 100/h at base), whether or not
        /// auto is owned / ON. Use <see cref="IdleCoinsPerHour"/> for what is actually paid.</summary>
        public double CoinsPerHour => SearchCoins * 3600.0 / Config.autoSearchSeconds;

        /// <summary>Idle income paid now (live and offline): CoinsPerHour while auto exploration is owned AND ON, else 0.</summary>
        public double IdleCoinsPerHour => AutoExplore ? CoinsPerHour : 0;
        public double NextCoinRateCost => NextUpgradeCost(UpgradeKind.CoinRate);
        public bool CanBuyCoinRate => CanBuyUpgrade(UpgradeKind.CoinRate);

        /// <summary>
        /// Game hours of searching per chest at the current exploration level (P3-W2: 5 h x 0.92^level).
        /// P3-W6: the plot 2 building finds (1 + bonus) times as many chests, so the time is divided by (1 + bonus).
        /// </summary>
        public double ChestDiscoveryHours => Config.ChestDiscoveryHoursAt(State.explorationLevel) / (1 + ExplorationBonus);

        /// <summary>
        /// Chest reward slot weights at the current luck level (P3-W2 hook): coins x 0.95^level, freed weight to
        /// cards / packs. CardSystem.OpenChest rolls with these; P3-W5 finishes the chest contents shift on top.
        /// </summary>
        public ChestSlotWeights ChestSlotWeights => Config.ChestSlotWeightsAt(State.luckLevel);

        public bool ChestSlotsFull => State.chestsWaiting >= Config.chestSlots;

        // ---------- Buildings (P3-W6, GDD 6.3): one bonus per plot; bought through BuildingSystem ----------
        /// <summary>Number of building plots (plot 1 passive coins, plot 2 exploration, plot 3 real-work coins).</summary>
        public const int PlotCount = 3;
        public const int PlotPassive = 0, PlotExploration = 1, PlotWork = 2;

        /// <summary>Age of the building on a plot (0 = Wilderness ...), -1 = empty plot.</summary>
        public int PlotAge(int plot)
        {
            var p = State.plots;
            return p == null || plot < 0 || plot >= p.Length ? -1 : p[plot] - 1;
        }

        /// <summary>Bonus of the building on a plot (0.05 = +5%), 0 when empty.</summary>
        public double PlotBonus(int plot) => Config.BuildingBonus(PlotAge(plot));

        /// <summary>Plot 1 bonus: passive coins x (1 + this).</summary>
        public double PassiveBonus => PlotBonus(PlotPassive);
        /// <summary>Plot 2 bonus: chests found x (1 + this) (discovery time / (1 + this)).</summary>
        public double ExplorationBonus => PlotBonus(PlotExploration);
        /// <summary>Plot 3 bonus: to-do and Pomodoro coins x (1 + this).</summary>
        public double WorkBonus => PlotBonus(PlotWork);

        // ---------- Exploration (P3-W5, GDD 5.1) ----------
        /// <summary>
        /// Auto exploration running: owned (one-time purchase) AND switched ON in the Auto column (review decision
        /// 2026-12-06). True = one search every autoSearchSeconds, also offline (the idle income). False = manual: each
        /// search is a tap, and there is no idle or offline income.
        /// </summary>
        public bool AutoExplore => State.autoExplore && !State.autoExploreOff;

        /// <summary>Auto exploration bought (the Auto column then toggles it instead of showing the price).</summary>
        public bool AutoExploreOwned => State.autoExplore;

        /// <summary>
        /// True while the chest timer can run: exploring is open (onboarding done) and a chest area is still free. The
        /// chest timer is its own clock (exploration income 2026-12-06): while the app is open it runs with or without
        /// auto exploration; while the app is closed (offline / pause settles) it runs only with auto ON (see
        /// AdvanceGameHours). Trash pauses (full island, errands) are applied on top of this.
        /// </summary>
        public bool SearchRunning => State.chestSearchActive && !ChestSlotsFull;

        /// <summary>
        /// Trigger for the "Tap a ?" prompt: exploring open, auto exploration not ON and the island not full of trash.
        /// While this is true the map shows the free areas as "?" and each tap there is one paid search.
        /// </summary>
        public bool CanManualSearch => CheckManualSearch() == ManualSearch.Paid;

        /// <summary>Price of auto exploration (one time).</summary>
        public double AutoExploreCost => Config.autoExploreCost;
        public bool CanBuyAutoExplore => !State.autoExplore && State.coins >= Config.autoExploreCost;

        /// <summary>
        /// Trigger: true while the explorer runs an errand (clearing trash the player tapped). Live chest search
        /// stops meanwhile (trash has priority over exploring); passive coins and offline / pause settles are not
        /// affected. Not saved.
        /// </summary>
        public bool SearchPaused { get; set; }

        /// <summary>
        /// Trash on the island (P3-W1). Set by GameSession after construction; null = no trash (tests, aim scene).
        /// Every credited game hour also drives its regrowth, and a full island pauses the chest search.
        /// </summary>
        public TrashSystem Trash { get; set; }

        /// <summary>Trigger: true while the island is full of trash; chest search pauses until one piece is cleared.</summary>
        public bool TrashBlocksSearch => Trash != null && Trash.IsFull;

        /// <summary>True while live exploring stands still (trash errand running, or the island is full of trash).</summary>
        public bool ExploringPaused => SearchPaused || TrashBlocksSearch;

        /// <summary>0..1 progress of the next chest. 0 while all slots are full or search is off.</summary>
        public double ChestProgress01 =>
            SearchRunning ? Math.Min(1.0, State.chestSearchHours / ChestDiscoveryHours) : 0;

        // ---------- Events ----------
        /// <summary>(amount, source). Fired for every credit except the per-frame passive drip.</summary>
        public event Action<double, CoinSource> OnCoinsAdded;
        /// <summary>(amount). Fired on every spend.</summary>
        public event Action<double> OnCoinsSpent;
        /// <summary>(new level). Coin rate only; kept for the HUD / debug keys. See also OnUpgraded.</summary>
        public event Action<int> OnCoinRateUpgraded;
        /// <summary>(upgrade, new level). Fired for every upgrade level bought (P3-W2).</summary>
        public event Action<UpgradeKind, int> OnUpgraded;
        /// <summary>(chests waiting after the find)</summary>
        public event Action<int> OnChestFound;
        /// <summary>(chests waiting after the open)</summary>
        public event Action<int> OnChestTaken;
        /// <summary>(reason, real seconds credited after the cap, coins gained, chests found)</summary>
        public event Action<SettleReason, double, double, int> OnSettled;
        /// <summary>(new tier)</summary>
        public event Action<int> OnDemoTierChanged;
        /// <summary>(whole coins paid, searches, manual) one or more searches were paid: a manual tap (1 search) or the
        /// automatic searches of one live frame. Not fired for offline / pause settles (OnSettled carries those coins).</summary>
        public event Action<double, int, bool> OnSearched;
        /// <summary>Auto exploration was bought (one time).</summary>
        public event Action OnAutoExploreBought;
        /// <summary>(now ON) the player switched owned auto exploration ON or OFF in the Auto column.</summary>
        public event Action<bool> OnAutoExploreToggled;
        /// <summary>
        /// (realSeconds, gameHours) a live frame was credited while the app is in the foreground (Tick only; never fired
        /// by Settle, so launch / resume / gap / Demo "Skip" time is not live). P3-W7: pets work only on this.
        /// </summary>
        public event Action<double, double> OnLiveTick;

        public IdleCore(IdleConfig config, IdleState state, IGameClock clock)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            State = state ?? new IdleState();
            Clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>Swap in a loaded / reset state (Reset, demo slot switch). Does not settle.</summary>
        public void ReplaceState(IdleState state)
        {
            State = state ?? new IdleState();
        }

        // =====================================================================
        // Time
        // =====================================================================

        /// <summary>Call every frame while the app is in the foreground.</summary>
        public void Tick()
        {
            long now = Clock.UtcNowMs;
            if (State.lastCreditUtcMs == 0) { State.lastCreditUtcMs = now; return; } // fresh save: start the clock

            double realSeconds = Math.Max(0, (now - State.lastCreditUtcMs) / 1000.0);
            if (realSeconds > MaxLiveTickGapSeconds)
            {
                Settle(SettleReason.Gap);
                return;
            }

            State.lastCreditUtcMs = now;
            if (realSeconds <= 0) return;

            double gameHours = realSeconds * DemoMultiplier / 3600.0;
            AdvanceGameHours(gameHours, CoinSource.Passive, out _, out _, searchToo: !SearchPaused);
            OnLiveTick?.Invoke(realSeconds, gameHours);
        }

        /// <summary>
        /// Credit real time since the last credit at 1x, capped at offlineCapHours.
        /// Call once at launch (reason Launch) and on every resume (reason Resume). Returns coins gained.
        /// </summary>
        public double Settle(SettleReason reason)
        {
            long now = Clock.UtcNowMs;
            if (State.lastCreditUtcMs == 0)
            {
                // Fresh save: nothing to pay, start the clock here.
                State.lastCreditUtcMs = now;
                OnSettled?.Invoke(reason, 0, 0, 0);
                return 0;
            }

            double realSeconds = Math.Max(0, (now - State.lastCreditUtcMs) / 1000.0); // clock set back = 0 (D9)
            State.lastCreditUtcMs = now;
            return SettleSeconds(reason, realSeconds);
        }

        /// <summary>Demo "Skip offline N hours": one normal settle of N hours, same cap. Does not touch the clock.</summary>
        public double DemoSkipHours(double hours) => SettleSeconds(SettleReason.DemoSkip, Math.Max(0, hours) * 3600.0);

        private double SettleSeconds(SettleReason reason, double realSeconds)
        {
            double cappedSeconds = Math.Min(realSeconds, Config.offlineCapHours * 3600.0);
            AdvanceGameHours(cappedSeconds / 3600.0, CoinSource.Settle, out double coins, out int chests);
            if (coins > 0) OnCoinsAdded?.Invoke(coins, CoinSource.Settle);
            OnSettled?.Invoke(reason, cappedSeconds, coins, chests);
            return coins;
        }

        /// <summary>
        /// Pays passive coins, grows trash and advances chest search for the given game hours.
        /// Trash first: if the island fills up inside this span, the search only gets the hours before it was full
        /// (P3-W1: a full island pauses exploring, also part-way through an offline settle).
        /// </summary>
        private void AdvanceGameHours(double gameHours, CoinSource source, out double coins, out int chestsFound, bool searchToo = true)
        {
            bool live = source == CoinSource.Passive;
            coins = 0;
            if (AutoExplore)
            {
                if (live)
                {
                    // Trigger (live, auto ON): every autoSearchSeconds of game time = one automatic search, paid through the
                    // fraction carry (Demo Mode = more game time per real second -> more searches). Not paused by trash or
                    // errands (as the old passive income), so offline and live pay the same rate.
                    State.autoSearchHours += gameHours;
                    double each = Config.autoSearchSeconds / 3600.0;
                    int searches = (int)Math.Floor(State.autoSearchHours / each + 1e-9);
                    if (searches > 0)
                    {
                        State.autoSearchHours = Math.Max(0, State.autoSearchHours - searches * each);
                        coins = PaySearches(searches * SearchCoins);
                        OnSearched?.Invoke(coins, searches, false);
                    }
                }
                else
                {
                    // Offline / pause settle with auto ON: auto rate x the (capped) time away, exact (no "+N" to show).
                    coins = IdleCoinsPerHour * gameHours;
                    State.coins += coins;
                    State.totalCoinsEarned += coins;
                }
            }
            // Auto not owned or OFF: no idle income, live or offline (only manual taps pay, TryManualSearch).
            double searchHours = Trash != null ? Trash.Advance(gameHours) : gameHours;
            // Chest timer: live always (unless paused by errands); offline / pause settles only with auto ON.
            bool chestTimer = searchToo && (live || AutoExplore);
            chestsFound = chestTimer ? AdvanceChestSearch(searchHours) : 0;
        }

        // =====================================================================
        // Chests
        // =====================================================================
        /// <summary>
        /// Opens exploring (called when onboarding ends). Chest timer progress starts at 0 and runs from now on (see
        /// SearchRunning); searches (coins) come from taps, or from auto exploration once it is bought.
        /// </summary>
        public void StartChestSearch()
        {
            if (State.chestSearchActive) return;
            State.chestSearchActive = true;
            State.chestSearchHours = 0;
        }

        /// <summary>Result of a manual search tap (exploration income). The map shows a short hint for each refusal.</summary>
        public enum ManualSearch { Paid, Locked, AutoOn, TrashFull }

        private ManualSearch CheckManualSearch(bool tutorial = false)
        {
            if (!State.chestSearchActive && !tutorial) return ManualSearch.Locked; // onboarding not done (its guided tap passes)
            if (AutoExplore) return ManualSearch.AutoOn;                          // auto ON: the Player searches on its own
            if (TrashBlocksSearch) return ManualSearch.TrashFull;                 // P3-W1: a full island pauses exploring
            return ManualSearch.Paid;
        }

        /// <summary>
        /// Trigger: the player aims at an explore area on the map and taps (manual exploration). One tap = one search:
        /// SearchCoins x DemoMultiplier paid at once, no cooldown, no daily cap. Refused while auto is ON, before the
        /// onboarding opens exploring (except its guided tap: <paramref name="tutorial"/>) and while the island is full
        /// of trash. Taps never move the chest timer. Returns the whole coins paid in <paramref name="coins"/>.
        /// </summary>
        public ManualSearch TryManualSearch(out double coins, bool tutorial = false)
        {
            coins = 0;
            var check = CheckManualSearch(tutorial);
            if (check != ManualSearch.Paid) return check;
            coins = PaySearches(SearchCoins * DemoMultiplier);
            OnSearched?.Invoke(coins, 1, true);
            return ManualSearch.Paid;
        }

        /// <summary>Credits search coins through the fraction carry; returns the whole coins paid now.</summary>
        private double PaySearches(double exactCoins)
        {
            double total = State.searchCoinCarry + Math.Max(0, exactCoins);
            double whole = Math.Floor(total + 1e-9);
            State.searchCoinCarry = Math.Max(0, total - whole);
            State.coins += whole;
            State.totalCoinsEarned += whole;
            return whole;
        }

        /// <summary>
        /// Trigger: the player taps the "Auto" box on the map (one-time, autoExploreCost = 1,000). From then on (ON) the
        /// Player searches every autoSearchSeconds on its own, also offline. The chest timer keeps its progress. False
        /// (nothing spent) when already owned or too few coins.
        /// </summary>
        public bool TryBuyAutoExplore()
        {
            if (State.autoExplore) return false;
            if (!TrySpend(Config.autoExploreCost)) return false;
            State.autoExplore = true;
            State.autoExploreOff = false; // a purchase switches it ON
            State.autoSearchHours = 0;
            OnAutoExploreBought?.Invoke();
            return true;
        }

        /// <summary>
        /// Trigger: the player aims at the Auto column and taps after auto exploration was bought (review decision
        /// 2026-12-06: switch ON / OFF any time, no cost). False (nothing changes) when not owned or already in that state.
        /// - ON: automatic searches (and idle / offline income) resume; the next one comes autoSearchSeconds later.
        /// - OFF: back to manual taps; no idle or offline income. The chest timer keeps its progress either way.
        /// </summary>
        public bool SetAutoExplore(bool on)
        {
            if (!State.autoExplore || AutoExplore == on) return false;
            State.autoExploreOff = !on;
            State.autoSearchHours = 0;
            OnAutoExploreToggled?.Invoke(on);
            return true;
        }

        /// <summary>
        /// Trigger: chest timer progress reaches ChestDiscoveryHours (chestDiscoveryHours x 0.92^exploration level, plot 2
        /// bonus) -> one chest found. The timer pauses (progress held at 0) while all chestSlots are full; it restarts when
        /// a chest is taken. Same timer with or without auto exploration; manual taps do not move it.
        /// </summary>
        private int AdvanceChestSearch(double gameHours)
        {
            if (!SearchRunning) return 0;

            int found = 0;
            double discoveryHours = ChestDiscoveryHours;
            State.chestSearchHours += gameHours;
            // Small tolerance: many tiny per-frame additions can land just below an exact boundary.
            while (State.chestSearchHours >= discoveryHours - SearchEpsilonHours && !ChestSlotsFull)
            {
                State.chestSearchHours = Math.Max(0, State.chestSearchHours - discoveryHours);
                State.chestsWaiting++;
                State.totalChestsFound++;
                found++;
                OnChestFound?.Invoke(State.chestsWaiting);
            }
            if (ChestSlotsFull) State.chestSearchHours = 0; // leftover search time is lost while full
            return found;
        }

        /// <summary>Remove one waiting chest so it can be opened. Rewards are rolled by the card/chest system (W4).</summary>
        public bool TryTakeChest()
        {
            if (State.chestsWaiting <= 0) return false;
            State.chestsWaiting--;
            OnChestTaken?.Invoke(State.chestsWaiting);
            return true;
        }

        // =====================================================================
        // Coins
        // =====================================================================

        public void AddCoins(double amount, CoinSource source)
        {
            if (amount <= 0) return;
            State.coins += amount;
            State.totalCoinsEarned += amount;
            OnCoinsAdded?.Invoke(amount, source);
        }

        public bool TrySpend(double amount)
        {
            if (amount < 0 || State.coins < amount) return false;
            State.coins -= amount;
            OnCoinsSpent?.Invoke(amount);
            return true;
        }

        /// <summary>Trigger: a To-do was marked finished in game (W7). Pays Config.todoReward x (1 + plot 3 building bonus, P3-W6).</summary>
        public double RewardTodo()
        {
            State.totalTodosRewarded++;
            double coins = Config.todoReward * (1 + WorkBonus);
            AddCoins(coins, CoinSource.Todo);
            return coins;
        }

        /// <summary>Trigger: the explorer finished clearing trash. Pays Config.trashCoinsPerUnit per trash unit.</summary>
        public double RewardTrash(int units)
        {
            double coins = Config.trashCoinsPerUnit * System.Math.Max(0, units);
            AddCoins(coins, CoinSource.Trash);
            return coins;
        }

        /// <summary>
        /// Trigger: a Pomodoro focus session ended (finished, stopped early or ended by a real exit).
        /// PomodoroSystem computes the amount (per focus minute, 30% rule, daily cap); P3-W6 adds the plot 3 building
        /// bonus on top here (x (1 + WorkBonus)). Returns the coins actually paid.
        /// </summary>
        public double RewardPomodoro(double coins)
        {
            if (coins <= 0) return 0;
            coins *= 1 + WorkBonus;
            AddCoins(coins, CoinSource.Pomodoro);
            return coins;
        }

        // =====================================================================
        // Player upgrades (P3-W2, GDD 6.2): coin rate, exploration, luck; pet (2026-12-06 review). No level cap.
        // =====================================================================

        public int UpgradeLevel(UpgradeKind kind)
        {
            switch (kind)
            {
                case UpgradeKind.Exploration: return State.explorationLevel;
                case UpgradeKind.Luck: return State.luckLevel;
                case UpgradeKind.Pet: return State.petLevel;
                default: return State.coinRateLevel;
            }
        }

        /// <summary>Price of the next level of an upgrade (always finite: no cap).</summary>
        public double NextUpgradeCost(UpgradeKind kind) => Config.UpgradeCost(kind, UpgradeLevel(kind) + 1);

        public bool CanBuyUpgrade(UpgradeKind kind) => State.coins >= NextUpgradeCost(kind);

        /// <summary>
        /// Trigger: the player taps an upgrade box on the map sidebar (or a test / debug key). Spends the next level's
        /// price and raises the level by one. False (nothing spent) when there are not enough coins.
        /// </summary>
        public bool TryBuyUpgrade(UpgradeKind kind)
        {
            double cost = NextUpgradeCost(kind);
            if (!TrySpend(cost)) return false;
            int level;
            switch (kind)
            {
                case UpgradeKind.Exploration: level = ++State.explorationLevel; break;
                case UpgradeKind.Luck: level = ++State.luckLevel; break;
                case UpgradeKind.Pet: level = ++State.petLevel; break;
                default: level = ++State.coinRateLevel; break;
            }
            if (kind == UpgradeKind.CoinRate) OnCoinRateUpgraded?.Invoke(level);
            OnUpgraded?.Invoke(kind, level);
            return true;
        }

        public bool TryBuyCoinRate() => TryBuyUpgrade(UpgradeKind.CoinRate);

        // =====================================================================
        // Demo Mode (9.2b)
        // =====================================================================

        /// <summary>Set the demo tier. Credits the time so far at the old multiplier first.</summary>
        public void SetDemoTier(int tier)
        {
            tier = Math.Max(0, Math.Min(tier, Config.demoIncomeMultipliers.Length - 1));
            if (tier == DemoTier) return;
            Tick();
            DemoTier = tier;
            OnDemoTierChanged?.Invoke(DemoTier);
        }
    }
}
using System;
using System.Collections;
using System.IO;
using System.Linq;
using RayneoIdle.Save;
using RayneoIdle.Todo;
using UnityEngine;

namespace RayneoIdle.Game
{
    /// <summary>
    /// Automated Editor smoke test of the core loop (milestone M1/M2 logic, no HUD).
    /// Started by the Editor menu Tools > RayneoIdle > Run Smoke Test (SmokeTestLauncher), which builds a
    /// temporary scene with GameSession + DemoMode + ZoneTodoService + this component.
    ///
    /// Phase 1: Reset slot 0, tutorial chest, pack, voice todo in the Work zone, finish it, Coin Rate, manual trip
    ///          (P3-W5), auto exploration,
    ///          chest search at 1800x (first chest ~10 s, 3 areas full), open a chest, save, exit Play.
    /// Phase 2: (launcher waits a few seconds, re-enters Play) launch settle = real exit,
    ///          state kept, demo slot on / off, then exit Play.
    /// WARNING: wipes the Editor save in slot 0 and slot 1.
    /// Results: "[SmokeTest] PASS/FAIL ..." lines and a final "[SmokeTest] DONE" line in the Console / Editor.log.
    /// </summary>
    public class SmokeTest : MonoBehaviour
    {
        private const string LogTag = "[SmokeTest]";

        [Tooltip("1 = first run, 2 = relaunch check. Set by the launcher.")]
        public int phase = 1;

        [Tooltip("Max real seconds to wait for the first chest at 1800x (expected ~10 s).")]
        [SerializeField] private float firstChestTimeout = 20f;

        private int passed, failed;

        [Serializable]
        private class Snapshot
        {
            public double coins;
            public int coinRateLevel;
            public int explorationLevel;
            public int luckLevel;
            public int cardsOwned;
            public int chestsWaiting;
            public string spots;
            public long savedUtcMs;
            public long trashMask;
            public bool autoExplore;
            public int age;
            public string plots;
            public int catLevel;
            public int petsCleared;
        }

        private static string SnapshotPath => Path.Combine(Application.temporaryCachePath, "smoketest_snapshot.json");

        private IEnumerator Start()
        {
            Application.runInBackground = true; // keep running while the Editor window is not focused
            yield return null;
            var session = GameSession.Instance;
            if (session == null) { Fail("setup", "no GameSession"); Finish(); yield break; }

            if (phase == 1) yield return Phase1(session);
            else yield return Phase2(session);
            Finish();
        }

        private IEnumerator Phase1(GameSession s)
        {
            var core = s.Core;
            var cards = s.Cards;
            var island = s.Island;
            var todos = FindObjectOfType<ZoneTodoService>();

            // Fresh start
            var demo = FindObjectOfType<DemoMode>();
            if (demo != null && demo.IsActive) demo.SetActive(false);
            SaveSystem.Delete(SaveSystem.DemoSlot);
            s.ResetSlot();
            Check("reset: empty", core.State.coins < 0.01 && core.State.coinRateLevel == 0 && cards.State.OwnedDistinct() == 0
                                  && core.State.chestsWaiting == 0 && s.Trash.Count == 0,
                $"coins {core.State.coins}, trash {s.Trash.Count}");

            // Tutorial chest
            int area = island.PlaceTutorialChest();
            Check("tutorial: placed", area >= 0 && island.State.spots[area].isTutorial, $"area {area}");
            var tut = island.OpenAt(area);
            Check("tutorial: 500 + 1 Common + 1 pack",
                tut != null && tut.isTutorial && Math.Abs(core.State.coins - 500) < 0.5 && cards.State.OwnedDistinct() == 1
                && cards.State.unopenedPacks == 1, $"coins {core.State.coins:F2}, cards {cards.State.OwnedDistinct()}, packs {cards.State.unopenedPacks}");

            // Pack
            double beforePack = core.State.coins;
            var pack = cards.OpenPack();
            double dup = pack?.Sum(c => c.duplicateCoins) ?? -1;
            Check("pack: 5 cards, duplicates paid", pack != null && pack.Count == 5 && cards.State.unopenedPacks == 0
                && Math.Abs(core.State.coins - beforePack - dup) < 0.5, $"dup {dup}, owned {cards.State.OwnedDistinct()}");

            // Todo in the Work zone
            if (todos == null) Fail("todo", "no ZoneTodoService");
            else
            {
                todos.SetZone(TodoZone.Work);
                bool started = todos.StartVoiceCreate();
                var created = todos.Visible.FirstOrDefault(t => t.zone == TodoZone.Work);
                Check("todo: voice create tagged (Work)-", started && created.raw != null && created.raw.text.StartsWith("(Work)-"),
                    created.raw?.text ?? "none");
                todos.SetZone(TodoZone.Kitchen);
                Check("todo: hidden in Kitchen", todos.Visible.All(t => t.zone != TodoZone.Work), $"{todos.Visible.Count} visible");
                todos.SetZone(TodoZone.Work);

                double beforeTodo = core.State.coins;
                double paid = created.raw != null ? todos.Finish(created) : 0;
                Check("todo: finish pays 320 once", Math.Abs(paid - 320) < 0.01 && core.State.coins - beforeTodo >= 319.99
                    && s.Data.rewardedTodoTimestamps.Contains(created.timestamp), $"paid {paid}");
                Check("todo: gone after finish", todos.Visible.All(t => t.timestamp != created.timestamp));
            }

            // Upgrade
            double beforeUpgrade = core.State.coins;
            Check("upgrade: Coin Rate 1 costs 500 -> 110/h", core.TryBuyCoinRate() && core.State.coinRateLevel == 1
                && Math.Abs(core.CoinsPerHour - 110) < 0.01 && Math.Abs(beforeUpgrade - core.State.coins - 500) < 0.01,
                $"{core.CoinsPerHour}/h, paid {beforeUpgrade - core.State.coins:F2}");

            // P3-W5 manual exploration: the end of the onboarding opens exploring, but the Player waits for a tap.
            core.StartChestSearch();
            island.OnSearchStarted();
            Check("explore: a new player starts manual (no auto, no search area, Tap to explore)",
                core.State.chestSearchActive && !core.AutoExplore && !core.SearchRunning && core.CanStartTrip
                && island.State.searchArea == -1 && core.ChestProgress01 == 0, $"area {island.State.searchArea}");

            core.SetDemoTier(2);
            yield return new WaitForSecondsRealtime(1f); // 1800x for 1 s = 0.5 game h: nothing is searched without a trip
            Check("explore: no trip = no search progress (1800x for 1 s)", core.State.chestSearchHours < 1e-9 && core.State.chestsWaiting == 0,
                $"search {core.State.chestSearchHours:F4} h");

            int tripArea = 2;
            var trip = island.TryStartTrip(tripArea);
            Check("explore: tap on a free area starts a trip there", trip == Idle.IdleCore.TripStart.Started && core.State.tripActive
                && core.SearchRunning && island.State.searchArea == tripArea && !core.CanStartTrip, $"{trip}, area {island.State.searchArea}");
            var again = island.TryStartTrip(0);
            Check("explore: a second tap during the trip is refused (Already exploring)",
                again == Idle.IdleCore.TripStart.AlreadyExploring && island.State.searchArea == tripArea, again.ToString());

            float t0 = Time.realtimeSinceStartup;
            while (core.State.chestsWaiting < 1 && Time.realtimeSinceStartup - t0 < firstChestTimeout) yield return null;
            float firstChest = Time.realtimeSinceStartup - t0;
            Check("search: first chest in ~10 s at 1800x", core.State.chestsWaiting >= 1 && firstChest > 8.5f && firstChest < 12f, $"{firstChest:F1} s");
            Check("search: chest lands in the searched area", island.State.spots[tripArea].hasChest);
            Check("explore: manual trip ends with its chest (Player waits, area free for a tap)", !core.State.tripActive
                && !core.SearchRunning && island.State.searchArea == -1 && core.CanStartTrip && !island.IsExplorable(tripArea)
                && island.IsExplorable(0), $"trip {core.State.tripActive}, area {island.State.searchArea}");
            yield return new WaitForSecondsRealtime(1f);
            Check("explore: no second chest without a new tap", core.State.chestsWaiting == 1 && core.State.chestSearchHours < 1e-9,
                $"waiting {core.State.chestsWaiting}, search {core.State.chestSearchHours:F4} h");
            core.SetDemoTier(0);

            // P3-W5 auto exploration: one-time 1,000 coins, then the Player explores without taps.
            double keep = core.State.coins;
            core.State.coins = 999;
            Check("auto: too few coins (999 < 1,000) buys nothing", !core.TryBuyAutoExplore() && !core.AutoExplore
                && Math.Abs(core.State.coins - 999) < 1e-9);
            core.State.coins = 1000;
            bool autoOk = core.TryBuyAutoExplore();
            int searchArea = island.State.searchArea;
            Check("auto: costs 1,000 once, search starts at once in a free area", autoOk && core.AutoExplore && core.State.coins < 1e-9
                && core.SearchRunning && searchArea >= 0 && !island.State.spots[searchArea].hasChest && !core.TryBuyAutoExplore(),
                $"coins {core.State.coins}, area {searchArea}");
            core.State.coins = keep;
            Check("auto: no manual trips any more", island.TryStartTrip(0) == Idle.IdleCore.TripStart.AutoOwned && !core.CanStartTrip);

            s.Trash.SetPieces(0); // count live growth from here
            core.SetDemoTier(2);
            t0 = Time.realtimeSinceStartup;
            while (core.State.chestsWaiting < 2 && Time.realtimeSinceStartup - t0 < firstChestTimeout) yield return null;
            float autoChest = Time.realtimeSinceStartup - t0;
            Check("auto: next chest in ~10 s at 1800x without a tap", core.State.chestsWaiting == 2 && autoChest > 8.5f && autoChest < 12f
                && island.State.spots[searchArea].hasChest, $"{autoChest:F1} s");
            Check("search: moved to another area", island.State.searchArea >= 0 && island.State.searchArea != searchArea,
                $"now {island.State.searchArea}");

            t0 = Time.realtimeSinceStartup;
            while (core.State.chestsWaiting < 3 && Time.realtimeSinceStartup - t0 < firstChestTimeout + 5) yield return null;
            Check("search: 3 areas full, search stops", core.State.chestsWaiting == 3 && island.State.spots.All(p => p.hasChest)
                && island.State.searchArea == -1 && core.ChestProgress01 == 0, $"waiting {core.State.chestsWaiting}");
            core.SetDemoTier(0);
            // 2 auto chests = 10 game hours at 1800x live -> about 20 pieces of trash (one per 30 min, x demo multiplier).
            Check("trash: grows live at 1800x", s.Trash.Count >= 18 && s.Trash.Count <= 22 && !s.Trash.IsFull, $"trash {s.Trash.Count}");

            // Open a chest
            int ownedBefore = cards.State.OwnedDistinct();
            var opened = island.OpenAt(1);
            Check("chest: opened, area 1 free, search resumes there", opened != null && opened.slots.Count == 3
                && core.State.chestsWaiting == 2 && !island.State.spots[1].hasChest && island.State.searchArea == 1,
                opened == null ? "null" : string.Join(",", opened.slots.Select(x => x.kind)));

            TrashChecks(s);
            ClockChecks(s);
            UpgradeChecks(s);
            ExplorationChecks(s);
            BuildingChecks(s);
            yield return PetChecks(s);
            OnboardingSaveChecks(s);

            // Snapshot for phase 2, then a real exit
            s.Save();
            var snap = new Snapshot
            {
                coins = core.State.coins, coinRateLevel = core.State.coinRateLevel, cardsOwned = cards.State.OwnedDistinct(),
                explorationLevel = core.State.explorationLevel, luckLevel = core.State.luckLevel,
                chestsWaiting = core.State.chestsWaiting, spots = SpotsText(s), savedUtcMs = core.State.lastCreditUtcMs,
                trashMask = s.Trash.State.occupiedMask, autoExplore = core.AutoExplore,
                age = core.State.age, plots = PlotsText(core),
                catLevel = s.Pets.Level("cat"), petsCleared = s.Pets.State.totalCleared,
            };
            File.WriteAllText(SnapshotPath, JsonUtility.ToJson(snap));
            Log($"phase 1 snapshot: coins {snap.coins:F4}, level {snap.coinRateLevel}, cards {snap.cardsOwned}, chests {snap.chestsWaiting} {snap.spots}");
        }

        /// <summary>
        /// P3-W3 HUD clock text (the live HUD clock is checked in the onboarding test, this scene has no HUD):
        /// 24 h HH:mm with leading zeros, in the device's local time zone, from the game clock's UTC time.
        /// </summary>
        private void ClockChecks(GameSession s)
        {
            string a = UI.MainHud.ClockText(new DateTimeOffset(new DateTime(2026, 12, 6, 9, 7, 59, DateTimeKind.Local)).ToUnixTimeMilliseconds());
            string b = UI.MainHud.ClockText(new DateTimeOffset(new DateTime(2026, 12, 6, 23, 5, 0, DateTimeKind.Local)).ToUnixTimeMilliseconds());
            Check("clock: 24 h HH:mm with leading zeros (09:07, 23:05)", a == "09:07" && b == "23:05", $"{a}, {b}");

            long now = s.Core.Clock.UtcNowMs;
            string shown = UI.MainHud.ClockText(now);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string sysNow = DateTime.Now.ToString("HH:mm", inv), sysPrev = DateTime.Now.AddMinutes(-1).ToString("HH:mm", inv);
            Check("clock: game clock time shown in local time", shown == sysNow || shown == sysPrev, $"{shown} vs system {sysNow}");
        }

        /// <summary>
        /// P3-W1 trash rules, driven through Demo "Skip" settles (same code path as offline time, no frames in between):
        /// regrowth 1 per 30 min, offline cap 24 h = 48 = full, full pauses the chest search (also part-way through a
        /// settle), one clear resumes it and pays 5, trash saved in the slot.
        /// Expects: tier 1x, chest search active with a free slot (after "chest: opened").
        /// </summary>
        private void TrashChecks(GameSession s)
        {
            var core = s.Core;
            var trash = s.Trash;
            var cfg = core.Config;
            Check("trash: wired into IdleCore", trash != null && core.Trash == trash);
            if (trash == null) return;

            trash.SetPieces(0);
            core.DemoSkipHours(1.25);
            Check("trash: regrowth 1 per 30 min (1.25 h -> 2, next in 0.25 h)",
                trash.Count == 2 && Math.Abs(trash.HoursToNextPiece - 0.25) < 1e-6, $"count {trash.Count}, next {trash.HoursToNextPiece:F4} h");

            trash.SetPieces(0);
            core.DemoSkipHours(30);
            Check("trash: offline cap (30 h away pays 24 h -> 48 = full)",
                trash.Count == cfg.trashCapacity && trash.IsFull && core.TrashBlocksSearch, $"count {trash.Count}");

            // Free a chest slot so the search could run, then 2 h more: no search progress, still 48.
            int area = -1;
            for (int i = 0; i < s.Island.State.spots.Count; i++)
                if (s.Island.State.spots[i].hasChest && !s.Island.State.spots[i].isTutorial) { area = i; break; }
            if (area >= 0) s.Island.OpenAt(area);
            core.DemoSkipHours(2);
            Check("trash: full island pauses exploring", area >= 0 && !core.ChestSlotsFull && core.State.chestSearchHours < 1e-9
                && trash.Count == cfg.trashCapacity, $"area {area}, search {core.State.chestSearchHours:F4} h, trash {trash.Count}");

            trash.SetPieces(cfg.trashCapacity - 2);
            core.DemoSkipHours(3);
            Check("trash: fills part-way through a settle, search stops at full (46 + 3 h -> search 1 h)",
                trash.IsFull && Math.Abs(core.State.chestSearchHours - 1.0) < 1e-6, $"search {core.State.chestSearchHours:F4} h");

            double before = core.State.coins;
            int slot = trash.FirstOccupied();
            double paid = trash.Clear(slot, Idle.TrashClearer.Player);
            Check("trash: clear one pays 5, island no longer full",
                Math.Abs(paid - cfg.trashCoinsPerUnit) < 1e-9 && Math.Abs(core.State.coins - before - paid) < 1e-6
                && trash.Count == cfg.trashCapacity - 1 && !core.TrashBlocksSearch && !trash.IsOccupied(slot), $"paid {paid}, trash {trash.Count}");
            core.DemoSkipHours(0.25);
            Check("trash: exploring resumes after one clear", Math.Abs(core.State.chestSearchHours - 1.25) < 1e-6
                && trash.Count == cfg.trashCapacity - 1, $"search {core.State.chestSearchHours:F4} h, trash {trash.Count}");

            s.Save();
            var loaded = SaveSystem.Load(s.Slot);
            Check("trash: saved in the slot", loaded?.trash != null && loaded.trash.occupiedMask == trash.State.occupiedMask
                && Math.Abs(loaded.trash.growHours - 0.25) < 1e-6, loaded?.trash == null ? "no trash block" : $"mask {loaded.trash.occupiedMask}");
        }

        /// <summary>
        /// P3-W2 Player upgrades (map sidebar, GDD 6.2): economy v2 prices, no cap, effects of exploration and luck,
        /// buying spends exactly the price, not enough coins = nothing happens, levels saved, v1 save migration.
        /// Expects: Coin Rate level 1 (bought above). Leaves Coin Rate 2, exploration 1, luck 1 for phase 2.
        /// </summary>
        private void UpgradeChecks(GameSession s)
        {
            var core = s.Core;
            var cfg = core.Config;
            const Idle.UpgradeKind C = Idle.UpgradeKind.CoinRate, E = Idle.UpgradeKind.Exploration, L = Idle.UpgradeKind.Luck;

            // Economy Design tab 4 (levels 1-12 table).
            double[] got =
            {
                cfg.UpgradeCost(C, 1), cfg.UpgradeCost(C, 2), cfg.UpgradeCost(C, 3), cfg.UpgradeCost(C, 12),
                cfg.UpgradeCost(E, 1), cfg.UpgradeCost(E, 2), cfg.UpgradeCost(E, 6), cfg.UpgradeCost(E, 12),
                cfg.UpgradeCost(L, 1), cfg.UpgradeCost(L, 3), cfg.UpgradeCost(L, 4), cfg.UpgradeCost(L, 12),
            };
            double[] want = { 500, 730, 1050, 29790, 800, 1200, 6080, 69200, 1000, 2560, 4100, 175920 };
            Check("upgrade: v2 prices (Economy.xlsx Upgrades sheet: coin rate 500 / 730 / 1,050 .. 29,790; exploration 800 .. 69,200; luck 1,000 .. 175,920)",
                got.SequenceEqual(want), string.Join(",", got));

            double c59 = cfg.UpgradeCost(C, 59), c60 = cfg.UpgradeCost(C, 60);
            Check("upgrade: no level cap (level 60 has a price above level 59)", !double.IsInfinity(c60) && !double.IsNaN(c60) && c60 > c59,
                $"{c59:E2} -> {c60:E2}");

            Check("upgrade: exploration effect (discovery 5 h x 0.92^L: 4.60 / 3.89 h)",
                Math.Abs(cfg.ChestDiscoveryHoursAt(1) - 4.6) < 1e-9 && Math.Abs(cfg.ChestDiscoveryHoursAt(3) - 3.8934) < 1e-3,
                $"{cfg.ChestDiscoveryHoursAt(1):F4}, {cfg.ChestDiscoveryHoursAt(3):F4}");

            // Luck formula on the v2 base weights 70 / 25 / 5 (the build's MVP base weights are checked below).
            var v2 = new Idle.IdleConfig { slotWeightCoins = 70, slotWeightCard = 25, slotWeightPack = 5 };
            var w1 = v2.ChestSlotWeightsAt(1);
            var w12 = v2.ChestSlotWeightsAt(12);
            Check("upgrade: luck effect (v2 table: L1 66.5 / 27.8 / 5.7, L12 37.8 / 50.7 / 11.4, total 100)",
                Math.Abs(w1.coins - 66.5) < 0.05 && Math.Abs(w1.card - 27.8) < 0.05 && Math.Abs(w1.pack - 5.7) < 0.05
                && Math.Abs(w12.coins - 37.8) < 0.05 && Math.Abs(w12.card - 50.7) < 0.05 && Math.Abs(w12.pack - 11.4) < 0.05
                && Math.Abs(w12.Total - 100) < 1e-9, $"L1 {w1}, L12 {w12}");

            // Not enough coins: nothing spent, no level.
            double keepCoins = core.State.coins;
            core.State.coins = 999;
            bool refused = !core.TryBuyUpgrade(L) && core.State.luckLevel == 0 && Math.Abs(core.State.coins - 999) < 1e-9;
            Check("upgrade: too few coins (999 < luck 1,000) buys nothing", refused, $"coins {core.State.coins}, luck {core.State.luckLevel}");

            // Buy one level of each with exactly enough coins.
            int events = 0;
            System.Action<Idle.UpgradeKind, int> count = (k, lv) => events++;
            core.OnUpgraded += count;
            double rateBefore = core.CoinsPerHour;
            core.State.coins = cfg.UpgradeCost(C, 2) + cfg.UpgradeCost(E, 1) + cfg.UpgradeCost(L, 1); // 730 + 800 + 1,000
            bool okC = core.TryBuyUpgrade(C), okE = core.TryBuyUpgrade(E);
            double rateAfterE = core.CoinsPerHour;
            bool okL = core.TryBuyUpgrade(L);
            core.OnUpgraded -= count;
            Check("upgrade: one tap each buys one level, spends the exact price (2,530 -> 0)",
                okC && okE && okL && events == 3 && core.State.coinRateLevel == 2 && core.State.explorationLevel == 1
                && core.State.luckLevel == 1 && Math.Abs(core.State.coins) < 1e-6,
                $"levels {core.State.coinRateLevel}/{core.State.explorationLevel}/{core.State.luckLevel}, coins {core.State.coins:F2}, events {events}");
            Check("upgrade: coin rate +10/h; exploration and luck leave the passive rate alone (120/h)",
                Math.Abs(rateBefore - 110) < 1e-9 && Math.Abs(rateAfterE - 120) < 1e-9 && Math.Abs(core.CoinsPerHour - 120) < 1e-9,
                $"{rateBefore} -> {rateAfterE} -> {core.CoinsPerHour}");
            var w = core.ChestSlotWeights;
            Check("upgrade: live hooks (chest search 4.6 h, chest coin weight x 0.95)",
                Math.Abs(core.ChestDiscoveryHours - 4.6) < 1e-9 && Math.Abs(w.coins - cfg.slotWeightCoins * 0.95) < 1e-9
                && Math.Abs(w.Total - (cfg.slotWeightCoins + cfg.slotWeightCard + cfg.slotWeightPack)) < 1e-9,
                $"{core.ChestDiscoveryHours:F2} h, weights {w}");
            Check("upgrade: sidebar price text fits a box (720, 29,790, 110k, 1.2M)",
                UI.UpgradeSidebar.PriceText(720) == "720" && UI.UpgradeSidebar.PriceText(29790) == "29,790"
                && UI.UpgradeSidebar.PriceText(109950) == "110k" && UI.UpgradeSidebar.PriceText(1234567) == "1.2M",
                $"{UI.UpgradeSidebar.PriceText(109950)}, {UI.UpgradeSidebar.PriceText(1234567)}");
            core.State.coins = keepCoins;

            s.Save();
            var loaded = SaveSystem.Load(s.Slot);
            Check("upgrade: levels saved in the slot", loaded != null && loaded.version == SaveData.CurrentVersion
                && loaded.idle.coinRateLevel == 2 && loaded.idle.explorationLevel == 1 && loaded.idle.luckLevel == 1,
                loaded == null ? "no save" : $"v{loaded.version} {loaded.idle.coinRateLevel}/{loaded.idle.explorationLevel}/{loaded.idle.luckLevel}");

            // Old (v1) save: Coin Rate bought in Profile, no exploration / luck fields.
            var old = JsonUtility.FromJson<SaveData>("{\"version\":1,\"idle\":{\"coins\":1234.5,\"coinRateLevel\":7}}");
            SaveSystem.Migrate(old);
            Check("upgrade: v1 save migrates (Coin Rate 7 kept, exploration / luck 0, coins kept)",
                old.version == SaveData.CurrentVersion && old.idle.coinRateLevel == 7 && old.idle.explorationLevel == 0 && old.idle.luckLevel == 0
                && Math.Abs(old.idle.coins - 1234.5) < 1e-9 && old.profile != null && old.cards != null,
                $"v{old.version} {old.idle.coinRateLevel}/{old.idle.explorationLevel}/{old.idle.luckLevel}");
        }

        /// <summary>
        /// P3-W5 manual + auto exploration rules on standalone cores (Demo "Skip" settles = the offline code path),
        /// the chest contents shift with luck (v2 weights 70 / 25 / 5, 150 coins a coin slot), the save fields and the
        /// v2 -> v3 migration. Expects: auto exploration bought on the session core (Phase 1 above).
        /// </summary>
        private void ExplorationChecks(GameSession s)
        {
            const Idle.IdleCore.TripStart Started = Idle.IdleCore.TripStart.Started;
            var cfg = new Idle.IdleConfig();
            var clock = s.Core.Clock;

            var locked = new Idle.IdleCore(cfg, new Idle.IdleState(), clock);
            Check("explore: locked until the onboarding opens exploring", locked.TryStartTrip() == Idle.IdleCore.TripStart.Locked && !locked.CanStartTrip);

            var st = new Idle.IdleState { chestSearchActive = true };
            var core = new Idle.IdleCore(cfg, st, clock);
            core.DemoSkipHours(10);
            Check("explore: offline without a trip finds nothing (10 h away)", st.chestsWaiting == 0 && st.chestSearchHours < 1e-9,
                $"waiting {st.chestsWaiting}");

            int tripEvents = 0;
            core.OnTripStarted += () => tripEvents++;
            bool started = core.TryStartTrip() == Started;
            core.DemoSkipHours(12);
            Check("explore: a trip keeps searching offline and ends with its one chest (12 h away -> 1 chest)",
                started && tripEvents == 1 && st.chestsWaiting == 1 && !st.tripActive && st.chestSearchHours < 1e-9,
                $"waiting {st.chestsWaiting}, trip {st.tripActive}");

            st.explorationLevel = 3; // 5 h x 0.92^3 = 3.89 h
            core.TryStartTrip();
            core.DemoSkipHours(3.8);
            bool notYet = st.chestsWaiting == 1 && st.tripActive;
            core.DemoSkipHours(0.1);
            Check("explore: the exploration level shortens a trip (Lv 3: found after 3.89 h, not at 3.8 h)",
                notYet && st.chestsWaiting == 2 && !st.tripActive, $"waiting {st.chestsWaiting}");
            st.explorationLevel = 0;

            st.chestsWaiting = cfg.chestSlots;
            Check("explore: all 3 areas hold a chest -> trip refused", core.TryStartTrip() == Idle.IdleCore.TripStart.ChestsFull);
            st.chestsWaiting = 0;

            var trash = new Idle.TrashSystem(core, new Idle.TrashState(), new Idle.SystemGameRandom(7));
            core.Trash = trash;
            trash.SetPieces(cfg.trashCapacity);
            var refusedTrash = core.TryStartTrip();
            trash.SetPieces(cfg.trashCapacity - 1);
            bool okAfterClear = core.TryStartTrip() == Started;
            core.Trash = null;
            Check("explore: island full of trash -> trip refused; one piece fewer -> trip starts",
                refusedTrash == Idle.IdleCore.TripStart.TrashFull && okAfterClear, $"{refusedTrash}, then {okAfterClear}");

            core.DemoSkipHours(2); // trip at 2 of 5 h
            st.coins = cfg.autoExploreCost;
            bool bought = core.TryBuyAutoExplore();
            core.DemoSkipHours(3);
            Check("auto: a running trip keeps its progress (2 h + buy + 3 h = 1 chest)", bought && st.autoExplore && !st.tripActive
                && st.chestsWaiting == 1, $"waiting {st.chestsWaiting}, search {st.chestSearchHours:F3}");
            core.DemoSkipHours(10);
            Check("auto: searches offline without taps (10 h -> 2 more chests, then full)", st.chestsWaiting == 3 && !core.SearchRunning,
                $"waiting {st.chestsWaiting}");

            // ---- Chest contents shift from coins to cards with luck (GDD 5.1, Economy Design tab 4) ----
            var w0 = cfg.ChestSlotWeightsAt(0);
            Check("chest: v2 numbers (slot weights 70 / 25 / 5 at luck 0, 150 coins a coin slot, worst chest 450)",
                Math.Abs(w0.coins - 70) < 1e-9 && Math.Abs(w0.card - 25) < 1e-9 && Math.Abs(w0.pack - 5) < 1e-9
                && Math.Abs(cfg.chestCoinReward - 150) < 1e-9 && Math.Abs(cfg.autoExploreCost - 1000) < 1e-9, $"{w0}, {cfg.chestCoinReward}");
            var r0 = RollChests(cfg, clock, 0, 1500);
            var r12 = RollChests(cfg, clock, 12, 1500);
            Check("chest: luck 0 rolls about 70% coins / 25% cards / 5% packs (4,500 slots)",
                Math.Abs(r0.x - 70) < 3 && Math.Abs(r0.y - 25) < 3 && Math.Abs(r0.z - 5) < 1.5 && r0.w > 0.5, $"{r0.x:F1} / {r0.y:F1} / {r0.z:F1}");
            Check("chest: luck 12 shifts to cards (about 37.8% coins / 50.7% cards / 11.4% packs)",
                Math.Abs(r12.x - 37.8) < 3 && Math.Abs(r12.y - 50.7) < 3 && Math.Abs(r12.z - 11.4) < 2 && r12.y > r0.y + 20,
                $"{r12.x:F1} / {r12.y:F1} / {r12.z:F1}");
            var w60 = cfg.ChestSlotWeightsAt(60);
            Check("chest: the coin weight never reaches 0 (luck 60), so the worst chest is still 3 coin slots",
                w60.coins > 0 && Math.Abs(w60.Total - 100) < 1e-9, w60.ToString());

            // ---- Save fields + migration ----
            s.Save();
            var loaded = SaveSystem.Load(s.Slot);
            Check("explore: auto exploration saved in the slot (save v3+)", loaded != null && loaded.version >= 3 && loaded.idle.autoExplore
                && loaded.idle.autoExplore == s.Core.AutoExplore, loaded == null ? "no save" : $"v{loaded.version} auto {loaded.idle.autoExplore}");
            var v2On = JsonUtility.FromJson<SaveData>("{\"version\":2,\"idle\":{\"chestSearchActive\":true,\"chestsWaiting\":1}}");
            var v2Off = JsonUtility.FromJson<SaveData>("{\"version\":2,\"idle\":{\"chestSearchActive\":false}}");
            var v3Trip = JsonUtility.FromJson<SaveData>("{\"version\":3,\"idle\":{\"chestSearchActive\":true,\"autoExplore\":false,\"tripActive\":true}}");
            SaveSystem.Migrate(v2On);
            SaveSystem.Migrate(v2Off);
            SaveSystem.Migrate(v3Trip);
            Check("explore: old saves past the onboarding keep exploring on their own (v2 search on -> auto owned)",
                v2On.version == SaveData.CurrentVersion && v2On.idle.autoExplore && !v2On.idle.tripActive && v2On.idle.chestsWaiting == 1);
            Check("explore: old saves still in the onboarding start manual (v2 search off -> no auto)", v2Off.version == SaveData.CurrentVersion && !v2Off.idle.autoExplore);
            Check("explore: v3 saves keep manual + a running trip", !v3Trip.idle.autoExplore && v3Trip.idle.tripActive);
        }

        /// <summary>
        /// P3-W4 System onboarding, save side: v5 -> v6 migration (finished stays finished, unfinished restarts at the
        /// opening) and the fixed tutorial pack (4 new cards + 1 duplicate of the chest's card, P3-D3 coins for coin rate 1).
        /// </summary>
        private void OnboardingSaveChecks(GameSession s)
        {
            var done5 = JsonUtility.FromJson<SaveData>("{\"version\":5,\"onboardingDone\":true,\"onboardingStep\":2}");
            var mid5 = JsonUtility.FromJson<SaveData>("{\"version\":5,\"onboardingDone\":false,\"onboardingStep\":2}");
            var old5 = JsonUtility.FromJson<SaveData>("{\"version\":5,\"onboardingDone\":false,\"idle\":{\"chestSearchActive\":true}}");
            SaveSystem.Migrate(done5);
            SaveSystem.Migrate(mid5);
            SaveSystem.Migrate(old5);
            Check("onboarding: v5 -> v6, a finished onboarding stays finished", done5.version == 6 && done5.onboardingDone);
            Check("onboarding: v5 unfinished restarts the System flow at the opening (not seen, 0 trash)", !mid5.onboardingDone
                && mid5.onboardingStep == 0 && !mid5.onboardingSeen && mid5.onboardingTrashCleared == 0, $"step {mid5.onboardingStep}");
            Check("onboarding: v5 save with exploring on counts as finished", old5.onboardingDone);

            var clock = new Idle.ManualGameClock(5_000_000L);
            var core = new Idle.IdleCore(s.Core.Config, new Idle.IdleState { lastCreditUtcMs = clock.UtcNowMs }, clock);
            var cards = new Cards.CardSystem(core, Cards.CardCatalog.CreateMvp(), new Cards.CardCollectionState(), new Idle.SystemGameRandom(77));
            var chest = cards.OpenTutorialChest();
            int chestCard = cards.State.tutorialChestCard;
            var pack = cards.OpenPack();
            int fresh = pack.Count(c => c.isNew);
            bool dupOk = pack.Count == 5 && !pack[4].isNew && pack[4].cardIndex == chestCard;
            Check("onboarding: tutorial pack = 4 new cards + 1 duplicate of the chest's card, then normal packs",
                chest.isTutorial && fresh == 4 && dupOk && !cards.State.tutorialPackPending, $"new {fresh}, dup {dupOk}");
            Check("onboarding: P3-D3 chest + duplicate pay coin rate level 1", core.State.coins + 15 >= core.NextUpgradeCost(Idle.UpgradeKind.CoinRate),
                $"coins {core.State.coins:F0} (+15 from 3 trash) vs {core.NextUpgradeCost(Idle.UpgradeKind.CoinRate):F0}");
        }

        /// <summary>Opens n chests at a luck level on a standalone core; returns coin / card / pack slot shares in %, w = 1 if every coin slot paid chestCoinReward.</summary>
        private static Vector4 RollChests(Idle.IdleConfig cfg, Idle.IGameClock clock, int luck, int n)
        {
            var core = new Idle.IdleCore(cfg, new Idle.IdleState { luckLevel = luck }, clock);
            var cards = new Cards.CardSystem(core, Cards.CardCatalog.CreateMvp(), new Cards.CardCollectionState(), new Idle.SystemGameRandom(1234 + luck));
            int coins = 0, card = 0, pack = 0;
            bool coinValueOk = true;
            for (int i = 0; i < n; i++)
            {
                core.State.chestsWaiting = 1;
                var r = cards.OpenChest();
                foreach (var slot in r.slots)
                {
                    if (slot.kind == Cards.ChestSlotKind.Coins) { coins++; coinValueOk &= Math.Abs(slot.coins - cfg.chestCoinReward) < 1e-9; }
                    else if (slot.kind == Cards.ChestSlotKind.Card) card++;
                    else pack++;
                }
            }
            float total = coins + card + pack;
            return new Vector4(100f * coins / total, 100f * card / total, 100f * pack / total, coinValueOk ? 1 : 0);
        }

        private IEnumerator Phase2(GameSession s)
        {
            var core = s.Core;
            if (!File.Exists(SnapshotPath)) { Fail("relaunch", "no phase 1 snapshot"); yield break; }
            var snap = JsonUtility.FromJson<Snapshot>(File.ReadAllText(SnapshotPath));
            var info = s.LastLaunchSettle;

            Check("relaunch: settle shown (save existed)", info.hadSave && !s.IsFreshSave);
            double rate = core.Config.CoinsPerHourAt(snap.coinRateLevel); // 120/h at Coin Rate 2 (UpgradeChecks)
            double expected = rate * info.awaySeconds / 3600.0;
            Check($"relaunch: away pays {rate:0}/h x away time at 1x", info.awaySeconds >= 3 && Math.Abs(info.coins - expected) < 0.01,
                $"away {info.awaySeconds:F1} s, +{info.coins:F10} (expected {expected:F10})");
            Check("relaunch: upgrade levels kept (coin rate, exploration, luck)", core.State.coinRateLevel == snap.coinRateLevel
                && core.State.explorationLevel == snap.explorationLevel && core.State.luckLevel == snap.luckLevel && snap.explorationLevel > 0,
                $"{core.State.coinRateLevel}/{core.State.explorationLevel}/{core.State.luckLevel} vs {snap.coinRateLevel}/{snap.explorationLevel}/{snap.luckLevel}");
            Check("relaunch: state kept", core.State.coinRateLevel == snap.coinRateLevel && s.Cards.State.OwnedDistinct() == snap.cardsOwned
                && core.State.chestsWaiting == snap.chestsWaiting && SpotsText(s) == snap.spots
                && core.State.coins >= snap.coins - 0.001,
                $"coins {core.State.coins:F4} vs {snap.coins:F4}, spots {SpotsText(s)} vs {snap.spots}");
            Check("relaunch: trash kept (same slots, a few seconds away grow nothing)",
                s.Trash.State.occupiedMask == snap.trashMask && info.trashGrown == 0, $"trash {s.Trash.Count}, grown {info.trashGrown}");
            Check("relaunch: age and buildings kept (P3-W6)", core.State.age == snap.age && PlotsText(core) == snap.plots && snap.age == 1,
                $"age {core.State.age} plots {PlotsText(core)} vs {snap.age} {snap.plots}");
            Check("relaunch: auto exploration kept (P3-W5)", snap.autoExplore && core.AutoExplore && core.SearchRunning == !core.ChestSlotsFull,
                $"auto {core.AutoExplore}, snapshot {snap.autoExplore}");
            Check("relaunch: pet level kept, pets cleared nothing while the app was closed (P3-W7)", snap.catLevel == 2 && s.Pets.Level("cat") == 2
                && s.Pets.State.totalCleared == snap.petsCleared && s.Trash.State.occupiedMask == snap.trashMask,
                $"cat Lv {s.Pets.Level("cat")} vs {snap.catLevel}, cleared {s.Pets.State.totalCleared} vs {snap.petsCleared}");

            // Demo slot on / off
            var demo = FindObjectOfType<DemoMode>();
            if (demo == null) { Fail("demo", "no DemoMode"); yield break; }
            double mainCoins = core.State.coins;
            demo.SetActive(true);
            Check("demo: on = fresh demo slot", demo.IsActive && s.IsDemoSlot && core.State.coins < 0.01 && s.Trash.Count == 0,
                $"coins {core.State.coins}, trash {s.Trash.Count}");
            demo.SetTier(1);
            Check("demo: badge 60x DEMO", demo.BadgeText == "60x DEMO", demo.BadgeText);
            yield return new WaitForSecondsRealtime(1f);
            Check("demo: 60x income", core.State.coins > 1.5 && core.State.coins < 2.5, $"{core.State.coins:F3} after ~1 s"); // 100/h x 60 = 1.67/s
            demo.SetActive(false);
            Check("demo: off = main slot back, tier 1x", !demo.IsActive && !s.IsDemoSlot && core.DemoTier == 0
                && core.State.coins >= mainCoins - 0.001 && core.State.coinRateLevel == snap.coinRateLevel
                && s.Trash.State.occupiedMask == snap.trashMask, $"coins {core.State.coins:F4}, trash {s.Trash.Count}");
        }

        private static string PlotsText(Idle.IdleCore core) => $"{core.PlotAge(0)},{core.PlotAge(1)},{core.PlotAge(2)}";

        /// <summary>
        /// P3-W6 buildings and ages (GDD 6.3, Prototype 3 Scope acceptance 6) on standalone cores: prices and bonuses,
        /// buy all three Wilderness buildings + the Stone Age landmark -> the age changes and the bonuses are kept,
        /// a new age's building replaces the old one and never lowers its bonus, bonuses reach passive / offline income,
        /// chest search, to-do and Pomodoro coins, the last age has no landmark. Then the session save (v4) + migration.
        /// The session core gets plot 2 + plot 3 + the Stone landmark only (plot 1 stays empty, so the phase 2 relaunch
        /// income check keeps its formula).
        /// </summary>
        private void BuildingChecks(GameSession s)
        {
            var cfg = new Idle.IdleConfig();
            Check("buildings: v2 numbers (buildings 500 / 2,500 / 3,500 / 5,000 / 8,000, +5 / 8 / 10 / 12 / 15 %, landmarks 8,000 / 30,000 / 45,000 / 70,000)",
                cfg.buildingCosts.SequenceEqual(new double[] { 500, 2500, 3500, 5000, 8000 })
                && cfg.buildingBonuses.SequenceEqual(new[] { 0.05, 0.08, 0.10, 0.12, 0.15 })
                && cfg.landmarkCosts.SequenceEqual(new double[] { 8000, 30000, 45000, 70000 }) && cfg.AgeCount == 5
                && s.Config.landmarkCosts.SequenceEqual(cfg.landmarkCosts) && s.Config.buildingCosts.SequenceEqual(cfg.buildingCosts),
                "session config " + string.Join(",", s.Config.landmarkCosts));

            var st = new Idle.IdleState { chestSearchActive = true, autoExplore = true };
            var core = new Idle.IdleCore(cfg, st, s.Core.Clock);
            var b = new Idle.BuildingSystem(core);
            Check("buildings: fresh island = Wilderness Age, plots empty, no bonus (100/h, chest 5 h, to-do 320)",
                b.Age == 0 && b.AgeName == "Wilderness Age" && PlotsText(core) == "-1,-1,-1" && Math.Abs(core.CoinsPerHour - 100) < 1e-9
                && Math.Abs(core.ChestDiscoveryHours - 5) < 1e-9 && b.NextPrice == 500 && b.NextLandmarkCost == 8000 && b.NextLandmarkName == "Stone Circle",
                $"{b.AgeName}, plots {PlotsText(core)}");

            st.coins = 499;
            Check("buildings: too few coins (499 < 500) builds nothing", b.TryBuyBuilding(0) == Idle.BuildingSystem.BuyResult.TooFewCoins
                && core.PlotAge(0) == -1 && Math.Abs(st.coins - 499) < 1e-9);

            int bought = 0, ageEvents = 0, newAge = -1;
            b.OnBuildingBought += (p, a) => bought++;
            b.OnAgeChanged += a => { ageEvents++; newAge = a; };
            st.coins = 1500;
            bool all = b.TryBuyBuilding(0) == Idle.BuildingSystem.BuyResult.Bought && b.TryBuyBuilding(1) == Idle.BuildingSystem.BuyResult.Bought
                       && b.TryBuyBuilding(2) == Idle.BuildingSystem.BuyResult.Bought;
            Check("buildings: buy all three Wilderness buildings (3 x 500 = 1,500 -> 0)", all && bought == 3 && st.coins < 1e-9
                && PlotsText(core) == "0,0,0" && b.BuiltThisAge == 3 && b.TryBuyBuilding(1) == Idle.BuildingSystem.BuyResult.AlreadyBuilt,
                $"plots {PlotsText(core)}, coins {st.coins}");

            double todo = core.RewardTodo();
            double pomo = core.RewardPomodoro(600);
            Check("buildings: Wilderness bonuses wired (+5%: 105/h, chest 4.76 h, to-do 336, 25-min Pomodoro 630)",
                Math.Abs(core.CoinsPerHour - 105) < 1e-9 && Math.Abs(core.ChestDiscoveryHours - 5 / 1.05) < 1e-9
                && Math.Abs(todo - 336) < 1e-9 && Math.Abs(pomo - 630) < 1e-9,
                $"{core.CoinsPerHour}/h, {core.ChestDiscoveryHours:F3} h, to-do {todo}, Pomodoro {pomo}");
            double before = st.coins;
            core.DemoSkipHours(10);
            Check("buildings: passive bonus also offline (10 h away = 1,050 coins)", Math.Abs(st.coins - before - 1050) < 1e-6,
                $"+{st.coins - before:F4}");

            st.coins = 7999;
            bool refusedLm = b.TryBuyLandmark() == Idle.BuildingSystem.BuyResult.TooFewCoins && b.Age == 0;
            st.coins = 8000;
            bool lm = b.TryBuyLandmark() == Idle.BuildingSystem.BuyResult.Bought;
            Check("buildings: Stone Age landmark (7,999 refused, 8,000) changes the age, one age event",
                refusedLm && lm && b.Age == 1 && b.AgeName == "Stone Age" && ageEvents == 1 && newAge == 1 && st.coins < 1e-9,
                $"age {b.Age}, events {ageEvents}");
            Check("buildings: age change keeps the bonuses (Wilderness buildings still stand, +5% each)",
                PlotsText(core) == "0,0,0" && Math.Abs(core.PassiveBonus - 0.05) < 1e-9 && Math.Abs(core.ExplorationBonus - 0.05) < 1e-9
                && Math.Abs(core.WorkBonus - 0.05) < 1e-9 && b.BuiltThisAge == 0 && b.BuildingCost == 2500 && b.NextLandmarkCost == 30000,
                $"plots {PlotsText(core)}, built this age {b.BuiltThisAge}");
            Check("buildings: System line for the age change", Idle.BuildingSystem.AgeChangeLine(1) == "The island entered the Stone Age. And yours?",
                Idle.BuildingSystem.AgeChangeLine(1));

            st.coins = 2500;
            bool replaced = b.TryBuyBuilding(0) == Idle.BuildingSystem.BuyResult.Bought;
            Check("buildings: Stone Hearth replaces the Campfire on plot 1 (+5% -> +8%), other plots untouched",
                replaced && PlotsText(core) == "1,0,0" && Math.Abs(core.PassiveBonus - 0.08) < 1e-9 && Math.Abs(core.CoinsPerHour - 108) < 1e-9
                && Math.Abs(core.ExplorationBonus - 0.05) < 1e-9, $"plots {PlotsText(core)}, {core.CoinsPerHour}/h");

            // Play through every age: each new building is worth more than the one it replaces.
            bool neverLower = true;
            st.coins = 1e7;
            while (true)
            {
                for (int p = 0; p < Idle.IdleCore.PlotCount; p++)
                {
                    double old = core.PlotBonus(p);
                    b.TryBuyBuilding(p);
                    neverLower &= core.PlotBonus(p) >= old;
                }
                if (b.TryBuyLandmark() != Idle.BuildingSystem.BuyResult.Bought) break;
            }
            Check("buildings: through all five ages a new building never lowers a bonus; last age (Cyber-Interstellar) +15%, no landmark",
                neverLower && b.Age == 4 && b.IsLastAge && b.AgeName == "Cyber-Interstellar Age" && PlotsText(core) == "4,4,4"
                && Math.Abs(core.WorkBonus - 0.15) < 1e-9 && b.TryBuyLandmark() == Idle.BuildingSystem.BuyResult.LastAge
                && double.IsInfinity(b.NextPrice) && ageEvents == 4,
                $"age {b.Age}, plots {PlotsText(core)}, age events {ageEvents}");

            // ---- Session: save v4 + migration ----
            var sc = s.Core;
            double keep = sc.State.coins;
            sc.State.coins = 500 + 500 + 8000;
            bool sOk = s.Buildings.TryBuyBuilding(1) == Idle.BuildingSystem.BuyResult.Bought
                       && s.Buildings.TryBuyBuilding(2) == Idle.BuildingSystem.BuyResult.Bought
                       && s.Buildings.TryBuyLandmark() == Idle.BuildingSystem.BuyResult.Bought;
            sc.State.coins = keep;
            var loaded = SaveSystem.Load(s.Slot);
            Check("buildings: age and plots saved in the slot (save v4, saved at once on purchase)", sOk && loaded != null && loaded.version >= 4
                && loaded.idle.age == 1 && loaded.idle.plots != null && loaded.idle.plots.Length == 3
                && loaded.idle.plots[0] == 0 && loaded.idle.plots[1] == 1 && loaded.idle.plots[2] == 1,
                loaded == null ? "no save" : $"v{loaded.version} age {loaded.idle.age} plots {string.Join(",", loaded.idle.plots ?? new int[0])}");
            var v3 = JsonUtility.FromJson<SaveData>("{\"version\":3,\"idle\":{\"coins\":42,\"chestSearchActive\":true,\"autoExplore\":true}}");
            SaveSystem.Migrate(v3);
            var v3Core = new Idle.IdleCore(cfg, v3.idle, s.Core.Clock);
            Check("buildings: v3 save migrates (Wilderness Age, 3 empty plots, auto exploration kept)", v3.version == SaveData.CurrentVersion && v3.idle.age == 0
                && v3.idle.plots != null && v3.idle.plots.Length == 3 && PlotsText(v3Core) == "-1,-1,-1" && v3.idle.autoExplore
                && Math.Abs(v3.idle.coins - 42) < 1e-9, $"v{v3.version} plots {PlotsText(v3Core)}");
        }

        /// <summary>
        /// P3-W7 pets pick up trash (GDD 5.2, Prototype 3 Scope acceptance 7). Standalone cores on a manual clock (live =
        /// IdleCore.Tick frames of 1 s at 60x = 1 game minute each; offline = Settle / Demo "Skip"): v2 numbers, a level-1
        /// pet clears one piece per 60 live minutes and pays 5, nothing while the app is closed (also no progress), wakes up
        /// after the return, levels make it faster, several pets add up, pets and the Player never take the same piece, the
        /// walk safety net. Then the live session at 1800x (real frames), save v5 and the v4 migration.
        /// Leaves the session with Cat Lv 2 (progress 0) for the phase 2 relaunch check.
        /// </summary>
        private IEnumerator PetChecks(GameSession s)
        {
            var cfg = new Idle.IdleConfig();
            Profile.Cosmetic Pet(string id) => Array.Find(Profile.ProfileSystem.Pets, c => c.id == id);
            double[] mins = { cfg.PetClearMinutesAt(1), cfg.PetClearMinutesAt(2), cfg.PetClearMinutesAt(3), cfg.PetClearMinutesAt(8), cfg.PetClearMinutesAt(12) };
            double[] costs = Enumerable.Range(2, 11).Select(cfg.PetLevelCost).ToArray();
            Check("pets: v2 numbers (60 / 54 / 48.6 min, L8 28.7, L12 18.8; levels 500 / 750 / 1,130 .. 28,830; Cat / Dog 1,500, Bird 3,000, Turtle 5,000)",
                Math.Abs(mins[0] - 60) < 1e-9 && Math.Abs(mins[1] - 54) < 1e-9 && Math.Abs(mins[2] - 48.6) < 1e-9
                && Math.Abs(mins[3] - 28.7) < 0.05 && Math.Abs(mins[4] - 18.8) < 0.05 && mins[3] < cfg.trashGrowHours * 60
                && costs.SequenceEqual(new double[] { 500, 750, 1130, 1690, 2530, 3800, 5700, 8540, 12810, 19220, 28830 })
                && Pet("cat").price == 1500 && Pet("dog").price == 1500 && Pet("bird").price == 3000 && Pet("turtle").price == 5000
                && Math.Abs(s.Config.petClearMinutesLevel1 - 60) < 1e-9 && Math.Abs(s.Config.petLevelBaseCost - 500) < 1e-9,
                $"min {string.Join(" / ", mins.Select(m => m.ToString("0.##")))}, cost {string.Join(" / ", costs)}");

            // ---- Standalone world: core + trash + profile + pets on a manual clock ----
            cfg.baseCoinsPerHour = 0; // no passive income, so coin checks see only what the pets pay
            var clock = new Idle.ManualGameClock(1_000_000_000L);
            var st = new Idle.IdleState { lastCreditUtcMs = clock.UtcNowMs };
            var core = new Idle.IdleCore(cfg, st, clock);
            var trash = new Idle.TrashSystem(core, new Idle.TrashState(), new Idle.SystemGameRandom(11));
            core.Trash = trash;
            var profile = new Profile.ProfileSystem(core, new Profile.ProfileState());
            var pets = new Profile.PetSystem(core, trash, profile, new Profile.PetState());
            core.SetDemoTier(1); // 60x: one 1-s frame = one game minute
            void Live(int minutes) { for (int i = 0; i < minutes; i++) { clock.AdvanceSeconds(1); core.Tick(); } }

            st.coins = 1500;
            bool adopted = profile.BuyAndEquip(Pet("cat"));
            trash.SetPieces(10);
            Live(59);
            Check("pets: a bought pet starts at level 1 (1,500 spent) and clears nothing in its first 59 live minutes",
                adopted && pets.Level("cat") == 1 && pets.OwnedCount == 1 && pets.State.totalCleared == 0 && st.coins < 1e-9,
                $"level {pets.Level("cat")}, cleared {pets.State.totalCleared}, coins {st.coins}");
            Live(1);
            double coinsAfterOne = st.coins;
            Check("pets: level 1 clears one piece per 60 live minutes and pays 5 like the Player",
                pets.State.totalCleared == 1 && trash.State.totalCleared == 1 && Math.Abs(coinsAfterOne - 5) < 1e-6,
                $"cleared {pets.State.totalCleared}, coins {coinsAfterOne:F4}");
            Live(180);
            Check("pets: 3 more live hours -> 3 more pieces (4 in all)", pets.State.totalCleared == 4, $"cleared {pets.State.totalCleared}");

            // Offline: settles never move pets (they sleep); trash still grows.
            trash.SetPieces(10);
            int clearedBefore = pets.State.totalCleared;
            double progressBefore = pets.Progress01("cat");
            core.DemoSkipHours(10);
            clock.AdvanceSeconds(5 * 3600); // 5 h away, then the next frame: a gap = settle, not live
            core.Tick();
            Check("pets: nothing while the app is closed (10 h Skip + 5 h gap: trash 10 -> 40, no piece cleared, no progress)",
                pets.State.totalCleared == clearedBefore && trash.Count == 40 && Math.Abs(pets.Progress01("cat") - progressBefore) < 1e-9,
                $"cleared {pets.State.totalCleared - clearedBefore}, trash {trash.Count}, progress {progressBefore:F3} -> {pets.Progress01("cat"):F3}");
            core.DemoSkipHours(30);
            bool fullOffline = trash.IsFull && pets.State.totalCleared == clearedBefore;
            Live(60);
            Check("pets: a day away still fills the island (48); back in the app the pet wakes up and clears (exploring resumes)",
                fullOffline && pets.State.totalCleared == clearedBefore + 1 && !trash.IsFull && !core.TrashBlocksSearch,
                $"full offline {fullOffline}, cleared {pets.State.totalCleared - clearedBefore}, trash {trash.Count}");

            // Levels
            st.coins = 499;
            var refused = pets.TryLevelUp("cat");
            st.coins = 500;
            var leveled = pets.TryLevelUp("cat");
            Check("pets: level 2 costs 500 (499 refused) -> 54 min per piece",
                refused == Profile.PetSystem.LevelResult.TooFewCoins && leveled == Profile.PetSystem.LevelResult.Done && pets.Level("cat") == 2
                && st.coins < 1e-9 && Math.Abs(pets.MinutesPerPiece("cat") - 54) < 1e-9 && pets.TryLevelUp("dog") == Profile.PetSystem.LevelResult.NotOwned,
                $"{refused} / {leveled}, level {pets.Level("cat")}, coins {st.coins}");
            Check("pets: a higher level clears faster (3 live hours: Lv 1 = 3, Lv 2 = 3, Lv 8 = 6 pieces)",
                PiecesIn(cfg, 1, 180) == 3 && PiecesIn(cfg, 2, 180) == 3 && PiecesIn(cfg, 8, 180) == 6 && PiecesIn(cfg, 12, 180) == 9,
                $"{PiecesIn(cfg, 1, 180)} / {PiecesIn(cfg, 2, 180)} / {PiecesIn(cfg, 8, 180)} / {PiecesIn(cfg, 12, 180)}");

            // Several pets, claims
            st.coins = 1500;
            profile.BuyAndEquip(Pet("dog"));
            trash.SetPieces(20);
            foreach (var p in pets.State.pets) p.workHours = 0;
            pets.State.pets.Find(p => p.id == "cat").level = 1;
            int c0 = pets.State.totalCleared;
            Live(120);
            Check("pets: several pets add up (Cat + Dog Lv 1, 2 live hours -> 4 pieces)", pets.State.totalCleared - c0 == 4 && pets.OwnedCount == 2,
                $"cleared {pets.State.totalCleared - c0}");

            core.Trash = null; // no regrowth from here: the claim checks need an exact piece count
            trash.SetPieces(1);
            int only = trash.FirstOccupied();
            bool playerClaim = trash.TryReserve(only, Idle.TrashClearer.Player);
            c0 = pets.State.totalCleared;
            Live(70);
            bool petsWaited = pets.State.totalCleared == c0 && trash.IsOccupied(only) && pets.Progress01("cat") >= 1 && pets.Progress01("dog") >= 1;
            trash.Clear(only, Idle.TrashClearer.Player);
            Check("pets: never the Player's piece (the only piece is the Player's errand: pets wait ready, the Player clears it)",
                playerClaim && petsWaited && trash.Count <= 1, $"claim {playerClaim}, waited {petsWaited}, trash {trash.Count}");

            pets.HasWalker = true;
            trash.SetPieces(2);
            Live(1);
            int catSlot = pets.TargetOf("cat"), dogSlot = pets.TargetOf("dog");
            bool playerBlocked = catSlot >= 0 && !trash.TryReserve(catSlot, Idle.TrashClearer.Player) && trash.IsReservedByPet(catSlot);
            double walkCoins = pets.CompletePickup("cat");
            Check("pets: two pets never pick the same piece, a pet's piece cannot be tapped, arrival pays 5",
                catSlot >= 0 && dogSlot >= 0 && catSlot != dogSlot && playerBlocked && Math.Abs(walkCoins - 5) < 1e-9 && !trash.IsOccupied(catSlot),
                $"cat {catSlot}, dog {dogSlot}, blocked {playerBlocked}, coins {walkCoins}");
            pets.Tick(9, 0);
            bool stillWalking = pets.TargetOf("dog") == dogSlot && trash.IsOccupied(dogSlot);
            pets.Tick(1.5, 0);
            Check("pets: walk safety net (no arrival report -> cleared after 10 s)", stillWalking && pets.TargetOf("dog") < 0 && !trash.IsOccupied(dogSlot),
                $"walking at 9 s {stillWalking}, target {pets.TargetOf("dog")}");

            // ---- Live session: real frames at 1800x (no map in this scene: pickups clear at once) ----
            var sc = s.Core;
            double keep = sc.State.coins;
            sc.State.coins = 1500;
            bool sAdopt = s.Profile.BuyAndEquip(Pet("cat"));
            s.Trash.SetPieces(20);
            int liveDone = 0;
            Action<string, int, double> onDone = (id, slot, coins) => liveDone++;
            s.Pets.OnPickupDone += onDone;
            int trashClearedBefore = s.Trash.State.totalCleared;
            sc.SetDemoTier(2);
            yield return new WaitForSecondsRealtime(3.5f); // ~1.75 game h: Lv 1 = 1 piece, trash grows ~3
            sc.SetDemoTier(0);
            s.Pets.OnPickupDone -= onDone;
            Check("pets: clears trash while the app is open (session, live frames at 1800x for 3.5 s -> 1 piece)",
                sAdopt && liveDone == 1 && s.Pets.State.totalCleared == 1 && s.Trash.State.totalCleared - trashClearedBefore == 1,
                $"adopted {sAdopt}, cleared {liveDone}, trash {s.Trash.Count}");
            sc.State.coins = 500;
            s.Pets.TryLevelUp("cat");
            s.Pets.State.pets.ForEach(p => p.workHours = 0); // phase 2 relaunch: no pickup within its few live seconds
            sc.State.coins = keep;
            s.Save();
            var loaded = SaveSystem.Load(s.Slot);
            var lc = loaded?.pets?.pets?.Find(p => p.id == "cat");
            Check("pets: pet levels saved in the slot (save v5+: Cat Lv 2, owned in the profile)", loaded != null && loaded.version >= 5 && lc != null
                && lc.level == 2 && loaded.profile.unlocked.Contains("Pet:cat") && loaded.pets.totalCleared == 1,
                loaded == null ? "no save" : $"v{loaded.version}, cat {(lc == null ? "missing" : "Lv " + lc.level)}");

            var v4 = JsonUtility.FromJson<SaveData>("{\"version\":4,\"profile\":{\"pet\":\"dog\",\"unlocked\":[\"Color:gold\",\"Pet:dog\",\"Pet:turtle\"]}}");
            SaveSystem.Migrate(v4);
            var v4Core = new Idle.IdleCore(cfg, v4.idle, clock);
            var v4Pets = new Profile.PetSystem(v4Core, new Idle.TrashSystem(v4Core, v4.trash, new Idle.SystemGameRandom(3)),
                new Profile.ProfileSystem(v4Core, v4.profile), v4.pets);
            var v4None = JsonUtility.FromJson<SaveData>("{\"version\":4}");
            SaveSystem.Migrate(v4None);
            Check("pets: v4 save keeps its pets at level 1 (dog + turtle owned -> Lv 1, cat not owned; no pets -> none)",
                v4.version == SaveData.CurrentVersion && v4.pets.pets.Count == 2 && v4Pets.Level("dog") == 1 && v4Pets.Level("turtle") == 1 && v4Pets.Level("cat") == 0
                && v4None.pets != null && v4None.pets.pets.Count == 0,
                $"v{v4.version}, {string.Join(",", v4.pets.pets.Select(p => p.id + ":" + p.level))}");
        }

        /// <summary>Pieces one pet of a level clears in N live game minutes on a fresh standalone island (always enough trash).</summary>
        private static int PiecesIn(Idle.IdleConfig cfg, int level, int minutes)
        {
            var clock = new Idle.ManualGameClock(5_000_000L);
            var core = new Idle.IdleCore(cfg, new Idle.IdleState { lastCreditUtcMs = clock.UtcNowMs }, clock);
            var trash = new Idle.TrashSystem(core, new Idle.TrashState(), new Idle.SystemGameRandom(5));
            core.Trash = trash;
            var ps = new Profile.ProfileState();
            ps.unlocked.Add("Pet:cat");
            var state = new Profile.PetState();
            state.pets.Add(new Profile.PetLevel { id = "cat", level = level });
            var pets = new Profile.PetSystem(core, trash, new Profile.ProfileSystem(core, ps), state);
            trash.SetPieces(20);
            core.SetDemoTier(1);
            for (int i = 0; i < minutes; i++) { clock.AdvanceSeconds(1); core.Tick(); }
            return pets.State.totalCleared;
        }

        private static string SpotsText(GameSession s) =>
            string.Join(",", s.Island.State.spots.Select(p => p.hasChest ? (p.isTutorial ? "T" : "C") : "-"));

        // ------------------------------------------------------------------

        private void Check(string name, bool ok, string detail = "")
        {
            if (ok) { passed++; Debug.Log($"{LogTag} PASS {name} {detail}"); }
            else Fail(name, detail);
        }

        private void Fail(string name, string detail)
        {
            failed++;
            Debug.LogWarning($"{LogTag} FAIL {name} {detail}");
        }

        private static void Log(string msg) => Debug.Log($"{LogTag} {msg}");

        private void Finish()
        {
            Debug.Log($"{LogTag} DONE phase {phase}: {passed} passed, {failed} failed");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#endif
        }
    }
}

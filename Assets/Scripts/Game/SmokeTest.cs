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
            public int petLevel;
            public string activePet;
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
            Check("upgrade: Coin Rate 1 costs 15 (cheap early level) -> 110/h", core.TryBuyCoinRate() && core.State.coinRateLevel == 1
                && Math.Abs(core.CoinsPerHour - 110) < 0.01 && Math.Abs(beforeUpgrade - core.State.coins - 15) < 0.01,
                $"{core.CoinsPerHour}/h, paid {beforeUpgrade - core.State.coins:F2}");

            // Exploration income (2026-12-06): the end of the onboarding opens exploring. The chest timer runs live on its
            // own; coins come from search taps until auto exploration is bought (no idle income before it).
            core.StartChestSearch();
            island.OnSearchStarted();
            Check("explore: a new player is manual (no auto, no idle income), the chest timer has an area, Tap a ?",
                core.State.chestSearchActive && !core.AutoExplore && core.SearchRunning && core.CanManualSearch
                && island.State.searchArea >= 0 && core.IdleCoinsPerHour == 0 && core.ChestProgress01 == 0, $"area {island.State.searchArea}");

            double idleBefore = core.State.coins;
            core.SetDemoTier(2);
            yield return new WaitForSecondsRealtime(1f); // 1800x for 1 s = 0.5 game h
            Check("explore: without auto no coins come in, but the chest timer runs live (1800x for 1 s)",
                Math.Abs(core.State.coins - idleBefore) < 1e-9 && core.State.chestSearchHours > 0.3,
                $"coins +{core.State.coins - idleBefore:F3}, chest timer {core.State.chestSearchHours:F3} h");
            core.SetDemoTier(0);

            int tripArea = 2;
            double tapBefore = core.State.coins, timerBefore = core.State.chestSearchHours;
            var tap = island.TryManualSearch(tripArea, out double tapPaid);
            Check("explore: one tap = one search, paid at once (Coin Rate 1 = 1.1 -> +1, 0.1 carried), the chest area moves there",
                tap == Idle.IdleCore.ManualSearch.Paid && Math.Abs(tapPaid - 1) < 1e-9 && Math.Abs(core.State.coins - tapBefore - 1) < 1e-9
                && Math.Abs(core.State.searchCoinCarry - 0.1) < 1e-6 && island.State.searchArea == tripArea
                && Math.Abs(core.State.chestSearchHours - timerBefore) < 1e-9,
                $"{tap} +{tapPaid}, carry {core.State.searchCoinCarry:F2}, area {island.State.searchArea}");
            for (int i = 0; i < 9; i++) island.TryManualSearch(tripArea, out _);
            Check("explore: no cooldown - 10 taps at 1.1 pay 11 coins (fraction carried), taps never move the chest timer",
                Math.Abs(core.State.coins - tapBefore - 11) < 1e-6 && Math.Abs(core.State.chestSearchHours - timerBefore) < 1e-9,
                $"+{core.State.coins - tapBefore:F2}");

            core.State.chestSearchHours = 0;
            core.SetDemoTier(2);
            float t0 = Time.realtimeSinceStartup;
            while (core.State.chestsWaiting < 1 && Time.realtimeSinceStartup - t0 < firstChestTimeout) yield return null;
            float firstChest = Time.realtimeSinceStartup - t0;
            Check("search: first chest in ~10 s at 1800x", core.State.chestsWaiting >= 1 && firstChest > 8.5f && firstChest < 12f, $"{firstChest:F1} s");
            Check("search: chest lands in the searched area", island.State.spots[tripArea].hasChest);
            Check("explore: after a chest the timer goes on in another free area, taps still work",
                core.SearchRunning && island.State.searchArea >= 0 && island.State.searchArea != tripArea && core.CanManualSearch
                && !island.IsExplorable(tripArea), $"area {island.State.searchArea}");
            yield return new WaitForSecondsRealtime(1f);
            Check("explore: the chest timer keeps running without taps", core.State.chestSearchHours > 0.3,
                $"chest timer {core.State.chestSearchHours:F4} h");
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
            int freeArea = island.PickFreeArea();
            Check("auto: manual search taps are refused while auto is ON; idle income = 110/h (Coin Rate 1)",
                island.TryManualSearch(freeArea, out double autoTap) == Idle.IdleCore.ManualSearch.AutoOn && autoTap == 0 && !core.CanManualSearch
                && Math.Abs(core.IdleCoinsPerHour - 110) < 1e-9, $"{core.IdleCoinsPerHour}/h");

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
                petLevel = core.State.petLevel, activePet = s.Pets.ActiveId, petsCleared = s.Pets.State.totalCleared,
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

            // Device test 1 (2026-12-06): cheap early levels (IdleConfig *EarlyCosts, placeholder), then the v2 curve one
            // level later (Economy Design tab 4 levels 1-12 shift to levels 5-16).
            double[] got =
            {
                cfg.UpgradeCost(C, 1), cfg.UpgradeCost(C, 2), cfg.UpgradeCost(C, 3), cfg.UpgradeCost(C, 12),
                cfg.UpgradeCost(E, 1), cfg.UpgradeCost(E, 2), cfg.UpgradeCost(E, 6), cfg.UpgradeCost(E, 12),
                cfg.UpgradeCost(L, 1), cfg.UpgradeCost(L, 3), cfg.UpgradeCost(L, 4), cfg.UpgradeCost(L, 12),
            };
            double[] want = { 15, 40, 100, 6740, 20, 60, 1200, 13670, 30, 200, 440, 26840 };
            Check("upgrade: early prices then the v2 curve (coin rate 15 / 40 / 100 .. L12 6,740; exploration 20 / 60 .. L6 1,200 .. L12 13,670; luck 30 .. L3 200 / L4 440 .. L12 26,840)",
                got.SequenceEqual(want), string.Join(",", got));
            Check("upgrade: the early table joins the old curve (level 5 = old level 1: 500 / 800 / 1,000; level 6 = old level 2: 730 / 1,200 / 1,600; Pet keeps 500 / 750)",
                cfg.UpgradeCost(C, 5) == 500 && cfg.UpgradeCost(E, 5) == 800 && cfg.UpgradeCost(L, 5) == 1000
                && cfg.UpgradeCost(C, 6) == 730 && cfg.UpgradeCost(E, 6) == 1200 && cfg.UpgradeCost(L, 6) == 1600
                && cfg.UpgradeCost(Idle.UpgradeKind.Pet, 1) == 500 && cfg.UpgradeCost(Idle.UpgradeKind.Pet, 2) == 750,
                $"{cfg.UpgradeCost(C, 5)}/{cfg.UpgradeCost(C, 6)}, {cfg.UpgradeCost(E, 5)}/{cfg.UpgradeCost(E, 6)}, {cfg.UpgradeCost(L, 5)}/{cfg.UpgradeCost(L, 6)}");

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
            core.State.coins = 29;
            bool refused = !core.TryBuyUpgrade(L) && core.State.luckLevel == 0 && Math.Abs(core.State.coins - 29) < 1e-9;
            Check("upgrade: too few coins (29 < luck 30) buys nothing", refused, $"coins {core.State.coins}, luck {core.State.luckLevel}");

            // Buy one level of each with exactly enough coins.
            int events = 0;
            System.Action<Idle.UpgradeKind, int> count = (k, lv) => events++;
            core.OnUpgraded += count;
            double rateBefore = core.CoinsPerHour;
            core.State.coins = cfg.UpgradeCost(C, 2) + cfg.UpgradeCost(E, 1) + cfg.UpgradeCost(L, 1); // 40 + 20 + 30
            bool okC = core.TryBuyUpgrade(C), okE = core.TryBuyUpgrade(E);
            double rateAfterE = core.CoinsPerHour;
            bool okL = core.TryBuyUpgrade(L);
            core.OnUpgraded -= count;
            Check("upgrade: one tap each buys one level, spends the exact price (90 -> 0)",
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
            var cfg = new Idle.IdleConfig();
            var clock = s.Core.Clock;
            const Idle.IdleCore.ManualSearch Paid = Idle.IdleCore.ManualSearch.Paid;

            var locked = new Idle.IdleCore(cfg, new Idle.IdleState(), clock);
            Check("explore: search taps locked until the onboarding opens exploring (its guided tap still pays 1)",
                locked.TryManualSearch(out _) == Idle.IdleCore.ManualSearch.Locked && !locked.CanManualSearch
                && locked.TryManualSearch(out double tutorialTap, tutorial: true) == Paid && Math.Abs(tutorialTap - 1) < 1e-9);

            var st = new Idle.IdleState { chestSearchActive = true };
            var core = new Idle.IdleCore(cfg, st, clock);
            Check("search: v2 numbers (1 coin a search, +10% per Coin Rate level, auto every 36 s = 100/h; Lv 10 = 2 coins = 200/h)",
                cfg.searchCoins == 1 && cfg.autoSearchSeconds == 36 && cfg.manualSearchSeconds == 1.5 && core.SearchCoins == 1
                && Math.Abs(core.CoinsPerHour - 100) < 1e-9 && Math.Abs(cfg.SearchCoinsAt(10) - 2) < 1e-9 && Math.Abs(cfg.CoinsPerHourAt(10) - 200) < 1e-9,
                $"{core.SearchCoins} / search, {core.CoinsPerHour}/h");
            core.DemoSkipHours(10);
            Check("explore: manual (no auto), 10 h away: no coins and the chest timer does not run offline",
                st.coins == 0 && st.chestsWaiting == 0 && st.chestSearchHours < 1e-9, $"coins {st.coins}, timer {st.chestSearchHours:F2} h");

            st.coinRateLevel = 3; // 1.3 coins a search
            var paidTaps = new System.Collections.Generic.List<double>();
            for (int i = 0; i < 10; i++) { core.TryManualSearch(out double p); paidTaps.Add(p); }
            Check("explore: 10 taps at 1.3 pay 13 whole coins (1 or 2 each, the fraction carried)",
                Math.Abs(st.coins - 13) < 1e-6 && paidTaps.All(p => p == 1 || p == 2) && st.searchCoinCarry < 1e-6,
                $"{string.Join(",", paidTaps)} -> {st.coins}");
            st.coinRateLevel = 0;
            st.coins = 0;

            var trash = new Idle.TrashSystem(core, new Idle.TrashState(), new Idle.SystemGameRandom(7));
            core.Trash = trash;
            trash.SetPieces(cfg.trashCapacity);
            var refusedTrash = core.TryManualSearch(out _);
            trash.SetPieces(cfg.trashCapacity - 1);
            bool okAfterClear = core.TryManualSearch(out _) == Paid;
            core.Trash = null;
            Check("explore: island full of trash -> search tap refused; one piece fewer -> paid",
                refusedTrash == Idle.IdleCore.ManualSearch.TrashFull && okAfterClear, $"{refusedTrash}, then {okAfterClear}");
            st.coins = 0;

            st.coins = cfg.autoExploreCost;
            bool bought = core.TryBuyAutoExplore();
            core.DemoSkipHours(2);
            Check("auto: offline income = 100/h x time away (2 h -> 200), the chest timer runs offline too",
                bought && st.autoExplore && Math.Abs(st.coins - 200) < 1e-6 && Math.Abs(st.chestSearchHours - 2) < 1e-6,
                $"coins {st.coins:F2}, timer {st.chestSearchHours:F2} h");
            core.DemoSkipHours(30);
            Check("auto: offline is capped at 24 h (30 h away -> +2,400); chests fill all 3 slots, then the timer waits",
                Math.Abs(st.coins - 2600) < 1e-6 && st.chestsWaiting == 3 && !core.SearchRunning, $"coins {st.coins:F2}, waiting {st.chestsWaiting}");

            st.chestsWaiting = 0;
            st.chestSearchHours = 0;
            st.explorationLevel = 3; // 5 h x 0.92^3 = 3.89 h
            core.DemoSkipHours(3.8);
            bool notYet = st.chestsWaiting == 0;
            core.DemoSkipHours(0.1);
            Check("explore: the exploration level shortens the chest timer (Lv 3: found after 3.89 h, not at 3.8 h)",
                notYet && st.chestsWaiting == 1, $"waiting {st.chestsWaiting}");
            st.explorationLevel = 0;

            // ---- Auto column ON / OFF (review decision 2026-12-06) ----
            st.chestsWaiting = 0;
            st.chestSearchHours = 0;
            int toggles = 0;
            core.OnAutoExploreToggled += _ => toggles++;
            core.DemoSkipHours(2); // chest timer at 2 of 5 h
            bool off = core.SetAutoExplore(false);
            double coinsBefore = st.coins;
            core.DemoSkipHours(10);
            Check("auto: OFF = manual: 10 h away pays nothing and the chest timer waits (2 h kept), switching costs nothing",
                off && !core.AutoExplore && core.AutoExploreOwned && st.autoExploreOff && Math.Abs(st.coins - coinsBefore) < 1e-9
                && Math.Abs(st.chestSearchHours - 2) < 1e-6 && st.chestsWaiting == 0 && core.CanManualSearch && toggles == 1,
                $"coins +{st.coins - coinsBefore:F2}, timer {st.chestSearchHours:F3} h");
            Check("auto: OFF, search taps pay again", core.TryManualSearch(out double offTap) == Paid && Math.Abs(offTap - 1) < 1e-9);
            bool on = core.SetAutoExplore(true);
            coinsBefore = st.coins;
            core.DemoSkipHours(3);
            Check("auto: ON again: offline income and chest timer resume (3 h -> +300, chest at 5 h); same state changes nothing",
                on && core.AutoExplore && !st.autoExploreOff && st.chestsWaiting == 1 && Math.Abs(st.coins - coinsBefore - 300) < 1e-6
                && !core.SetAutoExplore(true) && toggles == 2, $"waiting {st.chestsWaiting}, +{st.coins - coinsBefore:F2}, toggles {toggles}");
            var notOwned = new Idle.IdleCore(cfg, new Idle.IdleState { chestSearchActive = true }, clock);
            Check("auto: the switch does nothing before the purchase", !notOwned.SetAutoExplore(true) && !notOwned.AutoExplore);
            st.chestsWaiting = 3;

            // ---- Chest contents shift from coins to cards with luck (GDD 5.1, Economy Design tab 4) ----
            var w0 = cfg.ChestSlotWeightsAt(0);
            Check("chest: v2 numbers (slot weights 70 / 25 / 5 at luck 0, FIXED 150 coins a coin slot, worst chest 450)",
                Math.Abs(w0.coins - 70) < 1e-9 && Math.Abs(w0.card - 25) < 1e-9 && Math.Abs(w0.pack - 5) < 1e-9
                && Math.Abs(cfg.chestCoinReward - 150) < 1e-9 && Math.Abs(cfg.autoExploreCost - 1000) < 1e-9, $"{w0}, {cfg.chestCoinReward}");
            // Chest coins do not scale with income (exploration income 2026-12-06 reverted the 1.5 h rule): Coin Rate Lv 3
            // still pays 150 a coin slot, manual = auto.
            {
                var lv3 = new Idle.IdleCore(cfg, new Idle.IdleState { coinRateLevel = 3 }, clock);
                var lv3Cards = new Cards.CardSystem(lv3, Cards.CardCatalog.CreateMvp(), new Cards.CardCollectionState(), new Idle.SystemGameRandom(77));
                double paid = -1;
                for (int i = 0; i < 40 && paid < 0; i++)
                {
                    lv3.State.chestsWaiting = 1;
                    foreach (var slot in lv3Cards.OpenChest().slots) if (slot.kind == Cards.ChestSlotKind.Coins) paid = slot.coins;
                }
                Check("chest: a coin slot pays a fixed 150 also at Coin Rate Lv 3", Math.Abs(paid - 150) < 1e-9, $"paid {paid}");
            }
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

            // ---- Card draws: economy v2 rarity 72 / 21 / 7, Special pity 70 (review decision 2026-12-06) ----
            Check("cards: v2 numbers (rarity 72 / 21 / 7, Special pity 70) in code and in the scene config",
                cfg.rarityWeightCommon == 72 && cfg.rarityWeightTreasured == 21 && cfg.rarityWeightSpecial == 7 && cfg.specialPityDraws == 70
                && s.Config.rarityWeightCommon == 72 && s.Config.rarityWeightSpecial == 7 && s.Config.specialPityDraws == 70,
                $"scene {s.Config.rarityWeightCommon} / {s.Config.rarityWeightTreasured} / {s.Config.rarityWeightSpecial}, pity {s.Config.specialPityDraws}");
            var drawCards = new Cards.CardSystem(new Idle.IdleCore(cfg, new Idle.IdleState(), clock), Cards.CardCatalog.CreateMvp(),
                new Cards.CardCollectionState(), new Idle.SystemGameRandom(4242));
            int[] byRarity = new int[3];
            const int Draws = 6000;
            for (int i = 0; i < Draws; i++) { var d = drawCards.DrawCard(); if (!d.fromPity) byRarity[(int)d.card.rarity]++; }
            float drawn = byRarity[0] + byRarity[1] + byRarity[2];
            float pc = 100f * byRarity[0] / drawn, pt = 100f * byRarity[1] / drawn, ps = 100f * byRarity[2] / drawn;
            Check("cards: 6,000 draws roll about 72% Common / 21% Treasured / 7% Special",
                Math.Abs(pc - 72) < 2.5 && Math.Abs(pt - 21) < 2.5 && Math.Abs(ps - 7) < 1.5, $"{pc:F1} / {pt:F1} / {ps:F1}");
            var pityCards = new Cards.CardSystem(new Idle.IdleCore(cfg, new Idle.IdleState(), clock), Cards.CardCatalog.CreateMvp(),
                new Cards.CardCollectionState(), new Idle.SystemGameRandom(7));
            // Trigger point: 69 draws without a new Special -> normal roll; 70 -> the next draw is a forced new Special.
            pityCards.State.drawsSinceNewSpecial = 69;
            var beforePity = pityCards.DrawCard();
            pityCards.State.drawsSinceNewSpecial = 70;
            var atPity = pityCards.DrawCard();
            Check("cards: pity fires at 70 draws without a new Special (69 = normal roll), the forced card is a new Special",
                !beforePity.fromPity && atPity.fromPity && atPity.isNew && atPity.card.rarity == Cards.CardRarity.Special
                && pityCards.State.drawsSinceNewSpecial == 0, $"69: pity {beforePity.fromPity}, 70: {atPity.card.id} pity {atPity.fromPity}");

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
            Check("explore: v3 saves stay manual; the old trip flag is cleared (a tap is one search now)", !v3Trip.idle.autoExplore && !v3Trip.idle.tripActive);

            // Auto switch saved at once; saves from before the switch existed (owned, no field) load as ON.
            bool sessionOff = s.Core.SetAutoExplore(false);
            var loadedOff = SaveSystem.Load(s.Slot);
            s.Core.SetAutoExplore(true);
            var loadedOn = SaveSystem.Load(s.Slot);
            var v6Owned = JsonUtility.FromJson<SaveData>("{\"version\":6,\"onboardingDone\":true,\"idle\":{\"chestSearchActive\":true,\"autoExplore\":true}}");
            SaveSystem.Migrate(v6Owned);
            var v6Core = new Idle.IdleCore(cfg, v6Owned.idle, clock);
            Check("auto: the ON / OFF switch is saved at once; old saves that own auto keep it ON",
                sessionOff && loadedOff != null && loadedOff.idle.autoExploreOff && loadedOn != null && !loadedOn.idle.autoExploreOff
                && s.Core.AutoExplore && v6Core.AutoExplore && v6Core.AutoExploreOwned,
                $"off saved {loadedOff?.idle.autoExploreOff}, on saved {!loadedOn?.idle.autoExploreOff}, v6 auto {v6Core.AutoExplore}");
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
            Check("onboarding: v5 -> current, a finished onboarding stays finished", done5.version == SaveData.CurrentVersion && done5.onboardingDone);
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
            double rate = core.CoinsPerHour; // 120/h at Coin Rate 2 (UpgradeChecks) x 1.05 Campfire (BuildingChecks) = 126/h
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
            Check("relaunch: Pet upgrade level and the pet with the Player kept, it cleared nothing while the app was closed",
                snap.petLevel == 1 && core.State.petLevel == 1 && snap.activePet == "cat" && s.Pets.ActiveId == "cat"
                && s.Pets.State.totalCleared == snap.petsCleared && s.Trash.State.occupiedMask == snap.trashMask,
                $"pet Lv {core.State.petLevel} vs {snap.petLevel}, with {s.Pets.ActiveId}, cleared {s.Pets.State.totalCleared} vs {snap.petsCleared}");

            // Demo slot on / off
            var demo = FindObjectOfType<DemoMode>();
            if (demo == null) { Fail("demo", "no DemoMode"); yield break; }
            double mainCoins = core.State.coins;
            demo.SetActive(true);
            Check("demo: on = fresh demo slot", demo.IsActive && s.IsDemoSlot && core.State.coins < 0.01 && s.Trash.Count == 0,
                $"coins {core.State.coins}, trash {s.Trash.Count}");
            demo.SetTier(1);
            Check("demo: badge 60x DEMO", demo.BadgeText == "60x DEMO", demo.BadgeText);
            // Exploration income: the fresh demo slot has no auto exploration, so it earns only from taps (x the demo
            // multiplier). With auto switched on, 60x = one search every 0.6 s real.
            Check("demo: a search tap pays 60x (60 coins at 60x)", core.TryManualSearch(out double demoTap, tutorial: true) == Idle.IdleCore.ManualSearch.Paid
                && Math.Abs(demoTap - 60) < 1e-9, $"+{demoTap}");
            core.State.coins = 0;
            core.State.autoExplore = true;
            yield return new WaitForSecondsRealtime(1f);
            Check("demo: 60x income with auto (1 coin a search every 0.6 s -> 1-2 coins after ~1 s)", core.State.coins >= 1 && core.State.coins <= 2,
                $"{core.State.coins:F3} after ~1 s");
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
        /// The session core gets all three Wilderness buildings + the Stone landmark (the landmark is locked before; the
        /// phase 2 relaunch income check uses IdleCore.CoinsPerHour, which includes the +5% passive bonus).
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

            st.coins = 8000;
            Check("buildings: landmark locked until the 3 buildings of the age stand (0/3 built, 8,000 coins -> Locked, nothing spent)",
                b.TryBuyLandmark() == Idle.BuildingSystem.BuyResult.Locked && !b.LandmarkUnlocked && !b.CanBuyLandmark && b.Age == 0
                && Math.Abs(st.coins - 8000) < 1e-9, $"age {b.Age}, coins {st.coins}");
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

            st.coins = 1e6;
            Check("buildings: Stone Age landmark locked again with 1/3 Stone buildings (row shows why, nothing spent)",
                b.BuiltThisAge == 1 && b.TryBuyLandmark() == Idle.BuildingSystem.BuyResult.Locked && b.Age == 1 && Math.Abs(st.coins - 1e6) < 1e-9,
                $"built {b.BuiltThisAge}/3, age {b.Age}");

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
            sc.State.coins = 500 + 500 + 500 + 8000;
            bool sOk = s.Buildings.TryBuyBuilding(0) == Idle.BuildingSystem.BuyResult.Bought
                       && s.Buildings.TryBuyBuilding(1) == Idle.BuildingSystem.BuyResult.Bought
                       && s.Buildings.TryBuyBuilding(2) == Idle.BuildingSystem.BuyResult.Bought
                       && s.Buildings.TryBuyLandmark() == Idle.BuildingSystem.BuyResult.Bought;
            sc.State.coins = keep;
            var loaded = SaveSystem.Load(s.Slot);
            Check("buildings: age and plots saved in the slot (save v4, saved at once on purchase)", sOk && loaded != null && loaded.version >= 4
                && loaded.idle.age == 1 && loaded.idle.plots != null && loaded.idle.plots.Length == 3
                && loaded.idle.plots[0] == 1 && loaded.idle.plots[1] == 1 && loaded.idle.plots[2] == 1,
                loaded == null ? "no save" : $"v{loaded.version} age {loaded.idle.age} plots {string.Join(",", loaded.idle.plots ?? new int[0])}");
            var v3 = JsonUtility.FromJson<SaveData>("{\"version\":3,\"idle\":{\"coins\":42,\"chestSearchActive\":true,\"autoExplore\":true}}");
            SaveSystem.Migrate(v3);
            var v3Core = new Idle.IdleCore(cfg, v3.idle, s.Core.Clock);
            Check("buildings: v3 save migrates (Wilderness Age, 3 empty plots, auto exploration kept)", v3.version == SaveData.CurrentVersion && v3.idle.age == 0
                && v3.idle.plots != null && v3.idle.plots.Length == 3 && PlotsText(v3Core) == "-1,-1,-1" && v3.idle.autoExplore
                && Math.Abs(v3.idle.coins - 42) < 1e-9, $"v{v3.version} plots {PlotsText(v3Core)}");
        }

        /// <summary>
        /// Pets pick up trash (GDD 5.2; P3-W7 reworked by the 2026-12-06 review). Standalone cores on a manual clock (live =
        /// IdleCore.Tick frames of 1 s at 60x = 1 game minute each; offline = Settle / Demo "Skip"): numbers (all pets
        /// 1,500, X = 60 min, N = 1 + level, Pet upgrade 500 / 750 / 1,130), the pet with the Player clears one piece per
        /// 60 live minutes and pays 5, nothing while the app is closed, wakes up after the return, the Pet upgrade raises
        /// the pieces per interval, only ONE pet works (switching pets, "No pet"), the Player's piece is never taken, the
        /// walk safety net, a walk dropped when the pet goes home. Then the live session at 1800x (real frames), save v7
        /// and the v6 / v4 migrations. Leaves the session with the Cat with the Player and Pet upgrade Lv 1 for phase 2.
        /// </summary>
        private IEnumerator PetChecks(GameSession s)
        {
            var cfg = new Idle.IdleConfig();
            Profile.Cosmetic Pet(string id) => Array.Find(Profile.ProfileSystem.Pets, c => c.id == id);
            double[] costs = Enumerable.Range(1, 4).Select(l => cfg.UpgradeCost(Idle.UpgradeKind.Pet, l)).ToArray();
            Check("pets: numbers (all four pets 1,500; X = 60 min; N = 1 / 2 / 6 at Pet Lv 0 / 1 / 5; Pet upgrade 500 / 750 / 1,130 / 1,690)",
                Pet("cat").price == 1500 && Pet("dog").price == 1500 && Pet("bird").price == 1500 && Pet("turtle").price == 1500
                && Math.Abs(cfg.petClearMinutes - 60) < 1e-9 && cfg.PetPiecesAt(0) == 1 && cfg.PetPiecesAt(1) == 2 && cfg.PetPiecesAt(5) == 6
                && costs.SequenceEqual(new double[] { 500, 750, 1130, 1690 })
                && Math.Abs(s.Config.petClearMinutes - 60) < 1e-9 && s.Config.petPiecesPerLevel == 1 && Math.Abs(s.Config.petUpgradeBaseCost - 500) < 1e-9,
                $"cost {string.Join(" / ", costs)}, scene X {s.Config.petClearMinutes}");

            // ---- Standalone world: core + trash + profile + pets on a manual clock ----
            cfg.searchCoins = 0; // no search income, so coin checks see only what the pets pay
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
            bool noPetYet = !pets.AnyOwned && pets.ActiveId == null;
            bool adopted = profile.BuyAndEquip(Pet("cat"));
            trash.SetPieces(10);
            Live(59);
            Check("pets: adopting (1,500) takes the pet along; it clears nothing in its first 59 live minutes",
                noPetYet && adopted && pets.ActiveId == "cat" && pets.AnyOwned && pets.State.totalCleared == 0 && st.coins < 1e-9,
                $"active {pets.ActiveId}, cleared {pets.State.totalCleared}, coins {st.coins}");
            Live(1);
            double coinsAfterOne = st.coins;
            Check("pets: Pet Lv 0 clears 1 piece per 60 live minutes and pays 5 like the Player",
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

            // Pet upgrade on the sidebar: more pieces per interval.
            st.coins = 499;
            bool refused = !core.TryBuyUpgrade(Idle.UpgradeKind.Pet);
            st.coins = 500;
            bool bought = core.TryBuyUpgrade(Idle.UpgradeKind.Pet);
            Check("pets: Pet upgrade Lv 1 costs 500 (499 refused) -> 2 trash per 60 min",
                refused && bought && st.petLevel == 1 && pets.PiecesPerInterval == 2 && st.coins < 1e-9 && core.NextUpgradeCost(Idle.UpgradeKind.Pet) == 750,
                $"level {st.petLevel}, N {pets.PiecesPerInterval}, coins {st.coins}");
            Check("pets: the Pet upgrade raises the NUMBER per interval (3 live hours: Lv 0 = 3, Lv 1 = 6, Lv 4 = 15 pieces)",
                PiecesIn(cfg, 0, 180) == 3 && PiecesIn(cfg, 1, 180) == 6 && PiecesIn(cfg, 4, 180) == 15,
                $"{PiecesIn(cfg, 0, 180)} / {PiecesIn(cfg, 1, 180)} / {PiecesIn(cfg, 4, 180)}");
            st.petLevel = 0;

            // Only one pet with the Player.
            st.coins = 1500;
            profile.BuyAndEquip(Pet("dog"));
            trash.SetPieces(20);
            foreach (var p in pets.State.pets) { p.workHours = 0; p.piecesLeft = 0; }
            int c0 = pets.State.totalCleared;
            Live(120);
            Check("pets: only ONE pet works (Dog adopted = with the Player, Cat stays home: 2 live hours -> 2 pieces, Cat no progress)",
                pets.ActiveId == "dog" && pets.OwnedCount == 2 && pets.State.totalCleared - c0 == 2 && pets.Progress01("cat") < 1e-9,
                $"active {pets.ActiveId}, cleared {pets.State.totalCleared - c0}, cat progress {pets.Progress01("cat"):F3}");
            profile.Equip(Pet("none"));
            c0 = pets.State.totalCleared;
            Live(120);
            bool noneWorks = pets.ActiveId == null && pets.State.totalCleared == c0;
            profile.Equip(Pet("cat"));
            Live(60);
            Check("pets: \"No pet\" = nobody clears (2 h -> 0); taking the Cat along again works (1 h -> 1)",
                noneWorks && pets.ActiveId == "cat" && pets.State.totalCleared == c0 + 1, $"none ok {noneWorks}, cleared {pets.State.totalCleared - c0}");

            core.Trash = null; // no regrowth from here: the claim checks need an exact piece count
            trash.SetPieces(1);
            int only = trash.FirstOccupied();
            bool playerClaim = trash.TryReserve(only, Idle.TrashClearer.Player);
            c0 = pets.State.totalCleared;
            Live(70);
            bool petWaited = pets.State.totalCleared == c0 && trash.IsOccupied(only) && pets.PiecesLeft("cat") > 0;
            trash.Clear(only, Idle.TrashClearer.Player);
            Check("pets: never the Player's piece (the only piece is the Player's errand: the pet waits ready, the Player clears it)",
                playerClaim && petWaited && trash.Count == 0, $"claim {playerClaim}, waited {petWaited}, trash {trash.Count}");

            pets.HasWalker = true;
            st.petLevel = 1; // a batch of 2
            foreach (var p in pets.State.pets) { p.workHours = 0; p.piecesLeft = 0; }
            trash.SetPieces(3);
            Live(60);
            int first = pets.TargetOf("cat");
            bool playerBlocked = first >= 0 && !trash.TryReserve(first, Idle.TrashClearer.Player) && trash.IsReservedByPet(first);
            double walkCoins = pets.CompletePickup("cat");
            Live(1);
            int second = pets.TargetOf("cat");
            Check("pets: a pet's piece cannot be tapped, arrival pays 5, the batch goes on with the next piece",
                first >= 0 && playerBlocked && Math.Abs(walkCoins - 5) < 1e-9 && !trash.IsOccupied(first) && second >= 0 && second != first,
                $"first {first}, second {second}, blocked {playerBlocked}, coins {walkCoins}");
            pets.Tick(9, 0);
            bool stillWalking = pets.TargetOf("cat") == second && trash.IsOccupied(second);
            pets.Tick(1.5, 0);
            Check("pets: walk safety net (no arrival report -> cleared after 10 s)", stillWalking && pets.TargetOf("cat") < 0 && !trash.IsOccupied(second),
                $"walking at 9 s {stillWalking}, target {pets.TargetOf("cat")}");
            foreach (var p in pets.State.pets) { p.workHours = 0; p.piecesLeft = 0; }
            Live(60);
            int walkSlot = pets.TargetOf("cat");
            profile.Equip(Pet("dog"));
            Check("pets: sending the walking pet home drops its walk (piece free again for anyone)",
                walkSlot >= 0 && pets.TargetOf("cat") < 0 && trash.IsFree(walkSlot) && pets.ActiveId == "dog",
                $"slot {walkSlot}, cat target {pets.TargetOf("cat")}, free {(walkSlot >= 0 && trash.IsFree(walkSlot))}");
            pets.HasWalker = false;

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
            yield return new WaitForSecondsRealtime(3.5f); // ~1.75 game h: Pet Lv 0 = 1 piece, trash grows ~3
            sc.SetDemoTier(0);
            s.Pets.OnPickupDone -= onDone;
            Check("pets: clears trash while the app is open (session, live frames at 1800x for 3.5 s -> 1 piece)",
                sAdopt && liveDone == 1 && s.Pets.State.totalCleared == 1 && s.Trash.State.totalCleared - trashClearedBefore == 1,
                $"adopted {sAdopt}, cleared {liveDone}, trash {s.Trash.Count}");
            sc.State.coins = 500;
            bool sUp = sc.TryBuyUpgrade(Idle.UpgradeKind.Pet); // saved at once (GameSession)
            var loadedUp = SaveSystem.Load(s.Slot);
            s.Pets.State.pets.ForEach(p => { p.workHours = 0; p.piecesLeft = 0; }); // phase 2: no pickup in its few live seconds
            sc.State.coins = keep;
            s.Save();
            var loaded = SaveSystem.Load(s.Slot);
            Check("pets: saved in the slot (save v7: Pet upgrade Lv 1 saved at once, Cat with the Player, owned in the profile)",
                sUp && loadedUp != null && loadedUp.idle.petLevel == 1 && loaded != null && loaded.version == 7 && loaded.idle.petLevel == 1
                && loaded.profile.pet == "cat" && loaded.profile.unlocked.Contains("Pet:cat") && loaded.pets.totalCleared == 1,
                loaded == null ? "no save" : $"v{loaded.version}, pet Lv {loaded.idle.petLevel}, with {loaded.profile.pet}");

            // v6 -> v7: the best old pet level becomes the Pet upgrade level; the pet with the Player = equipped if owned,
            // else the highest-level owned pet.
            var v6 = JsonUtility.FromJson<SaveData>("{\"version\":6,\"profile\":{\"pet\":\"none\",\"unlocked\":[\"Pet:cat\",\"Pet:dog\"]}," +
                "\"pets\":{\"pets\":[{\"id\":\"cat\",\"level\":3},{\"id\":\"dog\",\"level\":5}]}}");
            SaveSystem.Migrate(v6);
            var v6Eq = JsonUtility.FromJson<SaveData>("{\"version\":6,\"profile\":{\"pet\":\"cat\",\"unlocked\":[\"Pet:cat\",\"Pet:dog\"]}," +
                "\"pets\":{\"pets\":[{\"id\":\"cat\",\"level\":2},{\"id\":\"dog\",\"level\":4}]}}");
            SaveSystem.Migrate(v6Eq);
            Check("pets: v6 save migrates (Cat Lv 3 + Dog Lv 5, none equipped -> Pet upgrade Lv 4, Dog with the Player; equipped Cat stays)",
                v6.version == 7 && v6.idle.petLevel == 4 && v6.profile.pet == "dog" && v6Eq.idle.petLevel == 3 && v6Eq.profile.pet == "cat",
                $"{v6.idle.petLevel} {v6.profile.pet} / {v6Eq.idle.petLevel} {v6Eq.profile.pet}");

            var v4 = JsonUtility.FromJson<SaveData>("{\"version\":4,\"profile\":{\"pet\":\"dog\",\"unlocked\":[\"Color:gold\",\"Pet:dog\",\"Pet:turtle\"]}}");
            SaveSystem.Migrate(v4);
            var v4Core = new Idle.IdleCore(cfg, v4.idle, clock);
            var v4Pets = new Profile.PetSystem(v4Core, new Idle.TrashSystem(v4Core, v4.trash, new Idle.SystemGameRandom(3)),
                new Profile.ProfileSystem(v4Core, v4.profile), v4.pets);
            var v4None = JsonUtility.FromJson<SaveData>("{\"version\":4}");
            SaveSystem.Migrate(v4None);
            Check("pets: v4 save keeps its pets (dog + turtle owned, Dog with the Player, Pet upgrade Lv 0; no pets -> none)",
                v4.version == SaveData.CurrentVersion && v4.pets.pets.Count == 2 && v4Pets.ActiveId == "dog" && v4Pets.OwnedCount == 2
                && v4.idle.petLevel == 0 && v4None.pets != null && v4None.pets.pets.Count == 0 && v4None.idle.petLevel == 0,
                $"v{v4.version}, {string.Join(",", v4.pets.pets.Select(p => p.id))}, active {v4Pets.ActiveId}");
        }

        /// <summary>Pieces the pet with the Player clears in N live game minutes at a Pet upgrade level (always enough trash).</summary>
        private static int PiecesIn(Idle.IdleConfig cfg, int petLevel, int minutes)
        {
            var clock = new Idle.ManualGameClock(5_000_000L);
            var core = new Idle.IdleCore(cfg, new Idle.IdleState { lastCreditUtcMs = clock.UtcNowMs, petLevel = petLevel }, clock);
            var trash = new Idle.TrashSystem(core, new Idle.TrashState(), new Idle.SystemGameRandom(5));
            core.Trash = trash;
            var ps = new Profile.ProfileState { pet = "cat" };
            ps.unlocked.Add("Pet:cat");
            var pets = new Profile.PetSystem(core, trash, new Profile.ProfileSystem(core, ps), new Profile.PetState());
            trash.SetPieces(40);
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

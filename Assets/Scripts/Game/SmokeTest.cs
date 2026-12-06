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
    /// Phase 1: Reset slot 0, tutorial chest, pack, voice todo in the Work zone, finish it, Coin Rate,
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

            // Chest search at 1800x
            core.StartChestSearch();
            island.OnSearchStarted();
            int searchArea = island.State.searchArea;
            Check("search: area chosen", searchArea >= 0, $"area {searchArea}");

            core.SetDemoTier(2);
            float t0 = Time.realtimeSinceStartup;
            while (core.State.chestsWaiting < 1 && Time.realtimeSinceStartup - t0 < firstChestTimeout) yield return null;
            float firstChest = Time.realtimeSinceStartup - t0;
            Check("search: first chest in ~10 s at 1800x", core.State.chestsWaiting >= 1 && firstChest > 8.5f && firstChest < 12f, $"{firstChest:F1} s");
            Check("search: chest lands in the searched area", searchArea >= 0 && island.State.spots[searchArea].hasChest);
            Check("search: moved to another area", island.State.searchArea >= 0 && island.State.searchArea != searchArea,
                $"now {island.State.searchArea}");

            t0 = Time.realtimeSinceStartup;
            while (core.State.chestsWaiting < 3 && Time.realtimeSinceStartup - t0 < 2 * firstChestTimeout + 5) yield return null;
            Check("search: 3 areas full, search stops", core.State.chestsWaiting == 3 && island.State.spots.All(p => p.hasChest)
                && island.State.searchArea == -1 && core.ChestProgress01 == 0, $"waiting {core.State.chestsWaiting}");
            core.SetDemoTier(0);
            // 3 chests = 15 game hours at 1800x live -> about 30 pieces of trash (one per 30 min, x demo multiplier).
            Check("trash: grows live at 1800x", s.Trash.Count >= 28 && s.Trash.Count <= 32 && !s.Trash.IsFull, $"trash {s.Trash.Count}");

            // Open a chest
            int ownedBefore = cards.State.OwnedDistinct();
            var opened = island.OpenAt(1);
            Check("chest: opened, area 1 free, search resumes there", opened != null && opened.slots.Count == 3
                && core.State.chestsWaiting == 2 && !island.State.spots[1].hasChest && island.State.searchArea == 1,
                opened == null ? "null" : string.Join(",", opened.slots.Select(x => x.kind)));

            TrashChecks(s);
            ClockChecks(s);
            UpgradeChecks(s);

            // Snapshot for phase 2, then a real exit
            s.Save();
            var snap = new Snapshot
            {
                coins = core.State.coins, coinRateLevel = core.State.coinRateLevel, cardsOwned = cards.State.OwnedDistinct(),
                explorationLevel = core.State.explorationLevel, luckLevel = core.State.luckLevel,
                chestsWaiting = core.State.chestsWaiting, spots = SpotsText(s), savedUtcMs = core.State.lastCreditUtcMs,
                trashMask = s.Trash.State.occupiedMask,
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
                old.version == 2 && old.idle.coinRateLevel == 7 && old.idle.explorationLevel == 0 && old.idle.luckLevel == 0
                && Math.Abs(old.idle.coins - 1234.5) < 1e-9 && old.profile != null && old.cards != null,
                $"v{old.version} {old.idle.coinRateLevel}/{old.idle.explorationLevel}/{old.idle.luckLevel}");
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

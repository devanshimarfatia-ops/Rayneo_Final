using System.Collections;
using RayneoIdle.Game;
using RayneoIdle.GameInput;
using RayneoIdle.UI;
using UnityEngine;

namespace RayneoIdle.Onboarding
{
    /// <summary>
    /// Editor test: walks the whole onboarding in the DEMO slot with injected gestures (InputAdapter.Send, same
    /// path as the touchpad) and head turns, checks every step, and saves screenshots Temp/ob_*.png.
    /// Started by SmokeTestLauncher (Temp/onboarding-test.request). Logs "[OnboardingTest] PASS/FAIL" + DONE.
    /// Runs without the anchor system, so the Work zone uses the manual fallback (anchors: test on device).
    /// </summary>
    public class OnboardingTest : MonoBehaviour
    {
        private const string LogTag = "[OnboardingTest]";
        private int passed, failed;
        private OnboardingController ob;
        private InputAdapter input;
        private Camera cam;

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            yield return null;
            yield return null;

            var session = GameSession.Instance;
            var demo = FindObjectOfType<DemoMode>();
            var host = FindObjectOfType<PanelHost>();
            ob = FindObjectOfType<OnboardingController>();
            input = InputAdapter.Instance;
            var head = UiFactory.FindHead();
            cam = head != null ? head.GetComponent<Camera>() : null;
            if (session == null || demo == null || host == null || ob == null || input == null || cam == null)
            {
                Fail("setup", "missing component");
                Finish();
                yield break;
            }
            cam.fieldOfView = UiFactory.VerticalFovDeg();

            // Launch flow: offline earnings window (if a save existed) + Start screen; tutorial waits for Start.
            Check("launch shows the Start screen", host.StartScreen != null && host.StartScreen.IsOpen && !ob.Active);
            for (int i = 0; i < 3 && host.StartScreen.IsOpen; i++) yield return Send(GameAction.Confirm);
            Check("Start pressed: game begins", !host.StartScreen.IsOpen && host.StartScreen.Started);

            // P3-W3 HUD clock: HH:mm of the game clock at the upper left; the onboarding hook hides and shows it.
            var clockHud = FindObjectOfType<MainHud>();
            yield return null;
            string clockNow = MainHud.ClockText(session.Core.Clock.UtcNowMs);
            string clockPrev = MainHud.ClockText(session.Core.Clock.UtcNowMs - 60000);
            string shownClock = clockHud.ClockShownText;
            Check("HUD clock shows HH:mm", clockHud.ClockVisible && (shownClock == clockNow || shownClock == clockPrev),
                $"'{shownClock}' vs {clockNow}");
            clockHud.SetClockVisible(false);
            bool hiddenOk = !clockHud.ClockVisible && clockHud.ClockShownText == "";
            clockHud.SetClockVisible(true);
            Check("HUD clock hide / show hook", hiddenOk && clockHud.ClockVisible && clockHud.ClockShownText.Length == 5,
                $"hidden {hiddenOk}, '{clockHud.ClockShownText}'");

            // Fresh demo slot -> onboarding restarts at Welcome (intro card).
            demo.SetActive(true);
            session.ResetSlot();
            yield return null;
            Check("fresh save starts at Welcome with the intro card", ob.Step == OnboardingStep.Welcome && ob.CardShown, ob.Step.ToString());
            yield return Frames(3);
            Shot("ob_1_welcome");

            yield return Send(GameAction.Confirm);
            Check("tap -> Tap step, card gone", ob.Step == OnboardingStep.Tap && !ob.CardShown);
            Shot("ob_1b_tap");
            yield return Send(GameAction.Confirm);
            Check("tap -> Swipe step", ob.Step == OnboardingStep.Swipe);
            var hudRef = FindObjectOfType<MainHud>();
            var toolBefore = hudRef.FocusedTool;
            yield return Send(GameAction.Next);
            Check("swipe moves the toolbar focus (feedback), still Swipe step", ob.Step == OnboardingStep.Swipe && hudRef.FocusedTool != toolBefore,
                hudRef.FocusedTool.ToString());
            float sw0 = Time.realtimeSinceStartup;
            while (ob.Step == OnboardingStep.Swipe && Time.realtimeSinceStartup - sw0 < 5f) yield return null;
            Check("after the feedback delay -> SetAnchor: Anchors panel on slot 1", ob.Step == OnboardingStep.SetAnchor
                && host.Current is AnchorPanel ap && ap.InSlotView && host.AnyOpen);
            yield return Frames(2);
            Shot("ob_2_anchor");

            // Name first: Name row -> name list -> confirm -> back on the slot view with focus on Place.
            yield return Send(GameAction.Confirm);   // Name row -> name list
            Check("tap Name opens the name list", host.Current is AnchorPanel ap2 && ap2.InNameView);
            yield return Send(GameAction.Next);      // next preset
            yield return Send(GameAction.Confirm);   // confirm name
            Check("confirm name -> slot view, name confirmed", host.Current is AnchorPanel ap3 && !ap3.InNameView && ap3.InSlotView && ap3.NameConfirmed);
            // No anchor system in this test scene: Place reports "not available", closing the panel continues.
            yield return Send(GameAction.Confirm);   // Place anchor here
            yield return Send(GameAction.Back);      // slot -> boxes
            yield return Send(GameAction.Back);      // close
            yield return Frames(2);
            Check("anchor panel closed -> Todo step, panel NOT auto-opened", ob.Step == OnboardingStep.Todo && !host.AnyOpen
                && FindObjectOfType<MainHud>().FocusedTool == MainHud.ToolId.Todo);
            Shot("ob_3_todo_pointer");
            yield return Send(GameAction.Confirm);   // open To-do from the toolbar
            Check("tap opens To-do", host.Current is TodoPanel && host.AnyOpen);
            Shot("ob_3b_todo");

            double before = session.Core.State.coins;
            yield return Send(GameAction.Down);      // focus the first todo
            yield return Send(GameAction.Confirm);   // finish it (D5 path: existing todo, no voice)
            Check("finish todo -> Toolbar step, +320", ob.Step == OnboardingStep.Toolbar && session.Core.State.coins - before >= 319.9,
                $"{ob.Step}, +{session.Core.State.coins - before:F1}");
            yield return Send(GameAction.Back);      // close the To-do panel
            Check("panel closed by double tap", !host.AnyOpen);
            Shot("ob_4_toolbar");
            yield return Send(GameAction.Next);
            Check("swipe toolbar -> TurnToMap", ob.Step == OnboardingStep.TurnToMap);

            head.rotation = Quaternion.Euler(0, 55f, 0);
            yield return Frames(3);
            Check("map in view -> TutorialSearch", ob.Step == OnboardingStep.TutorialSearch);
            yield return new WaitForSecondsRealtime(4f);
            Shot("ob_5_search");
            float t0 = Time.realtimeSinceStartup;
            while (ob.Step == OnboardingStep.TutorialSearch && Time.realtimeSinceStartup - t0 < 15f) yield return null;
            Check("tutorial chest found after the fixed delay", ob.Step == OnboardingStep.OpenChest, ob.Step.ToString());
            yield return Frames(20);
            Shot("ob_6_chest");

            yield return Send(GameAction.Confirm);
            Check("open tutorial chest -> OpenPack, reward window open", ob.Step == OnboardingStep.OpenPack
                && session.Data.tutorialChestOpened && session.Cards.State.unopenedPacks == 1 && host.Current is RewardWindow && host.AnyOpen);
            yield return new WaitForSecondsRealtime(1.5f);   // rewards appear one by one
            Shot("ob_7_rewards");
            yield return Send(GameAction.Confirm);          // tap the pack: open it in the window
            Check("pack opened in the window -> OpenCollection", ob.Step == OnboardingStep.OpenCollection
                && session.Cards.State.unopenedPacks == 0 && host.AnyOpen);
            yield return new WaitForSecondsRealtime(2.5f);
            Shot("ob_8_pack");
            yield return Send(GameAction.Confirm);          // close the window
            Check("reward window closed by tap", !host.AnyOpen);

            head.rotation = Quaternion.identity;
            yield return Frames(3);
            yield return Send(GameAction.Confirm);          // toolbar is focused on Collection
            Check("collection opens -> BrowseCollection", ob.Step == OnboardingStep.BrowseCollection && host.Current is CollectionPanel);
            Shot("ob_9_collection");
            yield return Send(GameAction.Back);             // close the collection
            yield return Frames(2);
            Check("onboarding done, search started", !ob.Active && session.Data.onboardingDone && session.Core.State.chestSearchActive);
            Check("end card shown", ob.CardShown, ob.CurrentHint);
            yield return Frames(2);
            Shot("ob_10_end");
            yield return Send(GameAction.Confirm);
            Check("tap closes the end card", !ob.CardShown);

            yield return SidebarChecks(session, host, head);
            yield return ExploreChecks(session, host, head);
            yield return BuildingChecks(session, host, head);
            yield return PetChecks(session, host, head, demo);

            // Skip path: reset, skip at once, tutorial chest must stay on the map (not granted).
            session.ResetSlot();
            yield return Frames(2);
            yield return Send(GameAction.Back);
            Check("double tap shows skip prompt", ob.CurrentHint.StartsWith("Skip"), ob.CurrentHint);
            yield return Send(GameAction.Confirm);
            bool chestLeft = session.Island.State.spots.Exists(s => s.hasChest && s.isTutorial);
            Check("skip: done, tutorial chest left on the map, no reward", !ob.Active && chestLeft && session.Core.State.coins < 1,
                $"chest {chestLeft}, coins {session.Core.State.coins:F2}");

            demo.SetActive(false);
            Finish();
        }

        /// <summary>
        /// P3-W2 map sidebar in the live scene: boxes show level + price, head aim + tap buys one level, too few coins
        /// buys nothing, the hide hook removes the aim targets, Profile keeps only Look and Pets.
        /// </summary>
        private IEnumerator SidebarChecks(GameSession session, PanelHost host, Transform head)
        {
            const Idle.UpgradeKind C = Idle.UpgradeKind.CoinRate, E = Idle.UpgradeKind.Exploration, L = Idle.UpgradeKind.Luck;
            var core = session.Core;
            var map = FindObjectOfType<TreasureMapView>();
            var sidebar = map != null ? map.GetComponent<UpgradeSidebar>() : null;
            if (sidebar == null || !sidebar.Built) { Fail("sidebar: built", "no UpgradeSidebar on the map"); yield break; }
            // The test scene has no head-aim pointer (the onboarding above uses the old map focus). Add it for these steps.
            var aim = FindObjectOfType<MapAimController>();
            bool addedAim = aim == null;
            if (addedAim) aim = map.gameObject.AddComponent<MapAimController>();
            yield return Frames(2);

            core.State.coins = 2000;
            int level0 = core.UpgradeLevel(C);
            double cost = core.NextUpgradeCost(C);
            yield return Frames(2);
            string shown = sidebar.BoxTextForTest(C);
            Check("sidebar: visible, coin rate box shows level + price", sidebar.Visible
                && shown == $"Lv {level0}|{UpgradeSidebar.PriceText(cost)}", shown);

            yield return HudSnapshot.AimAt(map, head, UpgradeSidebar.BoxRectTexels(C).center);
            Shot("ob_11_sidebar_aim");
            yield return Send(GameAction.Confirm);
            Check("sidebar: aim + tap buys one coin rate level", core.UpgradeLevel(C) == level0 + 1
                && System.Math.Abs(core.State.coins - (2000 - cost)) < 0.5 && !host.AnyOpen,
                $"level {core.UpgradeLevel(C)}, coins {core.State.coins:F1}");
            yield return Frames(2);
            Shot("ob_12_sidebar_bought");

            core.State.coins = 0;
            int luck0 = core.UpgradeLevel(L);
            yield return HudSnapshot.AimAt(map, head, UpgradeSidebar.BoxRectTexels(L).center);
            yield return Send(GameAction.Confirm);
            Check("sidebar: too few coins, tap buys nothing", core.UpgradeLevel(L) == luck0 && core.State.coins < 1 && !host.AnyOpen,
                $"luck {core.UpgradeLevel(L)}, coins {core.State.coins:F4}, panel {host.AnyOpen}");

            sidebar.SetVisible(false);
            bool hiddenOk = sidebar.Pick(UpgradeSidebar.BoxRectTexels(E).center) == null;
            sidebar.SetVisible(true);
            Check("sidebar: hide / show hook (hidden = no aim target)", hiddenOk && sidebar.Visible
                && sidebar.Pick(UpgradeSidebar.BoxRectTexels(E).center) == E);

            head.rotation = Quaternion.identity;
            yield return new WaitForSecondsRealtime(1.6f); // leave map view, result hint fades
            if (addedAim) { Destroy(aim); map.ChestInputEnabled = true; } // back to the test scene's own map input
            yield return Frames(2);
            host.Open(MainHud.ToolId.Profile);
            yield return Frames(2);
            var profile = host.Get<ProfilePanel>();
            Check("Profile keeps Look and Pets (no upgrades)", host.Current is ProfilePanel && profile.OverviewNamesForTest == "Look,Pets",
                profile.OverviewNamesForTest);
            host.Current.Close();
            yield return Frames(2);
        }

        /// <summary>
        /// P3-W5 manual + auto exploration in the live scene (fresh demo slot after the onboarding = manual): free areas
        /// show "?", head aim + tap sends the Player, the onboarding hook only reports its tap, the Auto box shows its
        /// price, refuses with too few coins and buys auto exploration once (then it is gone).
        /// </summary>
        private IEnumerator ExploreChecks(GameSession session, PanelHost host, Transform head)
        {
            var core = session.Core;
            var map = FindObjectOfType<TreasureMapView>();
            var autoBox = map != null ? map.GetComponent<AutoExploreButton>() : null;
            if (autoBox == null || !autoBox.Built) { Fail("explore: auto box built", "no AutoExploreButton on the map"); yield break; }
            var aim = FindObjectOfType<MapAimController>();
            bool addedAim = aim == null;
            if (addedAim) aim = map.gameObject.AddComponent<MapAimController>();
            session.Trash.SetPieces(0);
            yield return Frames(3);

            int area = -1;
            for (int i = 0; i < session.Island.State.spots.Count; i++) if (map.IsExploreTarget(i)) { area = i; break; }
            Check("explore: after the onboarding the Player waits (manual, free areas offered, 'Tap a ? to explore')",
                !core.AutoExplore && core.CanStartTrip && area >= 0 && map.StatusText == "Tap a ? to explore",
                $"auto {core.AutoExplore}, area {area}, status '{map.StatusText}'");
            Check("explore: Auto box shows its price", autoBox.Offered && autoBox.TextForTest == "Auto|1,000", autoBox.TextForTest);
            if (area < 0) yield break;

            yield return HudSnapshot.AimAt(map, head, map.AreaRectTexels(area).center);
            Shot("ob_13_explore_aim");
            yield return Send(GameAction.Confirm);
            Check("explore: aim at a ? + tap sends the Player there", core.State.tripActive && core.SearchRunning
                && session.Island.State.searchArea == area && !host.AnyOpen, $"trip {core.State.tripActive}, area {session.Island.State.searchArea}");
            yield return Frames(2);
            Shot("ob_14_explore_trip");

            // Onboarding hook (P3-W4): the guided area is offered even now; its tap is only reported.
            int guided = -1;
            for (int i = 0; i < session.Island.State.spots.Count; i++) if (i != area && !session.Island.State.spots[i].hasChest) { guided = i; break; }
            int reported = -1;
            System.Action<int> onGuided = a => reported = a;
            aim.OnGuidedExploreTap += onGuided;
            map.GuidedExploreArea = guided;
            yield return new WaitForSecondsRealtime(1.6f); // result hint fades
            yield return HudSnapshot.AimAt(map, head, map.AreaRectTexels(guided).center);
            yield return Send(GameAction.Confirm);
            aim.OnGuidedExploreTap -= onGuided;
            map.GuidedExploreArea = -1;
            Check("explore: onboarding hook (guided area tap reported, no new trip)", guided >= 0 && reported == guided
                && session.Island.State.searchArea == area, $"guided {guided}, reported {reported}");

            core.State.coins = 0;
            yield return HudSnapshot.AimAt(map, head, AutoExploreButton.BoxTexels.center);
            yield return Send(GameAction.Confirm);
            Check("auto: too few coins, tap buys nothing", !core.AutoExplore && core.State.coins < 1 && !host.AnyOpen);
            core.State.coins = 1000;
            yield return new WaitForSecondsRealtime(1.6f);
            yield return HudSnapshot.AimAt(map, head, AutoExploreButton.BoxTexels.center + new Vector2(0, 1));
            Shot("ob_15_auto_aim");
            yield return Send(GameAction.Confirm);
            yield return Frames(2);
            Check("auto: aim + tap buys auto exploration once, the box is gone", core.AutoExplore && core.State.coins < 1
                && !autoBox.Offered && autoBox.TextForTest == "" && core.SearchRunning, $"auto {core.AutoExplore}, coins {core.State.coins:F1}");
            Shot("ob_16_auto_bought");

            head.rotation = Quaternion.identity;
            yield return new WaitForSecondsRealtime(1.6f);
            if (addedAim) { Destroy(aim); map.ChestInputEnabled = true; }
            yield return Frames(2);
        }

        /// <summary>
        /// P3-W6 buildings and ages in the live scene: the Buildings box shows "Build" + the next price, aim + tap opens
        /// the current age's list (not suspended while the map is in view), too few coins builds nothing, three taps build
        /// the Wilderness buildings on the map, the landmark row moves the island to the Stone Age: the list closes and
        /// the System says one line; the hide / show hook removes the aim target; double tap closes the list.
        /// </summary>
        private IEnumerator BuildingChecks(GameSession session, PanelHost host, Transform head)
        {
            var core = session.Core;
            var b = session.Buildings;
            var map = FindObjectOfType<TreasureMapView>();
            var box = map != null ? map.GetComponent<BuildingsBox>() : null;
            var view = map != null ? map.GetComponent<BuildingsView>() : null;
            if (box == null || !box.Built || view == null) { Fail("buildings: box built", "no BuildingsBox / BuildingsView on the map"); yield break; }
            var aim = FindObjectOfType<MapAimController>();
            bool addedAim = aim == null;
            if (addedAim) aim = map.gameObject.AddComponent<MapAimController>();
            session.Trash.SetPieces(0);
            core.State.coins = 0;
            yield return Frames(3);
            Check("buildings: box shows Build + next price (500), plots empty", box.Visible && box.TextForTest == "Build|500"
                && b.Age == 0 && view.TextureForTest(0) == BuildingArt.EmptyPlot, box.TextForTest);

            yield return HudSnapshot.AimAt(map, head, BuildingsBox.BoxTexels.center);
            Shot("ob_17_buildings_aim");
            yield return Send(GameAction.Confirm);
            yield return Frames(2);
            var panel = host.Buildings;
            Check("buildings: aim + tap opens the Wilderness Age list (shown while the map is in view)",
                host.Current == panel && panel.IsOpen && host.AnyShown && panel.TitleForTest == "Wilderness Age  -  Buildings"
                && panel.RowsForTest.Split('|').Length == 4 && panel.RowsForTest.StartsWith("Campfire"),
                $"{panel.TitleForTest} / {panel.RowsForTest}");
            Shot("ob_18_buildings_list");

            yield return Send(GameAction.Confirm);
            Check("buildings: too few coins, tap builds nothing", core.PlotAge(0) == -1 && panel.IsOpen, $"plot 1 {core.PlotAge(0)}");
            core.State.coins = 1500;
            for (int i = 0; i < 3; i++) yield return Send(GameAction.Confirm);
            yield return Frames(2);
            Check("buildings: three taps build the three Wilderness buildings (1,500 -> 0), drawn on the map",
                core.PlotAge(0) == 0 && core.PlotAge(1) == 0 && core.PlotAge(2) == 0 && core.State.coins < 1
                && view.TextureForTest(0) == BuildingArt.Building(0, 0) && view.TextureForTest(2) == BuildingArt.Building(0, 2) && panel.Focus == 3,
                $"plots {core.PlotAge(0)},{core.PlotAge(1)},{core.PlotAge(2)}, coins {core.State.coins:F1}, focus {panel.Focus}");
            Shot("ob_19_buildings_built");

            yield return Send(GameAction.Prev);
            yield return Send(GameAction.Next);
            core.State.coins = 8000;
            yield return Send(GameAction.Confirm);
            yield return Frames(3);
            var sys = host.SystemLine;
            Check("buildings: landmark -> Stone Age, the list closes, the System says one line",
                b.Age == 1 && !panel.IsOpen && sys != null && sys.IsShowing && sys.CurrentLine == "The island entered the Stone Age. And yours?"
                && view.TextureForTest(3) == BuildingArt.Landmark(1),
                $"age {b.Age}, open {panel.IsOpen}, line '{sys?.CurrentLine}'");
            Check("buildings: bonuses kept after the age change, box shows the Stone price (2,500)",
                System.Math.Abs(core.PassiveBonus - 0.05) < 1e-9 && System.Math.Abs(core.WorkBonus - 0.05) < 1e-9 && box.TextForTest == "Build|2,500",
                box.TextForTest);
            Shot("ob_20_age_stone");

            box.SetVisible(false);
            bool hidden = !box.Pick(BuildingsBox.BoxTexels.center) && box.TextForTest == "";
            box.SetVisible(true);
            Check("buildings: hide / show hook (hidden = no aim target)", hidden && box.Pick(BuildingsBox.BoxTexels.center));

            yield return new WaitForSecondsRealtime(1.6f);
            yield return HudSnapshot.AimAt(map, head, BuildingsBox.BoxTexels.center);
            yield return Send(GameAction.Confirm);
            yield return Frames(2);
            bool reopened = host.Current == panel && panel.IsOpen && panel.TitleForTest == "Stone Age  -  Buildings";
            yield return Send(GameAction.Back);
            Check("buildings: Stone Age list, double tap closes it", reopened && !panel.IsOpen, panel.TitleForTest);

            sys.Clear();
            head.rotation = Quaternion.identity;
            yield return new WaitForSecondsRealtime(1.6f);
            if (addedAim) { Destroy(aim); map.ChestInputEnabled = true; }
            yield return Frames(2);
        }

        /// <summary>
        /// P3-W7 pets in the live scene: Profile > Pets lists the four pets with prices, too few coins adopts nothing, a tap
        /// adopts the Cat (Lv 1) and a second tap buys a level (Lv 2, 54 min), the Cat appears beside the Player on the map,
        /// walks to a piece on its own (1800x), the piece it walks to cannot be aimed at, and it clears it (+5).
        /// </summary>
        private IEnumerator PetChecks(GameSession session, PanelHost host, Transform head, DemoMode demo)
        {
            var core = session.Core;
            var pets = session.Pets;
            var map = FindObjectOfType<TreasureMapView>();
            var view = map != null ? map.GetComponent<PetsView>() : null;
            if (view == null) { Fail("pets: view", "no PetsView on the map"); yield break; }
            var aim = FindObjectOfType<MapAimController>();
            bool addedAim = aim == null;
            if (addedAim) aim = map.gameObject.AddComponent<MapAimController>(); // brings the TrashView the pets walk on
            session.Trash.SetPieces(0);
            yield return Frames(3);

            core.State.coins = 0;
            host.Open(MainHud.ToolId.Profile);
            yield return Frames(2);
            var profile = host.Get<ProfilePanel>();
            profile.ShowSectionForTest(1);
            profile.FocusPetForTest("cat");
            yield return Frames(1);
            Check("pets: Profile > Pets lists the four pets with their prices",
                profile.PetRowsForTest == "Cat   1,500|Dog   1,500|Bird   3,000|Turtle   5,000" && profile.PetPreviewForTest.StartsWith("1,500 coins"),
                $"{profile.PetRowsForTest} / {profile.PetPreviewForTest}");
            yield return Send(GameAction.Confirm);
            Check("pets: too few coins, tap adopts nothing", !pets.Owns("cat") && core.State.coins < 1 && host.Current is ProfilePanel);
            core.State.coins = 1500;
            yield return Send(GameAction.Confirm);
            Check("pets: tap adopts the Cat (Lv 1, 1 trash / 60 min, next level 500)", pets.Owns("cat") && pets.Level("cat") == 1
                && core.State.coins < 1 && profile.PetRowsForTest.StartsWith("Cat   Lv 1") && profile.PetPreviewForTest.Contains("60 min")
                && profile.PetPreviewForTest.Contains("500"), $"{profile.PetRowsForTest} / {profile.PetPreviewForTest}");
            core.State.coins = 500;
            yield return Send(GameAction.Confirm);
            Check("pets: tap on an owned pet buys one level (500 -> Lv 2, 54 min)", pets.Level("cat") == 2 && core.State.coins < 1
                && profile.PetPreviewForTest.Contains("54 min"), profile.PetPreviewForTest);
            Shot("ob_21_profile_pets");
            host.Current.Close();
            yield return Frames(2);

            session.Trash.SetPieces(6);
            head.rotation = Quaternion.Euler(6f, 55f, 0);
            yield return new WaitForSecondsRealtime(0.4f);
            Check("pets: the Cat appears on the map beside the Player", view.SpriteCount == 1
                && Vector2.Distance(view.PetTexel("cat"), map.ExplorerTexel) < 20f, $"sprites {view.SpriteCount}");

            int walked0 = view.WalkedPickups, cleared0 = pets.State.totalCleared, prevTier = demo.Tier;
            bool sawWalk = false, aimBlocked = false;
            var trashView = map.GetComponent<TrashView>();
            demo.SetTier(2); // 1800x: Lv 2 = 54 game min = 1.8 s
            float t0 = Time.realtimeSinceStartup;
            while (view.WalkedPickups == walked0 && Time.realtimeSinceStartup - t0 < 15f)
            {
                int slot = pets.TargetOf("cat");
                if (!sawWalk && slot >= 0 && view.WalkingCount == 1 && trashView.TrySlotTexel(slot, out var spot))
                {
                    sawWalk = true;
                    var picked = trashView.Pick(spot + new Vector2(0, 2f));
                    aimBlocked = picked == null || !picked.slots.Contains(slot);
                    Shot("ob_22_pet_walking");
                }
                yield return null;
            }
            demo.SetTier(prevTier);
            Check("pets: on the map the Cat walks to a piece on its own and clears it (+5), the piece cannot be aimed at meanwhile",
                sawWalk && aimBlocked && view.WalkedPickups > walked0 && pets.State.totalCleared > cleared0,
                $"walk {sawWalk}, aim blocked {aimBlocked}, walked {view.WalkedPickups - walked0}, cleared {pets.State.totalCleared - cleared0}");
            yield return Frames(3);
            Shot("ob_23_pet_cleared");

            head.rotation = Quaternion.identity;
            yield return new WaitForSecondsRealtime(0.5f);
            if (addedAim) { Destroy(aim); map.ChestInputEnabled = true; }
            yield return Frames(2);
        }

        private IEnumerator Send(GameAction a)
        {
            input.Send(a);
            yield return null; // InputAdapter dispatches in Update
            yield return null;
        }

        private static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        private void Shot(string name) => HudSnapshot.Capture(cam, name);

        private void Check(string name, bool ok, string detail = "")
        {
            if (ok) { passed++; Debug.Log($"{LogTag} PASS {name} {detail}"); }
            else Fail(name, $"{detail} (step {ob?.Step})");
        }

        private void Fail(string name, string detail) { failed++; Debug.LogWarning($"{LogTag} FAIL {name} {detail}"); }

        private void Finish()
        {
            Debug.Log($"{LogTag} DONE: {passed} passed, {failed} failed");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#endif
        }
    }
}

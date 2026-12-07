using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RayneoIdle.Cards;
using RayneoIdle.Game;
using RayneoIdle.GameInput;
using RayneoIdle.UI;
using UnityEngine;

namespace RayneoIdle.Onboarding
{
    /// <summary>
    /// Editor test of the P3-W4 System-led onboarding: walks every section in the DEMO slot with injected gestures
    /// (InputAdapter.Send, same path as the touchpad) and head turns / head aim at the map, checks each page, the HUD
    /// appearing step by step, skip (with and without a panel) and resume, then runs the W2 / W5 / W6 / W7 live-scene checks.
    /// Screenshots Temp/ob_*.png. Started by SmokeTestLauncher (Temp/onboarding-test.request).
    /// Logs "[OnboardingTest] PASS/FAIL" + DONE. Runs without the anchor system ("Place anchor here" reports not available).
    /// </summary>
    public class OnboardingTest : MonoBehaviour
    {
        private const string LogTag = "[OnboardingTest]";
        private int passed, failed;
        private OnboardingController ob;
        private InputAdapter input;
        private Camera cam;
        private Transform head;
        private TreasureMapView map;
        private MainHud hud;
        private SystemLineView sys;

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
            head = UiFactory.FindHead();
            cam = head != null ? head.GetComponent<Camera>() : null;
            map = FindObjectOfType<TreasureMapView>();
            hud = FindObjectOfType<MainHud>();
            if (session == null || demo == null || host == null || ob == null || input == null || cam == null || map == null || hud == null
                || FindObjectOfType<MapAimController>() == null)
            {
                Fail("setup", "missing component");
                Finish();
                yield break;
            }
            sys = host.SystemLine;
            cam.fieldOfView = UiFactory.VerticalFovDeg();

            // Launch flow: offline earnings window (if a save existed) + Start screen; the onboarding waits for Start.
            Check("launch shows the Start screen, onboarding waits", host.StartScreen != null && host.StartScreen.IsOpen && ob.CurrentLineId == "");
            Check("Start screen: the Meanwhile title ends above the wide Start button (no overlap, device test)", host.StartScreen.TitleClearsStartForTest);
            if (host.StartScreen.IsOpen) yield return Send(GameAction.Confirm); // earnings window -> Start screen
            yield return Frames(2);
            Shot("ob_00_start_screen");
            for (int i = 0; i < 2 && host.StartScreen.IsOpen; i++) yield return Send(GameAction.Confirm);
            Check("Start pressed: game begins", !host.StartScreen.IsOpen && host.StartScreen.Started);

            // P3-W3 HUD clock hook (the live clock text).
            demo.SetActive(true);
            session.ResetSlot();
            yield return Frames(2);
            ob.Skip();               // finished state = full HUD, clock on
            yield return Frames(2);
            string clockNow = MainHud.ClockText(session.Core.Clock.UtcNowMs);
            string clockPrev = MainHud.ClockText(session.Core.Clock.UtcNowMs - 60000);
            string shownClock = hud.ClockShownText;
            Check("HUD clock shows HH:mm", hud.ClockVisible && (shownClock == clockNow || shownClock == clockPrev), $"'{shownClock}' vs {clockNow}");
            hud.SetClockVisible(false);
            bool hiddenOk = !hud.ClockVisible && hud.ClockShownText == "";
            hud.SetClockVisible(true);
            Check("HUD clock hide / show hook", hiddenOk && hud.ClockVisible && hud.ClockShownText.Length == 5, $"hidden {hiddenOk}, '{hud.ClockShownText}'");

            yield return FullFlow(session, host);
            yield return SidebarChecks(session, host, head);
            yield return ExploreChecks(session, host, head);
            yield return BuildingChecks(session, host, head);
            yield return PetChecks(session, host, head, demo);
            yield return SkipChecks(session);
            yield return ResumeChecks(session, host);

            demo.SetActive(false);
            Finish();
        }

        // ================================================================ the whole onboarding

        private IEnumerator FullFlow(GameSession session, PanelHost host)
        {
            var data = session.Data;
            head.rotation = Quaternion.identity;
            session.ResetSlot();
            yield return Frames(3);
            data = session.Data;

            // ---- Opening ----
            Check("fresh save: opening line 1, subtitles only (no frame)", ob.Section == OnboardingSection.Opening && ob.CurrentLineId == "op01"
                && ob.IsPage && sys.IsShowing && sys.CurrentLayout == SystemLineView.Layout.TextOnly && sys.CurrentLine.StartsWith("Host?!"),
                $"{ob.Section} {ob.CurrentLineId} {sys.CurrentLayout}");
            Check("fresh save: HUD empty (no coins, clock, to-dos or toolbar icons), map hidden, island clean",
                !hud.CoinsVisible && !hud.ClockVisible && !hud.ZoneTodosVisible && hud.VisibleToolCount == 0 && session.Trash.Count == 0,
                $"coins {hud.CoinsVisible} clock {hud.ClockVisible} tools {hud.VisibleToolCount} trash {session.Trash.Count}");
            yield return Frames(2);
            Shot("ob_01_opening_subtitle");
            yield return Send(GameAction.Next);
            Check("a swipe does not turn a page", ob.CurrentLineId == "op01");
            yield return Page("op02");
            Check("line 2: the frame appears in the center, crying face", sys.CurrentLayout == SystemLineView.Layout.Center && sys.CurrentFace == SystemFace.Cry);
            Shot("ob_02_frame_cry");
            yield return Page("op03");
            Check("line 3: professional face", sys.CurrentFace == SystemFace.Pro);
            yield return Page("op04");
            Check("line 4: the frame leads to the right (arrow), waits for the head turn; the map is still undrawn",
                !ob.IsPage && sys.CurrentLayout == SystemLineView.Layout.RightEdge && sys.CurrentFace == SystemFace.Look && map.DrawProgress < 0.01f,
                $"{sys.CurrentLayout} draw {map.DrawProgress:F2}");
            yield return Frames(2);
            Shot("ob_03_lead_right");
            yield return Send(GameAction.Confirm);
            Check("a tap does not skip the head turn", ob.CurrentLineId == "op04");

            head.rotation = Quaternion.Euler(6f, 55f, 0);
            yield return new WaitForSecondsRealtime(1.2f);
            Check("map in view: it draws itself, the frame sits at the map's upper left", map.DrawProgress > 0.2f && map.DrawProgress < 1f
                && sys.CurrentLayout == SystemLineView.Layout.MapTop, $"draw {map.DrawProgress:F2} {sys.CurrentLayout}");
            Shot("ob_04_map_drawing");
            yield return WaitFor(() => ob.CurrentLineId == "op05", 6f);
            Check("line 5: map drawn, the Player sits up", ob.CurrentLineId == "op05" && map.DrawProgress >= 1f && map.ExplorerVisible && map.SittingUp);
            Shot("ob_05_sit_up");
            yield return Page("op06");
            yield return Page("op07");
            yield return Page("op08");
            Check("line 8: outline of the old city, drawn in RayNeo purple (device test)", ob.Fx.OldCityShown && ob.Fx.OldCityIsPurpleForTest);
            Shot("ob_06_old_city");
            yield return Page("op09");
            yield return Page("op10");
            yield return Page("op11");
            yield return Page("op12");
            Check("line 12: 48 pieces of trash cover the island, shocked face", session.Trash.Count == session.Config.trashStartPieces
                && sys.CurrentFace == SystemFace.Shock, $"trash {session.Trash.Count}");
            yield return Frames(3);
            Shot("ob_07_trash_everywhere");
            Check("the island filling up shows no toast (HUD toasts muted while the System talks)", hud.ToastsMuted && hud.ToastShownText == "", $"'{hud.ToastShownText}'");
            yield return Page("op13");
            yield return Page("op14");
            Check("line 14: dashed skyline flashes", ob.Fx.SkylineShown);
            Shot("ob_08_skyline");
            yield return Page("op15");

            // ---- Clear trash ----
            Check("line 15: clear-trash step, three pieces light up, the reticle is on", ob.Section == OnboardingSection.ClearTrash && !ob.IsPage
                && ob.Fx.HighlightCount == 3, $"{ob.Section} highlights {ob.Fx.HighlightCount}");
            yield return new WaitForSecondsRealtime(0.5f);
            Shot("ob_09_three_pieces");
            double coins0 = session.Core.State.coins;
            yield return ClearNearestTrash(session);
            yield return WaitFor(() => ob.CurrentLineId == "ct01", 8f);
            Check("piece 1 cleared: +5 coins, the coins appear, \"There were 5 coins\"", ob.CurrentLineId == "ct01" && hud.CoinsVisible
                && Math.Abs(session.Core.State.coins - coins0 - 5) < 0.6, $"{ob.CurrentLineId} +{session.Core.State.coins - coins0:F2}");
            Shot("ob_10_first_coins");
            Check("the System talks at the top of the map view: the map info row hides under it", sys.CurrentLayout == SystemLineView.Layout.MapTop
                && hud.MapInfoForTest == "", $"'{hud.MapInfoForTest}'");
            yield return Send(GameAction.Confirm);
            Check("pieces 2-3: the face waits with a count hint", ob.CurrentLineId == "" && sys.CurrentHint == "2 more", $"'{sys.CurrentHint}'");
            yield return ClearNearestTrash(session);
            yield return WaitFor(() => sys.CurrentHint == "1 more", 8f);
            yield return ClearNearestTrash(session);
            yield return WaitFor(() => ob.CurrentLineId == "ct02", 8f);
            int guided = ob.GuidedArea;
            Check("third piece: \"We've cleared some space\", a dashed ? area appears", ob.CurrentLineId == "ct02" && guided >= 0
                && map.IsExploreTarget(guided) && data.onboardingTrashCleared == 3, $"{ob.CurrentLineId} area {guided} cleared {data.onboardingTrashCleared}");
            Shot("ob_11_question_area");
            yield return Page("ct03");
            yield return Page("ct04");
            yield return Page("ex01");

            // ---- Explore ----
            Check("\"Tap to explore\": explore step waits for the ? tap", ob.Section == OnboardingSection.Explore && !ob.IsPage);
            yield return HudSnapshot.AimAt(map, head, map.AreaRectTexels(guided).center);
            yield return Send(GameAction.Confirm);
            yield return new WaitForSecondsRealtime(2.5f);
            Check("tap on the ?: the tutorial search runs, the progress bar appears", map.ShowProgress && map.Progress01 > 0.1f && map.Progress01 < 1f,
                $"progress {map.Progress01:F2}");
            Shot("ob_12_tutorial_search");
            yield return WaitFor(() => ob.CurrentLineId == "ex02", 10f);
            Check("the search ends: a tutorial chest drops, \"A sealed chest\"", ob.Section == OnboardingSection.Chest && ob.CurrentLineId == "ex02"
                && session.Island.State.spots[guided].hasChest && session.Island.State.spots[guided].isTutorial);
            yield return Frames(15);
            Shot("ob_13_chest_found");
            yield return Page("ex03");
            int flashes = sys.FlashCount;
            yield return Send(GameAction.Confirm);
            bool catNow = sys.CurrentFace == SystemFace.Cat || sys.FlashCount == flashes + 1;
            yield return new WaitForSecondsRealtime(0.2f);
            Check("\"...Ahem. Anyway.\": the cat face flashes once, then the neutral face", ob.CurrentLineId == "ex04" && catNow
                && sys.FlashCount == flashes + 1 && sys.CurrentFace == SystemFace.Neutral, $"flashes {sys.FlashCount - flashes} face {sys.CurrentFace}");
            yield return Page("ex05");
            yield return HudSnapshot.AimAt(map, head, map.ChestRectTexels(guided).center);
            Shot("ob_14_chest_aim");
            yield return Send(GameAction.Confirm);
            yield return Frames(3);
            Check("chest opened: reward window (coins, card, pack), pack step, the System at the bottom",
                data.tutorialChestOpened && host.Current is RewardWindow && host.AnyOpen && ob.Section == OnboardingSection.Pack
                && ob.CurrentLineId == "pk01" && sys.CurrentLayout == SystemLineView.Layout.Bottom && session.Cards.State.unopenedPacks == 1,
                $"{ob.Section} {ob.CurrentLineId} {sys.CurrentLayout}");
            yield return new WaitForSecondsRealtime(1.2f);
            Shot("ob_15_rewards");

            // ---- Pack ----
            List<CardDrawResult> pack = null;
            Action<List<CardDrawResult>> onPack = c => pack = c;
            session.Cards.OnPackOpened += onPack;
            yield return Send(GameAction.Confirm);   // show all (if still revealing)
            if (pack == null && session.Cards.State.unopenedPacks > 0) yield return Send(GameAction.Confirm); // open the pack
            session.Cards.OnPackOpened -= onPack;
            yield return Frames(2);
            int fresh = pack != null ? pack.Count(c => c.isNew) : -1;
            bool dupLast = pack != null && pack.Count == 5 && !pack[4].isNew && pack[4].cardIndex == session.Cards.State.tutorialChestCard;
            Check("tutorial pack: 4 new cards + 1 duplicate of the chest's card (last)", fresh == 4 && dupLast, $"new {fresh}, dup last {dupLast}");
            Check("P3-D3: chest 500 + duplicate 50 + trash 15 pays coin rate level 1 (15)",
                session.Core.State.coins >= session.Core.NextUpgradeCost(Idle.UpgradeKind.CoinRate), $"coins {session.Core.State.coins:F0}");
            Check("\"Records left behind\": the Collection icon joins the toolbar", ob.CurrentLineId == "pk02" && hud.IsToolVisible(MainHud.ToolId.Collection)
                && hud.VisibleToolCount == 1);
            yield return new WaitForSecondsRealtime(1.6f);
            Shot("ob_16_pack_cards");
            Check("P3-D3 + cheap early levels: the tutorial pays coin rate Lv 1 and more (>= Lv 1 + Lv 2 + Lv 3)",
                session.Core.State.coins + 15 >= session.Config.UpgradeCost(Idle.UpgradeKind.CoinRate, 1)
                + session.Config.UpgradeCost(Idle.UpgradeKind.CoinRate, 2) + session.Config.UpgradeCost(Idle.UpgradeKind.CoinRate, 3),
                $"coins {session.Core.State.coins:F0}");
            yield return Page("pk03");
            yield return Page("pk04");
            // Device test 1: back on the main view the Collection is NOT opened for the player; the System asks for it.
            yield return Page("pk04a");
            Check("\"Open the Collection\": nothing opens by itself; the reward window waits for its own tap",
                host.Current is RewardWindow && host.AnyOpen && hud.PointedTool == MainHud.ToolId.Collection && !ob.IsPage
                && sys.CurrentHint == "Tap to continue", $"{host.Current?.Name} '{sys.CurrentHint}'");
            yield return Send(GameAction.Confirm);   // closes the reward window (pack opened, all shown)
            yield return Frames(2);
            Check("reward window closed with the map in view: no panel opens, the face asks to turn back",
                !host.AnyOpen && ob.CurrentLineId == "pk04a" && sys.CurrentHint == "Turn back to face forward", $"'{sys.CurrentHint}'");
            head.rotation = Quaternion.identity;
            yield return new WaitForSecondsRealtime(0.5f);
            Check("facing forward: the Collection icon blinks with the arrow over it, \"Tap to open\" (still not opened)",
                !host.AnyOpen && hud.FocusedTool == MainHud.ToolId.Collection && sys.CurrentHint == "Tap to open", $"'{sys.CurrentHint}'");
            Shot("ob_16b_open_collection_arrow");
            yield return Send(GameAction.Confirm);   // the toolbar opens the Collection
            yield return Frames(2);
            var collection = host.Get<CollectionPanel>();
            // Device test 2: the Collection opens on its overview (three boxes) and the player picks one.
            Check("tap on the icon opens the Collection on its overview (no rarity page): \"Pick one\", \"Tap to open\"",
                host.Current is CollectionPanel && host.AnyShown && collection.OnOverview && !collection.OnPage
                && ob.CurrentLineId == "pk04b" && hud.PointedTool == null && sys.CurrentHint == "Tap to open",
                $"{ob.CurrentLineId} overview {collection.OnOverview} '{sys.CurrentHint}'");
            Shot("ob_16c_collection_overview_pick");
            yield return Send(GameAction.Next);      // focus Treasured
            yield return Send(GameAction.Confirm);   // the player opens that box
            yield return Frames(2);
            Check("tap on a box opens its rarity page -> \"The gray silhouettes\"", collection.OnPage && ob.CurrentLineId == "pk05",
                $"{ob.CurrentLineId} page {collection.OnPage}");
            Shot("ob_17_collection_silhouettes");
            int focusBefore = collection.PageFocusForTest;
            yield return Send(GameAction.Next);
            yield return Send(GameAction.Next);
            Check("while the System talks in the Collection, swipes move the card focus (the page stays)",
                ob.CurrentLineId == "pk05" && collection.PageFocusForTest == focusBefore + 2, $"focus {focusBefore} -> {collection.PageFocusForTest}");
            yield return Page("pk06");
            yield return Send(GameAction.Back);
            Check("double tap with a panel open closes it, never the skip prompt", !ob.SkipPromptShown);
            if (host.AnyOpen) yield return Send(GameAction.Back);
            yield return Frames(2);

            // ---- Upgrade ----
            Check("Collection closed -> first upgrade: the sidebar appears", ob.Section == OnboardingSection.Upgrade && ob.CurrentLineId == "up01"
                && map.GetComponent<UpgradeSidebar>().Visible && !map.GetComponent<BuildingsBox>().Visible, $"{ob.Section} {ob.CurrentLineId}");
            head.rotation = Quaternion.identity;
            yield return Frames(3);
            Check("map step with the map out of view: the frame leads right", sys.CurrentLayout == SystemLineView.Layout.RightEdge);
            head.rotation = Quaternion.Euler(6f, 55f, 0);
            yield return new WaitForSecondsRealtime(0.4f);
            Shot("ob_18_sidebar_appears");
            yield return Page("up02");
            yield return Page("up03");
            double before = session.Core.State.coins;
            yield return HudSnapshot.AimAt(map, head, UpgradeSidebar.BoxRectTexels(Idle.UpgradeKind.CoinRate).center);
            yield return Send(GameAction.Confirm);
            yield return Frames(2);
            Check("aim + tap on the coin-rate box buys level 1 (15, cheap early level)", session.Core.UpgradeLevel(Idle.UpgradeKind.CoinRate) == 1
                && Math.Abs(before - session.Core.State.coins - 15) < 0.5 && ob.CurrentLineId == "up04", $"{ob.CurrentLineId}");
            Shot("ob_19_first_upgrade");
            yield return Page("up05");
            Check("\"Still in the Wilderness Age\": the Buildings box appears", map.GetComponent<BuildingsBox>().Visible);
            Shot("ob_20_buildings_box");
            yield return Page("up06");
            yield return Page("up07");
            yield return Page("wz01");

            // ---- Work zone ----
            Check("work zone step: exploring is open (manual)", ob.Section == OnboardingSection.WorkZone && session.Core.State.chestSearchActive
                && !session.Core.AutoExplore);
            yield return Page("wz02");
            head.rotation = Quaternion.identity;
            yield return WaitFor(() => ob.CurrentLineId == "wz03", 3f);
            Check("turned back: \"Let's set something up\" in the center", ob.CurrentLineId == "wz03" && sys.CurrentLayout == SystemLineView.Layout.Center);
            yield return Page("wz04a");
            var anchors = host.Get<AnchorPanel>();
            Check("\"Open Anchors\": the icon joins and is pointed at, nothing opens by itself",
                hud.IsToolVisible(MainHud.ToolId.Anchors) && !host.AnyOpen && hud.PointedTool == MainHud.ToolId.Anchors && !ob.IsPage,
                $"{host.Current?.Name} open {host.AnyOpen}");
            yield return new WaitForSecondsRealtime(0.5f);
            Check("focus not on Anchors yet: \"Swipe to Anchors\"", hud.FocusedTool != MainHud.ToolId.Anchors && sys.CurrentHint == "Swipe to Anchors",
                $"{hud.FocusedTool} '{sys.CurrentHint}'");
            Shot("ob_20b_open_anchors_arrow");
            for (int i = 0; i < 3 && hud.FocusedTool != MainHud.ToolId.Anchors; i++) yield return Send(GameAction.Prev);
            Check("swiped to Anchors: \"Tap to open\"", hud.FocusedTool == MainHud.ToolId.Anchors && sys.CurrentHint == "Tap to open", $"'{sys.CurrentHint}'");
            yield return Send(GameAction.Confirm);
            yield return Frames(2);
            Check("tap opens Anchors from the toolbar -> the name list, \"What do you usually do\"", host.Current == anchors && anchors.InNameView
                && ob.CurrentLineId == "wz04" && hud.PointedTool == null, $"{ob.CurrentLineId}");
            Shot("ob_21_zone_names");
            yield return Page("wz05");
            yield return Send(GameAction.Next);
            yield return Send(GameAction.Confirm);
            Check("a name confirmed -> \"Stay right there and tap\"", anchors.NameConfirmed && ob.CurrentLineId == "wz06");
            yield return Send(GameAction.Confirm);   // Place anchor here (no anchor system here: "not available")
            Check("\"Place anchor here\" tapped -> \"Saved!\"", ob.CurrentLineId == "wz07");
            Shot("ob_22_zone_saved");
            yield return Page("wz08");
            Check("after the first anchor: \"Double-tap to go back\", waits with Anchors open", !ob.IsPage && host.Current == anchors
                && anchors.InSlotView && sys.CurrentLine == "Double-tap to go back.", $"{sys.CurrentLine}");
            Shot("ob_22b_double_tap_back");
            yield return Send(GameAction.Back);   // slot view -> the three boxes
            Check("one double tap: back at the three boxes, \"Double-tap again\"; slots 2 and 3 show only Empty",
                host.Current == anchors && host.AnyOpen && !anchors.InSlotView && sys.CurrentHint == "Double-tap again"
                && anchors.BoxesForTest.EndsWith("|/Empty|/Empty") && !anchors.BoxesForTest.StartsWith("/"),
                $"'{sys.CurrentHint}' {anchors.BoxesForTest}");
            Shot("ob_22c_anchor_boxes_empty");
            yield return Send(GameAction.Back);   // closes Anchors -> the to-do step
            yield return Frames(3);

            // ---- To-do (Editor: the voice screen returns a to-do at once) ----
            var todoSvc = FindObjectOfType<RayneoIdle.Todo.ZoneTodoService>();
            // Device test 2: nothing opens by itself; the player opens To-do from the toolbar and taps the add row.
            Check("to-do: \"Tell me one thing\" is a page, the To-do icon joins, no panel and no voice screen yet",
                ob.Section == OnboardingSection.Todo && ob.CurrentLineId == "td01" && ob.IsPage && hud.IsToolVisible(MainHud.ToolId.Todo)
                && !host.AnyOpen && !todoSvc.WaitingForVoice, $"{ob.Section} {ob.CurrentLineId}");
            yield return Page("td01a");
            Check("\"Open To-do\": the icon is pointed, nothing opens", !host.AnyOpen && hud.PointedTool == MainHud.ToolId.Todo
                && (hud.FocusedTool == MainHud.ToolId.Todo ? sys.CurrentHint == "Tap to open" : sys.CurrentHint == "Swipe to " + hud.ToolLabel(MainHud.ToolId.Todo)),
                $"{hud.FocusedTool} '{sys.CurrentHint}'");
            for (int i = 0; i < 6 && hud.FocusedTool != MainHud.ToolId.Todo; i++) yield return Send(GameAction.Next);
            for (int i = 0; i < 6 && hud.FocusedTool != MainHud.ToolId.Todo; i++) yield return Send(GameAction.Prev);
            Check("swiped to To-do: \"Tap to open\"", hud.FocusedTool == MainHud.ToolId.Todo && sys.CurrentHint == "Tap to open", $"'{sys.CurrentHint}'");
            Shot("ob_22d_open_todo_arrow");
            int todosBefore = todoSvc.Visible.Count;
            yield return Send(GameAction.Confirm);   // the toolbar opens To-do
            yield return Frames(2);
            Check("To-do open on the add row: \"Tap New to-do\", \"Tap to add\", voice not started",
                host.Current is TodoPanel && host.AnyShown && ob.CurrentLineId == "td01b" && sys.CurrentHint == "Tap to add"
                && todoSvc.Visible.Count == todosBefore, $"{ob.CurrentLineId} '{sys.CurrentHint}' todos {todoSvc.Visible.Count}");
            Shot("ob_22e_todo_add_row");
            yield return Send(GameAction.Confirm);   // the player taps "+ New to-do (voice)" -> voice screen (Editor fake)
            yield return Frames(3);
            Check("tap on the add row: the voice to-do came back: \"Got it!\", panel closed, clock + to-dos appear",
                ob.CurrentLineId == "td03" && hud.ClockVisible && hud.ZoneTodosVisible && !host.AnyOpen,
                $"{ob.Section} {ob.CurrentLineId}");
            yield return new WaitForSecondsRealtime(1.3f); // new toolbar icons blink for 1.2 s
            Shot("ob_23_todo_got_it");
            yield return Page("td04");
            yield return Page("tb01");

            // ---- Toolbar ----
            Check("toolbar: Profile + Settings join (5 icons), waits for a swipe", hud.IsToolVisible(MainHud.ToolId.Profile)
                && hud.IsToolVisible(MainHud.ToolId.Settings) && hud.VisibleToolCount == 5 && !ob.IsPage);
            var focus0 = hud.FocusedTool;
            yield return Send(GameAction.Next);
            Check("a swipe moves the toolbar focus -> \"Visit Profile\"", ob.CurrentLineId == "tb02" && hud.FocusedTool != focus0, hud.FocusedTool.ToString());
            yield return new WaitForSecondsRealtime(1.3f); // new toolbar icons blink for 1.2 s
            Shot("ob_24_toolbar");
            yield return Page("tb03");
            yield return Page("pm01");
            Check("Pomodoro: the last icon joins (6)", hud.IsToolVisible(MainHud.ToolId.Pomodoro) && hud.VisibleToolCount == 6);
            yield return new WaitForSecondsRealtime(1.3f); // new toolbar icons blink for 1.2 s
            Shot("ob_25_pomodoro");
            yield return Page("pm02");
            yield return Page("pm03");
            yield return Page("pm04");
            yield return Page("en01");
            yield return Page("en02");
            Shot("ob_26_end_line");
            yield return Send(GameAction.Confirm);
            yield return WaitFor(() => !ob.Active, 2f);
            yield return Frames(2);
            Check("end: the frame folds away, onboarding done, full HUD, Auto box offered",
                !ob.Active && data.onboardingDone && !sys.IsShowing && hud.VisibleToolCount == 6 && hud.CoinsVisible && hud.ClockVisible
                && map.GetComponent<AutoExploreButton>().Visible && input.Overlay == null, $"active {ob.Active} sys {sys.IsShowing}");
            yield return new WaitForSecondsRealtime(1.3f); // new toolbar icons blink for 1.2 s
            Shot("ob_27_full_hud");
        }

        // ================================================================ skip

        private IEnumerator SkipChecks(GameSession session)
        {
            head.rotation = Quaternion.identity;
            session.ResetSlot();
            yield return Frames(3);
            Check("skip: fresh save back at line 1", ob.CurrentLineId == "op01");
            yield return Send(GameAction.Back);
            Check("double tap with no panel: \"Skip tutorial?\"", ob.SkipPromptShown && sys.CurrentLine == "Skip tutorial?" && sys.CurrentHint.StartsWith("Tap"));
            Shot("ob_28_skip_prompt");
            yield return Send(GameAction.Next);
            Check("any other gesture stays: back on line 1", !ob.SkipPromptShown && ob.CurrentLineId == "op01" && sys.CurrentLine.StartsWith("Host?!"));
            yield return Send(GameAction.Back);
            yield return Send(GameAction.Confirm);
            yield return Frames(2);
            var d = session.Data;
            bool chestLeft = session.Island.State.spots.Exists(s => s.hasChest && s.isTutorial);
            Check("tap confirms: done, full HUD, 48 trash, tutorial chest left on the map (not granted), exploring open",
                !ob.Active && d.onboardingDone && hud.VisibleToolCount == 6 && hud.CoinsVisible && session.Trash.Count == session.Config.trashStartPieces
                && chestLeft && session.Core.State.coins < 1 && session.Core.State.chestSearchActive && !sys.IsShowing,
                $"trash {session.Trash.Count} chest {chestLeft} coins {session.Core.State.coins:F2}");
            yield return Frames(2);
            Shot("ob_29_skipped");
        }

        // ================================================================ resume

        private IEnumerator ResumeChecks(GameSession session, PanelHost host)
        {
            head.rotation = Quaternion.identity;
            // Resume in the clear-trash step with 2 pieces done: welcome back, then only "1 more".
            session.ResetSlot();
            yield return Frames(2);
            var d = session.Data;
            d.onboardingStep = (int)OnboardingSection.ClearTrash;
            d.onboardingSeen = true;
            d.onboardingTrashCleared = 2;
            session.Trash.SetPieces(46);
            session.Save();
            ob.RestartFromSaveForTest();
            yield return Frames(2);
            Check("resume: the welcome-back line first", ob.ResumedWithWelcome && ob.CurrentLineId == "rs01" && ob.IsPage
                && sys.CurrentLine == "Welcome back! Let's pick up where we left off.");
            Check("resume: HUD as it was (coins shown, no toolbar icons yet), map shown", hud.CoinsVisible && hud.VisibleToolCount == 0 && map.ExplorerVisible);
            Shot("ob_30_welcome_back");
            yield return Send(GameAction.Confirm);
            Check("resume at the saved step: only one piece left", ob.Section == OnboardingSection.ClearTrash && sys.CurrentHint == "1 more",
                $"{ob.Section} '{sys.CurrentHint}'");

            // Resume at the first upgrade: Collection icon kept, sidebar comes back with its line.
            d.onboardingStep = (int)OnboardingSection.Upgrade;
            d.tutorialChestOpened = true;
            session.Core.State.coins = 0;
            session.Save();
            ob.RestartFromSaveForTest();
            yield return Frames(2);
            Check("resume at the upgrade: welcome back, Collection icon kept, sidebar still hidden",
                ob.CurrentLineId == "rs01" && hud.IsToolVisible(MainHud.ToolId.Collection) && hud.VisibleToolCount == 1
                && !map.GetComponent<UpgradeSidebar>().Visible);
            yield return Send(GameAction.Confirm);
            Check("then the upgrade step again (sidebar appears; a short save is topped up to the Lv 1 price, 15)", ob.CurrentLineId == "up01"
                && map.GetComponent<UpgradeSidebar>().Visible && session.Core.State.coins >= 14.9, $"{ob.CurrentLineId} coins {session.Core.State.coins:F0}");
            ob.Skip();
            yield return Frames(2);
            Check("resume: skip from there finishes", !ob.Active && session.Data.onboardingDone);
        }

        // ================================================================ helpers

        /// <summary>Aim at the free trash piece nearest to the Player and tap; returns once the errand is queued.</summary>
        private IEnumerator ClearNearestTrash(GameSession session)
        {
            var trash = map.GetComponent<TrashView>();
            var it = trash.Items.Where(i => i.image != null && !i.queued).OrderBy(i => Vector2.Distance(i.center, map.ExplorerTexel)).FirstOrDefault();
            if (it == null) { Fail("trash: a piece to clear", "none"); yield break; }
            yield return HudSnapshot.AimAt(map, head, it.center);
            yield return Send(GameAction.Confirm);
        }

        /// <summary>Tap the current page and check the next one is `next`.</summary>
        private IEnumerator Page(string next)
        {
            string from = ob.CurrentLineId;
            yield return Send(GameAction.Confirm);
            yield return Frames(1);
            if (ob.CurrentLineId != next) Fail($"page {from} -> {next}", $"now '{ob.CurrentLineId}' (section {ob.Section})");
        }

        private static IEnumerator WaitFor(Func<bool> done, float seconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!done() && Time.realtimeSinceStartup - t0 < seconds) yield return null;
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
            Shot("ob_411_sidebar_aim");
            yield return Send(GameAction.Confirm);
            Check("sidebar: aim + tap buys one coin rate level", core.UpgradeLevel(C) == level0 + 1
                && System.Math.Abs(core.State.coins - (2000 - cost)) < 0.5 && !host.AnyOpen,
                $"level {core.UpgradeLevel(C)}, coins {core.State.coins:F1}");
            yield return Frames(2);
            Shot("ob_412_sidebar_bought");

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
        /// price, refuses with too few coins and buys auto exploration once (the column stays: ON), then tap = OFF / ON.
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
                !core.AutoExplore && core.CanManualSearch && area >= 0 && map.StatusText == "Tap a ? to explore",
                $"auto {core.AutoExplore}, area {area}, status '{map.StatusText}'");
            Check("explore: Auto box shows its price", autoBox.Offered && autoBox.TextForTest == "Auto|1,000", autoBox.TextForTest);
            if (area < 0) yield break;

            // Point and go (Yaxin 2026-12-06): a tap on empty land (here right next to a piece of trash, i.e. a missed
            // trash tap) walks the Player to that spot and it stays there. No trip starts and the map row still says
            // "Tap a ? to explore".
            session.Trash.SetPieces(1);
            yield return Frames(3);
            var piece = map.GetComponent<TrashView>().Items.FirstOrDefault(i => i.image != null);
            bool aimedEmpty = false;
            Vector2 moveSpot = default;
            if (piece != null)
            {
                foreach (var off in new[] { new Vector2(6, 0), new Vector2(-6, 0), new Vector2(0, 6), new Vector2(0, -6), new Vector2(7, 3), new Vector2(-7, -3) })
                {
                    var spot = piece.center + off;
                    if (!TreasureMapView.IsOnLand(spot, 1f)) continue;
                    yield return HudSnapshot.AimAt(map, head, spot);
                    yield return Frames(2);
                    if (aim.HoverNameForTest == "empty") { aimedEmpty = true; moveSpot = spot; break; }
                }
            }
            if (aimedEmpty) yield return Send(GameAction.Confirm);
            yield return Frames(2);
            bool ordered = aim.MoveOrderedForTest;
            double coinsAtMove = core.State.coins; // a walk to empty land is no search: it pays nothing
            float until = Time.realtimeSinceStartup + 8f;
            while (aimedEmpty && Vector2.Distance(map.ExplorerTexel, moveSpot) > 1f && Time.realtimeSinceStartup < until) yield return null;
            float arrived = Vector2.Distance(map.ExplorerTexel, moveSpot);
            yield return new WaitForSecondsRealtime(1.5f); // it must stay put, not walk back to the center
            float stayed = Vector2.Distance(map.ExplorerTexel, moveSpot);
            Check("explore: a tap on empty land (next to trash) walks the Player there and it stays; no search paid, 'Tap a ? to explore'",
                aimedEmpty && ordered && arrived <= 1f && stayed <= 1f && Math.Abs(core.State.coins - coinsAtMove) < 1e-9
                && map.StatusText == "Tap a ? to explore",
                $"aimed empty {aimedEmpty}, ordered {ordered}, arrived {arrived:F1}, after 1.5 s {stayed:F1}, coins +{core.State.coins - coinsAtMove:F1}, status '{map.StatusText}'");
            Shot("ob_412b_explore_empty_land_move");
            session.Trash.SetPieces(0);
            yield return new WaitForSecondsRealtime(1.6f); // result hint fades

            yield return HudSnapshot.AimAt(map, head, map.AreaRectTexels(area).center);
            Shot("ob_413_explore_aim");
            Check("map view: clock, coins and zone shown on the map (row above it), same clock as the HUD",
                hud.MapInfoForTest.StartsWith(hud.ClockShownText + "|") && hud.MapInfoForTest.Split('|')[1].Length > 0,
                $"'{hud.MapInfoForTest}'");
            double coinsBeforeTap = core.State.coins;
            yield return Send(GameAction.Confirm);
            Check("explore: aim at a ? + tap = one search: +1 at once (Coin Rate 1 = 1.1), '+1' over the Player, chest area there",
                core.State.coins - coinsBeforeTap >= 1 - 1e-9 && core.State.coins - coinsBeforeTap < 2 && aim.LastFloatForTest == "+1"
                && session.Island.State.searchArea == area && !host.AnyOpen,
                $"+{core.State.coins - coinsBeforeTap:F2}, float '{aim.LastFloatForTest}', area {session.Island.State.searchArea}");
            yield return Frames(2);
            Shot("ob_414_explore_trip");
            // The Player walks to the area, searches there for manualSearchSeconds (blinking "?" over it), then stays put.
            float standUntil = Time.realtimeSinceStartup + 10f;
            while (!map.SearchSignActiveForTest && Time.realtimeSinceStartup < standUntil) yield return null;
            bool signShown = map.SearchSignActiveForTest;
            var standPos = map.ExplorerTexel;
            Shot("ob_414b_explore_trip_standing");
            yield return new WaitForSecondsRealtime(2f);
            float drift = Vector2.Distance(map.ExplorerTexel, standPos);
            Check("explore: the Player searches in the area with the blinking ? (1.5 s), then stands still there",
                signShown && !map.SearchSignActiveForTest && drift < 0.01f && map.AreaRectTexels(area).Contains(standPos),
                $"sign {signShown} -> {map.SearchSignActiveForTest}, moved {drift:F2} in 2 s, at {standPos}");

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
            Shot("ob_415_auto_aim");
            yield return Send(GameAction.Confirm);
            yield return Frames(2);
            Check("auto: aim + tap buys auto exploration once, the column stays and reads ON", core.AutoExplore && core.State.coins < 1
                && autoBox.Offered && autoBox.TextForTest == "Auto|ON" && core.SearchRunning, $"auto {core.AutoExplore}, coins {core.State.coins:F1}, {autoBox.TextForTest}");
            Shot("ob_416_auto_bought");

            // Auto column ON / OFF (review decision 2026-12-06): tap = OFF (manual again, free), tap = ON.
            core.State.coins = 0;
            yield return new WaitForSecondsRealtime(1.6f);
            yield return HudSnapshot.AimAt(map, head, AutoExploreButton.BoxTexels.center);
            yield return Send(GameAction.Confirm);
            yield return Frames(2);
            Check("auto: tap on the column switches it OFF (manual trips again, no cost, saved)", !core.AutoExplore && core.AutoExploreOwned
                && autoBox.TextForTest == "Auto|OFF" && core.State.coins < 1 && session.Data.idle.autoExploreOff && !host.AnyOpen,
                $"auto {core.AutoExplore}, {autoBox.TextForTest}");
            Shot("ob_416b_auto_off");
            yield return new WaitForSecondsRealtime(1.6f);
            yield return HudSnapshot.AimAt(map, head, AutoExploreButton.BoxTexels.center + new Vector2(0, -1));
            yield return Send(GameAction.Confirm);
            yield return Frames(2);
            Check("auto: another tap switches it back ON", core.AutoExplore && autoBox.TextForTest == "Auto|ON" && core.SearchRunning,
                $"auto {core.AutoExplore}, {autoBox.TextForTest}");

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
            Check("buildings: box shows Build + next price (500), plots empty and not drawn (bare land, device test)", box.Visible && box.TextForTest == "Build|500" && view.PlotsShownForTest == 0
                && b.Age == 0 && view.TextureForTest(0) == BuildingArt.EmptyPlot, box.TextForTest);

            yield return HudSnapshot.AimAt(map, head, BuildingsBox.BoxTexels.center);
            Shot("ob_417_buildings_aim");
            yield return Send(GameAction.Confirm);
            yield return Frames(2);
            var panel = host.Buildings;
            Check("buildings: aim + tap opens the Wilderness Age list (shown while the map is in view)",
                host.Current == panel && panel.IsOpen && host.AnyShown && panel.TitleForTest == "Wilderness Age  -  Buildings"
                && panel.RowsForTest.Split('|').Length == 4 && panel.RowsForTest.StartsWith("Campfire")
                && panel.RowsForTest.EndsWith("Landmark: Stone Circle  locked"),
                $"{panel.TitleForTest} / {panel.RowsForTest}");
            Shot("ob_418_buildings_list");

            yield return Send(GameAction.Confirm);
            Check("buildings: too few coins, tap builds nothing", core.PlotAge(0) == -1 && panel.IsOpen, $"plot 1 {core.PlotAge(0)}");
            // Landmark lock: 0/3 built -> tap on the landmark row is refused with the reason, nothing spent.
            core.State.coins = 8000;
            panel.Focus = 3;
            var lockedTap = panel.BuyFocused();
            Check("buildings: landmark row locked before the 3 buildings (tap refused, nothing spent)",
                lockedTap == Idle.BuildingSystem.BuyResult.Locked && b.Age == 0 && System.Math.Abs(core.State.coins - 8000) < 1e-9,
                $"{lockedTap}, age {b.Age}, coins {core.State.coins}");
            Shot("ob_418b_landmark_locked");
            panel.Focus = 0;
            core.State.coins = 1500;
            yield return Send(GameAction.Confirm);
            yield return Frames(2);
            Check("buildings: after the first building the empty plots show their dashed frames", core.PlotAge(0) == 0
                && view.PlotsShownForTest == 3 && view.TextureForTest(1) == BuildingArt.EmptyPlot, $"shown {view.PlotsShownForTest}");
            Shot("ob_418c_first_building_frames");
            for (int i = 0; i < 2; i++) yield return Send(GameAction.Confirm);
            yield return Frames(2);
            Check("buildings: three taps build the three Wilderness buildings (1,500 -> 0), drawn on the map",
                core.PlotAge(0) == 0 && core.PlotAge(1) == 0 && core.PlotAge(2) == 0 && core.State.coins < 1
                && view.TextureForTest(0) == BuildingArt.Building(0, 0) && view.TextureForTest(2) == BuildingArt.Building(0, 2) && panel.Focus == 3,
                $"plots {core.PlotAge(0)},{core.PlotAge(1)},{core.PlotAge(2)}, coins {core.State.coins:F1}, focus {panel.Focus}");
            Shot("ob_419_buildings_built");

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
            Shot("ob_420_age_stone");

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
        /// Pets in the live scene (P3-W7 + 2026-12-06 review): Profile > Pets lists "No pet" + four pets at 1,500, too few coins
        /// adopts nothing, a tap adopts the Cat and takes it along, adopting the Dog swaps, a tap takes the Cat back; the Pet
        /// box appears on the sidebar and aim + tap buys Pet Lv 1 (2 pieces per interval); only the Cat is on the map,
        /// beside the Player,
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
            var sidebar = map.GetComponent<UpgradeSidebar>();
            Check("pets: Profile > Pets lists \"No pet\" (with you) and four pets at 1,500 each; no Pet box on the sidebar yet",
                profile.PetRowsForTest == "No pet   with you|Cat   1,500|Dog   1,500|Bird   1,500|Turtle   1,500"
                && profile.PetPreviewForTest.StartsWith("1,500 coins") && sidebar != null && !sidebar.IsShown(Idle.UpgradeKind.Pet)
                && sidebar.BoxTextForTest(Idle.UpgradeKind.Pet) == "",
                $"{profile.PetRowsForTest} / {profile.PetPreviewForTest}");
            yield return Send(GameAction.Confirm);
            Check("pets: too few coins, tap adopts nothing", !pets.Owns("cat") && core.State.coins < 1 && host.Current is ProfilePanel);
            core.State.coins = 1500;
            yield return Send(GameAction.Confirm);
            Check("pets: tap adopts the Cat and takes it along (1 trash / 60 min)", pets.Owns("cat") && pets.ActiveId == "cat"
                && core.State.coins < 1 && profile.PetRowsForTest.StartsWith("No pet|Cat   with you") && profile.PetPreviewForTest.Contains("1 trash / 60 min"),
                $"{profile.PetRowsForTest} / {profile.PetPreviewForTest}");
            core.State.coins = 1500;
            profile.FocusPetForTest("dog");
            yield return Send(GameAction.Confirm);
            bool dogWith = pets.ActiveId == "dog" && profile.PetRowsForTest.StartsWith("No pet|Cat   owned|Dog   with you");
            profile.FocusPetForTest("cat");
            yield return Send(GameAction.Confirm);
            Check("pets: only one pet with you (Dog adopted = with you, Cat owned; tap on the Cat takes it back along, free)",
                dogWith && pets.ActiveId == "cat" && pets.OwnedCount == 2 && core.State.coins < 1
                && profile.PetRowsForTest.StartsWith("No pet|Cat   with you|Dog   owned"), profile.PetRowsForTest);
            Shot("ob_421_profile_pets");
            host.Current.Close();
            yield return Frames(2);

            // Pet upgrade on the map sidebar (4th box once a pet is owned): more pieces per interval.
            core.State.coins = 500;
            yield return new WaitForSecondsRealtime(1.6f);
            yield return HudSnapshot.AimAt(map, head, UpgradeSidebar.BoxRectTexels(Idle.UpgradeKind.Pet).center);
            bool boxShown = sidebar.IsShown(Idle.UpgradeKind.Pet) && sidebar.BoxTextForTest(Idle.UpgradeKind.Pet) == "Lv 0|500";
            Shot("ob_421b_sidebar_pet_box");
            yield return Send(GameAction.Confirm);
            yield return Frames(2);
            Check("pets: the sidebar shows the Pet box (Lv 0, 500); aim + tap buys Pet Lv 1 = 2 trash / 60 min",
                boxShown && core.State.petLevel == 1 && pets.PiecesPerInterval == 2 && core.State.coins < 1
                && sidebar.BoxTextForTest(Idle.UpgradeKind.Pet) == "Lv 1|750", $"shown {boxShown}, {sidebar.BoxTextForTest(Idle.UpgradeKind.Pet)}");

            session.Trash.SetPieces(6);
            head.rotation = Quaternion.Euler(6f, 55f, 0);
            yield return new WaitForSecondsRealtime(0.4f);
            Check("pets: only the pet with you (Cat) is on the map, beside the Player", view.SpriteCount == 1 && !float.IsInfinity(view.PetTexel("cat").x)
                && Vector2.Distance(view.PetTexel("cat"), map.ExplorerTexel) < 20f, $"sprites {view.SpriteCount}");

            int walked0 = view.WalkedPickups, cleared0 = pets.State.totalCleared, prevTier = demo.Tier;
            bool sawWalk = false, aimBlocked = false;
            var trashView = map.GetComponent<TrashView>();
            demo.SetTier(2); // 1800x: one 60-min interval = 2 s
            float t0 = Time.realtimeSinceStartup;
            while (view.WalkedPickups == walked0 && Time.realtimeSinceStartup - t0 < 15f)
            {
                int slot = pets.TargetOf("cat");
                if (!sawWalk && slot >= 0 && view.WalkingCount == 1 && trashView.TrySlotTexel(slot, out var spot))
                {
                    sawWalk = true;
                    var picked = trashView.Pick(spot + new Vector2(0, 2f));
                    aimBlocked = picked == null || !picked.slots.Contains(slot);
                    Shot("ob_422_pet_walking");
                }
                yield return null;
            }
            demo.SetTier(prevTier);
            Check("pets: on the map the Cat walks to a piece on its own and clears it (+5), the piece cannot be aimed at meanwhile",
                sawWalk && aimBlocked && view.WalkedPickups > walked0 && pets.State.totalCleared > cleared0,
                $"walk {sawWalk}, aim blocked {aimBlocked}, walked {view.WalkedPickups - walked0}, cleared {pets.State.totalCleared - cleared0}");
            yield return Frames(3);
            Shot("ob_423_pet_cleared");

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
            else Fail(name, $"{detail} (section {ob?.Section}, line {ob?.CurrentLineId})");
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

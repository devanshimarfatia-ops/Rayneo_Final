using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RayneoIdle.Game;
using RayneoIdle.GameInput;
using RayneoIdle.Idle;
using RayneoIdle.Todo;
using RayneoIdle.UI;
using RayneoIdle.Zones;
using UnityEngine;

namespace RayneoIdle.Onboarding
{
    /// <summary>
    /// Sections of the System-led onboarding (GDD 9.5 order, Prototype 3 Scope P3-W4 / P3.8). Saved as int in
    /// SaveData.onboardingStep: never reorder, only append. A resume starts again at the start of the saved section.
    /// </summary>
    public enum OnboardingSection
    {
        Opening = 0,     // P3.8 lines 1-14: subtitles, frame, head turn to the map, map draws itself, Player sits up, 48 trash
        ClearTrash = 1,  // line 15 + "Clear trash": the Player clears 3 pieces (coins appear), a "?" area appears
        Explore = 2,     // "Tap to explore": tap the "?" area, the tutorial search fills the progress bar
        Chest = 3,       // the tutorial chest drops; cat face; open it
        Pack = 4,        // open the fixed tutorial pack (4 new + 1 duplicate); Collection icon; the player opens it; silhouettes; double tap back
        Upgrade = 5,     // sidebar appears, buy coin rate level 1; Buildings box + the idea of ages
        WorkZone = 6,    // exploring opens; back to the room; the player opens Anchors; name + place the first work zone; double tap back
        Todo = 7,        // To-do icon; voice to-do (system startTodo) or pick an existing one; clock + to-dos appear
        Toolbar = 8,     // Profile + Settings icons; swipe through the toolbar
        Pomodoro = 9,    // Pomodoro icon and its rules
        End = 10,        // last lines; the frame folds away; the full HUD is in place
        Done = 11,
    }

    /// <summary>
    /// P3-W4 System-led onboarding (replaces the W11 controller and the Prototype 2 trash step). The System (a pixel face in
    /// a square frame, SystemLineView) leads every step with one line per page from the line table (SystemLines).
    ///
    /// Flow: one coroutine per section (Run / Section*). Two kinds of pages:
    /// - Page: a tap turns the page (the controller is the InputAdapter overlay, so the tap never reaches the map / HUD).
    /// - Wait: the line stays up while the player does the thing it asks for (taps go to the game as usual); the page
    ///   ends when its trigger fires (each trigger is commented where it is used).
    /// Where the System sits (Update): a panel shown = Bottom; a map step = MapTop while the map is in view, else
    /// RightEdge with a blinking arrow (the frame leads the head turn); a room step = Center; the first line = TextOnly.
    ///
    /// HUD step by step (P3-D2): ApplyBaseReveal sets what earlier sections already showed (also after a resume), the
    /// sections add parts at their line: coins with the first cleared piece, the progress bar with the tutorial search
    /// (TreasureMapView shows it), Collection after the pack, sidebar with the first upgrade, Buildings box with the ages
    /// line, Anchors, To-do, clock + to-dos, Profile + Settings, Pomodoro. The Auto exploration box appears at the end.
    ///
    /// Skip and resume (P3-D7): with no panel open, a double tap shows "Skip tutorial?"; a tap confirms (everything
    /// appears, exploring opens, an unopened tutorial chest stays on the map), any other gesture cancels. With a panel
    /// open the double tap only closes the panel. The section is saved when it starts; a relaunch mid-onboarding shows
    /// the welcome-back line and replays that section (guards skip what the save already has).
    /// Voice: every shown line also plays its clip (SystemVoice, Resources/SystemVoice/&lt;id&gt;); no mute state.
    /// Starts after Start on the launch screen. Log tag [Onboarding].
    /// </summary>
    [DefaultExecutionOrder(80)] // after MainHud / PanelHost / TreasureMapView / MapAimController built their UI
    public class OnboardingController : MonoBehaviour, IGameInputHandler
    {
        private const string LogTag = "[Onboarding]";

        [Header("Tuning")]
        [Tooltip("Seconds the map takes to draw itself once it is in view (P3.8 line 4).")]
        [SerializeField] private float mapDrawSeconds = 2.4f;
        [Tooltip("Pieces of trash the Player clears in the tutorial (P3-D4, GDD 9.5).")]
        [SerializeField] private int tutorialTrash = 3;
        [Tooltip("Seconds the free chest areas blink at \"There are more chests buried down there\".")]
        [SerializeField] private float areasBlinkSeconds = 1.6f;
        [Tooltip("Seconds the Buildings box blinks when it appears (\"blinks once\").")]
        [SerializeField] private float buildingsBlinkSeconds = 1.2f;
        [Tooltip("Real seconds to wait for the system voice to-do screen to come back before the fallback line.")]
        [SerializeField] private float voiceTimeoutSeconds = 90f;

        /// <summary>Where a page belongs: the room (center of view), the island map, or subtitles only (first line).</summary>
        public enum Place { Room, Map, Text }

        // ---- state readable by tests ----
        public OnboardingSection Section { get; private set; } = OnboardingSection.Done;
        public bool Active => Section != OnboardingSection.Done;
        /// <summary>Id of the line shown now ("" = none). Skip prompt = "sk01".</summary>
        public string CurrentLineId { get; private set; } = "";
        /// <summary>The page now waits for a tap (false = waits for an action in the game).</summary>
        public bool IsPage { get; private set; }
        public bool SkipPromptShown => skipPrompt;
        public bool ResumedWithWelcome { get; private set; }
        public SystemLineView SystemView => sys;
        /// <summary>Test hook: the voice to-do fails at once (no network on the glasses), to check the fallback line.</summary>
        public bool ForceVoiceFailForTest { get; set; }
        public OnboardingMapFx Fx => fx;
        /// <summary>The tutorial area the "?" invites to (tests).</summary>
        public int GuidedArea { get; private set; } = -1;

        private GameSession session;
        private MainHud hud;
        private PanelHost panels;
        private TreasureMapView map;
        private MapAimController aim;
        private TrashView trashView;
        private UpgradeSidebar sidebar;
        private BuildingsBox buildingsBox;
        private AutoExploreButton autoBox;
        private ZoneTodoService todos;
        private SystemLineView sys;
        private OnboardingMapFx fx;
        private SystemVoice voice;

        private Coroutine flow;
        private bool gateOpen, skipPrompt, tapped;
        private Place place = Place.Room;
        private SystemLine shownLine;
        private string shownHint = "";
        // Event flags (set by subscriptions, read by Wait triggers)
        private int guidedTapped = -1;
        private bool packOpened, todoCreated, todoFinished, voiceFailed, placeTapped, toolbarSwiped;

        // ================================================================ setup

        private void Start()
        {
            session = GameSession.Instance;
            hud = FindObjectOfType<MainHud>();
            panels = FindObjectOfType<PanelHost>();
            map = FindObjectOfType<TreasureMapView>();
            aim = FindObjectOfType<MapAimController>();
            todos = FindObjectOfType<ZoneTodoService>();
            if (session == null || hud == null || panels == null || panels.SystemLine == null || map == null || InputAdapter.Instance == null)
            {
                Debug.LogError($"{LogTag} needs GameSession, MainHud, PanelHost (System line), TreasureMapView and InputAdapter");
                enabled = false;
                return;
            }
            sys = panels.SystemLine;
            trashView = map.GetComponent<TrashView>();
            sidebar = map.GetComponent<UpgradeSidebar>();
            buildingsBox = map.GetComponent<BuildingsBox>();
            autoBox = map.GetComponent<AutoExploreButton>();
            fx = map.GetComponent<OnboardingMapFx>() ?? map.gameObject.AddComponent<OnboardingMapFx>();
            voice = GetComponent<SystemVoice>() ?? gameObject.AddComponent<SystemVoice>(); // the System's voice lines
            if (aim == null) Debug.LogWarning($"{LogTag} no MapAimController: trash, explore and upgrade steps cannot be done by aiming");

            // ---- event triggers ----
            // Trigger: the Player cleared a piece (errand arrived) during "clear 3 pieces" -> count it (saved, kept on resume).
            session.Trash.OnCleared += (slot, by) =>
            {
                if (by != TrashClearer.Player || Section != OnboardingSection.ClearTrash) return;
                session.Data.onboardingTrashCleared++;
                session.Save();
            };
            // Trigger: tap on the guided "?" area (MapAimController hook) -> the tutorial search starts.
            if (aim != null) aim.OnGuidedExploreTap += area => guidedTapped = area;
            // Trigger: the tutorial chest was opened (map tap; PanelHost opens the reward window).
            session.Island.OnChestOpened += (_, r) => { if (r.isTutorial) { session.Data.tutorialChestOpened = true; session.Save(); } };
            // Trigger: any pack opened (reward window or Collection).
            session.Cards.OnPackOpened += _ => packOpened = true;
            if (todos != null)
            {
                todos.OnTodoCreated += _ => todoCreated = true;
                todos.OnTodoFinished += (_, __) => todoFinished = true;
                todos.OnVoiceCreateFailed += () => voiceFailed = true;
            }
            var anchors = panels.Get<AnchorPanel>();
            if (anchors != null) anchors.OnPlaceTapped += (_, __) => placeTapped = true;
            // Trigger: a swipe while no panel is open during the toolbar step (the HUD moves the focus itself).
            InputAdapter.Instance.OnAnyAction += a =>
            {
                if (Section == OnboardingSection.Toolbar && (a == GameAction.Prev || a == GameAction.Next) && !panels.AnyOpen && !skipPrompt)
                    toolbarSwiped = true;
            };
            session.OnStateReplaced += () => { if (gateOpen) BeginFromSave(); }; // Reset / slot switch

            // Trigger: the game (and the onboarding) begins only after Start on the launch screen.
            var start = panels.StartScreen;
            if (start != null && !start.Started) start.OnStarted += OpenGate;
            else OpenGate();
        }

        private void OpenGate()
        {
            gateOpen = true;
            BeginFromSave();
        }

        private void BeginFromSave()
        {
            StopFlow();
            var data = session.Data;
            if (data.onboardingDone)
            {
                Section = OnboardingSection.Done;
                ApplyFinishedState();
                return;
            }
            var section = (OnboardingSection)Mathf.Clamp(data.onboardingStep, 0, (int)OnboardingSection.End);
            bool resume = data.onboardingSeen;
            Debug.Log($"{LogTag} start at {section}{(resume ? " (resume)" : "")}");
            flow = StartCoroutine(Run(section, resume));
        }

        /// <summary>Test hook: restart from the saved section as if the app was relaunched (resume path).</summary>
        public void RestartFromSaveForTest() => BeginFromSave();

        private void StopFlow()
        {
            if (flow != null) StopCoroutine(flow);
            flow = null;
            skipPrompt = false;
            tapped = false;
            IsPage = false;
            CurrentLineId = "";
            if (fx != null) fx.ClearAll();
            if (map != null) { map.GuidedExploreArea = -1; map.TutorialSearchArea = -1; map.TutorialSearch01 = -1; }
            GuidedArea = -1;
            if (hud != null) hud.PointedTool = null;
            if (sys != null) sys.Hide();
            if (voice != null) voice.Stop();
        }

        // ================================================================ flow

        private IEnumerator Run(OnboardingSection from, bool resume)
        {
            Section = from;
            InputAdapter.Instance.Overlay = this;
            ApplyBaseReveal(from);
            ResumedWithWelcome = resume;
            if (resume) yield return Page("rs01", from == OnboardingSection.Opening || from >= OnboardingSection.WorkZone ? Place.Room : Place.Map);

            for (var s = from; s < OnboardingSection.Done; s++)
            {
                Section = s;
                session.Data.onboardingStep = (int)s;
                session.Save();
                Debug.Log($"{LogTag} section {s}");
                switch (s)
                {
                    case OnboardingSection.Opening: yield return Opening(); break;
                    case OnboardingSection.ClearTrash: yield return ClearTrash(); break;
                    case OnboardingSection.Explore: yield return Explore(); break;
                    case OnboardingSection.Chest: yield return Chest(); break;
                    case OnboardingSection.Pack: yield return Pack(); break;
                    case OnboardingSection.Upgrade: yield return Upgrade(); break;
                    case OnboardingSection.WorkZone: yield return WorkZone(); break;
                    case OnboardingSection.Todo: yield return TodoStep(); break;
                    case OnboardingSection.Toolbar: yield return Toolbar(); break;
                    case OnboardingSection.Pomodoro: yield return Pomodoro(); break;
                    case OnboardingSection.End: yield return End(); break;
                }
            }
            flow = null;
            Finish(skipped: false);
        }

        // ---- Opening (P3.8 lines 1-14) ----
        private IEnumerator Opening()
        {
            session.Data.onboardingSeen = true;
            session.Save();
            map.SetHidden(true);           // nothing on the right yet
            map.ExplorerVisible = false;
            yield return Page("op01", Place.Text);  // only this line of subtitles is in view
            yield return Page("op02", Place.Room);  // the frame appears
            yield return Page("op03", Place.Room);

            // Line 4: the frame leads the head turn (RightEdge + arrow); once the map is in view it draws itself.
            map.Recenter();
            map.SetDrawProgress(0f);
            map.SetHidden(false);
            ShowLine("op04", Place.Map, modal: false);
            SetHint(SystemLines.Text("hint.lookRight"));
            float drawn = 0f;
            // Trigger: the map is in view (TreasureMapView.InView, < 20 deg) -> it draws itself over mapDrawSeconds;
            // looking away pauses the drawing.
            while (drawn < mapDrawSeconds)
            {
                if (!skipPrompt && map.InView) { drawn += Time.unscaledDeltaTime; SetHint(""); }
                map.SetDrawProgress(drawn / mapDrawSeconds);
                yield return null;
            }
            map.SetDrawProgress(1f);

            map.PlaySitUp();                         // line 5: the Player sits up among the ruins
            yield return Page("op05", Place.Map);
            yield return Page("op06", Place.Map);
            yield return Page("op07", Place.Map);
            fx.ShowOldCity();                        // line 8: dashed outline of old buildings, then it fades
            yield return Page("op08", Place.Map);
            yield return Page("op09", Place.Map);
            yield return Page("op10", Place.Map);
            yield return Page("op11", Place.Map);
            session.Trash.SetPieces(session.Config.trashStartPieces); // line 12: 48 pieces cover the island (P3-D4)
            yield return Page("op12", Place.Map);
            yield return Page("op13", Place.Map);
            fx.ShowSkyline();                        // line 14: a dashed skyline flashes above the island
            yield return Page("op14", Place.Map);
        }

        // ---- Clear trash (line 15, ct01-ct04) ----
        private IEnumerator ClearTrash()
        {
            if (aim != null) aim.AimEnabled = true; // the reticle appears for the first time
            if (session.Trash.Count == 0) session.Trash.SetPieces(session.Config.trashStartPieces); // resume guard
            int Cleared() => session.Data.onboardingTrashCleared;

            if (Cleared() < 1)
            {
                // Trigger: the first piece cleared by the Player -> the coins appear + ct01.
                HighlightNearestTrash(tutorialTrash);
                yield return Wait("op15", Place.Map, () => Cleared() >= 1, () => SystemLines.Text("hint.trash"));
            }
            hud.SetCoinsVisible(true);
            if (Cleared() < 2) yield return Page("ct01", Place.Map);
            if (Cleared() < tutorialTrash)
            {
                // No line in P3.8 for pieces 2-3: the face stays with a short count hint ("2 more").
                int shownFor = -1;
                yield return Wait(null, Place.Map, () =>
                {
                    if (shownFor != Cleared()) { shownFor = Cleared(); HighlightNearestTrash(tutorialTrash - Cleared()); }
                    return Cleared() >= tutorialTrash;
                }, () => SystemLines.Text("hint.trashLeft", tutorialTrash - Cleared()));
            }
            fx.ClearHighlights();
            // A dashed "?" area appears next to the Player (the area nearest to it).
            OfferGuidedArea();
            yield return Page("ct02", Place.Map);
            yield return Page("ct03", Place.Map);
            yield return Page("ct04", Place.Map);
        }

        // ---- Explore (ex01): tap the "?" area, the tutorial search fills the progress bar ----
        private IEnumerator Explore()
        {
            // Resume guards: the chest was already found / opened.
            if (session.Data.tutorialChestOpened || TutorialChestOnMap()) yield break;
            if (aim != null) aim.AimEnabled = true;
            OfferGuidedArea();
            guidedTapped = -1;
            // Trigger: aim at the "?" and tap (MapAimController.OnGuidedExploreTap).
            yield return Wait("ex01", Place.Map, () => guidedTapped >= 0, () => "");
            int area = GuidedArea;
            fx.ClearHighlights();
            map.GuidedExploreArea = -1;
            // Tutorial search: a short fixed time (IdleConfig.tutorialChestSearchSeconds, real time, not Demo Mode);
            // the Player walks over and digs, the progress bar appears and fills. The face stays, no line.
            map.TutorialSearchArea = area;
            float t = 0f, seconds = Mathf.Max(0.5f, (float)session.Config.tutorialChestSearchSeconds);
            yield return Wait(null, Place.Map, () =>
            {
                if (!skipPrompt) t += Time.unscaledDeltaTime;
                map.TutorialSearch01 = Mathf.Clamp01(t / seconds);
                return t >= seconds;
            }, () => "");
            map.TutorialSearchArea = -1;
            map.TutorialSearch01 = -1f;
            session.Island.PlaceTutorialChest(area); // a chest drops out of the dashed area
            GuidedArea = -1;
        }

        // ---- Chest (ex02-ex05) ----
        private IEnumerator Chest()
        {
            if (session.Data.tutorialChestOpened) yield break; // resume guard
            if (!TutorialChestOnMap()) session.Island.PlaceTutorialChest();
            yield return Page("ex02", Place.Map);
            yield return Page("ex03", Place.Map);
            yield return Page("ex04", Place.Map);    // the cat face flashes for one frame first (SystemLines flash)
            HighlightTutorialChest();
            // Trigger: the tutorial chest opened (IslandMap.OnChestOpened, isTutorial) -> reward window with coins, a card, a pack.
            yield return Wait("ex05", Place.Map, () => session.Data.tutorialChestOpened);
            fx.ClearHighlights();
        }

        // ---- Pack (pk01-pk06) ----
        private IEnumerator Pack()
        {
            var cards = session.Cards;
            packOpened = false;
            bool CollectionOpen() => panels.AnyOpen && panels.Current is CollectionPanel;
            if (cards.State.unopenedPacks > 0)
            {
                // Trigger: the pack is opened (reward window tap, or the Collection's "Open pack" if the window was closed).
                yield return Wait("pk01", Place.Room, () =>
                {
                    // Window closed before the pack (double tap, or a resume): the pack waits in the Collection. Device
                    // test 1: the Collection is never opened for the player; its icon blinks with the arrow over it until
                    // the player opens it from the toolbar (then "Open pack" there).
                    bool windowGone = !(panels.AnyOpen && panels.Current is RewardWindow);
                    if (windowGone && !CollectionOpen())
                    {
                        hud.SetToolVisible(MainHud.ToolId.Collection, true);
                        hud.PointedTool = MainHud.ToolId.Collection;
                    }
                    else hud.PointedTool = null;
                    return packOpened || cards.State.unopenedPacks == 0;
                }, () => hud.PointedTool.HasValue ? ToolHint(MainHud.ToolId.Collection) : "");
                hud.PointedTool = null;
            }
            hud.SetToolVisible(MainHud.ToolId.Collection, true, blink: true); // the first toolbar icon
            yield return Page("pk02", Place.Room);
            yield return Page("pk03", Place.Room);
            yield return Page("pk04", Place.Room);
            // Device test 1 (Yaxin 2026-12-06): back on the main view the Collection is NOT opened automatically. The
            // System asks for it; trigger: the player opens the Collection from the toolbar (the reward window closes
            // with its own tap first). Skipped when the pack was opened in the Collection (it is open already).
            if (!CollectionOpen()) yield return WaitForTool("pk04a", MainHud.ToolId.Collection, CollectionOpen);
            // Device test 2 (Yaxin 2026-12-06): the Collection opens on its overview (Common / Treasured / Special) and the
            // player picks a box; a rarity page is never opened for the player. Trigger: a rarity page is shown.
            // Hints: pack reveal still on screen -> "Tap to continue"; on the overview -> swipe to a box / tap to open;
            // map in view -> turn back; panel closed -> the Collection icon blinks with the arrow again.
            var collection = panels.Get<CollectionPanel>();
            bool OnPage() => CollectionOpen() && collection != null && collection.OnPage;
            if (!OnPage())
            {
                yield return Wait("pk04b", Place.Room, () =>
                {
                    hud.PointedTool = CollectionOpen() ? (MainHud.ToolId?)null : MainHud.ToolId.Collection;
                    return OnPage();
                }, () =>
                {
                    if (!CollectionOpen()) return ToolHint(MainHud.ToolId.Collection);
                    if (!panels.AnyShown) return SystemLines.Text("hint.lookAhead");
                    if (!collection.OnOverview) return SystemLines.Text("hint.tap");     // pack reveal -> tap = overview
                    return collection.OverviewFocusForTest is int f && f >= 0 && f <= 2
                        ? SystemLines.Text("hint.boxTap") : SystemLines.Text("hint.boxSwipe");
                });
                hud.PointedTool = null;
            }
            yield return null; // PanelHost applies the map-in-view suspension in its next Update
            // Trigger: the map is in view, so the Collection is suspended (hidden). The face waits with a hint until the
            // Player turns back to face forward (or closes the panel), then the silhouettes line plays.
            if (!panels.AnyShown && panels.AnyOpen)
                yield return Wait(null, Place.Room, () => panels.AnyShown || !panels.AnyOpen, () => SystemLines.Text("hint.lookAhead"));
            yield return Page("pk05", Place.Room);
            // Trigger: the Collection is closed (double tap: page -> overview -> closed).
            yield return Wait("pk06", Place.Room, () => !panels.AnyOpen);
        }

        // ---- First upgrade + ages (up01-up07) ----
        private IEnumerator Upgrade()
        {
            var core = session.Core;
            // P3-D3 guard: the tutorial pays for coin rate level 1. Chest 500 + duplicate 50 + trash 15 already do; a resumed
            // or migrated save that is short is topped up (logged), so the step can always be finished.
            if (core.UpgradeLevel(UpgradeKind.CoinRate) == 0 && core.State.coins < core.NextUpgradeCost(UpgradeKind.CoinRate))
            {
                double gap = core.NextUpgradeCost(UpgradeKind.CoinRate) - core.State.coins;
                core.AddCoins(gap, CoinSource.Tutorial);
                Debug.Log($"{LogTag} coins topped up by {gap:F0} for the first upgrade (P3-D3 guard)");
            }
            if (aim != null) aim.AimEnabled = true;
            sidebar?.SetVisible(true);                // the sidebar appears; the coin-rate box lights up
            fx.SetHighlights(new[] { UpgradeSidebar.BoxRectTexels(UpgradeKind.CoinRate) });
            yield return Page("up01", Place.Map);
            yield return Page("up02", Place.Map);
            // Trigger: coin rate level >= 1 (aim at the box + tap buys one level, P3-W2).
            yield return Wait("up03", Place.Map, () => core.UpgradeLevel(UpgradeKind.CoinRate) >= 1);
            fx.ClearHighlights();
            yield return Page("up04", Place.Map);
            buildingsBox?.SetVisible(true);           // the Buildings box appears and blinks once
            fx.SetHighlights(new[] { BuildingsBox.BoxTexels }, buildingsBlinkSeconds);
            yield return Page("up05", Place.Map);
            yield return Page("up06", Place.Map);
            yield return Page("up07", Place.Map);
            fx.ClearHighlights();
        }

        // ---- Work zone (wz01-wz07) ----
        private IEnumerator WorkZone()
        {
            OpenExploring();                          // normal searching follows the tutorial chest (GDD 5.1)
            var free = new List<Rect>();
            for (int i = 0; i < session.Island.State.spots.Count; i++)
                if (!session.Island.State.spots[i].hasChest) free.Add(map.AreaRectTexels(i));
            fx.SetHighlights(free, areasBlinkSeconds); // the "?" areas blink: more chests turn up with more exploring
            yield return Page("wz01", Place.Map);
            fx.ClearHighlights();
            // Trigger: the map leaves the view (turned back to face forward).
            yield return Wait("wz02", Place.Room, () => !map.InView, () => map.InView ? SystemLines.Text("hint.lookAhead") : "");
            yield return Page("wz03", Place.Room);

            var anchors = panels.Get<AnchorPanel>();
            bool AnchorsOpen() => anchors != null && panels.AnyOpen && panels.Current == (PanelBase)anchors;
            if (anchors != null)
            {
                // Device test 1 (Yaxin 2026-12-06): the Anchors icon joins the toolbar and the System asks the player to
                // open it (blinking icon + arrow); trigger: Anchors opened from the toolbar. Then the name list for slot 1.
                yield return WaitForTool("wz04a", MainHud.ToolId.Anchors, AnchorsOpen);
                anchors.ShowNameList(0);              // a row of preset names for slot 1
            }
            else hud.SetToolVisible(MainHud.ToolId.Anchors, true, blink: true);
            yield return Page("wz04", Place.Room);
            // Trigger: a name confirmed in the list (or the panel closed).
            yield return Wait("wz05", Place.Room, () => anchors == null || anchors.NameConfirmed || !AnchorsOpen(),
                () => SystemLines.Text("hint.swipe"));
            placeTapped = false;
            // Trigger: "Place anchor here" tapped (placed, or no anchor system in this scene: the panel says so and the
            // onboarding moves on), or the panel closed.
            yield return Wait("wz06", Place.Room, () => anchors == null || placeTapped || !AnchorsOpen());
            todos?.SetZone(TodoZone.Work);            // the zone detector confirms it after its dwell time
            yield return Page("wz07", Place.Room);
            // Device test 1 (Yaxin 2026-12-06): after the first anchor the System teaches the double tap. Trigger: the
            // Anchors panel is closed (double tap: slot view -> the three boxes -> closed; the hint asks for the second one).
            if (AnchorsOpen())
                yield return Wait("wz08", Place.Room, () => !AnchorsOpen(),
                    () => anchors.InSlotView ? "" : SystemLines.Text("hint.backAgain"));
        }

        // ---- To-do (td01-td04) ----
        private IEnumerator TodoStep()
        {
            hud.SetToolVisible(MainHud.ToolId.Todo, true, blink: true);
            todoCreated = todoFinished = voiceFailed = false;
            if (todos != null) todos.FailVoiceForTest = ForceVoiceFailForTest;
            bool TodoOpen() => panels.AnyOpen && panels.Current is TodoPanel;
            var todoPanel = panels.Get<TodoPanel>();
            // Device test 2 (Yaxin 2026-12-06): nothing opens by itself. td01 asks (page), then the player moves the toolbar
            // selection to To-do and taps it (td01a, trigger: the To-do panel is open), then taps the "+ New to-do (voice)" row
            // (td01b). Only that tap opens the system voice screen (startTodo, DEVICE_FINDINGS); our app pauses meanwhile.
            yield return Page("td01", Place.Room);
            if (!TodoOpen()) yield return WaitForTool("td01a", MainHud.ToolId.Todo, TodoOpen);
            float t0 = -1f; // when the voice screen was started (the timeout counts from there)
            // Trigger: a new to-do came back (OnTodoCreated), voice failed / no network (OnVoiceCreateFailed), or
            // voiceTimeoutSeconds after the voice screen was started. Panel closed meanwhile -> the To-do icon is pointed again.
            yield return Wait("td01b", Place.Room, () =>
            {
                if (t0 < 0f && todos != null && todos.WaitingForVoice) t0 = Time.unscaledTime;
                hud.PointedTool = TodoOpen() ? (MainHud.ToolId?)null : MainHud.ToolId.Todo;
                return todoCreated || voiceFailed || (t0 >= 0f && Time.unscaledTime - t0 > voiceTimeoutSeconds);
            }, () =>
            {
                if (!TodoOpen()) return ToolHint(MainHud.ToolId.Todo);
                if (!panels.AnyShown) return SystemLines.Text("hint.lookAhead");
                return todoPanel != null && todoPanel.NewRowFocused ? SystemLines.Text("hint.todoTap") : SystemLines.Text("hint.todoSwipe");
            });
            hud.PointedTool = null;
            if (!todoCreated)
            {
                // Fallback (td02): pick an existing to-do in the To-do panel (finishing it, or a new voice try, also counts).
                // The panel is normally still open; if the player closed it, the To-do icon is pointed until it is open again.
                if (!TodoOpen()) yield return WaitForTool("td02", MainHud.ToolId.Todo, TodoOpen);
                yield return Wait("td02", Place.Room, () => todoCreated || todoFinished || !panels.AnyOpen);
            }
            // The new (or picked) to-do shows at the upper left: the To-do panel closes so the HUD row is visible.
            if (TodoOpen()) panels.Current.Close();
            hud.SetClockVisible(true);                // the clock and the zone's to-dos appear at the upper left
            hud.SetZoneTodosVisible(true);
            yield return Page("td03", Place.Room);
            yield return Page("td04", Place.Room);
        }

        // ---- Toolbar (tb01-tb03) ----
        private IEnumerator Toolbar()
        {
            hud.SetToolVisible(MainHud.ToolId.Profile, true, blink: true); // Profile and Settings complete the toolbar
            hud.SetToolVisible(MainHud.ToolId.Settings, true, blink: true);
            toolbarSwiped = false;
            // Trigger: a swipe across the toolbar with no panel open.
            yield return Wait("tb01", Place.Room, () => toolbarSwiped, () => SystemLines.Text("hint.swipe"));
            yield return Page("tb02", Place.Room);
            yield return Page("tb03", Place.Room);
        }

        // ---- Pomodoro (pm01-pm04) ----
        private IEnumerator Pomodoro()
        {
            hud.SetToolVisible(MainHud.ToolId.Pomodoro, true, blink: true);
            yield return Page("pm01", Place.Room);
            yield return Page("pm02", Place.Room);
            yield return Page("pm03", Place.Room);
            yield return Page("pm04", Place.Room);
        }

        // ---- End (en01-en02): the frame folds away ----
        private IEnumerator End()
        {
            yield return Page("en01", Place.Room);
            yield return Page("en02", Place.Room);
            IsPage = false;
            CurrentLineId = "";
            bool folded = false;
            sys.Fold(() => folded = true);
            while (!folded) yield return null;
        }

        // ================================================================ pages

        private IEnumerator Page(string id, Place where)
        {
            ShowLine(id, where, modal: true);
            tapped = false;
            // Trigger: a tap (Confirm through the overlay) turns the page. Paused while the skip prompt shows.
            while (!tapped || skipPrompt) yield return null;
            tapped = false;
        }

        /// <summary>id = null: no line, only the face (and the hint). hint() is re-read every frame.</summary>
        private IEnumerator Wait(string id, Place where, Func<bool> done, Func<string> hint = null)
        {
            if (id != null) ShowLine(id, where, modal: false);
            else ShowFaceOnly(where);
            while (true)
            {
                if (!skipPrompt)
                {
                    if (hint != null) SetHint(hint());
                    if (done()) break;
                }
                yield return null;
            }
        }

        /// <summary>
        /// Device test 1: the player opens a tool from the toolbar (it is never opened for them). The icon joins the
        /// toolbar and blinks with a down arrow over it (MainHud.PointedTool) while the line waits; `opened` is the trigger.
        /// </summary>
        private IEnumerator WaitForTool(string id, MainHud.ToolId tool, Func<bool> opened)
        {
            hud.SetToolVisible(tool, true, blink: true);
            hud.PointedTool = tool;
            yield return Wait(id, Place.Room, opened, () => ToolHint(tool));
            hud.PointedTool = null;
        }

        /// <summary>Hint under the frame while the player should open `tool`: close what is in the way, turn back, swipe, tap.</summary>
        private string ToolHint(MainHud.ToolId tool)
        {
            if (panels.AnyShown)
                return panels.Current is RewardWindow ? SystemLines.Text("hint.tap") : SystemLines.Text("hint.closePanel");
            if (map.InView) return SystemLines.Text("hint.lookAhead"); // the toolbar hides while the map is in view
            return hud.FocusedTool == tool ? SystemLines.Text("hint.toolTap") : SystemLines.Text("hint.toolSwipe", hud.ToolLabel(tool));
        }

        private void ShowLine(string id, Place where, bool modal)
        {
            var line = SystemLines.Get(id);
            shownLine = line;
            place = where;
            IsPage = modal;
            CurrentLineId = id;
            sys.SetLayout(LayoutNow());
            sys.Show(line.text, line.face, line.flash);
            voice?.Play(id); // Trigger: a line is shown -> its voice clip plays (cuts off the previous one)
            // "Tap to continue" only on the first pages (the player learns it there) and on the welcome-back page.
            SetHint(modal && (id == "op01" || id == "op02" || id == "rs01") ? SystemLines.Text("hint.tap") : "");
            Debug.Log($"{LogTag} {(modal ? "page" : "wait")} {id}: {line.text}");
        }

        private void ShowFaceOnly(Place where)
        {
            place = where;
            IsPage = false;
            CurrentLineId = "";
            var face = shownLine != null ? shownLine.face : SystemFace.Neutral;
            shownLine = new SystemLine { id = "", face = face, text = "" };
            sys.SetLayout(LayoutNow());
            sys.Show("", face);
            SetHint("");
            voice?.Stop(); // Trigger: no line text on screen -> no voice either
        }

        private void SetHint(string text)
        {
            if (shownHint == text) return;
            shownHint = text ?? "";
            sys.SetHint(shownHint);
        }

        /// <summary>Where the System sits now (see class summary).</summary>
        private SystemLineView.Layout LayoutNow()
        {
            if (panels.AnyShown) return SystemLineView.Layout.Bottom;
            switch (place)
            {
                case Place.Text: return SystemLineView.Layout.TextOnly;
                case Place.Map: return map.InView ? SystemLineView.Layout.MapTop : SystemLineView.Layout.RightEdge;
                default: return SystemLineView.Layout.Center;
            }
        }

        private void Update()
        {
            if (session == null || !Active || sys == null) return;
            if (sys.IsShowing && !sys.Folding) sys.SetLayout(LayoutNow());
            hud.SuppressMapArrow = true;
            hud.ToastsMuted = true; // Trigger: onboarding running -> HUD toasts dropped (the System lines say what happens)
            // Trigger: the System talks at the top of the view over the map -> the map's clock / coins row hides under it.
            hud.MapInfoSuppressed = sys.IsShowing && sys.CurrentLayout == SystemLineView.Layout.MapTop;
            // The System's line replaces the panel's own hint row while it sits at the bottom.
            panels.HintOverride = sys.IsShowing && sys.CurrentLayout == SystemLineView.Layout.Bottom ? "system" : null;
        }

        // ================================================================ skip

        private void ShowSkipPrompt()
        {
            skipPrompt = true;
            var line = SystemLines.Get("sk01");
            sys.SetLayout(LayoutNow());
            sys.Show(line.text, line.face);
            voice?.Play("sk01"); // Trigger: double tap with no panel open -> "Skip tutorial?" is spoken
            sys.SetHint(SystemLines.Text("hint.skip"));
            Debug.Log($"{LogTag} skip prompt");
        }

        private void CancelSkipPrompt()
        {
            skipPrompt = false;
            voice?.Stop(); // Trigger: skip cancelled -> the old line comes back as text only (not replayed)
            if (shownLine != null)
            {
                sys.Show(shownLine.text, shownLine.face);
                sys.SetHint(shownHint);
            }
            Debug.Log($"{LogTag} skip cancelled");
        }

        /// <summary>Skip the rest of the onboarding (also tests).</summary>
        public void Skip()
        {
            if (!Active) return;
            if (panels.AnyOpen) panels.Current.Close();
            var at = Section;
            StopFlow();
            Section = at;
            Finish(skipped: true);
        }

        // ================================================================ finish

        private void Finish(bool skipped)
        {
            var data = session.Data;
            var at = Section;
            // Skipped before line 12: the island still starts covered in trash (P3-D4).
            if (skipped && at == OnboardingSection.Opening && session.Trash.Count == 0) session.Trash.SetPieces(session.Config.trashStartPieces);
            // An unopened tutorial chest stays on the map (not granted).
            if (!data.tutorialChestOpened && !TutorialChestOnMap()) session.Island.PlaceTutorialChest();
            OpenExploring();
            data.onboardingDone = true;
            data.onboardingStep = (int)OnboardingSection.Done;
            Section = OnboardingSection.Done;
            session.Save();
            ApplyFinishedState();
            if (skipped) hud.Toast("Tutorial skipped");
            Debug.Log($"{LogTag} finished (skipped={skipped}, at {at})");
        }

        /// <summary>Everything in place (end, skip, or a save that already finished the onboarding).</summary>
        private void ApplyFinishedState()
        {
            if (InputAdapter.Instance != null && InputAdapter.Instance.Overlay == (IGameInputHandler)this) InputAdapter.Instance.Overlay = null;
            skipPrompt = false;
            IsPage = false;
            CurrentLineId = "";
            hud.ShowAllParts();
            hud.SuppressMapArrow = false;
            hud.ToastsMuted = false;
            panels.HintOverride = null;
            map.SetHidden(false);
            map.SetDrawProgress(1f);
            map.ExplorerVisible = true;
            map.GuidedExploreArea = -1;
            map.TutorialSearchArea = -1;
            map.TutorialSearch01 = -1f;
            if (aim != null) aim.AimEnabled = true;
            sidebar?.SetVisible(true);
            buildingsBox?.SetVisible(true);
            autoBox?.SetVisible(true);
            fx?.ClearAll();
            if (sys != null && sys.IsShowing && !sys.Folding) sys.Hide();
            // The voice is not stopped here: after the last page en02 may finish while the frame folds (skip stops it in StopFlow).
        }

        /// <summary>What earlier sections already showed (P3-D2), for a fresh start or a resume at `section`.</summary>
        private void ApplyBaseReveal(OnboardingSection section)
        {
            var data = session.Data;
            bool opening = section == OnboardingSection.Opening;
            hud.SetCoinsVisible(section > OnboardingSection.ClearTrash || (section == OnboardingSection.ClearTrash && data.onboardingTrashCleared >= 1));
            hud.SetClockVisible(section > OnboardingSection.Todo);
            hud.SetZoneTodosVisible(section > OnboardingSection.Todo);
            hud.SetToolVisible(MainHud.ToolId.Collection, section > OnboardingSection.Pack);
            hud.SetToolVisible(MainHud.ToolId.Anchors, section > OnboardingSection.WorkZone);
            hud.SetToolVisible(MainHud.ToolId.Todo, section > OnboardingSection.Todo);
            hud.SetToolVisible(MainHud.ToolId.Profile, section > OnboardingSection.Toolbar);
            hud.SetToolVisible(MainHud.ToolId.Settings, section > OnboardingSection.Toolbar);
            hud.SetToolVisible(MainHud.ToolId.Pomodoro, section > OnboardingSection.Pomodoro);
            sidebar?.SetVisible(section > OnboardingSection.Upgrade);
            buildingsBox?.SetVisible(section > OnboardingSection.Upgrade);
            autoBox?.SetVisible(false);               // auto exploration is offered after the onboarding
            map.SetHidden(opening);
            map.SetDrawProgress(1f);
            map.ExplorerVisible = !opening;
            if (aim != null) aim.AimEnabled = !opening;
            if (section >= OnboardingSection.WorkZone) OpenExploring();
            else if (section >= OnboardingSection.ClearTrash && session.Trash.Count == 0) session.Trash.SetPieces(session.Config.trashStartPieces);
        }

        // ================================================================ helpers

        private void OpenExploring()
        {
            if (session.Core.State.chestSearchActive) return;
            session.Core.StartChestSearch();
            session.Island.OnSearchStarted();
        }

        private bool TutorialChestOnMap() => session.Island.State.spots.Exists(s => s.hasChest && s.isTutorial);

        /// <summary>The "?" area nearest to the Player (a dashed area next to it, P3.8 "Clear trash").</summary>
        private void OfferGuidedArea()
        {
            if (GuidedArea < 0)
            {
                var p = TreasureMapView.TexelToAreaSpace(map.ExplorerTexel);
                GuidedArea = session.Island.NearestFreeArea(p.x, p.y);
            }
            map.GuidedExploreArea = GuidedArea;
            if (GuidedArea >= 0) fx.SetHighlights(new[] { map.AreaRectTexels(GuidedArea) });
        }

        private void HighlightNearestTrash(int count)
        {
            if (trashView == null || count <= 0) { fx.ClearHighlights(); return; }
            var from = map.ExplorerTexel;
            var boxes = trashView.Items.Where(it => it.image != null && !it.queued)
                .OrderBy(it => Vector2.Distance(it.center, from)).Take(count)
                .Select(it => { var s = it.image.rectTransform.sizeDelta / TreasureMapView.TexelPx; return new Rect(it.center - s / 2f, s); })
                .ToList();
            fx.SetHighlights(boxes);
        }

        private void HighlightTutorialChest()
        {
            var spots = session.Island.State.spots;
            for (int i = 0; i < spots.Count; i++)
                if (spots[i].hasChest && spots[i].isTutorial) { fx.SetHighlights(new[] { map.ChestRectTexels(i) }); return; }
        }

        // ================================================================ input

        /// <summary>
        /// InputAdapter overlay while the onboarding runs (gets every action first).
        /// Skip prompt: tap = skip, anything else = stay. Double tap: a panel open -> falls through (closes the panel);
        /// none open -> the skip prompt. A page: tap turns it; swipes go to a shown panel (its focus moves), else they
        /// are swallowed. A wait: everything goes to the game.
        /// </summary>
        public bool HandleAction(GameAction action)
        {
            if (!Active || flow == null) return false;
            if (skipPrompt)
            {
                if (action == GameAction.Confirm) Skip();
                else CancelSkipPrompt();
                return true;
            }
            if (action == GameAction.Back)
            {
                if (panels.AnyOpen) return false;
                ShowSkipPrompt();
                return true;
            }
            if (IsPage)
            {
                if (action == GameAction.Confirm) { tapped = true; return true; }
                // Device test 1 (Yaxin 2026-12-06): while the System talks over a shown panel (Collection, Anchors),
                // swipes still move the panel's focus; only a tap turns the page. With no panel, swipes are swallowed.
                return !panels.AnyShown;
            }
            return false;
        }

        private void OnDestroy()
        {
            if (InputAdapter.Instance != null && InputAdapter.Instance.Overlay == (IGameInputHandler)this) InputAdapter.Instance.Overlay = null;
        }
    }
}

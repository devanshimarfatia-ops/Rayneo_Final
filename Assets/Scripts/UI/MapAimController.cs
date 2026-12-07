using System;
using RayNeo;              // SimpleTouchForLite
using RayneoIdle.Game;
using RayneoIdle.GameInput;
using RayneoIdle.Zones;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.UI
{
    /// <summary>
    /// Head-aim pointer on the treasure map (game scene; same rules as the aim test, AimTestController).
    /// Flow: turn to the map -> reticle appears -> aim at a chest or trash -> it gets a cyan frame + hint ->
    /// temple tap runs it (chest: open; trash: turns green = ordered, the explorer stops exploring, walks there, clears
    /// it and "+N" coins float over his head) -> turn back -> reticle hides.
    /// Trash errands: FIFO queue; while it is not empty IdleCore.SearchPaused is on (trash has priority over exploring).
    /// The SDK gaze dot stays hidden (GazeDotHider); main view has no pointer.
    ///
    /// Triggers (Inspector):
    /// - Enter map view: angle between head forward and the map center below enterAngleDeg for enterHoldSeconds,
    ///   no visible panel (a panel suspended by PanelHost does not block), tracking not lost.
    /// - Exit: angle above exitAngleDeg, a panel becomes visible (reward window, Start screen), tracking lost, pause.
    /// - In map view every tap goes to the map (also on empty space, so the toolbar never gets it); swipes are
    ///   ignored; double tap (Back) falls through.
    /// - Tap target = the target under the reticle at finger-down (SimpleTouchForLite.OnTouchStart), used if the tap
    ///   arrives within touchSnapshotMaxAge (the SDK delivers a tap ~0.4 s after the finger lifts; DEVICE_FINDINGS
    ///   2026-11-21). Editor: the target under the reticle at the tap.
    /// - A tap that started in map view but arrives after exit is swallowed (no toolbar action).
    /// - A target picks the reticle if its aim box/radius contains it; the nearest one wins.
    /// - Upgrade boxes of the map's right sidebar (P3-W2, UpgradeSidebar) are targets too: tap = buy one level.
    /// - The Buildings box under them (P3-W6, BuildingsBox) is a target: tap = open the Buildings list (PanelHost).
    ///   Looking at the sidebar column counts as map view as well.
    /// - Manual exploration (exploration income, 2026-12-06): while IdleCore.CanManualSearch (auto not ON, island not
    ///   full of trash), free chest areas show a steady "?" and are targets: tap = one search, coins at once ("+N"),
    ///   then the Player walks there and searches for manualSearchSeconds (IslandMap.TryManualSearch). A tap on empty
    ///   land only walks the Player there (point and go). Automatic searches show "+N" too (core.OnSearched).
    ///   The Auto column (AutoExploreButton) is a target too: tap = buy auto exploration once, then tap = switch it ON / OFF.
    ///   Onboarding hook: TreasureMapView.GuidedExploreArea + OnGuidedExploreTap.
    /// Replaces the old chest focus (swipe) + tap on the map: TreasureMapView.ChestInputEnabled is switched off.
    /// Log tag [MapAim].
    /// </summary>
    [DefaultExecutionOrder(70)] // after TreasureMapView / MainHud / PanelHost built their UI in Start
    public class MapAimController : MonoBehaviour, IGameInputHandler
    {
        private const string LogTag = "[MapAim]";

        [Header("Map view (head direction vs map center)")]
        [SerializeField] private float enterAngleDeg = 15f;
        [SerializeField] private float enterHoldSeconds = 0.2f;
        [Tooltip("Larger than enterAngleDeg so the reticle does not flicker at the edge.")]
        [SerializeField] private float exitAngleDeg = 20f;

        [Header("Taps")]
        [SerializeField] private float touchSnapshotMaxAge = 1.2f;
        [Tooltip("Seconds the +N coin text floats over the explorer.")]
        [SerializeField] private float coinFloatSeconds = 1.2f;
        [Tooltip("Texels the +N coin text rises while it floats.")]
        [SerializeField] private float coinFloatRiseTexels = 8f;
        [SerializeField] private float resultSeconds = 1.5f;

        [Tooltip("Extra texels around a chest's art that still count as aiming at it.")]
        [SerializeField] private float chestAimMargin = 3f;

        private enum Kind { None, Chest, Trash, Upgrade, Explore, Auto, Buildings }

        /// <summary>
        /// Onboarding hook (P3-W4 "Tap to explore"): fired with the area when the player taps the map's
        /// GuidedExploreArea. Nothing else happens on that tap (no trip starts), so the onboarding can run its own
        /// tutorial search.
        /// </summary>
        public event Action<int> OnGuidedExploreTap;

        /// <summary>
        /// Onboarding hook (P3-W4): false = no map view at all (no reticle, taps never go to the map). The opening keeps it
        /// off until "Which one first, Host?" (the reticle appears for the first time). Default true.
        /// </summary>
        public bool AimEnabled { get; set; } = true;

        /// <summary>Tests: what the reticle aims at now ("empty", "trash x1", "explore area 2" ...).</summary>
        public string HoverNameForTest => hover.Name;

        /// <summary>True while the reticle is on the map (map view). Tests.</summary>
        public bool InAim => aimMode;

        private struct Target
        {
            public Kind kind;
            public int area;                     // chest
            public TrashView.Item trash;  // trash
            public Idle.UpgradeKind upgrade;     // sidebar upgrade box (P3-W2)
            public Rect box;                     // highlight box, texels
            public bool Same(Target o) => kind == o.kind && area == o.area && trash == o.trash && upgrade == o.upgrade;
            public string Name => kind == Kind.Chest ? $"chest {area}" : kind == Kind.Trash ? $"trash x{trash.trash}"
                : kind == Kind.Upgrade ? $"upgrade {upgrade}" : kind == Kind.Explore ? $"explore area {area}"
                : kind == Kind.Auto ? "auto explore" : kind == Kind.Buildings ? "buildings box" : "empty";
        }

        private TreasureMapView map;
        private TrashView trash;
        private UpgradeSidebar sidebar; // P3-W2: upgrade boxes right of the map (aim + tap buys one level)
        private AutoExploreButton autoBox; // Auto column (aim + tap buys auto exploration once, then switches it ON / OFF)
        private BuildingsBox buildingsBox; // P3-W6: Buildings box at the bottom of the sidebar (aim + tap opens the list)
        private Vector2 aimTexel, touchTexel; // reticle position (map texels): now / at finger-down
        private MainHud hud;
        private Color resultColor = Palette.Accent;
        private PanelHost panels;
        private GameSession session;
        private Transform head;
        private RectTransform mapRt;
        private RawImage reticle, frame;
        private Text hintText;

        private bool aimMode, pushed, trackingLost;
        private float enterSince = -1f;
        private Target hover;
        private string resultText;
        private float resultUntil;
        // Trash errands: tapped trash waits here; "errand" is the one the explorer walks to now.
        private readonly System.Collections.Generic.List<TrashView.Item> queue = new System.Collections.Generic.List<TrashView.Item>();
        private TrashView.Item errand;
        private class CoinFloat { public Text text; public float start; public Vector2 texel; public double coins; }
        private readonly System.Collections.Generic.List<CoinFloat> floats = new System.Collections.Generic.List<CoinFloat>();

        private bool touchValid, touchInAim;
        private Target touchTarget;
        private float touchTime;
        private float swallowUntil = -1f;

        private void Start()
        {
            map = FindObjectOfType<TreasureMapView>();
            panels = FindObjectOfType<PanelHost>();
            session = GameSession.Instance;
            head = UiFactory.FindHead();
            if (map == null || panels == null || session == null || head == null || map.MapRect == null || InputAdapter.Instance == null)
            {
                Debug.LogError($"{LogTag} needs TreasureMapView, PanelHost, GameSession, InputAdapter and a head camera");
                enabled = false;
                return;
            }
            mapRt = map.MapRect;
            map.ChestInputEnabled = false; // the pointer replaces swipe focus + tap on chests
            trash = map.GetComponent<TrashView>();
            if (trash == null) trash = map.gameObject.AddComponent<TrashView>();
            sidebar = map.GetComponent<UpgradeSidebar>(); // added by TreasureMapView.Start
            // Exploration income: every paid search (manual tap or automatic) shows "+N" over the Player.
            session.Core.OnSearched += HandleSearched;
            if (FindObjectOfType<GazeDotHider>() == null) gameObject.AddComponent<GazeDotHider>();

            var ring = new PixelCanvas(7, 7);
            ring.Clear();
            ring.RectOutline(1, 0, 5, 7, Palette.Main);
            ring.RectOutline(0, 1, 7, 5, Palette.Main);
            ring.Set(3, 3, Palette.Main);
            reticle = UiFactory.CreatePixelImage(mapRt, "Aim reticle", ring.ToTexture(), 4f, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero);
            reticle.enabled = false;
            frame = UiFactory.CreatePixelImage(mapRt, "Aim highlight", null, 1f, Vector2.zero, Vector2.zero, Vector2.zero);
            frame.enabled = false;
            // Hint inside the map, above the bottom rod. Font 24 at map size M (2 / 2.4 m) = ~20 px on the glasses.
            hintText = UiFactory.CreateText(mapRt, "Aim hint", 24, Palette.Main, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 10 * TreasureMapView.TexelPx), new Vector2(480, 32));

            if (!Application.isEditor)
            {
                try { SimpleTouchForLite.Instance.OnTouchStart.AddListener(HandleTouchStart); }
                catch (Exception e) { Debug.LogError($"{LogTag} touchpad not available: {e.Message}"); }
            }
            slam = FindObjectOfType<SlamSessionController>();
            if (slam != null) slam.OnTrackingChanged += HandleTrackingChanged;
            Debug.Log($"{LogTag} ready: enter < {enterAngleDeg} deg for {enterHoldSeconds} s, exit > {exitAngleDeg} deg");
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            float angle = AngleToMapCenter();
            bool blocked = panels.AnyShown || trackingLost || !AimEnabled;

            if (!aimMode)
            {
                if (!blocked && angle < enterAngleDeg)
                {
                    if (enterSince < 0) enterSince = now;
                    if (now - enterSince >= enterHoldSeconds) EnterAim(angle);
                }
                else enterSince = -1f;
            }
            else if (blocked) ExitAim(trackingLost ? "tracking lost" : !AimEnabled ? "aim off" : "panel shown");
            else if (angle > exitAngleDeg) ExitAim($"angle {angle:F1}");

            if (aimMode) UpdateAim();
            if (!aimMode && swallowUntil > 0 && now > swallowUntil) { swallowUntil = -1f; PopHandler(); }

            UpdateErrands();
            UpdateFloats(now);
            if (resultText != null && now >= resultUntil) resultText = null;
            RefreshHint();
        }

        /// <summary>
        /// Angle between the gaze and the map. With the upgrade sidebar shown, the smaller of the angles to the map
        /// center and to the sidebar column center, so looking straight at the sidebar also counts as map view
        /// (at map size L the column center is ~15 deg from the map center).
        /// </summary>
        private float AngleToMapCenter()
        {
            Vector3 center = mapRt.TransformPoint(mapRt.rect.center);
            float angle = Vector3.Angle(head.forward, center - head.position);
            if (sidebar != null && sidebar.Built && sidebar.Visible)
            {
                Vector3 column = mapRt.TransformPoint(mapRt.rect.min + UpgradeSidebar.ColumnCenterTexels * TreasureMapView.TexelPx);
                angle = Mathf.Min(angle, Vector3.Angle(head.forward, column - head.position));
            }
            return angle;
        }

        private void EnterAim(float angle)
        {
            aimMode = true;
            enterSince = -1f;
            swallowUntil = -1f;
            map.FollowLocked = true; // the map never moves while the player aims
            frame.rectTransform.SetAsLastSibling();   // drawn over the sidebar boxes (added after this Start)
            reticle.rectTransform.SetAsLastSibling();
            InputAdapter.Instance.Push(this);
            pushed = true;
            Debug.Log($"{LogTag} enter map view (angle {angle:F1})");
        }

        private void ExitAim(string reason)
        {
            if (!aimMode) return;
            aimMode = false;
            map.FollowLocked = false;
            SetHover(default);
            reticle.enabled = false;
            bool pendingTap = touchValid && touchInAim && Time.unscaledTime - touchTime <= touchSnapshotMaxAge && reason != "pause";
            if (pendingTap) swallowUntil = touchTime + touchSnapshotMaxAge;
            else PopHandler();
            Debug.Log($"{LogTag} exit map view ({reason})");
        }

        private void PopHandler()
        {
            if (pushed && InputAdapter.Instance != null) InputAdapter.Instance.Pop(this);
            pushed = false;
        }

        /// <summary>Head ray -> map plane -> texel -> nearest chest / trash target that contains it.</summary>
        private void UpdateAim()
        {
            var plane = new Plane(mapRt.forward, mapRt.position);
            var ray = new Ray(head.position, head.forward);
            if (!plane.Raycast(ray, out float dist) || dist <= 0) { reticle.enabled = false; SetHover(default); return; }
            Vector2 texel = ((Vector2)mapRt.InverseTransformPoint(ray.GetPoint(dist)) - mapRt.rect.min) / TreasureMapView.TexelPx;
            reticle.enabled = true;
            reticle.rectTransform.anchoredPosition = texel * TreasureMapView.TexelPx;
            aimTexel = texel;

            Target best = default;
            float bestD = float.MaxValue;
            var spots = session.Island.State.spots;
            for (int i = 0; i < spots.Count; i++)
            {
                if (!spots[i].hasChest) continue;
                var r = map.ChestRectTexels(i);
                var aim = new Rect(r.x - chestAimMargin, r.y - chestAimMargin, r.width + 2 * chestAimMargin, r.height + 2 * chestAimMargin);
                if (!aim.Contains(texel)) continue;
                float d = Vector2.Distance(texel, r.center);
                if (d < bestD) { bestD = d; best = new Target { kind = Kind.Chest, area = i, box = r }; }
            }
            var t = trash.Pick(texel);
            if (t != null)
            {
                float d = Vector2.Distance(texel, t.center);
                if (d < bestD)
                {
                    var size = t.image.rectTransform.sizeDelta / TreasureMapView.TexelPx;
                    best = new Target { kind = Kind.Trash, trash = t, box = new Rect(t.center - size / 2f, size) };
                }
            }
            // Sidebar boxes sit outside the map image, so they never overlap chests or trash.
            if (sidebar == null) sidebar = map.GetComponent<UpgradeSidebar>();
            var up = sidebar != null ? sidebar.Pick(texel) : null;
            if (up.HasValue)
                best = new Target { kind = Kind.Upgrade, upgrade = up.Value, box = UpgradeSidebar.BoxRectTexels(up.Value) };
            // P3-W5 manual exploration: a free chest area offered for a trip (steady "?") is a target when nothing
            // else is under the reticle (trash keeps clear of the areas; areas offered here hold no chest).
            if (best.kind == Kind.None)
            {
                for (int i = 0; i < spots.Count; i++)
                {
                    if (!map.IsExploreTarget(i)) continue;
                    var r = map.AreaRectTexels(i);
                    if (r.Contains(texel)) { best = new Target { kind = Kind.Explore, area = i, box = r }; break; }
                }
            }
            // The Auto column right of the upgrade sidebar (outside the map image, never overlaps land targets).
            if (autoBox == null) autoBox = map.GetComponent<AutoExploreButton>();
            if (autoBox != null && autoBox.Pick(texel))
                best = new Target { kind = Kind.Auto, box = AutoExploreButton.BoxTexels };
            // P3-W6: the Buildings box (bottom of the second column, outside the map image).
            if (buildingsBox == null) buildingsBox = map.GetComponent<BuildingsBox>();
            if (buildingsBox != null && buildingsBox.Pick(texel))
                best = new Target { kind = Kind.Buildings, box = BuildingsBox.BoxTexels };
            SetHover(best);
        }

        private void SetHover(Target t)
        {
            if (t.Same(hover)) return;
            hover = t;
            if (t.kind == Kind.None) { frame.enabled = false; }
            else
            {
                // Frame 1 texel outside the art on every side.
                var box = new Rect(t.box.x - 2, t.box.y - 2, t.box.width + 4, t.box.height + 4);
                int w = Mathf.CeilToInt(box.width), h = Mathf.CeilToInt(box.height);
                var pc = new PixelCanvas(w, h);
                pc.Clear();
                pc.RectOutline(0, 0, w, h, Palette.Main);
                if (frame.texture != null) Destroy(frame.texture);
                frame.texture = pc.ToTexture();
                frame.rectTransform.sizeDelta = new Vector2(w, h) * TreasureMapView.TexelPx;
                frame.rectTransform.anchoredPosition = new Vector2(Mathf.Round(box.x), Mathf.Round(box.y)) * TreasureMapView.TexelPx;
                frame.enabled = true;
            }
            Debug.Log($"{LogTag} aim {t.Name}");
        }

        // Trigger: finger touches the temple (no SDK delay): remember the target under the reticle.
        private void HandleTouchStart(Vector2 pos)
        {
            touchValid = true;
            touchInAim = aimMode;
            touchTarget = aimMode ? hover : default;
            touchTexel = aimTexel;
            touchTime = Time.unscaledTime;
        }

        public bool HandleAction(GameAction action)
        {
            if (!aimMode)
            {
                if (action == GameAction.Confirm && swallowUntil > 0)
                {
                    Debug.Log($"{LogTag} tap ignored: started in map view, arrived after exit");
                    touchValid = false;
                    swallowUntil = -1f;
                    PopHandler();
                    return true;
                }
                return false;
            }
            switch (action)
            {
                case GameAction.Confirm: HandleTap(); return true;
                case GameAction.Back: touchValid = false; return false; // double tap keeps its global meaning
                default: touchValid = false; return true;               // swipes do nothing in map view
            }
        }

        private void HandleTap()
        {
            Target t;
            Vector2 texel;
            if (touchValid && Time.unscaledTime - touchTime <= touchSnapshotMaxAge)
            {
                if (!touchInAim) { touchValid = false; return; }
                t = touchTarget;
                texel = touchTexel;
            }
            else { t = hover; texel = aimTexel; }
            touchValid = false;

            switch (t.kind)
            {
                case Kind.Chest:
                    if (!session.Island.State.spots[t.area].hasChest) return;
                    Debug.Log($"{LogTag} tap chest {t.area}");
                    session.Island.OpenAt(t.area); // PanelHost opens the reward window, which ends map view
                    break;
                case Kind.Trash:
                    // P3-W7: a pet set off for this piece after it was aimed at -> the tap does nothing (pet clears it).
                    if (t.trash.queued || t.trash.image == null || trash.PetOnIt(t.trash)) return;
                    t.trash.queued = true;
                    trash.ReserveForPlayer(t.trash); // P3-W7: pets leave this piece to the Player
                    trash.Flash(t.trash); // green = ordered
                    queue.Add(t.trash);
                    resultText = "Explorer on the way";
                    resultColor = Palette.Accent;
                    resultUntil = Time.unscaledTime + resultSeconds;
                    SetHover(default);
                    Debug.Log($"{LogTag} tap trash x{t.trash.trash}, queue {queue.Count}");
                    break;
                case Kind.Upgrade:
                    // P3-W2 trigger: tap on a sidebar box buys one level (no cap) if coins >= its price.
                    if (sidebar == null || !sidebar.Visible) return;
                    bool bought = sidebar.TryBuy(t.upgrade, out string result);
                    // Success: the HUD toasts the new level (MainHud, IdleCore.OnUpgraded). Refusal: toast it too, because
                    // the map hint row is often out of view while the player looks at the sidebar.
                    if (!bought) { if (hud == null) hud = FindObjectOfType<MainHud>(); if (hud != null) hud.Toast(result); }
                    resultText = result;
                    resultColor = bought ? (Color)Palette.Accent : Palette.Main;
                    resultUntil = Time.unscaledTime + resultSeconds;
                    Debug.Log($"{LogTag} tap upgrade {t.upgrade}: {(bought ? "bought" : "not enough coins")}");
                    break;
                case Kind.Explore:
                    // Onboarding hook first: the guided area reports the tap (P3-W4 runs its tutorial search) and, like any
                    // manual tap, pays one search (exploration income: tutorial taps give coins too).
                    if (map.GuidedExploreArea >= 0)
                    {
                        Debug.Log($"{LogTag} tap guided explore area {t.area}");
                        OnGuidedExploreTap?.Invoke(t.area);
                        session.Core.TryManualSearch(out _, tutorial: true);
                        SetHover(default);
                        break;
                    }
                    ManualSearchAt(t.area, "area");
                    break;
                case Kind.Buildings:
                    // P3-W6 trigger: tap on the Buildings box opens the current age's Buildings list (a panel, so map
                    // view ends; swipes choose, tap builds, double tap closes).
                    if (buildingsBox == null || !buildingsBox.Visible) return;
                    Debug.Log($"{LogTag} tap buildings box: open list");
                    SetHover(default);
                    panels.OpenBuildings();
                    break;
                case Kind.Auto:
                    // Trigger: tap on the Auto column. Not bought: buys auto exploration (one time, coins >= price) = ON.
                    // Bought: switches auto exploration ON / OFF (review decision 2026-12-06).
                    if (autoBox == null || !autoBox.Offered) return;
                    bool changedAuto = autoBox.TryTap(out string autoResult);
                    if (hud == null) hud = FindObjectOfType<MainHud>();
                    if (hud != null && autoResult.Length > 0) hud.Toast(autoResult);
                    ShowResult(autoResult, changedAuto);
                    SetHover(default);
                    Debug.Log($"{LogTag} tap auto explore: {(changedAuto ? (session.Core.AutoExplore ? "ON" : "OFF") : "not enough coins")}");
                    break;
                default:
                    // Point and go (Yaxin 2026-12-06: "点空地就去空地"): a tap on empty land sends the Player to that spot,
                    // where it stays (no search, no trip). Only a tap on a "?" area explores. Device test 1: the old rule
                    // (empty land = trip to the nearest area) started trips by accident on missed trash taps.
                    // Trigger: the tap point is on the island (not the sea). A move waits until queued trash errands are
                    // done (the newest move wins); a trash tap afterwards goes first.
                    if (!TreasureMapView.IsOnLand(texel, 1f))
                    {
                        Debug.Log($"{LogTag} tap on empty space (sea): nothing");
                        break;
                    }
                    pendingMove = texel;
                    pendingSearch = false;
                    ShowResult("On my way", true);
                    SetHover(default);
                    Debug.Log($"{LogTag} tap on empty land: move to ({texel.x:F0}, {texel.y:F0}), then wait there");
                    break;
            }
        }

        /// <summary>Empty-land move order waiting for the trash errands to finish (null = none).</summary>
        private Vector2? pendingMove;

        /// <summary>Tests: a move order is waiting or walking.</summary>
        public bool MoveOrderedForTest => pendingMove.HasValue || moving;
        private bool moving;

        /// <summary>
        /// Manual exploration (exploration income, 2026-12-06): one tap on a free chest area = one search. The coins are
        /// paid at once ("+N" over the Player via HandleSearched); the Player then walks to the area and searches there for
        /// manualSearchSeconds (blinking "?" over its head). No cooldown: more taps pay more searches. A refusal shows why
        /// (auto exploring, island full of trash).
        /// </summary>
        private void ManualSearchAt(int area, string how, bool tutorial = false)
        {
            var result = session.Island.TryManualSearch(area, out double coins, tutorial);
            string text;
            switch (result)
            {
                case Idle.IdleCore.ManualSearch.Paid: text = ""; break;
                case Idle.IdleCore.ManualSearch.AutoOn: text = "Auto exploring"; break;
                case Idle.IdleCore.ManualSearch.TrashFull: text = "Trash full - clear one first"; break;
                default: text = ""; break;
            }
            if (text.Length > 0) ShowResult(text, false);
            if (result == Idle.IdleCore.ManualSearch.Paid)
            {
                // The Player walks to the area's middle (after any trash errands) and searches there.
                var r = map.AreaRectTexels(area);
                pendingMove = new Vector2(Mathf.Round(r.center.x - 2), Mathf.Round(r.center.y - 4));
                pendingSearch = true;
            }
            SetHover(default);
            Debug.Log($"{LogTag} tap explore ({how}) area {area}: {result} +{coins:0}");
        }

        /// <summary>The pending move ends in a search action (manual search tap) instead of just standing.</summary>
        private bool pendingSearch;

        /// <summary>Minimum real seconds between two "+N" floats; searches inside it add to the newest float (Demo Mode).</summary>
        private const float FloatMergeSeconds = 0.4f;

        private void HandleSearched(double coins, int searches, bool manual)
        {
            if (coins <= 0 || mapRt == null) return;
            SpawnFloat(coins);
        }

        /// <summary>"+N" over the Player's head (trash, searches). Merges into the newest float if it is very young.</summary>
        private void SpawnFloat(double coins)
        {
            float now = Time.unscaledTime;
            if (floats.Count > 0 && now - floats[floats.Count - 1].start < FloatMergeSeconds)
            {
                var last = floats[floats.Count - 1];
                last.coins += coins;
                last.text.text = $"+{last.coins:0}";
                return;
            }
            var text = UiFactory.CreateText(mapRt, "Coin float", 26, Palette.Accent, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(120, 32));
            text.text = $"+{coins:0}";
            floats.Add(new CoinFloat { text = text, start = now, texel = map.ExplorerTexel + new Vector2(0, 12f), coins = coins });
        }

        /// <summary>Tests: the newest "+N" float text ("" = none).</summary>
        public string LastFloatForTest => floats.Count > 0 ? floats[floats.Count - 1].text.text : "";

        private void OnDestroy()
        {
            if (session != null && session.Core != null) session.Core.OnSearched -= HandleSearched;
        }

        private void ShowResult(string text, bool good)
        {
            resultText = text;
            resultColor = good ? (Color)Palette.Accent : Palette.Main;
            resultUntil = Time.unscaledTime + resultSeconds;
        }

        /// <summary>
        /// Errand loop. Trigger: queue not empty and no errand running -> send the explorer to the oldest tapped trash.
        /// Trigger on arrival: TrashSystem.Clear (pays the coins, resumes exploring if the island was full), float "+N"
        /// over the explorer, next errand.
        /// Trash that vanished meanwhile (Settings refill / style switch / Reset) is skipped.
        /// </summary>
        private void UpdateErrands()
        {
            queue.RemoveAll(it => it.image == null);
            if (errand != null && errand.image == null) errand = null;
            if (errand == null && queue.Count > 0)
            {
                errand = queue[0];
                queue.RemoveAt(0);
                var target = errand;
                map.SendExplorer(target.bottom + new Vector2(-4f, 0f), () => ArriveAt(target)); // stand just left of it
                moving = false; // a trash errand replaces a walk in progress
            }
            // Trigger: a move order waits and no trash errand runs or waits -> walk to the spot (then stay there).
            if (errand == null && queue.Count == 0 && pendingMove.HasValue)
            {
                var spot = pendingMove.Value;
                pendingMove = null;
                moving = true;
                bool search = pendingSearch;
                pendingSearch = false;
                // Manual search tap: on arrival the Player searches there for manualSearchSeconds (map shows the "?").
                map.SendExplorer(spot, () => { moving = false; if (search) map.StartSearchAction((float)session.Config.manualSearchSeconds); });
            }
            session.Core.SearchPaused = errand != null || queue.Count > 0;
        }

        private void ArriveAt(TrashView.Item it)
        {
            if (errand == it) errand = null;
            // TrashSystem.Clear pays trashCoinsPerUnit per piece and resumes exploring if the island was full.
            double coins = trash.ClearByPlayer(it, out int units);
            if (units <= 0) return;
            var text = UiFactory.CreateText(mapRt, "Coin float", 26, Palette.Accent, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(120, 32));
            text.text = $"+{coins:0}";
            floats.Add(new CoinFloat { text = text, start = Time.unscaledTime, texel = map.ExplorerTexel + new Vector2(0, 12f) });
            Debug.Log($"{LogTag} explorer cleared x{units}: +{coins:0} coins, queue {queue.Count}");
        }

        /// <summary>"+N" rises coinFloatRiseTexels over coinFloatSeconds above the explorer's head, then disappears.</summary>
        private void UpdateFloats(float now)
        {
            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var f = floats[i];
                float k = (now - f.start) / coinFloatSeconds;
                if (k >= 1f) { Destroy(f.text.gameObject); floats.RemoveAt(i); continue; }
                f.text.rectTransform.anchoredPosition = new Vector2(f.texel.x, f.texel.y + Mathf.Round(k * coinFloatRiseTexels)) * TreasureMapView.TexelPx;
            }
        }

        private void RefreshHint()
        {
            string hint = "";
            Color color = Palette.Main;
            if (resultText != null) { hint = resultText; color = resultColor; }
            else if (aimMode && hover.kind == Kind.Chest) hint = "Chest  -  tap to open";
            else if (aimMode && hover.kind == Kind.Trash) hint = hover.trash.trash > 1 ? "Trash pile  -  tap to clear" : "Trash  -  tap to clear";
            else if (aimMode && hover.kind == Kind.Explore) hint = "Explore here  -  tap";
            else if (aimMode && hover.kind == Kind.Buildings) hint = "Buildings  -  tap to open";
            else if (aimMode && hover.kind == Kind.Auto)
            {
                var core = session.Core;
                hint = core.AutoExploreOwned ? (core.AutoExplore ? "Auto explore ON  -  tap: off" : "Auto explore OFF  -  tap: on")
                    : core.CanBuyAutoExplore ? "Auto explore  -  tap to buy"
                    : $"Auto explore  -  need {UpgradeSidebar.PriceText(core.AutoExploreCost)} coins";
            }
            else if (aimMode && hover.kind == Kind.Upgrade)
            {
                var core = session.Core;
                string name = UpgradeSidebar.DisplayName(hover.upgrade);
                hint = core.CanBuyUpgrade(hover.upgrade) ? $"{name}  -  tap to buy"
                    : $"{name}  -  need {UpgradeSidebar.PriceText(core.NextUpgradeCost(hover.upgrade))} coins";
            }
            hintText.text = hint;
            hintText.color = color;
        }

        private SlamSessionController slam; // optional, tracking-lost source

        private void HandleTrackingChanged(bool tracking)
        {
            trackingLost = !tracking;
            // Trigger guard: stopping Play in map view - SlamSessionController.OnDisable reports "tracking lost" after
            // the map images are already destroyed (Unity null), so there is nothing to hide.
            if (frame == null || reticle == null) return;
            if (trackingLost) ExitAim("tracking lost");
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            touchValid = false;
            ExitAim("pause");
            swallowUntil = -1f;
            PopHandler();
        }

        private void OnDisable()
        {
            if (map != null) map.FollowLocked = false;
            if (session != null) session.Core.SearchPaused = false;
            PopHandler();
        }
    }
}

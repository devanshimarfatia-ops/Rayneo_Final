using System;
using System.Globalization;
using RayneoIdle.Game;
using RayneoIdle.Idle;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.UI
{
    /// <summary>
    /// P3-W2: the treasure map's right sidebar (GDD 6.2, Figure 11). Square boxes, top to bottom: coin rate,
    /// exploration, luck, and (review decision 2026-12-06) Pet once any pet is owned. Each box shows its icon (coin
    /// rate, luck and pet with an up arrow, exploration a running figure),
    /// the current level and the price of the next level. No level cap. A second column to the right holds the Auto
    /// exploration column (top) and the Buildings box (bottom, see <see cref="BuildingsSlotTexels"/>); not drawn here.
    ///
    /// Input: MapAimController treats the boxes as aim targets (head aim + temple tap buys one level via
    /// <see cref="TryBuy"/>). This component only draws and buys; it never takes input itself.
    ///
    /// Triggers:
    /// - A box is drawn "affordable" (cyan frame, green price) while coins >= the next level's price, else dimmed
    ///   (gray-cyan frame and price). Checked every frame, redrawn only when level / affordability changes.
    /// - A bought box flashes a double green frame for <see cref="flashSeconds"/>.
    /// - Hidden with <see cref="SetVisible"/>(false): no boxes and no aim targets (onboarding hook, P3-W4:
    ///   "the sidebar appears with the first upgrade"). Visible by default.
    ///
    /// Layout: a column right of the map paper, outside the map image (the island fills the paper), in map texels
    /// (1 texel = TreasureMapView.TexelPx canvas px, origin = bottom-left of the map image, same as the aim pointer).
    /// Added at runtime by TreasureMapView (no scene change). Log tag [Sidebar].
    /// </summary>
    [DefaultExecutionOrder(60)] // after TreasureMapView built the map, before MapAimController reads the targets
    public class UpgradeSidebar : MonoBehaviour
    {
        private const string LogTag = "[Sidebar]";

        // ---- Layout in map texels (map image = 140 x 100 texels) ----
        /// <summary>Side of one square box, texels (22 = 88 canvas px).</summary>
        public const int BoxTexels = 22;
        /// <summary>Left edge of the column: 2 texels right of the map image (rod knobs end at texel 140).</summary>
        public const int ColumnX = 142;
        /// <summary>Top edge of the first box (map image top = texel 100).</summary>
        public const int ColumnTop = 99;
        /// <summary>Vertical gap between boxes, texels.</summary>
        public const int GapTexels = 3;
        /// <summary>Extra texels around a box that still count as aiming at it.</summary>
        public const float AimMarginTexels = 1f;
        /// <summary>Price / level text size in canvas px (24 at map size S = ~17 px on the glasses, spec min 16).</summary>
        private const int FontPx = 24;

        [Tooltip("Seconds a bought box flashes green.")]
        [SerializeField] private float flashSeconds = 0.6f;

        public static readonly UpgradeKind[] Order = { UpgradeKind.CoinRate, UpgradeKind.Exploration, UpgradeKind.Luck, UpgradeKind.Pet };

        // Icons, top row first (S = cyan, I = gray-cyan, A = green). Placeholder art until the final sidebar art.
        private static readonly string[] CoinRateIcon =
        {
            ".SSS....A..",
            "S...S..AAA.",
            "S.S.S.A.A.A",
            "S.S.S...A..",
            "S.S.S...A..",
            "S...S...A..",
            ".SSS....A..",
        };
        private static readonly string[] ExplorationIcon =
        {
            ".....SS..",
            ".....SS..",
            "II.SSSS.S",
            "....SS...",
            "...S..S..",
            "II.S...S.",
            "..S......",
        };
        private static readonly string[] LuckIcon =
        {
            ".S.S....A..",
            "SSSSS..AAA.",
            ".SSS..A.A.A",
            "SSSSS...A..",
            ".S.S....A..",
            "..S.....A..",
            "...S....A..",
        };

        // Paw + up arrow (Pet upgrade: more pieces per interval).
        private static readonly string[] PetIcon =
        {
            ".S.S....A..",
            "S...S..AAA.",
            ".S.S..A.A.A",
            "..S.....A..",
            ".SSS....A..",
            "SSSSS...A..",
            ".SSS....A..",
        };

        private class BoxView
        {
            public UpgradeKind kind;
            public RectTransform rt;
            public RawImage frame;
            public Text level, price;
            public int shownLevel = -1;
            public int shownState = -1; // 0 dim, 1 affordable, 2 flash
            public float flashUntil = -1f;
        }

        private GameSession session;
        private TreasureMapView map;
        private RectTransform root;
        private readonly BoxView[] boxes = new BoxView[4];
        private static Texture2D frameDim, frameOn, frameFlash;

        /// <summary>True once the boxes exist (MapAimController waits for it).</summary>
        public bool Built => root != null;

        /// <summary>False = sidebar hidden and not aimable (onboarding hook).</summary>
        public bool Visible { get; private set; } = true;

        /// <summary>Box of an upgrade in map texels (bottom-left origin, like the aim pointer).</summary>
        public static Rect BoxRectTexels(UpgradeKind kind)
        {
            int i = Array.IndexOf(Order, kind);
            float top = ColumnTop - i * (BoxTexels + GapTexels);
            return new Rect(ColumnX, top - BoxTexels, BoxTexels, BoxTexels);
        }

        /// <summary>
        /// Left edge of the second column (review decision 2026-12-06): the Auto exploration column on top and the
        /// Buildings box at the bottom, 2 texels right of the upgrade column. The upgrade column keeps its four squares
        /// for the upgrades (the fourth = the Pet upgrade once a pet is owned).
        /// </summary>
        public const int SecondColumnX = ColumnX + BoxTexels + 2;

        /// <summary>Auto exploration column (AutoExploreButton): second column, as tall as the first two squares.</summary>
        public static Rect AutoColumnTexels => new Rect(SecondColumnX, ColumnTop - 2 * BoxTexels - GapTexels, BoxTexels, 2 * BoxTexels + GapTexels);

        /// <summary>Buildings box (P3-W6): bottom square of the second column. Not drawn here.</summary>
        public static Rect BuildingsSlotTexels
        {
            get
            {
                float top = ColumnTop - 3 * (BoxTexels + GapTexels);
                return new Rect(SecondColumnX, top - BoxTexels, BoxTexels, BoxTexels);
            }
        }

        /// <summary>Center of both columns (upgrades, Auto, Buildings) in map texels, for the "map in view" angle.</summary>
        public static Vector2 ColumnCenterTexels
        {
            get
            {
                var a = BoxRectTexels(UpgradeKind.CoinRate);
                var b = BuildingsSlotTexels;
                return new Vector2((a.xMin + b.xMax) / 2f, (a.yMax + b.yMin) / 2f);
            }
        }

        /// <summary>Upgrade whose box (plus margin) contains the texel, or null. Null while hidden.</summary>
        public UpgradeKind? Pick(Vector2 texel)
        {
            if (!Built || !Visible) return null;
            foreach (var k in Order)
            {
                if (!IsShown(k)) continue; // Pet box: only once a pet is owned
                var r = BoxRectTexels(k);
                var aim = new Rect(r.x - AimMarginTexels, r.y - AimMarginTexels, r.width + 2 * AimMarginTexels, r.height + 2 * AimMarginTexels);
                if (aim.Contains(texel)) return k;
            }
            return null;
        }

        /// <summary>
        /// True if an upgrade's box is on the sidebar now: coin rate / exploration / luck always (while the sidebar is
        /// visible), Pet only once the player owns any pet (review decision 2026-12-06: 3 boxes -> 4).
        /// </summary>
        public bool IsShown(UpgradeKind kind)
        {
            if (kind != UpgradeKind.Pet) return true;
            var s = session ?? GameSession.Instance;
            return s != null && s.Pets != null && s.Pets.AnyOwned;
        }

        /// <summary>Onboarding hook (P3-W4): show / hide the whole sidebar. Not saved.</summary>
        public void SetVisible(bool visible)
        {
            Visible = visible;
            if (root != null && root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            Debug.Log($"{LogTag} {(visible ? "shown" : "hidden")}");
        }

        /// <summary>
        /// Trigger: temple tap while the aim pointer is on a box. Buys one level if there are enough coins.
        /// <paramref name="result"/> = short hint for the map ("Coin rate Lv 2" / "Need 730 coins").
        /// </summary>
        public bool TryBuy(UpgradeKind kind, out string result)
        {
            var core = session != null ? session.Core : GameSession.Instance?.Core;
            if (core == null || !IsShown(kind)) { result = ""; return false; }
            double cost = core.NextUpgradeCost(kind);
            if (!core.TryBuyUpgrade(kind))
            {
                result = $"Need {PriceText(cost)} coins";
                Debug.Log($"{LogTag} buy {kind} refused: {core.State.coins:F0} < {cost:F0}");
                return false;
            }
            int level = core.UpgradeLevel(kind);
            result = $"{DisplayName(kind)} Lv {level}";
            var box = Array.Find(boxes, b => b != null && b.kind == kind);
            if (box != null) box.flashUntil = Time.unscaledTime + flashSeconds;
            Debug.Log($"{LogTag} bought {kind} Lv {level} for {cost:F0} (coins left {core.State.coins:F0})");
            return true;
        }

        // ---------------------------------------------------------------- text helpers (also used by HUD / tests)

        public static string DisplayName(UpgradeKind kind) =>
            kind == UpgradeKind.Exploration ? "Exploration" : kind == UpgradeKind.Luck ? "Luck" : kind == UpgradeKind.Pet ? "Pet" : "Coin rate";

        /// <summary>HUD toast after a level is bought.</summary>
        public static string BoughtToast(IdleCore core, UpgradeKind kind, int level)
        {
            switch (kind)
            {
                case UpgradeKind.Exploration: return $"Exploration Lv {level}: chest every {core.ChestDiscoveryHours:0.0} h";
                case UpgradeKind.Luck: return $"Luck Lv {level}: more cards in chests";
                case UpgradeKind.Pet: return $"Pet Lv {level}: {core.Config.PetPiecesAt(level)} trash / {ProfilePanel.MinutesText(core.Config.petClearMinutes)}";
                default: return $"Coin rate Lv {level}: +{level * core.Config.coinRateSearchBonusPerLevel * 100:0}% per search";
            }
        }

        /// <summary>
        /// Price that fits a box (max 6 characters at 24 px): below 100,000 as is (730, 29,790), then 110k, 1.2M, 12M, 1.2B.
        /// </summary>
        public static string PriceText(double coins)
        {
            var inv = CultureInfo.InvariantCulture;
            if (coins < 100000) return coins.ToString("N0", inv);
            if (coins < 1e6) return (coins / 1e3).ToString("0", inv) + "k";
            if (coins < 1e7) return (Math.Floor(coins / 1e5) / 10).ToString("0.#", inv) + "M";
            if (coins < 1e9) return (coins / 1e6).ToString("0", inv) + "M";
            if (coins < 1e10) return (Math.Floor(coins / 1e8) / 10).ToString("0.#", inv) + "B";
            return (coins / 1e9).ToString("0", inv) + "B";
        }

        /// <summary>Shown texts of a box (tests / snapshots): "Lv 2|1,050".</summary>
        public string BoxTextForTest(UpgradeKind kind)
        {
            var b = Array.Find(boxes, x => x != null && x.kind == kind);
            return b == null || !b.rt.gameObject.activeSelf ? "" : $"{b.level.text}|{b.price.text}";
        }

        // ---------------------------------------------------------------- build

        private void Start()
        {
            session = GameSession.Instance;
            map = GetComponent<TreasureMapView>();
            if (session == null || map == null || map.MapRect == null)
            {
                Debug.LogError($"{LogTag} needs GameSession and a built TreasureMapView");
                enabled = false;
                return;
            }
            Build(map.MapRect);
            SetVisible(Visible);
            Debug.Log($"{LogTag} ready: {Order.Length} boxes at x {ColumnX}, Buildings slot {BuildingsSlotTexels}");
        }

        private void Build(RectTransform mapRt)
        {
            float px = TreasureMapView.TexelPx;
            root = UiFactory.CreateRect(mapRt, "Upgrade sidebar", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            if (frameDim == null)
            {
                frameDim = BoxFrame(Palette.Secondary, 1);
                frameOn = BoxFrame(Palette.Main, 1);
                frameFlash = BoxFrame(Palette.Accent, 2);
            }
            for (int i = 0; i < Order.Length; i++)
            {
                var kind = Order[i];
                var r = BoxRectTexels(kind);
                var b = new BoxView { kind = kind };
                b.rt = UiFactory.CreateRect(root, $"{kind} box", Vector2.zero, Vector2.zero, r.position * px, r.size * px);
                b.frame = UiFactory.CreatePixelImage(b.rt, "Frame", frameDim, px, Vector2.zero, Vector2.zero, Vector2.zero);
                var icon = kind == UpgradeKind.Exploration ? ExplorationIcon : kind == UpgradeKind.Luck ? LuckIcon
                    : kind == UpgradeKind.Pet ? PetIcon : CoinRateIcon;
                UiFactory.CreatePixelImage(b.rt, "Icon", PixelCanvas.FromSpriteCached(icon), px,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -2 * px));
                float w = r.width * px - 2 * px;
                b.level = UiFactory.CreateText(b.rt, "Level", FontPx, Palette.Main, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -9 * px), new Vector2(w, 6 * px));
                b.price = UiFactory.CreateText(b.rt, "Price", FontPx, Palette.Accent, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -15 * px), new Vector2(w, 6 * px));
                boxes[i] = b;
            }
            Refresh(force: true);
        }

        private static Texture2D BoxFrame(Color32 color, int thickness)
        {
            var pc = new PixelCanvas(BoxTexels, BoxTexels);
            pc.Clear();
            for (int t = 0; t < thickness; t++) pc.RectOutline(t, t, BoxTexels - 2 * t, BoxTexels - 2 * t, color);
            return pc.ToTexture();
        }

        // ---------------------------------------------------------------- runtime

        private void Update()
        {
            if (Built && Visible) Refresh(force: false);
        }

        private void Refresh(bool force)
        {
            var core = session.Core;
            float now = Time.unscaledTime;
            foreach (var b in boxes)
            {
                // Trigger: the Pet box appears once any pet is owned (Profile > Pets) and stays (pets are never sold).
                bool shown = IsShown(b.kind);
                if (b.rt.gameObject.activeSelf != shown) { b.rt.gameObject.SetActive(shown); b.shownLevel = -1; }
                if (!shown) continue;
                int level = core.UpgradeLevel(b.kind);
                int state = now < b.flashUntil ? 2 : core.CanBuyUpgrade(b.kind) ? 1 : 0;
                if (!force && level == b.shownLevel && state == b.shownState) continue;
                b.shownLevel = level;
                b.shownState = state;
                b.level.text = $"Lv {level}";
                b.price.text = PriceText(core.NextUpgradeCost(b.kind));
                b.frame.texture = state == 2 ? frameFlash : state == 1 ? frameOn : frameDim;
                b.price.color = state == 0 ? (Color)Palette.Secondary : Palette.Accent;
            }
        }
    }
}

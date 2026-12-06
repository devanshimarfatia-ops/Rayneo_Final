using RayneoIdle.Game;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.UI
{
    /// <summary>
    /// P3-W5: the one-time "Auto" exploration box on the treasure map (GDD 5.1: auto exploration 1,000 coins, one time).
    /// A small box in the map's top-left sea corner: running figure + "Auto" + price. Aim at it and tap = buy; after
    /// that the Player explores without taps and the box is gone for good.
    ///
    /// Input: MapAimController treats the box as an aim target and calls <see cref="TryBuy"/>; this component only
    /// draws and buys.
    ///
    /// Triggers:
    /// - Shown (and aimable) while exploring is open (onboarding done), auto exploration is not owned yet and the
    ///   hook <see cref="SetVisible"/> is on (default on; P3-W4 can hide it during the onboarding).
    /// - Drawn "affordable" (cyan frame, green price) while coins >= autoExploreCost, else dimmed (gray-cyan).
    ///
    /// Placement decision (open question for Yaxin): the GDD lists only three sidebar upgrades and keeps the fourth
    /// sidebar slot for the Buildings box (P3-W6), so the one-time purchase sits on the map paper instead, in the
    /// empty sea corner opposite the compass. Layout in map texels (origin bottom-left of the map image, like the aim
    /// pointer). Added at runtime by TreasureMapView. Log tag [AutoExplore].
    /// </summary>
    [DefaultExecutionOrder(60)] // after TreasureMapView built the map, before MapAimController reads the targets
    public class AutoExploreButton : MonoBehaviour
    {
        private const string LogTag = "[AutoExplore]";

        /// <summary>
        /// Box in map texels: top-left sea corner, inside the paper edge (x 9), 2 texels under the top rod (y 94) and
        /// clear of the coast (its right-bottom corner stays in the sea).
        /// </summary>
        public static readonly Rect BoxTexels = new Rect(10, 78, 24, 14);
        /// <summary>Extra texels around the box that still count as aiming at it.</summary>
        public const float AimMarginTexels = 1f;
        private const int FontPx = 24;

        // Running figure (the sidebar's exploration motif without its speed lines, so "Auto" fits beside it). S = cyan.
        private static readonly string[] Icon =
        {
            "...SS..",
            "...SS..",
            ".SSSS.S",
            "..SS...",
            ".S..S..",
            ".S...S.",
            "S......",
        };

        private GameSession session;
        private RectTransform root;
        private RawImage frame;
        private Text label, price;
        private Texture2D frameDim, frameOn;
        private int shownState = -1; // 0 dim, 1 affordable

        public bool Built => root != null;
        /// <summary>Onboarding hook (P3-W4): false = never shown or aimable. Not saved.</summary>
        public bool Visible { get; private set; } = true;

        /// <summary>True while the box is on the map (hook on, exploring open, auto exploration not owned).</summary>
        public bool Offered
        {
            get
            {
                var core = session != null ? session.Core : GameSession.Instance?.Core;
                return Built && Visible && core != null && core.State.chestSearchActive && !core.AutoExplore;
            }
        }

        /// <summary>True if the texel (map texels) is on the box (plus margin) while it is offered.</summary>
        public bool Pick(Vector2 texel)
        {
            if (!Offered) return false;
            var r = BoxTexels;
            return new Rect(r.x - AimMarginTexels, r.y - AimMarginTexels, r.width + 2 * AimMarginTexels, r.height + 2 * AimMarginTexels).Contains(texel);
        }

        public void SetVisible(bool visible)
        {
            Visible = visible;
            Debug.Log($"{LogTag} hook {(visible ? "on" : "off")}");
        }

        /// <summary>
        /// Trigger: temple tap while the aim pointer is on the box. Buys auto exploration (one time) if coins >= price.
        /// <paramref name="result"/> = short hint / toast ("Auto exploring on" / "Need 1,000 coins").
        /// </summary>
        public bool TryBuy(out string result)
        {
            var core = session != null ? session.Core : GameSession.Instance?.Core;
            if (core == null || core.AutoExplore) { result = ""; return false; }
            if (!core.TryBuyAutoExplore())
            {
                result = $"Need {UpgradeSidebar.PriceText(core.AutoExploreCost)} coins";
                Debug.Log($"{LogTag} refused: {core.State.coins:F0} < {core.AutoExploreCost:F0}");
                return false;
            }
            result = "Auto exploring on";
            Debug.Log($"{LogTag} bought for {core.AutoExploreCost:F0} (coins left {core.State.coins:F0})");
            return true;
        }

        /// <summary>Shown texts (tests / snapshots): "Auto|1,000", empty while not shown.</summary>
        public string TextForTest => root != null && root.gameObject.activeSelf ? $"{label.text}|{price.text}" : "";

        private void Start()
        {
            session = GameSession.Instance;
            var map = GetComponent<TreasureMapView>();
            if (session == null || map == null || map.MapRect == null)
            {
                Debug.LogError($"{LogTag} needs GameSession and a built TreasureMapView");
                enabled = false;
                return;
            }
            Build(map.MapRect);
            Debug.Log($"{LogTag} ready at {BoxTexels}, price {session.Core.AutoExploreCost:F0}");
        }

        private void Build(RectTransform mapRt)
        {
            float px = TreasureMapView.TexelPx;
            var r = BoxTexels;
            root = UiFactory.CreateRect(mapRt, "Auto explore box", Vector2.zero, Vector2.zero, r.position * px, r.size * px);
            frameDim = Frame(Palette.Secondary);
            frameOn = Frame(Palette.Main);
            frame = UiFactory.CreatePixelImage(root, "Frame", frameDim, px, Vector2.zero, Vector2.zero, Vector2.zero);
            UiFactory.CreatePixelImage(root, "Icon", PixelCanvas.FromSpriteCached(Icon), px,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(2 * px, -2 * px));
            label = UiFactory.CreateText(root, "Label", FontPx, Palette.Main, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(9 * px, -1 * px), new Vector2(14 * px, 7 * px));
            label.text = "Auto";
            price = UiFactory.CreateText(root, "Price", FontPx, Palette.Accent, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 1 * px), new Vector2(r.width * px - 2 * px, 6 * px));
            Refresh(force: true);
        }

        private Texture2D Frame(Color32 color)
        {
            int w = (int)BoxTexels.width, h = (int)BoxTexels.height;
            var pc = new PixelCanvas(w, h);
            pc.Clear();
            pc.RectOutline(0, 0, w, h, color);
            return pc.ToTexture();
        }

        private void Update()
        {
            if (Built) Refresh(force: false);
        }

        private void Refresh(bool force)
        {
            bool offered = Offered;
            if (root.gameObject.activeSelf != offered) root.gameObject.SetActive(offered);
            if (!offered) return;
            var core = session.Core;
            int state = core.CanBuyAutoExplore ? 1 : 0;
            if (!force && state == shownState) return;
            shownState = state;
            price.text = UpgradeSidebar.PriceText(core.AutoExploreCost);
            frame.texture = state == 1 ? frameOn : frameDim;
            price.color = state == 0 ? (Color)Palette.Secondary : Palette.Accent;
        }
    }
}

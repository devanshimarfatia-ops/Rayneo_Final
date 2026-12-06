using RayneoIdle.Game;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.UI
{
    /// <summary>
    /// P3-W6: the Buildings box on the map's right side (GDD 6.3, Figure 11). Since the 2026-12-06 review it sits at the
    /// bottom of the second column, under the Auto column (<see cref="UpgradeSidebar.BuildingsSlotTexels"/>), so the
    /// upgrade column keeps its fourth square for the Pet upgrade. House icon, "Build" and the price of
    /// the next thing in the current age's list (first unbuilt building, else the landmark). Aim + tap opens the
    /// Buildings list (BuildingsPanel), where the player buys.
    ///
    /// Input: MapAimController treats the box as an aim target and asks PanelHost to open the list; this component only
    /// draws.
    ///
    /// Triggers:
    /// - Drawn "affordable" (cyan frame, green price) while anything in the list can be bought, else dimmed.
    /// - Nothing left (last age, all three built): price line reads "Done".
    /// - Hidden with <see cref="SetVisible"/>(false): not drawn, not aimable (onboarding hook, P3-W4: "the Buildings box
    ///   appears"). Visible by default. Not saved.
    /// Added at runtime by TreasureMapView. Log tag [BuildingsBox].
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class BuildingsBox : MonoBehaviour
    {
        private const string LogTag = "[BuildingsBox]";
        private const int FontPx = 24;

        // House (S = cyan, A = green door). 11 x 7 like the other sidebar icons.
        private static readonly string[] Icon =
        {
            ".....S.....",
            "...SS.SS...",
            ".SS.....SS.",
            "SSSSSSSSSSS",
            ".S...A...S.",
            ".S..AAA..S.",
            ".SSSSSSSSS.",
        };

        private GameSession session;
        private RectTransform root;
        private RawImage frame;
        private Text label, price;
        private Texture2D frameDim, frameOn;
        private int shownState = -1;
        private double shownPrice = -1;

        public bool Built => root != null;
        public bool Visible { get; private set; } = true;

        /// <summary>Box in map texels (bottom square of the second column).</summary>
        public static Rect BoxTexels => UpgradeSidebar.BuildingsSlotTexels;

        /// <summary>True if the texel (map texels) is on the box (plus margin) while it is shown.</summary>
        public bool Pick(Vector2 texel)
        {
            if (!Built || !Visible) return false;
            var r = BoxTexels;
            float m = UpgradeSidebar.AimMarginTexels;
            return new Rect(r.x - m, r.y - m, r.width + 2 * m, r.height + 2 * m).Contains(texel);
        }

        /// <summary>Onboarding hook (P3-W4): show / hide the Buildings box. Not saved.</summary>
        public void SetVisible(bool visible)
        {
            Visible = visible;
            if (root != null && root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            Debug.Log($"{LogTag} {(visible ? "shown" : "hidden")}");
        }

        /// <summary>Shown texts (tests / snapshots): "Build|500", empty while hidden.</summary>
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
            float px = TreasureMapView.TexelPx;
            var r = BoxTexels;
            root = UiFactory.CreateRect(map.MapRect, "Buildings box", Vector2.zero, Vector2.zero, r.position * px, r.size * px);
            frameDim = Frame(Palette.Secondary);
            frameOn = Frame(Palette.Main);
            frame = UiFactory.CreatePixelImage(root, "Frame", frameDim, px, Vector2.zero, Vector2.zero, Vector2.zero);
            UiFactory.CreatePixelImage(root, "Icon", PixelCanvas.FromSpriteCached(Icon), px,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -2 * px));
            float w = r.width * px - 2 * px;
            label = UiFactory.CreateText(root, "Label", FontPx, Palette.Main, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -9 * px), new Vector2(w, 6 * px));
            label.text = "Build";
            price = UiFactory.CreateText(root, "Price", FontPx, Palette.Accent, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -15 * px), new Vector2(w, 6 * px));
            SetVisible(Visible);
            Refresh(force: true);
            Debug.Log($"{LogTag} ready at {r}");
        }

        private static Texture2D Frame(Color32 color)
        {
            int s = UpgradeSidebar.BoxTexels;
            var pc = new PixelCanvas(s, s);
            pc.Clear();
            pc.RectOutline(0, 0, s, s, color);
            return pc.ToTexture();
        }

        private void Update()
        {
            if (Built && Visible) Refresh(force: false);
        }

        private void Refresh(bool force)
        {
            var b = session.Buildings;
            int state = b.AnythingAffordable ? 1 : 0;
            double next = b.NextPrice;
            if (!force && state == shownState && next == shownPrice) return;
            shownState = state;
            shownPrice = next;
            price.text = double.IsInfinity(next) ? "Done" : UpgradeSidebar.PriceText(next);
            frame.texture = state == 1 ? frameOn : frameDim;
            price.color = state == 0 ? (Color)Palette.Secondary : Palette.Accent;
        }
    }
}

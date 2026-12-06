using RayneoIdle.Game;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.UI
{
    /// <summary>
    /// The Auto exploration column on the treasure map (GDD 5.1; review decision 2026-12-06 replaced the P3-W5 one-time
    /// "Auto 1,000" box in the top-left sea corner). A permanent tall box right of the upgrade sidebar
    /// (<see cref="UpgradeSidebar.AutoColumnTexels"/>): running figure, "Auto", then
    /// - locked (not bought): a lock and the price (1,000). Aim + tap = buy once; buying switches it ON.
    /// - bought: a switch drawing and "ON" / "OFF". Aim + tap = switch. ON = the Player explores without taps,
    ///   OFF = manual trips again (tap a "?"). The choice is saved (IdleState.autoExploreOff).
    ///
    /// Input: MapAimController treats the column as an aim target and calls <see cref="TryTap"/>; this component only
    /// draws, buys and switches.
    ///
    /// Triggers:
    /// - Shown (and aimable) while exploring is open (onboarding done) and the hook <see cref="SetVisible"/> is on
    ///   (default on; the P3-W4 onboarding hides it and reveals it at the very end).
    /// - Locked: drawn "affordable" (cyan frame, green price) while coins >= autoExploreCost, else dimmed.
    ///   Bought: cyan frame; ON = green switch knob right + green "ON", OFF = gray-cyan knob left + gray-cyan "OFF".
    ///
    /// Layout in map texels (origin bottom-left of the map image, like the aim pointer). Added at runtime by
    /// TreasureMapView. Log tag [AutoExplore].
    /// </summary>
    [DefaultExecutionOrder(60)] // after TreasureMapView built the map, before MapAimController reads the targets
    public class AutoExploreButton : MonoBehaviour
    {
        private const string LogTag = "[AutoExplore]";

        /// <summary>The column in map texels (right of the upgrade sidebar, top two slots).</summary>
        public static Rect BoxTexels => UpgradeSidebar.AutoColumnTexels;
        /// <summary>Extra texels around the column that still count as aiming at it.</summary>
        public const float AimMarginTexels = 1f;
        private const int FontPx = 24;

        // Running figure (the sidebar's exploration motif). S = cyan.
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

        // Padlock shown while locked (not bought). I = gray-cyan.
        private static readonly string[] LockIcon =
        {
            "..III..",
            ".I...I.",
            ".I...I.",
            "IIIIIII",
            "III.III",
            "III.III",
            "IIIIIII",
        };

        // Switch 15 x 7: track outline + knob. ON = knob right (green), OFF = knob left (gray-cyan).
        private static readonly string[] SwitchOn =
        {
            ".SSSSSSSSSSSSS.",
            "S.........AAAAS",
            "S.........AAAAS",
            "S.........AAAAS",
            "S.........AAAAS",
            "S.........AAAAS",
            ".SSSSSSSSSSSSS.",
        };
        private static readonly string[] SwitchOff =
        {
            ".IIIIIIIIIIIII.",
            "IIIII.........I",
            "IIIII.........I",
            "IIIII.........I",
            "IIIII.........I",
            "IIIII.........I",
            ".IIIIIIIIIIIII.",
        };

        private GameSession session;
        private RectTransform root;
        private RawImage frame, stateIcon;
        private Text label, stateText;
        private Texture2D frameDim, frameOn;
        private int shownState = -1; // 0 locked dim, 1 locked affordable, 2 ON, 3 OFF

        public bool Built => root != null;
        /// <summary>Onboarding hook (P3-W4): false = never shown or aimable. Not saved.</summary>
        public bool Visible { get; private set; } = true;

        /// <summary>True while the column is on the map (hook on, exploring open). Permanent after the purchase.</summary>
        public bool Offered
        {
            get
            {
                var core = session != null ? session.Core : GameSession.Instance?.Core;
                return Built && Visible && core != null && core.State.chestSearchActive;
            }
        }

        /// <summary>True if the texel (map texels) is on the column (plus margin) while it is offered.</summary>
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
        /// Trigger: temple tap while the aim pointer is on the column.
        /// Not bought: buys auto exploration (one time, coins >= autoExploreCost) and switches it ON.
        /// Bought: switches ON / OFF (free). <paramref name="result"/> = short hint / toast. True if something changed.
        /// </summary>
        public bool TryTap(out string result)
        {
            var core = session != null ? session.Core : GameSession.Instance?.Core;
            if (core == null) { result = ""; return false; }
            if (!core.AutoExploreOwned)
            {
                if (!core.TryBuyAutoExplore())
                {
                    result = $"Need {UpgradeSidebar.PriceText(core.AutoExploreCost)} coins";
                    Debug.Log($"{LogTag} refused: {core.State.coins:F0} < {core.AutoExploreCost:F0}");
                    return false;
                }
                result = "Auto exploring on";
                Debug.Log($"{LogTag} bought for {core.AutoExploreCost:F0} (coins left {core.State.coins:F0}), ON");
                Refresh(force: true);
                return true;
            }
            bool on = !core.AutoExplore;
            core.SetAutoExplore(on);
            result = on ? "Auto exploring on" : "Auto off: tap a ? to explore";
            Debug.Log($"{LogTag} switched {(on ? "ON" : "OFF")}");
            Refresh(force: true);
            return true;
        }

        /// <summary>Shown texts (tests / snapshots): "Auto|1,000" (locked), "Auto|ON", "Auto|OFF"; empty while not shown.</summary>
        public string TextForTest => root != null && root.gameObject.activeSelf ? $"{label.text}|{stateText.text}" : "";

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
            Debug.Log($"{LogTag} ready: column at {BoxTexels}, price {session.Core.AutoExploreCost:F0}");
        }

        private void Build(RectTransform mapRt)
        {
            float px = TreasureMapView.TexelPx;
            var r = BoxTexels;
            float w = r.width * px - 2 * px;
            root = UiFactory.CreateRect(mapRt, "Auto explore column", Vector2.zero, Vector2.zero, r.position * px, r.size * px);
            frameDim = Frame(Palette.Secondary);
            frameOn = Frame(Palette.Main);
            frame = UiFactory.CreatePixelImage(root, "Frame", frameDim, px, Vector2.zero, Vector2.zero, Vector2.zero);
            // Top to bottom: icon (texels 2..9), "Auto" (10..16), lock / switch (21..28), price / ON / OFF (31..37).
            UiFactory.CreatePixelImage(root, "Icon", PixelCanvas.FromSpriteCached(Icon), px,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -3 * px));
            label = UiFactory.CreateText(root, "Label", FontPx, Palette.Main, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -11 * px), new Vector2(w, 6 * px));
            label.text = "Auto";
            stateIcon = UiFactory.CreatePixelImage(root, "State icon", PixelCanvas.FromSpriteCached(LockIcon), px,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -21 * px));
            stateText = UiFactory.CreateText(root, "State", FontPx, Palette.Accent, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -31 * px), new Vector2(w, 6 * px));
            Refresh(force: true);
        }

        private static Texture2D Frame(Color32 color)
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
            if (root == null) return;
            bool offered = Offered;
            if (root.gameObject.activeSelf != offered) root.gameObject.SetActive(offered);
            if (!offered) return;
            var core = session.Core;
            int state = !core.AutoExploreOwned ? (core.CanBuyAutoExplore ? 1 : 0) : core.AutoExplore ? 2 : 3;
            if (!force && state == shownState) return;
            shownState = state;
            switch (state)
            {
                case 0:
                case 1:
                    stateText.text = UpgradeSidebar.PriceText(core.AutoExploreCost);
                    stateIcon.texture = PixelCanvas.FromSpriteCached(LockIcon);
                    frame.texture = state == 1 ? frameOn : frameDim;
                    stateText.color = state == 0 ? (Color)Palette.Secondary : Palette.Accent;
                    break;
                case 2:
                    stateText.text = "ON";
                    stateIcon.texture = PixelCanvas.FromSpriteCached(SwitchOn);
                    frame.texture = frameOn;
                    stateText.color = Palette.Accent;
                    break;
                default:
                    stateText.text = "OFF";
                    stateIcon.texture = PixelCanvas.FromSpriteCached(SwitchOff);
                    frame.texture = frameOn;
                    stateText.color = Palette.Secondary;
                    break;
            }
            var tex = stateIcon.texture;
            stateIcon.rectTransform.sizeDelta = new Vector2(tex.width, tex.height) * TreasureMapView.TexelPx;
        }
    }
}

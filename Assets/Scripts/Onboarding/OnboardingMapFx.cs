using System.Collections.Generic;
using RayneoIdle.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.Onboarding
{
    /// <summary>
    /// Line-art effects the onboarding draws on the treasure map (P3-W4, P3.8 notes). Only blinking and short timed
    /// shows (no particles, no fills, RayNeo opening rules):
    /// - Old city: purple outlines of a few old buildings around the Player, shown for <see cref="outlineSeconds"/>,
    ///   blinking twice before they go (P3.8 line 8 "a dashed outline of old buildings, then it fades").
    /// - Skyline: a thin dashed skyline above the island, same timing (line 14 "a dashed skyline flashes").
    /// - Highlights: blinking cyan frames around map texel boxes (the three trash pieces, the "?" area, the coin-rate box,
    ///   the Buildings box). Set / cleared by the controller.
    /// Added at runtime by OnboardingController on the TreasureMapView object; drawn over the other map children.
    /// </summary>
    public class OnboardingMapFx : MonoBehaviour
    {
        [Tooltip("Seconds the old city / skyline outline stays (it blinks twice in the last second).")]
        [SerializeField] private float outlineSeconds = 3f;
        [Tooltip("Seconds a highlight frame blinks on / off.")]
        [SerializeField] private float highlightBlinkSeconds = 0.45f;

        private TreasureMapView map;
        private RawImage oldCity, skyline;
        private float oldCityUntil = -1f, skylineUntil = -1f;
        private readonly List<RawImage> highlights = new List<RawImage>();
        private readonly List<Rect> highlightRects = new List<Rect>();
        private float highlightUntil = float.PositiveInfinity;

        public bool OldCityShown => oldCity != null && oldCity.enabled;

        /// <summary>Tests: every drawn pixel of the old-city outline is RayNeo purple.</summary>
        public bool OldCityIsPurpleForTest
        {
            get
            {
                if (oldCity == null || !(oldCity.texture is Texture2D t)) return false;
                int drawn = 0;
                foreach (var c in t.GetPixels32())
                {
                    if (c.a == 0) continue;
                    drawn++;
                    if (c.r != Palette.Purple.r || c.g != Palette.Purple.g || c.b != Palette.Purple.b) return false;
                }
                return drawn > 0;
            }
        }
        public bool SkylineShown => skyline != null && skyline.enabled;
        public int HighlightCount => highlightRects.Count;

        private bool Ready()
        {
            if (map == null) map = GetComponent<TreasureMapView>();
            if (map == null || map.MapRect == null) return false;
            if (oldCity != null) return true;
            float px = TreasureMapView.TexelPx;
            oldCity = UiFactory.CreatePixelImage(map.MapRect, "Old city outline", DrawOldCity(), px, Vector2.zero, Vector2.zero, new Vector2(44, 26) * px);
            skyline = UiFactory.CreatePixelImage(map.MapRect, "Skyline outline", DrawSkyline(), px, Vector2.zero, Vector2.zero, new Vector2(36, 62) * px);
            oldCity.enabled = skyline.enabled = false;
            return true;
        }

        // Old buildings: boxes of different heights, a broken tower and a dome, 52 x 30 texels.
        // Device test (Yaxin 2026-12-06): the dashed cyan / gray-cyan outline could not be told apart from the map, so the
        // old city is drawn in solid RayNeo purple (Palette.Purple). 1 texel = 4 canvas px, so every line is >= 2 px.
        private static Texture2D DrawOldCity()
        {
            var pc = new PixelCanvas(52, 30);
            pc.Clear();
            pc.RectOutline(0, 0, 8, 16, Palette.Purple);
            pc.RectOutline(9, 0, 10, 26, Palette.Purple);
            pc.RectOutline(20, 0, 7, 12, Palette.Purple);
            pc.RectOutline(28, 0, 9, 21, Palette.Purple);
            pc.RectOutline(38, 0, 6, 9, Palette.Purple);
            pc.RectOutline(45, 0, 7, 17, Palette.Purple);
            for (int x = 11; x <= 17; x += 3) pc.Set(x, 27, Palette.Purple); // antenna dots on the tower
            pc.Set(14, 29, Palette.Purple);
            return pc.ToTexture();
        }

        // Future skyline: a stepped roof line, dashed, 68 x 22 texels.
        private static Texture2D DrawSkyline()
        {
            var pc = new PixelCanvas(68, 22);
            pc.Clear();
            int[] heights = { 4, 9, 6, 14, 10, 18, 12, 7, 15, 9, 5 };
            int x = 0, w = 6;
            int prev = 0;
            for (int i = 0; i < heights.Length; i++, x += w)
            {
                int h = heights[i];
                for (int y = Mathf.Min(prev, h); y <= Mathf.Max(prev, h); y++) if (y % 3 != 2) pc.Set(x, y, Palette.Main);
                for (int k = 0; k < w; k++) if ((x + k) % 3 != 2) pc.Set(x + k, h, Palette.Main);
                prev = h;
            }
            for (int y = 0; y <= prev; y++) if (y % 3 != 2) pc.Set(Mathf.Min(x, 67), y, Palette.Main);
            return pc.ToTexture();
        }

        public void ShowOldCity() { if (Ready()) { oldCityUntil = Time.unscaledTime + outlineSeconds; oldCity.rectTransform.SetAsLastSibling(); } }
        public void ShowSkyline() { if (Ready()) { skylineUntil = Time.unscaledTime + outlineSeconds; skyline.rectTransform.SetAsLastSibling(); } }

        /// <summary>Blinking cyan frames around these map texel boxes (replaces the previous ones). seconds &lt;= 0 = until cleared.</summary>
        public void SetHighlights(IList<Rect> boxes, float seconds = 0f)
        {
            ClearHighlights();
            if (!Ready() || boxes == null) return;
            float px = TreasureMapView.TexelPx;
            foreach (var b in boxes)
            {
                var box = new Rect(Mathf.Round(b.x) - 2, Mathf.Round(b.y) - 2, Mathf.Ceil(b.width) + 4, Mathf.Ceil(b.height) + 4);
                int w = Mathf.Max(3, (int)box.width), h = Mathf.Max(3, (int)box.height);
                var pc = new PixelCanvas(w, h);
                pc.Clear();
                pc.RectOutline(0, 0, w, h, Palette.Main);
                var img = UiFactory.CreatePixelImage(map.MapRect, "Onboarding highlight", pc.ToTexture(), px, Vector2.zero, Vector2.zero, box.position * px);
                highlights.Add(img);
                highlightRects.Add(b);
            }
            highlightUntil = seconds > 0 ? Time.unscaledTime + seconds : float.PositiveInfinity;
        }

        public void ClearHighlights()
        {
            foreach (var h in highlights) if (h != null) { Destroy(h.texture); Destroy(h.gameObject); }
            highlights.Clear();
            highlightRects.Clear();
        }

        /// <summary>Everything off (skip, end, Reset).</summary>
        public void ClearAll()
        {
            ClearHighlights();
            oldCityUntil = skylineUntil = -1f;
            if (oldCity != null) oldCity.enabled = skyline.enabled = false;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (oldCity != null)
            {
                oldCity.enabled = Visible(now, oldCityUntil);
                skyline.enabled = Visible(now, skylineUntil);
            }
            if (highlights.Count > 0 && now >= highlightUntil) ClearHighlights();
            bool on = Mathf.Repeat(now, highlightBlinkSeconds * 2) < highlightBlinkSeconds;
            foreach (var h in highlights) if (h != null) { h.enabled = on; h.rectTransform.SetAsLastSibling(); }
        }

        // Shown until `until`; in the last second it blinks twice (0.25 s off, 0.25 s on).
        private static bool Visible(float now, float until)
        {
            if (now >= until) return false;
            float left = until - now;
            return left > 1f || Mathf.Repeat(left, 0.5f) >= 0.25f;
        }
    }
}

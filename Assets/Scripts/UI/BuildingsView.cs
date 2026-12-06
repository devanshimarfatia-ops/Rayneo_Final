using RayneoIdle.Game;
using RayneoIdle.Idle;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.UI
{
    /// <summary>
    /// P3-W6: draws the three building plots and the central landmark on the treasure map (GDD 6.3, 7.3).
    /// Reads GameSession.Buildings / Core only; never changes rules.
    ///
    /// Triggers:
    /// - A plot shows the building that stands on it (its age's sprite, also an older age's building until it is
    ///   replaced), or a dashed outline when empty. The landmark plot shows the landmark of the current age (dashed
    ///   cross-marked square in the Wilderness Age).
    /// - Checked every frame against a small signature (age + plots), redrawn only when it changes.
    /// - A plot that just changed blinks green for <see cref="flashSeconds"/> (feedback after a purchase).
    /// Drawn under every other map child (chests, explorer, trash, aim frame). Added at runtime by TreasureMapView.
    /// Log tag [Buildings].
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class BuildingsView : MonoBehaviour
    {
        private const string LogTag = "[Buildings]";

        [Tooltip("Seconds a changed plot blinks green.")]
        [SerializeField] private float flashSeconds = 1.2f;

        private GameSession session;
        private RectTransform root;
        private readonly RawImage[] plots = new RawImage[IdleCore.PlotCount];
        private RawImage landmark;
        private readonly int[] shownPlot = { -2, -2, -2 };
        private int shownAge = -2;
        private readonly float[] flashUntil = new float[IdleCore.PlotCount + 1];
        private bool built;

        /// <summary>Texture shown on a plot (tests / snapshots); index 3 = landmark.</summary>
        public Texture TextureForTest(int index) => index < IdleCore.PlotCount ? plots[index].texture : landmark.texture;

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
            root = UiFactory.CreateRect(map.MapRect, "Buildings", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            root.SetSiblingIndex(0); // under chests, explorer, trash and the aim frame
            for (int p = 0; p < IdleCore.PlotCount; p++)
            {
                var r = BuildingArt.PlotRects[p];
                plots[p] = UiFactory.CreatePixelImage(root, $"Plot {p + 1}", BuildingArt.EmptyPlot, px, Vector2.zero, Vector2.zero, r.position * px);
            }
            landmark = UiFactory.CreatePixelImage(root, "Landmark", BuildingArt.EmptyLandmark, px, Vector2.zero, Vector2.zero,
                BuildingArt.LandmarkRect.position * px);
            built = true;
            Refresh(initial: true);
            Debug.Log($"{LogTag} ready: plots {BuildingArt.PlotRects[0]} {BuildingArt.PlotRects[1]} {BuildingArt.PlotRects[2]}, landmark {BuildingArt.LandmarkRect}");
        }

        /// <summary>Tests: plot images shown (0 before the first building, then all 3).</summary>
        public int PlotsShownForTest { get; private set; }

        private void Update()
        {
            if (built) Refresh(initial: false);
        }

        private void Refresh(bool initial)
        {
            var core = session.Core;
            float now = Time.unscaledTime;
            bool blinkOn = Mathf.Repeat(now, 0.3f) < 0.15f;
            for (int p = 0; p < IdleCore.PlotCount; p++)
            {
                int age = core.PlotAge(p);
                if (age != shownPlot[p])
                {
                    if (!initial && shownPlot[p] != -2) flashUntil[p] = now + flashSeconds;
                    shownPlot[p] = age;
                    var tex = age < 0 ? BuildingArt.EmptyPlot : BuildingArt.Building(age, p);
                    plots[p].texture = tex;
                    plots[p].rectTransform.sizeDelta = new Vector2(tex.width, tex.height) * TreasureMapView.TexelPx;
                }
                plots[p].color = now < flashUntil[p] && blinkOn ? (Color)Palette.Accent : Color.white;
            }
            // Device test (Yaxin 2026-12-06): until the first building is placed the plots are bare land: no outline, no
            // dashed frame, no landmark marker. Trigger: any plot has a building (PlotAge >= 0) -> empty plots show
            // their dashed frame again (where the next buildings go).
            bool anyBuilt = false;
            for (int p = 0; p < IdleCore.PlotCount; p++) if (core.PlotAge(p) >= 0) anyBuilt = true;
            for (int p = 0; p < IdleCore.PlotCount; p++) plots[p].enabled = anyBuilt;
            landmark.enabled = anyBuilt || session.Buildings.Age > 0;
            PlotsShownForTest = anyBuilt ? IdleCore.PlotCount : 0;
            int a = session.Buildings.Age;
            if (a != shownAge)
            {
                if (!initial && shownAge != -2) flashUntil[IdleCore.PlotCount] = now + flashSeconds;
                shownAge = a;
                var tex = BuildingArt.Landmark(a) ?? BuildingArt.EmptyLandmark;
                landmark.texture = tex;
                landmark.rectTransform.sizeDelta = new Vector2(tex.width, tex.height) * TreasureMapView.TexelPx;
            }
            landmark.color = now < flashUntil[IdleCore.PlotCount] && blinkOn ? (Color)Palette.Accent : Color.white;
        }
    }
}

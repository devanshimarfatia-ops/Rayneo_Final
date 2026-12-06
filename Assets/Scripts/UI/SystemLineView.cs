using System;
using System.Collections.Generic;
using RayneoIdle.GameInput;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.UI
{
    /// <summary>
    /// The System on screen (GDD 3.3 / 9.5, P3-W4): a face in a square frame with one subtitle line under it, one short
    /// line per page. The faces are pixel art (SystemFaces, P3-R1); the face changes with the line's mood, and a page can
    /// flash another face for one frame first (the cat face, once). Head-locked on the HUD canvas.
    ///
    /// Two users:
    /// - The onboarding (OnboardingController) drives it page by page with <see cref="Show"/>, <see cref="SetLayout"/>,
    ///   <see cref="SetHint"/>, <see cref="Hide"/> and <see cref="Fold"/>; it handles the taps itself.
    /// - Story moments after the onboarding (P3-W6 age change, P3-D8: the System speaks rarely) use the queue:
    ///   <see cref="Say"/>(line, face, seconds, tapToAdvance) - pages play in order; seconds &gt; 0 = hides by itself;
    ///   tapToAdvance = modal: a tap turns the page, swipes are swallowed, a double tap falls through.
    ///   Events <see cref="OnLineShown"/>, <see cref="OnLineHidden"/>, <see cref="OnQueueEmpty"/>.
    ///
    /// Layouts (canvas px, 640 x 480):
    /// - Center: frame 72 px in the middle of the view, subtitle (24 px) under it. Room steps, no panel open.
    /// - RightEdge: frame 54 px at the right edge with a blinking green arrow pointing right; subtitle under it. Leads the
    ///   head turn to the map (also whenever a map step waits and the map is out of view).
    /// - MapTop: frame 36 px at the upper left, subtitle (20 px) to its right. Map in view: the center stays free for the map.
    /// - Bottom: frame 36 px at the lower left, subtitle (20 px) to its right. A panel is open (it uses the center).
    /// - TextOnly: the first opening line, subtitles only, no frame (P3.8 line 1).
    /// Log tag [System].
    /// </summary>
    public class SystemLineView : MonoBehaviour, IGameInputHandler
    {
        private const string LogTag = "[System]";
        /// <summary>Default seconds a non-modal queued page stays (one short line).</summary>
        public const float DefaultSeconds = 5f;

        public enum Layout { Center, RightEdge, MapTop, Bottom, TextOnly }

        public static SystemLineView Instance { get; private set; }

        [Tooltip("Seconds the one-frame face (cat) stays: one rendered frame at ~30 fps.")]
        [SerializeField] private float flashSeconds = 0.034f;
        [Tooltip("Seconds per step of the fold-away animation (3 steps: the frame shrinks, then hides).")]
        [SerializeField] private float foldStepSeconds = 0.12f;
        [Tooltip("Seconds the RightEdge arrow blinks on / off.")]
        [SerializeField] private float arrowBlinkSeconds = 0.4f;

        // Frame: 18 x 18 texels (square, GDD 9.5), the 14 x 10 face centered in it.
        private const int FrameTexels = 18;

        private struct Page { public string line; public SystemFace face; public float seconds; public bool tap; }

        private readonly Queue<Page> queue = new Queue<Page>();
        private RectTransform root, frameRt;
        private RawImage frame, faceImage, arrow;
        private Text subtitle, hint;
        private Texture2D[] frameTex; // full + two fold steps
        private Page current;
        private float hideAt;
        private bool pushed, queued;
        private SystemFace face = SystemFace.Neutral;
        private float flashUntil = -1f;
        private float foldStart = -1f;
        private Action foldDone;

        public bool IsShowing { get; private set; }
        public string CurrentLine => IsShowing ? subtitle.text : "";
        public SystemFace CurrentFace => IsShowing && Time.unscaledTime < flashUntil ? flashFace : face;
        public Layout CurrentLayout { get; private set; } = Layout.Center;
        public string CurrentHint => IsShowing && hint != null ? hint.text : "";
        public int Queued => queue.Count;
        /// <summary>Faces flashed so far (tests: the cat face shows once).</summary>
        public int FlashCount { get; private set; }
        private SystemFace flashFace;

        public event Action<string> OnLineShown;
        public event Action<string> OnLineHidden;
        public event Action OnQueueEmpty;

        public void Init(RectTransform parent)
        {
            Instance = this;
            root = UiFactory.CreateRect(parent, "System line", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(UiFactory.CanvasWidthPx, UiFactory.CanvasHeightPx));
            frameTex = new[] { FrameTexture(FrameTexels), FrameTexture(12), FrameTexture(6) };
            frameRt = UiFactory.CreateRect(root, "Frame box", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one);
            frame = UiFactory.CreatePixelImage(frameRt, "Frame", frameTex[0], 1f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
            faceImage = UiFactory.CreatePixelImage(frameRt, "Face", SystemFaces.Texture(SystemFace.Neutral), 1f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
            arrow = UiFactory.CreatePixelImage(root, "Lead arrow", PixelCanvas.FromSprite(PixelSprites.ArrowRight), 4f,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-UiFactory.MarginPx, 0));
            subtitle = UiFactory.CreateText(root, "Subtitle", 24, Palette.Main, TextAnchor.UpperCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(560, 64));
            hint = UiFactory.CreateText(root, "Hint", UiFactory.AuxFont, Palette.Secondary, TextAnchor.UpperCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(560, 24));
            ApplyLayout();
            root.gameObject.SetActive(false);
        }

        private static Texture2D FrameTexture(int size)
        {
            var pc = new PixelCanvas(size, size);
            pc.Clear();
            pc.RectOutline(0, 0, size, size, Palette.Main);
            return pc.ToTexture();
        }

        // ================================================================ onboarding API

        /// <summary>Show one page now (replaces what is shown; the queue is left alone).</summary>
        public void Show(string line, SystemFace face, SystemFace? flash = null)
        {
            foldStart = -1f;
            this.face = face;
            subtitle.text = line ?? "";
            if (flash.HasValue)
            {
                // Trigger: the page opens with a one-frame face (the cat, P3.8 "shows for one frame").
                flashFace = flash.Value;
                flashUntil = Time.unscaledTime + flashSeconds;
                FlashCount++;
            }
            else flashUntil = -1f;
            IsShowing = true;
            frameRt.gameObject.SetActive(CurrentLayout != Layout.TextOnly);
            frame.texture = frameTex[0];
            ApplyLayout();
            UpdateFace();
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            OnLineShown?.Invoke(subtitle.text);
        }

        /// <summary>Small help text under the subtitle ("Tap to continue", "2 more"). "" = none.</summary>
        public void SetHint(string text) { if (hint != null) hint.text = text ?? ""; }

        public void SetLayout(Layout layout)
        {
            if (layout == CurrentLayout) return;
            CurrentLayout = layout;
            ApplyLayout();
        }

        /// <summary>Hide now (no animation).</summary>
        public void Hide()
        {
            if (!IsShowing) return;
            string line = subtitle.text;
            IsShowing = false;
            foldStart = -1f;
            root.gameObject.SetActive(false);
            OnLineHidden?.Invoke(line);
        }

        /// <summary>The frame folds away (3 short steps: smaller, smaller, gone), then hides. GDD end of onboarding.</summary>
        public void Fold(Action done = null)
        {
            if (!IsShowing) { done?.Invoke(); return; }
            subtitle.text = "";
            hint.text = "";
            foldStart = Time.unscaledTime;
            foldDone = done;
        }

        public bool Folding => foldStart >= 0;

        // ================================================================ layout

        private void ApplyLayout()
        {
            if (root == null) return;
            float m = UiFactory.MarginPx;
            float w = UiFactory.CanvasWidthPx, h = UiFactory.CanvasHeightPx;
            float px;            // canvas px per frame texel
            Vector2 framePos;    // frame center, from the canvas center
            Vector2 subPos, subSize;
            TextAnchor align;
            int font;
            switch (CurrentLayout)
            {
                case Layout.RightEdge:
                    px = 3f;
                    framePos = new Vector2(w / 2 - m - 40 - FrameTexels * px / 2, 40);
                    subSize = new Vector2(340, 90);
                    subPos = new Vector2(w / 2 - m - subSize.x / 2, 40 - FrameTexels * px / 2 - 8);
                    align = TextAnchor.UpperRight;
                    font = 22;
                    break;
                case Layout.MapTop:
                    px = 2f;
                    framePos = new Vector2(-w / 2 + m + FrameTexels * px / 2, h / 2 - 16 - FrameTexels * px / 2);
                    subSize = new Vector2(w - 2 * m - FrameTexels * px - 12, 52);
                    subPos = new Vector2(-w / 2 + m + FrameTexels * px + 12 + subSize.x / 2, h / 2 - 16);
                    align = TextAnchor.UpperLeft;
                    font = 20;
                    break;
                case Layout.Bottom:
                    px = 2f;
                    framePos = new Vector2(-w / 2 + m + FrameTexels * px / 2, -h / 2 + 16 + FrameTexels * px / 2);
                    subSize = new Vector2(w - 2 * m - FrameTexels * px - 12, 52);
                    subPos = new Vector2(-w / 2 + m + FrameTexels * px + 12 + subSize.x / 2, -h / 2 + 16 + subSize.y);
                    align = TextAnchor.LowerLeft;
                    font = 20;
                    break;
                case Layout.TextOnly:
                    px = 4f;
                    framePos = new Vector2(0, 60);
                    subSize = new Vector2(560, 90);
                    subPos = new Vector2(0, 20);
                    align = TextAnchor.UpperCenter;
                    font = 24;
                    break;
                default: // Center
                    px = 4f;
                    framePos = new Vector2(0, 72);
                    subSize = new Vector2(560, 90);
                    subPos = new Vector2(0, 72 - FrameTexels * px / 2 - 12);
                    align = TextAnchor.UpperCenter;
                    font = 24;
                    break;
            }
            framePx = px;
            frameRt.anchoredPosition = framePos;
            frame.rectTransform.sizeDelta = Vector2.one * FrameTexels * px;
            faceImage.rectTransform.sizeDelta = new Vector2(SystemFaces.Width, SystemFaces.Height) * px;
            subtitle.rectTransform.anchoredPosition = subPos;
            subtitle.rectTransform.sizeDelta = subSize;
            subtitle.alignment = align;
            subtitle.fontSize = font;
            // Hint: under the subtitle box; in the Bottom layout above it (the subtitle sits on the bottom margin).
            hint.rectTransform.sizeDelta = new Vector2(subSize.x, 24);
            hint.alignment = align == TextAnchor.LowerLeft ? TextAnchor.LowerLeft : align;
            hint.rectTransform.anchoredPosition = CurrentLayout == Layout.Bottom
                ? subPos + new Vector2(0, 24) : subPos - new Vector2(0, subSize.y + 2);
            frameRt.gameObject.SetActive(IsShowing && CurrentLayout != Layout.TextOnly);
        }

        private float framePx = 4f;

        private void UpdateFace()
        {
            var f = Time.unscaledTime < flashUntil ? flashFace : face;
            faceImage.texture = SystemFaces.Texture(f);
        }

        private void Update()
        {
            if (!IsShowing) return;
            UpdateFace();
            arrow.enabled = CurrentLayout == Layout.RightEdge && Mathf.Repeat(Time.unscaledTime, arrowBlinkSeconds * 2) < arrowBlinkSeconds;

            if (foldStart >= 0)
            {
                // Trigger: Fold() -> step 0 full, 1 smaller, 2 smallest, then hidden.
                int step = Mathf.FloorToInt((Time.unscaledTime - foldStart) / foldStepSeconds);
                if (step >= frameTex.Length)
                {
                    var done = foldDone;
                    foldDone = null;
                    Hide();
                    done?.Invoke();
                    return;
                }
                frame.texture = frameTex[step];
                frame.rectTransform.sizeDelta = Vector2.one * frameTex[step].width * framePx;
                faceImage.enabled = step == 0;
                return;
            }
            faceImage.enabled = true;

            // Queued story pages: a timed page reached its time.
            if (queued && Time.unscaledTime >= hideAt) EndQueuedPage(advance: true);
        }

        // ================================================================ queue (story moments, P3-W6)

        /// <summary>Queue one System page (see class summary). face = kaomoji string or null (neutral). Returns at once.</summary>
        public void Say(string line, string face = null, float seconds = DefaultSeconds, bool tapToAdvance = false)
        {
            queue.Enqueue(new Page { line = line ?? "", face = SystemFaces.FromKaomoji(face), seconds = seconds, tap = tapToAdvance });
            Debug.Log($"{LogTag} say: {line}");
            if (!queued) ShowNext();
        }

        /// <summary>Drop every queued page and hide now.</summary>
        public void Clear()
        {
            queue.Clear();
            if (queued) EndQueuedPage(advance: false);
            else Hide();
        }

        /// <summary>Hide the queued page now and show the next one (a tap does this on a modal page).</summary>
        public void Advance()
        {
            if (queued) EndQueuedPage(advance: true);
        }

        private void ShowNext()
        {
            if (queue.Count == 0) { OnQueueEmpty?.Invoke(); return; }
            current = queue.Dequeue();
            queued = true;
            SetLayout(Layout.Center);
            SetHint("");
            Show(current.line, current.face);
            hideAt = current.seconds > 0 ? Time.unscaledTime + current.seconds : float.PositiveInfinity;
            if (current.tap && !pushed && InputAdapter.Instance != null) { InputAdapter.Instance.Push(this); pushed = true; }
        }

        private void EndQueuedPage(bool advance)
        {
            queued = false;
            if (pushed && InputAdapter.Instance != null) InputAdapter.Instance.Pop(this);
            pushed = false;
            Hide();
            if (advance) ShowNext();
        }

        public bool HandleAction(GameAction action)
        {
            if (!queued || !current.tap) return false;
            if (action == GameAction.Confirm) { Advance(); return true; }
            return action != GameAction.Back; // swipes swallowed; double tap falls through
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (pushed && InputAdapter.Instance != null) InputAdapter.Instance.Pop(this);
        }
    }
}

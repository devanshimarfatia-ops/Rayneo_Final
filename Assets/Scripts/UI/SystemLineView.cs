using System;
using System.Collections.Generic;
using RayneoIdle.GameInput;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.UI
{
    /// <summary>
    /// Placeholder System frame + one subtitle line (GDD 9.5: "a kaomoji face in a square frame, its lines appear as
    /// subtitles under the frame, one short line per page"). P3-W6 uses it for the age change; the System-led onboarding
    /// (P3-W4) reuses the same API and replaces the art (faces, moods, the frame leading the head turn).
    /// P3-D8: after the onboarding the System speaks rarely (key story moments only); everyday events use HUD toasts.
    ///
    /// API:
    /// - <see cref="Say"/>(line, face, seconds, tapToAdvance): queue one page. Pages play in order.
    ///   seconds &gt; 0 = hides by itself after that long; tapToAdvance = modal: the page takes the taps (a tap turns
    ///   the page), swipes are swallowed, a double tap (Back) falls through (P3-W4 decides what skip means).
    /// - <see cref="Clear"/>(): drop the queue and hide. <see cref="IsShowing"/>, <see cref="CurrentLine"/>.
    /// - Events: <see cref="OnLineShown"/>(line), <see cref="OnLineHidden"/>(line), <see cref="OnQueueEmpty"/>.
    /// - face = null draws the default pixel face; a string (kaomoji) is shown as text inside the frame. Risk P3-R1:
    ///   the glasses' font may lack kaomoji characters, so W4 may switch to pixel faces.
    /// Layout: head-locked, center of the 640 x 480 HUD canvas (frame 64 px, subtitle 24 px under it).
    /// Created by PanelHost (Instance). Log tag [System].
    /// </summary>
    public class SystemLineView : MonoBehaviour, IGameInputHandler
    {
        private const string LogTag = "[System]";
        /// <summary>Default seconds a non-modal page stays (one short line).</summary>
        public const float DefaultSeconds = 5f;

        public static SystemLineView Instance { get; private set; }

        private struct Page { public string line, face; public float seconds; public bool tap; }

        private readonly Queue<Page> queue = new Queue<Page>();
        private RectTransform root;
        private Text subtitle, faceText;
        private RawImage faceImage;
        private Page current;
        private float hideAt;
        private bool pushed;

        public bool IsShowing { get; private set; }
        public string CurrentLine => IsShowing ? current.line : "";
        public int Queued => queue.Count;

        public event Action<string> OnLineShown;
        public event Action<string> OnLineHidden;
        public event Action OnQueueEmpty;

        // Default face [o_o]: two eyes and a flat mouth, 10 x 6 texels.
        private static readonly string[] DefaultFace =
        {
            "..........",
            ".SS....SS.",
            ".SS....SS.",
            "..........",
            "...SSSS...",
            "..........",
        };

        public void Init(RectTransform parent)
        {
            Instance = this;
            root = UiFactory.CreateRect(parent, "System line", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 24), new Vector2(560, 140));
            var frame = new PixelCanvas(16, 16);
            frame.Clear();
            frame.RectOutline(0, 0, 16, 16, Palette.Main);
            UiFactory.CreatePixelImage(root, "Frame", frame.ToTexture(), 4f, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero);
            faceImage = UiFactory.CreatePixelImage(root, "Face", PixelCanvas.FromSpriteCached(DefaultFace), 4f,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, -32));
            faceText = UiFactory.CreateText(root, "Face text", 20, Palette.Main, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, -32), new Vector2(60, 40));
            subtitle = UiFactory.CreateText(root, "Subtitle", 24, Palette.Main, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -76), new Vector2(560, 64));
            root.gameObject.SetActive(false);
        }

        /// <summary>Queue one System page (see class summary). Returns at once.</summary>
        public void Say(string line, string face = null, float seconds = DefaultSeconds, bool tapToAdvance = false)
        {
            queue.Enqueue(new Page { line = line ?? "", face = face, seconds = seconds, tap = tapToAdvance });
            Debug.Log($"{LogTag} say: {line}");
            if (!IsShowing) ShowNext();
        }

        /// <summary>Drop every queued page and hide now.</summary>
        public void Clear()
        {
            queue.Clear();
            if (IsShowing) Hide(advance: false);
        }

        /// <summary>Hide the page now and show the next one (a tap does this on a modal page).</summary>
        public void Advance()
        {
            if (IsShowing) Hide(advance: true);
        }

        private void ShowNext()
        {
            if (queue.Count == 0) { OnQueueEmpty?.Invoke(); return; }
            current = queue.Dequeue();
            IsShowing = true;
            subtitle.text = current.line;
            bool custom = !string.IsNullOrEmpty(current.face);
            faceText.text = custom ? current.face : "";
            faceImage.enabled = !custom;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            hideAt = current.seconds > 0 ? Time.unscaledTime + current.seconds : float.PositiveInfinity;
            if (current.tap && !pushed && InputAdapter.Instance != null) { InputAdapter.Instance.Push(this); pushed = true; }
            OnLineShown?.Invoke(current.line);
        }

        private void Hide(bool advance)
        {
            string line = current.line;
            IsShowing = false;
            root.gameObject.SetActive(false);
            if (pushed && InputAdapter.Instance != null) InputAdapter.Instance.Pop(this);
            pushed = false;
            OnLineHidden?.Invoke(line);
            if (advance) ShowNext();
        }

        private void Update()
        {
            // Trigger: a timed page reached its time.
            if (IsShowing && Time.unscaledTime >= hideAt) Hide(advance: true);
        }

        public bool HandleAction(GameAction action)
        {
            if (!IsShowing || !current.tap) return false;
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

using UnityEngine;

namespace RayneoIdle.Onboarding
{
    /// <summary>
    /// Plays the System's voice line for each page (one clip per SystemLine id: Resources/SystemVoice/&lt;id&gt;.wav,
    /// generated offline by the voice tool, seed + voice profile kept with it). The game has no other sound, so there is no
    /// mute state: a line plays as soon as it is shown. Subtitles always show; a missing clip just means no voice.
    ///
    /// Triggers (called by OnboardingController):
    /// - Play(id): a line is shown (page or wait). A new line cuts off the one still playing; the same id while it is
    ///   still playing is ignored (td01 is shown twice in a row).
    /// - Stop(): the line text goes away (face-only wait, skip prompt cancelled, onboarding stopped / skipped / finished).
    /// Log tag [SystemVoice].
    /// </summary>
    public class SystemVoice : MonoBehaviour
    {
        private const string LogTag = "[SystemVoice]";
        /// <summary>Resources folder of the clips (file name = line id).</summary>
        public const string ResourceFolder = "SystemVoice";

        [Tooltip("Voice volume 0-1 (the glasses' system volume still applies on top).")]
        [SerializeField, Range(0f, 1f)] private float volume = 1f;

        private AudioSource source;
        private string playingId = "";

        /// <summary>Id of the clip playing now ("" = silent). Read by tests.</summary>
        public string PlayingId => source != null && source.isPlaying ? playingId : "";

        private void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;   // 2D: the voice sits in the head, not at a point in the room
            source.mute = false;        // no mute mechanism: the project has no other sound
            source.volume = volume;
            // Unity needs one AudioListener to output any sound; the XR rig in the device scene has none.
            if (FindObjectOfType<AudioListener>() == null)
            {
                var host = Camera.main != null ? Camera.main.gameObject : gameObject;
                host.AddComponent<AudioListener>();
                Debug.Log($"{LogTag} no AudioListener in the scene, added one to {host.name}");
            }
        }

        /// <summary>Play the clip for line `id` (cuts off the current one). Unknown / missing clip = silence.</summary>
        public void Play(string id)
        {
            if (source == null || string.IsNullOrEmpty(id)) return;
            if (id == playingId && source.isPlaying) return;
            source.Stop();
            playingId = id;
            var clip = Resources.Load<AudioClip>($"{ResourceFolder}/{id}");
            if (clip == null)
            {
                Debug.LogWarning($"{LogTag} no clip for {id}");
                playingId = "";
                return;
            }
            source.volume = volume;
            source.clip = clip;
            source.Play();
        }

        public void Stop()
        {
            if (source != null) source.Stop();
            playingId = "";
        }
    }
}

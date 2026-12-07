using RayneoIdle.Idle;
using UnityEngine;

namespace RayneoIdle.Game
{
    /// <summary>
    /// Game sound effects, generated in code (no audio files to import):
    ///   Coins collected  -> short "ding-ding" (IdleCore.OnCoinsAdded). Small amounts (trash, duplicates) get a
    ///                       light tick, big amounts (High to-do, settle after time away) an extra sparkle.
    ///                       Passive income ticks every frame and is never sounded.
    ///   Chest found      -> rising four-note arpeggio with a shimmer (IdleCore.OnChestFound).
    /// Created automatically after the scene loads when a GameSession exists (no scene change needed); it can
    /// also be added to an object by hand to tune the Inspector values. Adds an AudioListener to the head
    /// camera if the scene has none. Mute is saved in PlayerPrefs ("Sfx.Muted").
    /// </summary>
    public class GameSfx : MonoBehaviour
    {
        public static GameSfx Instance { get; private set; }

        [Range(0f, 1f)] [SerializeField] private float coinVolume = 0.55f;
        [Range(0f, 1f)] [SerializeField] private float chestVolume = 0.7f;
        [Tooltip("Coins below this amount get the light tick (e.g. 5 coins per trash piece).")]
        [SerializeField] private double smallCoinAmount = 60;
        [Tooltip("Coins from this amount up get the extra sparkle (e.g. a High to-do = 640).")]
        [SerializeField] private double bigCoinAmount = 600;
        [Tooltip("Coin sounds closer together than this are skipped (several rewards in one frame, trash queues).")]
        [SerializeField] private float coinMinInterval = 0.12f;
        [Tooltip("Several chests found at once (after time away) play the chest sound once.")]
        [SerializeField] private float chestMinInterval = 1.0f;

        private const string MuteKey = "Sfx.Muted";
        private const int Rate = 44100;

        public bool Muted
        {
            get => PlayerPrefs.GetInt(MuteKey, 0) == 1;
            set { PlayerPrefs.SetInt(MuteKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        private AudioSource source;
        private AudioClip coinTick, coinDing, coinBig, chestFound;
        private float lastCoin = -99f, lastChest = -99f;
        private IdleCore core;

        // Trigger: scene loaded -> create the sound player if the game scene has a GameSession and none exists.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (GameSession.Instance == null || FindObjectOfType<GameSfx>() != null) return;
            new GameObject("Game Sfx").AddComponent<GameSfx>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;

            if (FindObjectOfType<AudioListener>() == null && Camera.main != null)
                Camera.main.gameObject.AddComponent<AudioListener>();

            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // 2D: same in both ears

            coinTick = Make("CoinTick", new[] { (1568f, 0.06f) }, 0f, 0.35f);
            coinDing = Make("CoinDing", new[] { (988f, 0.07f), (1319f, 0.20f) }, 0f, 0.5f);
            coinBig = Make("CoinBig", new[] { (988f, 0.07f), (1319f, 0.12f), (1760f, 0.10f), (2093f, 0.28f) }, 6f, 0.5f);
            chestFound = Make("ChestFound", new[] { (523f, 0.09f), (659f, 0.09f), (784f, 0.09f), (1047f, 0.45f) }, 5.5f, 0.55f);
        }

        private void Start()
        {
            var session = GameSession.Instance;
            if (session == null || session.Core == null) { Debug.LogWarning("[Sfx] no GameSession: sounds off"); return; }
            core = session.Core;
            core.OnCoinsAdded += HandleCoins;
            core.OnChestFound += HandleChestFound;
        }

        private void OnDestroy()
        {
            if (core != null)
            {
                core.OnCoinsAdded -= HandleCoins;
                core.OnChestFound -= HandleChestFound;
            }
            if (Instance == this) Instance = null;
        }

        // Trigger: IdleCore.OnCoinsAdded (to-do, Pomodoro, chest coins, duplicates, trash, tutorial, settle).
        private void HandleCoins(double amount, CoinSource src)
        {
            if (src == CoinSource.Passive || amount <= 0) return;
            if (Time.unscaledTime - lastCoin < coinMinInterval) return;
            lastCoin = Time.unscaledTime;
            var clip = amount < smallCoinAmount ? coinTick : amount >= bigCoinAmount ? coinBig : coinDing;
            Play(clip, coinVolume);
        }

        // Trigger: IdleCore.OnChestFound (the island search found a chest; also during the settle at launch).
        private void HandleChestFound(int waiting)
        {
            if (Time.unscaledTime - lastChest < chestMinInterval) return;
            lastChest = Time.unscaledTime;
            Play(chestFound, chestVolume);
        }

        public void PlayCoins(double amount) => HandleCoins(amount, CoinSource.Debug);
        public void PlayChestFound() => HandleChestFound(0);

        private void Play(AudioClip clip, float volume)
        {
            if (Muted || clip == null || source == null) return;
            source.PlayOneShot(clip, volume);
        }

        // ---------------------------------------------------------------- synthesis

        /// <summary>
        /// Notes played one after another: sine + a little 2nd and 3rd harmonic (bright, bell-like), fast attack,
        /// exponential decay. vibratoHz &gt; 0 adds a light shimmer to the last note.
        /// </summary>
        private static AudioClip Make(string name, (float hz, float sec)[] notes, float vibratoHz, float gain)
        {
            int total = 0;
            foreach (var n in notes) total += Mathf.CeilToInt(n.sec * Rate);
            total += Rate / 20; // short tail
            var data = new float[total];
            int pos = 0;
            for (int k = 0; k < notes.Length; k++)
            {
                var (hz, sec) = notes[k];
                bool last = k == notes.Length - 1;
                int len = Mathf.CeilToInt(sec * Rate) + (last ? Rate / 20 : Rate / 100); // slight overlap = legato
                double phase = 0;
                for (int i = 0; i < len && pos + i < total; i++)
                {
                    float t = i / (float)Rate;
                    float f = hz * (1f + (last && vibratoHz > 0 ? 0.006f * Mathf.Sin(2f * Mathf.PI * vibratoHz * t) : 0f));
                    phase += 2.0 * Mathf.PI * f / Rate;
                    float s = Mathf.Sin((float)phase) + 0.30f * Mathf.Sin((float)(2 * phase)) + 0.12f * Mathf.Sin((float)(3 * phase));
                    float attack = Mathf.Clamp01(t / 0.004f);
                    float decay = Mathf.Exp(-t * (last ? 7f : 14f));
                    data[pos + i] += s * attack * decay * gain * 0.6f;
                }
                pos += Mathf.CeilToInt(sec * Rate);
            }
            for (int i = 0; i < total; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            var clip = AudioClip.Create(name, total, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

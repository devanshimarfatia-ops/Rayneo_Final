using System.Collections.Generic;
using RayneoIdle.Game;
using RayneoIdle.Profile;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.UI
{
    /// <summary>
    /// P3-W7 pets on the treasure map. The rules live in <see cref="PetSystem"/> (GameSession.Pets); this view draws one
    /// small line-art sprite for the ONE pet with the Player (review decision 2026-12-06; owned pets that stay home are
    /// not drawn) and walks it:
    ///   - Idle: follows the Player in a row (first pet left of it, second right, then further out), a bit slower.
    ///   - PetSystem.OnPickupStarted: walks to the claimed piece (its TrashView spot) at petWalkSpeedFactor x the Player's
    ///     speed (x demo animation speed). Arrival (within 0.5 texel) -> PetSystem.CompletePickup clears it, "+5" floats
    ///     over the pet, short stop, back to the Player.
    ///   - PetSystem.HasWalker is on while this view is built, so pickups wait for the walk (otherwise they clear at once).
    ///   - Target choice (PetSystem.PickTarget): the free piece nearest to the pet.
    /// Pets only walk to trash while the app is open: PetSystem never claims a piece in an offline settle.
    /// </summary>
    public class PetsView : MonoBehaviour
    {
        private const string LogTag = "[PetsView]";

        [Tooltip("Pet walk speed to trash = this x the Player's walk speed (x demo animation speed).")]
        [SerializeField] private float petWalkSpeedFactor = 1.5f;
        [Tooltip("Idle follow speed = this x the Player's walk speed.")]
        [SerializeField] private float followSpeedFactor = 0.9f;
        [Tooltip("Real seconds a pet stays at the piece after picking it up.")]
        [SerializeField] private float pickupPauseSeconds = 0.4f;
        [Tooltip("Seconds the '+N' coin float rises over the pet.")]
        [SerializeField] private float coinFloatSeconds = 1.2f;

        private class PetSprite
        {
            public string id;
            public RawImage image;
            public Vector2 pos;
            public bool facingLeft;
            public int slot = -1;          // piece the pet walks to (-1 = follows the Player)
            public Vector2 target;
            public float pauseUntil;
        }

        private class CoinFloat { public Text text; public float start; public Vector2 texel; }

        private TreasureMapView map;
        private TrashView trash;
        private GameSession session;
        private PetSystem pets;
        private bool built;
        private readonly List<PetSprite> sprites = new List<PetSprite>();
        private readonly List<CoinFloat> floats = new List<CoinFloat>();

        /// <summary>Pets drawn on the map now (tests).</summary>
        public int SpriteCount => sprites.Count;
        /// <summary>Pets walking to a piece now (tests).</summary>
        public int WalkingCount => sprites.FindAll(s => s.slot >= 0).Count;
        /// <summary>Map texel of a pet's feet (tests / snapshots); Vector2.negativeInfinity if not drawn.</summary>
        public Vector2 PetTexel(string id) { var s = sprites.Find(x => x.id == id); return s != null ? s.pos : Vector2.negativeInfinity; }
        /// <summary>Pickups this view walked to the end (tests: the walk path was used).</summary>
        public int WalkedPickups { get; private set; }

        private void Start() => TryInit();

        private void Update()
        {
            if (!built) { TryInit(); return; }
            SyncSprites();
            UpdateSprites();
            UpdateFloats();
        }

        private void OnDisable()
        {
            if (pets != null) pets.HasWalker = false; // pickups clear at once while the map is gone
        }

        private void OnEnable()
        {
            if (built && pets != null) pets.HasWalker = true;
        }

        private void OnDestroy()
        {
            if (pets == null) return;
            pets.HasWalker = false;
            pets.PickTarget = null;
            pets.OnPickupStarted -= HandlePickupStarted;
        }

        private void TryInit()
        {
            if (built) return;
            if (map == null) map = GetComponent<TreasureMapView>();
            session = GameSession.Instance;
            if (map == null || map.MapRect == null || session == null || session.Pets == null) return;
            // Slot positions come from the trash view (added by MapAimController in the game scene). Until it exists the
            // view stays off: PetSystem.HasWalker is false, so pickups complete at once without a walk.
            trash = map.GetComponent<TrashView>();
            if (trash == null || !trash.Built) return;

            pets = session.Pets;
            pets.HasWalker = true;
            pets.PickTarget = NearestFree;
            pets.OnPickupStarted += HandlePickupStarted;
            built = true;
            SyncSprites();
            Debug.Log($"{LogTag} ready: {sprites.Count} pet(s)");
        }

        /// <summary>Trigger: PetSystem claimed a piece for a pet -> walk there.</summary>
        private void HandlePickupStarted(string id, int slot)
        {
            SyncSprites();
            var s = sprites.Find(x => x.id == id);
            if (s == null || !trash.TrySlotTexel(slot, out var texel)) { pets.CompletePickup(id); return; }
            s.slot = slot;
            s.target = texel + new Vector2(s.pos.x <= texel.x ? -3f : 3f, 0); // stand beside the piece
            s.pauseUntil = 0f;
        }

        /// <summary>PetSystem.PickTarget: the free piece nearest to this pet (the Player's tapped pieces are not free).</summary>
        private int NearestFree(string id)
        {
            var sys = session.Trash;
            var s = sprites.Find(x => x.id == id);
            Vector2 from = s != null ? s.pos : map.ExplorerTexel;
            int best = -1;
            float bestD = float.MaxValue;
            for (int slot = 0; slot < sys.Capacity; slot++)
            {
                if (!sys.IsFree(slot) || !trash.TrySlotTexel(slot, out var p)) continue;
                float d = (p - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = slot; }
            }
            return best;
        }

        /// <summary>
        /// Trigger: every frame. One sprite for the pet with the Player (PetSystem.ActiveId): a pet adopted or taken along
        /// in Profile appears beside the Player, the one sent home (or "No pet", Reset) disappears.
        /// </summary>
        private void SyncSprites()
        {
            var owned = new List<string>();
            if (pets.ActiveId != null) owned.Add(pets.ActiveId);
            for (int i = sprites.Count - 1; i >= 0; i--)
            {
                if (owned.Contains(sprites[i].id)) continue;
                if (sprites[i].image != null) Destroy(sprites[i].image.gameObject);
                sprites.RemoveAt(i);
            }
            foreach (string id in owned)
            {
                if (sprites.Exists(x => x.id == id)) continue;
                var img = UiFactory.CreatePixelImage(map.MapRect, $"Pet {id}", CharacterArt.Pet(id), TreasureMapView.TexelPx,
                    Vector2.zero, new Vector2(0.5f, 0f), map.ExplorerTexel * TreasureMapView.TexelPx);
                // Under the Player sprite, above trash and plots.
                var explorer = map.MapRect.Find("Explorer");
                if (explorer != null) img.rectTransform.SetSiblingIndex(explorer.GetSiblingIndex());
                sprites.Add(new PetSprite { id = id, image = img, pos = map.ExplorerTexel + FollowOffset(sprites.Count) });
            }
        }

        /// <summary>Row beside the Player: -6, +6, -11, +11 texels.</summary>
        private static Vector2 FollowOffset(int index)
        {
            float x = 6f + 5f * (index / 2);
            return new Vector2(index % 2 == 0 ? -x : x, 0);
        }

        private void UpdateSprites()
        {
            float baseSpeed = map.WalkTexelsPerSecond * (float)session.Core.AnimationSpeed;
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < sprites.Count; i++)
            {
                var s = sprites[i];
                // The system dropped the walk (piece taken by the Player / Reset / safety net): follow again.
                if (s.slot >= 0 && pets.TargetOf(s.id) != s.slot) s.slot = -1;

                Vector2 goal;
                float speed;
                if (s.slot >= 0) { goal = s.target; speed = baseSpeed * petWalkSpeedFactor; }
                else { goal = map.ExplorerTexel + FollowOffset(i); speed = baseSpeed * followSpeedFactor; }

                if (Time.unscaledTime >= s.pauseUntil)
                {
                    var step = Vector2.MoveTowards(s.pos, goal, speed * dt) - s.pos;
                    if (Mathf.Abs(step.x) > 0.01f) s.facingLeft = step.x < 0;
                    s.pos += step;
                }

                // Trigger: arrived at the claimed piece -> PetSystem clears it and pays the coins.
                if (s.slot >= 0 && Vector2.Distance(s.pos, s.target) < 0.5f)
                {
                    s.slot = -1;
                    double coins = pets.CompletePickup(s.id);
                    s.pauseUntil = Time.unscaledTime + pickupPauseSeconds;
                    if (coins > 0)
                    {
                        WalkedPickups++;
                        AddFloat(coins, s.pos);
                        Debug.Log($"{LogTag} {s.id} cleared a piece: +{coins:0}, trash {session.Trash.Count}/{session.Trash.Capacity}");
                    }
                }

                s.image.texture = CharacterArt.Pet(s.id, s.facingLeft);
                s.image.rectTransform.anchoredPosition = new Vector2(Mathf.Round(s.pos.x), Mathf.Round(s.pos.y)) * TreasureMapView.TexelPx;
            }
        }

        private void AddFloat(double coins, Vector2 texel)
        {
            var text = UiFactory.CreateText(map.MapRect, "Pet coin float", 24, Palette.Accent, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(100, 30));
            text.text = $"+{coins:0}";
            floats.Add(new CoinFloat { text = text, start = Time.unscaledTime, texel = texel + new Vector2(0, 7f) });
        }

        /// <summary>"+N" rises 6 texels over coinFloatSeconds above the pet, then disappears.</summary>
        private void UpdateFloats()
        {
            float now = Time.unscaledTime;
            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var f = floats[i];
                float k = (now - f.start) / coinFloatSeconds;
                if (k >= 1f || f.text == null) { if (f.text != null) Destroy(f.text.gameObject); floats.RemoveAt(i); continue; }
                f.text.rectTransform.anchoredPosition = new Vector2(f.texel.x, f.texel.y + Mathf.Round(k * 6f)) * TreasureMapView.TexelPx;
            }
        }
    }
}

using System.Collections.Generic;
using RayneoIdle.Game;
using RayneoIdle.Idle;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.UI
{
    /// <summary>
    /// Draws the island's trash (P3-W1) on the treasure map. The rules live in <see cref="TrashSystem"/>
    /// (GameSession.Trash): regrowth one piece per 30 min also offline, 48 = full = exploring paused, saved, cleared by
    /// Reset. This view only mirrors its slots and turns a finished player errand into TrashSystem.Clear.
    ///
    /// Slots: the system has 48 slots; slot i always sits at the same seeded map position (on land, inside 88% of the
    /// coast, clear of the chest areas), so a piece never jumps after a reload.
    /// Layout (player preference in Settings, kept per device in PlayerPrefs):
    ///   Pieces  - one target per occupied slot (recommended: device test 2026-11-22, Yaxin preferred it).
    ///   Piles   - 12 piles; pile k shows slots 4k..4k+3 as 1-4 layers. One tap clears the whole pile.
    /// Triggers:
    ///   TrashSystem.OnGrown / OnCleared   - add / remove one piece (or a pile layer).
    ///   TrashSystem.OnReset               - redraw all (Reset, slot switch, Settings test fill, SetPieces).
    ///   TrashSystem.OnFullChanged         - HUD toast "exploring paused" / "exploring resumed".
    /// </summary>
    public class TrashView : MonoBehaviour
    {
        private const string LogTag = "[Trash]";

        public enum Style { Piles = 0, Pieces = 1 }

        /// <summary>One aimable trash target (a piece, or a pile of up to 4 pieces).</summary>
        public class Item
        {
            public Vector2 center;   // map texels (middle of the art)
            public Vector2 bottom;   // map texels (bottom-center: where the explorer stands to pick it up)
            public bool queued;      // tapped, the explorer is on the way (shown green, not aimable)
            public float radius;     // aim radius, texels
            public int pile = -1;    // pile index (Piles style), -1 for a single piece
            public readonly List<int> slots = new List<int>(); // TrashSystem slots shown by this target
            public int trash => slots.Count;
            public RawImage image;   // null once removed
        }

        // Tunables (texels; 1 texel = TreasureMapView.TexelPx canvas px).
        private const int LayersPerPile = 4;
        private const float PieceMinSpacing = 8f;      // start spacing between single pieces
        private const float PileMinSpacing = 17f;      // start spacing between piles
        private const float PieceAimRadius = 6f;       // ~1 deg at map size M
        private const float PileAimRadius = 9f;
        private const float LandInset = 0.88f;         // keep off the coastline
        private const float AreaMargin = 2f;           // keep clear of the chest areas
        private const int Seed = 4807;
        public const Style RecommendedStyle = Style.Pieces;
        private const string StylePrefKey = "trash.style";

        /// <summary>Single piece, 5x4 (S = cyan, I = gray-cyan).</summary>
        private static readonly string[] Piece =
        {
            "..S..",
            ".III.",
            "II.II",
            "IIIII",
        };

        public Style CurrentStyle { get; private set; } = RecommendedStyle;
        public IReadOnlyList<Item> Items => items;
        /// <summary>Pieces on the island (from the system).</summary>
        public int TrashCount => trashSys != null ? trashSys.Count : 0;
        public int Capacity => trashSys != null ? trashSys.Capacity : 48;

        private TreasureMapView map;
        private GameSession session;
        private TrashSystem trashSys;
        private bool built;
        private readonly List<Item> items = new List<Item>();
        private List<Vector2> slotPos, pilePos;
        private Text label;
        private Texture2D pieceTex, pieceFlash;
        private readonly Texture2D[] pileTex = new Texture2D[LayersPerPile + 1], pileFlash = new Texture2D[LayersPerPile + 1];

        public static string StyleName(Style s) => s == Style.Piles ? "12 piles" : "48 pieces";

        private void Awake()
        {
            CurrentStyle = (Style)Mathf.Clamp(PlayerPrefs.GetInt(StylePrefKey, (int)RecommendedStyle), 0, 1);
        }

        private void Start() => TryInit();

        private void Update()
        {
            if (!built) TryInit(); // the map builds its canvas in its own Start; wait for it
        }

        private void OnDestroy()
        {
            if (trashSys == null) return;
            trashSys.OnGrown -= HandleGrown;
            trashSys.OnCleared -= HandleCleared;
            trashSys.OnReset -= Rebuild;
            trashSys.OnFullChanged -= HandleFullChanged;
        }

        private void TryInit()
        {
            if (built) return;
            if (map == null) map = GetComponent<TreasureMapView>();
            if (map == null) map = FindObjectOfType<TreasureMapView>();
            session = GameSession.Instance;
            if (map == null || map.MapRect == null || session == null || session.Trash == null) return;

            pieceTex = PixelCanvas.FromSprite(Piece);
            pieceFlash = PixelCanvas.FromSprite(System.Array.ConvertAll(Piece, r => r.Replace('S', 'A').Replace('I', 'A')));
            for (int n = 1; n <= LayersPerPile; n++) { pileTex[n] = DrawPile(n, false); pileFlash[n] = DrawPile(n, true); }

            trashSys = session.Trash;
            slotPos = Place(trashSys.Capacity, PieceMinSpacing, Seed);
            pilePos = Place(PileCount, PileMinSpacing, Seed + 1);
            trashSys.OnGrown += HandleGrown;
            trashSys.OnCleared += HandleCleared;
            trashSys.OnReset += Rebuild;
            trashSys.OnFullChanged += HandleFullChanged;
            built = true;
            Rebuild();
        }

        private int PileCount => (Capacity + LayersPerPile - 1) / LayersPerPile;

        /// <summary>Piles <-> Pieces. Saved per device. The same trash is redrawn in the new layout.</summary>
        public Style ToggleStyle()
        {
            CurrentStyle = CurrentStyle == Style.Piles ? Style.Pieces : Style.Piles;
            PlayerPrefs.SetInt(StylePrefKey, (int)CurrentStyle);
            PlayerPrefs.Save();
            Rebuild();
            return CurrentStyle;
        }

        /// <summary>Settings test row: fill the island with the full 48 pieces (24 h worth). Debug tool.</summary>
        public void Fill()
        {
            TryInit();
            trashSys?.Fill(); // fires OnReset -> Rebuild
        }

        /// <summary>Green flash on a target (tap feedback = ordered).</summary>
        public void Flash(Item it)
        {
            if (it?.image == null) return;
            it.image.texture = TextureFor(it, true);
        }

        /// <summary>
        /// Trigger: the explorer arrived at a tapped target. Clears its pieces in the TrashSystem (which pays the coins
        /// and fires OnCleared, removing the art). Returns the coins paid; units = pieces cleared (0 = target gone).
        /// </summary>
        public double ClearByPlayer(Item it, out int units)
        {
            units = 0;
            if (it == null || trashSys == null || !items.Contains(it)) return 0;
            double coins = 0;
            foreach (int slot in it.slots.ToArray())
            {
                // P3-W7: a piece a pet is walking to stays the pet's (a piece that grew into a tapped pile later).
                if (!trashSys.IsOccupied(slot) || trashSys.IsReservedByPet(slot)) continue;
                coins += trashSys.Clear(slot, TrashClearer.Player);
                units++;
            }
            Debug.Log($"{LogTag} player cleared {units}, left {trashSys.Count}/{trashSys.Capacity}");
            return coins;
        }

        /// <summary>
        /// Nearest target whose aim radius contains the texel, or null. P3-W7: a target a pet is already walking to is
        /// not aimable (the Player and pets never go for the same piece).
        /// </summary>
        public Item Pick(Vector2 texel)
        {
            Item best = null;
            float bestD = float.MaxValue;
            foreach (var it in items)
            {
                float d = Vector2.Distance(texel, it.center);
                if (!it.queued && !PetOnIt(it) && d <= it.radius && d < bestD) { best = it; bestD = d; }
            }
            return best;
        }

        /// <summary>True when a pet is walking to one of the target's pieces.</summary>
        public bool PetOnIt(Item it)
        {
            if (it == null || trashSys == null) return false;
            foreach (int slot in it.slots) if (trashSys.IsReservedByPet(slot)) return true;
            return false;
        }

        /// <summary>
        /// Trigger: the player tapped a target (errand queued). Claims its pieces for the Player in the TrashSystem, so no
        /// pet picks them (P3-W7). Released when the pieces are cleared or the view is redrawn.
        /// </summary>
        public void ReserveForPlayer(Item it)
        {
            if (it == null || trashSys == null) return;
            foreach (int slot in it.slots) trashSys.TryReserve(slot, TrashClearer.Player);
        }

        /// <summary>
        /// Map texel (bottom-center) where a slot's piece is drawn: its own spot (Pieces) or its pile's spot (Piles).
        /// Pets walk here. False when the view is not built or the slot is out of range.
        /// </summary>
        public bool TrySlotTexel(int slot, out Vector2 texel)
        {
            texel = Vector2.zero;
            if (!built || slotPos == null || slot < 0 || slot >= slotPos.Count) return false;
            if (CurrentStyle == Style.Pieces) { texel = slotPos[slot]; return true; }
            int pile = slot / LayersPerPile;
            if (pilePos == null || pile >= pilePos.Count) return false;
            texel = pilePos[pile];
            return true;
        }

        /// <summary>True once the view has its slot positions (pets wait for it before walking).</summary>
        public bool Built => built;

        // =====================================================================
        // Sync with the TrashSystem
        // =====================================================================

        /// <summary>Redraw everything from the system's slots (targets in flight are dropped; errands skip them).</summary>
        private void Rebuild()
        {
            if (!built) return;
            foreach (var it in items) DestroyItem(it);
            items.Clear();
            trashSys.ReleasePlayerClaims(); // queued targets are gone, errands skip them (pet walks keep their claims)
            for (int slot = 0; slot < trashSys.Capacity; slot++)
                if (trashSys.IsOccupied(slot)) AddSlot(slot);
            RefreshLabel();
            Debug.Log($"{LogTag} drawn: {StyleName(CurrentStyle)}, {items.Count} targets, {trashSys.Count}/{trashSys.Capacity} trash");
        }

        private void HandleGrown(int slot)
        {
            if (!built) return;
            AddSlot(slot);
            RefreshLabel();
        }

        private void HandleCleared(int slot, TrashClearer by)
        {
            if (!built) return;
            var it = items.Find(x => x.slots.Contains(slot));
            if (it != null)
            {
                it.slots.Remove(slot);
                if (it.slots.Count == 0) { DestroyItem(it); items.Remove(it); }
                else it.image.texture = TextureFor(it, it.queued);
            }
            RefreshLabel();
        }

        /// <summary>Trigger: island became full / stopped being full. One HUD toast (D8: everyday events use toasts).</summary>
        private void HandleFullChanged(bool full)
        {
            Debug.Log($"{LogTag} island {(full ? "FULL - exploring paused" : "not full - exploring resumed")}");
            var hud = FindObjectOfType<MainHud>();
            if (hud != null) hud.Toast(full ? "Trash everywhere - exploring paused" : "Exploring resumed");
        }

        private void AddSlot(int slot)
        {
            if (slot < 0 || slot >= slotPos.Count) return;
            if (CurrentStyle == Style.Pieces)
            {
                CreateItem(slotPos[slot], -1, PieceAimRadius).slots.Add(slot);
                return;
            }
            int pile = slot / LayersPerPile;
            if (pile >= pilePos.Count) return;
            var it = items.Find(x => x.pile == pile) ?? CreateItem(pilePos[pile], pile, PileAimRadius);
            it.slots.Add(slot);
            it.image.texture = TextureFor(it, it.queued);
        }

        private Item CreateItem(Vector2 bottomCenter, int pile, float radius)
        {
            float px = TreasureMapView.TexelPx;
            var pos = new Vector2(Mathf.Round(bottomCenter.x), Mathf.Round(bottomCenter.y));
            var tex = pile >= 0 ? pileTex[LayersPerPile] : pieceTex;
            var img = UiFactory.CreatePixelImage(map.MapRect, pile >= 0 ? "Trash pile" : "Trash piece", tex, px,
                Vector2.zero, new Vector2(0.5f, 0f), pos * px);
            img.rectTransform.SetSiblingIndex(0); // under chests, explorer and pet
            var it = new Item { center = pos + new Vector2(0, tex.height / 2f), bottom = pos, radius = radius, pile = pile, image = img };
            items.Add(it);
            return it;
        }

        private void DestroyItem(Item it)
        {
            if (it.image != null) Destroy(it.image.gameObject);
            it.image = null; // MapAimController drops errands whose image is gone
        }

        private Texture2D TextureFor(Item it, bool flash)
        {
            if (it.pile < 0) return flash ? pieceFlash : pieceTex;
            int n = Mathf.Clamp(it.slots.Count, 1, LayersPerPile);
            return flash ? pileFlash[n] : pileTex[n];
        }

        private void RefreshLabel()
        {
            int count = trashSys.Count;
            if (count <= 0)
            {
                if (label != null) Destroy(label.gameObject);
                label = null;
                return;
            }
            if (label == null)
                label = UiFactory.CreateText(map.MapRect, "Trash label", 24, Palette.Main, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -8 * TreasureMapView.TexelPx), new Vector2(480, 32));
            // Trigger: island full (48/48) = exploring paused until one piece is cleared (TrashSystem / IdleCore).
            label.text = trashSys.IsFull ? $"Trash {count}/{trashSys.Capacity} - exploring paused" : $"Trash {count}/{trashSys.Capacity}";
        }

        /// <summary>A pile with n stacked layers, each 3 texels high and 2 narrower than the one below.</summary>
        private static Texture2D DrawPile(int layers, bool flash)
        {
            int w = 11, h = LayersPerPile * 3 + 2; // same height for every layer count so the pile grows in place
            var pc = new PixelCanvas(w, h);
            pc.Clear();
            for (int k = 0; k < layers; k++)
                pc.RectOutline(k, k * 3, w - 2 * k, 3, flash ? Palette.Accent : k == layers - 1 ? Palette.Main : Palette.Secondary);
            pc.Set(w / 2, layers * 3 + 1, flash ? Palette.Accent : Palette.Main); // small top piece
            return pc.ToTexture();
        }

        /// <summary>
        /// Seeded positions (bottom-center texels) on land and clear of chest areas and building plots (P3-W6). If `count` does not fit at
        /// `spacing`, the spacing shrinks by 10% and placement continues, so the full count is always reached.
        /// </summary>
        private List<Vector2> Place(int count, float spacing, int seed)
        {
            var rng = new System.Random(seed);
            var areas = map.AreaRectsTexels();
            var pts = new List<Vector2>();
            int attempts = 0;
            while (pts.Count < count && spacing > 2f)
            {
                var p = new Vector2(20 + (float)rng.NextDouble() * 100, 14 + (float)rng.NextDouble() * 72);
                attempts++;
                if (attempts > 4000) { spacing *= 0.9f; attempts = 0; }
                if (!TreasureMapView.IsOnLand(p, LandInset)) continue;
                bool clear = true;
                foreach (var a in areas)
                    if (p.x > a.xMin - AreaMargin && p.x < a.xMax + AreaMargin && p.y > a.yMin - AreaMargin && p.y < a.yMax + AreaMargin) { clear = false; break; }
                // P3-W6: also keep clear of the building plots and the landmark (piece art is 5 texels wide, 4 high,
                // anchored bottom-center, so the left / right margin is wider).
                foreach (var b in BuildingArt.AllRects)
                    if (p.x > b.xMin - 4f && p.x < b.xMax + 4f && p.y > b.yMin - 5f && p.y < b.yMax + 1f) { clear = false; break; }
                if (!clear) continue;
                foreach (var q in pts) if (Vector2.Distance(p, q) < spacing) { clear = false; break; }
                if (clear) pts.Add(p);
            }
            return pts;
        }
    }
}

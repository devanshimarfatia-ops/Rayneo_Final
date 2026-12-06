using RayneoIdle.GameInput;
using RayneoIdle.Idle;
using UnityEngine;
using UnityEngine.UI;

namespace RayneoIdle.UI
{
    /// <summary>
    /// P3-W6: the Buildings list (GDD 6.3), opened from the Buildings box on the map's sidebar (aim + tap). Not a toolbar
    /// tool: PanelHost opens it with OpenBuildings().
    ///
    /// Shows the current age's list: the three buildings in plot order (name, bonus, price or "built", what it replaces)
    /// and the landmark that leads to the next age (none in the last age), plus the bonuses now in effect.
    ///
    /// Input (RayNeo spec): swipe forward / back or up / down = move the focus, tap = buy the focused row,
    /// double tap = close.
    /// Triggers:
    /// - Tap on a building row: BuildingSystem.TryBuyBuilding (too few coins / already built = short message in the
    ///   detail line). PanelHost toasts a purchase.
    /// - Tap on the landmark row: BuildingSystem.TryBuyLandmark (locked until the 3 buildings of the age are built:
    ///   the row shows "locked" and the detail line "Build all 3 buildings first (n/3)"); PanelHost then closes this panel and shows the
    ///   System line for the new age.
    /// </summary>
    public class BuildingsPanel : PanelBase
    {
        public override string Name => "Buildings";
        public override string Hint => "Swipe: choose   Tap: build   Double tap: back";

        private Text title, detail, bonuses;
        private readonly Row[] rows = new Row[4];
        private int focus;
        private string message;
        private float messageUntil;

        private BuildingSystem B => session.Buildings;
        private int ItemCount => B.IsLastAge ? IdleCore.PlotCount : IdleCore.PlotCount + 1;

        /// <summary>Focused row (tests): 0..2 buildings, 3 landmark.</summary>
        public int Focus { get => focus; set { focus = Mathf.Clamp(value, 0, ItemCount - 1); Refresh(); } }

        /// <summary>Row texts joined with "|" (tests / snapshots).</summary>
        public string RowsForTest
        {
            get
            {
                var parts = new System.Collections.Generic.List<string>();
                foreach (var r in rows) if (!string.IsNullOrEmpty(r.text.text)) parts.Add(r.text.text);
                return string.Join("|", parts);
            }
        }

        public string TitleForTest => title.text;

        protected override void Build()
        {
            title = Title("");
            for (int i = 0; i < rows.Length; i++) rows[i] = CreateRow(i);
            float w = PanelSize.x - 2 * Pad;
            detail = UiFactory.CreateText(root, "Detail", UiFactory.AuxFont, Palette.Secondary, TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(Pad, -Pad - 48 - 4 * RowHeight - 14), new Vector2(w, 26));
            bonuses = UiFactory.CreateText(root, "Bonuses", UiFactory.AuxFont, Palette.Main, TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(Pad, -Pad - 48 - 4 * RowHeight - 44), new Vector2(w, 26));
        }

        public override void Open()
        {
            focus = FirstOpenRow();
            message = null;
            base.Open();
        }

        /// <summary>First row still to buy (the natural next step), else the landmark.</summary>
        private int FirstOpenRow()
        {
            for (int p = 0; p < IdleCore.PlotCount; p++) if (!B.IsBuilt(p)) return p;
            return Mathf.Min(IdleCore.PlotCount, ItemCount - 1);
        }

        public override void Tick()
        {
            if (message != null && Time.unscaledTime >= messageUntil) { message = null; Refresh(); }
            else RefreshColors();
        }

        public override void Refresh()
        {
            if (root == null) return;
            var b = B;
            focus = Mathf.Clamp(focus, 0, ItemCount - 1);
            title.text = $"{b.AgeName}  -  Buildings";
            string price = UpgradeSidebar.PriceText(b.BuildingCost);
            for (int p = 0; p < IdleCore.PlotCount; p++)
            {
                string name = BuildingSystem.BuildingName(b.Age, p);
                string bonus = $"{BuildingSystem.BonusText(b.BuildingBonus)} {BuildingSystem.PlotBonusLabels[p]}";
                rows[p].Set($"{name}  {bonus}  {(b.IsBuilt(p) ? "built" : price)}", focus == p, RowColor(p));
            }
            if (b.IsLastAge) rows[3].Hide();
            // Locked landmark (fewer than 3 buildings this age): "locked" instead of the price, the detail line says why.
            else rows[3].Set($"Landmark: {b.NextLandmarkName}  {(b.LandmarkUnlocked ? UpgradeSidebar.PriceText(b.NextLandmarkCost) : "locked")}",
                focus == 3, RowColor(3));
            detail.text = message ?? DetailFor(focus);
            detail.color = message != null ? (Color)Palette.Main : Palette.Secondary;
            var core = session.Core;
            bonuses.text = $"Now: coins {BuildingSystem.BonusText(core.PassiveBonus)}   chests {BuildingSystem.BonusText(core.ExplorationBonus)}   work {BuildingSystem.BonusText(core.WorkBonus)}";
        }

        /// <summary>Row color when not focused: main if it can be bought now, secondary if built / too dear.</summary>
        private Color RowColor(int item)
        {
            var b = B;
            if (item < IdleCore.PlotCount) return b.CanBuyBuilding(item) ? (Color)Palette.Main : Palette.Secondary;
            return b.CanBuyLandmark ? (Color)Palette.Main : Palette.Secondary;
        }

        private int[] lastColors = { -1, -1, -1, -1 };

        /// <summary>Coins change while the list is open: recolor rows when affordability flips.</summary>
        private void RefreshColors()
        {
            var b = B;
            for (int i = 0; i < ItemCount; i++)
            {
                int c = (i < IdleCore.PlotCount ? b.CanBuyBuilding(i) : b.CanBuyLandmark) ? 1 : 0;
                if (c != lastColors[i]) { lastColors[i] = c; Refresh(); return; }
            }
        }

        private string DetailFor(int item)
        {
            var b = B;
            if (item >= IdleCore.PlotCount && !b.LandmarkUnlocked)
                return $"Build all 3 buildings first ({b.BuiltThisAge}/{IdleCore.PlotCount})";
            if (item >= IdleCore.PlotCount)
                return $"Moves the island to the {BuildingSystem.NameOfAge(b.Age + 1)}";
            if (b.IsBuilt(item)) return "Built";
            int old = b.PlotAge(item);
            return old >= 0
                ? $"Replaces {BuildingSystem.BuildingName(old, item)} ({BuildingSystem.BonusText(session.Config.BuildingBonus(old))})"
                : $"Plot {item + 1} on the island";
        }

        protected override void OnAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.Up:
                case GameAction.Prev:
                    focus = Mathf.Max(0, focus - 1);
                    message = null;
                    Refresh();
                    break;
                case GameAction.Down:
                case GameAction.Next:
                    focus = Mathf.Min(ItemCount - 1, focus + 1);
                    message = null;
                    Refresh();
                    break;
                case GameAction.Confirm:
                    BuyFocused();
                    break;
            }
        }

        /// <summary>Trigger: tap on the focused row. Also used by tests.</summary>
        public BuildingSystem.BuyResult BuyFocused()
        {
            var b = B;
            BuildingSystem.BuyResult r;
            double cost;
            if (focus < IdleCore.PlotCount) { cost = b.BuildingCost; r = b.TryBuyBuilding(focus); }
            else { cost = b.NextLandmarkCost; r = b.TryBuyLandmark(); } // on success PanelHost closes this panel
            Debug.Log($"[BuildingsPanel] buy row {focus}: {r}");
            if (!IsOpen) return r;
            if (r == BuildingSystem.BuyResult.TooFewCoins) ShowMessage($"Need {UpgradeSidebar.PriceText(cost)} coins");
            else if (r == BuildingSystem.BuyResult.AlreadyBuilt) ShowMessage("Already built");
            else if (r == BuildingSystem.BuyResult.Locked) ShowMessage($"Locked: build all 3 first ({b.BuiltThisAge}/{IdleCore.PlotCount})");
            else if (r == BuildingSystem.BuyResult.Bought) { focus = FirstOpenRow(); Refresh(); }
            return r;
        }

        private void ShowMessage(string text)
        {
            message = text;
            messageUntil = Time.unscaledTime + 2f;
            Refresh();
        }
    }
}

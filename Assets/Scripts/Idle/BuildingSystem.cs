using System;

namespace RayneoIdle.Idle
{
    /// <summary>
    /// P3-W6 buildings and ages (GDD 6.3, Prototype 3 Scope P3-D5 / P3-D6). Plain C#, no Unity.
    ///
    /// Rules:
    /// - Five ages: Wilderness, Stone, Iron, Gunpowder, Cyber-Interstellar (IdleState.age 0..4).
    /// - Each age has three buildings on fixed plots. Plot 1 = passive coins, plot 2 = exploration (chests found),
    ///   plot 3 = real-work coins (to-dos and Pomodoro), the same kind in every age. Bonus and price per age come from
    ///   IdleConfig (buildingBonuses +5 / 8 / 10 / 12 / 15 %, buildingCosts 500 / 2,500 / 3,500 / 5,000 / 8,000).
    /// - Only the current age's buildings can be bought (they unlock with the landmark). A new age's building replaces
    ///   the old one on its plot, and its bonus replaces the old bonus; bonuses rise with the age, so a building never
    ///   lowers a bonus. Buildings of an earlier age keep standing (and paying) until they are replaced.
    /// - The landmark of the current age (landmarkCosts 8,000 / 30,000 / 45,000 / 70,000) moves the island to the
    ///   next age. It stays locked until all three buildings of the current age are built (Yaxin's review decision
    ///   2026-12-06; GDD 6.3 update pending in the design session).
    /// - The bonuses themselves are applied by IdleCore (CoinsPerHour, ChestDiscoveryHours, RewardTodo, RewardPomodoro).
    ///
    /// State lives in IdleState (age, plots), so saves, Reset and slot switches need nothing extra.
    /// Names are placeholders until the final building list (open question W6).
    /// </summary>
    public class BuildingSystem
    {
        public static readonly string[] AgeNames =
            { "Wilderness Age", "Stone Age", "Iron Age", "Gunpowder Age", "Cyber-Interstellar Age" };

        /// <summary>Building names [age, plot]: plot 1 passive coins, plot 2 exploration, plot 3 real-work coins.</summary>
        public static readonly string[,] BuildingNames =
        {
            { "Campfire", "Lookout Tree", "Shelter" },
            { "Stone Hearth", "Cairn Lookout", "Stone Hut" },
            { "Forge", "Watchtower", "Workshop" },
            { "Windmill", "Signal Tower", "Guild Hall" },
            { "Fusion Core", "Star Beacon", "Data Office" },
        };

        /// <summary>Landmark names, index = the age it moves the island INTO (0 = none: Wilderness has no landmark).</summary>
        public static readonly string[] LandmarkNames =
            { "", "Stone Circle", "Bell Tower", "Fortress Gate", "Launch Spire" };

        /// <summary>What a plot's bonus does, short (lists, toasts).</summary>
        public static readonly string[] PlotBonusLabels = { "coins/h", "chests", "work coins" };

        public enum BuyResult { Bought, TooFewCoins, AlreadyBuilt, LastAge, Locked, Invalid }

        private readonly IdleCore core;

        /// <summary>(plot, age of the new building) after a building was bought.</summary>
        public event Action<int, int> OnBuildingBought;
        /// <summary>(new age) after a landmark moved the island into the next age.</summary>
        public event Action<int> OnAgeChanged;

        public BuildingSystem(IdleCore core)
        {
            this.core = core ?? throw new ArgumentNullException(nameof(core));
        }

        private IdleState State => core.State;
        private IdleConfig Config => core.Config;

        public int Age => Math.Max(0, Math.Min(State.age, Config.AgeCount - 1));
        public bool IsLastAge => Age >= Config.AgeCount - 1;
        public string AgeName => NameOfAge(Age);
        public static string NameOfAge(int age) => age >= 0 && age < AgeNames.Length ? AgeNames[age] : $"Age {age + 1}";

        public static string BuildingName(int age, int plot) =>
            age >= 0 && age < BuildingNames.GetLength(0) && plot >= 0 && plot < 3 ? BuildingNames[age, plot] : "";

        /// <summary>Name of the landmark that leaves the current age ("" in the last age).</summary>
        public string NextLandmarkName => IsLastAge ? "" : LandmarkNames[Math.Min(Age + 1, LandmarkNames.Length - 1)];
        /// <summary>Price of the landmark that leaves the current age (+infinity in the last age).</summary>
        public double NextLandmarkCost => Config.LandmarkCost(Age);

        /// <summary>Age of the building on a plot, -1 = empty.</summary>
        public int PlotAge(int plot) => core.PlotAge(plot);

        /// <summary>True when the current age's building stands on the plot.</summary>
        public bool IsBuilt(int plot) => PlotAge(plot) >= Age;

        public int BuiltThisAge
        {
            get { int n = 0; for (int p = 0; p < IdleCore.PlotCount; p++) if (IsBuilt(p)) n++; return n; }
        }

        public double BuildingCost => Config.BuildingCost(Age);
        public double BuildingBonus => Config.BuildingBonus(Age);

        public bool CanBuyBuilding(int plot) => plot >= 0 && plot < IdleCore.PlotCount && !IsBuilt(plot) && State.coins >= BuildingCost;
        /// <summary>
        /// Landmark lock (review decision 2026-12-06): the current age's landmark unlocks only when all
        /// IdleCore.PlotCount (3) buildings of the current age stand. False in the last age (no landmark).
        /// </summary>
        public bool LandmarkUnlocked => !IsLastAge && BuiltThisAge >= IdleCore.PlotCount;

        public bool CanBuyLandmark => LandmarkUnlocked && State.coins >= NextLandmarkCost;

        /// <summary>True if anything in the current Buildings list can be bought now (Buildings box drawn "affordable").</summary>
        public bool AnythingAffordable
        {
            get
            {
                for (int p = 0; p < IdleCore.PlotCount; p++) if (CanBuyBuilding(p)) return true;
                return CanBuyLandmark;
            }
        }

        /// <summary>
        /// Price of the next thing in list order (first unbuilt building, else the landmark); +infinity when nothing is
        /// left (last age, all built). Shown on the Buildings box.
        /// </summary>
        public double NextPrice
        {
            get
            {
                for (int p = 0; p < IdleCore.PlotCount; p++) if (!IsBuilt(p)) return BuildingCost;
                return NextLandmarkCost;
            }
        }

        /// <summary>
        /// Trigger: the player picks a building row in the Buildings list and taps (or a test). Spends the current age's
        /// building price and puts the current age's building on the plot, replacing an older one.
        /// </summary>
        public BuyResult TryBuyBuilding(int plot)
        {
            if (plot < 0 || plot >= IdleCore.PlotCount) return BuyResult.Invalid;
            if (IsBuilt(plot)) return BuyResult.AlreadyBuilt;
            if (!core.TrySpend(BuildingCost)) return BuyResult.TooFewCoins;
            EnsurePlots();
            State.plots[plot] = Age + 1;
            OnBuildingBought?.Invoke(plot, Age);
            return BuyResult.Bought;
        }

        /// <summary>
        /// Trigger: the player picks the landmark row in the Buildings list and taps (or a test). Spends the landmark
        /// price and moves the island into the next age (its buildings unlock; built plots keep their bonus).
        /// </summary>
        public BuyResult TryBuyLandmark()
        {
            if (IsLastAge) return BuyResult.LastAge;
            // Lock: fewer than 3 buildings of the current age built -> refused, no coins spent.
            if (!LandmarkUnlocked) return BuyResult.Locked;
            if (!core.TrySpend(NextLandmarkCost)) return BuyResult.TooFewCoins;
            State.age = Age + 1;
            OnAgeChanged?.Invoke(State.age);
            return BuyResult.Bought;
        }

        /// <summary>The System line for an age change (GDD Appendix C: "The island entered the Iron Age. And yours?").</summary>
        public static string AgeChangeLine(int age) => $"The island entered the {NameOfAge(age)}. And yours?";

        /// <summary>Old saves / a state built in code may have no or a short plots array.</summary>
        private void EnsurePlots()
        {
            if (State.plots != null && State.plots.Length >= IdleCore.PlotCount) return;
            var p = new int[IdleCore.PlotCount];
            if (State.plots != null) Array.Copy(State.plots, p, Math.Min(State.plots.Length, p.Length));
            State.plots = p;
        }

        /// <summary>Bonus text: "+5%".</summary>
        public static string BonusText(double bonus) => $"+{Math.Round(bonus * 100):0}%";
    }
}

using System.Collections.Generic;
using RayneoIdle.UI;

namespace RayneoIdle.Onboarding
{
    /// <summary>One System page: one short line of subtitles under the face (GDD 9.5, Prototype 3 Scope P3.8).</summary>
    public class SystemLine
    {
        /// <summary>Stable key, also the voice clip name ("op04" -> Resources/SystemVoice/op04.wav). Never reuse an id for
        /// another line; after changing a line's text, regenerate its clip with the voice tool.</summary>
        public string id;
        public SystemFace face;
        /// <summary>Face shown for a single frame when the page opens, before <see cref="face"/>. Null = none.</summary>
        public SystemFace? flash;
        /// <summary>Shown to the player.</summary>
        public string text;
        /// <summary>What happens on this page (developer note from P3.8, never shown).</summary>
        public string note;

        /// <summary>Kaomoji as written in the script (the build draws the face as pixel art, P3-R1).</summary>
        public string Kaomoji => (flash.HasValue ? SystemFaces.Kaomoji(flash.Value) + " → " : "") + SystemFaces.Kaomoji(face);
    }

    /// <summary>
    /// All lines of the System-led onboarding in one table (P3-W4: "kept in one text table so they can change and be
    /// voiced later"). Source: Prototype 3 Scope P3.8, English version 2 (December 2, 2026); where the older
    /// System_Onboarding_Script.en.md differs, P3.8 wins. The order here is the order the player meets them;
    /// OnboardingController asks for lines by id. Change a line's text here only; add new lines with new ids.
    /// Hint lines (ids "hint.*") are short UI help under the frame, not the System's voice.
    /// </summary>
    public static class SystemLines
    {
        private static SystemLine L(string id, SystemFace face, string text, string note = "", SystemFace? flash = null) =>
            new SystemLine { id = id, face = face, text = text, note = note, flash = flash };

        public static readonly SystemLine[] All =
        {
            // ---- Opening (P3.8 lines 1-15) ----
            L("op01", SystemFace.Neutral, "Host?! Host! You're finally awake!!", "Only this line of subtitles is in view (no frame)"),
            L("op02", SystemFace.Cry, "Sniff... The last sign of life I detected was a seagull perched on a terminal.", "The frame appears"),
            L("op03", SystemFace.Pro, "Ahem. Connection established. Welcome, Host. I'm the System still running on this island."),
            L("op04", SystemFace.Look, "Look to your right, Host.", "The frame leads the head turn; the map draws itself"),
            L("op05", SystemFace.Excited, "It must be fate that brought you here!", "The Player sits up among the ruins"),
            L("op06", SystemFace.Cry, "This is so wonderful... sniff..."),
            L("op07", SystemFace.Pro, "Ahem. Right. Back to business. I'm glad you're here, Host."),
            L("op08", SystemFace.Neutral, "There was once a city right here.", "A dashed outline of old buildings, then it fades"),
            L("op09", SystemFace.Neutral, "Then came the catastrophe."),
            L("op10", SystemFace.Neutral, "These ruins are all that's left."),
            L("op11", SystemFace.Worried, "No one's taken care of this place in a long, long time..."),
            L("op12", SystemFace.Shock, "Yikes. There's trash everywhere!", "48 pieces of trash cover the island"),
            L("op13", SystemFace.Happy, "Now that you're here, maybe we can rebuild."),
            L("op14", SystemFace.Neutral, "What it becomes is up to you.", "A dashed skyline flashes above the island"),
            L("op15", SystemFace.Think, "But first, we need to clear some space. Let's start with the three pieces next to you. Which one first, Host?",
                "Three pieces light up; the reticle appears"),

            // ---- Clear trash ----
            L("ct01", SystemFace.Happy, "Oh! There were 5 coins in that trash!", "After the first piece; the coins appear"),
            L("ct02", SystemFace.Happy, "Look! We've cleared some space.", "After the third piece; a dashed \"?\" area appears"),
            L("ct03", SystemFace.Neutral, "Trash builds up over time, even while you're away."),
            L("ct04", SystemFace.Neutral, "Save up enough coins, and a pet can help clean up."),

            // ---- Explore and find a chest ----
            L("ex01", SystemFace.Think, "Looks like something's buried here. Tap to explore.", "The progress bar appears"),
            L("ex02", SystemFace.Think, "Oh! A sealed chest from the old city!"),
            L("ex03", SystemFace.Worried, "The people who lived here... who were they? Where did they go...? Big chunks of my records are missing."),
            L("ex04", SystemFace.Neutral, "...Ahem. Anyway.", "The cat face shows for one frame", SystemFace.Cat),
            L("ex05", SystemFace.Excited, "Let's see what's inside! Look at it and tap.", "Coins, a card and a pack"),

            // ---- Open the pack ----
            L("pk01", SystemFace.Happy, "Let's open that pack, too!", "Four new cards and one duplicate"),
            L("pk02", SystemFace.Neutral, "Records left behind by the old city. New ones go into your Discovery Archive.", "The Collection icon appears"),
            L("pk03", SystemFace.Think, "You already have this one."),
            L("pk04", SystemFace.Neutral, "Duplicates turn into coins."),
            // Device test 1 (Yaxin 2026-12-06): the Collection is not opened for the player; the System asks for it.
            L("pk04a", SystemFace.Happy, "Let's take a look. Open the Collection in the toolbar below.",
                "Waits until the player opens the Collection from the toolbar (icon blinks, arrow above it)"),
            // Device test 2 (Yaxin 2026-12-06): the Collection opens on its overview; the player picks a box.
            L("pk04b", SystemFace.Neutral, "Records come in three kinds. Pick one to look inside.",
                "Waits on the overview (Common / Treasured / Special) until the player opens a rarity page"),
            L("pk05", SystemFace.Neutral, "The gray silhouettes show what you haven't found yet.", "On the rarity page the player opened"),
            L("pk06", SystemFace.Neutral, "Double-tap to go back."),

            // ---- First upgrade ----
            L("up01", SystemFace.Think, "You've got enough coins now. Check the right side of the map.", "The sidebar appears"),
            L("up02", SystemFace.Neutral, "This one adds coins to every search. Look at it and tap."),
            L("up03", SystemFace.Neutral, "Ready for your first upgrade?", "Waits for the coin rate purchase (one tap buys)"),
            L("up04", SystemFace.Happy, "Feel free to try the other two later."),
            L("up05", SystemFace.Neutral, "The island's still in the Wilderness Age.", "The Buildings box appears"),
            L("up06", SystemFace.Think, "You can buy buildings here. Each one helps in its own way."),
            L("up07", SystemFace.Think, "Build a landmark, and the island moves into the next age."),

            // ---- Work zone ----
            L("wz01", SystemFace.Happy, "There are more chests buried down there. We'll dig them up eventually!"),
            L("wz02", SystemFace.Neutral, "Now look straight ahead, Host."),
            L("wz03", SystemFace.Neutral, "Let's set something up in your world, too."),
            // Device test 1 (Yaxin 2026-12-06): Anchors is opened from the toolbar too, not opened for the player.
            L("wz04a", SystemFace.Neutral, "Open Anchors in the toolbar below.",
                "The Anchors icon appears; waits until the player opens Anchors (icon blinks, arrow above it)"),
            L("wz04", SystemFace.Think, "What do you usually do in this spot?", "The name list for anchor 1 is open"),
            L("wz05", SystemFace.Neutral, "Swipe to choose, tap to confirm."),
            L("wz06", SystemFace.Neutral, "Stay right there and tap to save this spot."),
            L("wz07", SystemFace.Happy, "Saved! Whenever you come back here, your to-dos for this spot will be waiting."),
            // Device test 1 (Yaxin 2026-12-06): teach the double tap after the first anchor; waits until Anchors is closed.
            L("wz08", SystemFace.Neutral, "Double-tap to go back.", "Waits until the Anchors panel is closed"),

            // ---- To-do ----
            L("td01", SystemFace.Neutral, "Tell me one thing you want to get done here today.", "Page; nothing opens yet"),
            // Device test 2 (Yaxin 2026-12-06): the player opens To-do and taps the add row; only then does voice start.
            L("td01a", SystemFace.Neutral, "Open To-do in the toolbar below.",
                "Waits until the player opens To-do from the toolbar (icon blinks, arrow above it)"),
            L("td01b", SystemFace.Happy, "Tap New to-do and say it.",
                "Waits until a to-do comes back from the system voice screen (opened by the player's tap)"),
            L("td02", SystemFace.Worried, "Sorry, I didn't catch that. Pick one of your existing to-dos instead.", "Only without network or when voice fails"),
            L("td03", SystemFace.Happy, "Got it!", "The clock and the to-do appear at the upper left"),
            L("td04", SystemFace.Happy, "When you finish it, tap it. The island earns coins too."),

            // ---- Toolbar ----
            L("tb01", SystemFace.Neutral, "Your tools are along the bottom. Swipe through them.", "Profile and Settings appear"),
            L("tb02", SystemFace.Happy, "Visit Profile to change your look and adopt pets."),
            L("tb03", SystemFace.Neutral, "You can adjust the map distance in Settings."),

            // ---- Pomodoro ----
            L("pm01", SystemFace.Neutral, "One last tool: the Pomodoro timer.", "The Pomodoro icon appears"),
            L("pm02", SystemFace.Neutral, "Focus for 25 minutes, then take a 5-minute break. The island counts every minute you focus."),
            L("pm03", SystemFace.Neutral, "If you stop before 30%, that session won't count."),
            L("pm04", SystemFace.Neutral, "Start one whenever you're ready."),

            // ---- End ----
            L("en01", SystemFace.Neutral, "Looks like that's everything. Go do your thing, Host."),
            L("en02", SystemFace.Happy, "Meanwhile, life on the island goes on.", "The frame folds away; the full HUD is in place"),

            // ---- Resume (P3-D7) ----
            L("rs01", SystemFace.Neutral, "Welcome back! Let's pick up where we left off."),

            // ---- Skip prompt (P3-D7: double tap with no panel open) ----
            L("sk01", SystemFace.Think, "Skip tutorial?"),

            // ---- Hints under the frame (UI help, not the System's voice) ----
            L("hint.tap", SystemFace.Neutral, "Tap to continue"),
            L("hint.skip", SystemFace.Neutral, "Tap: skip   Swipe: stay"),
            L("hint.trash", SystemFace.Neutral, "Aim at a piece and tap"),
            L("hint.trashLeft", SystemFace.Neutral, "{0} more"),
            L("hint.lookRight", SystemFace.Neutral, "Turn right"),
            L("hint.lookAhead", SystemFace.Neutral, "Turn back to face forward"),
            L("hint.swipe", SystemFace.Neutral, "Swipe forward or back"),
            L("hint.toolSwipe", SystemFace.Neutral, "Swipe to {0}"),
            L("hint.toolTap", SystemFace.Neutral, "Tap to open"),
            L("hint.backAgain", SystemFace.Neutral, "Double-tap again"),
            L("hint.closePanel", SystemFace.Neutral, "Double-tap to close"),
            L("hint.boxSwipe", SystemFace.Neutral, "Swipe to a box"),
            L("hint.boxTap", SystemFace.Neutral, "Tap to open"),
            L("hint.todoSwipe", SystemFace.Neutral, "Swipe to New to-do"),
            L("hint.todoTap", SystemFace.Neutral, "Tap to add"),
        };

        private static Dictionary<string, SystemLine> byId;

        /// <summary>Line by id. Unknown ids return a visible placeholder (and the controller logs it).</summary>
        public static SystemLine Get(string id)
        {
            if (byId == null)
            {
                byId = new Dictionary<string, SystemLine>();
                foreach (var l in All) byId[l.id] = l;
            }
            return byId.TryGetValue(id, out var line) ? line : L(id, SystemFace.Neutral, $"<{id}>");
        }

        /// <summary>Text of a line (hint lines may hold one {0} placeholder).</summary>
        public static string Text(string id, params object[] args) =>
            args != null && args.Length > 0 ? string.Format(Get(id).text, args) : Get(id).text;
    }
}

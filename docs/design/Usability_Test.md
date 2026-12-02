# Usability Test: Notion To-Do Integration

> Markdown copy of the Usability Test tab of the master Google Doc (GDD v2.0, December 2, 2026):
> https://docs.google.com/document/d/1M0-JiutaV7crka1j7X2FPgBEb-IcvrzbYqLmHxaefw4

Status: implemented in code; not yet verified on the glasses. The features below are on branch `Devanshi_prototype` (two commits on December 1, 2026: "nameUI + priority" and "Notion_intergation"). Every item in Devanshi's report has a matching implementation in the code. The branch has no device log or test record, so a run on the RayNeo X3 Pro still has to be confirmed with Devanshi.

## Question

Can the game use Notion as its to-do source, so players keep their tasks in a tool they already use instead of a second list?

## Result so far

Feasible in code. The game reads, writes and caches Notion tasks without blocking a frame, and the rest of the to-do system (zones, priorities, rewards, focus mode) works with them. Device test pending.

## 1. Reading and syncing

- The game reads the player's Notion to-do database over Wi-Fi. The integration token sits on the glasses in `notion.json` (copied with adb); in the editor it is `notion.local.json`, which git ignores.
- Tasks added in Notion appear in the game marked [N]. The game checks about every 60 seconds and whenever the To-do panel opens.
- Finishing a task in the game ticks Done in Notion.
- A task's Notion Zone puts it under the matching anchor.
- Without internet, the last list stays available from a cache.

## 2. Voice to-dos go to Notion

- A to-do added by voice is copied into Notion, shown once in the game and removed from the RayNeo To-do app.
- A to-do added offline is uploaded after the next successful sync.

## 3. Priority

- High, Normal or Low, set in Notion or in the game by swiping sideways on a task; the change syncs back to Notion.
- The list sorts High first.
- Colors instead of symbols: amber High, cyan Normal, gray Low.
- Coins by priority: High ×2 for the first 3 a day, Low ×0.5. The To-do panel title shows the High bonuses left today.

## 4. Focus mode

- Swipe down on the main HUD: the toolbar slides away and up to 5 to-dos move to the upper left.
- Swipe sideways to select, tap to finish, swipe up (or double tap) to go back.
- It turns on when a Pomodoro focus starts and off when the break begins.
- A small "Focus" chevron at the bottom left is the cue; it turns green during a Pomodoro focus.
- In the Pomodoro panel, swipe down for a timer-only view with just the large countdown at the top. Tap to start, pause or resume; swipe up to return to the panel.

## 5. Start screen

- The start screen shows "Isle Do" with the tagline "Finish real to-dos, grow your island".

## To check on the glasses

- Sync delay: does a task added in Notion show up soon enough (about 60 s)?
- Offline: after a restart without internet, is the cached list right, and do offline voice to-dos upload later?
- Readability: can testers tell amber, cyan and gray apart on the waveguide display?
- Focus mode: do testers find the swipe down without being told?

## Open questions

- Name: the start screen says "Isle Do"; the GDD name is Meanwhile.
- Amber is not in the RayNeo palette (cyan, green, purple; red only for warnings).
- Priority coins are not in Economy.xlsx yet; they change the utility share that two Long Run checks watch.
- Voice to-dos are removed from the system To-do app, while GDD 5.4 says the two stay in sync.
- The Notion token is stored as plain text on the glasses: swap in a test token before lending the glasses to testers.

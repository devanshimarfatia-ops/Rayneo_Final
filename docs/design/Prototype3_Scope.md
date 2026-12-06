# Prototype 3 Scope — The Build Catches Up with GDD 2.0

Status: planned, updated based on GDD 2.0 (December 2026, branch Yaxin-Mu/Prototype-3). Prototype 2 is complete (Prototype 2 Scope tab); its open work continues here. Full-game rules live in the GDD tab. This tab only says what Prototype 3 builds and how we check it. Numbers come from Economy.xlsx (v2). Task assignment and dates are in Trello and the Roadmap (GDD 14).

## P3.1 Goal

Bring the build up to the design in GDD 2.0. The player starts in the world of Meanwhile: the System leads the whole onboarding, the island is covered in trash that keeps coming back, upgrades sit on the map and coins move the island through its ages. At the end, the whole loop is playable on the glasses, from the first line of the opening to the first age change.

## P3.2 Starting point

Built in the MVP and Prototype 2:

- Idle core, offline settlement, saves, Reset and Demo Mode.
- Island map with chests, cards, blind packs and the Discovery Archive.
- Work zones and zone to-dos, the Pomodoro timer and its rules.
- Map pointer (reticle, highlight, tap at finger-down).
- Trash on the map (display, errands, coins); map size and trash style settings; panels stay open while the map is in view.
- The old onboarding (main flow, swipe feedback, name-first zones). Prototype 3 replaces it.

## P3.3 Scope

| System | In Prototype 3 | Later | Status |
|---|---|---|---|
| World and opening | The Player wakes up among the ruins (GDD 3, 4.1): one line of subtitles, then the System's frame; the frame leads the head turn; the map draws itself; the Player sits up; the old city flashes as a dashed outline; 48 pieces of trash cover the island | Final art for the opening (S-W3) | Open |
| The System | Pixel-art face in a square frame (the line table keeps the kaomoji as data) with subtitles under it, one short line per page; faces change with its mood; the cat face shows for one frame once; tap turns the page | AI voice (Semester 2); System Memory, age and monument lines and the final reveal (Semester 2) | Open |
| Onboarding | The GDD 9.5 order: opening, clear 3 pieces of trash, search the empty ground, tutorial chest, blind pack, first upgrade on the map, then work zone, to-do, toolbar, Pomodoro. The HUD starts empty and each part appears when it is taught | Replay the tutorial | Open |
| Dialogue | The opening and tutorial lines in P3.8, kept in one text table so they can change and be voiced later | Chinese lines | Open |
| Trash | Regrowth one piece per 30 min, also offline; 48 = full; a full island pauses exploring; saved; cleared by Reset | Trash types | Open |
| Upgrades on the map | The map's right sidebar: coin rate, exploration and luck, one square box each with its price; one tap buys a level; no level cap (GDD 6.2); a fourth box, Pet, once a pet is owned. Profile keeps Look and the choice of pet | — | Open |
| Exploration and chests | Manual exploration first (a tap on a "?" or on empty land sends the Player), auto exploration as a permanent bar on the map's right side (unlocked once, then on / off), chest contents shift from coins to cards with luck | Exploration routes | Open |
| Buildings and ages | Three buildings per age on fixed plots and the landmark (unlocked after the age's three buildings), bought from the Buildings box at the bottom of the sidebar (GDD 6.3); a new age's building replaces the old one; the System announces the new age in one line | Final art for every age (S-W3) | Open |
| Pets | One pet at a time (chosen in Profile), every pet 1,500; it clears trash on its own while the app is open and sleeps offline; its level, the fourth sidebar box, makes it clear more pieces per round | Different pet abilities | Open |
| HUD clock | HH:mm at the upper left beside the coins | Clock styles | Open |
| Pomodoro | As built in Prototype 2; checked on the glasses | Rest reminder (GDD 9.6) | Device test open |

## P3.4 Decisions

These rules come from GDD 2.0. They are listed here so the build follows them.

| # | Decision | Rule |
|---|---|---|
| P3-D1 | Who teaches | The System leads the whole onboarding. The island comes first, then the tools in the room. |
| P3-D2 | The HUD appears step by step | The coins appear with the first piece of trash, the progress bar with the first search, the sidebar with the first upgrade and the toolbar icons one by one. |
| P3-D3 | The tutorial pays for the first upgrade | The tutorial chest and the fixed duplicate in the tutorial pack (4 new cards, 1 duplicate) give at least 500 coins, the price of coin rate level 1. |
| P3-D4 | Trash at the start | The island starts with 48 pieces. Exploring resumes after the first 3 are cleared. The trash is never explained: it keeps turning up in the ruins (no tide). |
| P3-D5 | Upgrades and buildings stay apart | Upgrades belong to the Player and sit in the sidebar boxes. Buildings and ages are a separate system in the Buildings box. |
| P3-D6 | One bonus per plot | Plot 1 passive coins, plot 2 exploration, plot 3 real-work coins in every age. A new building never takes a bonus away. |
| P3-D7 | Skip and resume | With no panel open, a double tap asks "Skip tutorial?" and a tap confirms. With a panel open, a double tap only closes the panel. The current step is saved, and the System welcomes the player back at the same step. |
| P3-D8 | The System speaks rarely | After the onboarding the System appears only at key story moments. Everyday events use HUD toasts. |

## P3.5 Work breakdown

Size: S ≤ 1 day, M 2–3 days, L 4+ days (one person). P3-W1, P3-W3, P3-W5 and P3-W7 continue Prototype 2 work (P-W5, P-W9, P-W7, P-W8).

| # | Work | Content | Size | Status |
|---|---|---|---|---|
| P3-W1 | Trash system | Regrowth incl. offline settlement, save, pause exploring when full, clear on Reset | M | Open |
| P3-W2 | Map sidebar upgrades | Three upgrade boxes with prices on the map (a fourth, Pet, once a pet is owned), one tap buys, no level cap; Profile keeps Look and the choice of pet | M | Open |
| P3-W3 | HUD clock | HH:mm beside the coins | S | Open |
| P3-W4 | System-led onboarding | System frame and faces, line table, opening scene, head-turn guide, HUD parts step by step, fixed tutorial chest and pack, skip and resume; replaces the old onboarding and the Prototype 2 trash step (P-W6) | L | Open |
| P3-W5 | Manual + auto exploration | Tap to explore (a "?" or empty land), auto exploration bar (unlock once, then on / off), chest contents shift | L | Open |
| P3-W6 | Buildings and ages | Buildings box, three plots, landmarks 8,000 / 30,000 / 45,000 / 70,000 unlocked after the age's three buildings, building replacement, age announcement | L | Open |
| P3-W7 | Pets pick up trash | One pet along (chosen in Profile), one price for all pets; the pet clears trash while the app is open (it sleeps offline); pet level box on the sidebar | M | Open |

## P3.6 Acceptance (device)

1. After Reset, the opening plays from its first line; the player turns right when the frame leads, and the Player sits up among 48 pieces of trash.
2. A first-time player finishes the onboarding without help; each HUD part appears at its step. Skip and resume work.
3. At the end of the island part of the onboarding the player can afford the first coin-rate upgrade and buys it on the sidebar.
4. Leave the app for 24 h (or Demo "Skip 8 h" three times): the map shows 48 pieces of trash and exploring is paused; clearing one resumes it.
5. Manual exploration finds chests; after unlocking auto exploration and switching it on, the Player explores without taps; switched off, it waits for taps.
6. Buying the three Wilderness Age buildings and the Stone Age landmark changes the age: the System announces it, and the new buildings replace the old ones.
7. The pet along clears trash while the app is open and not while it is closed; a higher level clears more per round.

## P3.7 Risks

| # | Risk | Fallback |
|---|---|---|
| P3-R1 | The glasses' font lacks some kaomoji characters | Decided: every face is drawn as pixel art; the line table keeps the kaomoji only as data |
| P3-R2 | The onboarding feels long or talkative | Short lines, skip at any time; checked in the February playtest |
| P3-R3 | 48 pieces of trash at the start feel like a chore | Exploring resumes after 3 pieces; the System steers the player toward exploring |
| P3-R4 | Three large items (onboarding, exploration, buildings) for one developer | Cut order: buildings and ages, then manual exploration; the onboarding and the trash system stay |

## P3.8 Dialogue: opening and tutorial

English lines, version 2 (December 2, 2026). Each line is one page; a tap turns the page. [Brackets] describe what happens and are not shown to the player.

**Opening**

1. Host?! Host! You're finally awake!! [Only this line of subtitles is in view]
2. (╥﹏╥) Sniff... The last sign of life I detected was a seagull perched on a terminal. [The frame appears]
3. [￣^￣] Ahem. Connection established. Welcome, Host. I'm the System still running on this island.
4. [・_・]→ Look to your right, Host. [The frame leads the head turn; the map draws itself]
5. (ﾉ≧∀≦)ﾉ It must be fate that brought you here! [The Player sits up among the ruins]
6. (╥﹏╥) This is so wonderful... sniff...
7. [￣^￣] Ahem. Right. Back to business. I'm glad you're here, Host.
8. [・_・] There was once a city right here. [A dashed outline of old buildings, then it fades]
9. [・_・] Then came the catastrophe.
10. [・_・] These ruins are all that's left.
11. [・_・;] No one's taken care of this place in a long, long time...
12. (ﾟДﾟ) Yikes. There's trash everywhere! [48 pieces of trash cover the island]
13. (˙▿˙) Now that you're here, maybe we can rebuild.
14. [・_・] What it becomes is up to you. [A dashed skyline flashes above the island]
15. [・.・]… But first, we need to clear some space. Let's start with the three pieces next to you. Which one first, Host? [Three pieces light up; the reticle appears]

**Clear trash**

- (˙▿˙) Oh! There were 5 coins in that trash! [After the first piece; the coins appear]
- (˙▿˙) Look! We've cleared some space. [After the third piece; a dashed "?" area appears]
- [・_・] Trash builds up over time, even while you're away.
- [・_・] Save up enough coins, and a pet can help clean up.

**Explore and find a chest**

- [・.・]… Looks like something's buried here. Tap to explore. [The progress bar appears]
- [・.・]… Oh! A sealed chest from the old city!
- [・_・;] The people who lived here... who were they? Where did they go...? Big chunks of my records are missing.
- (=^･ω･^=) → [・_・] ...Ahem. Anyway. [The cat face shows for one frame]
- (ﾉ≧∀≦)ﾉ Let's see what's inside! Look at it and tap. [Coins, a card and a pack]

**Open the pack**

- (˙▿˙) Let's open that pack, too! [Four new cards and one duplicate]
- [・_・] Records left behind by the old city. New ones go into your Discovery Archive. [The Collection icon appears]
- [・.・]… You already have this one.
- [・_・] Duplicates turn into coins.
- [・_・] The gray silhouettes show what you haven't found yet.
- [・_・] Double-tap to go back.

**First upgrade**

- [・.・]… You've got enough coins now. Check the right side of the map. [The sidebar appears]
- [・_・] This one boosts your coins per hour. Look at it and tap.
- [・_・] Ready for your first upgrade?
- (˙▿˙) Feel free to try the other two later.
- [・_・] The island's still in the Wilderness Age. [The Buildings box appears]
- [・.・]… You can buy buildings here. Each one helps in its own way.
- [・.・]… Build a landmark, and the island moves into the next age.

**Work zone**

- (˙▿˙) There are more chests buried down there. We'll dig them up eventually!
- [・_・] Now look straight ahead, Host.
- [・_・] Let's set something up in your world, too.
- [・.・]… What do you usually do in this spot? [The Anchors icon appears]
- [・_・] Swipe to choose, tap to confirm.
- [・_・] Stay right there and tap to save this spot.
- (˙▿˙) Saved! Whenever you come back here, your to-dos for this spot will be waiting.

**To-do**

- [・_・] Tell me one thing you want to get done here today. [The system voice to-do screen opens]
- [・_・;] Sorry, I didn't catch that. Pick one of your existing to-dos instead. [Only without network or when voice fails]
- (˙▿˙) Got it! [The clock and the to-do appear at the upper left]
- (˙▿˙) When you finish it, tap it. The island earns coins too.

**Toolbar**

- [・_・] Your tools are along the bottom. Swipe through them. [Profile and Settings appear]
- (˙▿˙) Visit Profile to change your look and adopt pets.
- [・_・] You can adjust the map distance in Settings.

**Pomodoro**

- [・_・] One last tool: the Pomodoro timer. [The Pomodoro icon appears]
- [・_・] Focus for 25 minutes, then take a 5-minute break. The island counts every minute you focus.
- [・_・] If you stop before 30%, that session won't count.
- [・_・] Start one whenever you're ready.

**End**

- [・_・] Looks like that's everything. Go do your thing, Host.
- (˙▿˙) Meanwhile, life on the island goes on. [The frame folds away; the full HUD is in place]

**Resume**

- [・_・] Welcome back! Let's pick up where we left off.

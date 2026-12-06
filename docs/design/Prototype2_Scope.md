# Prototype 2 Scope — Trash and Gradual Automation

Status: complete (November 22 to December 2026, branch Yaxin-Mu/Prototype-2). Open work continues in the Prototype 3 Scope tab. The MVP is complete (MVP Scope tab). Full-game rules live in the GDD tab (5.1 Exploration and chests, 5.2 Trash and pets); this tab only says what Prototype 2 builds and how we check it. Numbers are placeholders until the economy re-tune. Task assignment and schedule are in Trello, not here.

## P.1 Goal

Make the opening engaging. Playtest feedback: the MVP is the right direction, but the game is automated from the first second, so players do not feel involved. Prototype 2 adds a light repeated action (aim at trash on the map, tap) that the player gradually hands over to automation they earn.

## P.2 Starting point

Built in the MVP: idle core, offline settlement, island map with chests, cards and collection, Coin Rate upgrade, cosmetics, anchors and zone to-dos, onboarding, Start screen, Demo Mode, Reset.

## P.3 Scope

| System | In Prototype 2 | Later | Status |
|---|---|---|---|
| Map pointer | Reticle on the map, cyan highlight, temple tap acts on the target (taken at finger-down); SDK gaze dot hidden; the map does not move while aiming | Pointer for other world objects | Done (prototype) |
| Trash | Trash on the map; tap orders the Player to clear it (exploring pauses), coins float over the Player's head; regrowth one per 30 min incl. offline; 48 = full = 24 h; full map stops exploring; saved | Trash types, decorations dirtied by trash | Partly: errand, coins and display done; regrowth, blocking and save open |
| Exploration | Manual exploration first (tap sends the Player), early upgrade unlocks automatic exploration | Exploration routes | Open |
| Pets | Pets pick up trash on their own; pet levels make them faster (level 1: one per 60 min, x0.9 per level); they clear only while the app is open and sleep offline, so the 24 h cap holds; onboarding says "save coins for a pet, then level it up" | Different pet abilities | Open |
| Chests | Only the tutorial chest early; an upgrade unlocks chest finding; chest contents shift from coins to cards with progress | Luck / age tuning | Open |
| Ages | — | Wilderness Age → Stone Age → Iron Age → Gunpowder Age → Cyber-Interstellar Age, via landmarks | Later |
| Onboarding | Swipe step with visible feedback; double tap taught in the anchor step; anchor: name first, then place, clear "placed" check; clear 3 pieces of trash and see one regrow | Replay tutorial | Partly: swipe, double tap and anchor done; trash step open |
| Settings | Map size S / M / L (default M) and Trash style (48 pieces recommended, 12 piles) saved per device; panels stay open while the player looks at the map | More display options | Done |
| HUD clock | Time at the upper left beside the coins, same level (GDD 9.2) | Clock styles | Open |
| Pomodoro | Toolbar tool (was "Coming soon", MVP D7): focus 25 min, break 5 min, long break 15 min after every 4 focus sessions; Start / Pause / Resume / Skip break / Stop (Stop during focus needs a second tap); countdown at the HUD upper right while the panel is closed; saved, keeps running while the app is paused; "Long focus" 50 / 10 preset in Settings; reward per focus minute with the 30% rule and a daily cap (P7, P8) | Rest reminder (GDD Q8) | Done (build; rules P7 / P8 added November 30, not device-tested) |
| Economy | Re-tune for 54 cards, shop packs, cosmetics, trash coins, Pomodoro, manual vs. auto exploration, pets, ages; upgrades without a level cap; soft ending in about 8 weeks | — | Partly: v2 model in the workbook (Long Run sheet, December 1; Economy tab sections 1–7); manual exploration pay and decoration prices open; not playtested |

## P.4 Decisions

| # | Decision | Agreed rule |
|---|---|---|
| P1 | Opening engagement (former GDD Q4) | Trash clearing and gradual automation (GDD 5.1, 5.2). |
| P2 | Trash rate and cap | One per 30 min, also offline; 48 = 24 h = the offline cap; a full map stops exploring. |
| P3 | Priority | Trash takes priority over exploring: a tapped piece of trash sends the Player at once; several taps queue. |
| P4 | Map size | Presets S / M / L; default and recommended M (2.4 m), chosen on device. |
| P5 | Trash style | 48 single pieces recommended; 12 piles of 4 as an option. |
| P6 | Panels and the map | Looking at the map suspends an open panel instead of closing it. |
| P7 | Pomodoro length (November 30) | Default 25 min focus / 5 min break, 15 min long break after every 4 focus sessions (classic Pomodoro, as built). Optional "Long focus" preset in Settings: 50 min focus / 10 min break, 15 min long break after every 2 (same 100-min cycle). Replaces the earlier GDD default of 45 / 15. Why: no study shows one length is best; fixed breaks did as well as or better than self-chosen breaks (Biwer et al. 2023, Smits et al. 2025); workplace data shows some people focus longer (DeskTime). Rewards are paid per focus minute, so the preset does not change the economy. |
| P8 | Pomodoro reward (November 30) | 24 coins per active focus minute (25 min = 600); early end at ≥ 30% active pays pro rata, below 30% nothing (Stop warns); a real exit is an early end at the exit time, then the timer resets; app pause keeps the timer running; at most 100 rewarded focus minutes per day; demo speed at most 60x. Economy tab 8.10. |
| P9 | Pets and trash (December 1) | Pets are the automatic trash clearing (no separate auto-clean upgrade). Level 1 clears one piece every 60 min, each level ×0.9; level 8 (29 min) outpaces regrowth. Pets clear only while the app is open and sleep offline (decided December 1), so a day away still fills the island and the 24 h cap holds; several pets add up. Pet-cleared trash pays the same coins. Closes GDD Q20. |
| P10 | Economy v2 (December 1) | Soft ending (three archive sets, the Meme reveal, Cyber-Interstellar Age) in about 8 weeks. Upgrades have no level cap: exponential cost, even effect; exploration and luck are multiplicative (never 0 or 100%), and luck moves chest weight from coins to cards. Landmarks 8,000 / 30,000 / 45,000 / 70,000 (Gunpowder Age added December 1; prices raised December 2 when buildings with bonuses were added). Cards 72 / 21 / 7 with pity 70. Economy tab sections 1–7. |

## P.5 Work breakdown

Size: S ≤ 1 day, M 2–3 days, L 4+ days (one person).

| # | Work | Content | Size | Status |
|---|---|---|---|---|
| P-W1 | Map pointer | MapAimController: reticle, highlight, tap at finger-down, chest open, trash order; GazeDotHider | M | Done |
| P-W2 | Trash prototype | Test fill of 48, Player errands, live search pause, trash coins with floating "+N", display styles | M | Done |
| P-W3 | Settings and panels | Map size and trash style preferences; suspended panels | S | Done |
| P-W4 | Onboarding rework | Swipe feedback, double tap in the anchor step, name-first anchor flow | S | Done |
| P-W5 | Trash system | Regrowth incl. offline (settlement), save, block exploring when full, clear on Reset | M | Moved to Prototype 3 (P3-W1) |
| P-W6 | Onboarding trash step | Clear 3 pieces of trash, regrowth hint, one scripted regrowth | S | Replaced by P3-W4 (Prototype 3) |
| P-W7 | Manual + auto exploration | Tap to explore, auto-explore upgrade, chest unlock, chest contents shift | L | Moved to Prototype 3 (P3-W5) |
| P-W8 | Pets pick up trash | Pet clears trash on its own while the app is open (it sleeps offline); pet levels (P9) | M | Moved to Prototype 3 (P3-W7) |
| P-W9 | HUD clock | HH:mm beside the coins | S | Moved to Prototype 3 (P3-W3) |
| P-W10 | Economy re-tune | Workbook update: cards, shop, cosmetics, trash, exploration, pets, ages (P10) | M | Done (v2 model, 11/11 checks); device tuning in Semester 2 |
| P-W11 | Playtest | Device playtest of the new opening (GDD Q16) | M | Moved to Semester 2 (playtest 1, February) |
| P-W12 | Pomodoro timer | PomodoroSystem (wall-clock timer, cycle of 4, saved per slot) + PomodoroPanel (3 phase boxes, progress bar, button row) + HUD countdown + toasts; CoinSource.Pomodoro | M | Done (not device-tested) |
| P-W13 | Pomodoro rules and reward | Align the build with GDD 5.4 and the economy: reward per focus minute, early-end rule, behavior after a real exit, daily cap; "Long focus" 50 / 10 preset in Settings (P7, P8) | S | Done (logic test; not device-tested) |

## P.6 Acceptance (device)

1. Fresh start: the player clears 3 pieces of trash with aim and tap without help, and can say that trash comes back.
2. Tapping trash while exploring: the Player stops, walks there, clears it, "+N" shows, exploring resumes.
3. Leave the app for 24 h (or Demo "Skip"): the map shows 48 pieces of trash and exploring is paused; clearing one resumes it.
4. Manual exploration pays; buying auto exploration makes the Player explore without taps.
5. A pet clears trash without player taps.

## P.7 Risks

| # | Risk | Fallback |
|---|---|---|
| PR1 | Trash feels like a chore that interrupts real work | Keep 24 h to full; pets early; no alerts for trash |
| PR2 | Aiming at small trash is tiring | Map size M / L, piles option, larger aim radius |
| PR3 | Offline trash makes returns feel punishing | Full map only pauses exploring; nothing is lost |

## P.8 Open questions

**GDD Q21 (manual exploration pay). Q20 is closed by P9; Q16 and Q19 were closed on December 2 (playtest procedure in GDD 2.4; chest finding open from the start).**

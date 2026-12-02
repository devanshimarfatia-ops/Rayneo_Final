# MEANWHILE — GAME DESIGN DOCUMENT

> Markdown copy of the GDD tab of the master Google Doc (v2.0, December 2, 2026):
> https://docs.google.com/document/d/1M0-JiutaV7crka1j7X2FPgBEb-IcvrzbYqLmHxaefw4
> The other tabs are mirrored in MVP_Scope.md, Phase2_Scope.md, Economy_Design.md and Usability_Test.md. Figures are only in the Google Doc.

**Team:** Devanshi Marfatia, Yaxin Mu

# 1. Overview

Meanwhile is a lightweight AR idle game for the RayNeo X3 Pro glasses. You wear the glasses while you work. A small island floats to your right, and you are on it too: your Player character explores, clears scrap from the ruins, finds chests and slowly builds a new civilization. Finishing your real to-dos and focus sessions earns the coins that make the island grow. **In one sentence: a lightweight AR productivity companion that helps you manage daily tasks while, in a virtual world beside you, you are slowly becoming its creator god!**

| Item | Value |
|---|---|
| Genre | Lightweight AR idle game with productivity tools |
| Platform | RayNeo X3 Pro AR glasses (Android, Unity) |
| Input | Temple touchpad and head direction; voice through the glasses' system To-do app |
| Players | Single player |
| Audience | People who are easily distracted, heavy smartphone users, and people with time-management difficulties, including ADHD users |
| Session | The app stays on through a 1 to 3 hour work block: 10 to 30 s glances during work, 1 to 3 min of play at breaks |
| Interface language | English |

Productivity and stress management are product goals, not established health outcomes. Phones pull our audience away from work; AR glasses can keep a task list and a timer in view without a phone. A small, calm game around those tools gives a reason to keep using them.

## 1.1 Design pillars

Three rules decide every feature. When a feature breaks one of them, the feature changes.

- **Utility first, game second.** The tools must be useful on their own; the game gives the motivation to use them. When a game feature and a tool conflict, the tool wins.
- **Never in the way.** The island sits outside the straight-ahead view, nothing blinks for attention, and the System speaks only at key story moments.
- **Never punish.** There are no fail states, no streaks to lose and no penalty for being away. Coming back after a long day always feels good.

## 1.2 [Reference games](#references)

| Reference | What we take | What we do differently |
|---|---|---|
| Spirit City: Lofi Sessions | Productivity tools, Pomodoro and collection rewards together | Utility first; on AR glasses; the island sits to the right and needs a deliberate head turn |
| Ropuka's Idle Island | Small-island companionship, coin-funded progression | The island is in real space; real work (zones, timer, to-dos) feeds it |
| Forest | Focus time turns into visible results | Ongoing idle growth, exploration, chests and cards instead of one tree per session |
| Focus To-Do | Tasks and time management in one workflow | On glasses, with voice To-do through the system app: less phone checking |
| Kingdom Two Crowns | Locked things show as silhouettes and gain detail | Used for the card archive and the ages of the island |
| Chillquarium, Travel Frog | A collection that grows while you are away | The growth is tied to the player's own work |

# 2. Experience Goals

The pillars say what the game must not do. This chapter says what the player should feel, using the MDA framework (mechanics, dynamics, aesthetics), and how the rules create those feelings.

## 2.1 Target aesthetics

| Priority | Aesthetic | What it means in Meanwhile |
|---|---|---|
| 1 | Submission (pastime) | A low-effort companion that runs in the corner of your view while you do real work |
| 2 | Discovery | Finding chests, opening blind packs, filling in silhouettes in the Discovery Archive |
| 3 | Fantasy | Building a new civilization on a lost island while you work |
| 4 | Expression | Making the island and your Player yours: outfits, pets, decorations |
| 5 | Narrative (light) | A short opening dialogue, then the System's lost identity pieced together from cards |
| Not a goal | Challenge, Fellowship | No skill tests or fail states; no multiplayer |

## 2.2 Emotional goals

| # | The player should feel | Example moment | Supported by |
|---|---|---|---|
| E1 | Rewarded for real work | Finishing a todo or a 25-min focus session and seeing coins land | To-do and Pomodoro rewards (5.4) |
| E2 | Calm, never guilty | Coming back after a long day: nothing was lost, the island just waited | No fail states; a full trash map only pauses exploring; login counts days, not streaks |
| E3 | Pleasant surprise on return | The offline window: time away, coins earned, chests found | Offline progress (5.5); hidden chest areas (5.1) |
| E4 | Anticipation | A silhouette in the archive; a pack waiting to be opened | Silhouettes, rarities, blind packs (5.3) |
| E5 | Light involvement, then earned relief | Clearing the first trash by hand, later watching a pet do it | Manual first, automation bought later (5.1, 5.2) |
| E6 | Ownership and care | The island looks tidier and more advanced than last week | Looks, pets, buildings, ages (6) |
| E7 | Warm curiosity | A new System Memory card: who is this deadpan System, really? | System Memory cards and the reveal (3, 5.3) |

**Anti-goals** (feelings we design against): distraction from work, fear of missing out, guilt for being away, grind pressure. Every new feature is checked against these.

## 2.3 From mechanics to feelings

| Mechanics (rules) | Dynamics (what happens in play) | Aesthetics and emotion |
|---|---|---|
| Passive income and offline settle, 24 h cap | The player leaves to work and returns to more | Submission; E2, E3 |
| Island 55 degrees right of the body, no alerts | The work view stays clear; the island is checked at breaks | Submission; anti-goal "distraction" |
| To-do coins once per todo; Pomodoro 24 coins per active minute, 30% early-end rule, 100 min daily cap | Players work in focused blocks; idling the timer does not pay; the cap removes the pull to over-work | E1; anti-goal "grind" |
| Trash: one per 30 min, aim + tap to clear, a full map pauses exploring | Short, satisfying check-ins; a reason to look at the island early on | E5, E6 |
| Manual exploration first, auto exploration upgrade, pets clear trash | The player hands chores to automation they earned | E5 |
| Chests in dashed "?" areas; blind packs of 5; silhouettes; three rarities | Checking back to see what was found; "one more pack" | Discovery; E3, E4 |
| Three archive types: Life Traces tell the old residents' daily life, Odd Records tell funny and absurd human deeds, System Memory reveals the System | Every card has a reason to be wanted | Narrative, Expression; E4, E7 |
| Upgrades with no level cap; duplicates convert to coins | Steady, visible growth; nothing is wasted | E1, E6 |
| The System speaks only at key story moments | Its rare lines feel like events; everyday play stays quiet | E7 |
| Daily login by calendar day, cumulative | Return when convenient; a missed day costs nothing | E2 |

## 2.4 How we check them

Each playtest follows the same steps. One session, as an example:

- **Before:** the player brings real work for the day and writes a few to-dos in the system To-do app. The observer asks how they usually manage their tasks.
- **Work block:** the player works with the glasses on. The observer takes notes and never prompts or helps. What to watch: does the player turn to the island during focus, and when and why? After each finished to-do, ask: "Did that feel like your work was rewarded?"
- **Break:** watch what the player does on the island and ask: "What did you most want to do just now?"
- **Away and back:** the player takes off the glasses and comes back the next day. Watch their first reaction to the offline window and ask: "How did coming back feel? Did you feel you had missed or owed anything?" and "Did anything surprise you?"
- **Closing interview:** was your work rewarded? Did coming back feel calm or stressful? Any surprises? Did the island pull your attention away from work, and when? Are you curious about the System and about what is on the island?
- **What we record:** the player's own words, the moments they looked at the island during focus and their reaction on return. Remarks or behavior like "I have to go clean it up" or "I kept looking at the island" mean the design needs to change.

# 3. World and Story

## 3.1 Two of you

As in "system" web novels (LitRPG), the Player wakes up bound to a System: a floating panel only the host can see. On AR glasses this is literal, because the HUD is the System panel over the player's real life.

On the island you are the **Player**: the character who wakes up among the ruins of a lost island and does the hands-on work there, digging, clearing and building. You decide what to buy, upgrade and build, and the Player carries on while you look away. While the real you focuses on real work, the Player works on the island at the same time. Both of you are building a civilization; the real one is just slower. This is the double meaning of "Meanwhile". In this document "the Player" (capital P) is that character on the map; "the player" or "you" is the person wearing the glasses.

## 3.2 The lost island

A cyber city once stood on the island. An apocalyptic disaster wiped it out; the surface has returned to wild land, and the old residents' sealed chests lie buried below. Its scrap keeps turning up in the ruins. The goal is not to restore the old city but to build a new island with what it left. The Player may dig up a circuit board early, but with stone tools the island can only build huts; the ages follow the island's own tools: Wilderness Age, Stone Age, Iron Age, Gunpowder Age, Cyber-Interstellar Age. The player never sees an age list: the System announces each new age, and the next landmark on the map's sidebar shows what comes next.

## 3.3 The System and Meme

The System is an AI from the old city that has forgotten who it is and believes it is a serious system. It is in fact the last thing that survived in the city's terminals: a collection of cat meme stickers, the stickers the residents sent each other for every feeling. Together they are **Meme, the god of emotions**, the city's source of joy and comfort, still trying to bring the world back.

- **It guides the whole onboarding; after that it rarely speaks:** only at key story moments (System Memory cards, age changes, completed sets, the final reveal) and the rest reminder (9.6). Everyday events use plain HUD toasts.
- **Look and voice:** a kaomoji face in a square frame that changes with its mood, its lines shown as subtitles under the frame. It talks little, in short lines; its feelings leak (it cries, it gets excited) and it covers them with a cough ("Ahem."). It calls the player "Host".
- **It never punishes and never orders:** no forced quests, no penalties. The contrast with the genre is part of the joke.
- **Tools stay tools:** To-do and Pomodoro are productivity tools, separate from the game world; the System does not rename or comment on them.

## 3.4 Tone and storytelling

The tone is calm, cozy, deadpan and a little absurd. Melancholy is allowed in card text (a city that is gone), never in play (nothing is lost, no one dies). The story starts with a short opening dialogue; after that there are no cutscenes and no dialogue trees. It continues through rare System lines, one line of text on each card, the three monuments and the island's visible change across ages. The System's identity is the only arc.

The parallel with the player's real work stays light. It appears in three places only: the opening, one System line at each age change ("The island entered the Iron Age. And yours?"), and a "Your civilization" record in Profile (total focus hours and to-dos completed) next to the island's age.

# 4. Core Loop

**Do real work; the island grows meanwhile.** Real work, idle time and cleared trash give coins. Coins buy upgrades, pets and buildings. A growing island explores faster and finds chests, and chests fill the Discovery Archive.

[Figure: fig1_core_loop.png]
*Figure 1. The core loop.*

## 4.1 A day with Meanwhile

**The first 30 seconds.** The player puts on the glasses. At first there is only a line of subtitles; then the System's face appears in its frame, cries with relief that someone is awake, coughs and leads the player's head to the right. The island draws itself, and the Player sits up among the ruins. The island is covered in scrap.

**The first 5 minutes.** The System guides every step. The player aims at three pieces of trash and taps; the Player clears them, coins float up and a patch of empty ground appears. Searching it turns up the tutorial chest: coins, a card and a blind pack. The pack holds four new cards and one duplicate, which turns into coins; the archive shows the rest as silhouettes. The player buys the first coin-rate upgrade on the map's sidebar and learns that an landmark moves the island to the next age. Then the System turns the player back to the room: name and place a first work zone, add a to-do by voice, swipe through the toolbar and meet the Pomodoro.

**The first hour.** The player works. The HUD shows the clock, coins and the zone's to-dos at the upper left; the island stays out of view. Finishing a to-do pays coins; a 25-minute focus session pays 600. At a break the player turns right, sends the Player to explore, clears a new piece of trash and buys the first building, a campfire.

**A work day.** The app stays on through one or two work blocks. Each break is a short visit: clear trash, open a found chest, buy something. Within the first week the player buys auto exploration, a first pet and the three Wilderness Age buildings, and the island reaches the Stone Age.

**Coming back after a day away.** On the next launch the offline window shows the time away, coins earned and chests found. Trash has piled up and exploring has paused, but nothing is lost. Clearing one piece starts exploring again, and the pets wake up and help; while the app is open, a levelled pet keeps the island clean.

## 4.2 Winning, losing and the soft ending

There is no way to lose. Trash is the only pressure: a full island (48 pieces, one day) only pauses exploring. The game has a soft ending: completing the three archive sets raises three monuments, the last one reveals Meme, and the island reaches the Cyber-Interstellar Age, after about 8 weeks of daily use. By then the Player has become the creator god of this world, side by side with Meme, the god of emotions. The game keeps running afterwards: the island keeps working and the player can keep upgrading (no level cap) and decorating.

# 5. Systems

Each system below is described the same way: the rule, its numbers, the edge cases, and how it connects to the other systems. Numbers are the v2 economy values (Economy Design tab), not yet playtested.

## 5.1 Exploration and chests

**Rule.** The island has three chest areas. The Player searches one area at a time. While it searches, only the area is shown, outlined with a dashed line and a "?"; when the search time ends, the chest drops into place. The player opens a found chest by aiming at it and tapping. Each chest holds three rewards, each coins, one card or one blind pack. Exploration starts manual: the player sends the Player out with a tap. An early upgrade makes it automatic. A manual trip finds the same chest as an automatic one and pays no extra coins, so auto exploration only saves taps.

**Numbers.**

- Discovery time 5 h per chest (about 5 chests a day).
- Slot weights coins 70% / card 25% / pack 5% at luck 0.
- 150 coins per coin slot.
- Auto exploration 1,000 coins, one time.

**Edge cases.** Chest finding is open from the start: onboarding has the Player search the cleared ground and find the tutorial chest, and normal searching follows. When all three areas hold a found chest, the search stops until one is opened. Offline, the Player only searches chests already on the map. The worst chest is three coin slots.

**Connects to.** The exploration upgrade shortens discovery time; luck moves slot weight from coins to cards and packs; trash pauses exploring when the island is full.

## 5.2 Trash and pets

**Rule.** Trash (scrap from the ruins) turns up one piece every 30 minutes, also while the app is closed. The player aims at a piece and taps; the Player stops exploring, walks there and clears it, and the coins float over its head. Several taps queue up, and trash beats exploring. Pets are the automatic trash clearing: a pet is bought in Profile, follows the Player and clears trash on its own while the app is open; while the app is closed, pets sleep. Levelling a pet makes it faster.

**Numbers.**

- 48 pieces = 24 h = full.
- 5 coins per piece (also when a pet clears it).
- First pet 1,500 coins.
- A level-1 pet clears one piece every 60 min, each level multiplies the interval by 0.9.
- Level 8 (29 min) outpaces regrowth.
- Level L+1 costs 500 x 1.5^(L-1).
- No level cap.

**Edge cases.** A full island pauses exploring until one piece is cleared; nothing is lost. Several pets add up. Pets do not clear offline, so a day away still fills the island and the 24 h offline cap holds; after the return, the pets wake up and help clear. Trash style is 48 single pieces (recommended) or 12 piles of 4, a display setting.

**Connects to.** Exploration (paused while full), onboarding (the clear-trash step and the pet hint), economy (a small coin source and the pet sink).

## 5.3 Discovery Archive

**Rule.** Cards are records in the Player's Discovery Archive, 54 in three types that are also the three rarities. Cards come from chests, blind packs and the login bonus. New cards fill silhouettes; duplicates convert to coins. Cards are never spent and give no stat bonus.

| Rarity | Archive type | Content | Why collect it |
|---|---|---|---|
| Common (silver) | Life Traces | Everyday things of the old residents: a note, a ticket, a toy | One line of story each; the full set raises the residents' monument |
| Treasured (gold) | Odd Records | Funny or absurd deeds of the old humans | One line of story each; the full set raises the Odd Records monument |
| Special (purple) | System Memory | One cat meme sticker each, one emotion each (smug, sleepy, panicking, proud...) | Each adds a line to the System's story; all 18 reveal Meme and raise the statue of Meme |

**Numbers.**

- 18 cards per set.
- Rarity weights 72% / 21% / 7%.
- Pity: after 70 draws without a new System Memory card the next draw is one.
- Blind pack 5 cards, 3,000 coins in the shop.
- Duplicates pay 50 / 100 / 250.

**Edge cases.** Five Special duplicates (1,250) are always worth less than one pack, so packs never pay for packs. Cards are revealed directly, with no mosaic or fade. An unopened pack waits in the Collection. The statue of Meme uses an openly licensed cat meme with credit.

**Connects to.** Chests and luck (draws), economy (duplicates, pack sink), story (all three sets, monuments).

## 5.4 Productivity tools

The tools work without the game and stay separate from the game world. They are the utility half of Meanwhile.

**To-do.** It uses the glasses' system To-do app: create a todo by voice through the system flow (needs network) and finish it in the game; both stay in sync. A todo created inside a work zone is renamed "(Zone)-text", so the zone is stored in the system todo itself and survives a game reset; todos without a tag are General and show everywhere. Each finished todo pays 250 coins once (at most 10 rewarded a day).

**Pomodoro.**

- Default 25 min focus, 5 min break and a 15 min long break after every 4.
- A "Long focus" preset runs 50 / 10 with a long break after every 2.

The player can pause, skip a break and stop. The timer keeps running while the app is paused; a real exit ends a running focus early. It pays 24 coins per active focus minute (25 min = 600). Ending early after at least 30% pays pro rata; below 30% pays nothing, and a prompt warns first. At most 100 minutes a day are rewarded; after that the timer still works. There are no mandatory breaks.

**Clock.** HH:mm from the glasses' system time, always at the upper left beside the coins.

**Work zones (anchors).** Up to four numbered slots, each with a name and its own to-dos. The player places a zone where they stand (the glasses have no hit test or plane detection) and names it from presets (works offline) or by voice. Entering a zone (within 1 m for 2 s) shows its to-dos; leaving beyond 2 m hides them. Zones never gate income or exploration.

**Overlap and saving.**

- **Overlap:** when two zones overlap, the nearest anchor wins. If the two distances differ by less than 0.5 m, the current zone stays, so the to-dos do not jump back and forth.
- **Saving:** zone names and their to-dos are always saved. Positions are placed again after each start, because the glasses have no persistent anchors; the player can also pick the current zone by hand in the Anchors panel.

**Offline and errors.** Without network, voice to-dos cannot be created: one toast says so and offers the existing list. An empty list shows one line, "No to-dos here. Add one by voice.", and the island keeps earning. A failed sync or save shows one short toast and retries later; it never blocks play or takes coins away.

## 5.5 Offline progress and saves

**Rule.** The island keeps working while the app is closed, and the elapsed time is settled once when the player starts the app again. Only closing the app or a system kill counts as a real exit, which shows the offline window on the next start; any pause (voice To-do, screen off, glasses removed) is the same session and is credited silently.

**Numbers.**

- Offline coins = coin rate x min(time away, 24 h).
- Trash one piece per 30 min up to 48.
- Saves on pause and every 30 s.
- Coins are stored as fractions.
- The offline window shows 5 decimals.

**Edge cases.** All time comes from the glasses' system clock in UTC; a clock set backwards counts as zero time. If the app is killed while paused, the next start settles from the pause save. Saves stay on the glasses (no cloud sync); Settings offers Reset with a second confirmation, which clears the game save and zones but not the system to-dos.

**Connects to.** Income, exploration, trash and pets all run through this one settle, and every game system reads time through one injectable clock.

# 6. Progression and Economy

Coins are the only currency, priced in "hours of idling": 100 coins = 1 hour of base passive income. Real work pays visibly: To-do and Pomodoro are about 35% of the coins on day 1 and about 20% in week 8.

[Figure: fig2_economy.png]
*Figure 2. Coin sources and sinks.*

## 6.1 What unlocks, in order

| When (typical player) | What happens |
|---|---|
| Session 1 | Tutorial chest and first blind pack; first coin-rate upgrade |
| Day 1 | Auto exploration |
| About day 4 | First pet |
| About day 4 | All three Wilderness Age buildings |
| About day 5 | Stone Age |
| About day 6 | Life Traces set complete: first monument |
| About day 18 | Odd Records set complete: second monument |
| About day 17 | Iron Age |
| About day 25 | Pets keep the island clean while the app is open |
| About day 32 | Gunpowder Age |
| About day 42 to 50 | System Memory complete: the Meme reveal and the statue |
| About day 52 | Cyber-Interstellar Age: the soft ending; the Player becomes the creator god of this world |

## 6.2 Upgrades without a cap

Three upgrades have no level cap: coin rate (+10 coins/h per level), exploration (discovery time x 0.92 per level) and luck (coin weight x 0.95 per level, the freed weight going to cards and packs). Costs grow exponentially (500 x 1.45^(L-1), 800 x 1.5^(L-1), 1,000 x 1.6^(L-1)), so every level pays back more slowly. Exploration and luck never change the passive rate. The three upgrades belong to the Player and have nothing to do with buildings or ages. They sit in the map's right sidebar, one square box each with its price on it (coin rate and luck with an up arrow, exploration with a running figure); one tap buys a level. The concept is in Figure 11.

## 6.3 Ages, looks and decorations

Each age has three buildings on fixed plots and one landmark in the center of the island. Each plot keeps one kind of bonus that grows from age to age: plot 1 passive coins, plot 2 exploration (more chests), plot 3 real-work coins (to-dos and Pomodoro), +5% / 8% / 10% / 12% / 15% from the Wilderness Age to the Cyber-Interstellar Age, at 500 / 2,500 / 3,500 / 5,000 / 8,000 coins each. A new age's building replaces the old one on its plot, and its bonus replaces the old bonus. The landmark (Stone Age 8,000, Iron Age 30,000, Gunpowder Age 45,000, Cyber-Interstellar Age 70,000 coins) moves the island to the next age and unlocks that age's buildings, which cannot be bought earlier. Buildings are bought from the Buildings box at the bottom of the map's sidebar; for the landmark the player picks one of three designs. Looks (outfits, colors) and decorations are cosmetic coin sinks. Island skins are sold later.

Full numbers, the 8-week Long Run model and its checks are in the **Economy Design** tab and Economy.xlsx.

# 7. Space and Island Layout

Meanwhile uses two spaces: the player's real room, and an island map anchored to the player's body. The head-locked HUD stays straight ahead; the map waits to the right.

[Figure: fig3_spatial.png]
*Figure 3. The head-locked HUD straight ahead and the body-following map 55 degrees to the right.*

## 7.1 Around the player

The HUD uses a 640 x 480 reference canvas inside a 30 degree field of view. The map is a flat panel about 1.2 m wide at 2.4 m (size M; S 2.9 m, L 2.0 m), 55 degrees right of the body and about 8 degrees below eye level. Looking at it never moves it; after the player faces a new direction for 1.5 s it moves to stay 55 degrees right. A blinking arrow at the right edge says "look right" while a chest waits. Settings offers Recenter map.

## 7.2 The island map

[Figure: fig4_map.png]
*Figure 4. The island map: chest areas, trash, the Player and a pet, monument plots and the progress bar.*

- **Three chest areas,** each with a dashed "?" outline while searched.
- **Trash** anywhere on the land.
- **Three building plots** and the central landmark plot, rebuilt in each age, and **three monument plots** for the completed archive sets.
- **A progress bar** below the island: "Treasure hunt 42%", or "Tap to open" when a found chest is aimed at.

## 7.3 The island across ages

The island starts in the Wilderness Age with only the tutorial chest. Landmarks bought with coins move it to the Stone Age, the Iron Age, the Gunpowder Age and finally the Cyber-Interstellar Age; each age changes the buildings on the map, and the System announces it. Monuments rise on their plots as the archive sets are completed. Each monument shows when it was earned: the date and the day number (for example “Mar 3, 2027 · Day 18”).

# 8. Characters and Entities

There are **no enemies and no NPCs** to talk to. The System is the only NPC: a narrator with a voice, not someone to talk to.

| Entity | What it is | Look | Behaviour |
|---|---|---|---|
| Player | You, on the island | Small line-art walker; outfits and colors from Profile | Idle, walking, searching, clearing trash, opening chests |
| System | Old-city AI that forgot it is Meme, the god of emotions (a collection of cat meme stickers) | Kaomoji face in a square frame with subtitles under it; outside dialogue, one [SYSTEM] line in the toast zone | Narrator NPC; guides the whole onboarding, then speaks only at key story moments; identity revealed by System Memory cards |
| Pets | Companions bought with coins in Profile; no backstory | Small line-art animals following the Player | Follow the Player and clear trash while the app is open (they sleep offline), faster with each level |
| Trash | Scrap in the ruins of the lost city | Small scrap pieces, or piles of 4 | One per 30 min; 48 = full = exploring paused |
| Chests | Sealed caches the old residents buried | Chest icon; a dashed "?" area while searched | Hidden, found, opened; three areas |
| Buildings and decorations | Three buildings per age on fixed plots, one bonus each, plus the central landmark; decorations are cosmetic | Line art on the map | Bought with coins; a new age's building replaces the old one |
| Monuments | Three landmarks, one per completed archive set | Large line-art landmarks | Residents' monument, Odd Records monument, statue of Meme; each shows the date and day it was earned |

**Customizing the Player.** Outfits (including male and female clothes) and clothing colors are chosen in Profile; some are free, the rest are bought with coins, and a locked option previews on the Player before buying. Looks have no stat effect. A pet counts as a look and also clears trash.

# 9. Controls and Interface

The interface follows the RayNeo design rules: black is transparent, short phrases, text at least 16 px, lines at least 2 px.

## 9.1 Controls

| Input (temple touchpad) | Action |
|---|---|
| Tap | Confirm; on the map: act on the target under the reticle |
| Swipe forward / back | Move focus (toolbar, boxes) |
| Swipe up / down | Scroll lists, adjust values |
| Double tap | Back one level, then close (system-wide back; never used for gameplay) |
| Long press, shortcut key | Reserved by the system |

## 9.2 HUD

- The upper left shows the clock, coins, coins per hour and the current zone's to-dos.
- Toasts appear at the top center and hide after 2 to 3 s.
- The Pomodoro countdown sits at the upper right while its panel is closed.
- The chest progress bar and the toolbar sit at the bottom.

[Figure: hud_forward.png]
*Figure 5. The HUD on the glasses (prototype, November 2026).*

## 9.3 Toolbar and panels

Six icons at the bottom: Anchors, To-do, Collection, Profile, Pomodoro and Settings. Swiping moves the focus, the focused icon shows its label, and a tap opens its panel over the HUD. Panels with sections use boxes side by side (Collection: three rarities; Profile: Look, Pets; Anchors: slots). Lists show at most six items at a time. Modal windows (reward window, confirmations) take input until closed. Upgrades and buildings are not in the toolbar: they sit in the map's right sidebar (6.2, 6.3).

## 9.4 Map pointer

Looking at the map shows a reticle (the SDK gaze dot is hidden). Aiming at a chest or trash draws a cyan frame and a hint; a temple tap runs it. The target is taken when the finger touches the temple, because the tap event arrives about 0.4 s later. While the player aims, the map does not follow the body. An open panel is hidden while the map is in view and comes back when the player looks away.

[Figure: hud_map_open.png]
*Figure 6. The island map with a found chest under the reticle (prototype).*

## 9.5 Dialogue and onboarding

- The System is a kaomoji face in a square frame.
- Its lines appear as subtitles under the frame, one short line per page.
- Tap advances, double tap skips.

The HUD starts empty, and each part appears when it is taught: the coins with the first piece of trash, the progress bar with the first search, the toolbar icons one by one.

Onboarding order:

- The opening (the frame leads the player's head to the map, and the Player sits up among ruins covered in scrap).
- Clear 3 pieces of trash.
- Search the empty ground.
- The tutorial chest.
- The blind pack (one fixed duplicate shows how duplicates turn into coins).
- The first upgrade on the map's sidebar and the idea of ages.
- Then back to the room: first work zone, first to-do (voice, or an existing to-do offline), toolbar, Pomodoro, end.

Skip is available at any time, and the current step is saved. The opening lines are in Appendix C.

## 9.6 Notifications and reminders

**Rewards.** A reward shows as a toast at the top center for 2 to 3 s: "+250" for a finished to-do, "+600" at the end of a focus, "Chest found" with a blinking arrow at the right edge. Several rewards in a row merge into one toast.

**Session summary.** The offline window on return is the summary: time away, coins earned and chests found. While the app is closed the game sends no notifications, so the island never calls the player back. The one exception is optional and off by default: the end of a Pomodoro while the glasses show another app (S-W5).

**Rest reminder.** After 90 minutes of work without a break (no Pomodoro break, glasses on the whole time), the System appears in its dialogue frame with one short line, for example "[・_・] 90 minutes, Host. A short break?" A tap closes it. It shows once per stretch, never repeats or blocks work, and can be turned off in Settings.

## 9.7 Recovery and accessibility

**Recovery.** If the app is killed or crashes before it could save correctly, it restores the most recent save (written every 30 s and on every pause) and settles the time away as usual. A damaged save falls back to its backup.

**Accessibility.**

- Text is at least 16 px, bold or medium.
- Information never depends on color alone: a card's rarity also shows its name.
- Every sound has a visual cue, and every System line has subtitles.
- No action needs fast repeated tapping; everything works with one finger on the temple.
- The map size can be set to S, M or L.

# 10. Art and Audio

## 10.1 Visual style

Line art and pixel art on black, in the RayNeo palette:

- Cyan #4DE2FF main, green #44FF66 accent, gray-cyan for secondary text.
- Card rarities in silver, gold and purple.
- Red only for destructive warnings.

The display is additive, so black is transparent, and there are no gradients or dark grays. The island is a flat line-art treasure map. The game is and stays 2D: there is no 3D island or 3D character, which also keeps cost and power use low. The current art is placeholder; the final art (sprites, cards, buildings) will be drawn by the team.

**Color later.** The current palette follows what the glasses' optical lenses show well today. When the lenses support full color, the game moves to a more unified, warmer palette; the line-art style and the layout stay the same.

## 10.2 Sprites and animation

The Player, pets, chests and trash are small 2D sprites. The Player has short frame animations for idle, walking, searching, clearing and opening; looks swap outfit and color layers. No particles and no physics, following the RayNeo power guidance.

## 10.3 Audio

Sound is light, because the player is working. A few short effects (chest open, pack open, trash cleared, a soft chime when the System appears) are on by default and can be muted in Settings.

- An optional lo-fi background loop is off by default, since players may already be listening to their own music.
- Its source must be openly licensed or royalty-free, with credits.

Sound list:

- Tap and swipe ticks.
- Trash cleared.
- Coins.
- Chest found and opened.
- Card flip, new card and duplicate.
- Upgrade and building bought.
- Age change.
- Pomodoro start, break and end.
- The System's chime and voice.

Mixing: effects stay quiet, the voice sits above them, and during a focus only the Pomodoro end makes a sound. The System's lines use an AI voice, which can be turned off in Settings.

# 11. Technical Design

## 11.1 Platform and engine

RayNeo X3 Pro, Android, Unity 2022.3.36f1 with the RayNeo OpenXR ARDK 1.1.2. The launch activity must be the RayNeo OpenXR activity, otherwise the app starts as a phone app. The camera is the player's head, driven by the ARDK head tracking (SLAM, 6DoF), with a solid black clear color.

## 11.2 Architecture

- **IdleCore:** coins, upgrades, sources and sinks, in plain C# with no SDK dependencies so it can be tested in the Editor.
- **Offline settle:** a timestamp-based catch-up on every start.
- **SaveSystem:** JSON per slot, written to a temp file with a backup.
- **One injectable game clock:** all game code reads time through it; Demo Mode speeds up income (60x / 1800x) for tests and demos.
- **InputAdapter:** one input route from the temple touchpad (keyboard in the Editor), with a handler stack for the HUD, panels and modal windows.
- **HUD and panels** are assembled into the device scene by an editor tool.

## 11.3 Performance budget

- Sustained APL under 13% and peaks under 25%.
- UI at about 30 fps.
- At most 4 logic threads.
- Prefer the green channel.
- 6DoF tracking is high power and is the first thing to cut back.

## 11.4 Verified on the device

- System To-do: creating a todo by voice (startTodo), finishing it and renaming it (todoEdit) work from the game, also while SLAM runs.
- One temple swipe fires two step events, and taps closer than 0.4 s merge into a double or triple tap; the game ignores a second step within 0.18 s and does not use fast repeated tapping.
- Android SpeechRecognizer is not available; voice goes through the system To-do flow.

## 11.5 Known problems and fallbacks

| Problem | Fallback |
|---|---|
| No persistent anchor or relocalization API | Zones are placed again each session; manual zone pick as fallback (TO VERIFY, Q13) |
| SLAM status always reports 0 | Ignore the status flag and use poses directly |
| Screenshots and screen recording interrupt SLAM | Capture HUD snapshots in the Editor; film demos with an external camera |
| Continuous 6DoF costs power and heat | Power pass in Phase 4; consider 3DoF when zones are not needed (TO VERIFY, Q14) |
| Tracking loss | TO CONFIRM (Q15) |

## 11.6 Privacy

Everything stays on the glasses: saves and settings. The game has no accounts and no analytics and sends nothing to the team. The only network traffic is the system voice To-do flow. The camera is not used.

## 11.7 Tracking loss and permissions

- **Tracking loss:** the HUD follows the head and is not affected. Zone enter and exit checks pause, and the current zone stays. The map stays where it is and follows the body again when tracking returns.
- **Recalibration:** Recenter map in Settings; zone positions can be placed again from the Anchors panel.
- **Permissions:** only network access, for the system voice To-do. The system To-do app asks for the microphone itself. The game asks for no camera, location or other permissions.

# 12. Development Challenges

| Challenge | Why it is hard here | How we address it in Semester 2 |
|---|---|---|
| Designing for a see-through display | Black is transparent, 30 degree FOV, 640 x 480 canvas; dark gray and gradients disappear | Line art on black in the RayNeo palette; every screen checked on the device |
| Play must not distract from real work | The player wears the game while working | Island 55 degrees right of the body, no alerts, the System speaks only at story moments; playtests measure distraction |
| A passive opening | Playtests: the MVP felt automated from the first second | Trash clearing and manual exploration first, automation bought later |
| Touchpad-only input | Taps merge under 0.4 s, one swipe fires two events, double tap is reserved | Head aim plus one tap at finger-down; debounce; no fast tapping in the design |
| No persistent anchors or plane detection | Zones cannot be restored after a restart | Zones at the player's position; manual zone pick; zones never gate rewards |
| The app can be paused or killed at any time | Glasses come off, system dialogs, process kills | Timestamp-based offline settle, one injectable clock, saves every 30 s |
| Rewarding real work without farming | The timer cannot check real focus | Pay per active minute, 30% early-end rule, daily cap; a to-do pays once |
| Power and heat | SLAM is high power; APL limits | Power pass after feature freeze; 2D only; no particles or physics |
| Testing on the glasses | The Editor must stay unfocused; only device logs | Trigger-file test harness (smoke test 22 checks, onboarding test 25 checks), scripted APK build, logcat capture |

# 13. Semester 2 Demo

The demo shows the whole arc in 10 minutes: a hands-on opening, the work-for-reward loop, automation and long-term growth, and a re-entry.

## 13.1 Setup

One pair of glasses with two save slots: slot 1 is empty (fresh start); slot 2 is a prepared mid-game save (about day 5, with some cards, enough coins for auto exploration and a pet, and close to the first age change). Demo Mode runs at 60x. With network the player uses voice; without network they pick an existing todo.

## 13.2 The ten minutes

| Time | Segment | The viewer does and sees |
|---|---|---|
| 0:00 to 0:30 | Pitch | One sentence; put on the glasses; Start screen |
| 0:30 to 3:30 | Fresh start (slot 1) | Opening dialogue with the System; controls; name and place a zone; voice to-do; turn right to the map; clear 3 trash; send the Player out; open the tutorial chest and a blind pack; view the archive |
| 3:30 to 5:00 | Work loop | Finish the to-do (+coins); a Pomodoro completes in about 25 s at 60x; trash grows back meanwhile |
| 5:00 to 8:00 | Growth (slot 2) | Buy auto exploration; buy a pet that clears trash; open a chest with mostly cards; buy the building that changes the age (Wilderness Age to Stone Age); the System announces it |
| 8:00 to 9:30 | Re-entry | Quit; Demo "Skip 24 h"; reopen: offline window, a full trash map with exploring paused; clear one piece and exploring resumes |
| 9:30 to 10:00 | Reset | Settings, Reset for the next viewer |

## 13.3 What is in and what is not

**Fully implemented:**

- Onboarding with the opening dialogue and the trash step.
- The map pointer.
- Trash regrowth (also offline), blocking and saving.
- Manual and auto exploration.
- Chests and the shift toward cards.
- The 54-card archive with blind packs.
- Upgrades.
- Looks and pets (pets clear trash).
- To-dos with zone tags.
- The Pomodoro with rewards.
- Zones within one session.
- Offline progress.
- The first age change.
- Settings.

**Out of scope for the demo:**

- Ages after the Stone Age.
- Monuments and the Meme reveal (they need weeks of play).
- Island skins.
- Zone persistence across restarts.
- A multi-slot UI.
- Cloud sync.
- Store page and business model.

**Fallbacks:** without network, pick an existing todo; on SLAM drift, place the zone again; if the growth segment breaks, stay in slot 2 and show progress with Demo Mode 1800x.

# 14. Roadmap

Final delivery is **the end of April 2027**, after four phases. Dates are planned; owners and daily progress are tracked in the team's Trello board. P-W items come from the Phase 2 work breakdown; S-W items are new for Semester 2.

## 14.1 Phases and milestones

| Phase | Dates | Goal | Main work | Milestone |
|---|---|---|---|---|
| 1. Systems complete | Jan 5 to Jan 31 | The whole loop is playable | P-W5 trash system; P-W6 onboarding trash step; P-W7 manual + auto exploration and chest unlock; P-W8 pets and pet levels; P-W9 HUD clock; opening dialogue; Pomodoro device test; merge to main; art style guide (line widths, palette, pixel sizes, icon style) and a list of every placeholder asset | M5: Phase 2 device acceptance passes |
| 2. Numbers and feel | Feb 1 to Feb 28 | Numbers and feel are right | P-W10 economy tuning on device; feel pass (tap timing, aim frame, swipe feedback, animation and toast timing); S-W1 card art and archive text, final System lines; S-W2 first age change; SFX list and first sound pass; System AI voice test (pick a voice, generate the first opening lines); P-W11 playtest 1 | M6: playtest results recorded; economy v3 |
| 3. Art, audio and voice | Mar 1 to Mar 31 | Unified art, sound in place | S-W3 art update and unification: the Player, pets, buildings and landmarks of every age, monuments, 54 cards, kaomoji faces and UI icons, all in final art; S-W4 music and all sound effects; System AI voice for the opening, onboarding and key story lines; playtest 2; if time allows: S-W5 notifications, S-W6 rest reminder, S-W7 zone fallback | M7: content complete, feature freeze March 31 |
| 4. Ship | Apr 1 to end of April | A stable, low-power final build | Last numbers-and-feel pass from playtest 2; audio mix; S-W8 power and comfort pass; bug fixing; demo save slot and rehearsal; final documents | M8: final build April 23; delivery at the end of April |

## 14.2 Dependencies

| Work | Needs first | Why |
|---|---|---|
| Onboarding trash step (P-W6) | Trash system (P-W5) | The step uses real regrowth |
| Pets (P-W8) | Trash system (P-W5) | Pets act on real trash |
| Economy tuning (P-W10) | P-W5, P-W7, P-W8 | Tune only when all sources and sinks exist in the build |
| First age change (S-W2) | P-W7, P-W10 | Ages are bought at tuned prices |
| Playtest 1 (P-W11) | M5, P-W10 | Test the complete, tuned loop |
| Phase 3 work | M6 results | Playtest findings set priorities |
| Art update and unification (S-W3) | Art style guide (Phase 1) | Every asset follows one set of rules |
| System AI voice | Final System lines (S-W1) | Generate only lines that will not change |
| Audio mix | Sound effects and voice done (S-W4) | Mix the final set together |
| Last feel pass | Playtest 2 results | The last changes come from real players |
| Power and comfort pass (S-W8) | Feature freeze (M7) | Measure the final feature set |
| Demo save slot | M7 | It must hold the final content |

## 14.3 Schedule risks

- Device-only bugs (one buffer week in Phase 4).
- The workload of unifying the art (54 cards and every building in five ages; placeholder art is the fallback).
- The System's AI voice (subtitles only are the fallback).
- Playtest recruiting (start in January).

# 15. Decisions and Open Questions

## 15.1 Key decisions

| Decision | Rule | Why |
|---|---|---|
| Opening engagement | Trash clearing and gradual automation | Playtests found the MVP too passive |
| Story | Two of you; the System is Meme; the System speaks only at key moments | Gives the cards and ages a reason, without distracting from work |
| Cards | Three archive types = three rarities, 18 each; no stat bonus; cards are never spent | Collecting has a story reason and never shrinks the collection |
| Pets | Pets are the automatic trash clearing, with levels, only while the app is open | One clear path from manual to automatic |
| Economy v2 | Soft ending in about 8 weeks; upgrades without a level cap | A long enough arc for Semester 2 playtests |
| Pomodoro | 25 / 5 default, 50 / 10 preset; 24 coins per active minute, 30% rule, 100 min daily cap | No study shows one length is best; the cap removes farming |

## 15.2 Open items

| ID | Item | Status |
|---|---|---|
| Q3 | Distribution and business model | Open |
| Q10 | Card artwork for the 54 cards | Direction set (three archive types; System Memory = cat stickers); art open |
| Q13 | Zone accuracy and restoration; shop, Look, Pets on device | To verify |
| Q14 | Map viewing comfort, island performance | To verify |
| New | Odd Records card texts; monument designs; final System lines for each age | Open |

## 15.3 Later ideas

- A new cycle after the Cyber-Interstellar Age
- External devices: a smartwatch or phone as a second screen or input, e.g. finishing a to-do or starting a Pomodoro from the watch.
- External apps: the player's plan in Notion tasks, and later other planning apps, as extra to-do sources (a first Notion link is being tested; see the Usability Test tab).
- Cloud sync: the save and settings in the cloud, so progress moves to a new pair of glasses or a phone.
- Health status: data such as steps, sleep or heart rate from a wearable, used for gentle break reminders.

# Appendix A. Objects

| Object | Rules |
|---|---|
| Chest | Three areas, three rewards each (coins, card or blind pack); worst case three coin rewards |
| Blind pack | Five cards; from chests, login or the shop |
| Trash | One per 30 min, also offline; 48 = full; clearing pays a little |
| Building or decoration | Three buildings per age on fixed plots, one bonus each, replaced in the next age; the landmark moves the island to the next age |
| Monument | Raised by a completed archive set; shows the date and day it was earned |

Cards are listed by type in 5.3; the final list of 54 is open (Q10).

# Appendix B. Interface Screenshots

Prototype screenshots from the glasses' HUD (November 2026). Trash, the map reticle and the Pomodoro panel are newer and not shown.

[Figure: panel_collection_page.png]
*Figure 7. Collection: a rarity page with owned cards and silhouettes.*

[Figure: reward_pack.png]
*Figure 8. Reward window: a blind pack opening into five cards.*

[Figure: panel_profile.png]
*Figure 9. Profile: Skills, Look and Pets boxes (prototype; the upgrades have since moved to the map's sidebar).*

[Figure: start_settle.png]
*Figure 10. Offline earnings window on return.*

*Figure 11. Concept for the map's right sidebar: three Player upgrades with their prices, the Buildings box, buildings on fixed plots and the landmark in the center (December 2026).*

# Appendix C. Story Lines

## Opening dialogue (draft)

- Host?! Host! You're finally awake!!
- (╥﹏╥) Sniff... The last sign of life I detected was a seagull perched on a terminal.
- [￣^￣] Ahem. Connection established. Welcome, Host. I'm the System still running on this island.
- [・_・]→ Look to your right, Host. (The frame leads the player's head to the map; the island draws itself.)
- (ﾉ≧∀≦)ﾉ It must be fate that brought you here! (The Player sits up among the ruins.)
- (╥﹏╥) This is so wonderful... sniff...
- [￣^￣] Ahem. Right. Back to business. I'm glad you're here, Host.
- [・_・] There was once a city right here.

- [・_・] Then came the catastrophe.
- [・_・] These ruins are all that's left.
- [・_・;] No one's taken care of this place in a long, long time...
- (ﾟДﾟ) Yikes. There's trash everywhere! (48 pieces of trash cover the island.)
- (˙▿˙) Now that you're here, maybe we can rebuild.
- [・_・] What it becomes is up to you.
- [・.・]… But first, we need to clear some space. Let's start with the three pieces next to you. Which one first, Host?
## System moments (draft lines)

| Trigger | Line |
|---|---|
| First System Memory card | [SYSTEM] This file is mine. I do not remember it. |
| Later System Memory card | [SYSTEM] Memory fragment recovered. Contents: a cat, looking smug. Unclear. |
| Age change | [SYSTEM] The island entered the Iron Age. And yours? |
| Set completed | [SYSTEM] Archive complete. A monument rises. |
| Final reveal (dialogue) | [SYSTEM] Correction: I am not a system. I am Meme. All of them. |

# Appendix D. Economy Summary

v2 values (December 2, 2026), not yet playtested. Full tables, the 8-week Long Run model and its checks: Economy Design tab; source Economy.xlsx.

| Parameter | Value |
|---|---|
| Base passive rate | 100 coins/h; offline cap 24 h continuous |
| To-do reward | 250 coins, once per todo; at most 10 a day |
| Pomodoro | 24 coins per active focus minute (25 min = 600); 30% rule; 100 rewarded min a day |
| Trash | One per 30 min; 48 = full; 5 coins each |
| Chest | 3 rewards; weights coins 70% / card 25% / pack 5% at luck 0 |
| Cards | 3 sets of 18; rarity 72% / 21% / 7%; pity 70 |
| Blind pack | 5 cards, 3,000 coins |
| Daily login | 300 coins, 3 cards every 5th day |
| Upgrades | Coin rate, exploration, luck; no level cap; on the map's right sidebar |
| Pets | First pet 1,500; level-1 clears one trash per 60 min, x0.9 per level |
| Landmarks | 8,000 / 30,000 / 45,000 / 70,000 |
| Buildings | 3 per age; 500 / 2,500 / 3,500 / 5,000 / 8,000 each; bonus +5% / 8% / 10% / 12% / 15% |

# References

Hit-Point. (2017). *Tabikaeru* [Travel frog] [Mobile game]. App Store. https://apps.apple.com/app/id1255032913

Moczan, Pereda, B., & Little Chmura. (2025). *Ropuka's idle island* [Video game]. Moczan. https://store.steampowered.com/app/3416070/

Mooncube Games. (2024). *Spirit City: Lofi sessions* [Video game]. https://store.steampowered.com/app/2113850/

Noio & Coatsink. (2018). *Kingdom two crowns* [Video game]. Raw Fury. https://store.steampowered.com/app/701160/

Reber, B. (2023). *Chillquarium* [Video game]. https://store.steampowered.com/app/2276930/

SeekrTech. (2014). *Forest: Focus for productivity* [Mobile app]. https://www.forestapp.cc/

Shenzhen Tomato Software Technology. (n.d.). *Focus To-Do: Focus timer & tasks* [Mobile app]. https://www.focustodo.cn/

# Design History

This is the living design document of Meanwhile from version 1.1 on, also used as the Milestone D submission. English and Chinese versions are kept in sync. Versions up to 1.0.2 are in the previous GDD document; the MVP Scope, Phase 2 Scope and Economy Design tabs follow this tab. Open questions are marked **TO CONFIRM** or **TO VERIFY** and listed in 15.2, because the design is still in progress.

## Version 2.0 (December 2, 2026): Milestone D submission

- The Milestone D submission. Everything below was added after version 1.4 on the same day.
- APA references for the reference games, linked from the 1.2 heading. A new Usability Test tab records the Notion to-do link from Devanshi's branch: implemented in code, not yet verified on the glasses.
- 2.4 describes one playtest step by step; 3.1 opens with the System binding; 15.3 lists external devices and apps, cloud sync and health status.
- Roadmap: art unification, music and sound, the System's AI voice and a numbers-and-feel pass; final delivery at the end of April 2027.
- Open items closed on December 2: Q5, Q6, Q7, Q8, Q9, Q11, Q12, Q15, Q16, Q19 and Q21. New sections: 9.6 Notifications and reminders, 9.7 Recovery and accessibility, 11.6 Privacy and 11.7 Tracking loss and permissions. The System speaks with an AI voice.
- Long semicolon-chained paragraphs became bullet lists; Figure 11 shows the map sidebar concept; the one-sentence pitch now ends with the Player becoming the creator god.

## Version 1.4 (December 2, 2026)

- The System narrates the whole onboarding as a kaomoji face in a square frame; the HUD starts empty and each part appears when it is taught. Onboarding order: island first (clear 3 pieces of trash, search the empty ground, tutorial chest, a pack with one duplicate, the first upgrade), then the tools.
- No tide: trash is scrap in the ruins of a city that an apocalyptic disaster wiped out; the island starts covered in 48 pieces.
- The Player's upgrades move to the map's right sidebar (price on each box, one tap buys); Profile keeps Look and Pets.
- Buildings: three per era on fixed plots, each with one bonus (coins, exploration, real-work coins); a new era's building replaces the old one; the era building unlocks the next era's buildings. Era buildings 8,000 / 30,000 / 45,000 / 70,000.
- Player-facing terms: progress bar (was search bar), landmark (was era building), Wilderness Age (was wild land); the ages are capitalized names (Stone Age, Iron Age, Gunpowder Age, Cyber-Interstellar Age) and "age" replaces "era" as the generic word. The English opening lines were rewritten for English-speaking players.
## Version 1.3 (December 1, 2026)
- World: the Player wakes up among the ruins; the System is the narrator NPC; at the soft ending the Player becomes the creator god of this world, side by side with Meme, the god of emotions.
- Eras: wild land, stone age, iron age, gunpowder age, cyber-interstellar age; era buildings 8,000 / 30,000 / 40,000 / 65,000.
- The gold cards are now Odd Records (funny or absurd human deeds), story only; the rare Blueprint decorations are removed. Each monument shows the date and day it was earned.
- Pets clear trash only while the app is open and sleep offline, so the 24 h offline cap holds.
## Version 1.2 (December 1, 2026)

- Restructured to read like a manual: overview, experience goals, world, core loop told as a day of play, then one chapter per system, and production chapters at the end. The question-and-answer section and the template sections that did not apply were removed.
- Economy v2: soft ending in about 8 weeks, upgrades without a level cap, pets with levels that also clear offline.
- The character on the island is the Player (you), no separate avatar or explorer. The game stays 2D (no 3D island). A more unified, warmer palette is planned for when the lenses support full color; final art will be drawn by the team.

## Version 1.1 (December 1, 2026): Milestone D submission

- Game renamed to **Meanwhile** (was "Meanwhile Isle").
- Added experience goals (MDA, emotional goals), world and narrative (the System, Meme), characters and entities, the Discovery Archive card structure, monuments, a soft ending, audio direction, Semester 2 demo plan and roadmap, development challenges, and four diagrams.

## Version 1.0.2 (November 30, 2026)

- Pomodoro: default 25 / 5 with a long break after every 4, optional 50 / 10 preset; 24 coins per focus minute, 30% early-end rule, daily cap of 100 rewarded minutes.

## Version 1.0 (November 22, 2026)

- Phase 2: trash and gradual automation, map size and map pointer, clear-trash onboarding step. The MVP loop runs on the glasses.

## Version 0.9 (November 21, 2026)

- Synced with the prototype: HUD layout, body-following map, anchor slots, Start screen and offline earnings window, reward window, 54-card set, Profile, RayNeo palette.

## Version 0.8 (November 1, 2026)

- Card reveal and silhouettes, zone-tagged To-dos, real exit vs pause, time source, Reset.
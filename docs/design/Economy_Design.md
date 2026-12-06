# Economy Design

[Meanwhile — Economy](https://docs.google.com/spreadsheets/d/1IWybENQD0gBJSSXv2o0U7Mz8b2bJ3fV5kBMYvb8y_JM/edit?usp=sharing)
Status: v2, updated December 2, 2026 for GDD v2.0 (Meanwhile). Not playtested yet; updated continuously. Source of truth for every number and formula: Economy.xlsx. The v2 full design is modeled on the Long Run sheet (8 weeks, one row per day), which reads the v2 block on the Params sheet (rows 77 onward) and the shared values above it. The older sheets (Sources & Sinks, Upgrades, Constraint Checks, 7-Day Sim, Timeline) still model the v1 one-week study (Appendix B); the MVP sheets model the MVP build (section 8).

## 1. How the Economy Works

### 1.1 Core loop as a flow

Sources (faucets) → Coins → Sinks (drains)

- **Passive income**: runs all the time, online and offline (offline capped at 24 h). Coin rate upgrades raise it.
- Chests: the Player searches the island one chest at a time. Offline it only finds chests already there (max 3). Each chest gives 3 rewards: coins, a card or a blind pack. Luck shifts the rewards from coins to cards as the island grows.
- **To-do and Pomodoro**: the utility actions. Fixed coins per finished to-do; 24 coins per active focus minute. Both are productivity tools, separate from the game world.
- **Trash**: one piece every 30 minutes, also offline; each piece cleared pays a few coins, whether the player or a pet clears it.
- **Daily login**: a few coins per calendar day, plus cards every 5th day (cumulative, no streak).
- **Duplicate cards**: converted to a few coins.

Coins go to these sinks:

- **Upgrades** (no level cap): coin rate, exploration, luck. Exponential cost, even effect per level, so every level pays back more slowly (a soft cap). They upgrade the Player only and sit in the map's right sidebar.
- **Pets and pet levels**: pets are the automatic trash clearing. All pets cost the same, and only one is with the Player; its level (the fourth box on the map's sidebar once a pet is owned) makes it clear faster. They clear only while the app is open (they sleep offline), so a day away still fills the island and the 24 h cap holds.
- Buildings and ages: each age has three buildings on fixed plots (passive coins, exploration, real-work coins), each with one bonus that the next age's building replaces, plus the landmark that moves the island from the Wilderness Age to Stone Age, Iron Age, Gunpowder Age and Cyber-Interstellar Age and unlocks the next age's buildings.
- **Blind packs**: 5 cards each.
- **Looks and decorations**: cosmetic, no stat effect.

Cards are not spent. The Discovery Archive is the long-term goal: each completed set raises a monument that shows the date and day it was earned. Cards give no stat bonus.

### 1.2 Design targets (all numbers are derived from these)

| Target | Value | Why |
|---|---|---|
| Unit of price | 1 h of base passive = 100 coins | Every price reads as "hours of idling" |
| Utility share of daily coins | ≥ 25% on day 1, about 20% in week 8 (≥ 19%) | Utility first: real work must visibly pay. Upgrades have no cap, so the share slowly falls |
| Passive share of daily coins | 20–35% at start | Idle genre: progress while away, but it must not make work pointless |
| First upgrade | In session 1 | Teach the spend loop during onboarding |
| First pet | Within the first week (about day 4) | Hands the trash chore over early (Prototype 2 risk PR1) |
| Pets keep the island clean | Before day 35 (model: day 25) | Automation is earned, not given |
| Stone Age | Within week 1 (model: day 5) | The first visible change of the island comes early |
| Monuments | Spread out: Life Traces first, then Odd Records, then System Memory | Three separate highlights instead of one |
| Soft ending | About week 8: Cyber-Interstellar Age and the Meme reveal | Decided December 1, 2026 |
| No coin loop | Packs never pay for packs | GDD rule |

### 1.3 Typical player (assumption)

- The app stays on through a 1–3 h work block; about 3 short check-ins a day, 10 h overnight gap. Chest finds: about 4.8 a day at base discovery time (from the v1 session model).
- 5 to-dos and 2 Pomodoros (2 × 25 min) a day; all trash cleared (by hand early, by pets later).
- Spending: 1 shop pack a day; the rest split 35% upgrades (coin rate 50%, exploration 25%, luck 25%), 10% buildings, 35% landmarks, 10% pets and pet levels, 10% looks and decorations.

Replace this profile with real usage after device tests.

## 2. Parameters

Shared values (unchanged from v1):

| Parameter | Value | Why |
|---|---|---|
| Base passive rate | 100 coins/h | Anchor unit. 2,400/day = about 35% of day 1. |
| Offline cap | 24 h continuous | GDD 5.5. No extra reward for staying away longer. |
| To-do reward | 250 | Worth 2.5 h of passive. |
| Rewarded to-dos per day | 10 | Voice to-dos are free to create; cap = 2x typical use. |
| Pomodoro | 24 coins per active focus minute (25 min = 600) | 30% early-end rule, paid pro rata; at most 100 rewarded minutes a day (section 8.10). |
| Daily login | 300 + 3 cards every 5th day | Worth 3 h of passive. |
| Chests on island / rewards per chest | 3 / 3 | GDD 5.1. |
| Discovery time | 5 h per chest | About 5 chests a day. |
| Coin reward | 150 per slot | Worst chest = 450. |
| Blind pack | 5 cards, 3,000 coins | Worth 30 h of passive. |
| Duplicate values | 50 / 100 / 250 | 5 Specials = 1,250 < 3,000. |

v2 values (Params rows 77 onward):

| Parameter | Value | Why |
|---|---|---|
| Card pool | 54 = 3 sets of 18 (Life Traces / Odd Records / System Memory) | GDD 5.3: the three rarities are the three archive types. |
| Rarity weights | 72% / 21% / 7% | Life Traces set done around days 6–9, Odd Records around days 18–24, System Memory around days 43–50. |
| Special pity | 70 draws without a new System Memory card, then the next draw is one | Caps bad luck at 18 × 70 = 1,260 draws, about day 56. |
| Chest slot weights (luck 0) | coins 70% / card 25% / pack 5% | The archive fills over 8 weeks; about 1.5 cards per chest at the start. |
| Coin rate upgrade | 500 × 1.45^(L-1), +10 coins/h each, no cap | Payback slows every level. |
| Exploration upgrade | 800 × 1.5^(L-1); discovery time × 0.92 per level, no cap | Never reaches 0. |
| Luck upgrade | 1,000 × 1.6^(L-1); coin weight × 0.95 per level, no cap; the freed weight goes 80% to cards, 20% to packs | The coin weight never reaches 0, so the worst chest is still 3 coin rewards. This is the "chest contents shift from coins to cards" (GDD 5.1). |
| Auto exploration | 1,000 coins, one-time unlock; then on / off | Bought on day 1; manual exploration pay is open (GDD Q21). |
| Trash | 48 a day, 5 coins each | Also paid when a pet clears it. |
| First pet | 1,500 | Every pet costs 1,500; pets differ only in looks. |
| Pet levels | Level L+1 costs 500 × 1.5^(L-1); clears one piece every 60 × 0.9^(L-1) min; no cap | Level 1 cancels half of the regrowth; level 8 (29 min) keeps the island clean. Only one pet is with the Player, and it clears only while the app is open (it sleeps offline). This is the speed target: the build shows it as N pieces every X min (placeholders). |
| Landmarks | Stone Age 8,000; Iron Age 30,000; Gunpowder Age 45,000; Cyber-Interstellar Age 70,000 | Unlocks after the current age's three buildings. Day 5, about day 17, about day 32, about day 52. |
| Buildings | 3 per age on fixed plots; 500 / 2,500 / 3,500 / 5,000 / 8,000 each; bonus +5% / 8% / 10% / 12% / 15% | Plot 1 passive coins, plot 2 chests found, plot 3 to-do and Pomodoro coins (paid on top of the Pomodoro daily cap of 100 min / 2,400 coins). A new age's building replaces the old one and its bonus. Bought in plot order; each age's three are done before the next age (day 4 / 15 / 27 / 43). |

Exploration and luck never change the passive rate (GDD 6.2).

## 3. Sources and Sinks (Long Run)

### 3.1 Sources per day

| Source | Day 1 | Day 28 | Day 56 |
|---|---|---|---|
| Passive | 2,400 | 5,016 | 5,796 |
| Chest coins | 1,512 | 2,122 | 2,426 |
| Duplicates | 0 | 1,928 | 2,369 |
| Trash | 240 | 240 | 240 |
| To-do | 1,250 | 1,375 | 1,400 |
| Pomodoro (2 × 25 min) | 1,200 | 1,320 | 1,344 |
| Daily login | 300 | 300 | 300 |
| **Total** | 6,902 | 12,301 | 13,875 |
| Utility share (To-do + Pomodoro) | 35.5% | 21.9% | 19.8% |

About 658,000 coins are earned in 8 weeks. Building bonuses raise passive, chest and real-work coins by up to 15%. Card draws per day grow from about 13 to 30 as exploration and luck rise.

### 3.2 Sinks

| Sink | Coins | Notes |
|---|---|---|
| Shop packs | 3,000 a day in the model | About 168,000 in 8 weeks |
| Landmarks | 153,000 in total (8,000 + 30,000 + 45,000 + 70,000) | The model reaches the Cyber-Interstellar Age on day 52 |
| Buildings | 42,500 spent by day 56 (10% share, about 49,000) | All three buildings of each age before the next age; the cyber-interstellar ones come after the soft ending |
| Upgrades | No cap; about 172,000 budgeted by day 56 | Coin rate 11, exploration 8, luck 6 on day 56 |
| Pets and pet levels | About 49,000 budgeted by day 56 | Pet level 10 |
| Looks and decorations | 10% of free coins (about 49,000) | Prices in 8.8 are placeholders |

## 4. Upgrade and Pet Curves (no level cap)

Cost of level L = ROUND(Base × Growth^(L-1), -1). Levels 1–12 shown; the curves continue.

| Level | Coin rate cost | Coins/h after | Exploration cost | Discovery h after | Luck cost | Slot weights after (coins / card / pack) | Pet cost (level L) | Pet min per piece |
|---|---|---|---|---|---|---|---|---|
| 1 | 500 | 110 | 800 | 4.60 | 1,000 | 66.5% / 27.8% / 5.7% | 1,500 (buy) | 60.0 |
| 2 | 730 | 120 | 1,200 | 4.23 | 1,600 | 63.2% / 30.5% / 6.4% | 500 | 54.0 |
| 3 | 1,050 | 130 | 1,800 | 3.89 | 2,560 | 60.0% / 33.0% / 7.0% | 750 | 48.6 |
| 4 | 1,520 | 140 | 2,700 | 3.58 | 4,100 | 57.0% / 35.4% / 7.6% | 1,130 | 43.7 |
| 5 | 2,210 | 150 | 4,050 | 3.30 | 6,550 | 54.2% / 37.7% / 8.2% | 1,690 | 39.4 |
| 6 | 3,200 | 160 | 6,080 | 3.03 | 10,490 | 51.5% / 39.8% / 8.7% | 2,530 | 35.4 |
| 7 | 4,650 | 170 | 9,110 | 2.79 | 16,780 | 48.9% / 41.9% / 9.2% | 3,800 | 31.9 |
| 8 | 6,740 | 180 | 13,670 | 2.57 | 26,840 | 46.4% / 43.8% / 9.7% | 5,700 | 28.7 |
| 9 | 9,770 | 190 | 20,500 | 2.36 | 42,950 | 44.1% / 45.7% / 10.2% | 8,540 | 25.8 |
| 10 | 14,170 | 200 | 30,750 | 2.17 | 68,720 | 41.9% / 47.5% / 10.6% | 12,810 | 23.2 |
| 11 | 20,540 | 210 | 46,130 | 2.00 | 109,950 | 39.8% / 49.1% / 11.0% | 19,220 | 20.9 |
| 12 | 29,790 | 220 | 69,200 | 1.84 | 175,920 | 37.8% / 50.7% / 11.4% | 28,830 | 18.8 |

Trash regrows at one per 30 min, so a single pet keeps the island clean from level 8 while the app is open. Pets sleep offline, so a day away still fills the island (24 h cap).

## 5. Chests, Packs, Archive and Duplicates

- Each chest rolls 3 slots (weights in section 4). The worst chest is 3 coin slots = 450 coins at every luck level.
- Each card drawn is Common / Treasured / Special at 72% / 21% / 7%, then a uniform card of that set (18 each). Pity: after 70 draws without a new System Memory card, the next draw is one the player does not own.
- Duplicates pay 50 / 100 / 250. Expected duplicate value per pack is far below the pack price, so packs never fund packs.
- A completed set raises its monument for free; the monument shows the date and day it was earned.

## 6. Constraint Checks (Long Run)

All 11 checks pass (Long Run sheet, column AM).

| Rule | Result | Values |
|---|---|---|
| Stone Age within week 1 | Pass | Day 5 |
| Cyber-Interstellar Age in week 8 (days 49–56) | Pass | Day 52 |
| Meme reveal in weeks 7–8 (days 42–56) | Pass | Day 42 (17.5 of 18 expected); all 18 by day 56 |
| Monuments are spread out | Pass | Day 6 < day 18 < day 42 |
| Utility share ≥ 25% on day 1 | Pass | 35.5% |
| Utility share ≥ 19% on day 56 | Pass | 19.8% |
| Pets keep the island clean (app open) before day 35 | Pass | Day 25 |
| Worst chest is still 3 coin rewards | Pass | Coin weight 51.5% on day 56 |
| Rarity weights sum to 100% | Pass | 100% |
| No loop: 5 Special duplicates < 1 pack | Pass | 1,250 < 3,000 |
| Each age's 3 buildings are done before the next age | Pass | Day 4 / 15 / 27 / 43, before day 5 / 17 / 32 / 52 |

## 7. Eight-Week Pacing (expected values, end of week)

| Week | Income that day | Coins earned (total) | Utility share | Coin rate / exploration / luck | Pet level (min per piece) | Age | Life Traces / Odd Records / System Memory owned | Sets complete |
|---|---|---|---|---|---|---|---|---|
| 1 | 9,419 | 59,135 | 27.3% | 5 / 2 / 2 | 3 (48.6) | Stone Age | 17.8 / 12.8 / 6.1 | 1 |
| 2 | 10,922 | 130,998 | 23.6% | 7 / 4 / 3 | 6 (35.4) | Stone Age | 18 / 16.9 / 10.8 | 1 |
| 3 | 11,631 | 209,760 | 22.7% | 8 / 5 / 4 | 7 (31.9) | Iron Age | 18 / 17.8 / 14.0 | 2 |
| 4 | 12,301 | 292,945 | 21.9% | 9 / 6 / 5 | 8 (28.7) | Iron Age | 18 / 18 / 15.9 | 2 |
| 5 | 12,670 | 379,905 | 21.3% | 10 / 6 / 5 | 9 (25.8) | Gunpowder Age | 18 / 18 / 17.0 | 2 |
| 6 | 13,051 | 470,439 | 20.6% | 10 / 7 / 6 | 9 (25.8) | Gunpowder Age | 18 / 18 / 17.5 | 3 |
| 7 | 13,371 | 563,178 | 20.5% | 11 / 7 / 6 | 10 (23.2) | Gunpowder Age | 18 / 18 / 17.8 | 3 |
| 8 | 13,875 | 658,431 | 19.8% | 11 / 8 / 6 | 10 (23.2) | Cyber-Interstellar Age | 18 / 18 / 18 | 3 |

Milestones (first day): first pet day 4, Stone Age day 5, Life Traces set day 6, Odd Records set day 18, Iron Age day 17, pets keep the island clean (app open) day 25, Gunpowder Age day 32, System Memory (Meme reveal) day 42, Cyber-Interstellar Age day 52. Buildings: all three of each age by day 4 (wild land), 15 (Stone Age), 27 (Iron Age) and 43 (Gunpowder Age).

## 8. MVP Subset (build history)

Kept as the record of the MVP build (November 2026). "The re-tune" below means the MVP re-tune (formerly open question 11), which the v2 Long Run model (sections 1–7) now covers for the full design.

The MVP build (section 9.3, Production Scope) cuts several systems that the full economy relies on. The MVP numbers are in the MVP value column on the Params sheet. The MVP Summary and MVP Timeline sheets recalculate from that column, so the full design above is unchanged.

### 8.1 What is cut and why

| System | MVP | Why | Economy impact |
|---|---|---|---|
| Daily login | Out | Needs multi-day play; cannot be shown in a 10-minute demo | −300 coins/day, no 5-day cards |
| Pomodoro | Icon only, no function (D7). Back in the build in Prototype 2 (8.10); the workbook MVP column now pays 2 × 25 min | Timer and rewards are not needed to prove the loop | Prototype 2: +1,200 coins/day |
| Exploration, Luck | Out | One stat proves the spend loop | Coin Rate is the only coin sink |
| Shop packs | In (build): "Buy a pack" in the Collection, 3,000, opens at once. Workbook: still out | Added after device test 4 so coins have a second use | Packs no longer come only from chests; the card budget and pacing must be remodeled in the re-tune |
| Cosmetics | In (build): outfits, clothing colors, pets at placeholder prices (8.8). Workbook: not modeled | Added after device test 4 | A new coin sink with no stat effect; competes with Coin Rate for coins |
| Kept | In | Passive income with the 24 h offline cap. To-do. Onboarding with the tutorial chest (GDD 9.5). 1 island with 3 chest slots and a chest progress bar. Packs from chests. Duplicates. 54-card pool (18 / 18 / 18) in the build; the workbook still uses 9 (3 / 3 / 3). Coin Rate. | - |

### 8.2 Changed parameters

| Parameter | Full | MVP | Why |
|---|---|---|---|
| Login coins / bonus cards | 300 / 3 | 0 / 0 | Cut |
| Pomodoros per day | 2 (25 min) | 2 (25 min) | Was 0 (D7, icon only); same as full since Prototype 2 (8.10) |
| Exploration / Luck max level | 5 / 5 | 0 / 0 | Cut |
| Pack spend share | 25% | 0% | Workbook: no shop. The build sells packs (3,000); the share is to be set in the re-tune |
| To-do reward | 250 | 320 | To-do is the only utility source left. Keeps utility ≥ 25% at start and ≥ 20% at the day-7 level |
| Coin reward per chest slot | 150 | 100 | Otherwise chest coins outgrow To-do coins |
| Chest slot weights (coins / card / pack) | 78 / 20 / 2 | 73 / 22 / 5 | Chests carry the whole card budget: 1.4 cards per chest, and 1 chest in 7 holds a pack |
| Card pool (Common / Treasured / Special) | 5 / 3 / 1 | 18 / 18 / 18 (build); 3 / 3 / 3 (workbook) | D6 changed November 7: 54 cards, 18 per rarity (one 6 × 3 page per rarity). The workbook still models 9 cards |
| Rarity weights (Common / Treasured / Special) | 79 / 20 / 1 | 60 / 30 / 10 | 3 Specials instead of 1. At 3.3% per Special card and about 7 draws a day, P(complete) is under 50% after day 6 and over 50% after day 7 |
| Special pity | Guaranteed by draw 100 | 25 draws without a new Special | Pity rule: after N draws without a new Special, the next draw is a Special the player does not own. The forced draw is the 26th, so the worst case for 3 Specials is draw 78 (about day 10; earlier drafts said 75). With the build's 18 Specials the worst case is draw 468, far past week 1: weights and pity were not re-tuned for 54 cards |
| Coin Rate level-1 cost | 500 | 250 | Cheaper than one to-do, so the onboarding to-do alone pays for level 1 |
| Coin Rate cost growth | 1.45 | 1.21 | Coin Rate is the only sink, so a level must stay affordable every day of week 1 |
| Coin Rate max level | 10 | 20 | The only sink must last past week 1 (total 52,700) |
| Coin Rate effect per level | +10 coins/h | +5 coins/h | 20 levels still top out at 2x income |

All other values match the full design. The tutorial chest is the same as in the full design: 500 coins, 1 Common and 1 pack. The pack price (3,000) is kept only for the duplicate rule.

### 8.3 MVP sources and sinks (typical day 2+)

| Source | Coins/day at start | Share | Coins/day at day-7 level (Coin Rate 19) | Share | Coins per hour at start |
|---|---|---|---|---|---|
| Passive | 2,400 | 43% | 4,680 | 59% | 100 |
| Chest coins | 1,051 | 19% | 1,051 | 13% | 44 |
| To-do | 1,600 | 29% | 1,600 | 20% | 67 |
| Duplicates | 560 | 10% | 560 | 7% | 23 |
| **Total** | **5,611** |  | **7,891** |  | **234** |

- Chests: 4.8 per day, giving 6.8 card draws and 0.7 packs per day.
- The only sink is Coin Rate: 20 levels, 52,700 coins in total, which is 9.4 days of start income.

MVP Coin Rate curve: cost of level L = ROUND(250 × 1.21^(L-1), -1).

| Level | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|---|
| Cost | 250 | 300 | 370 | 440 | 540 | 650 | 780 | 950 | 1,150 | 1,390 |
| Coins/h after | 105 | 110 | 115 | 120 | 125 | 130 | 135 | 140 | 145 | 150 |

Levels 11–20 cost 1,680 to 9,350 each.

MVP chest slots and rarity:

| Slot | Weight | Payout |
|---|---|---|
| Coins | 73% | 100 coins |
| Card | 22% | 1 card |
| Blind pack | 5% | 5 cards |

| Rarity | Cards | Weight | Chance of one specific card |
|---|---|---|---|
| Common | 3 | 60% | 20% |
| Treasured | 3 | 30% | 10% |
| Special | 3 | 10% | 3.3% (pity: a new Special after 25 draws without one) |

### 8.4 Seven-day MVP pacing (hourly model, end of each day)

| Day | Coins earned | Coin Rate lvl (end) | Levels bought | Chests opened (total, incl. tutorial) | Packs from chests (total, expected) | Cards owned (of 9) | P(complete) |
|---|---|---|---|---|---|---|---|
| 1 | 4,763 | 8 | 8 | 3 | 1.3 | 5.2 | 0% |
| 2 | 6,662 | 12 | 4 | 8 | 2.1 | 6.6 | 4% |
| 3 | 7,093 | 14 | 2 | 13 | 2.8 | 7.3 | 12% |
| 4 | 7,371 | 16 | 2 | 18 | 3.6 | 7.8 | 23% |
| 5 | 7,267 | 17 | 1 | 22 | 4.2 | 8.0 | 32% |
| 6 | 7,758 | 18 | 1 | 27 | 4.9 | 8.3 | 43% |
| 7 | 7,890 | 19 | 1 | 32 | 5.7 | 8.4 | 53% |

MVP Timeline milestones (hour 0 = install at 08:00):

- Hour 0: onboarding, tutorial chest and pack, first upgrade.
- Hour 6: half the collection; Coin Rate level 5.
- Hour 24: Coin Rate level 10.
- Hour 150: collection complete for half of all players.
- 168 h total: 32 chests opened, 50,365 coins earned.

### 8.5 MVP checks

All 22 MVP checks passed in the November 1 model (MVP Summary sheet). Since the Pomodoro came back (8.10, November 30), 21 of 22 pass: "Coin Rate not maxed in week 1" fails (level 20 on day 7). The table below is the November 1 state.

| Rule | Result | Values |
|---|---|---|
| Cut systems pay nothing | Pass | 0 |
| 5 Special duplicates < 1 pack | Pass | 1,250 < 3,000 |
| Duplicate value rises with rarity | Pass | 50 < 100 < 250 |
| Minimum chest = 3 coin rewards | Pass | 300 coins; coin weight 73% |
| Offline = rate × min(t, 24 h) | Pass | 30 h pays 2,400 |
| Rarity weights sum to 100% | Pass | 100% |
| D6: 9 cards, 3 per rarity | Pass | 3 / 3 / 3 |
| Utility (To-do only) ≥ 25% at start | Pass | 28.5% |
| Utility ≥ 20% at the day-7 level | Pass | 20.3% |
| Passive ≥ 20% at start | Pass | 42.8% |
| First upgrade in session 1 | Pass | 1 to-do + 30 min = 370 ≥ 250 |
| Tutorial chest gives the first pack in session 1 | Pass | 1 pack |
| Collection not finished before about day 7 | Pass | P(complete after day 6) = 43% |
| Collection close by day 7 | Pass | 8.4 of 9 cards expected |
| Coin Rate not maxed in week 1 | Pass | Level 19 of 20 |
| A Coin Rate level bought every day of week 1 | Pass | Fewest per day = 1 |
| Demo: level 1 not affordable before the to-do | Pass | 5 < 250 |
| Demo: level 1 affordable at step 11 | Pass | about 948 ≥ 250 |
| Demo tier 2: one chest in about 5 min | Pass | 300 s |
| Demo tier 2: coins about 2/s | Pass | 1.75/s at Coin Rate 1 |
| Demo tier 3: one chest in 10 s | Pass | 10 s |
| Demo tier 3: 30 s fills all 3 chest slots | Pass | 3 |

### 8.6 Time and settlement rules (D4, D9)

- **Real exit only.** Only an app close or a system kill is a real exit. The next launch shows the offline earnings window (before the Start screen): saved rate × min(away time, 24 h). There is no minimum away time, so 10 s counts.
- **Pause is not an exit.** A pause of any length (startTodo, system dialogs, screen off, glasses off) stays the same session. On resume, the coins and chest discovery for the paused time are added silently, with the same 24 h cap. The economy formula is the same as offline income; only the window is skipped.
- **Fractional coins.** The balance is stored as a fraction (double). Only the offline earnings window shows decimals (5; logs keep 10); the HUD shows whole coins, rounded down.
- **Clock.** Elapsed time comes from the glasses' system time, computed in UTC. A negative elapsed time counts as 0.
- **Chest search.** Offline and paused time only find chests up to the 3 slots. The chest progress bar shows the progress on the next chest. When all 3 slots are full, the search stops until a chest is opened.

### 8.7 Ten-minute demo beats (fresh install or after Reset)

There is no prepared demo save. Every number below is an expected value at 1x unless the speed column says otherwise. The tutorial chest is found after a fixed onboarding delay, not after the 5 h discovery time. Normal chest search starts when onboarding ends; at 1x it takes 5 h per chest, so a normal chest find is shown only at tier 2 or 3.

| Time | Speed | Demo step | What the audience sees | Coins after |
|---|---|---|---|---|
| 0:00–0:15 | 1x | 1 Start | No save, so onboarding starts | 0 |
| 0:15–1:30 | 1x | 2 Controls | One hint card per gesture | about 2 |
| 1:30–2:30 | 1x | 3 Set anchor | Create and name the Work zone; walk away and back | about 4 |
| 2:30–3:00 | 1x | 4–5 Add + finish To-do | To-do tagged (Work)-; finish it: +320 | 325 |
| 3:00–3:30 | 1x | 6 Tool menu | Menu below the forward view | about 326 |
| 3:30–4:30 | 1x | 7–8 Island + tutorial chest | Progress bar fills over the onboarding delay; chest gives +500, 1 Common and 1 pack | about 827 |
| 4:30–5:30 | 1x | 9–10 Pack + collection | 5 cards: about 3 NEW and 2 duplicates (about +118). Collection shows about 4 of 9. With the build's 54 cards almost every card is NEW (about 6 of 54, duplicate coins about 0), so coins are about 830 | about 948 (9-card model) |
| 5:30–6:00 | 1x | 11 Upgrade | Buy Coin Rate level 1 (−250). HUD goes from 100 to 105 coins/h. 3 levels would be affordable | about 698 |
| 6:00–7:00 | 60x, then 1800x | Normal play (optional showcase) | 60x for about 15 s: "60x DEMO" badge, about 1.75 coins/s, the bar moves. Then 1800x for 30 s: one chest every 10 s, all 3 slots full, +1,575 coins. Open one chest (about +219 coins and 1.6 cards). Back to 1x; the badge disappears | about 2,500, about 5 more levels affordable |
| 7:00–8:30 | 1x | 12 Quit + re-enter | Closed for 30 s. Offline earnings window "+0.87500" (105/h × 30 s), then Start. Coins, cards, level, task and chest state are unchanged | previous + 0.875 |
| 8:30–9:30 | 1x | 13 Reset | Two confirmations, back to step 1 | 0 |
| 9:30–10:00 | - | Buffer | - | - |

Demo tiers (income multiplier on passive coins and chest discovery only; values at Coin Rate level 1):

| Tier | Multiplier | Game hours per real minute | Coins per real second | One chest | 3 slots from empty |
|---|---|---|---|---|---|
| 1 | 1x | 0.017 | 0.03 | 5 h | 15 h |
| 2 | 60x | 1 | 1.75 | 5 min | 15 min |
| 3 | 1800x | 30 | 52.5 | 10 s | 30 s |

"Skip offline N hours" runs one normal settlement: 8 h at Coin Rate 1 gives 840 coins and 1 chest found (24 h cap).

QA reference for the 9.2b acceptance (passive income and chest discovery only: Coin Rate 1, nothing spent, no to-dos, slots start empty). The Timeline sheet also includes to-dos, sessions and purchases, so use this table to check the demo multiplier:

| Game hours | Passive coins | Chests found (max 3) | Real time at 60x | Real time at 1800x |
|---|---|---|---|---|
| 1 | 105 | 0 | 1 min | 2 s |
| 5 | 525 | 1 | 5 min | 10 s |
| 10 | 1,050 | 2 | 10 min | 20 s |
| 15 | 1,575 | 3 | 15 min | 30 s |
| 24 | 2,520 | 3 | 24 min | 48 s |

### 8.8 Shop and cosmetic prices in the build (placeholders)

Set in code on November 7, 2026, not derived from the targets in 1.2. Read in "hours of base passive" (100 coins = 1 h).

| Item | Price | Hours of base passive |
|---|---|---|
| Blind pack ("Buy a pack", Collection) | 3,000 | 30 |
| Outfits: Explorer / Long dress / Overalls / Hooded cloak | 0 / 0 / 1,000 / 2,500 | 0 / 0 / 10 / 25 |
| Clothing colors: Cyan / Green / Gold / Silver / Purple / Pink | 0 / 0 / 500 / 800 / 1,200 / 2,000 | 0 / 0 / 5 / 8 / 12 / 20 |
| Pets: Cat / Dog / Bird / Turtle | 1,500 each (one price since December 6, 2026) | 15 each |
| All cosmetics | 14,000 | 140 (about 2.5 days of MVP start income) |

Cosmetics have no stat effect. Buying them delays Coin Rate levels, which the MVP pacing in 8.4 does not model.

### 8.9 Trash coins (Prototype 2)

**The trash prototype (November 22, 2026)** pays trashCoinsPerUnit = 5 coins per piece cleared. Design: one piece every 30 min, 48 = 24 h (the offline cap). A full day of trash pays 48 × 5 = 240 coins, about 2.4 h of base passive income (100 coins/h). Not in the workbook yet; part of the re-tune.

### 8.10 Pomodoro in the build (Prototype 2, decided November 30, 2026)

The Pomodoro was icon only in the MVP (D7). It is now a working tool in the build (Prototype 2 Scope P7, P8). The rule is the full-design rate, so no new price was invented: **24 coins per active focus minute.**

| Rule | Value | Why |
|---|---|---|
| Default length | 25 min focus / 5 min break, 15 min long break after every 4 | Classic Pomodoro. No study shows one length is best; fixed breaks did as well as or better than self-chosen ones (Prototype 2 Scope P7) |
| "Long focus" preset (Settings) | 50 / 10, 15 min long break after every 2 | Some people focus longer; same 100-min cycle |
| Reward | 24 coins per active focus minute: 25 min = 600, 50 min = 1,200 | Same rate as the full design (GDD 5.4). 600 = 6 h of base passive, about 1.9 to-dos (320). The preset does not change the economy |
| Early end (Stop) | ≥ 30% active: pro rata; below 30%: nothing, the Stop button warns first | GDD 5.4 rule, decided November 1 |
| Pause | Paused time does not count | GDD 5.4 |
| App paused (glasses off, startTodo) | Timer keeps running | D4: a pause is not an exit; the player is likely working |
| Real exit (app closed or killed) | Early end at the exit time (last credit before the launch settlement), then the timer resets | GDD "reopening resets it", without losing focus already done. The coins are part of the offline earnings window |
| Daily cap | 100 rewarded focus minutes per local calendar day (max 2,400 coins) | The timer cannot check that the player really focuses; one full cycle a day is paid |
| Demo slot | Phase lengths divided by the demo multiplier, at most 60x (25 min = 25 s); coins per configured minute | Shown in class; 1800x would shrink a 25-min session to under 1 s |

Workbook (November 30): Pomo_Work_Min 45 → 25 and Pomos_Per_Day 1 → 2 in both columns (the MVP column no longer cuts the Pomodoro), new Pomo_Daily_Cap_Min = 100 and check 20 (typical focus fits the cap). MVP Summary start day: passive 2,400 + chest coins 1,051 + To-do 1,600 + Pomodoro 1,200 + duplicates 560 = 6,811 (with trash 240, not modeled: about 7,050). Utility 41% at start and 30% at the day-7 level, passive 35%: inside the targets in 1.2 (utility ≥ 25%, passive 20–35%), passive at its upper bound.

**One MVP check now fails:** "Coin Rate (only sink) not maxed in week 1": the extra 1,200 a day reaches Coin Rate level 20 of 20 on day 7 (was 19). In the build Coin Rate is no longer the only sink (shop packs 3,000, cosmetics 19,000; 8.8), which the workbook does not model, so this is left to the re-tune instead of being patched here. The MVP raised the To-do reward from 250 to 320 because the Pomodoro was cut (8.2); lowering it back is the other lever in that re-tune.

## 9. Open Questions

1. **To-do farming.** Accept a daily cap of 10 rewarded to-dos? Also consider no reward for a to-do completed less than 1 min after creation.
2. **Login clock abuse.** Changing the system date grants extra login days. Accept, or require monotonic time?
3. **Utility rewards do not scale.** Upgrades have no cap, so the utility share falls from 35% (day 1) to 19.5% (day 56). Option: pay "N hours of current passive rate" for to-dos and focus. Decide before the playtest.
4. **Player profile is a guess.** Session count, gaps and spending shares drive the pacing. Replace them with device-test data.
5. **Expected values only.** With 7% System Memory and pity at 70, individual players differ by weeks. Run a Monte Carlo pass before the user study.
6. **Manual exploration and chest unlock (GDD Q21).** The Long Run model assumes auto exploration and chest finding from day 1. How much a manual trip pays is not modeled yet; chest finding is open from the start (GDD 5.1), as the model assumes.
7. **Decoration and look prices.** The four landmarks and the 15 normal buildings are priced. Decorations and looks (8.8 placeholders) need prices from a target, e.g., one cosmetic every 1–2 days.
8. **After the soft ending.** No-cap upgrades and decorations keep a coin sink, but every draw becomes a duplicate. Later: a new archive set or a new cycle after the Cyber-Interstellar Age.
9. **Tutorial chest and the 3 slots.** The build places the tutorial chest in a free chest area but does not count it as one of the 3 island slots; normal search starts at 0 found chests when onboarding ends.
10. **v1 sheets.** Sources & Sinks, Upgrades, Constraint Checks, 7-Day Sim, Timeline and the MVP sheets still model v1 and the MVP. Decide whether to retire them once Long Run is playtested.

## Appendix A: working notes (v1 derivation)

Merged from the former Economy_Draft_Notes.md (November 22, 2026). How the numbers were derived and how to change them.

### A.1 Derivation chain

1. **Base rate 100/h.** This sets the unit. A day of passive = 2,400.
2. **To-do 250, Pomodoro 1,080 (45 min).** From the utility-share target. 5 to-dos + 1 Pomodoro = 2,330/day, about equal to passive, which gives about 32% of the day once chests are added. The Pomodoro is priced at 24 coins per focus minute (45 × 24 = 1,080, about 4.3 to-dos) because focus is the behavior we most want.
3. **Discovery 5 h.** Offline search finds at most 3 chests per gap, so gap length sets the chest count. 6 h day gaps find 1 chest, a 10 h night finds 2, and online time adds about 0.3. That gives about 5 chests/day and a chest waiting at most session starts. 3 h would give about 8/day and flood rewards.
4. **Chest weights 78 / 20 / 2.** From the card budget. To finish 9 cards around day 7 with a 1% Special, the player needs about 12 draws/day in total: about 5 from chests and the rest from shop packs. 3 slots × (20% card + 2% × 5-card pack) = 0.9 cards per chest. The GDD example 50:35:15 gives 3.3 cards per chest and completes the pool on day 1.
5. **Coin reward 150.** Worth 1.5 h of passive per slot. A typical chest is worth about 3.5 h of idling, so opening one feels like a jump.
6. **Pack price 3,000.** Worth 30 h of passive, about 0.4 base days. With 25% of income going to packs that is about 1 pack every 1.5 days, i.e., about 3.5 draws/day, which closes the card budget from step 4.
7. **Rarity 79 / 20 / 1 + pity at 100.** Commons (15.8% each) are owned on days 1–2 and Treasured (6.7% each) on days 2–4. The single Special at 1% with about 12 draws/day gives P(complete by day 6) = 49%. Pity at draw 100 caps bad luck at about day 8.
8. **Duplicates 50 / 100 / 250.** GDD hard rule: 5 Specials (1,250) < 1 pack (3,000). Expected duplicate return is 310 per pack (about 10%), so duplicates soften bad luck but never fund packs.
9. **Upgrade curves.** Cost = Base × Growth^(L-1), effect linear, so payback slows every level:
- Coin rate level 1 costs 500 (5 h of passive) so it fits in session 1. Payback goes from 50 h (L1) to 1,417 h (L10). Max 2x income keeps utility ≥ 20%.
- Exploration starts more expensive (800) because it pays back in chests. Max −40% discovery time = about +60% chests.
- Luck is the collector upgrade, with the steepest curve (1.6x).
- All 20 levels = 70,900 = about 9 base days, so the week ends at 17/20.
10. **Tutorial 500 coins.** Back-solved: 500 + 1 to-do (250) + 30 min passive (50) = 800 ≥ cheapest upgrade (500).
11. **Login 300, To-do cap 10.** Login is a nudge (about 4% of income). The cap is 2x typical use, so only farming hits it.

### A.2 How to tune

- **Chests feel too rare or too common:** Disc_Base_H.
- **Collection too fast or too slow:** R_Special first, then W_Card_Base / Pack_Price.
- **Work feels pointless vs. idle:** raise Todo_Reward / Pomo_Reward, or lower CR_Step / CR_Max.
- After big cost changes, re-sort the purchase ladder on the Upgrades sheet (it is cheapest-first for the defaults).
- The Timeline schedule is set with Session_Hour_1..3.

### A.3 Workbook sheet guide

| Sheet | Use |
|---|---|
| Params | Change numbers here only (blue). Column E says why each value is what it is. |
| Sources & Sinks | Coins/day and share per source, at start vs. fully upgraded; sink totals in days of income |
| Upgrades | Cost / effect per level; purchase ladder (cheapest first) used by both sims |
| Constraint Checks | 20 TRUE/FALSE rules; one FALSE = something broke. Also the Pomodoro early-end payout table |
| 7-Day Sim | One row per day, expected values |
| Timeline | One row per hour (168), for the time-lapse demo. Light-blue headers = chart series; Events column = caption text; milestones under the table |
| MVP Summary | MVP subset: daily pacing, sources/sinks, 10-minute demo (fresh install) coin flow, demo tiers 1x / 60x / 1800x, QA reference per game hour, 22 MVP checks, Coin Rate ladder. Reads Params column F (M_ names) |
| MVP Timeline | Same hourly model on the MVP column |
| Long Run | v2 full design: 8 weeks, one row per day (income by source, upgrade / pet / age levels from the spending shares, expected archive cards per set), building columns AO:BB, milestones and 11 checks in columns AL:AM. Reads Params rows 77+ (V2_ names) |

MVP subset: Params column F holds the MVP value of every parameter. Orange = changed for the MVP (with the reason in column G); green = same as full. Change the full design in column B and the MVP follows, except for the orange cells.

MVP state (MVP Scope, November 1, 2026): tutorial chest is back (GDD 9.5 onboarding is in the MVP), so there is no pre-found chest. Card pool 3 / 3 / 3 (D6) with rarity 60 / 30 / 10 and pity 25 (a new Special after 25 draws without one). Coin Rate 250 × 1.21^(L-1), 20 levels, +5/h. Demo tiers are an income multiplier only (passive + chest discovery); offline settlement always runs on real time and only after a real exit (D4).

Pity model: Pity_Special = N draws without a new Special → the next draw is a new Special. Expected Specials owned = max(random-draw estimate, min(pool, INT(draws / N))); complete for sure at N × Special pool draws. With 1 Special (full design) this is the same as "guaranteed by draw N".

### A.4 Change log

- 2026-12-02 (Yaxin, GDD v1.4): buildings. Each era has 3 buildings on fixed plots (passive coins, exploration, real-work coins), +5 / 8 / 10 / 12 / 15% from wild land to the cyber-interstellar age, 500 / 2,500 / 3,500 / 5,000 / 8,000 each; a new era's building replaces the old one and its bonus; the next era's buildings unlock with the era building. New spending share V2_Share_Bld 10%, taken from upgrades (45% → 35%). Era buildings 8,000 / 30,000 / 45,000 / 70,000 keep the eras on day 5 / 17 / 32 / 52. Workbook: Params rows 110–121, Long Run columns AO:BB, new check row 27; 11/11 checks pass.
- 2026-12-01 (Yaxin, GDD v1.3): eras are wild land, stone age, iron age, gunpowder age and cyber-interstellar age; era buildings 8,000 / 30,000 / 40,000 / 65,000 (iron age day 18, gunpowder age day 32, cyber-interstellar age day 52; workbook: Params row 101 V2_Era_Gunpowder, Long Run milestones, 10/10 checks pass). Pets clear only while the app is open (they sleep offline), so the 24 h offline cap holds; trash coins are unchanged (the pile is cleared on return). Gold cards renamed Odd Records, story only (no rare decorations). Monuments show the date and day they were earned.
- 2026-12-01 (Yaxin, GDD v1.1): v2 full design for an 8-week soft ending. 54 cards = 3 archive sets of 18 (rarity 72 / 21 / 7, pity 70); chest weights 70 / 25 / 5; upgrades without a level cap (exponential cost, even effect; exploration and luck multiplicative so they never reach 0 or 100%); pets are the automatic trash clearing with levels (60 min × 0.9 per level, offline too); era buildings 8,000 / 40,000 / 95,000; Blueprints unlock rare decorations free; monuments per set; cards give no stat bonus. Workbook: new Params block (rows 77+) and Long Run sheet, 10 of 10 checks pass. Game renamed Meanwhile.
- 2026-11-30 (Yaxin, Prototype 2 Scope P7 / P8): the build has a working Pomodoro (section 8.10). Default 25 / 5 with a 15-min long break after every 4, optional 50 / 10; 24 coins per focus minute (full-design rate); 30% early-end rule also for a real exit; daily cap of 100 rewarded focus minutes; demo speed capped at 60x. Replaces the 200-coin placeholder. Workbook: Pomo_Work_Min 25, Pomos_Per_Day 2 (both columns), new Pomo_Daily_Cap_Min 100 and check 20; full-design checks all pass; MVP check "Coin Rate not maxed in week 1" fails (level 20 on day 7), left to the re-tune.
- 2026-11-21 (doc sync with the prototype, workbook unchanged): the build uses 54 cards (18 / 18 / 18, D6 changed November 7), sells blind packs (3,000) in the Collection and cosmetics at placeholder prices (section 8.8). Pity worst case corrected to draw 78 for 3 Specials (the 26th draw is forced). The workbook's MVP pacing still assumes 9 cards and no shop: re-tune pending.
- 2026-11-01 (GDD 3.3): full-design Pomodoro is an independent tool (not tied to zones, keeps running when the player leaves a zone), default 45 min, pause and skip allowed. Pomo_Work_Min 25 → 45. New Pomo_Coins_Per_Min = 24 (unchanged rule); Pomo_Reward is now derived (45 × 24 = 1,080, was 600). Profile Pomos_Per_Day 2 → 1, so daily focus time stays about the same (50 → 45 min) and fits in 1.5 h online. Early end and skip follow one rule: ≥ 30% active (13.5 min), paid pro rata. Utility share 31.8% at start, 22.4% fully upgraded; all checks still pass. MVP is unchanged (Pomodoro icon only).
- 2026-11-01 (Yaxin): Pomodoro skip = ending the current work segment early (same rule as early end). Below 30% of the work duration the game shows a confirmation prompt that ending now gives no reward. Full vs. pro rata at ≥ 30% stays open question 1.
- 2026-11-01 (Yaxin): open question 1 closed. Early end or skip at ≥ 30% pays pro rata to active focus time (same coins per minute); below 30% pays nothing (with the warning prompt); full completion pays the full reward. Matches Pomo_Prorate = 1, so no number or check changed. Remaining open questions renumbered.
- 2026-11-01: pets are a shop cosmetic counted as skins (no stat effect); listed under the skins sink, prices not set.
- 2026-11-01 (Yaxin): only one island; island themes are island skins sold in the shop. Cosmetics sink = character skin colors, pets, island skins / decorations (no stat effect, prices not set). Open questions reworded from "new island" to "new card pool or seasonal pool, new island skin".

## Appendix B: v1 one-week study model (November 2026)

The v1 full-design model: a 9-card pool (5 / 3 / 1), capped upgrades and a one-week study. Kept for reference; the workbook sheets Sources & Sinks, Upgrades, Constraint Checks, 7-Day Sim and Timeline still compute it.

### B.3 Sources and Sinks

#### B.3.1 Sources (typical day, day 2+)

| Source | Coins/day at start | Share | Coins/day fully upgraded | Share | Coins per hour (24 h day) at start |
|---|---|---|---|---|---|
| Passive | 2,400 | 31% | 4,800 | 44% | 100 |
| Chest coins | 1,685 | 22% | 2,363 | 22% | 70 |
| To-do | 1,250 | 16% | 1,250 | 12% | 52 |
| Pomodoro (2 × 25 min) | 1,200 | 15% | 1,200 | 11% | 50 |
| Daily login | 300 | 4% | 300 | 3% | 13 |
| Duplicates | 918 | 12% | 918 | 8% | 38 |
| **Total** | **7,753** |  | **10,832** |  | **323** |

- Utility share (To-do + Pomodoro): **32% at start, 23% fully upgraded** (workbook, November 30; was 32% / 22% with 1 × 45 min).
- Per online hour (1.5 h/day) the base day is worth about 4,890 coins.
- Chests: 4.8/day at start, 7.7/day with max exploration.

#### B.3.2 Sinks

| Sink | Coins | Days of base income |
|---|---|---|
| Coin rate, all 10 levels | 44,540 | 6.1 |
| Exploration, all 5 levels | 10,550 | 1.4 |
| Luck, all 5 levels | 15,810 | 2.2 |
| **All upgrades** | **70,900** | **9.7** |
| One blind pack | 3,000 | 0.4 |
| Skins: character skin colors, pets, island skins / decorations | Out of MVP; prices not set | - |

Skins (character skin colors, pets, island skins and decorations) are cosmetic shop items with no stat effect. There is only one island; island themes are sold as island skins. Because skins have no stat effect, they never change passive income, chests or luck. They are a late sink for coins once upgrades run out; price them after the post-MVP pool size is known.

### B.4 Upgrade Curve

Cost of level L = ROUND(Base × Growth^(L-1), -1). The effect grows linearly while the cost grows exponentially, so every upgrade pays back more slowly than the one before.

| Level | Coin rate cost | Coins/h after | Exploration cost | Discovery h after | Luck cost | Card / pack weight after |
|---|---|---|---|---|---|---|
| 1 | 500 | 110 | 800 | 4.6 | 1,000 | 21.5% / 2.4% |
| 2 | 730 | 120 | 1,200 | 4.2 | 1,600 | 23.0% / 2.8% |
| 3 | 1,050 | 130 | 1,800 | 3.8 | 2,560 | 24.5% / 3.2% |
| 4 | 1,520 | 140 | 2,700 | 3.4 | 4,100 | 26.0% / 3.6% |
| 5 | 2,210 | 150 | 4,050 | 3.0 | 6,550 | 27.5% / 4.0% |
| 6 | 3,200 | 160 | - | - | - | - |
| 7 | 4,650 | 170 | - | - | - | - |
| 8 | 6,740 | 180 | - | - | - | - |
| 9 | 9,770 | 190 | - | - | - | - |
| 10 | 14,170 | 200 | - | - | - | - |

### B.5 Chests, Packs, Rarity and Duplicates

#### B.5.1 Chest reward slots (each chest rolls 3 slots)

| Slot result | Weight (luck 0) | Weight (luck 5) | Payout |
|---|---|---|---|
| Coins | 78% | 68.5% | 150 coins |
| Card | 20% | 27.5% | 1 card |
| Blind pack | 2% | 4% | 5 cards |

- Expected per chest at luck 0: 2.3 coin slots (351 coins) and 0.9 cards.
- Worst chest: 3 coin slots = 450 coins (GDD floor).

#### B.5.2 Rarity (per card drawn, packs included)

| Rarity | Cards in pool | Weight | Chance of one specific card |
|---|---|---|---|
| Common (silver-gray) | 5 | 79% | 15.8% |
| Treasured (gold) | 3 | 20% | 6.7% |
| Special (purple) | 1 | 1% | 1.0% (guaranteed by draw 100) |

#### B.5.3 Duplicates

| Rarity | Coins per duplicate | 5 duplicates vs. pack price |
|---|---|---|
| Common | 50 | 250 < 3,000 |
| Treasured | 100 | 500 < 3,000 |
| Special | 250 | 1,250 < 3,000 |

Expected duplicate return per pack is 310 coins (about 10% of the price), so packs can never fund packs.

### B.6 Constraint Checks

All 20 checks pass with the current parameters (Constraint Checks sheet; check 20 "typical daily focus fits the Pomodoro cap" added November 30: 50 ≤ 100 min).

| Rule | Result | Values |
|---|---|---|
| 5 Special duplicates < 1 pack | Pass | 1,250 < 3,000 |
| Duplicate value rises with rarity | Pass | 50 < 100 < 250 |
| Minimum chest = 3 coin rewards (coin weight > 0 at max luck) | Pass | 450 coins; coin weight 68.5% |
| Offline = rate × min(t, 24 h) | Pass | 30 h away pays 2,400; 8 h pays 800 |
| No loop: all-Special pack of duplicates < pack price | Pass | 1,250 < 3,000 |
| No loop: expected duplicate return < pack price | Pass | 310 < 3,000 |
| Rarity weights sum to 100% | Pass | 100% |
| Exploration / luck do not change passive rate | Pass | - |
| Utility share ≥ 25% at start | Pass | 31.6% |
| Utility share ≥ 20% fully upgraded | Pass | 22.6% |
| Passive share ≥ 20% at start | Pass | 32.7% |
| Pomodoro early end pays no more per minute than full | Pass | 24 = 24 coins/min |
| To-do cap covers typical use | Pass | 10 ≥ 5 |
| First upgrade in session 1 | Pass | 800 ≥ 500 |
| First blind pack on day 1 | Pass | Tutorial pack |
| Collection not finished before about day 7 | Pass | P(complete after day 6) = 49% |
| Collection close by day 7 | Pass | 8.5 of 9 cards expected |
| Upgrades not all bought in week 1 | Pass | 17 of 20 |

### B.7 Seven-Day Pacing

#### B.7.1 Daily summary (expected values)

| Day | Coins earned | Upgrades owned (end) | Coin rate lvl | Shop packs (total) | Chests found | Cards owned (of 9) | P(complete) |
|---|---|---|---|---|---|---|---|
| 1 | 5,513 | 5 | 3 | 0 | 2.8 + tutorial | 5.3 | 0% |
| 2 | 7,719 | 8 | 4 | 1 | 5.2 | 7.2 | 5% |
| 3 | 8,378 | 11 | 5 | 1 | 5.7 | 7.6 | 12% |
| 4 | 8,630 | 13 | 6 | 2 | 6.3 | 8.1 | 25% |
| 5 | 9,495 | 15 | 6 | 3 | 7.1 | 8.3 | 39% |
| 6 | 9,885 | 16 | 7 | 4 | 7.7 | 8.5 | 49% |
| 7 | 10,051 | 17 | 7 | 4 | 7.7 | 8.5 | 54% |

#### B.7.2 Time-lapse milestones (Timeline sheet, hourly, hour 0 = install at 08:00)

| Hour | Day / time | Event |
|---|---|---|
| 0 | Day 1 08:00 | Install, tutorial chest, first upgrade |
| 6 | Day 1 14:00 | First island chest opened; half the collection (mostly from the tutorial pack) |
| 24 | Day 2 08:00 | Three chests waiting after the night |
| 37 | Day 2 21:00 | First shop pack |
| 48 | Day 3 08:00 | 10 upgrades owned, coin rate level 5 |
| 144 | Day 7 08:00 | Collection complete for half of all players |
| 167 | Day 8 07:00 | End: 42 chests opened, 62,423 coins earned, 17 upgrades |

The Timeline sheet has one row per hour (168 rows). It holds coin balance, cumulative coins per source, chests found and opened, expected cards owned, upgrade levels and an event label, ready for an animated chart.

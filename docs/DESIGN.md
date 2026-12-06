# Reel Empire: Idle Tycoon — game design

A fishing harbour idle tycoon for iPhone and iPad (landscape), Unity 6000.0.85f1, URP. Rushing
Technologies. Original names, places and characters only; nothing recreated from an existing game. Free models only
(CC0 first, CC BY credited in `CREDITS.md` and in the game). **No forced ads**: rewarded ads only, and only when the player taps for one; everything can be earned by playing.

Research behind this document: `docs/RESEARCH.md` (idle tycoon conventions, the existing fishing idle games and what
their players complain about, with sources).

## The pitch

Start with one rowboat on a quiet lake. Catch fish, haul them up the dock, clean and pack them, sell them at the
market. Hire skippers so it runs by itself, come back to a full till, and grow the harbour into a fleet that works six
waters from the lake to the Arctic. Every species caught goes into the book; the biggest hang in the trophy hall.

What sets it apart from the fishing idle games already in the store (hook clickers, seafood factories, carry-arcade
shops, cute villages, aquariums):

- a grounded 3D harbour diorama where the whole chain is on one screen, left to right: sea, dock, hall, market;
- a real choice in the processing hall (fresh, fillet, smoked, canned) against daily market prices;
- a species book driven by the real time of day, weather and season (bonuses, never penalties);
- a trophy hall as the visible, lasting reward;
- no forced ads: an ad only ever plays when the player taps for one (a Tide Boost, a second DOUBLE, a wrench), and nothing needs one.

## Pillars

1. **The loop is always visible.** Boats, haulers, hall and market on one screen; the weakest stage pulses and the
   guide points at it. A bottleneck is always solved by an upgrade the player can afford soon, never by a purchase.
2. **Something good every 30 seconds early, every session later.** First upgrade inside 10 seconds, first milestone
   inside 2 minutes, first skipper (free) inside 4.
3. **Generous free play.** Free chests and a daily gift on a timer. Doubling is never free: the welcome-back DOUBLE
   is for a watched ad (or always, with the Night Crew purchase).
   Crew cards come mostly from play; odds are printed; a pity counter guarantees the good ones.
4. **Fair purchases.** One-time permanent upgrades, a season pass, gems. No weekly subscription, no crew that only
   money buys, no pop-up offers at launch.

## The production chain (one harbour)

```
Berths 1..8  ->  Dock (haulers)  ->  Hall: Clean -> Fillet / Smoke / Can  ->  Market (trucks)
generators       transport           value multiplier, product choice        sells
```

- **Berths.** Each berth is a boat fishing one water with its own species table. Levels 1-400. A trip takes
  `TripTime`, brings `Catch` fish worth `Value` each to the berth's crate (capacity `Deck`). Berth n's base value is
  8x berth n-1's; its unlock costs 12x the previous unlock.
- **Dock.** Haulers carry crates from the berths to the hall: `count x capacity / round-trip`.
- **Hall.** Lines unlock in order: Clean (x1.5 value), Fillet (x2.5), Smokehouse (x4), Cannery (x6). Each line has a
  level (throughput). The player picks what the hall makes; what the hall can't keep up with is sold fresh, so nothing
  ever stalls.
- **Market.** Trucks sell what the hall puts out: `count x capacity / round-trip`. The day's market price favours one
  product by +50% (changes at local midnight).

Throughput of the chain is the minimum of its stages; the HUD's chain bar shows each stage's rate per minute.

### Numbers

- Level cost: `C0 x r^level`; r = 1.08 for berths, 1.10 for dock, hall lines and market.
- Output grows linearly with level, times milestone multipliers at levels 10, 25, 50, 100, 150, 200, 250, 300, 350,
  400 (alternating x2 value and x2 speed; an extra hauler/truck/angler at 25, 100, 200).
- Buy x1 / x10 / x100 / NEXT (to the next milestone) / MAX, with the closed-form bulk cost.
- Numbers on screen: K, M, B, T, then aa, ab, ac...; three significant digits.
- Money is a `double`. Time to the next unlock should grow 1.2-1.5x per step (`PacingTests` prints the timeline).

## Systems

1. **Waters.** Six in a row, each its own 3D scene, species and money: Stillwater Lake, Alder River, Gull Coast,
   Lantern Reef, The Deep, Frostmere (Arctic). Each water's prices and catches are its `Scale` times the Lake's.
   Gems, crew, renown, research, the book and trophies are global.
2. **Sailing on** (in place of rebirths since December 2026): with all eight docks open and the water's sail-on cost
   in cash (`Sim.SailCosts` x its scale), the fleet sails on to the next water. The water left behind stays behind:
   it stops earning and there is no going back. The next starts from one jetty. Older saves that renovated keep the
   x2s they earned.
3. **Renown** (global): a set amount for each water sailed on from (30, 120, 400, 1,200, 3,250: +2% income a point,
   x101 by Frostmere). It opens the **Skipper's Logbook** page by page (nothing is spent): away hours, boost length,
   crates, voyage speed, cheaper docks and levels.
4. **Skippers and crew.** A skipper per stage is hired for cash and runs it without taps (the first is free). Crew
   cards (Common, Rare, Epic, Legendary) are assigned to a stage: a passive bonus and an active ability (1-5 minutes,
   10-60 minute cooldown). Cards come from the free chest (every 4 hours), voyages, quests, the pass and events;
   copies level them; a sure Epic by the tenth chest and Captain Brannock (the Legendary) by the fortieth; odds printed on the chest.
5. **Species book.** 16 species per harbour in five rarities. Some only bite at night, in rain, in a storm or in one
   season. First catch pays gems; a finished page is +10% in that harbour. Each species keeps its record weight.
6. **Trophy hall.** Record fish are mounted; each mounted trophy gives a small permanent bonus.
7. **Conditions.** Real day and night, weather rolled every 3 hours from the date (the same for everyone, no server),
   four-week seasons. Each adds bite chances or a small bonus.
8. **Tide Boost.** x2 income for five minutes of play for a watched advert (half an hour from the paid season track),
   stacking to 30 minutes. It was an hour, stacking to 8: too much for one advert (the user, December 2026).
9. **Voyages.** Send a spare boat for 30 minutes, 2 hours or 8 hours: cash, gems, cards, boosts. Starting the first
   one is when the game asks to send notifications.
10. **Quests.** A guide chain that teaches the next thing, three daily tasks, a 7-day gift calendar.
11. **Derbies** (events). Three to five days, a small separate harbour with its own cash and five milestone rewards,
    ranked against 49 simulated rivals (no server) and a Game Center leaderboard. First one on day 2, then weekly.
12. **Season pass.** Four weeks, 30 tiers, free and premium tracks; points from upgrades, catches and quests.
13. **Away earnings.** 2 hours to start; the Logbook adds up to 6; Night Crew adds 4. The welcome-back card shows the
    breakdown: COLLECT, DOUBLE (free once a day, then gems).
14. **Game Center.** Leaderboards: lifetime earnings, renown, species caught, heaviest fish, derby score. An
    achievement for every water, book page and the big milestones.
15. **Accounts.** Sign in with Apple (names the harbour master, ties purchases to the account), the save in the
    player's iCloud, account deletion, restore purchases. No server of our own beyond anonymous play statistics.
16. **Rating prompt.** Once, at a happy moment, as in every Rushing Technologies game.

## Depth: decisions on top of the chain

Added after the first TestFlight build, when the game was "upgrade and wait" and little else:

- **Bait** (`Sim.Bait`): each dock picks what it fishes with from level 10, free to change. Groundbait for money
  (x1.5, nothing rare), spinners and chum for rare fish, glow bait for the night, rain, storm and season fish.
- **Orders** (`Sim.Orders`): from the fourth dock the town asks for things, three at a time: so much of a product (run
  that line), so many of a species, so many uncommon or rare fish (bait matters). Nothing expires. Cash, gems, notes.
- **Crew skills** (`Sim.Skills`): the hand on duty at each stage has a burst to call on from the main screen, then
  rests. It pays at the stage that is holding the harbour up; the Epic and Legendary ones always pay. Never counted
  in away earnings or time warps.
- **Works** (`Sim.Works`): five plots round the harbour, three levels each, in that harbour's cash: Net Loft, Boat
  Shed, Ice House, Auction Stand, Lighthouse Lamp. They stay behind when the fleet sails on.
- **Research** (`Sim.Works`): notes from filled orders and new species buy twelve lasting improvements in three
  branches at the chart room. Never lost.
- **Fishing by hand** (`Sim.Angling`, `Fight`): cast for the gold water, strike on the bite, hold to reel and ease
  off when the fish runs. Unlimited (no energy). Better odds than the boats, heavier fish (records), counts for the
  book, orders and the derby, pays about eight seconds of the harbour's pace times the fish's rarity.

## Purchases

| Product id | Type | Price | What it gives |
|---|---|---|---|
| reelempire.gems.small | Consumable | $1.99 | 100 gems |
| reelempire.gems.medium | Consumable | $4.99 | 300 gems |
| reelempire.gems.large | Consumable | $9.99 | 700 gems |
| reelempire.gems.huge | Consumable | $19.99 | 1,600 gems |
| reelempire.starter | Non-consumable | $2.99 | Deckhand's Pack: 250 gems, an extra porter and an extra truck in every harbour, for good |
| reelempire.ledger | Non-consumable | $7.99 | Captain's Ledger: all income doubled, every harbour, for good |
| reelempire.nightcrew | Non-consumable | $4.99 | Night Crew: 4 more hours of away earnings and a free DOUBLE every time |
| reelempire.fleet | Non-consumable | $4.99 | Second voyage slot, for good |
| reelempire.season | Non-renewing | $7.99 | The premium track of the current season |

Gems are also earned by playing and are spent on time warps (1 h / 4 h / 24 h of income for 40 / 120 / 500 gems; they open at Alder River, three a day, at the pace without the Tide Boost), crew chests, finishing a
voyage, an extra DOUBLE. Not in 1.0: a subscription, a piggy bank, event passes.

## Reminders (local notifications, at most four planned, never two within ten minutes)

Docks full (away cap reached); voyage back; free chest ready; derby ends in 3 hours;
tomorrow's gift.

## Pacing targets

First hour: tap the first catch (0:10), berth 1 level 10 (1-2 min), berth 2 and the free skipper (2-4), the dock
becomes the bottleneck and the guide shows it, Clean line and berth 3 with the first Tide Boost (4-8), market skipper
and the first scripted rare fish (8-15), Fillet and product choice, berths 4-5, first voyage and the notification ask
(15-30), first crew card and ability, berth 6, the away cap explained (30-60).

The voyage (a keen player, `Tools/BalanceSim`): the Lake is left on day 1-2 after about an hour and a half of play,
Alder River on day 3, Gull Coast on day 7, Lantern Reef on day 13, Frostmere is reached on day 24. Each water takes
longer than the last. A casual player (three short sessions) gets there in 19-29 days, one who never watches an advert
in 25-35. Where the money comes from: about three quarters from time away, a tenth from play, the rest from voyages,
warps, crates and the gift.

The economy audit of December 2026 (before it, a keen player finished the Lake in 16 minutes): drifting crates pay
30-90 seconds of income (were 3-8 minutes, two and a half times the income while playing), orders pay half the time
they take (were 1.2-2x, +50% income), voyages 0.3/1/3 hours of income and 2/3/6 gems (were 0.4/1.5/5 and 3/8/25),
renown is a set amount per water, the Tide Boost is five minutes, and a Legendary is sure by the fortieth chest (crew
luck had made the finish anywhere from day 14 to day 29).

## Keeping players (from `docs/RETENTION.md`)

What the research says a game of this kind needs, and where it is here:

- **The whole chain on one screen, the weakest stage marked**: the harbour and the chain badges.
- **A win every 10-20 seconds at first; the first skipper is free**: the guide's first steps, with Marta talking.
- **Always a next goal, with a bar**: the guide never runs out (`Sim.Generated`), the next berth's sign shows how
  far the cash has come, every level sign turns green when it can be bought.
- **One new thing at a time**: the book, awards, TODAY, the Tide Boost, the crew, voyages, the derby, the season and
  sailing on each appear when the harbour has grown into them (`Sim.Unlocked`), with a word of news.
- **Coming back pays, staying away costs nothing**: away earnings to a stated cap (3 hours, 8 by fifty stars, more
  with the logbook and Night Crew), a welcome-back card that says what the money buys, a free DOUBLE every day, a
  welcome for someone away three days or more, a gift that never resets for a missed day.
- **Timers of every length**: a drifting crate every two to four minutes of play (`ClaimBonus`), the crew
  chest every four hours, voyages of 30 minutes to 8 hours, the day's gift and tasks, the weekend derby, the
  four-week season.
- **Things to finish**: the species book (a finished page is +10% in that water), trophies, awards (+1% each),
  the crew, the six waters.
- **Feel**: coins fly to the counter, the counter rolls and jumps, haptics, a rising sound on a held UPGRADE, a card
  for a rare catch.
- **A season to look forward to**: Christmas, 1-26 December by the player's own date. The whole harbour snows over
  with a tree and lights on the quay and carols by day, for everyone; once Marta's lessons are done, a door of the
  advent calendar opens each day (a missed one for 10 gems), five festive fish bite in every water (the epic and the
  legend only by hand), the December weekends are the Christmas Derby (festive fish x10) and landing all five puts a
  snowman on the quay every Christmas after. Nothing in it is for sale, and nothing is lost by missing a day.
- **Reminders**: only about things that have happened in the harbour, at most two, none at night, asked for after the
  first away earnings are collected; never a reward for allowing them.

Deliberately not done, because players resent them or Apple forbids them: forced ads, energy, walls only money
clears, rewards that vanish unless bought, streaks that punish a missed day, offers at launch or on the first day,
fake countdowns, invented players passed off as real (the derby says its skippers belong to the game).

## Art

A look of its own, unlike Last Tide (realistic scans) and Crosswind (dark navy plates, condensed type):

- **World:** a bright low-poly toy diorama from the Kenney kits (CC0): turquoise water with foam, a sandy shore,
  chunky boats, matte colours, no glare. Day by default; night is a bright moonlit blue.
- **Interface:** cut paper and stickers. Cream panels and candy-coloured buttons with a thick navy outline and a hard
  drop shadow; rounded lettering (Lilita One, Fredoka); the harbour's name on a coral ribbon; round badges for the
  chain; the upgrade sheet rises from the bottom. Painted by `Tools/art/ui_art.py`.
- Loading screen: the sea, sun rays, the name, a progress bar with the coin, a tip and the Rushing Technologies logo.

## Architecture

As Crosswind: `Assets/Scripts/Core` has no Unity dependency (the save, the rules, tests that run under `dotnet test`);
`Assets/Scripts/Game` builds everything from code at runtime. Randomness is a seed in the save.

## Milestones

1. Core: chain, costs, skippers, away earnings, save; pacing test.
2. The harbour on screen: world, boats, haulers, trucks, HUD, upgrade sheet, loading screen.
3. Depth: sailing on, renown and logbook, crew cards and chests, species book, boosts, voyages, quests and dailies.
4. Platform: store, Sign in with Apple, iCloud, reminders, Game Center, rating prompt, settings.
5. More harbours, derbies, season pass, trophy hall, conditions.
6. Art pass with the free models, sound, tutorial, App Store listing.

## Lessons

The bigger parts of the game (crew, fishing by hand, works, bait, orders, research, voyages, new waters) are each
introduced once by a card from Marta when they open (`Hud.Tutorial.cs`, `Lessons`), with a button that goes straight
there. More → Settings → How it works lists them all again, and says what opens the ones still locked. Smaller
things keep a one-line banner.

Signs over the world never sit under the fixed HUD or off the screen (`Hud.ClearOfHud`); the works are small hammer
tags so a phone is not covered in labels. The camera frames the same width of harbour on every screen
(`CameraRig.Create`: distance 325 / aspect).

## Adverts

Rewarded only, never shown unasked (`Core/Sim.Ads.cs`, `Game/Platform/Ads.cs`, Google AdMob through
`com.google.ads.mobile`, a Swift package in the Xcode project). Two places: after the free DOUBLE of the day is used,
the welcome-back card's DOUBLE IT button needs an advert (no advert ready: no button); and the Tide Boost is five minutes of
double income for an advert. Nothing doubles for free beyond the one daily DOUBLE (2026-11-15, the user's rule). Six a day (`AdsPerDay`), requests non-personalised (`npa`), the SDK
starts only once Marta's tutorial is over. The App ID is in
`Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset`; debug and TestFlight builds use Google's public test
unit (`Telemetry.TestBuild`), App Store builds the game's own (`Ads.LiveUnit`). The Night Crew purchase keeps its free doubles, so its owners never see the advert there.

## Wear and wrenches

`Core/Sim.Wear.cs`, `UI/Hud.Wear.cs`. A boat's hull wears as it sails (`BerthState.wear`, 0 to 1; about three hours of
sailing from fresh to worn out, half as long again per Boat Shed level). Past half worn it lands less, down to seven
tenths (`WearFactor`); it never stops. Nothing wears while the game is closed: time away mends instead, a worn-out hull
fully in twelve hours (`WearMendSeconds`, applied in `CollectAway`). A wrench (`State.wrenches`, three
to start) makes a hull good as new: HULL button on the dock's panel, MEND / MEND ALL WORN on the card, the dock's sign
turns red when its boat is worn. Wrenches: two with the day's gift, one with every filled order, 10 gems, or one for a
watched advert while fewer than five are in hand. Opens with the third dock, after Marta's steps, with its own lesson.

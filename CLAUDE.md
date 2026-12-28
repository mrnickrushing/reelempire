# Reel Empire: Idle Tycoon — working notes for coding agents

A fishing harbour idle tycoon for iPhone and iPad (landscape), Unity **6000.0.85f1**, URP. Rushing Technologies.
Design: `docs/DESIGN.md`; the genre research behind it: `docs/RESEARCH.md`; the free models to use: `docs/ASSETS.md`.
Original names and places only, nothing recreated from an existing game. Free models only (CC0 first; CC BY credited
in `CREDITS.md` and in the game). **Ads are rewarded only, never forced**: one plays only when the player taps for it. The project was started from Crosswind (`~/crosswind`): the
platform code, tools and conventions are the same.

- `Assets/Scripts/Core` (no Unity dependency): `Content` (berths, goods, harbours, tuning), `Content.Species` (`Book`:
  16 species per harbour), `GameState` (the save; every class `[Serializable]`), `Sim` (the tick: boats, haulers, hall,
  trucks; taps), `Sim.Chain` (rates, costs, buying, skippers, the hall's lines), `Sim.Economy` (multipliers, the
  bottleneck, idle rate, away earnings), `Sim.Book`, `Sim.Conditions` (24-minute day, weather every 3 h, four-week
  seasons, all from the real time), `Goals` (the guide), `Sim.Achievements`, `Sim.Store` (products, grants once per
  transaction), `Sim.Reminders`. Fish are counted in units worth one coin fresh; each harbour has its own cash.
- `Assets/Tests/EditMode`: `SimTests`, `SaveTests`, `StoreTests`, `PacingTests` (a greedy player; prints the first
  hours: run it after any tuning change). Build sessions with `TestGame.New()` (fixed clock).
- `Assets/Scripts/Game` (everything built from code at runtime; `GameRoot` boots in any scene): `World/Layout` (sea on
  the left, quay along x = 0, hall, road, market), `World/HarbourView` (draws the simulation), `World/Scenery` (each
  thing uses `Models.Kit(id)` when `Resources/Models/<id>` exists, else its own shape), `Shaders/Water`,
  `UI/Hud` (cash, chain bar, cards), `Hud.Signs` (level signs, TAP bubbles, chips, toast, guide), `Hud.Sheet` (the
  upgrade sheet), `Hud.Rate`, `UI/LoadingScreen`, `App/Store` (RevenueCat on device, a test store in the Editor),
  `Platform/` (Sign in with Apple, iCloud save, reminders, Game Center).
- Look (2026-11-13, deliberately unlike Last Tide and Crosswind): a bright toy diorama and a cut-paper interface.
  World: Kenney kits converted by `Tools/art/models.py` (`python3 -I Tools/art/kenney.py <kits>` first) into
  `Resources/Models/<id>.fbx`, drawn with `Materials.Kit` (`KitTint` lifts the industrial kit's dark buildings);
  dock hands are four frozen strides swapped by `Strider`; no specular highlights (`_SPECULARHIGHLIGHTS_OFF`) and
  reflection intensity 0.15, or the HDRI's sun glares off the ground. Interface: `Tools/art/ui_art.py` paints cream
  panels, candy buttons, pills, tags, the ribbon, badge, coin, gem, star and bubble, all with a navy outline and a hard
  drop shadow; fonts Lilita One (headings, numbers) and Fredoka SemiBold; text on paper is `Ui.Ink`, text on colour
  is white with `Stroke()`. Layout: cash pill top-left with the pace tab under it, gems top-right, the harbour's name
  on a ribbon, the guide card left, the chain as four round badges along the bottom, the upgrade sheet rising from
  the bottom (`Hud.Sheet`). Keep `CREDITS.md` in step with what ships.
- Buildings and docks: `Tools/art/props.py` fetches single models from poly.pizza (CC0 / CC BY only, authors kept in
  `art-src/free/props/manifest.json`); `models.py` converts them. The hall is Quaternius's Big Barn, the market a
  Barn with stalls, piers are `dock` pieces end to end; they are painted darker than the Kenney boats, so they are
  drawn through `Models.Kit(..., tint)` (`Scenery.Lift`). The App Store Connect app exists: Apple ID 6834551337.
- Fish: `Tools/art/fish.py fetch|render|species` downloads the fish models (poly.pizza; refuses anything not CC0 / CC
  BY), renders each with `Tools/blender/icon_render.py`, and makes one picture per species (its model's picture,
  hue-shifted by the table in the script) in `Resources/UI/Species/<harbour>_<name>.png` (`Hud.SpeciesPicture`).
  Memorable fish get their own shape (no pike drawn as a swordfish): trout, kingfish (pike, musky, barracuda, wahoo),
  halibut and the skate seen from above (`PITCH`), seahorse, parrotfish, eels. Sturgeon, trevally, toothfish and oarfish
  are cut from one paid Higgsfield sheet (`fish.py ai`, `art-src/free/fish/ai_sheet.png`; regenerating it costs credits).
- Screens (`UI/Hud.Screens.cs`, round buttons in the bottom corners): BOOK (tiles by harbour; uncaught ones are
  silhouettes with when they bite), AWARDS (claim gems), SHOP (time warps for gems, the one-time purchases, gem packs,
  restore), MORE (sound, music, battery saver, reminders, statistics, Sign in with Apple, name, iCloud, Game Center,
  rate, privacy, support, credits, delete account). `Frame` + `Entry` build them; the in-game credits are
  `CreditsText`: keep them in step with `CREDITS.md`.
- The long game (`Core/Sim.Progress.cs`): six waters in a row instead of rebirths (2026-12-06, the user's call). With
  all eight docks open and `SailCosts[i]` x the water's `Scale` in cash, `OpenNextHarbour` sails on: the water left
  behind stops for good (no travelling back, no idle earnings; `CollectAway` pays only the water on screen), the next
  starts from one jetty, and `SailRenown[i]` renown is paid (30/120/400/1200/3250 = x101 by Frostmere, +2% income
  each; a set amount, not counted from lifetime earnings: that made every bonus feed the next). Older saves keep
  their renovation x2s and renown, and `Repair` puts them on their newest water. The Tide Boost (`BoostByAd`) is x2
  for 5 minutes (`BoostLasts`), 30 at most, while playing. UI: the ribbon opens THE VOYAGE
  (`Hud.ShowHarbours`), the x2 badge under the gems is the boost. Each water has its own colours and plants
  (`World/Layout.cs` `Theme.For`). Money reads K, M, B, T, aa, ab... (`Format.Money`).
- First-run tutorial (`UI/Hud.Tutorial.cs`, `GameState.tutorialStep` 0/1/2): no welcome card (half the players never tapped the first boat behind it), her speech
  bubble (lines in `Coach`, keyed by guide step up to `berth3`) beside the pointing hand, a goodbye card, SKIP at any
  time. Her portrait is rendered from the kit character (`art-src/free/faces/jobs.json` through `icon_render.py`).
- Daily play (`Core/Sim.Live.cs`, the TODAY page in `Hud.Screens`): the seven-day gift (`ClaimGift`; a missed day
  starts the week again), three daily tasks counted from the day's start (`RollTasks` in `Tick`), voyages (one boat
  away for 30 min / 2 h / 8 h, a second with `reelempire.fleet`; the first one sent asks for notifications) and the
  Skipper's Logbook: eight perks that open at renown thresholds (`Logbook(id)`; nothing is spent).
- Crew (`Core/Sim.Crew.cs`, the CREW page): twelve cards, three per stage, from the crew chest (free every 4 h or 40
  gems; odds 70/22/7/1 printed on the page; a sure Epic by the tenth chest). One card stands duty per stage
  (`Assign`, `State.duty`) and multiplies it through `Fx`; copies raise its level (to 10). Portraits are the Kenney
  mini characters rendered by `art-src/free/faces/crew_jobs.json`. Each hand on duty has a skill (`Sim.Skills`).
- Longer rhythms (`Core/Sim.Season.cs`): the trophy hall (`Mount` a caught Rare / Epic / Legendary from its BOOK tile:
  +1% / 3% / 8% income everywhere, `TrophyMult`), the season pass (four weeks, 30 tiers, `AddSeasonPoints` from levels,
  species, tasks, voyages and derby goals; `reelempire.season` buys the premium track of the season running), and the
  weekend derby (Friday to Sunday local time; `DerbyPoints` per fish landed while playing, five goals, a placing among
  49 rivals whose scores come from the derby's number and how far through it is: `RivalScore`). Their pages open from
  TODAY. `Hud.OfferCloud` asks before a newer iCloud save replaces this device's.
- Retention (`docs/RETENTION.md` is the research, DESIGN.md "Keeping players" the checklist; `Core/Sim.Hooks.cs`):
  generated guide steps after the written ones (`Generated`, `PrepareGenerated`), the drifting crate (`TickBonus`,
  `ClaimBonus`; a chest model and a gold bubble in the harbour), `CollectAwayDoubled` (free once a day), `WelcomeHome`
  after three days away, `Unlocked(feature)` (nav buttons and TODAY sections appear as the harbour grows; news shown
  once, `State.seenFeatures`), `StarterOfferDue` (never on the first day), `Affords`. Feel: `CoinBurst`, `Haptics`
  (`Plugins/iOS/ReelEmpireHaptics.mm`), `HoldButton` on UPGRADE, `BigCatch`. Reminders: two at most, none between
  22:00 and 08:00. Don't add: forced or interstitial ads, energy, pay-only walls, punishing streaks, offers at launch, fake players.
- Clarity (`Core/Sim.Clarity.cs`, `UI/Hud.Target.cs`): every upgrade says what it does for the whole harbour
  (`UpgradeVerdict`: "+X% for the whole harbour" or what holds it back, measured by `PaceAfter`), the sheet's
  `LimitNote` (boats, porters and market set how MANY sell; the hall sets VALUE), the hall's lines with their pace and
  BEST NOW (`PaceWithGoods`, `BestGoods`), a skill's gain before it is used (`SkillGain`, the `_probe` stage), a pinned
  species from its BOOK tile (`Pin`, `Plan`: where, when, bait and the next useful step; the TARGET card under the goal,
  DO IT puts the bait on or sails there; let go once landed), what a purchase would be worth here (`PurchaseBenefit`, the
  shop's green line), and the starter pack's timing test (`StarterVariant` by `State.cohort`: "later_day" or "chain",
  offered once a line has run and an order is filled). Settings' "Labels over the harbour" FEWER shows only the slowest
  part, the open sheet and the best upgrade for its price (PlayerPrefs `re_compact_signs`). Telemetry: Target.pinned/
  applied/landed, Skill.used, Starter.offered, Labels.changed.
- Depth (`Core/Sim.Depth.cs`): each species fights in its own way (`StyleOf`: Steady, Runner, Darter, Stayer;
  legends are Stayers; `Fight.Warning` telegraphs a run, the HUD shivers the float and creaks). Customers come to know
  the harbour (`State.ties`, `TieLevel`: regular 2 / friend 5 / partner 10 orders, +10/20/35%, a line when they become
  friends) and each has a favourite line (`FavouriteOf`, `Order.favourite`, +25%). Fleet presets (`SavePreset`,
  `UsePreset`: baits and crew on duty, on the CREW page). From Boat Shed level 2 its crew mends the worst worn boat every
  20 minutes of play (`TickMend`, `Mended`). Recruit tokens (`State.tokens`: one a chest, 1-5 a derby placing, two for
  a copy past the top level; `Recruit` a chosen card for 6/15/40/100). Derby formats turn weekly (`FormatOf`:
  Classic, Variety, Hand-Line, Big Ones; rivals and goals scale by `ScaleOf`; the "other skippers are part of the game"
  line stays). From the second water on a harbour specialises (`SetFocus`: collecting, processing, voyages, transport; a change
  waits a day; `FocusFx`). Telemetry: Preset.saved/used, Crew.recruited, Focus.chosen, Customer.closer.
- Things to look forward to (`Core/Sim.Daily.cs`, `UI/Hud.Daily.cs`, 2026-12-25): the fish of the day (`FishOfTheDay`:
  one common-to-rare kind per water per local day that bites whatever the weather; the first landed by boat or hand
  pays `FishOfDayGems` 3 + 15 season points, `State.fishDay`; the tag under the conditions, tap = pin it), tomorrow's
  favourite on the market's sheet (`GoodsOfTomorrow`), a storm seen coming (`StormIn`: the conditions tag counts the
  last ten minutes down, a toast a minute before and as it breaks, a reminder while a storm fish is missing) and the
  hand rod (`Rods`, `State.rod`, `BuyRod`: five tiers for gems; `Fight.Low/High` widen, the line bears longer, heavier
  hand catches; the button top-left of the fishing screen). Telemetry: FishDay.landed, Rod.bought. Tests: `DailyTests.cs`.
- Christmas (`Core/Sim.Christmas.cs`, `UI/Hud.Christmas.cs`, `World/ChristmasWorld.cs`), 1-26 December by the
  player's own date (`LocalDate`; `InSeason`). `ChristmasSeason` drives the look for everyone: snow on whatever faces
  the sky (`_SnowCover` in `VertexLit.shader`, set by `GameRoot`), a snowy `Theme` (`Theme.Christmas`; the Arctic is left
  as it is), flakes always falling (`WeatherFx`, soft dot texture), the quay tree with baubles, star and presents and a
  string of bulbs along the lamp line (`Lit` cores glow at night), the carols by day (`music.py christmas`, `Sfx.Christmas`),
  and the loading screen (green ribbon, days left, snow, Christmas tips by the phone's date). `ChristmasActive` (season +
  Marta's lessons done) drives the play: the XMAS button above FISH (`Unlocked("christmas")`, dot while today's door
  waits), the advent calendar (`Advent`, 25 doors: today's free, a missed one 10 gems until the 26th, `State.xmasDoors`
  reset by `RollChristmas` each year; gems, wrenches, tokens, chests through `GiveChest`, earnings), five festive fish on
  the `xmas` page of the book (`FestiveBite`: 20% of hand casts, any rarity; 1.5% of boat catches, common to rare only;
  pictures from `fish.py species xmas`; they can be mounted as trophies), the Christmas Derby (`DerbyFormat.Christmas`:
  every derby starting in the season, festive fish x10 points), the Christmas Catch collection (100 gems + the snowman,
  shown only in December unless started) and the welcome card once a day (`ChristmasWelcomeDue`). Nothing is for sale.
  Telemetry: Christmas.welcome, Christmas.door. Tests: `ChristmasTests.cs`.
- **Balance simulator**: `Tools/BalanceSim` plays the Core rules as a keen free player (five sessions a day, every free
  reward, six adverts, warps) and prints the day each water is reached and where money and gems came from:
  `~/.dotnet8/dotnet run -c Release --project Tools/BalanceSim -- 30 [seed=N] [casual] [noads nowarps] [ledger] [noxmas]`
  (it starts on 15 November, so day 17 is 1 December and the bot opens the advent doors; `noxmas` starts in March).
  Targets (Dec 2026): Lake left on day 1-2 after about 1.5 h of play, River day 3, Coast day 7, Reef day 13,
  Frostmere day 24 for a keen player (19-29 casual, 25-35 without adverts; the Captain's Ledger halves it). Rerun it
  after changing any reward; the bot is very engaged, so compare runs rather than reading them as typical.
- Meta (`Core/Sim.Meta.cs`, `UI/Hud.Meta.cs`, `World/Decor.cs`): harbour paint (`Cosmetics`, one per part: boats,
  docks, market, lighthouse, bunting; gems only, never earnings; SEE IT in the shop tries it on the harbour itself via
  `HarbourView.PreviewId` with the HUD faded out). Each season has a theme (`SeasonThemes`, `SeasonTheme`) whose paint
  set is the premium reward at tiers 10/20/30 (the last `_gilt`). Collections (`Collections`, COLLECTIONS page from
  TODAY) and the town (`Town`, by `ordersDone`) put decorations in the harbour (`Decor`, built by `Decor.Build`).
  A record catch by hand opens a card with SHARE (`Platform/Share.cs` + `Plugins/iOS/ReelEmpireShare.mm`, the share
  sheet) and MOUNT IT. Voyages chart fishing grounds (`Grounds`, three per route; all three: +25% voyage cash).
  Chefs' requests (`OrderKind.Hand`: one fish landed by hand, PIN to make it the target) teach a recipe (+10% on that
  line in that harbour, `Recipes`). Telemetry: Paint.previewed/bought/worn, Collection.claimed, Record.caught/shared/
  mounted, Voyage.found, Recipe.learned, Target.pinned (from an order).
- Buildings that explain the chain (`World/Facilities.cs`): the fish hall (belt from the quay through the open door,
  `Belt`, running while there's fish to work; outside it the gear of each line owned: ice tables, cleaning trough,
  fillet shed, smokehouse with smoking chimneys, cannery tanks and tins; a fish painted on the roof slope that faces the
  water), the fish auction (boxes on the floor, buyers, the auctioneer's stand, price board), and milestone gear on the
  hall (awnings 10, vents 25, hoist 50, gilded fish 100, pennants 200), market (buyers, lights, van, clock, bunting),
  quay (hand trucks, box stacks, crane, weigh station) and each pier (boxes, net rack, davit, lamp, pennant).
  `HarbourView.Parts` draws the hall, quay, auction and each pier in its own root and redraws only the one whose
  milestone moved (with a gold `Sparkle`). The chain shows in the scene: boxes stack at a berth while its catch waits
  (`Stack`), the belt backs up nose to tail at the hall's door while fish waits for a slow hall (`Belt.Backlog`), and the
  auction floor fills as a truck unloads and empties as it leaves (`AuctionStock`). Each water builds its own way (`Theme`: wall/roof colour and
  finish, market roof, quay surface, snow) and has a landmark (`World/Landmarks.cs` at `Layout.Landmark`/`WaterMark`,
  kept clear of trees and rocks): boathouse, water mill (`Spin`), cottages and crab pots, stilt huts and lanterns,
  container crane and stacks, timber church and stockfish racks. Three waters have a silhouette you know them by:
  the reef's stilt watch-houses and gateway framing the auction (`AuctionStilts`), the deep's ship-to-shore crane over the
  quay's north end with its running trolley (`Gantry`, `CraneTrolley`), Frostmere's stockfish racks lining the quay (`QuayRacks`).
- Trophy hall (`World/TrophyHall.cs`, `UI/Hud.Trophy.cs`): a little museum in every harbour (`Facilities.Museum` at
  `Layout.TrophyHall`; tap it, the Book's TROPHIES button, or MOUNT IT on a record/rare card) opens a room built at
  `TrophyHall.Origin`, turned to the camera's yaw. Every mounted fish hangs on a board (rarity frame, brass plate with
  weight and the day it went up from `State.trophyNotes`; older mounts say "an old catch"), the just-mounted one framed
  gold with NEW; `Sim.HallStar` stands in the glass case (tap a board to change it); WALLS cycles `Sim.HallWalls`.
  `CameraRig.LimX/LimZ/LimD` are swapped for the room and restored on BACK. Species pictures are square with empty
  space above and below the fish, so they are sized by width (`TrophyHall.Fit`).
- Fishing by hand happens in the world (`World/AnglerView.cs`, rules and HUD in `UI/Hud.Angling.cs` + `Core/Sim.Angling.cs`):
  FISH takes the camera to the south end of the quay (its limits locked there, restored on ✕), the rest of the HUD
  steps aside (`TryClear`) and the whole screen is the one button (`PressArea` on a full-screen image under the cards).
  The angler holds a `LineRenderer` rod that bows with the line's pull; the line sags when slack and runs straight
  and red near breaking; the cast strip (pale/green/gold, `Near`..`Far` metres out) and its mark lie on the water;
  dark species outlines swim under it (the big ones out in the gold), one darts to the float on a bite and becomes
  the hooked fish; a landed fish is swung up and held over the angler with a rarity glow. A record still opens its card.
- Android / Google Play (`docs/ANDROID.md`): `Tools/android-build.sh` builds the signed App Bundle in Unity batch
  mode from a second worktree (`../reelempire-android`; never with the project open in an Editor: the AdMob resolver's
  dialog would stall it) (`BuildScript.BuildAndroid`, settings and icons in `Editor/ProjectSetup.cs`; upload key in
  `~/.android-keys`, never in the repo). Android-only code is behind `#if UNITY_ANDROID && !UNITY_EDITOR` (AdMob, RevenueCat's `goog_` key, reminders,
  haptics, share, Play in-app review); Apple-only Settings rows are hidden with a runtime platform check; `Hud.Back`
  answers the back button. Keep the iOS build unchanged. The cloud save on Android is a Google Play Games saved game
  (`Platform/PlayCloud.cs` + `Plugins/Android/PlayCloud.java`, behind the same `CloudSave` calls as iCloud). It arrives
  after launch, so a game begun before it was seen is `CloudSave.Fresh` and never overwrites it: the player is asked.
- Store and web: privacy and support pages are the `gh-pages` branch (https://mrnickrushing.github.io/reelempire/),
  linked from Settings > MORE with Tell a friend (`Share.Text`). Rating: only the store's own prompt (`Hud.Rate.cs`:
  Apple's sheet, Play in-app review through `Plugins/Android/HarbourReview.java`), no card of our own (5.6.1).

## Verify every change

```bash
Tools/core-test.sh                           # Core tests without Unity
Tools/core-test.sh --logger "console;verbosity=detailed" --filter "Name~FirstHours"   # the pacing timeline
unity pipeline install --project-path .     # once per clone (local dev tool, never commit it)
unity open . --until-ready
Tools/unity-recompile.sh
Tools/unity-capture.sh out.png 8
```

Keep `com.unity.pipeline` out of the committed `Packages/manifest.json`; don't commit `Packages/packages-lock.json`.
Only one Unity Editor open at a time on this machine.

- **Both sign-ins on iPhone and Android** (one at a time; `Store.Account()` takes whichever is linked). Apple on
  Android: `AppleAccount` (the `UNITY_ANDROID` part) opens Apple's page for the Services ID `com.rushingtech.reel.signin`
  with state/nonce hashed from a key in PlayerPrefs `apple.berth.key`; the stats worker's `/v1/apple/berth` checks the
  token, trades the code for a refresh token and holds both ten minutes (D1 `apple_berths`, migration
  `Tools/stats-worker/migrations/0001_apple_berths.sql`); the browser comes back through `reelempire://berth` (manifest)
  and the game unloads the answer at `/v1/apple/unload`. Delete account revokes it with the refresh token
  (`Telemetry.RevokeAppleWeb`, retried at launch). Google on iPhone: `GoogleAccount.PhoneClientId` (iOS OAuth client),
  `Plugins/iOS/HarbourGoogleWindow.mm` (ASWebAuthenticationSession, polled each frame), PKCE in `AskOnPhone`.
  RevenueCat log in/out runs one at a time (`RevenueCatStore.Identify`). Worker tests: `node --test` in `Tools/stats-worker`.
- **Sign in with Google (Android, optional)**: `Platform/GoogleAccount.cs` + `Plugins/Android/HarbourGoogle.java`
  (Credential Manager; the game polls `outcome()` from a coroutine on `GameRoot`; libraries in
  `Editor/GoogleIdentityDependencies.xml`). `Store.Account()` picks Google's id on Android, Apple's elsewhere.
  `ClientId` is the OAuth web client "Reel Empire sign-in (web)" in Google Cloud project `rushingtech-reel-games`.
  Delete everything signs out of it. The stats worker's `/v1/apple/revoke` needs the secrets `SIWA_TEAM_ID`,
  `SIWA_KEY_ID`, `SIWA_PRIVATE_KEY`; `/v1/forget` deletes an install's statistics.

## The first minutes, money and clocks (December 2026, `FlowTests` hold the rules)

- **The first steps are calm** (`Hud.From(step)`, `UpdateCalm`): until the first sale there is a boat, a porter and a truck, the view close to each (`CameraRig.Steer`), Marta's words beside it
  and nothing else. The rest of the screen appears step by step. The first twelve goals pay by themselves; CLAIM starts after them. New parts of the game come one lesson at a time
  (`LessonGap`), a button only with its lesson; works, contracts, wear and research wait for the second day (`Sim.Unlocked`).
- **Touches**: a tap may stray 3 mm (`DragPad.Slop`), the TAP bubbles count as what they float over, and the event system's drag threshold is 2 mm. Pixels are not millimetres: check new gestures
  against `Screen.dpi`. The HUD moves in from the notch and the harbour with it: test with `SafeArea.DebugInset = (0.069, 0.053)`.
- **Payments** (`Sim.Store`): `BuyRefused` before the store's sheet, `BeginPurchase(product, known)` notes what the store's list already held, `GrantAnswered` for the till's answer, `ReconcilePurchases`
  for the list's. RevenueCat's list and the till name one payment by different ids: the list's id comes first. `CarryPurchases` whenever one save replaces another. After changing any of it replay
  random histories, not just the tests.
- **Clocks**: any new saved real time or day number must be added to `RepairClock` (`Sim.Clock`). Day stamps are repaired only after the clock has stayed back for 20 hours, so winding it wins nothing.
- **Cloud**: only a copy this device took, was kept over or wrote may be written over (`CloudSave.Know`, `CloudRules.Decide(known)`); everything else is offered.
- What was finished and not collected is paid when its day or derby is over (`Settle`, `TakeSettled`).
- **Speed**: `FrameBudget` works from the rate the screen really gives (60 on a 90 Hz Android screen is 45; Low Power Mode is 30), drops MSAA and AO before resolution, and Android starts without
  AO. Models are imported readable (`ArtImport`), or phones silently skip merging the scenery. A hire makes one porter or truck, not the whole harbour (`HarbourView.MakeCarriers`).
- **Middle game**: from the second water on docks 5 to 8 are priced toward sailing on (`HarbourState.spread`); with all eight open the dock sign becomes SAIL ON with how far it is.
- **Pictures**: page rows and shop cards show the thing itself (`Ui.Pic`, `Resources/UI/Pics`, rendered from the free models by `Tools/blender/icon_render.py` with `art-src/free/faces/pics_jobs.json`).

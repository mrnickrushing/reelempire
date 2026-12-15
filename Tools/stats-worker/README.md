# ReelEmpire play statistics

The game (`Assets/Scripts/Game/App/Telemetry.cs`) POSTs batches of anonymous events to this Worker, which checks them
and stores them in the D1 database `reelempire-stats`. Nothing can be read over HTTP; query with wrangler.

The table is shared in shape with Last Tide's, so the columns read: `step` = the guide goal id, `step_index` = its
number, `level` = stars, `location` = the harbour on screen, `day` = harbours open, `minutes` = minutes played.

```bash
cd Tools/stats-worker
npx wrangler deploy
npx wrangler d1 execute reelempire-stats --remote --command "SELECT step_index, step, COUNT(DISTINCT user) FROM events WHERE test = 0 AND type = 'Goal.reached' GROUP BY step_index ORDER BY step_index"
```

## Events

Every event also carries the app version, the device and where the game stands (goal, stars, harbour, minutes).

| Event | Extra keys | When |
|---|---|---|
| `Session.started`, `Session.paused` | `Session.firstLaunch` | a sitting begins, the app goes to the background |
| `Goal.reached`, `Stars.gained`, `Harbour.opened`, `Harbour.renovated`, `Skipper.first` | | progress |
| `Performance.sample` (value = fps) | `Performance.fps`, `Performance.screen` | every five minutes |
| `Tutorial.started`, `Tutorial.step`, `Tutorial.skipped`, `Tutorial.finished` | `Tutorial.step` (goal id), `Tutorial.at` | Marta's welcome tour: LET'S FISH, each coached goal, SKIP / the ✕, the goodbye card |
| `Shop.opened` | | the shop screen opens |
| `Purchase.started`, `.completed`, `.cancelled`, `.failed` | `Purchase.product`, `Purchase.granted`, `Purchase.reason` | a real-money purchase: product id and outcome only, never a price or receipt |
| `Purchase.restorePressed`, `Purchase.restored`, `Purchase.reconciled` | `Purchase.count`, `Purchase.reached` | Restore purchases; purchases delivered late |
| `Ad.offered`, `Ad.requested`, `Ad.rewarded`, `Ad.unfinished`, `Ad.unavailable` | `Ad.reward` (Boost, Double, Wrench), `Ad.why` | rewarded ads |
| `Settings.changed` | `Settings.name` (sound, music, batterySaver, vibration, reminders, statistics), `Settings.on` | a Settings switch (turning statistics off can't be counted: nothing leaves after it) |
| `Labels.changed` | `Labels.compact` | the harbour labels switch |
| `Share.invited`, `Record.shared` | | Tell a friend; a record catch shared |
| `Rate.prompted`, `Rate.settingsTapped` | | the store's rating card was asked for (the store decides whether it shows); Settings > RATE |
| `Account.signedIn`, `Account.signedOut` | `Account.with` (apple, google, playGames) | sign-in in Settings |
| `Account.deleted` | | Delete account (sent under the new anonymous id) |
| `Cloud.adopted`, `Cloud.offered`, `Cloud.choice` | `Cloud.stars`, `Cloud.localStars`, `Cloud.kept` (cloud, local) | the iCloud / Google Play Games save |
| `Reminders.answer`, `Reminders.tapped` | `Reminders.allowed` | the notification permission answer; the game opened from a reminder |
| `Error.caught` | `Error.message` (first 100 characters), `Error.where` (top stack line) | an uncaught exception: each message once a sitting, ten at most; e-mail addresses, long ids and home folders are blanked |

Useful queries (`test = 0` leaves out TestFlight and debug builds):

```sql
-- The purchase funnel by product: shop opened, started, completed, cancelled, failed.
SELECT type, json_extract(payload, '$."Purchase.product"') AS product, COUNT(*), COUNT(DISTINCT user) FROM events
WHERE test = 0 AND (type LIKE 'Purchase.%' OR type = 'Shop.opened') GROUP BY type, product ORDER BY product, type;

-- Rewarded ads: offered → requested → rewarded, per reward.
SELECT json_extract(payload, '$."Ad.reward"') AS reward, type, COUNT(*) FROM events
WHERE test = 0 AND type LIKE 'Ad.%' GROUP BY reward, type ORDER BY reward, type;

-- Which switches players turn off.
SELECT json_extract(payload, '$."Settings.name"') AS name, json_extract(payload, '$."Settings.on"') AS turned_on, COUNT(DISTINCT user) FROM events
WHERE test = 0 AND type = 'Settings.changed' GROUP BY name, turned_on ORDER BY name;

-- Where the welcome tour is abandoned.
SELECT json_extract(payload, '$."Tutorial.at"') AS at, COUNT(*) FROM events WHERE test = 0 AND type = 'Tutorial.skipped' GROUP BY at ORDER BY 2 DESC;

-- Errors by message and place, per build.
SELECT version, json_extract(payload, '$."Error.message"') AS message, json_extract(payload, '$."Error.where"') AS at, COUNT(*), COUNT(DISTINCT user)
FROM events WHERE type = 'Error.caught' GROUP BY version, message, at ORDER BY version DESC, 4 DESC;
```

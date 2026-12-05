# Android and Google Play

Package name `com.rushingtech.reel` (the same as the iOS bundle id; it can never change once uploaded). Target API 36,
min API 24, IL2CPP, ARM64 only, App Bundle, Application Entry = Activity. `Assets/Editor/ProjectSetup.cs`
(`ApplyAndroidSettings`) sets all of this before every Android build, so it can't drift; the iOS settings are left alone.

## Building

```bash
git worktree add ../reelempire-android feat/android          # once; the main checkout stays on iOS
rsync -a --exclude '*.lock' --exclude EditorInstance.json Library/ ../reelempire-android/Library/   # skips the first import
../reelempire-android/Tools/android-build.sh                # android/reelempire.aab + android/build.log (gitignored)
```

The script runs Unity in **batch mode** (`-executeMethod ReelEmpire.EditorTools.BuildScript.BuildAndroid`, a method
without arguments that reads the environment): the AdMob plugin's dependency resolver runs before every Android build
and would stall an open Editor on its "Android Auto-Resolution" dialog, so the project must not be open in an Editor
(Android Build Support module needed; `ExternalDependencyManagerResolverSettings.asset` has auto-resolution and its
prompts off, resolve-on-build on). `UNITY_LOCK=<file>` makes it wait for other batch Unity runs (flock). The upload
key stays outside the repo: `~/.android-keys/reelempire-upload.properties` (`keystore=`, `alias=`, `password=`) next to
its `.jks`; the script passes them as ANDROID_KEYSTORE / ANDROID_KEY_ALIAS / ANDROID_KEYSTORE_PASSWORD without
printing them, and the build clears the keystore, alias and passwords from ProjectSettings afterwards. The
version code is the commit count (`ANDROID_VERSION_CODE` overrides it), `APP_VERSION` sets the version name. Play App
Signing re-signs the bundle with the key Google keeps. Upload to the internal testing track first.

## What is different on Android

- Purchases: RevenueCat with the Google Play key (`RevenueCatStore.GoogleKey`, `goog_...`; the Apple key stays for iOS).
  The RevenueCat project needs a Google Play app for `com.rushingtech.reel` with the Play service account credentials.
- Adverts: AdMob Android app `ca-app-pub-2509790196257770~5041849668` (`GoogleMobileAdsSettings.asset`), rewarded unit
  `ca-app-pub-2509790196257770/8558809886`; debug builds use Google's Android test unit. The manifest removes the
  `AD_ID` permission (non-personalised adverts, no advertising identifier): answer "No" to "uses advertising ID".
- Reminders: one notification channel ("Harbour reminders"), POST_NOTIFICATIONS asked after the first voyage like
  iOS, the white fish `Assets/Icon/notification_small.png` as the status-bar icon (`icon_0`).
- The back button closes the top card, page, preview, the trophy hall, fishing or the sheet (`Hud.Back`).
- Haptics through the view's `performHapticFeedback` (no VIBRATE permission).
- SHARE on a record catch opens Android's share sheet; on Android 10+ the picture is saved to Pictures/Reel Empire so
  other apps can read it (older versions share the text only).
- Rating opens the Play Store page (`market://`, the website without the Play Store).
- No Sign in with Apple, iCloud or Game Center rows in Settings; the save is backed up to Google Play Games (below).
- Launcher icons come from `Assets/Icon/icon.png` (`ProjectSetup.AndroidIcons`): the adaptive icon uses it as the
  background layer (the centre two thirds show, the koi's face) under the transparent `AppIconForeground.png`.

## Google Play Games: sign-in and cloud save

iCloud's job on iPhone is done by a **Play Games Services saved game** on Android: one snapshot named `save` in the
player's own Google account (Google Drive's hidden app folder; no server of ours).

- SDK: `com.google.android.gms:play-services-games-v2:22.1.0`, added by `Assets/Editor/PlayGamesDependencies.xml` (the
  resolver writes it into `mainTemplate.gradle`). No Unity plugin: `Assets/Plugins/Android/PlayCloud.java`
  (`com.rushingtech.playcloud.PlayCloud`) is a small bridge that answers through `UnitySendMessage`, driven by
  `Game/Platform/PlayCloud.cs`. The project id is the string `game_services_project_id` in
  `Assets/Plugins/Android/PlayGames.androidlib` (read by the SDK's `com.google.android.gms.games.APP_ID` meta-data).
- Play Games signs the player in by itself at launch (v2, no button needed); Settings shows the save's state, or a
  SIGN IN row when the player is signed out. `PlayCloud` keeps a small name/value box (`Core/CloudBox.cs`) in the
  snapshot, so `CloudSave` uses it exactly as it uses iCloud's key-value store.
- The snapshot is read over the network a moment **after** launch, so a reinstalled or new phone has already begun a
  new game when it arrives. That game is marked ``CloudSave.Fresh``: it never overwrites the cloud copy, the player is asked
  ("Continue from your saved game?"). Writes go out at most once a minute and when the game goes to the background;
  a write is refused if the snapshot changed since this device last read it (another device), and the player is asked.
- Delete account empties the snapshot.
- Console: Play Games Services project **381932109500** (Cloud project `rushingtech-reel-games`, the id is its project
  number), Saved Games on, one Android credential for `com.rushingtech.reel` with the **Play app-signing** SHA-1
  `AC:F7:97:B0:CF:C9:99:55:B5:A8:0C:3D:A8:2E:71:9C:80:43:A9:E2` (so only builds installed from Google Play can sign in: a sideloaded bundle signed with the
  upload key would need a second credential). OAuth consent screen: External, in production since
  2026-12-05 (Branding: home page and privacy policy on `mrnickrushing.github.io`; no logo, so no verification).
- Still a draft: until the Play Games project is **published** (Play Games Services > Publishing) only testers of the
  internal and closed tracks can sign in; everyone else plays on with a device-only save. Its Properties page
  (description, category, icon, feature graphic) is filled in and it shows "Ready to publish": only the Publish click
  is left. Not yet tested on a device (2026-12-05).

## In-app products for Play Console

Play has no non-consumable type: every product below is a **one-time product**. The ones marked non-consumable must
be set to **Non-consumable** in RevenueCat (Product catalog > the product > type) so RevenueCat never consumes them and
Restore purchases brings them back. Ids match `Sim.Products` (`Assets/Scripts/Core/Sim.Store.cs`).

| Product id | Play type | RevenueCat type | Price | Contents |
|---|---|---|---|---|
| reelempire.gems.small | One-time | Consumable | $1.99 | 100 gems |
| reelempire.gems.medium | One-time | Consumable | $4.99 | 300 gems |
| reelempire.gems.large | One-time | Consumable | $9.99 | 700 gems |
| reelempire.gems.huge | One-time | Consumable | $19.99 | 1,600 gems |
| reelempire.starter | One-time | Non-consumable | $2.99 | Deckhand's Pack |
| reelempire.ledger | One-time | Non-consumable | $7.99 | Captain's Ledger: all income doubled |
| reelempire.fleet | One-time | Non-consumable | $4.99 | Second Boat Out |
| reelempire.nightcrew | One-time | Non-consumable | $4.99 | Night Crew |
| reelempire.season | One-time | Consumable | $7.99 | Season Pass (a non-renewing subscription on iOS: consumable here so it can be bought again next season) |

## Data safety (Play Console)

Same as the App Store answers in `docs/STORE.md`, without iCloud and Sign in with Apple: purchase history and an app
user id (RevenueCat), the Play Games player id and the saved game kept in the player's own Google account, anonymous play statistics (hashed id, device model, app interactions; can be turned off),
AdMob's data for rewarded adverts (IP address, app-scoped id, ad interactions). Nothing sold, no tracking, data
encrypted in transit, deletion through MORE > Delete account and start over. Keep it in step with `docs/privacy.html`.

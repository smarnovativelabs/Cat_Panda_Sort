# Cat Panda Sort mobile services

The configuration asset is `Assets/CatPanda/Services/Resources/CatPanda/ServiceSettings.asset`. The game title is **Cat & Panda Toy TidyUp Game 3D**. Android and iOS both use `com.peri.games.cat.panda.toy.life.tidy.up.game`. Each platform has its own MAX units, AdMob app and mediation unit IDs, Tenjin key and Firebase client registration. Both Firebase clients belong to `cat-panda-toy-tidyup-gam-ba4f3`.

| Lab feature | Cat Panda entry point | Current verification |
| --- | --- | --- |
| Language and device quality | First-run picker and Settings. Fifteen locale files and Latin, Arabic, Japanese and Korean fonts ship with the project. Low, Medium and High set the nearest full-mesh render budget. | Unity UI rendering, atlas import and touch geometry checked. |
| Internet connectivity | Startup waits for a verified connection. During play, loss of connectivity blocks input and keeps the current menu or pending purchase intact. Retry and automatic polling can restore play. | Both HTTPS endpoints expect HTTP 204. The fallback runs if the first fails. Polling normally runs every five seconds with a three-second timeout per request. |
| Search, Magnet, rack guide and cash shop | Gameplay HUD and carry-capacity panel. The journal records inventory, capacity, cash and transaction identity. | Duplicate reward, completed-floor replay, truncated journal, free-slot checks and prorated slot prices exercised. |
| MAX and mediated ads | `SupplyCommerce`, its countdown and recovery partials, `SupplyAnalytics` and the consent flow. Rewarded and interstitial callbacks include load/display/click, failures, close, reward and revenue. No Ads entitlement controls interstitial eligibility. | The Android APK contains all four adapter classes and the iOS Podfile declares all four. MAX Editor ads exercised interstitial close and a single rewarded Search grant. Live fill and revenue callbacks require device tests. |
| In-app purchases | Swipe or drag the Store scrollbar to browse No Ads, two cash packs, Search, Magnet and carry slots. Watch Ad in the Store rewards cash. Tool and slot ads stay in their refill panels. Restore is available in the Store and Settings. Settings opens the HTTPS privacy policy directly. | Unity Fake Store fetched all six prices. Each of the five consumables delivered its configured amount. No Ads persisted through Restore and the cash balance stayed unchanged. Device store purchases require registered products and test accounts. |
| Firebase and Tenjin | `LabTelemetry`, `TelemetryOutbox`, `SupplyAnalytics` and gameplay feedback from `PandaServices`. Includes session, first pick/place, assignment, rack/floor completion, booster use, progress, ad impression and purchase events. | Both Firebase registrations matched the packaged app configuration. Recovery tests exercised independent Firebase and Tenjin retries. All 96 iOS Tenjin SDK files matched the source archive. Dashboard event receipt requires a device session with consent. |
| Mobile build integration | `Assets/CatPanda/Services/Editor` and `Assets/Plugins/Android` hold the Android templates, dependency declarations, iOS build hooks and native review setup. | Unity built the debug-signed ARM64 IL2CPP APK with zero build errors. The iOS player compiled and Unity generated the Xcode project. The MAX Quality Service Ruby setup step remains open on macOS. |

## Device and store verification

1. Use the configured application identifier for the Play Console and App Store Connect listings. Android targets API 36 and ARM64 IL2CPP. The iOS deployment target is 15.0.
2. The shared MAX SDK key matches Lab Sorting in both Cat Panda settings assets. In the MAX dashboard, verify the AdMob interstitial and rewarded mappings for each platform. The Unity runtime requests that platform’s MAX units. Use registered test devices for delivery checks.
3. Register the following products in the stores and set their prices. The runtime uses the same catalogue in both stores. Android purchases use the Google Play RSA public key configured in the service settings. Test a purchase on a Play test track with a license tester once the products are active.
4. Android Firebase uses `Assets/google-services.json` and the generated resource XML. iOS uses `Assets/GoogleService-Info.plist`. Confirm event receipt for each app in Firebase DebugView. Google UMP owns ad consent and the iOS tracking prompt uses Lab’s publisher text. Enable the app’s privacy messages in AdMob for regional form tests.
5. The live-services and Editor test-services switches follow Lab. The Editor uses simulated providers. Check consent, ad load/reward, duplicate callbacks, purchase/restore, offline retry and SDK dashboards on registered test devices.

The game keeps network-dependent service work outside the critical path to the first playable pile. Measure Android frame time on a phone and test fulfillment through the Play and Apple sandbox stores.

## Local verification of the mobile service settings

The full gameplay Play Mode suite passed. A separate run exercised MAX’s Editor interstitial and rewarded ads, including the reward callback and the journal grant. The connectivity monitor reported Offline on simulated interface loss and returned to Online when its fallback probe succeeded. Both configured public endpoints returned HTTP 204 to a live HEAD request from the build machine.

All 15 service recovery scenarios adapted from Lab passed. They covered Android receipt identity, iOS tracking denial and ad consent ordering, stalled confirmations, duplicate and late callbacks, purchase journal recovery, and independent Firebase and Tenjin delivery retries. Live UMP forms, the native ATT prompt, ad network fill, platform store receipts and vendor dashboard receipt require device tests.

**Android.** `Builds/Android/CatPanda-MobileServices-QA.apk` passed all 25 archive checks, including API 36, ARM64, internet and billing permissions, Firebase consent defaults, native dependencies and the four MAX adapters. Its APK v2 debug signature verified. The QA signing choice applied only to the isolated build copy.

**iOS.** `Builds/iOS/CatPanda-MobileServices-QA` contains the Xcode export. Unity compiled 51 player assemblies. Export inspection verified the bundle ID, title, Firebase registration, consent defaults, AdMob ID, ATT purpose, StoreKit, mediation Podfile, 172 SKAdNetwork entries and Tenjin embedding. Both platform outputs contained all 22 checked service settings. Unity reported one post-build error when MAX attempted to launch Ruby on Windows. The export includes the downloaded vendor script. On a Mac with Ruby and CocoaPods, run `ruby AppLovinQualityServiceSetup.rb` in the export directory, run `pod install`, then open `Unity-iPhone.xcworkspace` in Xcode to build, sign and test on an iPhone.

## Store catalogue

Unity reads localized prices from the store. The US prices below are for manual setup in Google Play Console. Create one Buy option per product and leave multi-quantity purchases off. The game validates one unit per transaction.

| Product ID | Suggested purchase option ID | US price (USD) | Unity type | Delivery |
| --- | --- | ---: | --- | --- |
| `catpanda.cash.small` | `smallcash` | $1.19 | Consumable | 350 cash |
| `catpanda.cash.large` | `bigcash` | $4.29 | Consumable | 1,500 cash |
| `catpanda.search` | `searches` | $1.99 | Consumable | 25 Search uses |
| `catpanda.magnet` | `magnets` | $4.99 | Consumable | 10 Magnet uses |
| `catpanda.slots` | `capacity` | $4.99 | Consumable | 5 permanent carry slots, within the 60-slot limit |
| `catpanda.remove_ads` | `removeads` | $3.29 | Non-consumable | Removes automatic interstitials. Optional rewarded videos remain available. |

Each completed rewarded video grants the selected reward of 30 cash, 5 Search uses, 2 Magnet uses or 1 carry slot, subject to the slot limit.

## MAX mediation

The four adapter dependency files and the adapter inventory match Lab Sorting byte for byte. The Android Gradle template declares all four adapters. The iOS resolver reads the corresponding CocoaPods entries.

| Mediated network | Android adapter version | iOS adapter version |
| --- | --- | --- |
| Google AdMob | 25.4.0.0 | 13.8.0.0 |
| Mintegral | 17.2.21.0 | 8.1.9.0.0 |
| Unity Ads | 4.21.0.1 | 4.22.0.0 |
| Liftoff Monetize (Vungle) | 7.8.0.0 | 7.8.0.0 |

Each game's MAX units need their own dashboard network mappings. Verify the resolved adapters in the MAX Mediation Debugger and check a test impression from each enabled network.


## Firebase toy-sorting event matrix

`PandaServices` captures gameplay parameters when an action succeeds. The outbox retains these values through delayed delivery. Each gameplay event carries `floor_id`, `sorted_count`, `quality_tier` and `elapsed_seconds`. Elapsed time counts focused gameplay in the visit, or the duration of the opening shot when skipped.

The Android manifest keeps collection off until runtime initialization. Fresh installs use Lab Sorting's enabled defaults for Analytics, Tenjin and Crashlytics. An explicit off choice saved by the old Privacy page still disables its respective service. Firebase ad storage, ad user data and ad personalization stay denied. MAX uses its existing UMP flow. iOS attribution still requires ATT authorization.

| Event | Trigger and extra parameters | Repeat behavior |
| --- | --- | --- |
| `intro_skip` | Skip during the opening. The loader retains the shot time until gameplay binds. | Once per skipped opening |
| `floor_start` | First playable floor binding | Once per saved first-event preference |
| `tutorial_begin`, `tutorial_resume`, `tutorial_replay`, `tutorial_step` | New run, restored lesson, explicit replay, or entering a step. Includes `tutorial_step`. | Resume identifies the saved lesson. Replay starts at movement. |
| `tutorial_skip`, `tutorial_complete` | Skip or finish the three tool explanations after placement. Includes `tutorial_step`. | Once per run. A stable journal ID protects the three-cash reward. |
| `first_pick`, `first_place` | First successful manual pickup or placement. Includes the stable `toy_type`, such as `mochi_panda`. | Once per saved first-event preference |
| `rack_assigned`, `rack_complete` | First accepted toy or last slot in a physical rack. Includes `rack_id` and `toy_type`. | Each forward rack transition |
| `booster_used` | Successful Search or Magnet collection. Includes `booster_type`, `toy_type` and `item_count`. | Failed actions do not count. |
| `store_open`, `store_close` | Opening and leaving the Store. On open, `game_screen` identifies the source. | One pair per visit. Redraws and checkout wait screens stay in the same visit. |
| `rack_ride_start`, `rack_ride_complete`, `rack_ride_cancel`, `rack_ride_failed`, `rack_ride_no_cash` | Trip started, reached target, interrupted, unavailable, or insufficient funds. Includes `toy_type`, `rack_id` when known, and `tutorial_step` during a lesson. | A rejected request has no start. Paid completion follows a successful fare deduction. |
| `progress_snapshot` | Background or quit while bound to a floor. Includes `reason`, `game_screen`, `last_action`, `carried_count` and the current tutorial step when applicable. | Suppress duplicate pause notifications. A background transition can include a temporary interruption for an ad or checkout. An abrupt process kill may produce no snapshot. |
| `sorting_progress`, `sorting_milestone`, `floor_complete` | Each 100 total placements, an earned milestone, or the last of 6,860 placements. Milestones include `milestone`. | Restored counts continue from the save. Journal replay emits zero gameplay events. |
| `ad_display_failed` | MAX display failure for a configured unit. Existing analytics fields carry the format and provider error code. | The handler continues its retry or reward-recovery path. |
| `ad_impression`, `panda_purchase_delivered` | MAX paid callback and verified purchase delivery. Parameters identify the ad network, unit and format, or the item and transaction ID, with currency and value. | Purchase transaction IDs are deduplicated. Firebase and Tenjin have independent outbox flags. Device DebugView is needed to check overlap with automatic SDK reporting. |

Android uses the matching client in `Assets/google-services.json`. iOS has a separate Firebase switch for its own plist. Live receipt in DebugView and vendor dashboards remains a device check.

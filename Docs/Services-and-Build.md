# Cat Panda Sort mobile services

The configuration asset is `Assets/CatPanda/Services/Resources/CatPanda/ServiceSettings.asset`. The game title is **Cat & Panda Toy TidyUp Game 3D**. The Android application ID is `Com.peri.games.cat.panda.toy.life.tidy.up.game`. The supplied Android MAX units, AdMob app and mediation unit IDs, and Tenjin key are configured. The Android Google Mobile Ads and MAX assets and Google Mobile Ads library manifest use the same AdMob app ID. The iOS configuration still uses the sample AdMob app ID.

| Lab feature | Cat Panda entry point | Current verification |
| --- | --- | --- |
| Language and device quality | First-run picker and Settings. Fifteen locale files and Latin, Arabic, Japanese and Korean fonts ship with the project. Low, Medium and High set the nearest full-mesh render budget. | Unity UI rendering, atlas import and touch geometry checked. |
| Internet connectivity | Settings shows the last connection state. Retry requests another check. Set an optional game-owned HTTPS endpoint and expected response code to test internet availability. | Offline stock, interaction, saves and cash purchases run locally. |
| Search, Magnet, rack guide and cash shop | Gameplay HUD and carry-capacity panel. The journal records inventory, capacity, cash and transaction identity. | Duplicate reward, completed-floor replay, truncated journal, free-slot checks and prorated slot prices exercised. |
| MAX and mediated ads | `SupplyCommerce`, its countdown and recovery partials, `SupplyAnalytics` and the consent flow. Rewarded and interstitial callbacks include load/display/click, failures, close, reward and revenue. No Ads entitlement controls interstitial eligibility. | The Android APK contains all four adapter classes. Simulated rewarded and interstitial display failures exercised both callbacks. Network delivery needs platform test placements. |
| In-app purchases | Store, restore, receipt checks, deferred grant, purchase confirmation and entitlement persistence. Products cover No Ads, two cash packs, Search, Magnet and carry slots. | Unity Fake Store confirmed the 25-use Search pack, No Ads and Restore. Restore kept the consumable balance unchanged. Device store purchases require registered products and accounts. |
| Firebase and Tenjin | `LabTelemetry`, `TelemetryOutbox`, `SupplyAnalytics` and gameplay feedback from `PandaServices`. Includes session, first pick/place, assignment, rack/floor completion, booster use, progress, ad impression and purchase events. | Source compiled. Dashboard receipt needs the game's configurations and consent. |
| Mobile build integration | `Assets/CatPanda/Services/Editor` and `Assets/Plugins/Android` hold the Android templates, dependency declarations, iOS build hooks and native review setup. | Android and iOS build callbacks compiled against installed platform assemblies. Separately, 131 player source files compiled with Unity 6.3's Android and iOS IL2CPP managed references and platform defines, including the live SDK branches. Unity built the ARM64 Android development APK with IL2CPP and Gradle. The iOS player scripts also compiled in Unity. Release signing, physical-device delivery and a native iOS build remain pending. |

## Values to replace

1. Match the configured Android package to the Play Console app. Supply the iOS bundle ID and its platform-specific service values separately.
2. The shared MAX SDK key matches Lab Sorting in both Cat Panda settings assets. In the MAX dashboard, map the Android AdMob interstitial and rewarded units to their corresponding MAX placements. The Unity runtime requests the MAX units. Register test devices before live verification.
3. Register the following products in the stores and set their prices. The runtime uses the same catalogue in both stores. Android purchases use the Google Play RSA public key configured in the service settings. Test a purchase on a Play test track with a license tester once the products are active.
4. Android Firebase uses the matching Android client and generated resource XML. Provide the iOS Firebase plist and review the iOS tracking usage text. The privacy link uses the publisher policy configured in Lab.
5. The live-services and Editor test-services switches follow Lab. The Editor uses simulated providers. Check consent, ad load/reward, duplicate callbacks, purchase/restore, offline retry and SDK dashboards on registered test devices.

The game keeps network-dependent service work outside the critical path to the first playable pile. Physical Android frame time, iOS export on macOS and store-side fulfillment still require their respective environments.

## Store catalogue

| Product ID | Store product type | Delivery |
| --- | --- | --- |
| `catpanda.remove_ads` | Non-consumable | Removes automatic interstitials |
| `catpanda.cash.small` | Consumable | 1,000 cash |
| `catpanda.cash.large` | Consumable | 5,000 cash |
| `catpanda.search` | Consumable | 25 Search uses |
| `catpanda.magnet` | Consumable | 10 Magnet uses |
| `catpanda.slots` | Consumable | 5 permanent carry slots, within the 60-slot limit |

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

`PandaServices` captures gameplay parameters when an action succeeds. The outbox retains these values through delayed delivery. Each gameplay event carries `floor_id`, `sorted_count`, `quality_tier` and `elapsed_seconds`. Elapsed time counts focused gameplay in the visit, or the duration of the opening shot when skipped. Firebase follows analytics consent and Tenjin follows attribution consent.

| Event | Trigger and extra parameters | Repeat behavior |
| --- | --- | --- |
| `intro_skip` | Skip during the opening. The loader retains the shot time until gameplay binds. | Once per skipped opening |
| `floor_start` | First playable floor binding | Once per saved first-event preference |
| `tutorial_begin`, `tutorial_resume`, `tutorial_replay`, `tutorial_step` | New run, restored lesson, explicit replay, or entering a step. Includes `tutorial_step`. | Resume identifies the saved lesson. Replay starts at movement. |
| `tutorial_skip`, `tutorial_complete` | Skip or finish the three tool explanations after placement. Includes `tutorial_step`. | Once per run. A stable journal ID protects the three-cash reward. |
| `first_pick`, `first_place` | First successful manual pickup or placement. Includes the stable `toy_type`, such as `mochi_panda`. | Once per saved first-event preference |
| `rack_assigned`, `rack_complete` | First accepted toy or last slot in a physical rack. Includes `rack_id` and `toy_type`. | Each forward rack transition |
| `booster_used` | Successful Search, Magnet collection or guide activation. Includes `booster_type`, `toy_type` and `item_count`. | Failed actions and hiding the guide generate zero use events. |
| `sorting_progress`, `sorting_milestone`, `floor_complete` | Each 100 total placements, an earned milestone, or the last of 6,600 placements. Milestones include `milestone`. | Restored counts continue from the save. Journal replay emits zero gameplay events. |
| `ad_display_failed` | MAX display failure for a configured unit. Existing analytics fields carry the format and provider error code. | The handler continues its retry or reward-recovery path. |
| `ad_impression`, `panda_purchase_delivered` | MAX paid callback and verified purchase delivery. Parameters identify the ad network, unit and format, or the item and transaction ID, with currency and value. | Purchase transaction IDs are deduplicated. Firebase and Tenjin have independent outbox flags. Device DebugView is needed to check overlap with automatic SDK reporting. |

Android uses the matching client in `Assets/google-services.json`. iOS has a separate Firebase switch for its own plist. Live receipt in DebugView and vendor dashboards remains a device check.

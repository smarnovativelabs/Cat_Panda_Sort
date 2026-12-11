# Cat Panda Sort · Progress

## Current handoff · 10 December 2026

### What the next Codex project should resume

The playable Unity project is on the desktop in `TalhaProjects/Cat_Panda_Sort`. Read the seven-section master brief in `Docs/Cat_Panda_Sort_Prompt.txt` alongside this handoff. The build starts in `Assets/CatPanda/Scenes/Bootstrap.unity`. Direct Play in `Assets/Scenes/Panda_Sort.unity` opens the shop. Extra floors and the customer counter are future scope.

| Area | Implemented and checked | Remaining work or verification |
| --- | --- | --- |
| Floor 1 | Two Unity simulations each sorted all 6,600 toys onto 54 racks. Gameplay tests exercised the actual HUD pick, rack guide, place and ground-only drop. The first-person controls, hover, floor wave, Search, Magnet, inventory and save replay are present. | Measure cold start, memory and frame times on target phones. |
| First-visit intro | Bootstrap shows two stocked racks and reveals the prepared shop after the black fade. Fast and slow handoffs, first pick and place passed Play Mode checks. Settings now exposes the saved Reduced motion preference used by the intro. | Measure cold start and the transition on a phone. |
| Designer UI and feedback | Lab-style HUD, Pause, Store, Settings, booster refills and catalogue use the supplied Cat Panda artwork. Unity Play Mode checked the main menu actions, 25 portraits, motion preferences and the modal input lock. The original 50 designer files remain available. | Verify readability and feedback on physical devices. |
| Lab gameplay services | Guided onboarding and replay, the privacy link, HUD Store and refill buttons, short goals, milestone rewards and an offline Retry notice are wired. Native review eligibility starts at 150 sorted toys and five active minutes. | Check physical connectivity changes and store-delivered review prompts. A probe endpoint is optional. |
| Ads, purchases and analytics | An ARM64 IL2CPP development APK was built. Android identity, AdMob/MAX units, the shared MAX SDK key, all four Lab mediation adapters, Android Tenjin, the matching Firebase Android client and the Google Play purchase verification key are configured. Gameplay events carry sorting-specific parameters. Rewarded and interstitial display failures now emit an event with the format and MAX error code. | Register the six IAP products and verify device purchases, mediation mappings and vendor dashboard delivery. iOS release configuration remains outstanding. |

The on-screen connection notice allows sorting to continue offline. The native review request runs once when the player's hands are empty and the controls are idle, or after the completed-floor panel is dismissed. Lab's optional second store-rating prompt still depends on a published store listing.

See `Docs/Services-and-Build.md` for configuration locations and `Docs/Feel-DOTween-Guide.md` for animation recipes.

### 10 December 2026 · Android identity, store catalogue and mediation

Configured the supplied game title and Android identity in Player Settings, the service configuration, the two vendor settings assets and the Android Google Mobile Ads manifest. The six runtime IAP products, their types and delivery quantities are listed in `Services-and-Build.md` for store registration. The AdMob and MAX units and Android Tenjin settings are populated. The publisher privacy policy, MAX SDK key and service switches follow Lab. A local comparison verified that both Cat Panda MAX key fields match Lab. The four Android/iOS mediation adapter declarations and their inventory match Lab byte for byte. ADB listed no attached Android device.

The user confirmed the uppercase initial letter for the Android identifier. Player Settings, the Android service configuration and the client in `Assets/google-services.json` match exactly. The Firebase Unity importer generated the Android resource XML for that client. Firebase is enabled for Android. Play products, the app's Google Play receipt verification key, device impressions and dashboard delivery still need verification. Baseline Unity floor acceptance on the isolated copy passed both full sorts before the gameplay changes below.

The current room has 54 original-size fixtures. The north and east walls each have groups of two and three tall shelves. In the latest loose-stock bake, 2,469 toys rest on their sides and 96 lean against a neighbour while touching the floor. All 6,600 toys keep their original IDs and stock counts. See the rack-side close-up in [Floor1-Spill-Close.png](Floor1-Spill-Close.png), the wider aisle in [Floor1-Spill-Overview.png](Floor1-Spill-Overview.png) and the initial HUD view in [Floor1-Gameplay.png](Floor1-Gameplay.png).

The playable implementation, designer originals, runtime art and service configuration are in the desktop Cat_Panda_Sort project. Start with `Assets/CatPanda/Scenes/Bootstrap.unity` to see the first-visit opening. The authored shop is `Assets/Scenes/Panda_Sort.unity`. The integrated screenshots in this folder show the latest tested views. The layout has 6,600 copies, 25 variants, 54 original-size racks and four islands. The last entries below record the current floor bake, gameplay tests and device checks still to run.

| Project location | Contents |
| --- | --- |
| `Assets/CatPanda/DesignSource` | Fifty supplied sprite sheets and mockups, retained with their source folders |
| `Assets/CatPanda/Resources/CatPanda` | Floor1.bytes, shared art, designer atlas, opening prefab and action audio |
| `Assets/CatPanda/Runtime` | Floor state and journal, instanced world, player interaction, HUD, camera opening and streaming |
| `Assets/CatPanda/Services` | Settings and store, language tables and fonts, ads, attribution, analytics and native build hooks |
| `Assets/CatPanda/Editor` | Art and scene setup, floor acceptance and Play Mode validation |
| `Docs` | Master brief, rack coordinates, portraits, pile rebaker, UI references, Feel/DOTween guide, services setup and test evidence |

## 9 December 2026

Historical planning checkpoint. Implementation was subsequently authorized and is underway. Read the latest entries below. The approved scope, stock table, interaction decisions and service requirements are in the adjacent `Cat_Panda_Sort_Prompt.txt`. Read the latest user request before starting implementation.

### Verified offline

| Check | Result |
|---|---|
| Source scene and build entry | Authored shop is `Assets/Scenes/Panda_Sort.unity`. The target's build list currently points to the `Assets/_Project/Scenes/Environment.unity` blockout. |
| Scene checkpoint | SHA-256 of the inspected shop scene is `0F3C78F32334C26B7C339F9F1FB3228CD8E557D771E336D2330E3E7169B4C880`. Preserve newer designer changes if this differs in a later session. |
| Toy catalogue | All 25 names, source model selectors and row totals checked against the mesh-based capacity calculation. Portrait reference shows the face of every toy. |
| Floor allocation | 33 wall bins × their assigned capacities hold 5,766. Eight island bins hold 666. Five tall wall shelves hold 168. Total 6,600 on Floor 1. |
| Legal fill orders | Ten offline runs, one grouped and nine shuffled, assigned all 6,600 copies to distinct logical slots. Each used all 46 racks and kept one variant per physical rack. |
| Layout | Proposed fixture bodies and 1.80 m approach aisles checked against one another, existing meshes/colliders and the three reserved door approaches. No intersection found in these checks. |
| Spawn candidate | X -6.90, Z 30.35. Proposed first loose toy is 2.44 m from the assumed eye and the proposed paw sign is 6.27 m away. Both static sightlines passed. Actual piles, player camera and HUD still require a walkthrough. |
| Loose pile estimate | At 1.5×, the sum of upright toy bounding-rectangle areas is about 631 m². The buffered floor-grid study found about 419 m² of candidate space. Layered pile poses still need to be generated. |
| Render estimate | The complete inventory rendered at full source mesh detail would total 4,993,712 triangles in one pass. Actual visibility, materials, LOD and device performance require profiling. |
| Source parity | Lab source checked for hover/pick/place/drop, separate search/magnet/rack guidance, 15 locales, saved quality settings, offline recovery, MAX paid callback destinations, Tenjin, Firebase and purchase/reward recovery. These checks establish what to port. |

### Local references

- `Cat_Panda_Sort_Prompt.txt` is the one master prompt. Its seven sections also work without any image attachment.
- `Floor_1_Toy_Fronts.png` is the checked front-view and naming reference. Generate transparent UI atlas sprites during implementation.
- `UI_Rounded_End_Reference.png` is the user's original rounded-cap example, preserved outside the temporary clipboard folder.
- `Feel-DOTween-Guide.md` contains implementation recipes, local effect inventory and sources. Use the master's current interaction timings and layout.
- The original planning map and coordinate sheet were superseded. The current files of the same names were regenerated from the installed 46-rack floor bake on 10 December.

### Next verified milestone

When implementation is requested, inspect the current target scene and build entry. Establish one playable pile, bin and shelf with the approved scale and a complete pick/place/save/reload path. Then bring up the complete inventory, streamed rendering, remaining features and service parity in the order specified in the master. Future floors and their customer queues remain future work.

### Pending evidence

Generated and supported poses for all 6,600 loose items and all shelf/bin points, camera/hand/reach and aisle testing, four-island walkthrough, first-load and quake/skip behavior, real save interruption and restore, production UI atlas, language and commerce verification, test-build/mobile profiling and eventual production-ID verification. Offline capacity checks do not establish mobile FPS or production SDK delivery.

For the next handoff, append the date, actual changes and paths, test conditions and observed results, unresolved issues and next action. Keep the verified allocation above as the baseline until the user approves a new layout.

### 9 December 2026 · Opening revision

The first-visit intro now shows only two stocked racks against a small piece of wall. Each sign shows the localized toy name, front sprite and profile count. The selected examples are Mochi Panda at 90/90 and Blue Starberry at 40/40. A few toys fall during one earthquake shake. An opaque fade covers the switch to the player view, then gameplay fades in on the first reachable pile and an eligible rack. The bootstrap starts loading Floor 1 while the preview plays. The minimal stock and saved occupancy records must be available before play. Detailed distant rack views may stream after reveal. The master and local Feel guide record this design. Startup speed and earliest safe input still need device verification.

### 9 December 2026 · Environment and shadows

Section 3 now specifies per-child static flags for fixed rack bodies and environment geometry. Both shadow casting and receiving are to be disabled on rack and toy renderers, instanced/pooled variants, the two-rack intro, and decorative props whose shadows add no useful detail. Implementation and Frame Debugger/visual checks are pending.

### 9 December 2026 · Implementation authorized

The user authorized changes to Cat_Panda_Sort. Work is being integrated in an isolated checkout under the chat's `work/Implementation` directory before a scoped copy into the target project. The artist's modified FBX import settings and texture metadata are preserved.

The floor bake produced 6,600 unique loose toys, 1,726 pile columns, the 46 approved rack positions and all profile-specific slot templates in a 195,148-byte file. The shared art catalogue and 2048 portrait sheet were checked in Unity 6000.3.13f1, with 25 toy meshes, 25 front portraits and the paw. Renderer and player code are staged. Whole-game integration and device profiling are pending.

### 10 December 2026 · Designer UI and project integration

All 50 files from the supplied UI pack were copied into the actual project at `Assets/CatPanda/DesignSource` and checked against the originals by SHA-256. The mockups are design references. Runtime UI uses the Lab-backed features, with designer sprites, sliced borders, inset child labels and touch-sized controls. Panel wiring and visual checks are in progress. The package now includes the Floor 1 layout, art, spatial renderer, controls, inventory/save code, localized service layer and SDK source. Compile, normal-play integration, device performance and vendor configuration results are recorded separately as they are verified.

### Floor acceptance and designer skin

Unity 6000.3.13f1 completed two full sorts with 6,600 unique occupied points each, 46 fixtures and 25 toy types. Journal replay, a truncated final transaction, duplicate grants and search/magnet/slot purchases passed on temporary saves. The compiled floor uses the Lab starting values of 200 cash and 10 carry slots, capped at 60. The ported cash prices are 6 per search and 30 per magnet. Partial capacity bundles charge only for the remaining slots. The source artwork is under Assets/CatPanda/DesignSource. The runtime UI atlas is separate so a build does not pull in unreferenced original mockups.

### Playable Floor 1 in the project

Open Assets/CatPanda/Scenes/Bootstrap.unity and press Play to see the first-visit cinematic. The authored shop scene is Assets/Scenes/Panda_Sort.unity. It also supports starting directly in the shop. Fixed wall racks and four island pairs instantiate at runtime from the baked layout. Use WASD and right drag on desktop, then Aim and Pick. On a phone use the left stick and drag on the right to look.

The final ground layout has 6,600 stable toy IDs on 1,645 support footprints, including 1,569 mixed-type footprints. The first aisle frames a reachable Mochi Panda and four wall racks. Loose scale is 1.5 and placed scale is 1.0. The offline footprint audit found zero cross-column AABB intersections. Selective streaming draws nearby full models and uses distant cell meshes. Rebuild the same loose poses with Docs/RebakeFloorPiles.py. Current Floor1.bytes SHA-256 is 9FEACA3EABF716862A215B954A9D38336D9100C3BB594A6481F7E9F98A532284.

A real Unity 6000.3.13f1 D3D11 Play Mode run on the integration copy passed via Bootstrap, the two-rack intro, additive scene reveal, HUD Settings open/close, ray-picked toy placement, all 25 front portraits on five catalogue pages and an earned reward replayed twice. The first playable frame sampled by the test had 385 near instances and seven visible cells. Domain simulation sorted the complete population twice. These are Editor results. No Android handset was attached for frame-time or cold-start measurements.

The 1024 UI atlas contains 26 designer sprites. The toy portrait sheet remains 2048. Unity rendered the panels at 1280×720, 960×720 and 1440×720. A separate 568×320 logical-pixel raycast test verified 44-pixel-or-larger touch regions for the three boosters and thirteen store and close controls. Floor1-Intro.png, Floor1-Gameplay.png, Floor1-Settings.png and Floor1-Catalogue.png show the integrated build in Play Mode. Service configuration and remaining device/store checks are in Services-and-Build.md.

The user's open Unity Editor detected the external scene update. Reload was selected after checking the scene title, and the shop returned with Floor 1 gameplay in the Hierarchy. Future floors and customer service remain planned.

### Mobile compilation and live HUD buttons

Actual HUD Pick and Place in Unity put Mochi Panda into a compatible bin. Its marker switched from paw to the front portrait and read 1/90. Floor progress read 1/6,600. The final run checked the progress-fill geometry at zero and one, and the separate 88-pixel and 192-pixel rack-marker artwork maintained its corner radius. See Floor1-Placed.png. Checked the desktop project against the assembled project by resolving its own asset GUIDs, verifying the 50 source images, scene data, 26 UI sprite subassets and the floor checksum.

The Android and iOS player C# branches compiled offline with Unity 6000.3.13f1 platform-specific managed references, CATPANDA_LIVE_SERVICES enabled, and no UnityEditor references. This included the gameplay scripts and the imported provider integrations. Release packaging, device profiles, store transactions and dashboard delivery remain open.

### Opening skip, return visit and floor map

Unity exercised the Skip button bounds and the game’s skip handler. The first session returned control with one active camera/listener and saved a toy on rack 21. A second Play Mode session reopened the temporary save, bypassed the intro, retained the toy and player pose, and returned control without a blocking menu. Physical touch remains a device check. The floor plan and coordinate sheet have been regenerated from Floor1.bytes and now show all 46 real rack placements, the four island pairs and the current stock allocation.

### Offline sorting and rack guidance

An isolated Unity test drove the actual HUD and connectivity status with simulated interface and probe outcomes. Picking and shelving worked with the connection offline. A local interface with a failed probe remained Local network, double Retry issued a single probe, and the state followed pause, resume and reconnection. Vendor traffic and a physical radio were outside this test.

The guide uses a 3,054-byte walk mask with player clearance around the authored walls, rack bodies and islands. All 46 approach destinations were reachable from spawn in the route test. For a destination obstructed by two islands, the guide selected a walkable detour, reached the arrival point and retargeted on held-item change or rack completion.

Final integrated Unity check used the real HUD to pick Mochi Panda, activate the rack guide, approach its portrait pin, place the toy and verify that the guide disappeared. Floor1-Guide.png shows the arrival marker. The 0.25 m routing grid is specific to this layout. Docs/RebakeRackGuide.py reads the current Floor1.bytes rack poses and uses the documented static footprints. Update its bounds and regenerate the mask if the shop geometry changes. All 131 player C# files, including the route update, compiled for both Android and iOS.

### Editor visibility correction

The authored Panda_Sort scene previously appeared empty while editing because the toy renderer submitted its draws to the gameplay camera during Play. The current Editor draws the baked 6,600-item starting layout and floor fixtures by default in the Scene tab and the shop Main Camera’s Edit-mode Game tab. The desktop Unity window was inspected before and after the change. The previously bare shop now showed mixed piles and racks in both tabs with Play stopped. Tools > Cat Panda > Frame first pile frames the starter toy; Show floor preview toggles the preview for this Editor session.

PandaFloorScenePreview.cs is in Assets/CatPanda/Editor. It uses batched textured models nearby, cached portrait meshes for distant cells, and the runtime state for the Scene tab during Play. The preview creates zero per-copy scene objects and reads the initial layout without opening a player journal. The mobile build retains the existing in-game renderer.

With the same camera pose in Unity Editor D3D11 at 1280 × 720, toggling the preview changed 256,389 pixels at the starter pile. The Scene camera submitted 410 toy copies and seven rack bodies within its visible cells. A separate Edit-mode test also rendered the existing shop Main Camera at its authored pose. Floor1-Editor-Scene.png shows the tested starter view.

### Earlier single-layer layout before the shelf and pose revision

The previous floor reached 3.12 m and contained groups up to eight toys tall. The corrected layout uses a separate spot on the floor for every toy. Local density, spacing, orientations and scattered edges give the groups their shape. The actual 1.5× loose meshes reach a maximum of 0.4951 m above the floor. The 25 variant stock totals, stable IDs, four islands, 46 rack transforms, 6,600 sorting slots and 1.0× shelved scale are preserved.

Independent footprint checks found every toy on the floor, with no overlapping toy footprints, no penetration into the physical racks or authored shop geometry and the starting player's capsule clear. The marked south, east and west doorway approaches contain 84, 109 and 212 toys respectively. All 46 rack fronts contain toys. In the first camera view, 50 toy centres lie inside the frustum within 3.5 m. The first ray reaches Mochi Panda (ID 0) at 2.88 m.

The runtime reads one baked resource and uses the existing batched renderer. An all-ground floor avoids allocating a support list for each loose toy. Drops search for a free floor footprint in front of the player. Unity acceptance covered the actual HUD pick, guide and rack placement, populated door and rack fronts, refusal of an occupied drop spot, and two complete 6,600-toy sorts. The open desktop Editor showed the new layout in its Scene and Game tabs. On-device frame time remains unmeasured.

Legacy saves keep rack progress, inventory, player pose and legal dropped positions. An old drop above the floor settles to the ground. If its footprint clashes with the new arrangement, that toy returns to its vacant starting spot. Unity tests covered cascading conflicts, swapped positions, unmodified journals on replay and stability after the next action and restart. The Android and iOS managed player sources compiled successfully.

For visual handoff, open `Floor1-Gameplay.png`, `Floor1-Ground-Interior.png` and `Floor1-Ground-Overview.png`. The `Floor1-Ground-Comparison.png` file shows the change against the tall-pile layout. `Cat_Panda_Floor_1.png` plots every starting spot. From the project root, run `python Docs/RebakeFloorPiles.py` to reproduce the floor checksum with Python 3 and NumPy 2.3.5. The game has no Python dependency. The earlier SHA-256 was `ab7a2928b647bf5dabe5aee796314160d828ae48069c54f4c5b2a26333d4e32d`.

### Current shelf groups and supported pile poses

All 54 fixtures stand at original size. There are 29 wall bins (5,190 points), 17 tall wall shelves (756 points) and eight horizontal bins on the four original islands (654 points). A full sort uses exactly 6,600 points at 1.0× toy scale, with one variant per rack. Both north and east walls carry a pair and a group of three shelves. All three doorway approaches are clear of fixtures. Loose toys still occupy the floor in front of all 54 racks and the three doors.

The rack fit was checked against the original meshes. All 6,600 occupied slot envelopes clear the rack geometry and one another. Every point has support from the deck or the same bin column. A 0.30 m player capsule can reach all 54 fronts, the eight opposite island approaches and the three doorway approaches. Two complete sorting runs used all rack slots. The live renderer was checked at 1.5× loose and 1.0× after placement.

Ninety-eight floor poses needed repositioning around the revised rack bodies. A 3,878-byte pose file gives 75 toys a grounded side-rest and 45 a single upright neighbour to lean on. Picking the neighbour releases the leaning toy into its reserved upright position. The floor stocks, wave and pickup use the displayed pose. Unity checks covered aim, drop, settling and save replay. Mid-sort and completed saves from the previous 46-rack room retained item ownership and progress on the new racks. Saved loose placements and player positions that clash with a new fixture are recovered.

To preserve the appearance of contact at a distance, the renderer keeps real meshes for the 120 posed toys and the 45 toys they lean on. In the full-store view, releasing a pair reduced the number requiring this treatment from 165 to 163. The other toys still use the existing distance-based rendering. A Play Mode check measured both partners moving together by 4.92 cm in the floor wave and returning to rest. Magnet pickup started from the toy's visible position and angle. Android and iOS managed player code compiled. Physical phone profiling remains outstanding.

The updated map and toy allocations are in `Cat_Panda_Floor_1.png` and `Cat_Panda_Rack_Coordinates.txt`. See `Floor1-Shelf-Groups.png` and `Floor1-Loose-Pile.png` for Unity views. For a future fixture edit, follow the commands in `RebakeRackLayout.py`, including the floor and guide rebuild and Unity's Bake loose toy poses menu. Current Floor1.bytes SHA-256 is `14f06c182a85c9690fae92c636dde49241de1b2eb3c9406bae0172a1252d872e`.

### First-visit camera and gameplay handoff

The build opens `Assets/CatPanda/Scenes/Bootstrap.unity`. Its showcase frames 90 Mochi Panda and 40 Blue Starberry, with a portrait, name and count above each rack. The Cinemachine impulse begins at 1.45 s, just as the toys start falling. On instancing-capable hardware the 130 preview copies share two mesh draws with toy shadows off. The fall animates positions and rotations without per-copy Rigidbody simulation. The stock preview is separate from the saved 6,600 toy IDs.

The shop starts reading in the background during the shot. DOTween fades to black in 0.25 s and the shop scene activates behind the cover. The same cover is used for Skip and returning players. The loading label appears only if the cover has been fully black for 0.4 s and the game is still waiting. When the restored spawn, first toy view, nearby racks and player are ready, the label disappears, the shop fades in over 0.30 s, and input is enabled. Distant rack visuals continue streaming. The label adds no minimum wait.

Runtime preparation spreads the 6,600 render records and nearby rack visuals over frames with a target of about 2 ms per slice. The 2 ms figure is a scheduling target for that work. Scene activation, reading the floor data, save replay and overall frame time still require measurements on target devices. The existing direct-editor Play and synchronous preview paths are preserved.

Unity desktop Play Mode observed six setup frames with the gameplay camera and player disabled. Separate fast and slow loading checks passed, and the live shop opened with 6,600 toys, a usable first pickup, rack guidance and placement. A second run used Skip, placed a toy on rack 26, then reopened the save. It bypassed the intro, retained the placed toy and had one active camera and audio listener. Android and iOS managed player sources compiled. No Android phone was attached for device timings.

The 4.3-second recording `Floor1-Intro-Handoff.mp4` shows the actual Unity Editor shot, earthquake, falling toys, fade and playable HUD. It retains the capture's frame timings, including pauses at the first pose and around the start of the shake. Use device profiling for actual frame time and loading duration.


### 10 December 2026 · Guided sorting, cash rewards and Firebase events

`PandaGuidance.cs` and the service panels guide a new player through movement, looking, picking, placing and three tool explanations. The lesson is saved and Settings → How to Play can replay it. The tutorial uses the floor journal for its one-time three-cash bonus. The HUD opens Store and individual cash refills. The connection notice offers Retry while sorting continues. Reduced motion controls the intro impulse, modal scaling and rack-sign pulse.

`PandaFloor.cs` records placement and earned cash in the same checksummed transaction. Every 25 placements earns two cash and each completed rack earns one. The first ten toys, first completed category, half floor and completed floor also earn bonuses. Legacy placement records retain their original wallet. Two complete Unity simulations filled all 54 racks. Each ended at 802 cash from a starting 200, and replay preserved the balance.

`PandaServices.cs`, `LabTelemetry.cs` and `TelemetryOutbox.cs` capture game-specific parameters before queueing events. The event matrix is in `Services-and-Build.md`. A D3D11 Play Mode run verified animated close, a cash refill from the HUD, actual pick, guide and place, guided completion, its one-time grant and eight gameplay event triggers. Fast and slow loading handoffs passed with six preparation frames observed. Reproduce via `CatPanda.Editor.PandaPlayAcceptance.Run` in an isolated batch Editor without `-quit`, and `CatPanda.Editor.PandaAcceptance.Run` for the floor and journal checks.

### 10 December 2026 · Lab Sorting HUD and Cat Panda panels

Rebuilt the landscape HUD against the Lab shop scene. Pause and All Items sit at the upper left above the collected-items list. The sorted counter stays centered, with Store and the cash wallet at upper right. Search and Magnet each have a separate refill target. The selected-toy card and contextual Drop and Rack Guide appear when a toy is held. The inventory list groups held toys by type and a row selects the real saved toy ID. The tutorial uses the supplied cat artwork at upper right.

Pause opens Resume, Settings and Store. Settings has saved look sensitivity and movement speed, sound, vibration, Reduced motion, language, quality, help, privacy, restore and connectivity. The Store shows six horizontally scrollable product cards. The catalogue shows five portrait rows per page. Both booster refills show cash and rewarded-video offers. All panels use the original designer art. Round controls and portraits preserve aspect, wide faces use authored slice borders, and inner text stays separate from the hit rectangle.

Panel entrances combine a 10-unit slide, uniform 96% to 100% scale and backdrop fade. Closing blocks interaction through the last frame. Press, cancel and release affect the face only. Menu tap audio uses the existing Feel player bank and sound preference. Wallet gains use a single replaceable pulse. Reduced motion bypasses the UI scale and slide effects.

Unity Fake Store delivered the 25-use Search pack and No Ads through the Store buttons. Confirming Restore retained No Ads and left the consumable count unchanged. Two simulated MAX display failures produced separate format/error records and awarded zero extra supplies. iOS managed compilation returned 38 assemblies. Device impressions, real receipts and native iOS packaging still require their platform environments.

Final Unity Play Mode checks passed for the Pause-to-Settings path, a six-card scrollable store, inventory selection, cash refill, 25 distinct catalogue portraits, real pickup and placement, tutorial completion/replay and both loading handoffs. The final run observed four preparation frames. English and Polish settings were rendered at 1280 × 720, 1600 × 720 and 1024 × 768. Assertions checked uniform face scale, an inset on all four text edges, and full visible label text. The Polish privacy label and rewarded-video, ad-privacy and diagnostics labels use the existing translated copy in all 15 locale tables. Current captures are in `Floor1-UI-Preview.jpg`, `Floor1-Settings-Tablet-PL.png` and the individual Floor1 panel screenshots.

The Android development artifact is `Builds/Android/CatPanda-QA.apk` (101,722,181 bytes). Unity reported zero build errors. Android build tools confirmed the title and application ID from Player Settings, ARM64 and a valid APK Signature Scheme v2 debug signature. The packaged DEX contains the four MAX adapters and the APK contains the ARM64 IL2CPP library. SHA-256 is `1A4989C135D93557F1F888330600271E5A64BE635555D36FE429471E7A4DADB7`. Re-run `CatPanda.Editor.PandaPlayAcceptance.Run` for the walkthrough and `CatPanda.Editor.PandaAcceptance.Run` for the two full stock sorts. The next device checks are touch targets and haptics on an Android phone, frame timing, consented Firebase DebugView events and MAX test impressions. Register the six product IDs and provide the Play receipt verification key before store purchase testing.

### 10 December 2026 · Loose toys spilled from the racks

Rebaked the loose floor stock against the 54 current fixtures. Each rack emits an irregular landing patch and a narrower trail. Sparse spaces break up the foreground, with a few individual roll-outs. The 6,600 original IDs, toy types, rack slots and first aimed-at panda are preserved. The stock contains 2,469 side-rest poses, 96 grounded two-toy contacts and 4,035 upright toys. The starter area has 53 side-resting toys and three supported leans. Each independent side pose uses a supporting triangle from the actual plush mesh. A lean uses one upright neighbour and settles when that support is picked. The pose file includes the checksum of the loose layout.

Player translation now sends a short outward ripple through loose toys at foot contact. Nearby meshes compress vertically above the floor and return to their saved pose. Stationary turns, camera cuts, carried toys and rack stock do not trigger contact audio. The pooled Feel bank plays a 0.24-second cloth-brush cue with a distance gate, a variable cooldown and the saved Sound preference. Distant tilted toys use orientation-aware billboards. The first-visit Cinemachine scene continues to show stocked racks, the earthquake and fall, then the black handoff into the already-settled playable floor.

Changed authoring files include `RebakeFloorPiles.py` and `PandaPilePoseBaker.cs`. Runtime files include `Floor1.bytes`, `Floor1Poses.bytes`, `PandaWorld.cs`, `PandaImpostor.shader`, `PandaPlayer.cs` and `ActionAudio/PlushBrush.wav`. The spill revision is marked in new save transactions so an older loose drop that conflicts with the new floor can be reconciled.

In the final bake, 2,646 toy centers lie within two metres of a rack footprint and 1,604 lie beyond four metres. The farthest is 7.87 m from the nearest fixture. Sixty-five of the 96 supported toys tilt by more than 45 degrees. Final floor SHA-256 is `4d4e9812ede2a65fdec03e3b40c871274706fac1a61fe8cb063bd85c4a498db8`. The tipped-pose file matches this layout exactly.

Unity verified floor contact and supported poses against the source meshes, completed two full 6,600-item sorts, loaded a previous flat-layout drop into the revised arrangement and saved its next pickup. Play Mode exercised first-visit loading, the first pick, rack guide, place, both fade timings and the contact wave. The loose toy briefly compressed and its transform returned exactly to rest. Stationary movement and teleport samples produced zero cues. After the first test contact, five successive contacts generated one quiet sound request. The supplied Sound preference gates playback. The close-up and aisle screenshots show the live shop after the first placement. The gameplay screenshot shows the initial untouched floor. Device-speaker volume and physical phone frame times still need a listening and profiling pass.

An additional Play Mode run reloaded the Bootstrap scene after the first placement. The saved game reopened with that toy still on its rack and the intro camera stayed absent throughout the second launch (`PANDA_RETURN_VISIT_PASS`).

The Android development build completed with zero Unity build errors. `Builds/Android/CatPanda-QA.apk` is 83,021,550 bytes, SHA-256 `AEA4F07F94ED30E742D7ABD5A351211576B937DED2B51F24DED0C2F3F0827644`. APK inspection verified the final floor layout, poses and rack guide byte for byte, the cloth-brush audio resource, ARM64 IL2CPP and all four MAX adapter classes. Android build tools verified the v2 debug signature, the requested title and `Com.peri.games.cat.panda.toy.life.tidy.up.game`. Screenshots are [rack close-up](Floor1-Spill-Close.png), [aisle overview](Floor1-Spill-Overview.png) and [initial gameplay](Floor1-Gameplay.png).

### 10 December 2026 · Google Play purchase verification

Assigned the supplied public key without whitespace to `googlePlayPublicKey` in `Assets/CatPanda/Services/Resources/CatPanda/ServiceSettings.asset`. The decoded value is a 2,048-bit RSA SubjectPublicKeyInfo with exponent 65537. The existing Android purchase and restore handlers use this setting when checking Google Play receipts. A purchase from a Play license tester still requires active products in Play Console.

The Google Play validator from the compiled Android player assembly accepted the configured key and rejected a deliberately invalid signature. Unity also loaded the service settings by their runtime resource path and matched the decoded key fingerprint before building.

The updated `Builds/Android/CatPanda-QA.apk` is 83,021,898 bytes, SHA-256 `3A54573245D54E01AA50370F23180F0E89BAD284CFD724E380917FDD80E596AD`. Unity reported zero build errors. Inspection of its serialized service settings matched every character of the supplied key and its exact 392-character field length. APK Signature Scheme v2, the application identity, all three floor data files, the contact audio resource, ARM64 IL2CPP and the four mediation adapters were verified in the delivered build.

### 10 December 2026 · Rack boards and placement limits

Wall-bin boards mount above the rear rim, tall-shelf boards sit above the front lip, and each island bin has one centred board on its two compartment dividers, readable from both aisles. The posts keep their footprint and extend only when a higher toy layer would cover the print. Empty boards use a paw and a localized three-word prompt. Assigned boards show the front portrait, name and filled/total count. The gameplay changes are in `PandaRackSign.cs`, `PandaRackBoards.cs`, `PandaWorld.cs` and `RackBoard.shader`.

The existing profile budgets and partial-rack-first rule still govern placements. `PandaFloor.Placement` now supplies the reason to both the reticle and the interaction button. The domain regression claimed four Rosie Bunny wall bins, reloaded the save, rejected a fifth empty bin, preserved the held bunny and placed it on the fourth. Two full simulations sorted all 6,600 toys. New short board and HUD prompts ship in all 15 locale tables.

A Play Mode test aimed at an ineligible empty rack, pressed the normal Interact button, read the short limit message and checked that the same item stayed in hand while the guide pointed to its assigned rack. The board prompt switched to Polish with the game language. Both island approaches showed the same correctly oriented portrait and count. A wall bin filled to 90/90 kept its print above the top toy layer. The gameplay camera captures are [wall](Floor1-Rack-Wall.png), [full bin](Floor1-Rack-Full.png), [island](Floor1-Rack-Island.png) and [opposite aisle](Floor1-Rack-Island-Reverse.png).

The filled count now sits inside a rounded cream badge with dark numerals. Its optical centre shares the name's centre in the text column. Empty boards have neither a count nor a badge. The floor uses one mesh, one submesh and one material for the 54 boards, including posts, portraits and glyphs. The shared portrait sheet also contains the paw. Rounded shapes are drawn directly in the board shader. The island backs are real geometry. A camera turn or guide highlight requires no mesh rebuild. Updated text, amounts and heights use the same persistent mesh and list storage. The rack completion pulse uses a shared DOTween clock.

On a 1280 x 720 Direct3D 11 render target in a Windows development player, the same 12 boards (six empty, six assigned) were compared with their separate-renderer version. Unity ProfilerRecorder sampled 21 frames per case after 35 warm-up frames. The empty camera measured 1 batch, 1 draw call and 1 SetPass. The separate boards measured 31/31/6 total. The combined boards measured 2/2/2 total. Subtracting the camera baseline gives 30 to 1 board draw calls and 5 to 1 additional SetPass calls. This is a board-only comparison. Android device frame time still needs a device capture.

In the final 1280 x 720 captures, comparing the visible name and badge bounds gave centre differences of 1 px for the wall and full bin, 2 px for the island front, and 1.5 px from the opposite aisle.

The delivered Android development APK at `Builds/Android/CatPanda-QA.apk` is 83,035,180 bytes with SHA-256 `204ABC6831240C6D5F259437505995768551FFB64CDE27FBB41A246342F639E6`. Unity completed the build with zero errors. A clean Gradle launcher package removed 19,288,968 bytes of incremental ZIP gaps. All 1,055 decompressed APK entries matched the Unity build byte for byte. Verified the package name, title, ARM64 library, APK v2 signature, combined renderer and shader, 15 locale resources, floor data, cloth audio, Play public key and all four mediation adapters.

### 10 December 2026 · Rack targeting for Search and Magnet

The sorting reference is Lab_Sorting. The master prompt describes the control and presentation choices in lines 124–146 and the rack route in line 210. Both games use a valid target, a held selection, a matching destination, a 30-second Search and one charge per successful Magnet batch. Cat Panda keeps the aimed plush at its floor size and pose. Its pickup takes 0.28 s with an 8 cm lift and up to 12° of yaw. Lab uses 0.34 s and up to 48°. Cat Panda placement takes 0.28 s and Lab placement takes 0.38 s. Cat Panda's arrow follows its own floor routes to a valid rack. Two presentation differences remain against the master: the hover outline switches immediately, and the player sees a rack pin without a preview of the exact next slot.

When the hand is empty, the Search and Magnet buttons now read the centre reticle at the moment of the tap. If the visible bin or its mounted board is within reach and contains a placed toy, its assigned variant becomes the target. A nearer loose toy, solid obstacle, empty rack or missed aim gives the short localized hint “Aim at a stocked rack.” A held toy continues to take priority. Search highlights loose matches for 30 s. Magnet collects loose copies into free hand slots and leaves the rack stock in place. Rack-based transactions store a placed toy's stable ID so replay can resolve the source after a rack layout migration. The new hint and tutorial text are available in all 15 language tables.

The main Unity Editor stalled on “Importing assets” after requesting script compilation at 18:55. Its IL postprocessor ping was still waiting more than 40 minutes later with no runner process. Ending that editor's single ping helper at 19:40 let Unity start a new runner, receive a successful ping, compile scripts and reload assemblies. The busy window closed and the next asset refresh finished in 0.152 s. The same editor and scene stayed open.

The domain regression passed for held-toy priority, empty bins, the 6-cash Search debit, one Magnet credit and exact pickup ownership after journal replay. Both 6,600-toy sort orders completed. In a separate Unity Play Mode session, the normal Search and Magnet buttons rejected an empty bin and an obstructed stocked board without charging, then accepted the same stocked board with a clear sightline. An immediate repeat Search incurred no second charge. Magnet filled available hand space with the rack's variant and left its placed count unchanged. The existing pick, guide arrow, arrival pin, place and return-visit cases also passed.
The Android build was cancelled on request. The latest booster changes were tested in Unity Play Mode. The distributed APK remains the earlier rack-board build.

### 10 December 2026 · Hover and placement visual review

Reviewed the gameplay pile, guided rack and island screenshots against the master. Proposed a raspberry hover rim (#FF639B) with a thin dark edge and a 0.12 s opacity transition. Search keeps its existing gold. The proposed route chevron and downward arrival pin share the HUD mint (#A3E9C9), a cream detail and the board's dark teal edge (#194340). The pin sits above the board, clear of its name and count. At a valid rack within placing distance, one translucent mint silhouette would use the held toy's actual mesh, next slot, rotation and rack scale. Its cream rim and one short highlight would distinguish the preview from stocked toys. These are design recommendations. Runtime implementation and small-screen checks are pending.

### 10 December 2026 · Hover, route pin and exact-slot preview implemented

Aimed loose toys use a raspberry outline with a dark outer edge. A 0.12 s opacity transition changes targets while the plush stays at its floor pose and size. The stencil mask keeps the outline off the toy's eyes and face. Search keeps its gold highlight. The rack guide now draws a mint chevron with a dark teal edge and cream detail. At the rack it shows a downward portrait pin above the board. The pin tracks the camera between route updates, uses the player's aisle on an island bin, and dims when that rack has a valid slot preview.

An eligible aimed rack shows one translucent mint copy of the carried mesh at authored rack scale. It has a cream rim and a single 0.20 s highlight. Reduced Motion skips the shine. PandaFloor.TryPlacementPose supplies the same next-slot pose for the preview and the actual placement. The preview shares its material across variants and uses the existing mesh. The sorting floor creates no per-slot ghost objects. The redundant “Place here” text was removed over a valid preview. Invalid racks retain their short reason.

Unity Play Mode verified the hover on Mochi Panda, the direction arrow while carrying it, a Blueberry Dino wall bin and a Berry Bun island from both aisles. The real HUD Place action landed both test toys at the preview mesh's position, orientation and scale. An empty hand or quota-blocked rack had no ghost. The booster and journal regressions passed, and both full simulations sorted 6,600 toys. These are 1280 × 720 Windows Editor captures. No Android build was run.

[Hover](Floor1-Cue-Hover.png) · [Direction arrow](Floor1-Cue-Direction.png) · [Wall rack](Floor1-Cue-Wall.png) · [Island front](Floor1-Cue-Island.png) · [Island reverse](Floor1-Cue-Island-Reverse.png)

### 10 December 2026 · Lab Sort touch controls and game panels

The earlier UI handoff missed the joystick because the Cat Panda HUD hid it whenever Unity reported no touch hardware. Compared the Lab Sort movement and camera zones, pause, settings, language, store and supply layouts against the Cat Panda mockup. The left joystick now stays visible at rest, follows a finger inside the movement zone and returns on release. Swiping the right side turns the camera. Its visible eye marker is a Cat Panda addition to the transparent look zone in Lab Sort. HUD buttons take input first. Opening a modal or losing focus releases gameplay gestures. Settings now applies joystick and action size adjustments immediately.

Pause offers Resume, Settings and Store. Settings includes the size sliders and motion, audio, language, graphics and privacy controls. The language picker previews a selection before Apply. The toy catalogue includes all 25 portraits and per-toy counts. Search, Magnet and Carry Capacity show their cash and rewarded offers side by side. The help pages use the same seven steps and control symbols as the tutorial. The satchel, store, store confirmation and floor-complete panel are included in the screenshot gallery. The panel artwork keeps its rounded borders, with inset text, uniform-scale DOTween transitions and a Reduced Motion option.

Unity 6000.3.13f1 Play Mode checks passed on the final source. Two separate simulated pointers moved the player and turned the camera together. A short right-side tap picked the touched toy, a drag did not pick one, and Pause stopped movement and reset the joystick. Both pads also passed an isolated HUD rendering check. The size sliders updated the visible controls and saved values. The normal HUD and panel buttons opened the captured screens. Pressing Place for toy 6,600 opened the completion panel. A simulated pending store response blocked repeat input and allowed returning to the game after 30 seconds without cancelling the request. Two complete floor simulations and wall and centre rack placement checks passed. The review includes 1280 × 720 gameplay and 1024 × 768 and 1600 × 720 layouts, including Polish Settings.

These are Windows Unity Editor captures. Physical Android multitouch and a live store transaction remain unverified. No player build was run. The separate Play Mode project compiled successfully. The open, minimized project editor's last observed refresh still showed an intermediate missing-method error from before the complete editor test source was imported. Windows denied foreground access to that window (`GetCursorPos`, 0x80070005), so its subsequent refresh could not be verified. In the isolated project Unity's own SearchDatabase also logged a startup indexing exception. The checks below ran to completion after indexing.

[Full screenshot gallery](UI-Review/index.html) · [Gameplay controls](Floor1-Gameplay.png) · [Panel overview](Floor1-UI-Preview.jpg) · [Wall rack](Floor1-Cue-Wall.png) · [Centre rack](Floor1-Cue-Island.png) · [Play Mode check results](UI-Review/PlayMode-checks.txt)

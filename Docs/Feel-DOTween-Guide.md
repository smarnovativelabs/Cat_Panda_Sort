# Cat Panda Sort · Feel aur DOTween Pro

Yeh guide Unity designer aur gameplay programmer ke liye hai. Floor 1 par 6,600 toys aur 46 original-size racks hain. 38 racks walls ke saath aur 8 racks chaar islands mein hain. Designer ke supplied sprites mobile uGUI par lage hue hain. Panel aur button skin design atlas se aati hai. **Lab** existing implementation hai. Neeche animation recipes mein starting ranges hain. Cat Panda ki selected timings, controls aur cinematic shake ke liye saath wali Cat_Panda_Sort_Prompt.txt ke sections 2 aur 4 follow karo. Device profiling abhi baqi hai.

**Pehle kis cheez par kaam karein?** Ek plush uthao, sahi rack par rakho, aur dekho ke paw usi plush ke portrait mein badalta hai. In teen moments ko saaf bana lo. Uske baad wallet, celebrations aur cinematic add karo. Is game mein sabse zyada baar pick aur place dekha jayega.

### Guide mein kahan jayen

1. [Lab mein kya mila aur kya reuse karein](#lab)
2. [Import, setup aur ownership](#setup)
3. [Screen aur interaction ke hisaab se motion](#recipes)
4. [Designer aur programmer ke practical recipes](#wiring)
5. [Mobile, accessibility aur testing](#testing)
6. [Docs, blogs aur videos](#sources)
7. [Installed Feel effects ka searchable index](#catalogue)

<a id="lab"></a>
## 1. Lab mein kya mila

Cat aur Lab dono ka editor **6000.3.13f1** hai. Cat mein Built-in Render Pipeline hai. Inspection ke waqt Cat ke Assets mein Feel/Demigiant folders nahin mile. Lab mein `Assets/Feel/{MMFeedbacks,MMTools,NiceVibrations}` aur `Assets/Plugins/Demigiant/{DemiLib,DOTween,DOTweenPro}` maujood hain.

Lab ki DLLs mein DOTween **1.2.420** aur Pro **1.0.244** version strings mili hain. Feel ki exact release local files se establish nahin hui. Online Feel manual inspection ke waqt **6.4** tha. Local effect list aur compile guards ko installed features ke liye use karo. Lab ka DOTween UI, Audio, Physics, Physics2D aur Sprite module enabled hai. Pro ke TMP, DeAudio, DeUnityExtended aur 2D Toolkit integration files mein module marker off hai. TMP animation plan karne se pehle target mein module activate aur compile karo. Lab ka Cinemachine manifest **3.1.7**, uGUI **2.0.0** hai.

Lab ke inspected Core scripts mein direct `MMF_Player` calls nahin mile. Main gameplay aur menu scene YAML mein bhi us component ka direct reference nahin mila. Is audit mein prefabs ke andar har indirect reference resolve nahin kiya gaya. Production examples neeche un scripts se hain jo actual motion, sound ya haptics own karte hain. [Lab UI scripts](../../Lab_Sorting/Assets/_LabSorting/Core/UI) · [Lab sorting scripts](../../Lab_Sorting/Assets/_LabSorting/Core/Sorting)

| Lab reference | Existing behavior | Cat mein faisla |
|---|---|---|
| `DesignerPanelMotion`, `AnimatedPanelClose` | Card 0.94× se rest par 240 ms, alpha 200 ms, close 120 ms. Offer cards stagger hote hain. UI unscaled time par chalti hai. | Isi speed ko baseline rakho. Modal blocker, close button aur Android Back ko ek owner do. |
| `UIButtonMotion`, `SortingHoldButton`, `PressActionButton` | Press 0.92×, release par 4.5% pop 160 ms. Hit padding thumb ko button edge par bhi pakar kar rakhti hai. Kuch actions pointer-down par fire hote hain. | Ek hi input event route rakho. Naya art skin karte waqt fixed hit root aur animated visual child use karna aasaan hai. |
| `SortItem`, `ItemHoverPresentation`, `RackTargetFeedback`, `RackSignFace` | Selection, target outline, held presentation aur rack sign ki apni ownership hai. | Toy ke actual pivot, original mesh scale aur atlas portrait bind karo. Mesh aur UI ka rest pose alag rakho. |
| `SortingFeedback`, `SortingLandingFeedback` | Session events se pick/place/reject, audio aur Nice Vibrations chalte hain. General cue gate 75 ms aur reject gate 180 ms hai. Landing audio ke 3 sources hain. | Ye throttle pehle reuse karo. Har accepted cue ka ek sound aur ek haptic owner ho. |
| `SortedProgressFeedback` | `ItemPlaced` se logical reservation, `ItemPlacementArrived` se HUD merge. Focus loss/restore par authoritative count se sync. | Bulk placement par ek `+N` dikhao. App close ho jaye to granted progress pehle se saved ho. |
| `WalletJuice`, `SortingRewardsHUD`, `SupplyRewardMotion` | Wallet ke 6 pooled coin images, 550 ms flight aur 50 ms stagger. Supply reward icon target ki taraf fly karta hai. | Wallet graphic ke child ko bump do. Purchase, ad ya coin grant ki delivery visual callbacks se independent rakho. |
| `RackCompletionWave`, `SortingCelebration` | Shelf wave draw matrices se banti hai. HUD confetti ka original pool 18 images hai. | Sirf visible rack par ek wave aur sign par ek burst chalao. |
| `DesignerToasts`, `ToastPriority`, `MatchingRackGuide`, `RackLocationPin` | Toast priority, screen bounds aur rack arrow visibility ke existing rules hain. | Tutorial, reward aur offline messages ke darmiyan priority reuse karo. Sign, arrow aur toast ek doosre ko cover na karein. |
| `LoadingPresentation`, `LabCompletionPanel`, `LabDeviceQuality` | Loading logo ka fade 300 ms aur scale 400 ms. Floor panel completion state aur pending presentation check karta hai. Quality mein Auto, Low, Medium, High hain. | Loader se first playable pile ki readiness lo. Report, intro aur floor-throughput FX isi quality selection ko follow karein. |

Lab mein [InteractionFeelPreview.unity](../../Lab_Sorting/Assets/_LabSorting/FeelPreview/InteractionFeelPreview.unity) ek isolated comparison scene hai. Is mein current/proposed, batch, speed aur FX controls ka pattern dekho. Preview ke temporary objects aur setup code ko 6,600-item runtime mein transplant karne ke bajaye Cat ke apne pool aur real session events se test karo.

<a id="setup"></a>
## 2. Setup aur ownership

1. **Import.** Lab ki compatible vendor folders aur unki `.meta` files saath migrate karo. Target mein pehle se maujood copies/GUIDs check karo. Lab ka staging README provenance ke liye hai. Cat ki package list, build settings aur scenes ka faisla Cat ke manifest se karo. Cat ke Built-in shaders/materials preserve karo.
2. **DOTween.** `Tools > Demigiant > DOTween Utility Panel > Setup DOTween…` chalao. UI enable karo. Text component agar legacy `UnityEngine.UI.Text` hai to usi ka update path rakho. TMP use ho to compatible package, TMP integration aur assembly references enable kar ke compile karo. Ek hi tween engine initializer ho. Unity assembly definition use karte waqt verify karo ke dono plugins tumhare caller se visible hain.
3. **Feel.** GameObject par `Add Component > More Mountains > Feedbacks > MMF Player`. Inspector mein feedback add karo, target assign karo, Play Mode mein player ki Play/Stop controls se audition karo. `AutoPlayOnStart` aur `AutoPlayOnEnable` event-driven UI/pools ke liye off. Shared players ko first usable screen se pehle initialize karo. Runtime mein targets ya feedback list badalne par initialization behavior verify karo.
4. **Dependencies.** uGUI Image, CanvasGroup, AudioSource aur regular ParticleSystem wale recipes se shuru karo. Cinemachine feedback ke liye installed adapter ka `MM_CINEMACHINE3` path aur camera listener check karo. Nice Vibrations presets ka source `MOREMOUNTAINS_NICEVIBRATIONS_INSTALLED` guard karta hai. Render-pipeline, VFX Graph, UITK aur TMP entries ka inspector mein aana project packages aur compile symbols par depend karta hai. Empty effects ke liye dummy symbols define karne se dependency resolve nahin hoti.
5. **First proof.** Cat ki ek test panel aur ek rack par teen cheezein chalao: CanvasGroup fade, single pooled particle burst aur sound toggle ke saath ek placement cue. Focus loss, close aur immediate reuse ke baad alpha, size, input aur audio state inspect karo. Phir isi pattern ko baqi screens tak le jao. [DOTween setup](https://dotween.demigiant.com/getstarted.php) · [Feel player guide](https://feel-docs.moremountains.com/mmf-player.html)

| Kaam | Owner | Misal |
|---|---|---|
| Placement, purchase, ad reward, save, booster ka kharcha | Gameplay/service state | Valid placement pehle commit; animation is event ko present karti hai. |
| Position, fade, scale, number, reusable timeline | DOTween core; fixed designer-authored motion ke liye Pro | Modal card ka position aur alpha. |
| Ek event par sound, haptic, sparkle, optional camera impulse | Feel ka shared player **ya** migrated Lab cue | Agar old `SortingFeedback` sound bajata hai to usi event ke Feel stack mein sound band. |
| Layout, safe area, font shaping, hit testing | uGUI/layout/localization owner | `LayoutGroup` cell ki size rakhe; motion inner child par chale. |
| Camera pose/blend; large pile wave | Cinemachine Brain; pile renderer | Scene loader readiness bataye. Brain camera pose likhe. Wave system nearby visuals ki temporary offsets likhe. |

<a id="recipes"></a>
## 3. Cat Panda Sort motion recipes

Neeche durations seconds mein hain. UI distances reference-canvas units hain. Scale values authored **rest scale** ke multiplier hain. Tween ko prefab ki original size, layout aur player ke control-size setting ka ilm hona chahiye.

### UI, menus aur services

| Trigger | Player ko kya dikhe | Owner aur implementation |
|---|---|---|
| Loading screen open | Logo 0.96→1.00 in 0.35 s, alpha 0→1 in 0.25 s | DOTween unscaled. Bar real loading progress follow kare. Shine sirf jab loading lambi ho. First playable area tayyar hote hi handoff. |
| Main menu / Play | Focused Play button ek halki pulse de, tap par foran feedback | Lab button motion. Play tap par single navigation request. Screen exit 0.12–0.16 s. |
| Shop, settings, language aur doosre service panels | Backdrop 0.16 s mein fade hota hai. Card 16 units upar aata hai aur 0.26 s mein 93% se 100% scale tak `OutBack` ke saath settle hota hai. | DOTween root sequence. Opening ke dauran bhi Back ya Close kaam karta hai jab dismiss karne ki ijazat ho. |
| Close, back, backdrop | Card current pose se 0.97× aur fade out 0.12 s | `AnimatedPanelClose` pattern. Background input blocker last frame tak, close callback once, then focus previous button. |
| Button press, drag off, cancel | Press 0.94×, release 1.03→1 over 0.12–0.16 s; drag off par neutral | Outer hit rect fixed. Touch-down logic, pointer-up aur `Button.onClick` ek hi action ko do baar fire na karen. Click sound optional, broad haptic har menu tap par zaroori nahin. |
| Hold-to-pick/place | Ring fill actual hold progress ke saath; release/focus loss par reset | Filled inner image. Hold threshold authority input system ke paas. Disabled state mein pulse band. |
| Toggle, tabs, language rows | Track/thumb ya selected underline 0.12–0.18 s, icon bhi selection bataye | Ek scalar/anchor tween. Rapid selection par current position se retarget. Language badalne ke baad text/layout settle ho, phir rest position capture karo. |
| Slider / quality setting | Value finger ke saath live; release par optional single tick | Har drag sample par sound ya tween spawn karne ki zaroorat nahin. Apply ke baad selected tier ka motion budget foran update. |
| Inventory list / collected dropdown | Container fade 0.14 s; selection chip 1.04× pop. Visible rows hi animate | ScrollRect ke drag/inertia ko priority. Recycled rows par previous ID, tint aur tween reset. Screen-width changes par scroll bounds recalculate. |
| Progress, almost done, floor count | Arrival ke baad bar 0.18–0.25 s mein target tak. Rapid placements merge ho kar ek `+N` | `SortedProgressFeedback` pattern. Authoritative number save se resync. Milestone par ek outline pulse aur readable label. |
| Toast, tip, tutorial step | Ek visible toast, 12–20 units slide + fade. Routine text 1.3–1.8 s ka starting point; long translation ko reading time do | Priority queue, same event coalesce. Controls/tutorial arrow ke liye jagah reserve. Actionable ya blocking message explicit dismiss tak rahe. |
| Currency earn, spend, supply | Earn par 2–6 pooled icons wallet tak; spend par value/tint update; restore par seedha saved amount | `WalletJuice` / `SupplyRewardMotion`. Reward burst verified delivery ke baad. Purchase decline ko success chime na mile. |
| Shop offers / purchasing / rewarded ad | Offer cards 0.04–0.06 s stagger. Pending par busy indicator, success par ek confirmation, fail/no-fill par readable retry | Fulfilment transaction/service owner ke paas. Callback replay par duplicate celebration suppress. App se wapas aane par pending/settled status read karo. |
| Internet / consent / permission / review UI | Connection state banner ka 0.15 s fade; persistent action aur cross clearly visible | Sirf apni pre/post prompt UI animate karo. Native provider sheet OS own karta hai. Offline sorting aur decline button usable rakho. |
| Floor complete / future counter unlock | Placement settle, complete title fade 0.20 s, ek short celebration, phir continue/counter | Floor flag ek baar save. Existing save par restored summary. Future counter mein order accepted, serve aur receipt ke alag short cues. |

### Sorting, world-space UI aur cinematic

| Trigger | Proposed effect | Implementation aur fallback |
|---|---|---|
| Crosshair toy par aaye / nikle | Selected silhouette aur localized naam; exit par 0.08 s fade | Sirf current target. Same toy par har frame retrigger band. Low tier par stable outline aur label kaafi. |
| Pick / held swap | Toy 0.15–0.22 s mein lower-right hand socket ki taraf. Ek soft cloth sound, optional Selection tap | Travel ek hi owner kare. Mesh pivot correct karo. Ground 1.5× aur shelf 1.0×; held pose ko screen par next target visible rehne ke liye tune karo. |
| Empty rack claim | Pehli accepted placement par paw 0.08 s fade-out; portrait 0.12 s fade-in. Sign child 1.04→1 | Do fixed-aspect atlas Images. Bind same item ID jo save mein gaya. Reload par final portrait seedha dikhao. |
| Hover valid rack / place | Next free slot ka ghost. Toy 0.18–0.30 s short arc mein aaye, shelf pose 1.0×, contact par soft settle aur ek tick | Slot pehle reserve. Moving visual ka arrival event HUD merge trigger kare. Last item par place sound aur rack chime mein chhota gap rakho. |
| Wrong rack / full rack / hands full | Reason icon + short text. Sign ka 2–4 units side nudge, 0.12–0.16 s | `DOPunchAnchorPos` on sign child ya local sprite tint. Held state stable; repeated invalid taps par Lab ka 180 ms reject gate. Reduced motion mein sirf icon/text. |
| Drop / throw / toss | Release arc; first meaningful landing par soft contact aur optional 1–3 pooled specks | Rigidbody active ho to usi transform par DOTween move mat chalao. Contact cue pehli impact par gate. Sleeping items ko effects ke liye jagana zaroori nahin. |
| Rack guidance booster | Valid target par pin aur direction arrow. Destination change par 0.10–0.15 s transition; arrival par ring ek baar | Lab `MatchingRackGuide` se occlusion/UI-blocker logic. Drop, full rack, item swap, level unload par old marker aur loops clear. |
| Magnet / multi-pick | Representative toys staggered flight, count `+N`, one audio/haptic per batch | Visible pooled proxies; real collection IDs sab resolve. Full capacity ya interrupted batch par missing/duplicate items test karo. |
| Rack complete | Qareebi shelf se door wali shelf tak ek halki wave, sign par warm rim, chime aur optional short haptic | Rack body aur static colliders fixed rahen. Completion event ek shared feedback player se sign par one-shot FX chalaye. |
| Walking through piles | Qareebi plush thore side par hil kar apni saved rest pose par wapas | Movement direction aur distance falloff se shared render offset. Picked toy ko isi frame wave se detach. Device tier ke saath active radius kam karo. |
| Cinemachine opening / skip | Do racks ke close-up mein naam, front sprite aur count dikhein. Chand toys giren, ek earthquake impulse aaye, phir fade out aur gameplay par fade in ho. | Brain camera aur shake sambhale. DOTween ka unscaled CanvasGroup fade opaque ho tab camera switch karo. Preview ke dauran loader spawn, pehli pile aur ek usable rack ready kare. Skip aur normal finish ek hi handoff use karein. |
| Future floor / customer serve | Floor label fade, next counter par ek marker; serve par short receipt pulse | Saved floor/customer state se event aayega. Ek hi customer/order par re-entry mein reward cue duplicate na ho. |

<a id="wiring"></a>
## 4. Designer aur programmer ke practical recipes

### Feel mein rack completion author karo

1. Ek scene-level `RackCompleteFX` banao. Is par `MMF_Player` lagao. Visible rack complete hone par is emitter ka position rack sign ke anchor par set karo. Agar ek waqt mein do near racks complete ho sakte hain, chhota bounded emitter pool rakho.
2. Inspector mein **Particles → Particles Play** add karo. Local `MMF_Particles` mein mode `Emit` aur `BoundParticleSystem` hai. Ek short non-looping pooled sparkle use karo. Prefab ke emission count aur lifetime ko quality tier se set karo.
3. Chime ka owner select karo. Agar Lab chime already enabled hai, Feel player sirf visual chalaye. Agar sound migrate kar rahe ho to sign anchor par configured AudioSource/clip ka Feel feedback lagao aur us cue ka old playback hatao. Haptics ke liye bhi yahi rule. Shared accessibility toggles dono routes par apply hon.
4. Sound aur particles same beat par start ho sakte hain. **Pause → Pause** us point ke baad ke feedbacks ko delay karta hai. **Holding Pause** pichhle feedbacks ke khatam hone ka intezar bhi karta hai. Particle lifetime/music ki wajah se agla gameplay action block na ho. Repeat/loop sirf deliberate idle effects ke liye, explicit exit ke saath.
5. Player ke `CooldownDuration`, `CanPlayWhileAlreadyPlaying`, `OnlyPlayIfWithinRange`, intensity aur scaled/unscaled time set karo. Per-emitter cooldown ki wajah se doosre rack ki completion miss na ho. `StopFeedbacksOnDisable` aur `RestoreInitialValuesOnDisable` available hain; pooled particles, AudioSource aur deactivated targets ka reset separately verify karo. `PerformanceMode` Lab ke player mein **Inspector refresh** ki setting hai.
6. Runtime se `PlayFeedbacks(signPosition, intensity)` call kar sakte ho. Direct-target feedbacks ko apna actual target chahiye. Camera/postFX jaisay broadcast feedbacks ko matching channel aur receiver/shaker chahiye. Inspector ka Play button pehle test karo, phir real last-item event. [Feel concepts](https://feel-docs.moremountains.com/core-concepts.html) · [Recipes](https://feel-docs.moremountains.com/recipes.html)

### DOTween Pro mein ek panel ya path author karo

- **Fixed visual.** Card ke andar `MotionRoot` par `DOTweenAnimation` add karo. Uniform Scale, 0.96→authored rest, 0.22 s, `Ease.OutCubic`. Start/end convention Inspector mein preview karo. Root par gameplay/controller-triggered panel ho to AutoPlay off. Designer-only accent ke liye component achha hai; cancellable panel mein open/close dono ek hi presenter own kare.
- **Script sequence.** `Append` pichli step ke baad, `Join` last insertion ke start par, `Insert(t,…)` exact offset par, `AppendInterval` deliberate hold ke liye. Per-child ease do; master timeline ko linear rehne do jab individual timings precise hon. Paused menus ke liye root par `SetUpdate(true)`. Screen close/rebind par apni stored root `Sequence.Kill(false)` aur rest-state restore karo. `Kill(true)` completion fire kar sakta hai.
- **Control aur reuse.** One-shot normal auto-kill; fixed reusable sequence ho to `SetAutoKill(false)`, `Pause`, `Restart`/backwards aur teardown par `Kill`. Built sequence ko start ke baad append karne ki bajaye nayi sequence banao. Nested tween ek sequence ki ownership mein rehta hai. `SetLink` root par destroy cleanup mein madad karta hai; pooling wale disable ko explicitly handle karo. Recycled tweens ke stale references clear karo.
- **Pro Path.** Static showcase ke liye 3–4 local waypoints, path gizmos aur Live Preview use karo. Camera-facing direction ya rotation lock inspect karo. Rack target move ho, UI resize ho ya gameplay slot play ke dauran badal sakta ho to current anchors se short runtime path nikaalo. 2D wallet ke liye Canvas space mein `DOAnchorPos`; 3D toy ke liye known local/world basis. Screen position ko canvas local mein convert karte waqt sahi canvas camera lo.
- **Aur kya animate hota hai.** Installed Pro visual editor mein move/local move, rotate/local rotate, scale, color, fade, text, position/rotation/scale punch aur shake, camera aspect/background/FOV/ortho/pixel rect/rect aur UI width/height milte hain. Core code mein `DOTween.To` custom float/color, material property, UI fill, number aur audio volume ke liye hai. Local Pro shortcuts mein `DOSpiral` bhi hai. Optional TMP module mein `DOCounter`, `DOText` aur `DOTweenTMPAnimator` se character-level accents milte hain. Long localized text aur frequently changing totals ke liye whole-label fade ya integer count zyada readable hai. [Pro capabilities](https://dotween.demigiant.com/pro.php) · [DOTween API](https://dotween.demigiant.com/documentation.php)

### Ek working pattern · Rack sign portrait reveal

Prefab ke sign child par do same-size Images hain. Neeche `portrait` ki CanvasGroup sirf nayi image fade karti hai; neeche paw atlas image constant reh sakti hai **agar portrait ka opaque plate usay poora cover kare**. Transparent plush art ke liye separate paw CanvasGroup ko fade karo, jaisa is example mein hai. Dono decorative Images ka Raycast Target off. State restore par `Bind(sprite, false)` call karo.

```csharp
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public sealed class RackSignPortrait : MonoBehaviour
{
    [SerializeField] private CanvasGroup paw;
    [SerializeField] private CanvasGroup portrait;
    [SerializeField] private Image portraitImage;
    private Sequence reveal;

    public void Bind(Sprite sprite, bool animate)
    {
        StopReveal();
        portraitImage.sprite = sprite;
        portraitImage.preserveAspect = true;
        bool assigned = sprite != null;
        paw.alpha = assigned ? 0f : 1f;
        portrait.alpha = assigned ? 1f : 0f;
        if (!assigned || !animate || !isActiveAndEnabled)
            return;

        paw.alpha = 1f;
        portrait.alpha = 0f;
        reveal = DOTween.Sequence().SetUpdate(true);
        reveal.Append(paw.DOFade(0f, 0.08f));
        reveal.Append(portrait.DOFade(1f, 0.12f));
        reveal.OnKill(() => reveal = null);
    }

    private void StopReveal()
    {
        reveal?.Kill(false);
        reveal = null;
    }

    private void OnDisable()
    {
        StopReveal();
        bool assigned = portraitImage.sprite != null;
        paw.alpha = assigned ? 0f : 1f;
        portrait.alpha = assigned ? 1f : 0f;
    }
}
```

Call `Bind` on first assignment, restore or rack reuse. Har copy place hote waqt already-bound sign ko replay mat karo. Real rack binding `RackSignPortrait` ke bahar session save karta hai. Pooled rack ko next ID par bind karte waqt authoritative sprite ya `null` pass karo.

### Feel ki baqi capabilities ka istemal

| Family | Cat Panda mein kahan use karein |
|---|---|
| Transform, springs, animation | Held plush ka soft settle, single sign ka spring, future customer ka animator state. Collider/root alag rakho. Spring rest target aur damping pooled reset mein restore karo. |
| UI, TMP, floating text, UI Toolkit | Progress fill, crossfade, `+N`, modal alpha. Legacy uGUI ke liye uGUI feedback. UITK styles sirf UIDocument screen par. Localized joined glyphs ko individual letters mein animate karne se pehle readability test karo. |
| Renderer, materials, lights | Valid rack rim, completion glint aur sprite change. Shared material ki property sab racks ko badal sakti hai. Per-instance data shader/renderer path ke mutabiq do. Camera-wide shader global sirf intentional whole-floor effect ke liye. |
| Audio, mixers, haptics | Pick cloth, soft landing, wrong-slot tick, completion chime. Mixer snapshots menu ducking ke liye. Haptic preset sab se aasaan mobile default; long continuous patterns ke liye explicit stop on pause/disable. |
| Particles, trails, sprites | Pooled sparkle on rack sign, short booster trail, portrait swap. Flash/overdraw ko background aur icon readability ke against inspect karo. VFX Graph adapter ko supported configuration par hi choose karo. |
| Camera, time, post-process | Optional high-tier final beat par light impulse. Routine placements mein camera stable. Slow motion ya freeze author karte waqt gameplay timer, unscaled UI aur ad resume independent rakho. Built-in floor ki baseline appearance normal material/UI feedback se hasil karo. |
| GameObject, events, sequence, scene, debug | Decorative prop activation, feedback chaining, timeline delays, channel-specific cue aur preview logging. Financial/save state ya scene activation ko designer feedback callback ka sole owner mat banao. |
| MMTools | Object pooling, sound manager, progress bars, floating text, scene loading aur events library mein milte hain. Lab ka existing working system pehle choose karo. Do pools/audio managers ya do loading flows parallel initialize karne ka startup cost check karo. |

<a id="testing"></a>
## 5. Mobile, accessible UI aur test pass

**6,600 toys ka matlab 6,600 feedback components nahin.** Persistent stock data mein rakho. Camera ke qareeb interactive objects aur transient UI effects pool karo. Single event par ek targeted presentation, door ke items par shared mesh/instanced display. Per-toy tweener, audio source, particle system, MMF player, Canvas ya idle Update lagane se pehle representative hardware par cost measure karo.

| Suggested starting limit | Low | Medium | High |
|---|---|---|---|
| Wallet burst / rack HUD confetti | 2 coins / 0–4 pieces | 4 / 8 | 6 / 12–18 |
| Placement / completion | Outline + sign + tick | Upar ke saath short rack-local sparkle | Same cues plus instanced shelf wave |
| Cinematic spill | 12 visible pooled proxies | 24 | 40; frame spike par count ghatayein |
| Ground wave | Chhota nearby radius ya off | Nearby visible items | Bara radius sirf measured headroom par |

- **Startup.** First usable rack, first pile, UI aur small FX pools loading ke budget mein warm karo. Baqi floor ko batches mein. `DOTween.SetTweensCapacity` ke numbers peak active tweeners/sequences naap kar set karo, normal play se pehle. Object pooling, tween recycling aur material batching alag optimizations hain. [DOTween support](https://dotween.demigiant.com/support.php) · [Feel pooling](https://feel-docs.moremountains.com/mmtools-object-pooling.html)
- **Canvas aur art.** Mostly static HUD aur frequently changing counters/FX ko measured canvas boundaries do. Har widget ka apna Canvas banana draw calls barha sakta hai. FX Images par Raycast Target off; invisible interactive overlays ki `blocksRaycasts` verify karo. Sprite Editor mein corners ke bahar border mark karke `Sliced` rounded frames banao. Progress ki frame alag, fill alag, near-zero par caps ka min-width/mask handle karo. 2048² portrait atlas, equal padding aur Preserve Aspect. Narrow/wide phones, tablet, long translations, supported RTL fonts, safe areas aur actual finger-size close target dekh kar approve karo. [Unity UI performance guide](https://unity.com/how-to/unity-ui-optimization-tips)
- **Reduced motion.** Suggested setting mein shake, camera impulse, large zoom, flourish, confetti aur looping pulse off. Selection outline, success icon, text aur final numeric state foran ya chhote fade se dikhein. Sound/haptics independent. Wrong/success ke liye rang ke saath icon/text bhi ho. Photosensitive players ke liye repeated screen flash ki jagah rack-local cue rakho.
- **Burst priorities.** Last placement, wallet merge, rack complete aur floor complete same frame mein ho sakte hain. Logical rewards sab apply hon. Visual order rakho: contact → rack sign → floor summary. Routine coins/particles coalesce ho sakte hain. Different pending rewards ki quantities silently drop na hon.
- **Profile.** Ek hi device/build/quality par effects off aur on compare karo. Unity Profiler CPU Timeline mein Scripts, UI rebuild, GC.Alloc aur frame spikes dekho. Rendering/Frame Debugger se batches, SetPass aur transparent overlap; Memory Profiler se pool warm-up aur repeated scene loads ke baad retained objects. 30 FPS par frame budget 33.3 ms; 60 FPS par 16.7 ms. p95 frame time ke saath worst hitch aur cold-start-to-first-pick report karo.

| Test | Pass condition |
|---|---|
| Modal ko 20 baar rapid open/close, pause mein Back, phir orientation/language change | Aakhri requested state sahi, screen ke neeche tap leak nahin, text clip nahin, cross hit area stable. |
| 100 rapid picks/placements, 10 invalid taps, ek full rack | Correct count aur portrait, ek rack chime, throttled reject, pool usage bounded. |
| Pick while toy wave mein hai; held item badalte waqt booster active | Rest position mein drift nahin, jitne items uthay utne recorded, marker correct rack ya clear. |
| Skip intro at start, middle, last frame; app background during spill | Camera/input ek baar restore, preview stock clear, save progress intact. |
| Save/relaunch mid-placement, mid-wallet flight, ad return, IAP restore | Counters, entitlements aur rack state authority se sync; duplicate grants/feedback nahin. |
| Low/High switch during celebration; sound/haptics/reduced motion toggle | Essential UI har tier par readable; off karte hi optional cues rukte hain. Unsupported haptics par sorting chale. |
| Stress floor at 6,000 / 6,600 / 7,000, 180° camera turn, all racks full | Busy frame ke CPU/GPU/memory numbers record; pickup, booster aur menu response responsive. |

<a id="sources"></a>
## 6. Docs, blogs aur video study

| Resource | Is project ke liye kya dekhna hai |
|---|---|
| [DOTween documentation](https://dotween.demigiant.com/documentation.php) · [Pro](https://dotween.demigiant.com/pro.php) · [Support/FAQ](https://dotween.demigiant.com/support.php) | Sequence timing, kill/reuse, independent update, modules aur setup. New website API ko local DLL/XML se match karo. |
| [Feel MMF Player](https://feel-docs.moremountains.com/mmf-player.html) · [Core concepts](https://feel-docs.moremountains.com/core-concepts.html) · [Recipes](https://feel-docs.moremountains.com/recipes.html) | Trigger, timing, channel/receiver aur prefab authoring. Camera impulse aur button interaction ki recipe ko single target par audition karo. |
| [Complete Feel list](https://feel-docs.moremountains.com/list_mmfeedbacks.html) · [Springs](https://feel-docs.moremountains.com/springs.html) · [MMTools](https://feel-docs.moremountains.com/mmtools.html) | Local index mein class dhoondo. Phir optional package, receiver aur inspector setup ka current reference kholo. |
| [Yarsa DevBlog · Dynamic Panel Animation](https://blog.yarsalabs.com/dotween-unity-animation-part3/) · [Unity · Optimization tips for UI](https://unity.com/how-to/unity-ui-optimization-tips) | Pehle article se panel travel + CanvasGroup fade ka workflow. Cat mein actual RectTransform/safe area se offset nikalo. Unity article se canvas boundaries, raycasts aur scroll list cost evaluate karo. |
| [More Mountains · MMF Player](https://www.youtube.com/watch?v=wef688wkbPc) · [Feedbacks, transform example at 16:34](https://www.youtube.com/watch?v=2tdPNGJ45eY&t=994s) | Pehla tutorial modern player workflow ke liye. Doosre mein transform ka initial state capture aur Inspector example dekho. Purane component ka naam `MMFeedbacks` hai; new prefab par `MMF_Player` use karo. |
| [Demigiant · Animation Visual Editor](https://www.youtube.com/watch?v=gkI7iQ23pw0) · [Path Visual Editor](https://www.youtube.com/watch?v=XkJoSNlRMWI) | Pehle mein target text, duration, delay, easing aur loops set hote hain. Path demo mein Scene handles aur relative waypoints saath move karte hain. Modal accent aur intro proxy ki alag practice karo. |
| [Sort The Cats trailer](https://store.steampowered.com/app/5278000/) · [Capybaras hover at 0:12](https://www.youtube.com/watch?v=KyK-0cKhx94&t=12s) · [Brick hover at 1:38](https://www.youtube.com/watch?v=myYEx_kqVZ4&t=98s) | Gameplay reference. Cat project mein apni shelf-to-floor opening, one-target outline aur right-side held plush. |

<a id="catalogue"></a>
## 7. Lab ke installed Feel feedbacks ka index

Neeche menu label aur corresponding C# class di hai. Index Lab ke `Assets/Feel` source mein declared `FeedbackPath` se bana hai. Compile guards, optional dependencies aur obsolete entries bhi count hoti hain. Inspector mein visible subset target configuration par depend karega. Feedback ke actual fields aur required receiver dekhne ke liye class name se source search karo.

<!-- local-index -->

**196 entries · 21 Inspector categories.**

### Animation · 5

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Animation Crossfade | `MMF_AnimationCrossfade` | Idle se serve clip ka soft blend. |
| Animation Parameter | `MMF_Animation` | Future customer ke Animator ka serve trigger ya mood parameter. |
| Animator Play State | `MMF_AnimatorPlayState` | Known celebration state seedha play. |
| Animator Speed | `MMF_AnimatorSpeed` | Preview ya celebration clip ki speed tune. |
| Sprite Sheet Animation | `MMF_SpriteSheetAnimation` | Paw sparkle ki authored frame strip. |

### Audio · 19

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Audio Filter Distortion | `MMF_AudioFilterDistortion` | Stylized booster demo; gentle plush contact ke liye low ya off. |
| Audio Filter Echo | `MMF_AudioFilterEcho` | Bari shop ki optional intro echo. |
| Audio Filter High Pass | `MMF_AudioFilterHighPass` | Transition mein bass kam. |
| Audio Filter Low Pass | `MMF_AudioFilterLowPass` | Menu backdrop ke saath ambience muffling. |
| Audio Filter Reverb | `MMF_AudioFilterReverb` | Floor-specific room sound. |
| AudioMixer Snapshot Transition | `MMF_AudioMixerSnapshotTransition` | Menu khulne par shop ambience duck. |
| AudioSource | `MMF_AudioSource` | Pehle se assigned source ko play/stop. |
| AudioSource Pitch | `MMF_AudioSourcePitch` | Short placement streak mein halki pitch variation. |
| AudioSource Stereo Pan | `MMF_AudioSourceStereoPan` | Off-screen reward ki directional sound, mono device par bhi test. |
| AudioSource Volume | `MMF_AudioSourceVolume` | Local menu bed fade. |
| MMPlaylist | `MMF_Playlist` | Menu/room ambience ki playlist. |
| MMSoundManager All Sounds Control | `MMF_MMSoundManagerAllSoundsControl` | Global pause/stop ka coordinated route. |
| MMSoundManager Save and Load | `MMF_MMSoundManagerSaveLoad` | Audio settings persistence ko Cat settings owner se coordinate karo. |
| MMSoundManager Sound | `MMF_MMSoundManagerSound` | Pool se routed one-shot. |
| MMSoundManager Sound Control | `MMF_MMSoundManagerSoundControl` | Playing cue ki ID se control. |
| MMSoundManager Sound Fade | `MMF_MMSoundManagerSoundFade` | Ek active sound ka fade. |
| MMSoundManager Track Control | `MMF_MMSoundManagerTrackControl` | Music/SFX bus ka state. |
| MMSoundManager Track Fade | `MMF_MMSoundManagerTrackFade` | Ambience bus fade jab intro guide shuru ho. |
| Sound | `MMF_Sound` | One-shot cloth, click, tick ya chime. |

### Camera · 11

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Camera Shake | `MMF_CameraShake` | Floor celebration ka optional camera response. |
| Camera Zoom | `MMF_CameraZoom` | Showcase detail par temporary zoom. |
| Cinemachine Impulse | `MMF_CinemachineImpulse` | Authored impulse event. Matching listener zaroori. |
| Cinemachine Impulse Clear | `MMF_CinemachineImpulseClear` | Skip/restore mein residual impulses clear, shared channels ka asar check. |
| Cinemachine Impulse Source | `MMF_CinemachineImpulseSource` | Existing impulse source ko trigger. |
| Cinemachine Transition | `MMF_CinemachineTransition` | Intro se gameplay camera handoff ke liye adapter option. |
| Clipping Planes | `MMF_CameraClippingPlanes` | Inspection camera ke near/far limits; hand mesh clip check. |
| Fade | `MMF_Fade` | Scene-ready cut ko full-screen fade se cover. |
| Field of View | `MMF_CameraFieldOfView` | First reveal mein mild lens change; Brain ownership resolve. |
| Flash | `MMF_Flash` | Rare screen flash ko low-motion profile mein replace. |
| Orthographic Size | `MMF_CameraOrthographicSize` | Orthographic preview ya item-card camera ka framing. |

### Debug · 3

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Break | `MMF_DebugBreak` | Editor mein exact event frame inspect. |
| Comment | `MMF_DebugComment` | Designer stack mein beat ka maqsad likho. |
| Log | `MMF_DebugLog` | Preview mein one-shot order trace. |

### Events · 2

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| MMGameEvent | `MMF_MMGameEvent` | Named presentation message; unsubscribe on disable. |
| Unity Events | `MMF_Events` | Prefab-local presentation hook. |

### Feedbacks · 4

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Feedbacks Player | `MMF_Feedbacks` | Configured player trigger. |
| MMF Player Chain | `MMF_PlayerChain` | Reward sequence ke agle feedback player ko chain. |
| MMF Player Control | `MMF_PlayerControl` | Active player ko stop/pause/resume. |
| MMF Reference Holder | `MMF_ReferenceHolder` | Reusable stack ke target references expose. |

### GameObject · 12

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Broadcast | `MMF_Broadcast` | Configured receiver par message; reception profile karo. |
| Collider | `MMF_Collider` | Interactive pickup proxy ki 3D collision; domain state authorizes change. |
| Collider2D | `MMF_Collider2D` | 2D preview ki collision. |
| Destroy | `MMF_Destroy` | Disposable editor/showcase object; reusable coins pool mein lautao. |
| Enable Behaviour | `MMF_Enable` | Temporary highlight presenter enable. |
| FloatController | `MMF_FloatController` | Procedural glint ka scalar drive. |
| Instantiate Object | `MMF_InstantiateObject` | Rare showcase prop; frequent FX pool karo. |
| MMRadioSignal | `MMF_RadioSignal` | Multiple decorative receivers ko ek shared changing signal. |
| Property | `MMF_Property` | Supported target property animate; direct binding pehle verify. |
| Rigidbody | `MMF_Rigidbody` | 3D throw proxy ka response. |
| Rigidbody2D | `MMF_Rigidbody2D` | Optional 2D preview prop ka response. |
| Set Active | `MMF_SetActive` | Decorative marker toggle. |

### Haptics · 6

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Haptic Clip | `MMF_NVClip` | Authored rack-complete pattern. |
| Haptic Continuous | `MMF_NVContinuous` | Held booster ke limited duration ka rumble. |
| Haptic Control | `MMF_NVControl` | Pause, skip ya release par haptic playback stop. |
| Haptic Emphasis | `MMF_NVEmphasis` | Intensity/sharpness se ek tactile accent. |
| Haptic Preset | `MMF_NVPreset` | Pick Selection ya place Light Impact, device/setting ke saath. |
| Haptics DEPRECATED! | `MMF_Haptics` | Legacy scenes ko samajhne ke liye. Naye presets ke liye Nice Vibrations route. |

### Lights · 2

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Light | `MMF_Light` | Showcase bulb intensity/color. Additional real-time lights ka cost profile. |
| Light2D_URP | `MMF_Light2D_URP` | URP 2D dedicated scene mein sign light; current 3D Built-in floor ke liye optional. |

### Loop · 2

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Looper | `MMF_Looper` | Bounded tutorial pulse repeat. |
| Looper Start | `MMF_LooperStart` | Repeat block ki shuruat mark karo. |

### Particles · 4

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Particles Instantiation | `MMF_ParticlesInstantiation` | Occasional spawned burst; warm/pool strategy verify. |
| Particles Play | `MMF_Particles` | Existing system par play/emit; sign sparkle. |
| VisualEffect | `MMF_VisualEffect` | VFX Graph supported build par effect trigger. |
| VisualEffectSetProperty | `MMF_VisualEffectSetProperty` | Graph parameter se color/intensity control. |

### Pause · 2

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Holding Pause | `MMF_HoldingPause` | Pehle active feedbacks ki completion ke baad inter-beat hold. |
| Pause | `MMF_Pause` | Niche wale feedbacks ko specified delay do. |

### PostProcess · 32

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Bloom | `MMF_Bloom` | Highlight ki glow. |
| Bloom HDRP | `MMF_Bloom_HDRP` | Highlight ki glow. |
| Bloom URP | `MMF_Bloom_URP` | Highlight ki glow. |
| Channel Mixer HDRP | `MMF_ChannelMixer_HDRP` | Channel mix se scene palette change. |
| Channel Mixer URP | `MMF_ChannelMixer_URP` | Channel mix se scene palette change. |
| Chromatic Aberration | `MMF_ChromaticAberration` | Intro accent; small text par readability risk. |
| Chromatic Aberration HDRP | `MMF_ChromaticAberration_HDRP` | Intro accent; small text par readability risk. |
| Chromatic Aberration URP | `MMF_ChromaticAberration_URP` | Intro accent; small text par readability risk. |
| Color Adjustments HDRP | `MMF_ColorAdjustments_HDRP` | Scene exposure/contrast/tint mood. |
| Color Adjustments URP | `MMF_ColorAdjustments_URP` | Scene exposure/contrast/tint mood. |
| Color Grading | `MMF_ColorGrading` | Authored scene palette blend. |
| Depth Of Field | `MMF_DepthOfField` | Showcase focus; mobile GPU time measure. |
| Depth Of Field URP | `MMF_DepthOfField_URP` | Showcase focus; mobile GPU time measure. |
| Depth of Field HDRP | `MMF_DepthOfField_HDRP` | Showcase focus; mobile GPU time measure. |
| Exposure HDRP | `MMF_Exposure_HDRP` | Lighting transition ka exposure. |
| Film Grain HDRP | `MMF_FilmGrain_HDRP` | Stylized look; toy texture clarity inspect. |
| Film Grain URP | `MMF_FilmGrain_URP` | Stylized look; toy texture clarity inspect. |
| Global PP Volume Auto Blend | `MMF_GlobalPPVolumeAutoBlend` | Scene volume ka weight blend. |
| Global PP Volume Auto Blend URP | `MMF_GlobalPPVolumeAutoBlend_URP` | Scene volume ka weight blend. |
| Lens Distortion | `MMF_LensDistortion` | Optional lens accent. |
| Lens Distortion HDRP | `MMF_LensDistortion_HDRP` | Optional lens accent. |
| Lens Distortion URP | `MMF_LensDistortion_URP` | Optional lens accent. |
| Motion Blur HDRP | `MMF_MotionBlur_HDRP` | Fast showcase shot ke liye optional; reduced motion off. |
| Motion Blur URP | `MMF_MotionBlur_URP` | Fast showcase shot ke liye optional; reduced motion off. |
| PPMovingFilter | `MMF_PPMovingFilter` | Moving post-process filter, matching receiver setup dekho. |
| Panini Projection HDRP | `MMF_PaniniProjection_HDRP` | Wide-angle edge projection control. |
| Panini Projection URP | `MMF_PaniniProjection_URP` | Wide-angle edge projection control. |
| Vignette | `MMF_Vignette` | UI se door edge emphasis. |
| Vignette HDRP | `MMF_Vignette_HDRP` | UI se door edge emphasis. |
| Vignette URP | `MMF_Vignette_URP` | UI se door edge emphasis. |
| White Balance HDRP | `MMF_WhiteBalance_HDRP` | Mood temperature/tint. |
| White Balance URP | `MMF_WhiteBalance_URP` | Mood temperature/tint. |

### Renderer · 14

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Flicker | `MMF_Flicker` | Rare decorative prop twinkle, full-screen strobe avoid. |
| Fog | `MMF_Fog` | Floor atmosphere ka optional change. |
| Line Renderer | `MMF_LineRenderer` | Booster ka route line reveal. |
| MMBlink | `MMF_Blink` | Short local marker blink. |
| Material | `MMF_Material` | Specific prop ka material swap. |
| Material Set Property | `MMF_MaterialSetProperty` | Highlight shader ka exposed parameter. |
| Shader Global | `MMF_ShaderGlobal` | Puri scene ke shared shader uniform; rack-local color ke liye per-instance control. |
| ShaderController | `MMF_ShaderController` | Authored shader curve se shine. |
| Skybox | `MMF_Skybox` | Future floor reveal mein sky mood. |
| Sprite | `MMF_Sprite` | Sprite asset swap, jaise world sign art. |
| SpriteRenderer | `MMF_SpriteRenderer` | World-space marker ka renderer feedback. |
| Texture Offset | `MMF_TextureOffset` | Reward ribbon scroll. |
| Texture Scale | `MMF_TextureScale` | Decorative UV zoom; UI corners ko 9-slice se preserve. |
| Trail Renderer | `MMF_TrailRenderer` | Magnet fly ka short limited trail. |

### Scene · 2

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Load Scene | `MMF_LoadScene` | Optional loader request; readiness aur save game coordinator own kare. |
| Unload Scene | `MMF_UnloadScene` | Intro presentation additive scene clean-up, agar woh architecture select ho. |

### Springs · 5

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Spring Color | `MMF_SpringColor` | Sign tint ka damped return. |
| Spring Float | `MMF_SpringFloat` | Emphasis intensity settle. |
| Spring Vector2 | `MMF_SpringVector2` | UI icon offset settle. |
| Spring Vector3 | `MMF_SpringVector3` | Plush visual offset settle. |
| Spring Vector4 | `MMF_SpringVector4` | Custom four-component shader/UI data ka settle. |

### TextMesh Pro · 15

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| TMP Alpha | `MMF_TMPAlpha` | Label fade. |
| TMP Character Spacing | `MMF_TMPCharacterSpacing` | Short heading par tracking accent; shaped scripts check. |
| TMP Color | `MMF_TMPColor` | Selected amount tint. |
| TMP Count To | `MMF_TMPCountTo` | Short score/coin integer count. |
| TMP Count To Long | `MMF_TMPCountToLong` | Bari cumulative currency display. |
| TMP Dilate | `MMF_TMPDilate` | SDF face weight shift, atlas padding check. |
| TMP Font Size | `MMF_TMPFontSize` | Short isolated badge emphasis; layout reflow measure. |
| TMP Line Spacing | `MMF_TMPLineSpacing` | Dedicated title reveal. |
| TMP Outline Color | `MMF_TMPOutlineColor` | Achievement label rim tint. |
| TMP Outline Width | `MMF_TMPOutlineWidth` | Localized label border highlight. |
| TMP Paragraph Spacing | `MMF_TMPParagraphSpacing` | Multi-paragraph tutorial card; layout stability check. |
| TMP Softness | `MMF_TMPSoftness` | Title edge softness. |
| TMP Text | `MMF_TMPText` | Prepared localized string swap. |
| TMP Text Reveal | `MMF_TMPTextReveal` | Optional skippable tutorial type-on, shaped text accessibility check. |
| TMP Word Spacing | `MMF_TMPWordSpacing` | Short stylized title spacing; translated body text readability preserve. |

### Time · 2

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Freeze Frame | `MMF_FreezeFrame` | Optional rare cutscene beat, input/purchase deadlines se alag. |
| Timescale Modifier | `MMF_TimescaleModifier` | Cinematic slow/restore; pause ownership aur overlapping changes handle. |

### Transform · 16

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| Destination | `MMF_DestinationTransform` | Visual ko target anchor tak le jao. |
| LookAt | `MMF_LookAt` | Showcase prop ko camera ki taraf face karao. |
| Position | `MMF_Position` | Local badge slide. |
| Position Shake | `MMF_PositionShake` | Wrong-rack icon nudge. |
| Position Spring | `MMF_PositionSpring` | Carry offset settle. |
| Rotate Position Around | `MMF_RotatePositionAround` | Showcase toy ki chhoti orbit. |
| Rotation | `MMF_Rotation` | Collectible ka reveal turn. |
| Rotation Shake | `MMF_RotationShake` | Sign ka brief wobble. |
| Rotation Spring | `MMF_RotationSpring` | Loose hanging sign settle. |
| Scale | `MMF_Scale` | Button child pop ya icon pulse. |
| Scale Shake | `MMF_ScaleShake` | Rare power-up emphasis. |
| Scale Spring | `MMF_ScaleSpring` | Compressed plush rebound. |
| Set Parent | `MMF_SetParent` | Showcase visual ko socket se attach; gameplay hand owner ko inform. |
| Squash and Stretch | `MMF_SquashAndStretch` | Soft landing par mesh child ke axes deform; UI border se door. |
| Squash and Stretch Spring | `MMF_SquashAndStretchSpring` | Damped plush rebound. |
| Wiggle | `MMF_Wiggle` | Limited idle invitation, stop on claim. |

### UI · 21

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| CanvasGroup | `MMF_CanvasGroup` | Panel fade. |
| CanvasGroup BlocksRaycasts | `MMF_CanvasGroupBlocksRaycasts` | Modal input barrier ki timed visual support; owner definitive state rakhe. |
| Floating Text | `MMF_FloatingText` | Pooled +N indicator. |
| Graphic | `MMF_Graphic` | UGUI graphic tint/appearance. |
| Graphic CrossFade | `MMF_GraphicCrossFade` | Graphic tint ya alpha blend. |
| Image | `MMF_Image` | UI image visual values. |
| Image Alpha | `MMF_ImageAlpha` | Separate locked/assigned label opacity. |
| Image Fill | `MMF_ImageFill` | Hold ring ya progress strip. |
| Image Material | `MMF_ImageMaterial` | Special badge material; batching inspect. |
| Image RaycastTarget | `MMF_ImageRaycastTarget` | Decorative image input state set. |
| Image Sprite | `MMF_ImageSprite` | Paw se assigned portrait switch. |
| Image Texture Offset | `MMF_ImageTextureOffset` | Custom material ka shine scroll. |
| Image Texture Scale | `MMF_ImageTextureScale` | Decorative texture zoom. |
| RectTransform Anchor | `MMF_RectTransformAnchor` | Layout-controlled area se bahar authored transition. |
| RectTransform Offset | `MMF_RectTransformOffset` | Inner card edge motion. |
| RectTransform Pivot | `MMF_RectTransformPivot` | Intentional hinge/origin shift. |
| RectTransformSizeDelta | `MMF_RectTransformSizeDelta` | Free-standing bar/card dimension; layout reflow check. |
| Text | `MMF_Text` | Legacy uGUI label change. |
| Text Color | `MMF_TextColor` | Wallet gain/reject tint. |
| Text Font Size | `MMF_TextFontSize` | Short isolated legacy badge; long translation par reserve space. |
| Video Player | `MMF_VideoPlayer` | Optional menu clip playback. |

### UI Toolkit · 17

| Inspector entry | Local class | Cat Panda mein use |
|---|---|---|
| UITK Background Color | `MMF_UIToolkitBackgroundColor` | Selected row background. |
| UITK Border Color | `MMF_UIToolkitBorderColor` | Focus ring tint. |
| UITK Border Radius | `MMF_UIToolkitBorderRadius` | Rounded reveal. |
| UITK Border Width | `MMF_UIToolkitBorderWidth` | Focus strength. |
| UITK Class | `MMF_UIToolkitClass` | USS state class switch. |
| UITK Font Size | `MMF_UIToolkitFontSize` | Isolated heading. |
| UITK Image Tint | `MMF_UIToolkitImageTint` | Icon state. |
| UITK Opacity | `MMF_UIToolkitOpacity` | Card fade. |
| UITK Rotate | `MMF_UIToolkitRotate` | Badge tilt. |
| UITK Scale | `MMF_UIToolkitScale` | Button emphasis. |
| UITK Size | `MMF_UIToolkitSize` | Measured panel resize. |
| UITK Stylesheet | `MMF_UIToolkitStylesheet` | Theme/skin change. |
| UITK Text | `MMF_UIToolkitText` | Localized label replace. |
| UITK Text Color | `MMF_UIToolkitTextColor` | Result feedback. |
| UITK Transform Origin | `MMF_UIToolkitTransformOrigin` | Hinge point. |
| UITK Translate | `MMF_UIToolkitTranslate` | Card slide. |
| UITK Visible | `MMF_UIToolkitVisible` | Show/hide presentation. |


## Cat Panda designer skin in the playable project

The source sheets are in Assets/CatPanda/DesignSource. The ready-to-use 1024 × 1024 atlas is Assets/CatPanda/Resources/CatPanda/DesignerSkin.png. Its 30 named sprites include the panel from the Carry Capacity sheet, colored button faces from the Settings icon sheet, and the hand, booster, catalogue and joystick artwork from Gameplay, Introduction and All item panel. The 2048 × 2048 front-facing toy portrait sheet is separate and shared by rack signs and the catalogue.

Use PandaSkin.Decorate on the graphical child, with an independent button root for raycasts. Panel borders are sliced and colored button caps follow the short dimension. Icons preserve aspect. Inset the label inside the face and keep it clear of both caps and the optional icon. PandaSkin.Open coordinates the backdrop fade, the 16-unit slide and a uniform 93% to 100% card entrance over 0.26 seconds. Dismissal cancels the active entrance and fades from the current pose over 0.12 seconds. Button presses animate the face and leave its touch region stationary. PandaSkin.Pop staggers the welcome toys, product art and catalogue portraits. LoadingDots runs on unscaled time while a slow load or purchase is waiting.

The HUD and service overlay both use a 1280 × 720 reference with Expand scaling. HUD elements anchor to the device safe area. The sorted counter and changing fill are separate. Round glyphs and toy portraits preserve aspect. The action caption, wallet count and product labels each have their own inset. The docked tutorial leaves the central target clear. Panel buttons reuse the Feel tap sound. A successful cash refill also plays a soft confirmation sound and the selection haptic when enabled. Button faces settle from 94% through 102.5% with uniform scale, and the wallet pulses once per observed gain. Saved reduced motion preferences still skip the flourishes. The reduced motion toggle and control size sliders are hidden in Settings.

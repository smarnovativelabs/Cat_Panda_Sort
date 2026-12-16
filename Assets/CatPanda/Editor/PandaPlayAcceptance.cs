using System;
using System.Collections.Generic;
using System.IO;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CatPanda.Editor
{
    // Run in a batch editor without -quit. The editor exits after the normal Play Mode lifecycle.
    [InitializeOnLoad]
    public static partial class PandaPlayAcceptance
    {
        const string Key = "CatPanda.QA.Play.";
        const string Intro = "CatPanda.Intro.Floor1", Language = "CatPanda.Language.v1";
        static readonly string[] IntKeys = { Intro, "CatPanda.Event.floor_start", "CatPanda.Event.first_pick", "CatPanda.Event.first_place",
            "CatPanda.TutorialStep","CatPanda.TutorialViewed","CatPanda.ReducedMotion","CatPanda.ReviewRequested","CatPanda.Event.floor_complete" };
        static readonly string[] StringKeys = { Language, "CatPanda.Quality", "CatPanda.PendingEarnedReward" };
        static bool sawOpening,simulatedInternet;
        static int openingPhase;
        static Vector3 stockedView;
        static PandaOpeningStock[] openingBays;
        static readonly HashSet<string> observed=new HashSet<string>();
        static readonly Dictionary<string,int> eventCounts=new Dictionary<string,int>();
        static int EventCount(string name)=>eventCounts.TryGetValue(name,out int count)?count:0;
        static void Observe(string name,string context,double value)
        {
            observed.Add(name);
            eventCounts[name]=EventCount(name)+1;
        }
        static int storeVisitsBefore,storeClosesBefore,rideStartsBefore,rideCancelsBefore,rideCompletionsBefore;
        static bool hasRenderHook;
        static readonly Queue<string> pendingCaptures=new Queue<string>();
        static int step, firstFrame, destinationRack;
        static double nextStep;
        static PandaOpening fastOpening, slowOpening;
        static bool fastHandedOff, slowHandedOff;
        static int setupFrames, lastSetupFrame=-1;
        static string captureDirectory => Environment.GetEnvironmentVariable("CATPANDA_QA_CAPTURE_DIR");

        static PandaPlayAcceptance()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += PlayChanged;
            Application.logMessageReceived += OnLog;
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use a batch editor to isolate this run.");
#if CATPANDA_LIVE_SERVICES
            PandaTelemetryChecks.Run();
#endif
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(PandaBoot.StartScene);
            if (!scene) throw new FileNotFoundException("Missing configured bootstrap.", PandaBoot.StartScene);
            if (!string.IsNullOrWhiteSpace(captureDirectory))
            {
                Directory.CreateDirectory(captureDirectory);
                foreach (var name in new[] { "intro", "gameplay", "settings", "pause", "store", "catalogue", "guide", "placed" })
                    if (File.Exists(CapturePath(name))) throw new IOException("Choose an empty capture directory to preserve earlier evidence.");
            }
            foreach (string k in IntKeys) SavePref(k, false);
            foreach (string k in StringKeys) SavePref(k, true);
            foreach(string key in IntKeys)PlayerPrefs.DeleteKey(key);
#if CATPANDA_LIVE_SERVICES
            SessionState.SetBool(SupplyCommerce.SuppressEditorServicesKey,true);
#endif
            PlayerPrefs.DeleteKey("CatPanda.PendingEarnedReward");
            PlayerPrefs.DeleteKey(Language);
            PlayerPrefs.Save();
            string journal = Path.Combine(Application.temporaryCachePath, "panda-play-" + Guid.NewGuid().ToString("N") + ".journal");
            SessionState.SetString(Key + "journal", journal);
            Environment.SetEnvironmentVariable("CATPANDA_QA_JOURNAL", journal);
            SessionState.SetString(Key + "startScene", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(Key + "active", true);
            SessionState.SetBool(Key + "finishing", false);
            SessionState.SetString(Key + "error", "");
            SessionState.SetFloat(Key + "deadline", (float)(EditorApplication.timeSinceStartup + (string.IsNullOrWhiteSpace(captureDirectory)?240:360)));
            EditorSceneManager.playModeStartScene = scene;
            EditorSceneManager.OpenScene(PandaBoot.StartScene);
            EditorApplication.EnterPlaymode();
        }

        static void SavePref(string key, bool text)
        {
            SessionState.SetBool(Key + key + ".exists", PlayerPrefs.HasKey(key));
            if (text) SessionState.SetString(Key + key, PlayerPrefs.GetString(key));
            else SessionState.SetInt(Key + key, PlayerPrefs.GetInt(key));
        }
        static void RestorePref(string key, bool text)
        {
            if (!SessionState.GetBool(Key + key + ".exists", false)) PlayerPrefs.DeleteKey(key);
            else if (text) PlayerPrefs.SetString(key, SessionState.GetString(Key + key, ""));
            else PlayerPrefs.SetInt(key, SessionState.GetInt(Key + key, 0));
        }
        static void OnLog(string message, string stack, LogType type)
        {
            // Unity Search 6000.3 can throw during the editor's own project-index refresh.
            // Its editor-only task is independent of scenes and the running player.
            if (stack != null && stack.Contains("UnityEditor.Search.SearchDatabase")) return;
            if (type == LogType.Exception && SessionState.GetBool(Key + "active", false) && !SessionState.GetBool(Key + "finishing", false) &&
                string.IsNullOrEmpty(SessionState.GetString(Key + "error", "")))
                SessionState.SetString(Key + "error", message + "\n" + stack);
        }
        static void Tick()
        {
            if (!SessionState.GetBool(Key + "active", false) || SessionState.GetBool(Key + "finishing", false)) return;
            try
            {
                string error = SessionState.GetString(Key + "error", "");
                if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
                Require(EditorApplication.timeSinceStartup < SessionState.GetFloat(Key + "deadline", 0),
                    "Timed out in Play Mode smoke stage " + step + ".");
                if (!EditorApplication.isPlaying || pendingCaptures.Count>0) return;
                RunFrame();
            }
            catch (Exception e) { Finish(e.ToString()); }
        }
        static void CheckOpening(PandaBoot boot)
        {
            if(!boot || openingPhase==5)return;
            var rig=boot.GetComponentInChildren<CinemachineCamera>();
            var camera=Camera.main;
            if(!rig || !camera)return;
            var position=camera.transform.position;
            if(openingPhase==0 && position.z>-7 && Vector3.Distance(position,stockedView)>1.5f)
            {
                Require(openingBays.Length==10 && Array.TrueForAll(openingBays,
                    bay=>bay.quantity.text==bay.centers.Length+" / "+bay.centers.Length),"Opening aisle was not fully stocked.");
                Capture("intro-glide");openingPhase++;
            }
            else if(openingPhase==1 && position.z < -7){Capture("intro-wide");openingPhase++;}
            else if(openingPhase==2 && position.z > -2){Capture("intro-close");openingPhase++;}
            else if(openingPhase==3 && Mathf.Abs(rig.Lens.Dutch)>.15f &&
                Array.Exists(openingBays,bay=>Quaternion.Angle(bay.fixture.localRotation,Quaternion.identity)>1))
            {
                Capture("intro-quake");openingPhase++;
            }
            else if(openingPhase==4 && Array.TrueForAll(openingBays,bay=>bay.quantity.text.StartsWith("0 / ")))
            {
                Capture("intro-spill");openingPhase++;
                Debug.Log("PANDA_OPENING_PASS | stocked tracking shot, wide, close-up, camera and shelf shake, spill");
            }
        }
        static void RunFrame()
        {
            if (step == 0)
            {
                PandaServices.EventObserved-=Observe;PandaServices.EventObserved+=Observe;
                var boot = PandaBoot.Active;
                if(!simulatedInternet && PandaServices.Instance)
                {
                    SimulateConnection(true,true);
                    simulatedInternet=true;
                }
                if (boot && !sawOpening && boot.GetComponentInChildren<CinemachineCamera>() &&
                    boot.GetComponentInChildren<CinemachineImpulseSource>() && boot.GetComponentInChildren<CinemachineBrain>())
                {
                    sawOpening = true;
                    openingBays=boot.GetComponentsInChildren<PandaOpeningStock>();
                    stockedView=boot.GetComponentInChildren<Camera>().transform.position;
                    nextStep = EditorApplication.timeSinceStartup + .35;
                }
                if (sawOpening && boot && EditorApplication.timeSinceStartup >= nextStep)
                {
                    Capture("intro");
                    step = 1;
                }
                return;
            }
            if (step == 1)
            {
                CheckOpening(PandaBoot.Active);
                var entry = Object.FindFirstObjectByType<PandaFloorEntry>();
                if (entry && !entry.Ready && entry.World)
                {
                    Require(!entry.Playable && !entry.Player.enabled && !entry.View.enabled,
                        "Player or gameplay camera became active during first-view setup.");
                    if (lastSetupFrame!=Time.frameCount){setupFrames++;lastSetupFrame=Time.frameCount;}
                }
                if (!entry || !entry.Playable || PandaBoot.Active) return;
                Require(openingPhase==5,"Opening skipped a camera or spill phase at "+openingPhase);
                var languageRoot=GameObject.Find("Modal backdrop");
                if(!PlayerPrefs.HasKey(Language))
                {
                    if(!languageRoot)return;
                    Require(GameObject.Find("Apply") && !GameObject.Find("Continue welcome"),"Language picker must come first.");
                    NextPanelStep(112);return;
                }
                if(GameObject.Find("Modal backdrop"))return;
                Require(SceneManager.GetActiveScene().path == PandaBoot.ShopScene && entry.Ready &&
                    entry.World.FirstViewReady && entry.View.enabled && Camera.main == entry.View && entry.Player.enabled,
                    "The bootstrap did not hand control to the shop camera, renderer and player.");
                Require(entry.Floor.ToyCount == 6860 && entry.Floor.PlacedCount == 0, "Unexpected starting inventory.");
                Require(Vector3.Distance(entry.Player.transform.position,PandaFloor.Spawn)<.1f,"Fresh start missed the baked spawn.");
                var ray=entry.View.ViewportPointToRay(new Vector3(.5f,.5f));
                entry.World.AimRack(ray,3.5f,out float reach);
                Require(entry.World.AimToy(ray,reach)==0,"First crosshair did not point at Mochi Panda.");
                foreach(var name in new[]{"Pause","Floor progress • All items","Store","Interact"})
                {
                    var button=ButtonIn("Sorting HUD",name);
                    float size=name=="Interact"?122:68;
                    Require(((RectTransform)button.transform.Find("Face")).rect.size==Vector2.one*size,
                        "Wrong HUD button size: "+name);
                }
                Debug.Log("PANDA_START_PASS | HUD sizes and direct first ray at "+entry.Player.transform.position);
                nextStep = EditorApplication.timeSinceStartup + .8;
                firstFrame = Time.frameCount;
                step = 2;
                return;
            }
            if (EditorApplication.timeSinceStartup < nextStep || Time.frameCount <= firstFrame) return;
            if(step==112){Capture("first-language");NextPanelStep(113,.05f);return;}
            if(step==113)
            {
                PressPage("en");PressPage("Apply");NextPanelStep(114);return;
            }
            if(step==114)
            {
                Require(GameObject.Find("Continue welcome") && GameObject.Find("Cat Panda Sort") &&
                    GameObject.Find("Greeting").GetComponent<Text>().text==PandaServices.Translate("Welcome to Cat Panda Sort!"),
                    "Welcome screen did not use the selected language.");
                Capture("welcome");NextPanelStep(126,.05f);return;
            }
            if(step==126){PressPage("Continue welcome");NextPanelStep(1,.05f);return;}
            if (step == 2)
            {
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                CheckEastAisle(entry);
                foreach(int id in new[]{4943,5709})
                {
                    var center=entry.Floor.DisplayCenter(id);
                    Require(center.z<36 && entry.Floor.ToyState(id)==PandaDisplayState.Loose &&
                        entry.World.AimToy(new Ray(center+Vector3.up,Vector3.down),1.5f)==id,"Corner toy is still hidden "+id);
                }
                Debug.Log("PANDA_CORNER_PASS | Cleo and Sunny are reachable outside the rear shelf gap");
                var firstAction=CheckPrimaryButton(false);
                Require(!firstAction.interactable && GameObject.Find("Tutorial spotlight"),"First move lesson left pickup enabled.");
                VerifyTouchBlocked(firstAction.GetComponent<RectTransform>());
                firstAction.onClick.Invoke();
                Require(Object.FindFirstObjectByType<PandaFloorEntry>().Floor.InventoryCount==0,"Blocked pickup changed inventory.");
                PressPage("Tutorial action");
                VerifyProgress(0);
                VerifyRackMarker(true);
                Capture("gameplay");
                firstFrame = Time.frameCount;
                nextStep = EditorApplication.timeSinceStartup + .2;
                step = 122;
            }
            else if(step==122){Capture("ad-countdown");NextPanelStep(129,.1f);}
            else if(step==129){PressHud("Satchel");NextPanelStep(123,.25f);}
            else if(step==123)
            {
                Require(GameObject.Find("Carried toys").transform.parent==ButtonIn("Sorting HUD","Satchel").transform,
                    "Inventory drawer is detached from the header.");
                Capture("inventory-empty");NextPanelStep(5,.1f);
            }
            else if (step == 5)
            {
                ButtonIn("Sorting HUD","Pause").onClick.Invoke();
                firstFrame = Time.frameCount;
                nextStep = EditorApplication.timeSinceStartup + .55;
                step = 3;
            }
            else if (step == 3)
            {
                Capture("pause");nextStep=EditorApplication.timeSinceStartup+.35;step=22;return;
            }
            else if(step==22)
            {
                ButtonIn("Cat Panda services UI","Settings").onClick.Invoke();
                firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+.45;step=23;return;
            }
            else if(step==23)
            {
                var close = ButtonIn("Cat Panda services UI", "Close");
                Require(GameObject.Find("Modal backdrop") && close.interactable, "Settings did not open a usable modal.");
                CheckPanelSettings();
                Capture("settings");
                // Leave the modal painted through a complete frame so the asynchronous screenshot includes it.
                firstFrame = Time.frameCount;
                nextStep = EditorApplication.timeSinceStartup + .5;
                step = 4;
            }
            else if (step == 4)
            {
                if (!string.IsNullOrWhiteSpace(captureDirectory))
                    foreach (var name in new[] { "intro", "gameplay", "settings" })
                        if (!File.Exists(CapturePath(name)) || new FileInfo(CapturePath(name)).Length < 1000) return;
                ButtonIn("Cat Panda services UI", "Close").onClick.Invoke();
                var cover=GameObject.Find("Modal backdrop");
                Require(cover && !cover.GetComponent<CanvasGroup>().interactable,"Animated close left controls enabled.");
                firstFrame=Time.frameCount;step=26;
            }
            else if(step==26)
            {
                if(GameObject.Find("Modal backdrop"))return;
                ButtonIn("Sorting HUD","Pause").onClick.Invoke();
                ButtonIn("Cat Panda services UI","Settings").onClick.Invoke();
                ButtonIn("Cat Panda services UI","Language").onClick.Invoke();
                ButtonIn("Cat Panda services UI","pl").onClick.Invoke();
                ButtonIn("Cat Panda services UI","Apply").onClick.Invoke();
                firstFrame=Time.frameCount;step=27;
            }
            else if(step==27)
            {
                if(GameObject.Find("Modal backdrop"))return;
                ButtonIn("Sorting HUD","Pause").onClick.Invoke();
                ButtonIn("Cat Panda services UI","Settings").onClick.Invoke();
                firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+.45;step=28;
            }
            else if(step==28)
            {
                Require(PandaServices.Language=="pl","Language picker did not apply Polish.");
                VerifyRackMarker(true);
                Require(ButtonIn("Cat Panda services UI","Privacy").GetComponentInChildren<Text>().text==PandaServices.Translate("PRIVACY POLICY"),"Privacy policy translation mismatch.");
                Capture("settings-pl");firstFrame=Time.frameCount;step=29;
            }
            else if(step==29)
            {
                ButtonIn("Cat Panda services UI","Language").onClick.Invoke();
                ButtonIn("Cat Panda services UI","en").onClick.Invoke();
                ButtonIn("Cat Panda services UI","Apply").onClick.Invoke();
                firstFrame=Time.frameCount;step=15;
            }
            else if(step==15)
            {
                if(GameObject.Find("Modal backdrop"))return;
                storeVisitsBefore=EventCount("store_open");
                storeClosesBefore=EventCount("store_close");
                ButtonIn("Sorting HUD","Store").onClick.Invoke();
                Require(ButtonIn("Cat Panda services UI","Close"),"HUD Store did not open.");
                firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+.55;step=24;return;
            }
            else if(step==24)
            {
                CheckStoreScroll();
                Capture("store");firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+.25;step=25;return;
            }
            else if(step==25)
            {
                PandaServices.Instance.ShowRewardConfirmation(SupplyKind.Cash,30);
                Require(GameObject.Find("Store message").GetComponent<Text>().text=="+30 Cash added!","Missing cash confirmation.");
                ButtonIn("Cat Panda services UI","Close").onClick.Invoke();
                NextPanelStep(139,.3f);
            }
            else if(step==139)
            {
                if(GameObject.Find("Modal backdrop"))return;
                PandaServices.Instance.ShowRewardConfirmation(SupplyKind.Cash,30);
                PressHud("Store");
                Require(GameObject.Find("Store message").GetComponent<Text>().text=="","Reopened store replayed an old ad reward.");
                PandaServices.Instance.ShowRewardConfirmation(SupplyKind.Cash,30);
                NextPanelStep(140,.4f);
            }
            else if(step==140)
            {
                Require(GameObject.Find("Store message").GetComponent<Text>().text=="+30 Cash added!","Reward hidden too soon.");
                NextPanelStep(141,2.6f);
            }
            else if(step==141)
            {
                Require(GameObject.Find("Store message").GetComponent<Text>().text=="","Reward stayed on the paused Store.");
                Debug.Log("PANDA_REWARD_UI_PASS | close, late callback, reopen, timed expiry");
                PressPage("Close");NextPanelStep(18,.25f);
            }
            else if(step==18)
            {
                if(GameObject.Find("Modal backdrop"))return;
                Require(EventCount("store_open")==storeVisitsBefore+2 && EventCount("store_close")==storeClosesBefore+2,
                    "Expected one open and close per Store visit.");
                var services=PandaServices.Instance;
                int snapshots=EventCount("progress_snapshot");
                var pause=typeof(PandaServices).GetMethod("OnApplicationPause",
                    System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                pause.Invoke(services,new object[]{true});
                pause.Invoke(services,new object[]{true});
                pause.Invoke(services,new object[]{false});
                Require(EventCount("progress_snapshot")==snapshots+1,"Background progress missing or duplicated.");
                Debug.Log("PANDA_STORE_TELEMETRY_PASS | two Store visits and one background snapshot");
                var stock=Object.FindFirstObjectByType<PandaFloorEntry>().Floor;
                int owned=stock.SupplyBalance("Search");
                Require(owned==5 && stock.SupplyBalance("Magnet")==2,"Starter uses missing.");
                ButtonIn("Sorting HUD","Refill Search").onClick.Invoke();
                ButtonIn("Cat Panda services UI","Bundle Search").onClick.Invoke();
                Require(stock.SupplyBalance("Search")==owned+5,"HUD refill did not buy the five-use bundle.");
                ButtonIn("Cat Panda services UI","Store").onClick.Invoke();
                Require(ButtonIn("Cat Panda services UI","Restore"),"Refill shortcut did not open the store.");
                ButtonIn("Cat Panda services UI","Close").onClick.Invoke();
                firstFrame=Time.frameCount;step=16;
            }
            else if(step==16)
            {
                if(GameObject.Find("Modal backdrop"))return;
                ButtonIn("Sorting HUD", "Floor progress • All items").onClick.Invoke();
                firstFrame = Time.frameCount;
                nextStep = EditorApplication.timeSinceStartup + .55;
                step = 6;
            }
            else if (step == 6)
            {
                Capture("catalogue");
                firstFrame = Time.frameCount;
                nextStep = EditorApplication.timeSinceStartup + .25;
                step = 7;
            }
            else if (step == 7)
            {
                if (!string.IsNullOrWhiteSpace(captureDirectory) && !File.Exists(CapturePath("catalogue"))) return;
                var entry = Object.FindFirstObjectByType<PandaFloorEntry>();
                var floor = entry.Floor;
                var portraits = new HashSet<Sprite>();
                for (int page = 0; page < 5; page++)
                {
                    int shown = 0;
                    foreach (var image in GameObject.Find("Modal backdrop").GetComponentsInChildren<Image>())
                    {
                        if (image.name != "Front portrait") continue;
                        Require(image.sprite && image.preserveAspect && portraits.Add(image.sprite), "Catalogue portrait duplicated, absent, or distorted.");
                        shown++;
                    }
                    Require(shown == 5, "Catalogue should show five front portraits per page.");
                    var next = ButtonIn("Cat Panda services UI", "Next");
                    Require(next.interactable == (page < 4), "Incorrect catalogue paging limit.");
                    if (next.interactable) next.onClick.Invoke();
                }
                ButtonIn("Cat Panda services UI", "Close").onClick.Invoke();
                firstFrame=Time.frameCount;step=52;
            }
            else if((step>=52 && step<=57) || step==110 || step==127 || step==136)CheckTutorialControls();
            else if(step==17)
            {
                if(GameObject.Find("Modal backdrop"))return;
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                var floor=entry.Floor;
                var services = PandaServices.Instance;
                int start = floor.SupplyBalance("Search");
                const string receipt = "qa-repeat-earned-reward";
                Require(services.JournalReward(SupplyKind.Search, 1, receipt) &&
                    services.JournalReward(SupplyKind.Search, 1, receipt) && floor.SupplyBalance("Search") == start + 1,
                    "Two calls for an earned reward did not result in exactly one credit.");
                Vector3 eye = entry.View.transform.position;
                Require(Physics.Raycast(entry.Player.transform.position+Vector3.up*.2f,Vector3.down,out var ground,.6f) &&
                    Mathf.Abs(eye.y-ground.point.y-PandaPlayer.EyeHeight)<.012f,"Standing camera height differs from the model's eye line.");
                int hit=floor.SelectedId;
                Require(hit>=0 && floor.InventoryCount==1,"Guided tap did not select a toy.");
                firstPickupId=hit;
                int nearest = 0;
                for (int r = 1; r < floor.RackCount; r++)
                {
                    if ((floor.RackBase(r)-eye).sqrMagnitude < (floor.RackBase(nearest)-eye).sqrMagnitude) nearest = r;
                }
                var sight = entry.World.GetRackBounds(nearest).center + Vector3.up * .25f - eye;
                Require(entry.World.AimToy(new Ray(eye, sight.normalized), sight.magnitude)<0,
                    "A floor toy blocks the view of the nearest rack from spawn.");
                NextPanelStep(58,.45f);
            }
            else if(step==58)
            {
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                var drop=ButtonIn("Sorting HUD","Drop");
                var point=ScreenAt((RectTransform)drop.transform,new Vector2(.5f,.5f));
                var button=TouchDown("Drop",point,38,out var tap);
                // Resolve the live HUD hit before moving its parent. Test the throw
                // from the same clear aisle used by the original drop regression.
                var feet=PandaFloor.Spawn;feet.y=entry.Player.transform.position.y;
                entry.Player.SetEditorView(feet,feet+Vector3.up*PandaPlayer.EyeHeight+
                    Quaternion.Euler(PandaFloor.SpawnLook.y,PandaFloor.SpawnLook.x,0)*Vector3.forward);
                UnityEngine.EventSystems.ExecuteEvents.Execute(button,tap,UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
                UnityEngine.EventSystems.ExecuteEvents.Execute(button,tap,UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                Require(entry.Floor.InventoryCount==0 && entry.Floor.PlacedCount==0 &&
                    entry.Floor.ToyState(firstPickupId)==PandaDisplayState.Loose &&
                    Vector3.Dot(entry.Floor.DisplayCenter(firstPickupId)-entry.Player.transform.position,entry.Player.transform.forward)>.25f &&
                    PlayerPrefs.GetInt("CatPanda.TutorialStep")==2,"Tutorial Drop did not release in front of the player.");
                NextPanelStep(59,2.3f);
            }
            else if(step==59)
            {
                if(!GameObject.Find("Tutorial hand"))return;
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                var floor=entry.Floor;int hit=firstPickupId;
                VerifyToyScale(entry,hit,1.5f);PressHud("Interact");
                Require(floor.SelectedId==hit && floor.InventoryCount==1 && floor.PlacedCount==0,"Cannot re-pick the returned panda.");
                Debug.Log("PANDA_FIRST_DROP_PASS | tutorial HUD drop landed ahead, sorted=0, same toy re-picked");
                destinationRack=entry.Player.GuidedRack;
                var marker=GameObject.Find("Rack route marker");
                Require(marker && destinationRack>=0 && floor.CanPlace(hit,destinationRack) &&
                    (marker.transform.Find("Direction arrow").GetComponent<Image>().enabled ||
                     marker.transform.Find("Rack pin").GetComponent<Image>().enabled),
                    "Guide did not show the route or arrival at an eligible rack after pickup.");
                firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+.2;step=11;
            }
            else if(step==11)
            {
                Capture("cue-direction");
                firstFrame=Time.frameCount;step=51;
            }
            else if(step==51)
            {
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                var floor=entry.Floor;
                var approach=floor.RackBase(destinationRack)+floor.RackRotation(destinationRack)*Vector3.forward*1.45f;
                approach.y=entry.Player.transform.position.y;
                Vector3 facing=- (floor.RackRotation(destinationRack)*Vector3.forward);
                entry.Player.SetEditorView(approach,approach+Vector3.up*PandaPlayer.EyeHeight+Quaternion.Euler(0,-80,0)*facing);
                NextPanelStep(109,.13f);
            }
            else if(step==109)
            {
                if(!GameObject.Find("Tutorial hand"))return;
                NextPanelStep(8,.15f);
            }
            else if (step==8)
            {
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                var aim=entry.View.ViewportPointToRay(new Vector3(.5f,.5f));
                Require(entry.World.AimRack(aim,3.5f)==destinationRack,"The deterministic approach missed the destination rack.");
                var marker=GameObject.Find("Rack route marker");
                var pin=marker?marker.transform.Find("Rack pin").GetComponent<Image>():null;
                Require(pin && pin.enabled && entry.Player.GuidedRack==destinationRack,
                    "Arrival did not pin the rack that the player can place into.");
                Capture("guide");
                firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+.25;step=12;
            }
            else if(step==12)
            {
                if(!string.IsNullOrWhiteSpace(captureDirectory)&&!File.Exists(CapturePath("guide")))return;
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                CheckPrimaryButton(true).onClick.Invoke();
                CheckPrimaryButton(false);
                Require(entry.Floor.PlacedCount==1 && entry.Floor.RackFilled(destinationRack)==1 && entry.Floor.InventoryCount==0,
                    "The real HUD Place action did not update ownership and rack count.");
                Require(entry.Player.GuidedRack<0 && !GameObject.Find("Rack route marker"),"Empty hands retained the old rack guide.");
                firstFrame=Time.frameCount;
                nextStep=EditorApplication.timeSinceStartup+.55;
                step=9;
            }
            else if (step==9)
            {
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                if(!entry.World.TryEditorDisplayMatrix(firstPickupId,out _))return;
                VerifyProgress(1f/entry.Floor.ToyCount);
                VerifyRackMarker(false,entry.Floor.RackSlots(destinationRack));
                VerifyToyScale(entry,firstPickupId,entry.Floor.RackScale(firstPickupId,destinationRack));
                NextPanelStep(124,.16f);
            }
            else if(step==124)
            {
                Capture("placed");
                // Check the first visible Search frame before the shorter Next delay expires.
                NextPanelStep(115,0);
            }
            else if(step==115)
            {
                if(!GameObject.Find("Guided tutorial"))return;
                CheckReadingDelay("Search");NextPanelStep(116,.1f);
            }
            else if(step==116 || step==118 || step==128 || step==119)
            {
                if(!GameObject.Find("Tutorial hand"))return;
                Capture(step==116?"tutorial-search":step==118?"tutorial-magnet":step==128?"tutorial-ride":"tutorial-capacity");
                NextPanelStep(step==116?117:step==118?137:step==128?138:10,.15f);
            }
            else if(step==117){TapToolPage("Search",4,true);CheckReadingDelay("Magnet");NextPanelStep(118,.2f);}
            else if(step==137)
            {
                TapToolPage("Magnet",5,false);CheckReadingDelay("Rack ride");
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                var icon=GameObject.Find("Destination toy").GetComponent<Image>();
                Require(icon.enabled && icon.sprite==entry.World.Portrait(entry.Floor.ToyType(firstPickupId)),"Ride portrait mismatch.");
                NextPanelStep(128,.2f);
            }
            else if(step==138)
            {
                TapToolPage("Rack ride",7,false);CheckReadingDelay("Capacity");
                Require(Object.FindFirstObjectByType<PandaFloorEntry>().Floor.SupplyBalance("Cash")==lessonCash,"Ride lesson spent cash.");
                NextPanelStep(119,.2f);
            }
            else if (step==10)
            {
                if (!string.IsNullOrWhiteSpace(captureDirectory) && !File.Exists(CapturePath("placed"))) return;
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                TapToolPage("Capacity",6,true);
                Debug.Log("PANDA_TOOLS_PASS | tutorial target and outside taps advanced without spending supplies");
                PressHud("Search");
                Require(entry.Floor.SupplyBalance("Cash")==173 && PlayerPrefs.GetInt("CatPanda.TutorialViewed")==1,
                    "Guided completion did not grant the one-time bonus.");
                foreach(var name in new[]{"tutorial_begin","tutorial_step","tutorial_complete","floor_start","first_pick","first_place","rack_assigned","booster_used"})
                    Require(observed.Contains(name),"Missing gameplay event: "+name);
                ButtonIn("Sorting HUD","Pause").onClick.Invoke();
                ButtonIn("Cat Panda services UI","Settings").onClick.Invoke();
                ButtonIn("Cat Panda services UI","Help").onClick.Invoke();
                ButtonIn("Cat Panda services UI","Replay tutorial").onClick.Invoke();
                firstFrame=Time.frameCount;step=19;
            }
            else if(step==19)
            {
                if(GameObject.Find("Modal backdrop")||!GameObject.Find("Guided tutorial"))return;
                ButtonIn("Cat Panda services UI","Tutorial action").onClick.Invoke();
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                Require(!GameObject.Find("Guided tutorial")&&entry.Floor.SupplyBalance("Cash")==173&&observed.Contains("tutorial_skip"),
                    "Skipping the replay left a tutorial running or changed the wallet.");
                Debug.Log("PANDA_SERVICES_PLAY_PASS | first-run language, settings, modal input lock, Store swipe and scrollbar, cash refill, tutorial actions, replay/skip and eight gameplay event triggers");
                Debug.Log("PANDA_PLAY_ACCEPTANCE_PASS | real bootstrap, Cinemachine camera/impulse setup, playable first view, 6860 stock, HUD settings open/close, 25 unique catalogue portraits, idempotent earned reward, actual HUD Pick, rack guide arrow, arrival pin, Place, guide clear, bound rack | near=" +
                    entry.World.NearInstances + " cells=" + entry.World.VisibleCells);
                fastOpening=CreateLoadingProbe();
                slowOpening=CreateLoadingProbe();
                Require(!HintVisible(fastOpening) && !HintVisible(slowOpening),"Fast load flashed a hint upon reaching black.");
                fastOpening.Reveal(entry.View,()=>fastHandedOff=true);
                Require(!fastHandedOff,"Control returned at the start of the fast reveal.");
                nextStep=EditorApplication.timeSinceStartup+.65;
                firstFrame=Time.frameCount;step=13;
            }
            else if(step==13)
            {
                Require(!HintVisible(fastOpening) && HintVisible(slowOpening),"Black-screen loading hint did not distinguish a quick reveal from a longer wait.");
                slowOpening.Reveal(Object.FindFirstObjectByType<PandaFloorEntry>().View,()=>slowHandedOff=true);
                Require(HintVisible(slowOpening) && slowOpening.GetComponentInChildren<RawImage>() && !slowHandedOff,"Loading art must fade with the curtain before controls start.");
                firstFrame=Time.frameCount;step=14;
            }
            else if(step==14)
            {
                if(!fastHandedOff || !slowHandedOff)return;
                Require(!HintVisible(fastOpening) && !HintVisible(slowOpening),"Loading art remained active after the reveal.");
                Object.Destroy(fastOpening.gameObject);
                Object.Destroy(slowOpening.gameObject);
                Debug.Log("PANDA_LOADING_HANDOFF_PASS | fast reveal hid loading, slow wait showed it; controls followed fade | setup frames observed="+setupFrames);
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                entry.Player.SetMenu(true);
                brushToy=1;
                var point=entry.Floor.DisplayCenter(brushToy);
                Require(entry.World.TryEditorDisplayMatrix(brushToy,out dryPose,false),"Missing loose toy for wave check.");
                Require(entry.World.WalkThrough(point,point,.2f)==0,"Standing still started a brush.");
                Require(entry.World.WalkThrough(point+Vector3.right*3,point,.2f)==0,"Teleport started a brush.");
                float firstCue=entry.World.WalkThrough(point+Vector3.right*.48f,point,.16f);
                Require(firstCue<=.251f,"First brush gain exceeded its limit.");
                Require(entry.World.TryEditorDisplayMatrix(brushToy,out var pressed,false)&&pressed!=dryPose,"Contact failed to press the loose toy.");
                brushHits=firstCue>0?1:0;brushSamples=1;firstFrame=Time.frameCount;step=30;
            }
            else if(step==30)
            {
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                var point=entry.Floor.DisplayCenter(brushToy);
                var cue=entry.World.WalkThrough(point+Vector3.right*.48f,point,.16f);
                if(cue>0){Require(cue<=.251f,"Brush gain exceeded its limit.");brushHits++;}
                if(++brushSamples<5){nextStep=EditorApplication.timeSinceStartup+.10;return;}
                Require(brushHits==1,"A short sequence of contacts should play one quiet brush.");
                firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+.60;step=31;
            }
            else if(step==31)
            {
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                Require(entry.World.TryEditorDisplayMatrix(brushToy,out var settled,false)&&settled==dryPose,"Contact moved the saved rest pose.");
                Require(Resources.Load<AudioClip>("CatPanda/ActionAudio/PlushBrush"),"Missing brush recording.");
                Debug.Log("PANDA_CONTACT_PASS | loose mesh pressed, returned to rest; idle and teleport silent; nearby contacts coalesced to one soft cue");
                if(string.IsNullOrWhiteSpace(captureDirectory)){CheckReturnVisit();return;}
                var hud=GameObject.Find("Sorting HUD");if(hud)hud.SetActive(false);
                SpillView(entry,new Vector3(-5.2f,2.05f,31.1f),new Vector3(-6.62f,.06f,33.83f));
                firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+.6;step=32;
            }
            else if(step==32)
            {
                Capture("spill-close");firstFrame=Time.frameCount;step=33;
            }
            else if(step==33)
            {
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                SpillView(entry,new Vector3(-3.25f,2.85f,29.40f),new Vector3(-6.8f,.10f,33.45f));
                firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+.6;step=34;
            }
            else if(step==34)
            {
                Capture("spill-overview");firstFrame=Time.frameCount;step=35;
            }
            else if(step==35)CheckReturnVisit();
            else if(step==36)
            {
                var boot=PandaBoot.Active;
                if(boot)Require(!boot.GetComponentInChildren<CinemachineCamera>(true),"Returning player saw the rack-fall shot twice.");
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                if(boot||!entry||!entry.Playable)return;
                Require(entry.Floor.Restored&&entry.Floor.PlacedCount==1,"Return visit did not restore the sorted toy.");
                Debug.Log("PANDA_RETURN_VISIT_PASS | second Bootstrap launch bypassed the Cinemachine fall and restored the playable floor");
                int variant=entry.Floor.RackType(destinationRack);
                int next=entry.Floor.NearestLoose(variant,entry.Player.transform.position);
                Require(entry.Floor.Pick(next),"Missing second toy for the rack-limit HUD test.");
                PressHud("Satchel");PressHud("Select held toy");
                Require(entry.Floor.SelectedId==next && !GameObject.Find("Carried toys"),"Inventory selection did not return to the held toy.");
                float nearest=float.MaxValue;
                for(int r=0;r<entry.Floor.RackCount;r++)
                {
                    if(entry.Floor.Placement(next,r)!=PandaPlacement.FinishRack)continue;
                    float distance=(entry.Floor.RackBase(r)-entry.Floor.RackBase(destinationRack)).sqrMagnitude;
                    if(distance<nearest){nearest=distance;blockedBoard=r;}
                }
                Require(blockedBoard>=0,"No adjacent empty shelf for the rack-limit HUD test.");
                var approach=entry.Floor.RackBase(blockedBoard)+entry.Floor.RackRotation(blockedBoard)*Vector3.forward*1.8f;
                approach.y=entry.Player.transform.position.y;
                entry.Player.SetEditorView(approach,entry.World.RackPosition(blockedBoard));
                firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+.40;step=43;
            }
            else if(step==43)
            {
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                var hint=GameObject.Find("Target name").GetComponent<Text>();
                var limit=PandaServices.Translate("Fill its rack first");
                Require(hint.text==limit,"Wrong limit hint at aim: "+hint.text);
                Require(entry.World.EditorGhostRack<0,"A quota-blocked empty rack showed a slot preview.");
                int held=entry.Floor.SelectedId;
                ButtonIn("Sorting HUD","Interact").onClick.Invoke();
                Require(GameObject.Find("Status").GetComponent<Text>().text==limit && held>=0 && entry.Floor.SelectedId==held &&
                    entry.Floor.RackType(blockedBoard)<0 && entry.Player.GuidedRack==destinationRack,"Limit tap changed ownership or missed the matching rack guide.");
                Debug.Log("PANDA_RACK_LIMIT_HUD_PASS | short hint on aim and tap, held item preserved, matching rack pinned or indicated");
                if(string.IsNullOrWhiteSpace(captureDirectory)){BeginCueChecks(entry);return;}
                entry.Player.enabled=false;
                var hud=GameObject.Find("Sorting HUD");if(hud)hud.SetActive(false);
                BoardView(entry,destinationRack);
                firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+.4;step=37;
            }
            else if(step==37){Capture("rack-wall");firstFrame=Time.frameCount;step=42;}
            else if(step==42 && File.Exists(CapturePath("rack-wall")))
            {
                var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
                var floor=entry.Floor;
                int type=floor.RackType(destinationRack);
                for(int id=0;id<floor.ToyCount;id++)
                {
                    if(floor.RackFilled(destinationRack)==floor.RackSlots(destinationRack))break;
                    if(floor.ToyType(id)!=type||floor.ToyState(id)==PandaDisplayState.Placed)continue;
                    if(floor.ToyState(id)==PandaDisplayState.Loose)Require(floor.Pick(id),"Full board fixture pickup failed.");
                    Require(floor.Place(id,destinationRack,out _),"Full board fixture placement failed.");
                }
                Require(floor.RackFilled(destinationRack)==floor.RackSlots(destinationRack) &&
                    entry.World.RackPosition(destinationRack).y-.35f>floor.RackStockTop(destinationRack),"Filled stock hid its board.");
                BoardView(entry,destinationRack);
                firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+.3;step=44;
            }
            else if(step==44){Capture("rack-full");firstFrame=Time.frameCount;step=45;}
            else if(step==45 && File.Exists(CapturePath("rack-full")))
            {
                Debug.Log("PANDA_RACK_BOARD_PASS | full vertical shelf clearance, Polish empty hint and sign targeting");
                BeginCueChecks(Object.FindFirstObjectByType<PandaFloorEntry>());
            }
            else if(step>=46 && step<=49)CheckPlacementCue();
            else if(step>=180 && step<=189)CheckRackGuide();
            else if(step==125)
            {
                CheckRackBoosterHud(Object.FindFirstObjectByType<PandaFloorEntry>());
                NextPanelStep(120,.38f);
            }
            else if(step==120)
            {
                Require(Object.FindFirstObjectByType<PandaMagnetTrail>(),"Magnet did not send a visible trail to the hand.");
                Capture("magnet-pull");NextPanelStep(121,.25f);
            }
            else if(step==121)StartPanelChecks(Object.FindFirstObjectByType<PandaFloorEntry>());
            else if(step>=60)CheckPanelFrame();
        }
        static int cueRack,cueToy;
        static Matrix4x4 previewBeforeTap;
        static void BeginCueChecks(PandaFloorEntry entry)
        {
            Require(entry.World.EditorGhostRack<0,"Ineligible rack showed a ghost.");
            entry.Player.enabled=true;entry.Player.SetMenu(false);
            var floor=entry.Floor;
            while(floor.SelectedId>=0)
            {
                int id=floor.SelectedId;
                Require(floor.Place(id,floor.ChooseRack(id,Vector3.zero),out _),"Could not clear the test hand.");
            }
            StageCue(entry,1);
            var center=entry.World.GetRackBounds(cueRack).center;
            var feet=PandaFloor.Spawn;
            // Use a real aisle, far outside placement range, even when the first
            // matching rack is next to spawn.
            for(int i=0;i<floor.RackCount && (feet-center).sqrMagnitude<64;i++)
                feet=floor.RackBase(i)+floor.RackRotation(i)*Vector3.forward*1.22f;
            feet.y=.04f;
            entry.Player.SetEditorView(feet,center);
            NextPanelStep(180,.45f);
        }
        static GameObject guideBlocker;
        static void CheckRackGuide()
        {
            var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
            var center=entry.World.GetRackBounds(cueRack).center;
            var front=entry.Floor.RackRotation(cueRack)*Vector3.forward;
            var feet=entry.Floor.RackBase(cueRack)+front*1.45f;
            feet.y=.04f;
            if(step==181)
            {
                entry.Player.SetEditorView(feet+front,center);
                guideBlocker=GameObject.CreatePrimitive(PrimitiveType.Cube);
                guideBlocker.name="Guide test wall";
                guideBlocker.transform.SetPositionAndRotation(center+front*.93f,entry.Floor.RackRotation(cueRack));
                guideBlocker.transform.localScale=new Vector3(1.6f,2.8f,.08f);
                var paint=new MaterialPropertyBlock();
                paint.SetColor("_Color",new Color(.19f,.29f,.31f));
                guideBlocker.GetComponent<Renderer>().SetPropertyBlock(paint);
                Physics.SyncTransforms();
                NextPanelStep(182);return;
            }
            if(step==183)
            {
                Object.Destroy(guideBlocker);
                entry.Player.SetEditorView(feet,center-Vector3.up*.32f);
                NextPanelStep(184);return;
            }
            if(step==185)
            {
                float halfFov=Camera.VerticalToHorizontalFieldOfView(entry.View.fieldOfView,entry.View.aspect)*.5f;
                var direction=Quaternion.Euler(0,-halfFov-10f,0)*-front;
                entry.Player.SetEditorView(feet,feet+Vector3.up*PandaPlayer.EyeHeight+direction);
                NextPanelStep(186);return;
            }
            if(step==187)
            {
                // Test the bearing outside the tutorial, whose automatic turn can
                // bring the shelf back into view before the next editor tick.
                var direction=Quaternion.Euler(0,-115,0)*-front;
                entry.Player.SetEditorView(feet,feet+Vector3.up*PandaPlayer.EyeHeight+direction);
                NextPanelStep(188);return;
            }
            if(step==188)
            {
                var arrow=GameObject.Find("Direction arrow").GetComponent<Image>();
                Require(entry.Player.GuidedRack==cueRack && entry.View.WorldToViewportPoint(center).z<0 &&
                    arrow.enabled && !GameObject.Find("Rack pin").GetComponent<Image>().enabled &&
                    arrow.rectTransform.right.x>.7f,"Guide did not point right toward the off-screen eligible rack.");
                Capture("guide-right");NextPanelStep(189,.05f);return;
            }
            if(step==189)
            {
                AimAtCue(entry);step=46;
                Debug.Log("PANDA_RACK_GUIDE_PASS | distant, obstructed, cropped board, screen edge, off-screen bearing, placement gated");
                return;
            }
            var marker=GameObject.Find("Rack route marker");
            Require(entry.Player.GuidedRack==cueRack && marker &&
                marker.transform.Find("Rack pin").GetComponent<Image>().enabled &&
                !marker.transform.Find("Direction arrow").GetComponent<Image>().enabled,
                "On-screen rack needs an exclusive pin at step "+step);
            if(step==180)Require(Vector3.Distance(entry.View.transform.position,center)>3.5f,"Expected a distant guide.");
            if(step==182)Require(entry.World.EditorGhostRack<0,"Obstructed rack offered placement through a wall.");
            if(step==184)Require(entry.View.WorldToViewportPoint(entry.World.RackPosition(cueRack)).y>1,
                "Low shelf test did not crop the board.");
            if(step==186)Require(entry.View.WorldToViewportPoint(center).x>1,
                "Edge test did not put the rack center off screen.");
            Capture(step==180?"guide-distant":step==182?"guide-blocked":step==184?"guide-low":"guide-edge");
            NextPanelStep(step+1,.05f);
        }
        static void StageCue(PandaFloorEntry entry,int type)
        {
            var floor=entry.Floor;
            cueToy=floor.NearestLoose(type,entry.Player.transform.position);
            Require(floor.Pick(cueToy),"No loose toy for slot preview.");
            cueRack=-1;
            float nearest=float.PositiveInfinity;
            for(int r=0;r<floor.RackCount;r++)
            {
                if(r==blockedBoard||!floor.CanPlace(cueToy,r))continue;
                float distance=(floor.RackBase(r)-entry.Player.transform.position).sqrMagnitude;
                if(distance<nearest){cueRack=r;nearest=distance;}
            }
            Require(cueRack>=0,"No eligible rack for preview.");
            if(floor.RackFilled(cueRack)==0)
            {
                Require(floor.Place(cueToy,cueRack,out _),"Could not seed the board.");
                cueToy=floor.NearestLoose(type,floor.RackBase(cueRack));
                Require(floor.Pick(cueToy),"No second toy for slot preview.");
            }
            AimAtCue(entry);
        }
        static void AimAtCue(PandaFloorEntry entry)
        {
            // Use the capture target's projection while the ordinary HUD positions the pin.
            if(!string.IsNullOrWhiteSpace(captureDirectory))entry.View.aspect=1280f/720f;
            var floor=entry.Floor;
            Require(floor.TryPlacementPose(cueToy,cueRack,out var preview),"No preview pose.");
            var front=floor.RackRotation(cueRack)*Vector3.forward;
            var basePoint=floor.RackBase(cueRack);
            var feet=basePoint+front*1.22f;
            feet.y=.04f;
            // Cover both cases: a centered high slot, and a slot below the aimed board.
            entry.Player.SetEditorView(feet,floor.ToyType(cueToy)==1?preview.position:entry.World.RackPosition(cueRack));
            firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+.55;
        }
        static void CheckPlacementCue()
        {
            var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
            if(step==47||step==49)
            {
                ButtonIn("Sorting HUD","Interact").onClick.Invoke();
                var expectedTiming=new Vector2(step==47?0:.20f,.30f);
                Require(entry.Player.EditorPlacementTiming==expectedTiming,
                    "Single Place delay/travel "+entry.Player.EditorPlacementTiming+" expected "+expectedTiming);
                Debug.Log("PANDA_SINGLE_PLACE_PASS | delay and travel "+entry.Player.EditorPlacementTiming);
                Require(entry.Floor.ItemRack(cueToy)==cueRack && entry.World.EditorGhostRack==cueRack &&
                    entry.World.EditorGhostMatrix==previewBeforeTap,"The landing cue moved when the toy left the hand.");
                var model=PandaArt.Load().toys[entry.Floor.ToyType(cueToy)];
                var scale=entry.Floor.RackScale(cueToy,cueRack);
                var placed=Matrix4x4.TRS(entry.Floor.DisplayCenter(cueToy),entry.Floor.DisplayRotation(cueToy),Vector3.one*scale)*model.MeshMatrix;
                Require(placed==previewBeforeTap,"Committed pose differs from the preview mesh.");
                if(step==49)
                {
                    Debug.Log("PANDA_SLOT_CUES_PASS | two front-facing shelf templates, pin, exact committed mesh, invalid and empty hand");
                    // Keep the preceding placement flight out of the magnet capture.
                    NextPanelStep(125,1.55f);return;
                }
                StageCue(entry,0);step=48;return;
            }
            Require(entry.World.EditorGhostRack==cueRack,"Aimed shelf did not show its next slot on step "+step);
            Require(entry.Player.GuidedRack>=0,"Held toy did not automatically show its rack guide.");
            var marker=GameObject.Find("Rack route marker");
            Require(marker && marker.transform.Find("Rack pin").GetComponent<Image>().enabled &&
                entry.Player.GuidedRack==cueRack,"Aimed board did not get the arrival pin on step "+step);
            previewBeforeTap=entry.World.EditorGhostMatrix;
            Capture(step==46?"cue-shelf-dino":"cue-shelf-berry");
            step++;firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+.18;
        }
        static int blockedBoard=-1;
        static void CheckRackBoosterHud(PandaFloorEntry entry)
        {
            var floor=entry.Floor;
            entry.Player.enabled=true;
            entry.Player.SetMenu(false);
            void EmptyHand()
            {
                while(floor.SelectedId>=0)
                {
                    int id=floor.SelectedId;
                    Require(floor.Place(id,floor.ChooseRack(id,Vector3.zero),out _),"Could not empty the test hand.");
                }
            }
            EmptyHand();
            // Spend the starter supplies on a plentiful variant, leaving cash available.
            const int sampleType=3;
            var hits=new List<PandaMagnetPickup>();
            Require(floor.Pick(floor.NearestLoose(sampleType,Vector3.zero)),"Missing booster test toy.");
            for(int n=floor.SupplyBalance("Search");n>0;n--)Require(floor.UseSearch(sampleType),"Could not spend Search.");
            for(int n=floor.SupplyBalance("Magnet");n>0;n--)
            {
                Require(floor.UseMagnet(sampleType,hits),"Could not spend Magnet.");
                int id=floor.SelectedId;
                Require(floor.Place(id,floor.ChooseRack(id,Vector3.zero),out _),"Could not free a hand slot.");
            }
            void CheckEmpty(string kind,string message)
            {
                int before=floor.SupplyBalance("Cash"),held=floor.InventoryCount;
                Require(floor.SupplyBalance(kind)==0 && before>=30,"Expected an empty booster with cash available.");
                PressHud(kind);
                var face=ButtonIn("Sorting HUD","Refill "+kind).transform.Find("Face");
                Require(GameObject.Find("Sorting HUD/Safe area/Status").GetComponent<Text>().text==PandaServices.Translate(message) &&
                    (PlayerPrefs.GetInt("CatPanda.ReducedMotion")==1 || DG.Tweening.DOTween.IsTweening(face)) &&
                    !GameObject.Find("Modal backdrop") && floor.SupplyBalance("Cash")==before && floor.InventoryCount==held,
                    "Empty "+kind+" should only show a message and pulse its refill button.");
            }
            CheckEmpty("Search","No Searches left!");
            CheckEmpty("Magnet","No Magnets left!");
            EmptyHand();
            int rack=0;
            while(rack<floor.RackCount && (floor.RackFilled(rack)==0 ||
                floor.NearestLoose(floor.RackType(rack),Vector3.zero)<0))rack++;
            Require(rack<floor.RackCount,"Missing stocked rack with loose matches.");
            int type=floor.RackType(rack),stock=floor.RackFilled(rack);
            int cash=floor.SupplyBalance("Cash");
            bool Balances(int searches,int magnets)=>floor.SupplyBalance("Cash")==cash &&
                floor.SupplyBalance("Search")==searches && floor.SupplyBalance("Magnet")==magnets;
            var search=ButtonIn("Sorting HUD","Search");
            var magnet=ButtonIn("Sorting HUD","Magnet");
            int sample=0;
            while(sample<floor.ToyCount && floor.ItemRack(sample)!=rack)sample++;
            Require(sample<floor.ToyCount,"Stocked rack has no placed toy.");
            var center=floor.DisplayCenter(sample);
            var eye=center+floor.RackRotation(rack)*Vector3.forward*1.45f;
            SpillView(entry,eye,center);
            Physics.SyncTransforms();
            int aimed=entry.Player.EditorStockUnderAim();
            Require(aimed>=0 && floor.ItemRack(aimed)==rack,"Empty booster test missed the stocked toy.");
            CheckEmpty("Search","No Searches left!");
            CheckEmpty("Magnet","No Magnets left!");
            Require(floor.GrantSupply("Search",2,"hud-search") && floor.GrantSupply("Magnet",1,"hud-magnet"),
                "Could not refill HUD boosters.");
            var sign=entry.World.RackPosition(blockedBoard);
            SpillView(entry,sign+floor.RackRotation(blockedBoard)*Vector3.forward*1.8f,sign);
            Physics.SyncTransforms();
            search.onClick.Invoke();magnet.onClick.Invoke();
            Require(Balances(2,1) && floor.InventoryCount==0,"Empty shelf accepted a HUD booster.");
            SpillView(entry,eye,center);
            var blocker=new GameObject("Test rack sight obstruction").AddComponent<BoxCollider>();
            blocker.transform.position=entry.View.transform.position+entry.View.transform.forward*.4f;
            blocker.size=Vector3.one*.20f;
            Physics.SyncTransforms();
            search.onClick.Invoke();magnet.onClick.Invoke();
            Require(Balances(2,1) && floor.InventoryCount==0,"Booster used stock through a wall.");
            blocker.enabled=false;Object.Destroy(blocker.gameObject);
            Physics.SyncTransforms();
            int target=entry.Player.EditorStockUnderAim();
            Require(target>=0 && floor.ItemRack(target)==rack && floor.ToyType(target)==type,
                "Crosshair missed the actual shelf toy.");
            search.onClick.Invoke();search.onClick.Invoke();
            Require(Balances(1,1) && floor.InventoryCount==0,"Rack search missed or charged twice.");
            magnet.onClick.Invoke();
            Require(Balances(1,0) && floor.InventoryCount>0 &&
                floor.ToyType(floor.SelectedId)==type && floor.RackFilled(rack)==stock,"Rack HUD magnet changed stock or charged incorrectly.");
            CheckEmpty("Magnet","No Magnets left!");
            Debug.Log("PANDA_RACK_BOOSTER_HUD_PASS | zero credits show hints and pulse refill, stocked rack uses credits only, repeat Search free");
        }
        static void BoardView(PandaFloorEntry entry,int rack)
        {
            var floor=entry.Floor;
            var rotation=floor.RackRotation(rack);
            var forward=rotation*Vector3.forward;
            var offset=entry.World.RackPosition(rack)-floor.RackBase(rack);
            float depth=Vector3.Dot(offset,forward);
            Require(depth>.20f && depth<.25f,"Board left its mounting position.");
            var p=entry.World.RackPosition(rack);
            Require(entry.World.AimRack(new Ray(p+forward*1.5f,-forward),3f)==rack,"Aiming at the board missed its shelf.");
            var across=rotation*Vector3.right;
            var mid=p;
            var eye=mid+forward*2.8f+across*.45f;eye.y=1.65f;
            SpillView(entry,eye,mid-Vector3.up*.21f);
        }
        static void CheckReturnVisit()
        {
            Require(PlayerPrefs.GetInt(Intro)==1,"First visit did not persist the intro flag.");
            step=36;firstFrame=Time.frameCount;
            SceneManager.LoadScene(PandaBoot.StartScene);
        }
        static int firstPickupId;
        static int brushToy,brushHits,brushSamples;
        static Matrix4x4 dryPose;
        static void SpillView(PandaFloorEntry entry,Vector3 eye,Vector3 aim)
        {
            entry.View.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
        }
        static PandaOpening CreateLoadingProbe()
        {
            var root=new GameObject("Loading transition check",typeof(Camera),typeof(PandaOpening));
            var camera=root.GetComponent<Camera>();camera.enabled=false;
            var opening=root.GetComponent<PandaOpening>();
            opening.Begin(camera,false);
            Require(opening.Opaque,"Return-visit transition did not start fully covered.");
            return opening;
        }
        static bool HintVisible(PandaOpening opening)
        {
            var hint=opening.transform.Find("Intro transition/Fade/Loading");
            Require(hint,"Opening has no loading label.");
            return hint.gameObject.activeInHierarchy;
        }
        static Button ButtonIn(string rootName, string name)
        {
            var root = GameObject.Find(rootName);
            if (root) foreach (var button in root.GetComponentsInChildren<Button>())
                if (button.name == name && button.isActiveAndEnabled) return button;
            throw new InvalidOperationException("Missing active " + rootName + "/" + name + " button.");
        }
        static void VerifyProgress(float expected)
        {
            var fill=GameObject.Find("Progress fill");
            Require(fill && Mathf.Abs(fill.GetComponent<RectTransform>().anchorMax.x-expected)<.00001f,
                "The visible progress bar fill does not match the actual sorted count.");
        }
        static void VerifyToyScale(PandaFloorEntry entry,int id,float scale)
        {
            var art=PandaArt.Load();
            var authored=art.toys[entry.Floor.ToyType(id)].MeshMatrix;
            Require(entry.World.TryEditorDisplayMatrix(id,out var actual,false),"Toy is missing from the renderer.");
            foreach(var axis in new[]{Vector3.right,Vector3.up,Vector3.forward})
            {
                float ratio=actual.MultiplyVector(axis).magnitude/authored.MultiplyVector(axis).magnitude;
                Require(Mathf.Abs(ratio-scale)<.001f,"Incorrect rendered toy scale: "+id+" at "+ratio);
            }
        }
        static void VerifyRackMarker(bool empty,int capacity=0)
        {
            foreach (var sign in Object.FindObjectsByType<PandaRackSign>(FindObjectsSortMode.None))
            {
                if(empty ? !string.IsNullOrEmpty(sign.Amount) : sign.Amount!="1/"+capacity)continue;
                Require(empty?sign.Title==PandaServices.Translate("Place a toy"):!string.IsNullOrEmpty(sign.Title),"Incorrect rack board title.");
                var boards=sign.GetComponentInParent<PandaRackBoards>();
                Require(boards&&boards.GetComponentsInChildren<Renderer>().Length==1&&
                    boards.GetComponent<MeshFilter>().sharedMesh.subMeshCount==1,"Rack board print needs a single mesh and renderer.");
                return;
            }
            throw new InvalidOperationException("No visible marker with the expected item count.");
        }
        static string CapturePath(string name) => Path.Combine(captureDirectory, name + ".png");
        static void Capture(string name)
        {
            if (string.IsNullOrWhiteSpace(captureDirectory)) return;
            pendingCaptures.Enqueue(name);
            if(name=="gameplay"||name=="settings"||name=="settings-pl")
            {
                pendingCaptures.Enqueue(name+"-tablet");
                pendingCaptures.Enqueue(name+"-wide");
            }
            if (hasRenderHook) return;
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var sections = loop.subSystemList;
            int beforeRender = Array.FindIndex(sections, s => s.type == typeof(PreLateUpdate));
            Require(beforeRender >= 0, "Missing LateUpdate player-loop phase.");
            var systems = sections[beforeRender].subSystemList;
            Array.Resize(ref systems, systems.Length + 1);
            systems[systems.Length - 1] = new PlayerLoopSystem { type = typeof(PandaPlayAcceptance), updateDelegate = CaptureAfterLateUpdate };
            sections[beforeRender].subSystemList = systems;
            PlayerLoop.SetPlayerLoop(loop);
            hasRenderHook = true;
        }
        static void CaptureAfterLateUpdate()
        {
            if(recordingRide)pendingCaptures.Enqueue("ride-"+(rideVideoFrame++).ToString("D4"));
            if(pendingCaptures.Count==0)return;
            string name=pendingCaptures.Dequeue();
            if(name=="ad-countdown")PandaServices.Instance.SendMessage("UpdateCountdown",3f);
            try
            {
                if(name=="ad-countdown")Require(GameObject.Find("Ad warning").transform.parent.GetComponent<Image>().sprite,
                    "Ad countdown has no backing sprite.");
                if(name.EndsWith("-tablet"))RenderCapture(name,1024,768);
                else if(name.EndsWith("-wide"))RenderCapture(name,1600,720);
                else RenderCapture(name);
                if(name=="ad-countdown")PandaServices.Instance.SendMessage("UpdateCountdown",0f);
            }
            catch (Exception e) { SessionState.SetString(Key + "error", e.ToString()); }
        }
        static void RenderCapture(string name,int width=1280,int height=720)
        {
            // Batch Play Mode has no guaranteed Game view backbuffer. Render before the original
            // frame clears dynamically submitted instanced meshes and impostors from LateUpdate.
            var camera = Camera.main;
            Require(camera, "No active camera for " + name);
            var overlays = Array.FindAll(Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None),
                c => c.isActiveAndEnabled && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay);
            var previousCanvasCameras = Array.ConvertAll(overlays, c => c.worldCamera);
            var previousPlanes = Array.ConvertAll(overlays, c => c.planeDistance);
            var previousTarget = camera.targetTexture;
            var previousMask = camera.cullingMask;
            var previousActive = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                foreach (var overlay in overlays)
                {
                    overlay.renderMode = RenderMode.ScreenSpaceCamera;
                    overlay.worldCamera = camera;
                    overlay.planeDistance = camera.nearClipPlane + .3f - .0001f * overlay.sortingOrder;
                    foreach (var renderer in overlay.GetComponentsInChildren<CanvasRenderer>())
                        camera.cullingMask |= 1 << renderer.gameObject.layer;
                }
                Canvas.ForceUpdateCanvases();
                if(name.StartsWith("settings"))
                {
                    foreach(var button in GameObject.Find("Modal backdrop").GetComponentsInChildren<Button>())
                    {
                        var face=button.targetGraphic as Image;
                        Require(face && face.sprite && (face.type==Image.Type.Sliced||face.preserveAspect),"Distorted face: "+button.name);
                        var scale=face.rectTransform.lossyScale;
                        Require(Mathf.Abs(scale.x-scale.y)<.0001f,"Nonuniform scale on "+button.name);
                        var label=button.GetComponentInChildren<Text>();
                        if(!label)continue;
                        var box=label.rectTransform;
                        Require(box.anchorMin.x>0f && box.anchorMax.x<1f && box.anchorMin.y>0f && box.anchorMax.y<1f,"Missing text margin on "+button.name);
                        var gen=label.cachedTextGenerator;
                        Require(gen.characterCountVisible>=label.text.TrimEnd().Length,"Clipped label: "+label.text);
                    }
                }
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(CapturePath(name), pixels.EncodeToPNG());
                if(name=="gameplay")CheckControlPixels(camera,pixels);
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.cullingMask = previousMask;
                for (int i = 0; i < overlays.Length; i++)
                {
                    overlays[i].planeDistance = previousPlanes[i];
                    overlays[i].worldCamera = previousCanvasCameras[i];
                    overlays[i].renderMode = RenderMode.ScreenSpaceOverlay;
                }
                Canvas.ForceUpdateCanvases();
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(pixels);
            }
        }
        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        static void Finish(string error)
        {
            SessionState.SetString(Key + "error", error);
            SessionState.SetBool(Key + "finishing", true);
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            else Exit();
        }
        static void PlayChanged(PlayModeStateChange change)
        {
            if(!SessionState.GetBool(Key+"active",false))return;
            // Package startup can request a script recompile while the batch camera is recording.
            // Keep the live player and the test's frame sequence intact until Play Mode ends.
            if(change==PlayModeStateChange.EnteredPlayMode)
            {
                EditorApplication.LockReloadAssemblies();
                SessionState.SetBool(Key+"reloadLocked",true);
            }
            if(change==PlayModeStateChange.ExitingPlayMode && SessionState.GetBool(Key+"reloadLocked",false))
            {
                SessionState.EraseBool(Key+"reloadLocked");
                EditorApplication.UnlockReloadAssemblies();
            }
            if(change!=PlayModeStateChange.EnteredEditMode)return;
            if (!SessionState.GetBool(Key + "finishing", false)) SessionState.SetString(Key + "error", "Play Mode ended before smoke verification completed.");
            // Finish scene restoration before terminating the batch editor.
            EditorApplication.delayCall += Exit;
        }
        static void Exit()
        {
            string error = SessionState.GetString(Key + "error", "");
            SessionState.SetBool(Key + "active", false);
#if CATPANDA_LIVE_SERVICES
            SessionState.EraseBool(SupplyCommerce.SuppressEditorServicesKey);
#endif
            foreach (string k in IntKeys) RestorePref(k, false);
            foreach (string k in StringKeys) RestorePref(k, true);
            PlayerPrefs.Save();
            string path = SessionState.GetString(Key + "startScene", "");
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            Environment.SetEnvironmentVariable("CATPANDA_QA_JOURNAL", null);
            string journal = SessionState.GetString(Key + "journal", "");
            if (File.Exists(journal)) File.Delete(journal);
            if (!string.IsNullOrEmpty(error)) Debug.LogError("PANDA_PLAY_ACCEPTANCE_FAIL | " + error);
            EditorApplication.Exit(string.IsNullOrEmpty(error) ? 0 : 1);
        }
    }
}

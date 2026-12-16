using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatPanda.Editor
{
    public static partial class PandaPlayAcceptance
    {
        static PointerEventData walkPointer,lookPointer;
        static GameObject walkSurface,lookSurface;
        static Vector3 gestureFeet;
        static Vector2 stickHome;
        static Quaternion gestureHeading;
        static int inventoryBeforeDrag;
        static int sortingCursor,lastLoose;
        static Button primaryButton;
        static Vector2 primaryPosition;
        static Button CheckPrimaryButton(bool placing)
        {
            var button=ButtonIn("Sorting HUD","Interact");
            var position=((RectTransform)button.transform).anchoredPosition;
            if(!primaryButton){primaryButton=button;primaryPosition=position;}
            var face=button.transform.Find("Face/Icon").GetComponent<Image>().sprite;
            var caption=button.transform.Find("Caption").GetComponent<Text>().text;
            Require(button==primaryButton && position==primaryPosition,"Pick/Place moved or changed buttons.");
            Require(face && face.name==(placing?"Drop":"Pinch") && caption==PandaServices.Translate(placing?"Place":"Pick"),
                "Pick/Place icon and label did not match the aim.");
            if(placing)
                Require(ButtonIn("Sorting HUD","Drop").transform.Find("Face/Icon").GetComponent<Image>().sprite.name=="Throw",
                    "Drop lost its separate hand icon.");
            return button;
        }
        static void CheckPanelSettings()
        {
            var panel=GameObject.Find("Modal backdrop").transform.Find("Panel");
            foreach(var key in new[]{"Reduced motion","JOYSTICK SIZE","ACTION SIZE","Network","Retry"})
                Require(!panel.Find(key),"Obsolete setting still visible: "+key);
            foreach(var name in new[]{"Sound","Haptics"})
                Require(panel.Find(name+"/Face/State/Value") && panel.Find(name).GetComponent<RectTransform>().rect.height>=60,
                    "Missing or undersized toggle: "+name);
            CheckSpeed("LOOK SENSITIVITY","CatPanda.LookSpeed",1.25f);
            CheckSpeed("MOVE SPEED","CatPanda.MoveSpeed",.85f);
        }
        static void CheckSpeed(string row,string pref,float value)
        {
            var slider=GameObject.Find(row).GetComponentInChildren<Slider>();
            bool existed=PlayerPrefs.HasKey(pref);
            float previous=PlayerPrefs.GetFloat(pref,1);
            try
            {
                slider.value=value;
                Require(Mathf.Abs(PlayerPrefs.GetFloat(pref)-value)<.002f,"Slider did not apply "+row);
            }
            finally {slider.value=previous;if(!existed)PlayerPrefs.DeleteKey(pref);}
        }
        static void CheckStoreScroll()
        {
            var scroll=GameObject.Find("Store viewport").GetComponent<ScrollRect>();
            var panel=scroll.transform.parent;
            Require(scroll.content.childCount==6 && scroll.horizontalScrollbar && !panel.Find("Previous") &&
                !panel.Find("Next") && !panel.Find("Privacy") && !panel.Find("Store wallet") && panel.Find("Watch Cash"),"Wrong store controls.");
            foreach(Transform product in scroll.content)
            {
                Require(product.Find("Price badge/Price") && product.GetComponentsInChildren<Button>().Length==1,
                    "Expected a price and a single purchase action on "+product.name);
            }
            var start=ScreenAt(scroll.viewport,new Vector2(.84f,.5f));
            var drag=new PointerEventData(EventSystem.current){position=start,pressPosition=start,eligibleForClick=true};
            scroll.OnInitializePotentialDrag(drag);
            scroll.OnBeginDrag(drag);
            drag.position=ScreenAt(scroll.viewport,new Vector2(.15f,.5f));
            scroll.OnDrag(drag);
            scroll.OnEndDrag(drag);
            Require(scroll.horizontalNormalizedPosition>.96f,"Swipe did not reveal the last product.");
            scroll.velocity=Vector2.left*150f;
            scroll.OnInitializePotentialDrag(drag);
            Require(!drag.eligibleForClick && scroll.velocity==Vector2.zero,"Touching a moving Store could initiate checkout.");
            scroll.horizontalScrollbar.value=1;
            scroll.horizontalScrollbar.value=0;
            Require(scroll.horizontalNormalizedPosition<.01f,"Scrollbar did not return to the first product.");
        }
        static void CheckControlPixels(Camera camera,Texture2D frame)
        {
            var stick=GameObject.Find("Move pad").GetComponent<CanvasGroup>();
            float alpha=stick.alpha;
            var objects=GameObject.Find("Sorting HUD").GetComponentsInChildren<RectTransform>(true);
            var layers=System.Array.ConvertAll(objects,rt=>rt.gameObject.layer);
            int mask=camera.cullingMask;
            var flags=camera.clearFlags;var background=camera.backgroundColor;
            Color32[] RenderHud()
            {
                Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=camera.targetTexture;
                frame.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);frame.Apply();
                return frame.GetPixels32();
            }
            try
            {
                // Exclude world meshes submitted for one render only from this comparison.
                foreach(var rt in objects)rt.gameObject.layer=31;
                camera.cullingMask=1<<31;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
                var before=RenderHud();
                stick.alpha=0;
                var after=RenderHud();
                var stickRect=(RectTransform)stick.transform;
                var corners=new Vector3[4];stickRect.GetWorldCorners(corners);
                var min=camera.WorldToScreenPoint(corners[0]);var max=camera.WorldToScreenPoint(corners[2]);
                int changed=0;
                for(int y=Mathf.Max(0,(int)min.y);y<Mathf.Min(frame.height,(int)max.y);y++)
                    for(int x=Mathf.Max(0,(int)min.x);x<Mathf.Min(frame.width,(int)max.x);x++)
                    {
                        int k=y*frame.width+x;var a=before[k];var b=after[k];
                        if(Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b)>60)changed++;
                    }
                Require(changed>450,stick.name+" has insufficient visible pixels: "+changed+" at "+min+" to "+max);
                Debug.Log("PANDA_CONTROL_PIXELS "+stick.name+"="+changed);
            }
            finally
            {
                stick.alpha=alpha;
                for(int i=0;i<objects.Length;i++)objects[i].gameObject.layer=layers[i];
                camera.cullingMask=mask;camera.clearFlags=flags;camera.backgroundColor=background;
                Canvas.ForceUpdateCanvases();
            }
        }
        // Use the real polling routine and UI with deterministic interface and HTTPS results.
        static void SimulateConnection(bool link,bool probe)
        {
            var connection=PandaServices.Instance.internet;
            const System.Reflection.BindingFlags fields=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            connection.enabled=false;
            typeof(InternetConnectivity).GetField("InterfaceAvailableForTests",fields).SetValue(connection,(System.Func<bool>)(()=>link));
            typeof(InternetConnectivity).GetField("ProbeSuccessForTests",fields).SetValue(connection,(System.Func<bool>)(()=>probe));
            connection.enabled=true;
        }
        static void NextPanelStep(int number,float delay=.34f)
        {
            step=number;firstFrame=Time.frameCount;nextStep=EditorApplication.timeSinceStartup+delay;
        }
        static void PressHud(string name)=>ButtonIn("Sorting HUD",name).onClick.Invoke();
        static void PressPage(string name)=>ButtonIn("Cat Panda services UI",name).onClick.Invoke();
        static Vector2 ScreenAt(RectTransform rt,Vector2 fraction)
        {
            Vector2 p=rt.rect.min+Vector2.Scale(rt.rect.size,fraction);
            return RectTransformUtility.WorldToScreenPoint(null,rt.TransformPoint(p));
        }
        static GameObject TouchDown(string expected,Vector2 position,int finger,out PointerEventData data)
        {
            data=new PointerEventData(EventSystem.current){position=position,pressPosition=position,pointerId=finger};
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(data,hits);
            Require(hits.Count>0,"Touch did not hit "+expected);
            var target=ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject);
            Require(target&&target.name==expected,"Expected "+expected+" at touch point, got "+hits[0].gameObject.name);
            data.pointerPressRaycast=hits[0];ExecuteEvents.Execute(target,data,ExecuteEvents.pointerDownHandler);return target;
        }
        static void Drag(GameObject surface,PointerEventData data,Vector2 delta)
        {
            data.delta=delta;data.position+=delta;ExecuteEvents.Execute(surface,data,ExecuteEvents.dragHandler);
        }
        static int rideTarget,rideStartingCash,rideVideoFrame;
        static float rideLensBefore,rideTravel,rideClock;
        static Vector3 ridePrevious,rideStart,rideViewTarget;
        static bool recordingRide;
        static PointerEventData ridePointer;
        static GameObject rideButton;
        static ParticleSystem rideLines;

        static void StartPanelChecks(PandaFloorEntry entry)
        {
            var floor=entry.Floor;
            rideTarget=floor.ChooseRack(floor.SelectedId,entry.Player.transform.position);
            Require(rideTarget>=0 && floor.RackFilled(rideTarget)>0,"Ride needs a held toy with a bound rack.");
            Vector3 end=floor.RackBase(rideTarget);
            float best=float.MaxValue;var alongAisle=Vector3.forward;
            for(int i=0;i<floor.RackCount;i++)
            {
                var start=floor.RackBase(i)+floor.RackRotation(i)*Vector3.forward*1.22f;
                float distance=Vector3.Distance(start,end);
                if(distance<14 || !Physics.Linecast(start+Vector3.up*.8f,end+Vector3.up*.8f))continue;
                float score=Mathf.Abs(distance-22f);
                if(score<best)
                {
                    best=score;rideStart=start;alongAisle=floor.RackRotation(i)*Vector3.right;
                    if(Vector3.Dot(alongAisle,end-start)<0)alongAisle=-alongAisle;
                }
            }
            Require(best<float.MaxValue,"Missing cross-aisle ride starting point.");
            rideStart.y=.04f;
            rideViewTarget=rideStart+alongAisle*3+Vector3.up*1.45f;
            entry.Player.SetEditorView(rideStart,rideViewTarget);
            int price=floor.BundleCost("Search");
            int remainder=floor.SupplyBalance("Cash")%price;
            if(remainder>=PandaFloor.RackRidePrice)
                Require(floor.GrantSupply("Cash",price-remainder,"qa-round-wallet"),"Could not round the test wallet.");
            while(floor.SupplyBalance("Cash")>=price)
                Require(floor.BuyBundle("Search"),"Could not stage insufficient cash.");
            NextPanelStep(100,.5f);
        }

        static void CheckRackRideFrame(PandaFloorEntry entry)
        {
            var floor=entry.Floor;
            int cash=floor.SupplyBalance("Cash");
            switch(step)
            {
                case 100:
                    Require(entry.Player.GuidedRack==rideTarget && !GameObject.Find("Rack guide"),"Missing automatic route.");
                    PressHud("Refill Search");PressPage("Bundle Search");
                    Require(GameObject.Find("Missing cash") && !GameObject.Find("Store viewport"),"Unfunded bundle skipped cash panel.");
                    PressPage("Close");NextPanelStep(130,.45f);break;
                case 130:
                    rideStartsBefore=EventCount("rack_ride_start");
                    rideCancelsBefore=EventCount("rack_ride_cancel");
                    rideCompletionsBefore=EventCount("rack_ride_complete");
                    PressHud("Rack ride");
                    NextPanelStep(131);break;
                case 131:
                    Require(observed.Contains("rack_ride_no_cash") && EventCount("rack_ride_start")==rideStartsBefore,
                        "Unfunded ride should report a shortfall without counting a trip.");
                    Require(GameObject.Find("Missing cash") && !GameObject.Find("Store viewport"),"Unfunded ride skipped cash panel.");
                    Require(!entry.View.GetComponentInChildren<ParticleSystem>(),"Unfunded ride started speed lines.");
                    Capture("cash-required");NextPanelStep(132,.05f);break;
                case 132:
                    PressPage("Store");NextPanelStep(101);break;
                case 101:
                    var offer=ButtonIn("Cat Panda services UI","Watch Cash");
                    int reward=Resources.Load<LabServiceSettings>("CatPanda/ServiceSettings").rewardedCashAmount;
                    Require(offer && offer.GetComponentInChildren<Text>().text.EndsWith("+"+reward.ToString("N0")),
                        "Insufficient cash did not open the configured Store reward offer.");
                    Require(Vector3.Distance(entry.Player.transform.position,rideStart)<.16f,"Unfunded ride moved the player.");
                    Require(PandaServices.Instance.JournalReward(SupplyKind.Cash,reward,"qa-rack-ride-cash") &&
                        PandaServices.Instance.JournalReward(SupplyKind.Cash,reward,"qa-rack-ride-cash") &&
                        floor.SupplyBalance("Cash")==cash+reward,"Cash ad receipt did not grant exactly once.");
                    NextPanelStep(102,.1f);break;
                case 102:
                    Require(GameObject.Find("Cash earned") && GameObject.Find("Earned cash"),"Missing credit feedback in Store.");
                    Capture("rack-ride-store");
                    PressPage("Close");NextPanelStep(103,1.2f);break;
                case 103:
                    int matching=0;
                    int kind=floor.ToyType(floor.SelectedId);
                    for(int id=0;id<floor.ToyCount;id++)
                    {
                        if(floor.ToyType(id)!=kind || floor.ToyState(id)!=PandaDisplayState.Loose)continue;
                        Require(entry.World.TryEditorDisplayMatrix(id,out var visible) && entry.World.TryEditorDisplayMatrix(id,out var original,false) &&
                            Mathf.Abs(visible.GetColumn(0).magnitude/original.GetColumn(0).magnitude-1.2f)<.002f &&
                            Mathf.Abs(entry.World.ToyCenter(id).y-floor.DisplayCenter(id).y-.125f)<.002f,"Search presentation mismatch "+id);
                        matching++;
                    }
                    Require(matching>0,"No loose search targets tested.");
                    Debug.Log("PANDA_SEARCH_PRESENTATION_PASS | all "+matching+" loose matches enlarged and raised");
                    int nearest=floor.NearestLoose(kind,rideStart);
                    Vector3 target=entry.World.ToyCenter(nearest);
                    Require(entry.World.AimToy(new Ray(target+Vector3.up,Vector3.down),1.5f)==nearest,
                        "Raised search match could not be picked at its displayed location.");
                    Capture("rack-action");NextPanelStep(134,.1f);break;
                case 134:
                    entry.Player.SetEditorView(rideStart,rideViewTarget-Vector3.up*1.35f);
                    NextPanelStep(133,.4f);break;
                case 133:
                    Capture("search-matches");NextPanelStep(135,.1f);break;
                case 135:
                    entry.Player.SetEditorView(rideStart,rideViewTarget);
                    NextPanelStep(111,.1f);break;
                case 111:
                    rideStartingCash=cash;rideLensBefore=entry.View.fieldOfView;
                    rideLines=entry.View.GetComponentInChildren<ParticleSystem>(true);
                    Require(rideLines && rideLines.transform.parent==entry.View.transform && !rideLines.gameObject.activeSelf,
                        "Expected an idle speed effect on the gameplay camera.");
                    PlayerPrefs.SetInt("CatPanda.ReducedMotion",1);
                    PressHud("Rack ride");
                    Require(!entry.View.GetComponentInChildren<ParticleSystem>(),"Reduced motion showed speed lines.");
                    entry.Player.SetMenu(true);entry.Player.SetMenu(false);
                    PlayerPrefs.SetInt("CatPanda.ReducedMotion",0);
                    PressHud("Rack ride");
                    Require(rideLines.isPlaying && rideLines.main.simulationSpace==ParticleSystemSimulationSpace.Local,
                        "Run to rack did not start camera-local speed lines.");
                    entry.Player.SetMenu(true);entry.Player.SetMenu(false);
                    Require(!rideLines.gameObject.activeSelf && rideLines.particleCount==0,"Cancelled ride left speed lines.");
                    Require(cash==floor.SupplyBalance("Cash") && ButtonIn("Sorting HUD","Rack ride").gameObject.activeSelf,"Cancelled ride kept its charge or input lock.");
                    rideStart=ridePrevious=entry.Player.transform.position;rideTravel=0;
                    if(!string.IsNullOrEmpty(captureDirectory))
                    {
                        Time.captureFramerate=24;rideVideoFrame=0;recordingRide=true;
                    }
                    rideClock=Time.time;
                    NextPanelStep(104,0);break;
                case 104:
                    if(Time.time-rideClock<1.0f)return;
                    var rt=ButtonIn("Sorting HUD","Rack ride").GetComponent<RectTransform>();
                    rideButton=TouchDown("Rack ride",ScreenAt(rt,new Vector2(.5f,.52f)),46,out ridePointer);
                    rideClock=Time.time;
                    NextPanelStep(105,0);break;
                case 105:
                    if(Time.time-rideClock<.18f)return;
                    ExecuteEvents.Execute(rideButton,ridePointer,ExecuteEvents.pointerUpHandler);
                    ExecuteEvents.Execute(rideButton,ridePointer,ExecuteEvents.pointerClickHandler);
                    rideClock=Time.time;
                    NextPanelStep(106,0);break;
                case 106:
                    var feet=entry.Player.transform.position;
                    float moved=Vector3.Distance(feet,ridePrevious);
                    if(rideTravel<5 && rideTravel+moved>=5)
                        Require(rideLines.isPlaying && rideLines.particleCount>0 && entry.View.fieldOfView>=rideLensBefore+10 &&
                            entry.View.GetComponentsInChildren<ParticleSystem>(true).Length==1,
                            "Repeated ride did not widen the lens and reuse a single live speed effect.");
                    Require(moved<1.7f,"Rack ride jumped "+moved+" m.");
                    for(int i=0;i<floor.RackCount;i++)Require(!entry.World.GetRackBounds(i).Contains(feet+Vector3.up*.8f),"Ride entered rack "+i);
                    rideTravel+=moved;ridePrevious=feet;
                    Require(Time.time-rideClock<28f,"Ride failed to arrive. Feet "+feet+" rack "+rideTarget+" status "+GameObject.Find("Status").GetComponent<Text>().text);
                    if(cash==rideStartingCash)return;
                    Require(!rideLines.gameObject.activeSelf && rideLines.particleCount==0,"Speed lines obscured placement.");
                    Require(cash==rideStartingCash-PandaFloor.RackRidePrice && rideTravel>14 && Mathf.Abs(entry.View.fieldOfView-rideLensBefore)<.01f &&
                        floor.CanPlace(floor.SelectedId,rideTarget) && entry.World.AimRack(entry.View.ViewportPointToRay(new Vector3(.5f,.5f)),3.5f)==rideTarget,
                        "Ride charge, lens or placement aim incorrect.");
                    rideClock=Time.time;NextPanelStep(107,0);break;
                case 107:
                    if(Time.time-rideClock<1.35f)return;
                    int match=floor.ToyType(floor.SelectedId);
                    int carried=0;
                    for(int id=0;id<floor.ToyCount;id++)
                        if(floor.ToyType(id)==match && floor.ToyState(id)==PandaDisplayState.Carried)carried++;
                    Require(carried>1,"Rack ride fixture needs multiple magnet pickups.");
                    int sortedBefore=floor.PlacedCount,slotsBefore=floor.RackFilled(rideTarget),heldBefore=floor.InventoryCount;
                    string savePath=SessionState.GetString(Key+"journal","");
                    long beforePlace=new System.IO.FileInfo(savePath).Length;
                    CheckPrimaryButton(true).onClick.Invoke();
                    PandaAcceptance.RequireOneRecord(savePath,beforePlace);
                    int expected=Mathf.Min(carried,floor.RackSlots(rideTarget)-slotsBefore);
                    Require(expected>1 && floor.PlacedCount==sortedBefore+expected && floor.InventoryCount==heldBefore-expected,
                        "One Place press did not fill the available matching slots.");
                    Debug.Log("PANDA_BATCH_PLACE_PASS | "+expected+" matching toys placed with one HUD press and one save record");
                    rideClock=Time.time;NextPanelStep(108,0);break;
                case 108:
                    // Include the last staggered landing and its glint.
                    if(Time.time-rideClock<2.9f)return;
                    recordingRide=false;Time.captureFramerate=0;
                    CheckRideSave(entry);
                    Require(EventCount("rack_ride_start")==rideStartsBefore+3 && EventCount("rack_ride_cancel")==rideCancelsBefore+2 &&
                        EventCount("rack_ride_complete")==rideCompletionsBefore+1,"Unexpected rack ride analytics counts.");
                    Debug.Log("PANDA_RIDE_TELEMETRY_PASS | shortfall, three starts, two cancellations and one arrival");
                    Debug.Log("PANDA_RACK_RIDE_PASS | automatic guide, cash shortfall panel then Store, single cash grant, cancelled trip free, travel "+rideTravel.ToString("F1")+" m, fare "+PandaFloor.RackRidePrice+", Place on arrival; frames="+rideVideoFrame);
                    entry.Player.SetEditorView(PandaFloor.Spawn,PandaFloor.Spawn+new Vector3(0,.40f,3));
                    NextPanelStep(60,2.0f);break;
            }
        }
        static void CheckRideSave(PandaFloorEntry entry)
        {
            var journal=SessionState.GetString(Key+"journal","");
            var copy=journal+".ride-check";
            System.IO.File.Copy(journal,copy);
            try
            {
                using(var restored=new PandaFloor(Resources.Load<TextAsset>("CatPanda/Floor1").bytes,copy))
                {
                    Require(restored.PlacedCount==entry.Floor.PlacedCount &&
                        restored.RackFilled(rideTarget)==entry.Floor.RackFilled(rideTarget) &&
                        restored.SupplyBalance("Cash")==entry.Floor.SupplyBalance("Cash") &&
                        restored.InventoryCount==entry.Floor.InventoryCount,"Ride fare or held stock changed on journal replay.");
                }
            }
            finally{System.IO.File.Delete(copy);}
        }
        static void CheckPanelFrame()
        {
            var entry=Object.FindFirstObjectByType<PandaFloorEntry>();var floor=entry.Floor;
            if(step>=100){CheckRackRideFrame(entry);return;}
            switch(step)
            {
                case 60:
                    if(floor.SelectedId>=0)
                    {
                        int held=floor.SelectedId;
                        Require(floor.Place(held,floor.ChooseRack(held,Vector3.zero),out _),"No free slot for tap test.");
                    }
                    bool picked=false;
                    for(int row=0;row<4&&!picked;row++)
                        for(int col=0;col<4&&!picked;col++)
                        {
                            var at=entry.View.ViewportToScreenPoint(new Vector3(.49f+col*.07f,.43f-row*.065f,0));
                            var ray=entry.View.ScreenPointToRay(at);
                            entry.World.AimRack(ray,3.5f,out float reach);int id=entry.World.AimToy(ray,reach);
                            if(id<0)continue;
                            var center=entry.View.ViewportPointToRay(new Vector3(.5f,.5f));
                            entry.World.AimRack(center,3.5f,out var centerReach);
                            int crosshair=entry.World.AimToy(center,centerReach);
                            var area=TouchDown("Look touchpad",at,24,out var tap);
                            ExecuteEvents.Execute(area,tap,ExecuteEvents.pointerUpHandler);
                            picked=floor.SelectedId==(crosshair>=0?crosshair:id);
                        }
                    Require(picked,"A short tap did not pick the touched loose toy.");
                    var stick=GameObject.Find("Move pad").GetComponent<RectTransform>();
                    var zone=GameObject.Find("Movement zone").GetComponent<RectTransform>();
                    var look=GameObject.Find("Look touchpad").GetComponent<RectTransform>();
                    stickHome=stick.anchoredPosition;
                    float size=Mathf.Clamp(PlayerPrefs.GetFloat("CatPanda.JoystickSize",1),.85f,1.15f);
                    Require(Mathf.Approximately(stick.rect.width,155*size) && stickHome==Vector2.one*(115+(stick.rect.width-155)*.5f) &&
                        Mathf.Approximately(GameObject.Find("Move thumb").GetComponent<RectTransform>().rect.width,60*size),
                        "Joystick size or rest position changed.");
                    var target=GameObject.Find("Target name").GetComponent<Text>();
                    Require(target.fontSize==23 && target.resizeTextMaxSize==23 && target.GetComponent<Outline>().effectDistance.x>1.8f,
                        "Hover text lost its size or outline.");
                    Require(stick.gameObject.activeInHierarchy && look.GetComponent<Image>().color.a==0 && look.GetComponentsInChildren<Graphic>().Length==1,"Look surface must stay clear during play.");
                    walkSurface=TouchDown("Movement zone",ScreenAt(zone,new Vector2(.58f,.47f)),21,out walkPointer);
                    Require(stick.anchoredPosition!=stickHome,"Joystick did not follow the left finger.");
                    lookSurface=TouchDown("Look touchpad",ScreenAt(look,new Vector2(.64f,.23f)),22,out lookPointer);
                    gestureFeet=entry.Player.transform.position;gestureHeading=entry.Player.transform.rotation;
                    inventoryBeforeDrag=floor.InventoryCount;
                    Drag(walkSurface,walkPointer,Vector2.up*55);Drag(lookSurface,lookPointer,Vector2.right*82);
                    NextPanelStep(61,.22f);break;
                case 61:
                    Require(Vector3.Distance(gestureFeet,entry.Player.transform.position)>.03f &&
                        Quaternion.Angle(gestureHeading,entry.Player.transform.rotation)>1f,"Simultaneous walk and camera swipe failed.");
                    ExecuteEvents.Execute(lookSurface,lookPointer,ExecuteEvents.pointerUpHandler);
                    PressHud("Pause");
                    Require(GameObject.Find("Move pad").GetComponent<RectTransform>().anchoredPosition==stickHome&&
                        GameObject.Find("Move thumb").GetComponent<RectTransform>().anchoredPosition==Vector2.zero,"Opening a panel left the stick held.");
                    gestureFeet=entry.Player.transform.position;gestureHeading=entry.Player.transform.rotation;
                    Drag(walkSurface,walkPointer,Vector2.right*30);Drag(lookSurface,lookPointer,Vector2.right*40);
                    Require(inventoryBeforeDrag==floor.InventoryCount,"Dragging triggered a pickup.");
                    NextPanelStep(62);break;
                case 62:
                    Require(Vector3.Distance(gestureFeet,entry.Player.transform.position)<.002f &&
                        Quaternion.Angle(gestureHeading,entry.Player.transform.rotation)<.01f,"Modal let a gameplay gesture through.");
                    PressPage("Settings");PressPage("Language");NextPanelStep(63);break;
                case 63: Capture("languages");NextPanelStep(64);break;
                case 64: PressPage("Close");NextPanelStep(65);break;
                case 65:
                    PressHud("Pause");PressPage("Settings");
                    Require(ButtonIn("Cat Panda services UI","Privacy").interactable,"Missing privacy URL.");
                    SimulateConnection(false,false);NextPanelStep(66);break;
                case 66:
                    Require(GameObject.Find("Retry connection") && PandaServices.Instance.ConnectionBlocked,"Missing internet gate.");
                    Capture("offline");NextPanelStep(67);break;
                case 67: SimulateConnection(true,true);NextPanelStep(97);break;
                case 97:
                    if(PandaServices.Instance.ConnectionBlocked || GameObject.Find("Internet gate"))return;
                    Require(GameObject.Find("Privacy"),"Reconnect lost the active menu.");
                    PressPage("Close");NextPanelStep(68);break;
                case 68: PressHud("Pause");PressPage("Settings");PressPage("Help");NextPanelStep(69);break;
                case 69: Capture("help");NextPanelStep(70);break;
                case 70: PressPage("Next");NextPanelStep(95);break;
                case 95:
                    Require(GameObject.Find("Lesson illustration").GetComponentInChildren<PandaSwipeCue>(),"Look lesson is missing the right pad symbol.");
                    Capture("help-look");NextPanelStep(96);break;
                case 96: PressPage("Close");NextPanelStep(71);break;
                case 71: PressHud("Capacity");NextPanelStep(72);break;
                case 72: Require(ButtonIn("Cat Panda services UI","Bundle Slot"),"Capacity has no cash offer.");Capture("capacity");NextPanelStep(73);break;
                case 73: PressPage("Close");NextPanelStep(74);break;
                case 74: PressHud("Refill Search");NextPanelStep(75);break;
                case 75: Capture("supply-search");NextPanelStep(76);break;
                case 76: PressPage("Close");NextPanelStep(77);break;
                case 77: PressHud("Refill Magnet");NextPanelStep(78);break;
                case 78: Capture("supply-magnet");NextPanelStep(79);break;
                case 79: PressPage("Close");NextPanelStep(80);break;
                case 80:
#if CATPANDA_LIVE_SERVICES
                    PressHud("Store");MockStoreWait(true,0);NextPanelStep(90);break;
#else
                    PressHud("Satchel");NextPanelStep(81);break;
#endif
                case 81: Capture("inventory");NextPanelStep(82);break;
                case 82:
                    PressHud("Satchel");
                    sortingCursor=0;lastLoose=floor.ToyCount-1;
                    while(floor.ToyState(lastLoose)!=PandaDisplayState.Loose)lastLoose--;
                    NextPanelStep(83,0);break;
                case 83:
                    int stop=Mathf.Min(sortingCursor+180,floor.ToyCount);
                    for(;sortingCursor<stop;sortingCursor++)
                    {
                        int id=sortingCursor;
                        if(id==lastLoose||floor.ToyState(id)==PandaDisplayState.Placed)continue;
                        // Empty any carried batch before continuing to pick from the floor.
                        while(floor.SelectedId>=0){int held=floor.SelectedId;Require(floor.Place(held,floor.ChooseRack(held,Vector3.zero),out _),"Carry sort failed.");}
                        if(floor.ToyState(id)==PandaDisplayState.Placed)continue;
                        Require(floor.Pick(id)&&floor.Place(id,floor.ChooseRack(id,Vector3.zero),out _),"Completion preparation failed.");
                    }
                    if(sortingCursor<floor.ToyCount){NextPanelStep(83,0);break;}
                    Require(floor.Pick(lastLoose)&&floor.PlacedCount==floor.ToyCount-1,"Final toy unavailable.");
                    int rack=floor.ChooseRack(lastLoose,Vector3.zero);
                    var p=floor.RackBase(rack)+floor.RackRotation(rack)*Vector3.forward*1.8f;
                    p.y=.04f;entry.Player.SetEditorView(p,entry.World.GetRackBounds(rack).center);NextPanelStep(84);break;
                case 84:
                    var rackTap=TouchDown("Look touchpad",entry.View.ViewportToScreenPoint(new Vector3(.5f,.5f)),25,out var placeTap);
                    ExecuteEvents.Execute(rackTap,placeTap,ExecuteEvents.pointerUpHandler);
                    NextPanelStep(85);break;
                case 85:
                    Require(floor.PlacedCount==floor.ToyCount&&ButtonIn("Cat Panda services UI","Catalogue"),"Final placement did not open completion.");
                    Capture("completion");NextPanelStep(86);break;
                case 86:
                    Debug.Log("PANDA_PANEL_CONTROLS_PASS | independent movement/look pointers, floating return, modal input lock, all service pages and real completion");
                    Finish("");break;
#if CATPANDA_LIVE_SERVICES
                case 90:
                    Require(GameObject.Find("Please wait") && GameObject.Find("Purchase message") && !GameObject.Find("Continue playing"),"Store did not block the first purchase wait.");
                    MockStoreWait(false,0);NextPanelStep(91);break;
                case 91:
                    Require(GameObject.Find("Store viewport"),"Resolved purchase did not return to the store.");
                    MockStoreWait(true,31);NextPanelStep(92);break;
                case 92:
                    Require(GameObject.Find("Continue playing") && !GameObject.Find("Please wait"),"Pending store response did not offer resume.");
                    Capture("purchase-pending");NextPanelStep(93);break;
                case 93: PressPage("Continue playing");NextPanelStep(94);break;
                case 94:
                    Require(!GameObject.Find("Modal backdrop")&&PandaServices.Instance.GetComponent<SupplyCommerce>().PurchaseBusy,"Resuming interrupted the pending purchase.");
                    Require(EventCount("store_open")==EventCount("store_close"),"Checkout left an unpaired Store visit.");
                    MockStoreWait(false,0);
                    Debug.Log("PANDA_CHECKOUT_UI_PASS | simulated store response, resolution and delayed resume; no purchase initiated");
                    PressHud("Satchel");NextPanelStep(81);break;
#endif
            }
        }
#if CATPANDA_LIVE_SERVICES
        // Exercise the provider-facing states without starting an SDK purchase.
        static void MockStoreWait(bool active,float elapsed)
        {
            var service=PandaServices.Instance.GetComponent<SupplyCommerce>();
            const System.Reflection.BindingFlags fields=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(SupplyCommerce).GetField("busy",fields).SetValue(service,active);
            typeof(SupplyCommerce).GetField("purchaseRequested",fields).SetValue(service,active);
            typeof(SupplyCommerce).GetField("purchaseBegan",fields).SetValue(service,Time.unscaledTime-elapsed);
        }
#endif
    }
}

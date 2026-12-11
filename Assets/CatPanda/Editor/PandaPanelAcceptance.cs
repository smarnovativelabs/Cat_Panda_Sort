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
        static void CheckSizeSlider(string row,string pref,float value)
        {
            var slider=GameObject.Find(row).GetComponentInChildren<Slider>();var previous=slider.value;
            bool existed=PlayerPrefs.HasKey(pref);
            try
            {
                slider.value=value;
                float size=pref=="CatPanda.JoystickSize"?GameObject.Find("Move pad").GetComponent<RectTransform>().rect.width/145f:
                    ButtonIn("Sorting HUD","Search").transform.localScale.x;
                Require(Mathf.Abs(value-size)<.002f && Mathf.Abs(value-PlayerPrefs.GetFloat(pref))<.002f,"Slider did not apply "+row);
            }
            finally {slider.value=previous;if(!existed)PlayerPrefs.DeleteKey(pref);}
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
        static Vector3 ridePrevious,rideStart;
        static bool recordingRide;
        static PointerEventData ridePointer;
        static GameObject rideButton;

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
            entry.Player.SetEditorView(rideStart,rideStart+alongAisle*3+Vector3.up*1.45f);
            while(floor.SupplyBalance("Cash")>=PandaFloor.RackRidePrice)
                Require(floor.UseSearch(floor.ToyType(floor.SelectedId)),"Could not stage insufficient cash.");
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
                    PressHud("Rack ride");
                    NextPanelStep(101);break;
                case 101:
                    var offer=ButtonIn("Cat Panda services UI","Watch Cash");
                    Require(offer && offer.GetComponentInChildren<Text>().text.Contains("50"),"Insufficient cash did not open the Store reward offer.");
                    Require(Vector3.Distance(entry.Player.transform.position,rideStart)<.16f,"Unfunded ride moved the player.");
                    Require(PandaServices.Instance.JournalReward(SupplyKind.Cash,50,"qa-rack-ride-cash") &&
                        PandaServices.Instance.JournalReward(SupplyKind.Cash,50,"qa-rack-ride-cash") &&
                        floor.SupplyBalance("Cash")==cash+50,"Cash ad receipt did not grant exactly once.");
                    NextPanelStep(102,.1f);break;
                case 102:
                    Require(GameObject.Find("Cash earned") && GameObject.Find("Earned cash"),"Missing credit feedback in Store.");
                    Capture("rack-ride-store");
                    PressPage("Close");NextPanelStep(103,1.2f);break;
                case 103:
                    rideStartingCash=cash;rideLensBefore=entry.View.fieldOfView;
                    PressHud("Rack ride");entry.Player.SetMenu(true);entry.Player.SetMenu(false);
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
                    Require(moved<1.7f,"Rack ride jumped "+moved+" m.");
                    for(int i=0;i<floor.RackCount;i++)Require(!entry.World.GetRackBounds(i).Contains(feet+Vector3.up*.8f),"Ride entered rack "+i);
                    rideTravel+=moved;ridePrevious=feet;
                    Require(Time.time-rideClock<28f,"Ride failed to arrive. Feet "+feet+" rack "+rideTarget+" status "+GameObject.Find("Status").GetComponent<Text>().text);
                    if(cash==rideStartingCash)return;
                    Require(cash==rideStartingCash-PandaFloor.RackRidePrice && rideTravel>14 && Mathf.Abs(entry.View.fieldOfView-rideLensBefore)<.01f &&
                        floor.CanPlace(floor.SelectedId,rideTarget) && entry.World.AimRack(entry.View.ViewportPointToRay(new Vector3(.5f,.5f)),3.5f)==rideTarget,
                        "Ride charge, lens or placement aim incorrect.");
                    rideClock=Time.time;NextPanelStep(107,0);break;
                case 107:
                    if(Time.time-rideClock<1.35f)return;
                    CheckPrimaryButton(true).onClick.Invoke();
                    rideClock=Time.time;NextPanelStep(108,0);break;
                case 108:
                    if(Time.time-rideClock<1.45f)return;
                    recordingRide=false;Time.captureFramerate=0;
                    CheckRideSave(entry);
                    Debug.Log("PANDA_RACK_RIDE_PASS | automatic guide, insufficient funds Store, single cash grant, cancelled trip free, travel "+rideTravel.ToString("F1")+" m, fare "+PandaFloor.RackRidePrice+", Place on arrival; frames="+rideVideoFrame);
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
                    Require(restored.SupplyBalance("Cash")==entry.Floor.SupplyBalance("Cash") &&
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
                case 65: PressHud("Pause");PressPage("Settings");PressPage("Privacy");NextPanelStep(66);break;
                case 66: Capture("privacy");NextPanelStep(67);break;
                case 67: PressPage("Close");NextPanelStep(68);break;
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
                    Require(GameObject.Find("Purchase message") && !GameObject.Find("Continue playing"),"Store did not block the first purchase wait.");
                    MockStoreWait(false,0);NextPanelStep(91);break;
                case 91:
                    Require(GameObject.Find("Store viewport"),"Resolved purchase did not return to the store.");
                    MockStoreWait(true,31);NextPanelStep(92);break;
                case 92:
                    Require(GameObject.Find("Continue playing"),"Pending store response did not offer resume.");
                    Capture("purchase-pending");NextPanelStep(93);break;
                case 93: PressPage("Continue playing");NextPanelStep(94);break;
                case 94:
                    Require(!GameObject.Find("Modal backdrop")&&PandaServices.Instance.GetComponent<SupplyCommerce>().PurchaseBusy,"Resuming interrupted the pending purchase.");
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

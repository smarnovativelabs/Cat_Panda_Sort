using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatPanda
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-30)]
    public sealed partial class PandaPlayer : MonoBehaviour
    {
        // Human.fbx at its imported scale. The featureless head's eye line is estimated from chin and crown.
        public const float EyeHeight=1.59f;
        const float StandingHeight=1.698f;
        internal Vector2 LookAngles=>new Vector2(yaw,pitch);
        public Func<string,string> Translate;
        public Action SettingsRequested;
        public Action CatalogueRequested;
        internal Action CapacityRequested;
        internal Action StoreRequested;
        internal Action<int> CashRequired;
        internal void UiTap(){Play(buttonClip,.72f);}
        internal void UiRefill()
        {
            Play(placeFollowupClip,.55f);
            Tap();
        }
        float lookSpeed=1f,moveSpeed=1f;
        internal void ReadControls()
        {
            lookSpeed=Mathf.Clamp(PlayerPrefs.GetFloat("CatPanda.LookSpeed",1),.5f,1.8f);
            moveSpeed=Mathf.Clamp(PlayerPrefs.GetFloat("CatPanda.MoveSpeed",1),.65f,1.5f);
            hud?.ApplySizes(PlayerPrefs.GetFloat("CatPanda.JoystickSize",1),PlayerPrefs.GetFloat("CatPanda.ActionSize",1),training==Lesson.Move);
        }
        internal Action<string> RefillRequested;
        internal float LastControlTime {get; private set;}
        internal bool ShowingMessage=>Time.unscaledTime<messageUntil;
        public int GuidedRack => guideRack;
        internal PandaFloor Stock=>floor as PandaFloor;
        public Func<bool> ExternalMenuOpen;
        public void RefreshPreferences()
        {
            sound=PlayerPrefs.GetInt("CatPanda.Sound",1)!=0;
            if(!sound)cues?.StopSounds();
            haptic=PlayerPrefs.GetInt("CatPanda.Haptic",1)!=0;
            if(ready){RefreshSettings();RefreshHud(true);}
        }
        public event Action<string,int,int> Feedback;
        IPandaPlayerFloor floor;
        PandaWorld world;
        Camera view;
        CharacterController controller;
        PandaPlayerHud hud;
        float yaw, pitch, gravity, messageUntil, nextRefresh;
        int aimingStock=-1,aimingToy=-1,aimingRack=-1,searchVariant=-1,guideRack=-1;
        float searchUntil,nextGuide,lastHoverTime;
        bool ready,menuOpen;
        bool sound,haptic;
        PandaFeedbackCues cues;
        AudioClip pickClip,placeClip,placeFollowupClip,dropClip,rejectClip,wrongRackClip;
        AudioClip completeClip,floorCompleteClip,brushClip,buttonClip,searchClip,magnetClip;
        float nextToyPress;
        readonly RaycastHit[] obstacleHits=new RaycastHit[20];

        public void Begin(IPandaPlayerFloor state,PandaWorld renderer,Camera camera)
        {
            if(ready)return;
            floor=state;world=renderer;view=camera;controller=GetComponent<CharacterController>();
            if(!controller)controller=gameObject.AddComponent<CharacterController>();
            controller.height=StandingHeight; controller.radius=.30f;
            // The controller stops one skin width above the floor. Keep the player's origin at the soles.
            controller.center=Vector3.up*(StandingHeight*.5f+controller.skinWidth);
            controller.stepOffset=.24f;controller.minMoveDistance=0;
            yaw=transform.eulerAngles.y;pitch=Mathf.DeltaAngle(0,view.transform.localEulerAngles.x);
            sound=PlayerPrefs.GetInt("CatPanda.Sound",1)!=0;haptic=PlayerPrefs.GetInt("CatPanda.Haptic",1)!=0;
            pickClip=Clip("Pick");placeClip=Clip("Place");dropClip=Clip("Throw");rejectClip=Clip("Reject");completeClip=Clip("RackChime");
            brushClip=Clip("PlushBrush");placeFollowupClip=Clip("ShelfPlaceFollowup");wrongRackClip=Clip("WrongRackWah");
            floorCompleteClip=Clip("GameComplete");buttonClip=Clip("ButtonRoundPop");searchClip=Clip("SearchPing");magnetClip=Clip("MagnetFlyInPops");
            cues=new PandaFeedbackCues(transform,pickClip,placeClip,placeFollowupClip,dropClip,rejectClip,wrongRackClip,
                completeClip,floorCompleteClip,brushClip,buttonClip,searchClip,magnetClip);
            hud=new PandaPlayerHud(transform,Interact,Cycle,Drop,Search,Magnet,StartRackRide,Settings,ToggleSound,ToggleHaptic,CloseSettings,TapFloor,UiTap);
            hud.OpenCatalogue=()=>CatalogueRequested?.Invoke();
            hud.OpenStore=()=>StoreRequested?.Invoke();
            hud.OpenRefill=kind=>RefillRequested?.Invoke(kind);
            hud.OpenCapacity=()=>CapacityRequested?.Invoke();
            hud.ToggleInventory=()=>{if(Stock!=null && rideRack<0)hud.ToggleList(Stock,world.Portrait,T,id=>{Stock.SelectHeld(id);OnInventoryChanged();});};
            if(Stock!=null)Stock.CashChanged+=hud.CashChanged;
            ReadControls();
            ready=true;hud.Root.SetActive(isActiveAndEnabled);
            RefreshHud(true);
        }
        AudioClip Clip(string name)=>Resources.Load<AudioClip>("CatPanda/ActionAudio/"+name);
        string T(string key)=>Translate?.Invoke(key)??key;
        void Play(AudioClip c,float volume=1f)
        {
            if(sound && isActiveAndEnabled)cues?.Play(c,volume);
        }
        void Tap()
        {
#if UNITY_ANDROID || UNITY_IOS
            if(haptic && isActiveAndEnabled)cues?.Tap();
#endif
        }
        void OnEnable(){if(ready){hud.Root.SetActive(true);hud.BlockPads(menuOpen);nextGuide=nextRefresh=0;}}
        void OnDisable()
        {
            if(!ready)return;
            EndRackRide();
            hud.Root.SetActive(false); world.Highlight(-1,-1,-1);world.SetSlotPreview(-1,-1,Pose.identity);
            hud.BlockPads(true);
            if(Cursor.lockState==CursorLockMode.Locked){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
            ClearVisuals();
            ResetPlacementView();
        }
        void OnDestroy(){if(hud!=null){if(Stock!=null)Stock.CashChanged-=hud.CashChanged;hud.Dispose();}}
#if UNITY_EDITOR
        public int EditorStockUnderAim()
        {
            ReadAim(view.ViewportPointToRay(new Vector3(.5f,.5f)),out _,out _,out int stock);
            return stock;
        }
        public void SetEditorView(Vector3 feet,Vector3 target)
        {
            transform.position=feet;
            ResetPlacementView();
            view.transform.localPosition=Vector3.up*EyeHeight;
            var angles=Quaternion.LookRotation(target-view.transform.position).eulerAngles;
            yaw=angles.y;pitch=Mathf.DeltaAngle(0,angles.x);
            transform.rotation=Quaternion.Euler(0,yaw,0);
            view.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Physics.SyncTransforms();
        }
#endif
        void OnApplicationFocus(bool active)
        {
            if(!active && ready)EndRackRide();
            if(ready)hud.BlockPads(!active||menuOpen||!isActiveAndEnabled);
        }
        void Update()
        {
            if(!ready)return;
            hud.FitSafe();
            if(Input.GetKeyDown(KeyCode.Escape) && (training==Lesson.None || menuOpen))
            {
                if(ExternalMenuOpen!=null && ExternalMenuOpen())return;
                if(menuOpen)CloseSettings();
                else if(Cursor.lockState==CursorLockMode.Locked){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
                else Settings();
            }
            if(menuOpen)return;
            if(training==Lesson.None && Input.GetKeyDown(KeyCode.I)&&CatalogueRequested!=null){CatalogueRequested();return;}
            if(rideRack>=0)MoveRackRide();
            else Move();
            ReadAim(view.ViewportPointToRay(new Vector3(.5f,.5f)),out int rack,out int toy,out aimingStock);
            if(toy>=0)lastHoverTime=Time.unscaledTime;
            if(toy<0 && rack<0 && aimingToy>=0 && Time.unscaledTime-lastHoverTime<.07f && IsLoose(aimingToy))toy=aimingToy;
            if(rack!=aimingRack && rack>=0 && ActiveItem()>=0)nextGuide=0;
            aimingToy=toy;aimingRack=rack;
            if(training==Lesson.Pick)GuideTutorialPick();
            if(training==Lesson.Place)GuideTutorialPlacement();
            UpdatePrimaryAction();
            if(searchVariant>=0 && Time.unscaledTime>=searchUntil)searchVariant=-1;
            if(Input.GetKeyDown(KeyCode.E) || (Cursor.lockState==CursorLockMode.Locked && Input.GetMouseButtonDown(0)))Interact();
            if(Input.GetKeyDown(KeyCode.Q))Drop();
            if(Input.GetKeyDown(KeyCode.R))Search();
            if(Input.GetKeyDown(KeyCode.F))Magnet();
            if(Input.GetKeyDown(KeyCode.Tab)||Mathf.Abs(Input.mouseScrollDelta.y)>.01f)Cycle();
            if(Time.unscaledTime>=nextGuide){UpdateGuide();nextGuide=Time.unscaledTime+.16f;}
            UpdateSlotPreview();
            world.Highlight(training==Lesson.Pick?lessonToy:aimingToy>=0?aimingToy:aimingStock,guideRack,searchVariant);
            if(Time.unscaledTime>=messageUntil)hud.Toast.text="";
            if(Time.unscaledTime>=nextRefresh){RefreshHud(false);nextRefresh=Time.unscaledTime+.12f;}
        }
        void ReadAim(out int rack,out int toy)
            =>ReadAim(view.ViewportPointToRay(new Vector3(.5f,.5f)),out rack,out toy);
        void ReadAim(Ray ray,out int rack,out int toy)=>ReadAim(ray,out rack,out toy,out _);
        void ReadAim(Ray ray,out int rack,out int toy,out int stock)
        {
            float reach=3.5f;
            int hits=Physics.RaycastNonAlloc(ray,obstacleHits,reach,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<hits;i++)if(!obstacleHits[i].transform.IsChildOf(transform))
                reach=Mathf.Min(reach,obstacleHits[i].distance+.025f);
            rack=world.AimRack(ray,reach,out float rackDistance);
            toy=world.AimToy(ray,rackDistance);
            stock=-1;
            if(rack<0 || toy>=0 || floor.InventoryCount>0 || floor.RackFilled(rack)==0)return;
            // Shelves have a single movement collider across their open bays. See into
            // the aimed bay, while other shelves, the room and foreground toys still occlude it.
            float stockReach=3.5f;
            for(int i=0;i<hits;i++)
            {
                var obstacle=obstacleHits[i];
                if(!obstacle.transform.IsChildOf(transform) && !world.IsRackBody(rack,obstacle.transform))
                    stockReach=Mathf.Min(stockReach,obstacle.distance);
            }
            stock=world.AimStock(ray,stockReach,rack);
        }
        void UpdateSlotPreview()
        {
            if(!menuOpen && placementFlight!=null && placementFlight.progress<.85f &&
               (ActiveItem()<0 || aimingRack==floor.ItemRack(placementFlight.id)))
            {
                var f=placementFlight;
                world.SetSlotPreview(f.id,floor.ItemRack(f.id),new Pose(f.target,f.to));
                return;
            }
            int held=HeldForRack(ActiveItem(),aimingRack);
            if(!menuOpen && aimingToy<0 && (lessonRack<0 || lessonRack==aimingRack) && floor.TryPlacementPose(held,aimingRack,out var pose))
            {
                world.SetSlotPreview(held,aimingRack,pose);
                hud.DimPin(guideRack==aimingRack);
            }
            else {world.SetSlotPreview(-1,-1,Pose.identity);hud.DimPin(false);}
        }
        void LateUpdate()
        {
            if(!ready)return;
            if(Stock!=null)hud.ShowCashChanges(Stock.SupplyBalance("Cash"));
            UpdatePlacementView();
            if(!menuOpen && guideRack>=0)UpdateRackMarker();
            UpdateVisuals();
        }
        void Move()
        {
            Vector2 axes=new Vector2(Input.GetAxisRaw("Horizontal"),Input.GetAxisRaw("Vertical"))+hud.WalkPad.Move;
            Vector2 look=hud.LookPad.ConsumeLook();
            if(Input.touchCount==0)
            {
                if(Input.GetMouseButton(1)||Cursor.lockState==CursorLockMode.Locked)
                    look+=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*2f;
                if(Input.GetMouseButtonDown(2)){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
            }
            if(!LessonWalk)axes=Vector2.zero;
            if(!LessonLook)look=Vector2.zero;
            if(axes.sqrMagnitude>.001f||look.sqrMagnitude>.001f)LastControlTime=Time.unscaledTime;
            look*=lookSpeed;
            if(placementView && look.sqrMagnitude>.0001f)
            {
                // Start manual look from the frame the player is actually seeing.
                var angles=view.transform.eulerAngles;
                yaw=angles.y;pitch=Mathf.DeltaAngle(0,angles.x);
                ResetPlacementView(true);
            }
            yaw+=look.x;pitch=Mathf.Clamp(pitch-look.y,-76f,78f);
            transform.rotation=Quaternion.Euler(0,yaw,0);
            if(!placementView)view.transform.localRotation=Quaternion.Euler(pitch,0,0);
            axes=Vector2.ClampMagnitude(axes,1);
            if(controller.isGrounded && gravity<0)gravity=-1.5f;
            gravity=Mathf.Max(-17f,gravity-21f*Time.deltaTime);
            Vector3 wanted=(transform.right*axes.x+transform.forward*axes.y)*(3.55f*moveSpeed)+Vector3.up*gravity;
            if(controller.enabled)
            {
                var from=transform.position;
                controller.Move(wanted*Time.deltaTime);
                var displacement=transform.position-from;displacement.y=0;
                UpdateHandRhythm(controller.isGrounded?displacement.magnitude:0,Time.deltaTime);
                float volume=world.WalkThrough(from,transform.position,Time.deltaTime);
                if(volume>0 && sound && Time.unscaledTime>=nextToyPress && UnityEngine.Random.value<.05f)
                {
                    Play(brushClip,volume);
                    nextToyPress=Time.unscaledTime+12f;
                }
            }
        }
        internal void Notify(string message)
        {
            ShowMessage(T(message));
        }
        void ShowMessage(string text)
        {
            hud.Toast.text=text;messageUntil=Time.unscaledTime+1.65f;
        }
        void Reject(string message,AudioClip cue=null){Notify(message);Play(cue?cue:rejectClip,.7f);}
        void Settings()
        {
            if(SettingsRequested!=null){SettingsRequested();return;}
            SetMenu(true);hud.SettingsPanel.SetActive(true);RefreshSettings();
        }
        public void SetMenu(bool open)
        {
            if(open)EndRackRide();
            menuOpen=open;hud.BlockPads(open);
            if(open)ResetPlacementView();
            if(open){hud.HideInventory();Cursor.lockState=CursorLockMode.None;Cursor.visible=true;world.Highlight(-1,-1,-1);world.SetSlotPreview(-1,-1,Pose.identity);hud.HideGuideMarker();hud.Direction.text=hud.SearchDirection.text="";}
            else nextGuide=0;
        }
        void CloseSettings(){hud.SettingsPanel.SetActive(false);SetMenu(false);RefreshHud(true);}
        void ToggleSound(){PlayerPrefs.SetInt("CatPanda.Sound",sound?0:1);PlayerPrefs.Save();RefreshPreferences();}
        void ToggleHaptic(){haptic=!haptic;PlayerPrefs.SetInt("CatPanda.Haptic",haptic?1:0);PlayerPrefs.Save();RefreshSettings();}
        void RefreshSettings()
        {
            hud.SettingsHeading.text=T("Settings");hud.CloseSetting.text=T("Close");
            hud.SoundSetting.text=T("Sound")+"  "+T(sound?"On":"Off");
            hud.HapticSetting.text=T("Haptics")+"  "+T(haptic?"On":"Off");
        }
    }
}

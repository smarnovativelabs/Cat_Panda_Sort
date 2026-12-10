using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CatPanda
{
    [DisallowMultipleComponent]
    public sealed partial class PandaPlayer : MonoBehaviour
    {
        public Func<string,string> Translate;
        public Action SettingsRequested;
        public Action CatalogueRequested;
        internal Action StoreRequested, CapacityRequested;
        internal void ShowTask(bool visible){if(hud!=null)hud.GoalCard.gameObject.SetActive(visible);}
        internal void UiTap(){Play(pickClip,.23f);}
        float lookSpeed=1f,moveSpeed=1f;
        internal void ReadControls()
        {
            lookSpeed=Mathf.Clamp(PlayerPrefs.GetFloat("CatPanda.LookSpeed",1),.5f,1.8f);
            moveSpeed=Mathf.Clamp(PlayerPrefs.GetFloat("CatPanda.MoveSpeed",1),.65f,1.5f);
        }
        internal Action<string> RefillRequested;
        internal float LastControlTime {get; private set;}
        internal bool ShowingMessage=>Time.unscaledTime<messageUntil;
        public int GuidedRack => guiding?guideRack:-1;
        internal PandaFloor Stock=>floor as PandaFloor;
        public Func<bool> ExternalMenuOpen;
        public void RefreshPreferences()
        {
            sound=PlayerPrefs.GetInt("CatPanda.Sound",1)!=0;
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
        int moveFinger=-1,lookFinger=-1;
        Vector2 moveOrigin,touchAxes;
        int aimingToy=-1,aimingRack=-1,searchVariant=-1,guideRack=-1;
        float searchUntil,nextGuide,lastHoverTime;
        bool guiding,ready,menuOpen;
        bool sound,haptic;
        PandaFeedbackCues cues;
        AudioClip pickClip,placeClip,dropClip,rejectClip,completeClip,brushClip;
        readonly RaycastHit[] obstacleHits=new RaycastHit[20];

        public void Begin(IPandaPlayerFloor state,PandaWorld renderer,Camera camera)
        {
            if(ready)return;
            floor=state;world=renderer;view=camera;controller=GetComponent<CharacterController>();
            if(!controller)controller=gameObject.AddComponent<CharacterController>();
            controller.height=1.78f; controller.radius=.30f; controller.center=new Vector3(0,.89f,0);
            controller.stepOffset=.24f;controller.minMoveDistance=0;
            yaw=transform.eulerAngles.y;pitch=Mathf.DeltaAngle(0,view.transform.localEulerAngles.x);
            sound=PlayerPrefs.GetInt("CatPanda.Sound",1)!=0;haptic=PlayerPrefs.GetInt("CatPanda.Haptic",1)!=0;
            pickClip=Clip("Pick");placeClip=Clip("Place");dropClip=Clip("Throw");rejectClip=Clip("Reject");completeClip=Clip("RackChime");
            brushClip=Clip("PlushBrush");
            cues=new PandaFeedbackCues(transform,pickClip,placeClip,dropClip,rejectClip,completeClip,brushClip);
            hud=new PandaPlayerHud(transform,Interact,Cycle,Drop,Search,Magnet,Guide,Settings,ToggleSound,ToggleHaptic,CloseSettings);
            hud.OpenCatalogue=()=>CatalogueRequested?.Invoke();
            hud.OpenStore=()=>StoreRequested?.Invoke();
            hud.OpenRefill=kind=>RefillRequested?.Invoke(kind);
            hud.OpenCapacity=()=>CapacityRequested?.Invoke();
            hud.ToggleInventory=()=>{if(Stock!=null)hud.ToggleList(Stock,world.Portrait,T,id=>{Stock.SelectHeld(id);OnInventoryChanged();});};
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
        void OnEnable(){if(ready){hud.Root.SetActive(true);nextRefresh=0;}}
        void OnDisable()
        {
            if(!ready)return;
            hud.Root.SetActive(false); world.Highlight(-1,-1,-1);world.SetSlotPreview(-1,-1,Pose.identity);
            lookFinger=moveFinger=-1;touchAxes=Vector2.zero;
            if(Cursor.lockState==CursorLockMode.Locked){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
            ClearVisuals();
        }
        void OnDestroy(){if(hud!=null)hud.Dispose();}
#if UNITY_EDITOR
        public void SetEditorView(Vector3 feet,Vector3 target)
        {
            transform.position=feet;
            view.transform.localPosition=new Vector3(0,1.55f,0);
            var angles=Quaternion.LookRotation(target-view.transform.position).eulerAngles;
            yaw=angles.y;pitch=Mathf.DeltaAngle(0,angles.x);
            transform.rotation=Quaternion.Euler(0,yaw,0);
            view.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Physics.SyncTransforms();
        }
#endif
        void OnApplicationFocus(bool active)
        {
            if(!active){touchAxes=Vector2.zero;moveFinger=lookFinger=-1;}
        }
        void Update()
        {
            if(!ready)return;
            hud.FitSafe();
            if(Input.GetKeyDown(KeyCode.Escape))
            {
                if(ExternalMenuOpen!=null && ExternalMenuOpen())return;
                if(menuOpen)CloseSettings();
                else if(Cursor.lockState==CursorLockMode.Locked){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
                else Settings();
            }
            if(menuOpen)return;
            if(Input.GetKeyDown(KeyCode.I)&&CatalogueRequested!=null){CatalogueRequested();return;}
            Move();
            ReadAim(out int rack,out int toy);
            if(toy>=0)lastHoverTime=Time.unscaledTime;
            if(toy<0 && rack<0 && aimingToy>=0 && Time.unscaledTime-lastHoverTime<.07f && IsLoose(aimingToy))toy=aimingToy;
            aimingToy=toy;aimingRack=rack;
            if(searchVariant>=0 && Time.unscaledTime>=searchUntil)searchVariant=-1;
            if(Input.GetKeyDown(KeyCode.E) || (Input.touchCount==0 && Input.GetMouseButtonDown(0) &&
                (Cursor.lockState==CursorLockMode.Locked || !PointerOnUi(-1))))Interact();
            if(Input.GetKeyDown(KeyCode.Q))Drop();
            if(Input.GetKeyDown(KeyCode.R))Search();
            if(Input.GetKeyDown(KeyCode.F))Magnet();
            if(Input.GetKeyDown(KeyCode.G))Guide();
            if(Input.GetKeyDown(KeyCode.Tab)||Mathf.Abs(Input.mouseScrollDelta.y)>.01f)Cycle();
            UpdateSlotPreview();
            if(Time.unscaledTime>=nextGuide){UpdateGuide();nextGuide=Time.unscaledTime+.16f;}
            else if(trackingPin && (ActiveItem()<0 || !ShowArrival(guideRack,ActiveItem())))
            {
                hud.HideGuideMarker();nextGuide=0;
            }
            world.Highlight(aimingToy,guideRack>=0?guideRack:aimingRack,searchVariant);
            if(Time.unscaledTime>=messageUntil)hud.Toast.text="";
            if(Time.unscaledTime>=nextRefresh){RefreshHud(false);nextRefresh=Time.unscaledTime+.12f;}
        }
        void ReadAim(out int rack,out int toy)
        {
            var ray=view.ViewportPointToRay(new Vector3(.5f,.5f));
            float reach=3.5f;
            int hits=Physics.RaycastNonAlloc(ray,obstacleHits,reach,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<hits;i++)if(!obstacleHits[i].transform.IsChildOf(transform))
                reach=Mathf.Min(reach,obstacleHits[i].distance+.025f);
            rack=world.AimRack(ray,reach,out float rackDistance);
            toy=world.AimToy(ray,rackDistance);
        }
        void UpdateSlotPreview()
        {
            int held=ActiveItem();
            if(!menuOpen && aimingToy<0 && floor.TryPlacementPose(held,aimingRack,out var pose))
            {
                world.SetSlotPreview(held,aimingRack,pose);
                hud.DimPin(guideRack==aimingRack);
            }
            else {world.SetSlotPreview(-1,-1,Pose.identity);hud.DimPin(false);}
        }
        void LateUpdate()
        {
            if(ready)UpdateVisuals();
        }
        static bool PointerOnUi(int id)
        {
            return EventSystem.current && (id<0?EventSystem.current.IsPointerOverGameObject():EventSystem.current.IsPointerOverGameObject(id));
        }
        void Move()
        {
            Vector2 axes=new Vector2(Input.GetAxisRaw("Horizontal"),Input.GetAxisRaw("Vertical"));
            Vector2 look=Vector2.zero;
            if(Input.touchCount>0)
            {
                for(int i=0;i<Input.touchCount;i++)
                {
                    var t=Input.GetTouch(i);
                    if(t.phase==TouchPhase.Began && !PointerOnUi(t.fingerId))
                    {
                        if(t.position.x<Screen.width*.38f && moveFinger<0){moveFinger=t.fingerId;moveOrigin=t.position;}
                        else if(lookFinger<0)lookFinger=t.fingerId;
                    }
                    if(t.phase==TouchPhase.Ended || t.phase==TouchPhase.Canceled)
                    {
                        if(t.fingerId==moveFinger){moveFinger=-1;touchAxes=Vector2.zero;}
                        if(t.fingerId==lookFinger)lookFinger=-1;
                        continue;
                    }
                    if(t.fingerId==moveFinger)touchAxes=Vector2.ClampMagnitude((t.position-moveOrigin)/Mathf.Max(40f,Screen.height*.12f),1);
                    if(t.fingerId==lookFinger)look+=t.deltaPosition*(100f/Mathf.Max(240,Screen.height));
                }
                axes+=touchAxes;
            }
            else
            {
                touchAxes=Vector2.zero;moveFinger=lookFinger=-1;
                if(Input.GetMouseButton(1) || Cursor.lockState==CursorLockMode.Locked)
                    look=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*2f;
                if(Input.GetMouseButtonDown(2)){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
            }
            hud.Thumb.anchoredPosition=touchAxes*29f;
            if(axes.sqrMagnitude>.001f||look.sqrMagnitude>.001f)LastControlTime=Time.unscaledTime;
            look*=lookSpeed;
            yaw+=look.x;pitch=Mathf.Clamp(pitch-look.y,-76f,78f);
            transform.rotation=Quaternion.Euler(0,yaw,0);view.transform.localRotation=Quaternion.Euler(pitch,0,0);
            axes=Vector2.ClampMagnitude(axes,1);
            if(controller.isGrounded && gravity<0)gravity=-1.5f;
            gravity=Mathf.Max(-17f,gravity-21f*Time.deltaTime);
            Vector3 wanted=(transform.right*axes.x+transform.forward*axes.y)*(3.55f*moveSpeed)+Vector3.up*gravity;
            if(controller.enabled)
            {
                var from=transform.position;
                controller.Move(wanted*Time.deltaTime);
                float volume=world.WalkThrough(from,transform.position,Time.deltaTime);
                if(volume>0)Play(brushClip,volume);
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
        void Reject(string message){Notify(message);Play(rejectClip,.42f);}
        void Settings()
        {
            if(SettingsRequested!=null){SettingsRequested();return;}
            SetMenu(true);hud.SettingsPanel.SetActive(true);RefreshSettings();
        }
        public void SetMenu(bool open)
        {
            menuOpen=open;touchAxes=Vector2.zero;moveFinger=lookFinger=-1;
            if(open){hud.HideInventory();Cursor.lockState=CursorLockMode.None;Cursor.visible=true;world.Highlight(-1,-1,-1);world.SetSlotPreview(-1,-1,Pose.identity);hud.HideGuideMarker();hud.Direction.text="";}
            else nextGuide=0;
        }
        void CloseSettings(){hud.SettingsPanel.SetActive(false);SetMenu(false);RefreshHud(true);}
        void ToggleSound(){sound=!sound;PlayerPrefs.SetInt("CatPanda.Sound",sound?1:0);PlayerPrefs.Save();RefreshSettings();}
        void ToggleHaptic(){haptic=!haptic;PlayerPrefs.SetInt("CatPanda.Haptic",haptic?1:0);PlayerPrefs.Save();RefreshSettings();}
        void RefreshSettings()
        {
            hud.SettingsHeading.text=T("Settings");hud.CloseSetting.text=T("Close");
            hud.SoundSetting.text=T("Sound")+"  "+T(sound?"On":"Off");
            hud.HapticSetting.text=T("Haptics")+"  "+T(haptic?"On":"Off");
        }
    }
}

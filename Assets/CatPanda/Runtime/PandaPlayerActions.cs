using System.Collections.Generic;
using UnityEngine;

namespace CatPanda
{
    public enum PandaPlacement { Allowed, Unavailable, Full, WrongType, FinishRack, Limit, WrongProfile }
    public readonly struct PandaMagnetPickup
    {
        public readonly int id;
        public readonly Vector3 center;
        public readonly Quaternion rotation;
        public PandaMagnetPickup(int id,Vector3 center,Quaternion rotation)
        {this.id=id;this.center=center;this.rotation=rotation;}
    }

    // Mutations are authoritative before any visual starts. Visual callbacks never award currency or move inventory.
    public interface IPandaPlayerFloor : IPandaWorldFloor
    {
        int PlacedCount { get; }
        int InventoryCapacity { get; }
        int InventoryCount { get; }
        int SelectedId { get; }
        bool CanPlace(int id,int rack);
        PandaPlacement Placement(int id,int rack);
        bool TryPlacementPose(int id,int rack,out Pose pose);
        bool Pick(int id);
        bool Place(int id,int rack,out bool rackComplete);
        bool Drop(int id,Vector3 center,Quaternion orientation);
        void CycleHeld();
        int ChooseRack(int heldId,Vector3 player);
        int ItemRack(int id);
        int NearestLoose(int variant,Vector3 origin);
        int BoosterVariant(int aimedRack);
        bool UseSearch(int variant,int aimedRack=-1);
        // Fill results with world-space origins; debit exactly once after a nonempty successful batch.
        bool UseMagnet(int variant,List<PandaMagnetPickup> results,int aimedRack=-1);
    }

    public sealed partial class PandaPlayer
    {
        readonly List<PandaMagnetPickup> catches=new List<PandaMagnetPickup>(16);
        int lastId=int.MinValue,lastInventory=-1,lastPlaced=-1,lastCapacity=-1,lastTotal=-1;
        int lastSearchSeconds=-2,lastToy=int.MinValue,lastRack=int.MinValue,lastSelected=int.MinValue;
        bool lastGuiding;
        PandaPlacement lastPlacement;
        int nearestSearch=-1;
        int lastCash=-1;
        int lastSearchBalance=-1,lastMagnetBalance=-1;
        PandaRackRoutes rackRoutes;
        bool trackingPin;

        int ActiveItem()=>floor.SelectedId;
        int Variant(int id)=>floor.ToyType(id);
        bool IsLoose(int id)=>id>=0&&floor.ToyState(id)==PandaDisplayState.Loose;
        Vector3 SlotFacing(int id)
        {
            int rack=floor.ItemRack(id);
            return rack<0?Vector3.zero:floor.RackRotation(rack)*Vector3.forward;
        }
        void Interact()
        {
            if(!ready||menuOpen||!isActiveAndEnabled)return;
            int id=ActiveItem();
            if(aimingRack>=0 && id>=0 && aimingToy<0)
            {
                Place(id,aimingRack);
                return;
            }
            if(aimingToy<0){Reject(id<0?"Aim at a toy":"Aim at a toy or rack");return;}
            if(floor.InventoryCount>=floor.InventoryCapacity){Reject("Inventory full");return;}
            int picked=aimingToy;var start=world.ToyCenter(picked);var from=floor.DisplayRotation(picked);
            if(!floor.Pick(picked)){Reject("Toy unavailable");return;}
            int type=Variant(picked);StartFlight(picked,type,FlightKind.Pick,start,from,1.5f,Vector3.zero,Quaternion.identity,1);
            aimingToy=-1;Play(pickClip,.65f);Feedback?.Invoke("pick",type,1);OnInventoryChanged();
        }
        void Place(int id,int rack)
        {
            var placement=floor.Placement(id,rack);
            if(placement!=PandaPlacement.Allowed)
            {
                if(placement==PandaPlacement.Limit||placement==PandaPlacement.FinishRack||placement==PandaPlacement.WrongProfile)
                {
                    guiding=true;UpdateGuide();RefreshHud(true);
                }
                Reject(PlacementMessage(placement));return;
            }
            bool newBinding=floor.RackType(rack)<0;
            int type=Variant(id);HandPose(type,out var start,out var from,out float scale);
            if(!floor.Place(id,rack,out bool completed)){Reject("Rack unavailable");return;}
            StartFlight(id,type,FlightKind.Place,start,from,scale,world.ToyCenter(id),floor.DisplayRotation(id),1,0,completed);
            Feedback?.Invoke("place",type,1);
            if(newBinding)Feedback?.Invoke("rack_assigned",type,rack);
            if(completed){Notify("Rack complete");Feedback?.Invoke("rack_complete",type,rack);}
            if(Stock!=null && Stock.LastGoalBonus>0)
            {
                string milestone=Stock.LastMilestone;
                string label=milestone=="first_category"?"First category complete":milestone=="half_floor"?"50%":
                    milestone=="floor_complete"?"Floor complete":milestone=="first_ten"?"First 10 toys":
                    completed?"Rack complete!":"Sorting goal complete!";
                ShowMessage(T(label)+"  +"+Stock.LastGoalBonus+" "+T("Cash"));
                if(milestone!=null)Feedback?.Invoke("sorting_milestone",type,Stock.PlacedCount);
            }
            if(floor.PlacedCount==floor.ToyCount)Feedback?.Invoke("floor_complete",type,floor.PlacedCount);
            OnInventoryChanged();
        }
        static string PlacementMessage(PandaPlacement placement)
        {
            switch(placement)
            {
                case PandaPlacement.Allowed:return "Place here";
                case PandaPlacement.Full:return "Rack full";
                case PandaPlacement.Limit:return "Rack limit reached";
                case PandaPlacement.FinishRack:return "Fill its rack first";
                case PandaPlacement.WrongProfile:return "Use a matching rack";
                default:return "Wrong rack";
            }
        }
        void Cycle()
        {
            if(!ready||menuOpen||!isActiveAndEnabled)return;
            floor.CycleHeld();OnInventoryChanged();
        }
        void Drop()
        {
            if(!ready||menuOpen||!isActiveAndEnabled)return;
            int id=ActiveItem();if(id<0){Reject("Pick a toy first");return;}
            int type=Variant(id);HandPose(type,out var start,out var from,out float scale);
            var flat=Vector3.ProjectOnPlane(view.transform.forward,Vector3.up).normalized;
            var dim=Dimensions(type)*1.5f;
            Quaternion orientation=Quaternion.Euler(0,yaw+180f,0);
            Vector3 probe=transform.position+flat*.95f;
            bool found=world.TryDropPoint(probe,dim,orientation,out var end);
            for(int ring=1;!found && ring<=4;ring++)
            {
                int samples=ring*6;
                for(int n=0;!found && n<samples;n++)
                {
                    float angle=n*(2*Mathf.PI/samples);
                    var candidate=probe+(flat*Mathf.Cos(angle)+Vector3.Cross(Vector3.up,flat)*Mathf.Sin(angle))*(ring*.17f);
                    if(Vector3.Dot(candidate-transform.position,flat)<.55f)continue;
                    found=world.TryDropPoint(candidate,dim,orientation,out end);
                }
            }
            if(!found){Reject("No room to drop");return;}
            var path=end-start;float len=path.magnitude;
            if(len>.05f)
            {
                int hits=Physics.SphereCastNonAlloc(start,Mathf.Min(.10f,dim.x*.28f),path/len,obstacleHits,
                    Mathf.Max(0,len-.14f),~0,QueryTriggerInteraction.Ignore);
                for(int i=0;i<hits;i++)if(!obstacleHits[i].transform.IsChildOf(transform)){Reject("No room to drop");return;}
            }
            if(!floor.Drop(id,end,orientation)){Reject("No room to drop");return;}
            StartFlight(id,type,FlightKind.Drop,start,from,scale,end,orientation,1.5f);
            Feedback?.Invoke("drop",type,1);OnInventoryChanged();
        }
        bool TryBoosterTarget(out int type,out int rack)
        {
            rack=-1;
            if(floor.InventoryCount==0)
            {
                ReadAim(out rack,out int toy);
                if(toy>=0)rack=-1;
            }
            type=floor.BoosterVariant(rack);
            if(type>=0)return true;
            Reject("Aim at a stocked rack");return false;
        }
        void Search()
        {
            if(!ready||menuOpen||!isActiveAndEnabled)return;
            if(searchVariant>=0 && Time.unscaledTime<searchUntil){Notify("Search already active");return;}
            if(!TryBoosterTarget(out int type,out int rack))return;
            if(floor.NearestLoose(type,transform.position)<0){Reject("No loose matches");return;}
            if(!floor.UseSearch(type,rack)){Reject("Search unavailable");return;}
            searchVariant=type;searchUntil=Time.unscaledTime+30f;nextGuide=0;
            Feedback?.Invoke("search",type,1);Play(pickClip,.35f);RefreshHud(true);
        }
        void Magnet()
        {
            if(!ready||menuOpen||!isActiveAndEnabled)return;
            if(!TryBoosterTarget(out int type,out int rack))return;
            if(floor.InventoryCount>=floor.InventoryCapacity){Reject("Inventory full");return;}
            catches.Clear();
            if(!floor.UseMagnet(type,catches,rack)||catches.Count==0){Reject("No available matches");return;}
            int shown=0;
            foreach(var item in catches)
            {
                var screen=view.WorldToViewportPoint(item.center);
                if(screen.z<=view.nearClipPlane||screen.x<-.15f||screen.x>1.15f||screen.y<-.15f||screen.y>1.15f)continue;
                StartFlight(item.id,type,FlightKind.Magnet,item.center,item.rotation,1.5f,Vector3.zero,Quaternion.identity,1,shown*.055f);
                if(++shown==6)break;
            }
            ShowMessage("+"+catches.Count+"  "+T(floor.DisplayName(type)));Play(pickClip,.75f);Tap();
            Feedback?.Invoke("magnet",type,catches.Count);OnInventoryChanged();
        }
        void Guide()
        {
            if(!ready||menuOpen||!isActiveAndEnabled)return;
            int id=ActiveItem();if(id<0){Reject("Pick a toy first");return;}
            guiding=!guiding;nextGuide=0;UpdateGuide();RefreshHud(true);
            if(guiding)Feedback?.Invoke("guide",Variant(id),1);
        }
        void UpdateGuide()
        {
            int active=ActiveItem();
            if(active<0)guiding=false;
            guideRack=-1;trackingPin=false;
            nearestSearch=searchVariant>=0?floor.NearestLoose(searchVariant,transform.position):-1;
            if(searchVariant>=0 && nearestSearch<0)searchVariant=-1;
            if(guiding && ShowRackRoute(active))return;
            hud.HideGuideMarker();
            if(nearestSearch>=0)ShowBearing(world.ToyCenter(nearestSearch),T(floor.DisplayName(searchVariant)));
            else hud.Direction.text="";
        }
        bool ShowRackRoute(int active)
        {
            if(aimingToy<0 && floor.CanPlace(active,aimingRack))
            {
                guideRack=aimingRack;
                if(!ShowArrival(aimingRack,active)){hud.HideGuideMarker();hud.Direction.text="";}
                return true;
            }
            if(rackRoutes==null)
            {
                var mask=Resources.Load<TextAsset>("CatPanda/Floor1Guide");
                if(!mask)return false;
                rackRoutes=new PandaRackRoutes(mask.bytes);
            }
            rackRoutes.Prepare(floor,active);
            var player=transform.position;
            if(!rackRoutes.TryWaypoint(player,out var rack,out var step,out float left,out bool arrived))return false;
            var delta=step-player;delta.y=0;
            if(delta.sqrMagnitude>.04f)
            {
                int n=Physics.SphereCastNonAlloc(player+Vector3.up*.85f,.22f,delta.normalized,
                    obstacleHits,delta.magnitude,~0,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n;i++)if(!obstacleHits[i].transform.IsChildOf(transform))return false;
            }
            guideRack=rack;
            var sign=world.RackPosition(rack);
            if(arrived && ShowArrival(rack,active))return true;
            if(arrived){delta=sign-player;delta.y=0;}
            float angle=Vector3.SignedAngle(transform.forward,delta,Vector3.up);
            hud.GuideMarker(new Vector2(.5f,.74f),90-angle,false,world.Portrait(Variant(active)));
            string label=arrived?T("Rack"):T("Rack")+"   "+Mathf.CeilToInt(left)+" m";
            if(hud.Direction.text!=label)hud.Direction.text=label;
            return true;
        }
        bool ShowArrival(int rack,int active)
        {
            if(!VisiblePin(world.RackPinTip(rack,view.transform.position),out var anchor))return false;
            guideRack=rack;trackingPin=true;
            hud.GuideMarker(anchor,0,true,world.Portrait(Variant(active)));
            hud.Direction.text="";
            return true;
        }
        bool VisiblePin(Vector3 point,out Vector2 anchor)
        {
            var screen=view.WorldToScreenPoint(point);
            var safe=Screen.safeArea;
            anchor=new Vector2((screen.x-safe.xMin)/Mathf.Max(1,safe.width),(screen.y-safe.yMin)/Mathf.Max(1,safe.height));
            return screen.z>0 && anchor.x>.05f && anchor.x<.95f && anchor.y>.08f && anchor.y<.92f;
        }
        void ShowBearing(Vector3 target,string label)
        {
            var delta=target-transform.position;delta.y=0;
            float angle=Vector3.SignedAngle(transform.forward,delta,Vector3.up);
            string arrow=Mathf.Abs(angle)<16?"↑":Mathf.Abs(angle)>150?"↓":angle<0?"←":"→";
            string text=arrow+"   "+label+"   "+Mathf.RoundToInt(delta.magnitude)+" m";
            if(hud.Direction.text!=text)hud.Direction.text=text;
        }
        void OnInventoryChanged()
        {
            hud.HideInventory();nextGuide=nextRefresh=0;UpdateGuide();UpdateSlotPreview();RefreshHud(true);
        }
        void RefreshHud(bool force)
        {
            int id=ActiveItem();
            if(force)
            {
                hud.Search.text=T("Search");hud.Guide.text=T("Rack Guide");hud.Drop.text=T("Drop");
                hud.Magnet.text=T("Magnet");hud.Settings.text=T("PAUSE");hud.Items.text=T("ALL ITEMS");
                hud.Store.text=T("Store");
                hud.Hint.text=Input.touchSupported?"":T("WASD · move")+"\n"+T("Right drag · look");
            }
            if(force||lastId!=id||lastInventory!=floor.InventoryCount||lastCapacity!=floor.InventoryCapacity)
            {
                string name=id>=0?T(floor.DisplayName(Variant(id))):T("Empty hands");
                hud.Inventory.text=name;
                hud.Collected.text=T("Collected Items")+"   "+floor.InventoryCount+" / "+floor.InventoryCapacity;
                hud.SelectedCard.gameObject.SetActive(id>=0);hud.DropControl.gameObject.SetActive(id>=0);hud.GuideControl.gameObject.SetActive(id>=0);
                hud.Portrait.sprite=id>=0?world.Portrait(Variant(id)):null;hud.Portrait.enabled=hud.Portrait.sprite;
                lastId=id;lastInventory=floor.InventoryCount;lastCapacity=floor.InventoryCapacity;
            }
            if(force||lastPlaced!=floor.PlacedCount||lastTotal!=floor.ToyCount)
            {
                hud.Progress.text=T("SORTED")+"   "+floor.PlacedCount.ToString("N0")+" / "+floor.ToyCount.ToString("N0");
                float progress=floor.ToyCount==0?0:(float)floor.PlacedCount/floor.ToyCount;
                hud.PlaceFill.rectTransform.anchorMax=new Vector2(progress,1);
                int goal=floor.PlacedCount%PandaFloor.ShortGoalSize;
                bool finished=floor.PlacedCount==floor.ToyCount;
                hud.Goal.text=finished?T("SHORT GOALS COMPLETE"):T("SHORT GOAL")+"  "+goal+" / "+PandaFloor.ShortGoalSize;
                hud.GoalFill.rectTransform.anchorMax=new Vector2(finished?1:(float)goal/PandaFloor.ShortGoalSize,1);
                hud.Empty.text=floor.ToyCount>0&&floor.PlacedCount==floor.ToyCount?T("Floor complete"):"";
                lastPlaced=floor.PlacedCount;lastTotal=floor.ToyCount;
            }
            if(Stock!=null)
            {
                int cash=Stock.SupplyBalance("Cash");
                if(force||cash!=lastCash)
                {
                    hud.Wallet.text=cash.ToString("N0");
                    if(lastCash>=0 && cash>lastCash)PandaSkin.Pulse(hud.Wallet.rectTransform);
                    lastCash=cash;
                }
                int searches=Stock.SupplyBalance("Search"),magnets=Stock.SupplyBalance("Magnet");
                if(force||searches!=lastSearchBalance)hud.SearchBalance.text=searches+" +";
                if(force||magnets!=lastMagnetBalance)hud.MagnetBalance.text=magnets+" +";
                lastSearchBalance=searches;lastMagnetBalance=magnets;
            }
            var placement=floor.Placement(id,aimingRack);
            if(force||lastToy!=aimingToy||lastRack!=aimingRack||lastSelected!=id||lastPlacement!=placement)
            {
                bool placing=id>=0&&aimingRack>=0&&aimingToy<0;
                hud.Primary.text=T(placing?"Place":"Pick");
                hud.Target.text=placing?(placement==PandaPlacement.Allowed?"":T(PlacementMessage(placement))):
                    aimingToy>=0?T(floor.DisplayName(Variant(aimingToy))):"";
                lastToy=aimingToy;lastRack=aimingRack;lastSelected=id;lastPlacement=placement;
            }
            int left=searchVariant<0?-1:Mathf.CeilToInt(searchUntil-Time.unscaledTime);
            if(force||left!=lastSearchSeconds){hud.Search.text=T("Search")+(left>=0?"  "+left+"s":"");lastSearchSeconds=left;}
            if(force||guiding!=lastGuiding){hud.Guide.text=T(guiding?"Hide Guide":"Rack Guide");lastGuiding=guiding;}
        }
    }
}

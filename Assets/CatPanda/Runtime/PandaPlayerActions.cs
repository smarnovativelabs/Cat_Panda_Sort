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
        bool CanReturnToPickup(int id);
        bool Drop(int id,Vector3 center,Quaternion orientation,int support=-1);
        void CycleHeld();
        int ChooseRack(int heldId,Vector3 player);
        int NearestLoose(int variant,Vector3 origin);
        int BoosterVariant(int aimedRack);
        int SupplyBalance(string kind);
        bool UseSearch(int variant,int aimedRack=-1);
        // Fill results with world-space origins; debit exactly once after a nonempty successful batch.
        bool UseMagnet(int variant,List<PandaMagnetPickup> results,int aimedRack=-1);
    }

    public sealed partial class PandaPlayer
    {
        readonly List<PandaMagnetPickup> catches=new List<PandaMagnetPickup>(16);
        int lastId=int.MinValue,lastInventory=-1,lastPlaced=-1,lastCapacity=-1,lastTotal=-1;
        int lastSearchSeconds=-2,lastToy=int.MinValue,lastRack=int.MinValue,lastSelected=int.MinValue;
        bool showingPlace;
        PandaPlacement lastPlacement;
        int nearestSearch=-1;
        int lastCash=-1;
        int lastSearchBalance=-1,lastMagnetBalance=-1;
        PandaRackRoutes rackRoutes;
        readonly Plane[] guidePlanes=new Plane[6];
        string rackCaption;

        readonly List<int> nearbyLoose=new List<int>(256);
        int ActiveItem()=>floor.SelectedId;
        int Variant(int id)=>floor.ToyType(id);
        bool IsLoose(int id)=>id>=0&&floor.ToyState(id)==PandaDisplayState.Loose;
        Vector3 SlotFacing(int id)
        {
            int rack=floor.ItemRack(id);
            return rack<0?Vector3.zero:floor.RackRotation(rack)*Vector3.forward;
        }
        void TapFloor(Vector2 point)
        {
            if(!ready||rideRack>=0||menuOpen||!isActiveAndEnabled||training!=Lesson.None)return;
            ReadAim(view.ScreenPointToRay(point),out int rack,out int toy);
            ReadAim(out int aimed,out int nearer);
            if(toy<0 && rack>=0 && rack==aimed && nearer<0 && floor.CanPlace(HeldForRack(ActiveItem(),rack),rack))
            {
                InteractWith(rack,-1);
                return;
            }
            // A direct tap on a highlighted match takes priority over the crosshair.
            int picked=toy>=0 && Variant(toy)==searchVariant?toy:nearer>=0?nearer:toy;
            if(picked>=0)InteractWith(-1,picked);
        }
        void Interact()
        {
            ReadAim(out int rack,out int toy);
            InteractWith(rack,toy);
        }
        void InteractWith(int rack,int toy)
        {
            if(!ready||rideRack>=0||menuOpen||!isActiveAndEnabled)return;
            if(training!=Lesson.None && !LessonReady)return;
            if(training!=Lesson.None && !(training==Lesson.Pick && toy>=0 && toy==lessonToy) &&
               !(training==Lesson.Place && rack>=0 && rack==lessonRack && toy<0))return;
            int id=ActiveItem();
            if(rack>=0 && id>=0 && toy<0)
            {
                Place(id,rack);
                return;
            }
            if(toy<0){Reject(id<0?"Aim at a toy":"Aim at a toy or rack");return;}
            if(floor.InventoryCount>=floor.InventoryCapacity){Reject("Inventory full");return;}
            int picked=toy;var start=world.ToyCenter(picked);var from=floor.DisplayRotation(picked);
            float pickupScale=world.PickupScale(picked);
            if(!floor.Pick(picked)){Reject("Toy unavailable");return;}
            int type=Variant(picked);StartFlight(picked,type,FlightKind.Pick,start,from,pickupScale,Vector3.zero,Quaternion.identity,1);
            aimingToy=-1;Play(pickClip,.65f);Feedback?.Invoke("pick",type,1);OnInventoryChanged();
        }
        void Place(int id,int rack)
        {
            id=HeldForRack(id,rack);
            var placement=floor.Placement(id,rack);
            if(placement!=PandaPlacement.Allowed)
            {
                if(placement==PandaPlacement.Limit||placement==PandaPlacement.FinishRack||placement==PandaPlacement.WrongProfile)
                {
                    UpdateGuide();RefreshHud(true);
                }
                bool wrongRack=placement==PandaPlacement.WrongType||placement==PandaPlacement.WrongProfile||placement==PandaPlacement.FinishRack;
                Reject(PlacementMessage(placement),wrongRack?wrongRackClip:rejectClip);return;
            }
            bool newBinding=floor.RackType(rack)<0;
            int index=0;
            void Present(int placed,bool completed,int matching)
            {
                float interval=Mathf.Min(.14f,1.5f/Mathf.Max(1,matching-1));
                // A nearly full shelf can take only one toy even if the hand has several matches.
                bool single=index==0 && (matching==1 || completed);
                ShowPlacement(placed,rack,index*interval,newBinding && index==0,completed,single);
                index++;
            }
            if(Stock!=null)Stock.PlaceMatching(id,rack,Present);
            else if(floor.Place(id,rack,out bool completed))Present(id,completed,1);
            else {Reject("Rack unavailable");return;}
            OnInventoryChanged();
        }
        int HeldForRack(int selected,int rack)
        {
            if(Stock==null || rack<0 || selected<0)return selected;
            int type=floor.RackType(rack);
            if(type<0 || Variant(selected)==type)return selected;
            for(int i=floor.InventoryCount-1;i>=0;i--)
            {
                int held=Stock.HeldAt(i);
                if(Variant(held)==type)return held;
            }
            return selected;
        }
        void ShowPlacement(int id,int rack,float delay,bool newBinding,bool completed,bool single)
        {
            int type=Variant(id);HandPose(type,out var start,out var from,out float scale);
            StartFlight(id,type,FlightKind.Place,start,from,scale,world.ToyCenter(id),floor.DisplayRotation(id),
                floor.RackScale(id,rack),delay,completed,singlePlacement:single);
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
            if(!ready||rideRack>=0||menuOpen||!isActiveAndEnabled||training!=Lesson.None)return;
            floor.CycleHeld();OnInventoryChanged();
        }
        void Drop()
        {
            if(!ready||rideRack>=0||menuOpen||!isActiveAndEnabled||!AllowsLesson(Lesson.Place))return;
            int id=ActiveItem();if(id<0){Reject("Pick a toy first");return;}
            int type=Variant(id);HandPose(type,out var start,out var from,out float scale);
            if(!TryThrow(id,start,from,out var path,out var landing,out int support) ||
               !floor.Drop(id,landing.position,landing.rotation,support))
            {Reject("No room to drop");return;}
            StartFlight(id,type,FlightKind.Drop,path[0],from,scale,landing.position,landing.rotation,1.5f,dropPath:path);
            aimingToy=-1;Feedback?.Invoke("drop",type,1);
            if(training==Lesson.Pick)lessonToy=id;
            OnInventoryChanged();
        }
        bool TryBoosterTarget(out int type,out int rack)
        {
            rack=-1;
            if(floor.InventoryCount==0)
            {
                ReadAim(view.ViewportPointToRay(new Vector3(.5f,.5f)),out rack,out int toy,out int stock);
                if(stock>=0)rack=floor.ItemRack(stock);
                if(toy>=0)rack=-1;
            }
            type=floor.BoosterVariant(rack);
            if(type>=0)return true;
            Reject("Aim at a stocked rack");return false;
        }
        void Search()
        {
            if(!ready||rideRack>=0||menuOpen||!isActiveAndEnabled||training!=Lesson.None)return;
            if(floor.SupplyBalance("Search")<=0){Notify("No Searches left!");PandaSkin.Pulse(hud.SearchRefill,1.16f);return;}
            if(searchVariant>=0 && Time.unscaledTime<searchUntil){Notify("Search already active");return;}
            if(!TryBoosterTarget(out int type,out int rack))return;
            if(floor.NearestLoose(type,transform.position)<0){Reject("No loose matches");return;}
            if(!floor.UseSearch(type,rack)){Reject("Search unavailable");return;}
            searchVariant=type;searchUntil=Time.unscaledTime+30f;nextGuide=0;
            Feedback?.Invoke("search",type,1);Play(searchClip,.72f);RefreshHud(true);
        }
        void Magnet()
        {
            if(!ready||rideRack>=0||menuOpen||!isActiveAndEnabled||training!=Lesson.None)return;
            if(floor.SupplyBalance("Magnet")<=0){Notify("No Magnets left!");PandaSkin.Pulse(hud.MagnetRefill,1.16f);return;}
            if(!TryBoosterTarget(out int type,out int rack))return;
            if(floor.InventoryCount>=floor.InventoryCapacity){Reject("Inventory full");return;}
            if(floor.NearestLoose(type,transform.position)<0){Reject("No loose matches");return;}
            catches.Clear();
            if(!floor.UseMagnet(type,catches,rack)||catches.Count==0){Reject("No available matches");return;}
            foreach(var item in catches)StopFlight(item.id);
            int shown=0;
            foreach(var item in catches)
            {
                // Keep a source bearing for every catch, even behind shelves or behind the camera.
                StartFlight(item.id,type,FlightKind.Magnet,item.center,item.rotation,1.5f,Vector3.zero,Quaternion.identity,1,shown*.095f);
                if(++shown==6)break;
            }
            ShowMessage("+"+catches.Count+"  "+T(floor.DisplayName(type)));Play(magnetClip,.8f);Tap();
            Feedback?.Invoke("magnet",type,catches.Count);OnInventoryChanged();
        }
        void UpdateGuide()
        {
            int active=ActiveItem();
            guideRack=-1;
            nearestSearch=searchVariant>=0?floor.NearestLoose(searchVariant,transform.position):-1;
            if(searchVariant>=0 && nearestSearch<0)searchVariant=-1;
            if(active>=0 && SelectGuideRack(active))
            {
                UpdateRackMarker();
                if(nearestSearch>=0 && rideRack<0)ShowBearing(world.ToyCenter(nearestSearch),T("Search")+" · "+T(floor.DisplayName(searchVariant)),true);
                else hud.SearchDirection.text="";
                return;
            }
            hud.SearchDirection.text="";
            hud.HideGuideMarker();
            if(training==Lesson.Pick && lessonToy>=0 && !LessonReady){ShowBearing(world.ToyCenter(lessonToy),T(floor.DisplayName(Variant(lessonToy))));return;}
            if(nearestSearch>=0)ShowBearing(world.ToyCenter(nearestSearch),T(floor.DisplayName(searchVariant)));
            else hud.Direction.text="";
        }
        bool SelectGuideRack(int active)
        {
            rackCaption=T("Rack");
            int fixedRack=rideRack>=0?rideRack:lessonRack;
            if(fixedRack<0 && aimingToy<0 && floor.CanPlace(active,aimingRack))
            {
                guideRack=aimingRack;
                return true;
            }
            int target=fixedRack>=0?fixedRack:floor.ChooseRack(active,transform.position);
            if(!floor.CanPlace(active,target))return false;
            guideRack=target;
            // The grid chooses a reachable destination and walking distance. The HUD
            // always points at that rack, even when the next turn goes the other way.
            if(!RackInReach(target) && PrepareRackRoute(active,fixedRack) &&
                rackRoutes.TryWaypoint(transform.position,out int rack,out _,out float left,out bool arrived))
            {
                guideRack=rack;
                if(!arrived)rackCaption+="   "+Mathf.CeilToInt(left)+" m";
            }
            return true;
        }
        bool PrepareRackRoute(int active,int target)
        {
            if(rackRoutes==null)
            {
                var mask=Resources.Load<TextAsset>("CatPanda/Floor1Guide");
                if(!mask)return false;
                rackRoutes=new PandaRackRoutes(mask.bytes);
            }
            rackRoutes.Prepare(floor,active,target);
            return true;
        }
        bool RackInReach(int rack)
        {
            var center=world.GetRackBounds(rack).center;
            var delta=center-view.transform.position;
            if(delta.sqrMagnitude>3.5f*3.5f)return false;
            if(!floor.IsIslandBin(rack) && Vector3.Dot(transform.position-center,floor.RackRotation(rack)*Vector3.forward)<0)return false;
            var ray=new Ray(view.transform.position,delta.normalized);
            ReadAim(ray,out int hit,out int toy);
            return hit==rack && toy<0;
        }
        void UpdateRackMarker()
        {
            int active=ActiveItem();
            if(guideRack<0 || active<0)return;
            var bounds=world.GetRackBounds(guideRack);
            var eye=view.transform.position;
            // Frustum visibility deliberately ignores walls, other shelves and reach.
            // A low placement camera can see the shelf with the entire sign cropped.
            var sign=view.WorldToViewportPoint(world.RackPosition(guideRack));
            float inset=Mathf.Min(Mathf.Min(sign.x,1-sign.x),Mathf.Min(sign.y,1-sign.y));
            bool boardVisible=sign.z>=view.nearClipPlane && sign.z<=view.farClipPlane && inset>=0;
            if(!boardVisible)GeometryUtility.CalculateFrustumPlanes(view,guidePlanes);
            if(boardVisible || GeometryUtility.TestPlanesAABB(guidePlanes,bounds))
            {
                // Shift the tip onto the shelf as its board leaves the screen.
                var shelf=bounds.center+Vector3.up*bounds.extents.y*.55f;
                var tip=boardVisible?Vector3.Lerp(shelf,world.RackPinTip(guideRack,eye),
                    Mathf.SmoothStep(0,1,inset/.14f)):shelf;
                var pixel=view.WorldToScreenPoint(tip);
                if(!boardVisible)pixel.x=VisibleShelfMidpoint(bounds,tip.y,pixel.x);
                hud.GuideMarker(hud.PinAnchor(pixel),0,true,world.Portrait(Variant(active)));
                hud.Direction.text="";
                return;
            }
            var center=view.WorldToScreenPoint(bounds.center);
            var delta=(Vector2)center-hud.ArrowOrigin;
            float heading=Vector3.SignedAngle(Vector3.ProjectOnPlane(view.transform.forward,Vector3.up),
                Vector3.ProjectOnPlane(bounds.center-eye,Vector3.up),Vector3.up);
            float rotation=center.z>0?Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg:90-heading;
            hud.GuideMarker(PandaPlayerHud.ArrowAnchor,rotation,false,null);
            if(hud.Direction.text!=rackCaption)hud.Direction.text=rackCaption;
        }
        float VisibleShelfMidpoint(Bounds bounds,float height,float fallback)
        {
            // Keep the pin over the visible strip of shelf instead of sticking it
            // to the edge of the screen when the board has left the frame.
            var area=Screen.safeArea;
            float left=area.xMax,right=area.xMin;
            var min=bounds.min;
            var max=bounds.max;
            for(int i=0;i<4;i++)
            {
                var corner=view.WorldToScreenPoint(new Vector3((i&1)==0?min.x:max.x,height,(i&2)==0?min.z:max.z));
                if(corner.z<view.nearClipPlane)continue;
                left=Mathf.Min(left,corner.x);
                right=Mathf.Max(right,corner.x);
            }
            return right>left?.5f*(Mathf.Max(area.xMin,left)+Mathf.Min(area.xMax,right)):fallback;
        }
        void ShowBearing(Vector3 target,string label,bool secondary=false)
        {
            var delta=target-transform.position;delta.y=0;
            float angle=Vector3.SignedAngle(transform.forward,delta,Vector3.up);
            string arrow=Mathf.Abs(angle)<16?"↑":Mathf.Abs(angle)>150?"↓":angle<0?"←":"→";
            string text=arrow+"   "+label+"   "+Mathf.RoundToInt(delta.magnitude)+" m";
            var caption=secondary?hud.SearchDirection:hud.Direction;
            if(caption.text!=text)caption.text=text;
        }
        void OnInventoryChanged()
        {
            hud.HideInventory();nextGuide=nextRefresh=0;UpdateGuide();UpdateSlotPreview();RefreshHud(true);
        }
        void UpdatePrimaryAction(bool force=false)
        {
            bool place=ActiveItem()>=0 && aimingRack>=0 && aimingToy<0;
            if(!force && place==showingPlace)return;
            showingPlace=place;
            hud.Primary.text=T(place?"Place":"Pick");
            hud.PrimaryIcon.sprite=PandaSkin.Get(place?"Drop":"Pinch");
        }
        void RefreshHud(bool force)
        {
            int id=ActiveItem();
            if(force)
            {
                UpdatePrimaryAction(true);
                hud.Search.text=T("Search");hud.Ride.text=T("Run to rack");hud.Drop.text=T("Drop");
                hud.Magnet.text=T("Magnet");hud.Settings.text=T("PAUSE");hud.Items.text=T("ALL ITEMS");
                hud.Store.text=T("Store");
                hud.Hint.text=Input.touchSupported?"":T("WASD · move")+"\n"+T("Right drag · look");
            }
            if(force||lastId!=id||lastInventory!=floor.InventoryCount||lastCapacity!=floor.InventoryCapacity)
            {
                string name=id>=0?T(floor.DisplayName(Variant(id))):T("Empty hands");
                hud.Inventory.text=name;
                hud.Collected.text=T("Collected Items")+"   "+floor.InventoryCount+" / "+floor.InventoryCapacity;
                hud.SelectedCard.gameObject.SetActive(id>=0);hud.DropControl.gameObject.SetActive(id>=0);
                hud.RideControl.gameObject.SetActive(ShowRideButton);
                hud.RidePortrait.sprite=hud.Portrait.sprite=id>=0?world.Portrait(Variant(id)):null;
                hud.RidePortrait.enabled=hud.Portrait.enabled=hud.Portrait.sprite;
                lastId=id;lastInventory=floor.InventoryCount;lastCapacity=floor.InventoryCapacity;
            }
            if(force||lastPlaced!=floor.PlacedCount||lastTotal!=floor.ToyCount)
            {
                if(lastPlaced>=0 && floor.PlacedCount>lastPlaced)
                {
                    PandaSkin.Pulse(hud.Progress.rectTransform);
                    if(floor.PlacedCount/PandaFloor.ShortGoalSize>lastPlaced/PandaFloor.ShortGoalSize)
                        PandaSkin.Pulse(hud.GoalCard);
                }
                hud.Progress.text=T("SORTED")+"   "+floor.PlacedCount.ToString("N0")+" / "+floor.ToyCount.ToString("N0");
                float progress=floor.ToyCount==0?0:(float)floor.PlacedCount/floor.ToyCount;
                hud.PlaceFill.rectTransform.anchorMax=new Vector2(progress,1);
                int goal=floor.PlacedCount%PandaFloor.ShortGoalSize;
                bool finished=floor.PlacedCount==floor.ToyCount;
                hud.Goal.text=finished?T("SHORT GOALS COMPLETE"):T("Sort new items")+"\n"+goal+" / "+Mathf.Min(PandaFloor.ShortGoalSize,floor.ToyCount-floor.PlacedCount+goal);
                hud.GoalFill.rectTransform.anchorMax=new Vector2(finished?1:(float)goal/Mathf.Min(PandaFloor.ShortGoalSize,floor.ToyCount-floor.PlacedCount+goal),1);
                hud.Empty.text=floor.ToyCount>0&&floor.PlacedCount==floor.ToyCount?T("Floor complete"):"";
                lastPlaced=floor.PlacedCount;lastTotal=floor.ToyCount;
            }
            if(Stock!=null)
            {
                int cash=Stock.SupplyBalance("Cash");
                if(force||cash!=lastCash)
                {
                    hud.Wallet.text=cash.ToString("N0");
                    lastCash=cash;
                }
                int searches=Stock.SupplyBalance("Search"),magnets=Stock.SupplyBalance("Magnet");
                if(force||searches!=lastSearchBalance)hud.SetBoosterCount(hud.SearchBalance,searches);
                if(force||magnets!=lastMagnetBalance)hud.SetBoosterCount(hud.MagnetBalance,magnets);
                lastSearchBalance=searches;lastMagnetBalance=magnets;
            }
            var placement=floor.Placement(HeldForRack(id,aimingRack),aimingRack);
            int targetToy=aimingToy>=0?aimingToy:aimingStock;
            if(force||lastToy!=targetToy||lastRack!=aimingRack||lastSelected!=id||lastPlacement!=placement)
            {
                bool placing=id>=0&&aimingRack>=0&&aimingToy<0;
                hud.Target.text=placing?(placement==PandaPlacement.Allowed?"":T(PlacementMessage(placement))):
                    targetToy>=0?T(floor.DisplayName(Variant(targetToy))):"";
                lastToy=targetToy;lastRack=aimingRack;lastSelected=id;lastPlacement=placement;
            }
            int left=searchVariant<0?-1:Mathf.CeilToInt(searchUntil-Time.unscaledTime);
            if(force||left!=lastSearchSeconds)
            {
                hud.Search.text=T("Search")+(left>=0?"  "+left+"s":"");
                if(left>=0 && lastSearchSeconds<0)PandaSkin.Pulse(hud.Search.rectTransform);
                lastSearchSeconds=left;
            }
        }
    }
}

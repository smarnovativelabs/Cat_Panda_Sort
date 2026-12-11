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
        bool showingPlace;
        PandaPlacement lastPlacement;
        int nearestSearch=-1;
        int lastCash=-1;
        int lastSearchBalance=-1,lastMagnetBalance=-1;
        PandaRackRoutes rackRoutes;
        bool trackingPin;

        readonly List<int> nearbySupports=new List<int>(48);
        readonly List<int> nearbyLoose=new List<int>(256);
        readonly Dictionary<int,Vector3> pickupFeet=new Dictionary<int,Vector3>();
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
            if(!ready||rideRack>=0||menuOpen||!isActiveAndEnabled)return;
            ReadAim(view.ScreenPointToRay(point),out int rack,out int toy);
            ReadAim(out int aimed,out int nearer);
            if(toy<0 && rack>=0 && rack==aimed && nearer<0 && floor.CanPlace(ActiveItem(),rack))
            {
                InteractWith(rack,-1);
                return;
            }
            // The toy under the crosshair wins a tap on the look surface, as in Lab Sort.
            int picked=nearer>=0?nearer:toy;
            if(picked>=0)InteractWith(-1,picked);
        }
        void Interact()=>InteractWith(aimingRack,aimingToy);
        void InteractWith(int rack,int toy)
        {
            if(!ready||rideRack>=0||menuOpen||!isActiveAndEnabled)return;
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
            pickupFeet[picked]=transform.position;
            int type=Variant(picked);StartFlight(picked,type,FlightKind.Pick,start,from,pickupScale,Vector3.zero,Quaternion.identity,1);
            aimingToy=-1;Play(pickClip,.65f);Feedback?.Invoke("pick",type,1);OnInventoryChanged();
        }
        void Place(int id,int rack)
        {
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
            int type=Variant(id);HandPose(type,out var start,out var from,out float scale);
            if(!floor.Place(id,rack,out bool completed)){Reject("Rack unavailable");return;}
            pickupFeet.Remove(id);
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
            if(!ready||rideRack>=0||menuOpen||!isActiveAndEnabled||training!=Lesson.None)return;
            floor.CycleHeld();OnInventoryChanged();
        }
        void Drop()
        {
            if(!ready||rideRack>=0||menuOpen||!isActiveAndEnabled||!AllowsLesson(Lesson.Place))return;
            int id=ActiveItem();if(id<0){Reject("Pick a toy first");return;}
            int type=Variant(id);HandPose(type,out var start,out var from,out float scale);
            foreach(var flight in flights)
            {
                if(flight.id!=id)continue;
                start=flight.visual.position;from=flight.visual.rotation;scale=flight.visual.localScale.x;
                break;
            }
            if(!FindDropPose(id,start,out var landing,out int support) || !floor.Drop(id,landing.position,landing.rotation,support))
            {Reject("No room to drop");return;}
            pickupFeet.Remove(id);
            StartFlight(id,type,FlightKind.Drop,start,from,scale,landing.position,landing.rotation,1.5f);
            aimingToy=-1;Feedback?.Invoke("drop",type,1);
            if(training==Lesson.Pick)lessonToy=id;
            OnInventoryChanged();
        }
        bool FindDropPose(int id,Vector3 hand,out Pose landing,out int support)
        {
            var size=Dimensions(Variant(id))*1.5f;
            support=-1;
            var home=new Pose(floor.DisplayCenter(id),floor.DisplayRotation(id));
            var forward=transform.forward;
            var offset=Vector3.ProjectOnPlane(home.position-transform.position,Vector3.up);
            bool withinReach=(home.position-view.transform.position).sqrMagnitude<=3.75f*3.75f;
            bool stationary=pickupFeet.TryGetValue(id,out var feet) && Vector3.ProjectOnPlane(feet-transform.position,Vector3.up).sqrMagnitude<.35f*.35f;
            bool nearHome=stationary && withinReach &&
                Vector3.Dot(offset,forward)>.24f;
            if(nearHome && floor.CanReturnToPickup(id) && DropPathClear(hand,home.position,size))
            {
                landing=home;
                return true;
            }

            var front=transform.position+forward*.95f;
            var rotation=Quaternion.Euler(0,yaw+180f,0);
            bool TryCandidate(Vector3 position,Quaternion facing,out Pose pose)
            {
                pose=default;
                if(!world.TryDropPoint(position,size,facing,out var centre))
                {
                    facing*=Quaternion.Euler(0,90,0);
                    if(!world.TryDropPoint(position,size,facing,out centre))return false;
                }
                if(!DropPathClear(hand,centre,size))return false;
                pose=new Pose(centre,facing);return true;
            }
            if(nearHome && TryCandidate(home.position,home.rotation,out landing))return true;
            if(TryCandidate(front,rotation,out landing))return true;
            for(int ring=1;ring<=6;ring++)
            {
                int samples=ring*6;
                for(int n=0;n<samples;n++)
                {
                    float angle=n*(2*Mathf.PI/samples);
                    var delta=(forward*Mathf.Cos(angle)+transform.right*Mathf.Sin(angle))*(ring*.17f);
                    if(nearHome && TryCandidate(home.position+delta,home.rotation,out landing))return true;
                    var candidate=front+delta;
                    if(Vector3.Dot(candidate-transform.position,forward)>.52f && (candidate-transform.position).sqrMagnitude<1.65f*1.65f && TryCandidate(candidate,rotation,out landing))return true;
                }
            }
            if(Stock!=null && TryPileDrop(id,hand,size,rotation,out landing,out support))return true;
            support=-1;landing=default;return false;
        }
        bool TryPileDrop(int id,Vector3 hand,Vector3 size,Quaternion rotation,out Pose landing,out int support)
        {
            var feet=transform.position;var forward=transform.forward;
            world.NearbyPileSupports(feet,forward,size.magnitude*.5f+Stock.LargestLooseRadius,nearbySupports,nearbyLoose);
            // Prefer a visible landing down the centre of the aisle. Against shelving,
            // try the stable edges of each plush before using an open spot to the side.
            for(int pass=0;pass<3;pass++)
            {
                foreach(int candidate in nearbySupports)
                {
                    var center=floor.DisplayCenter(candidate);
                    var dimensions=Dimensions(Variant(candidate));
                    float step=.38f*Mathf.Min(dimensions.x,dimensions.z);
                    int first=pass==1?1:0;
                    int last=pass==0?0:8;
                    for(int sample=first;sample<=last;sample++)
                    {
                        float angle=(sample-1)*Mathf.PI*.25f;
                        var point=sample==0?center:center+(forward*Mathf.Cos(angle)+transform.right*Mathf.Sin(angle))*step;
                        var delta=Vector3.ProjectOnPlane(point-feet,Vector3.up);
                        float ahead=Vector3.Dot(delta,forward);
                        if(delta.sqrMagnitude>1.65f*1.65f || ahead<.28f)continue;
                        bool inFront=ahead>.50f && ahead*ahead>delta.sqrMagnitude*.36f;
                        if((pass<2)!=inFront)continue;
                        if(!Stock.TryPileLanding(id,point,rotation,nearbyLoose,out landing,out support))continue;
                        if(world.DropRoomClear(landing.position,size,rotation) && DropPathClear(hand,landing.position,size))return true;
                    }
                }
            }
            support=-1;landing=default;return false;
        }
        bool DropPathClear(Vector3 hand,Vector3 target,Vector3 size)
        {
            if((target-view.transform.position).sqrMagnitude>3.75f*3.75f)return false;
            var separation=Vector3.ProjectOnPlane(target-transform.position,Vector3.up);
            float clearance=controller.radius+.5f*Mathf.Max(size.x,size.z);
            if(separation.sqrMagnitude<clearance*clearance)return false;
            var path=target-hand;float distance=path.magnitude;
            if(distance<.01f)return true;
            float radius=Mathf.Min(.10f,size.x*.28f);
            int count=Physics.SphereCastNonAlloc(hand,radius,path/distance,obstacleHits,distance,~0,QueryTriggerInteraction.Ignore);
            if(count==obstacleHits.Length)return false;
            for(int i=0;i<count;i++)if(!obstacleHits[i].transform.IsChildOf(transform))return false;
            return true;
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
            if(!ready||rideRack>=0||menuOpen||!isActiveAndEnabled||!AllowsLesson(Lesson.Search))return;
            if(searchVariant>=0 && Time.unscaledTime<searchUntil){Notify("Search already active");return;}
            if(!TryBoosterTarget(out int type,out int rack))return;
            if(floor.NearestLoose(type,transform.position)<0){Reject("No loose matches");return;}
            if(!floor.UseSearch(type,rack)){Reject("Search unavailable");return;}
            searchVariant=type;searchUntil=Time.unscaledTime+30f;nextGuide=0;
            Feedback?.Invoke("search",type,1);Play(searchClip,.72f);RefreshHud(true);
        }
        void Magnet()
        {
            if(!ready||rideRack>=0||menuOpen||!isActiveAndEnabled||!AllowsLesson(Lesson.Magnet))return;
            if(!TryBoosterTarget(out int type,out int rack))return;
            if(floor.InventoryCount>=floor.InventoryCapacity){Reject("Inventory full");return;}
            catches.Clear();
            if(!floor.UseMagnet(type,catches,rack)||catches.Count==0){Reject("No available matches");return;}
            foreach(var item in catches)pickupFeet[item.id]=transform.position;
            int shown=0;
            foreach(var item in catches)
            {
                var screen=view.WorldToViewportPoint(item.center);
                if(screen.z<=view.nearClipPlane||screen.x<-.15f||screen.x>1.15f||screen.y<-.15f||screen.y>1.15f)continue;
                StartFlight(item.id,type,FlightKind.Magnet,item.center,item.rotation,1.5f,Vector3.zero,Quaternion.identity,1,shown*.055f);
                if(++shown==6)break;
            }
            ShowMessage("+"+catches.Count+"  "+T(floor.DisplayName(type)));Play(magnetClip,.8f);Tap();
            Feedback?.Invoke("magnet",type,catches.Count);OnInventoryChanged();
        }
        void UpdateGuide()
        {
            int active=ActiveItem();
            guideRack=-1;trackingPin=false;
            nearestSearch=searchVariant>=0?floor.NearestLoose(searchVariant,transform.position):-1;
            if(searchVariant>=0 && nearestSearch<0)searchVariant=-1;
            if(active>=0 && ShowRackRoute(active))
            {
                if(nearestSearch>=0 && rideRack<0)ShowBearing(world.ToyCenter(nearestSearch),T("Search")+" · "+T(floor.DisplayName(searchVariant)));
                return;
            }
            hud.HideGuideMarker();
            if(training==Lesson.Pick && lessonToy>=0 && !LessonReady){ShowBearing(world.ToyCenter(lessonToy),T(floor.DisplayName(Variant(lessonToy))));return;}
            if(nearestSearch>=0)ShowBearing(world.ToyCenter(nearestSearch),T(floor.DisplayName(searchVariant)));
            else hud.Direction.text="";
        }
        bool ShowRackRoute(int active)
        {
            if(rideRack<0 && aimingToy<0 && (lessonRack<0 || aimingRack==lessonRack) && floor.CanPlace(active,aimingRack))
            {
                guideRack=aimingRack;
                if(!ShowArrival(aimingRack,active))ShowBearingToRack(aimingRack,active);
                return true;
            }
            if(!PrepareRackRoute(active,rideRack>=0?rideRack:lessonRack))return false;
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
        void ShowBearingToRack(int rack,int active)
        {
            var delta=world.RackPosition(rack)-transform.position;delta.y=0;
            float angle=Vector3.SignedAngle(transform.forward,delta,Vector3.up);
            hud.GuideMarker(new Vector2(.5f,.74f),90-angle,false,world.Portrait(Variant(active)));
            hud.Direction.text=T("Rack");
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
                hud.SelectedCard.gameObject.SetActive(id>=0);hud.DropControl.gameObject.SetActive(id>=0);hud.RideControl.gameObject.SetActive(id>=0 && training==Lesson.None && rideRack<0);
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
                    lastCash=cash;
                }
                int searches=Stock.SupplyBalance("Search"),magnets=Stock.SupplyBalance("Magnet");
                if(force||searches!=lastSearchBalance)hud.SetBoosterCount(hud.SearchBalance,searches);
                if(force||magnets!=lastMagnetBalance)hud.SetBoosterCount(hud.MagnetBalance,magnets);
                lastSearchBalance=searches;lastMagnetBalance=magnets;
            }
            var placement=floor.Placement(id,aimingRack);
            int targetToy=aimingToy>=0?aimingToy:aimingStock;
            if(force||lastToy!=targetToy||lastRack!=aimingRack||lastSelected!=id||lastPlacement!=placement)
            {
                bool placing=id>=0&&aimingRack>=0&&aimingToy<0;
                hud.Target.text=placing?(placement==PandaPlacement.Allowed?"":T(PlacementMessage(placement))):
                    targetToy>=0?T(floor.DisplayName(Variant(targetToy))):"";
                lastToy=targetToy;lastRack=aimingRack;lastSelected=id;lastPlacement=placement;
            }
            int left=searchVariant<0?-1:Mathf.CeilToInt(searchUntil-Time.unscaledTime);
            if(force||left!=lastSearchSeconds){hud.Search.text=T("Search")+(left>=0?"  "+left+"s":"");lastSearchSeconds=left;}
        }
    }
}

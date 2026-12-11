using UnityEngine;

namespace CatPanda
{
    public sealed partial class PandaPlayer
    {
        int rideRack=-1,rideItem=-1;
        float rideLens,rideSpeed,rideStalled,rideAge;
        bool chargeRide;

        void StartRackRide()
        {
            if(!ready || menuOpen || rideRack>=0 || training!=Lesson.None || !isActiveAndEnabled || Stock==null)return;
            int id=ActiveItem();
            if(id<0)return;
            int target=floor.CanPlace(id,guideRack)?guideRack:-1;
            if(!PrepareRackRoute(id,target) || !rackRoutes.TryWaypoint(transform.position,out int rack,out var waypoint,out _,out bool nearby))
            {
                Reject("Rack unavailable");return;
            }
            bool alreadyAtRack=nearby && Vector3.ProjectOnPlane(waypoint-transform.position,Vector3.up).sqrMagnitude<.0289f;
            if(!alreadyAtRack && Stock.SupplyBalance("Cash")<PandaFloor.RackRidePrice){StoreRequested?.Invoke("Not enough cash");return;}
            rideItem=id;rideRack=rack;chargeRide=!alreadyAtRack;
            rideLens=view.fieldOfView;rideSpeed=0;rideAge=rideStalled=0;
            hud.Target.enabled=false;
            ResetPlacementView();hud.HideInventory();hud.BlockPads(true);
            hud.RideControl.gameObject.SetActive(false);
            LastControlTime=Time.unscaledTime;
            PrepareRackRoute(id,rack);
        }

        void MoveRackRide()
        {
            float dt=Time.deltaTime;
            if(dt<=0)return;
            LastControlTime=Time.unscaledTime;
            var from=transform.position;
            if(!controller.enabled || ActiveItem()!=rideItem || !floor.CanPlace(rideItem,rideRack) ||
               !rackRoutes.TryWaypoint(from,out int target,out var waypoint,out _,out bool nearby) || target!=rideRack)
            {
                EndRackRide();Reject("Rack unavailable");return;
            }
            var delta=waypoint-from;delta.y=0;
            bool atStop=nearby && delta.sqrMagnitude<.0289f;
            var facing=nearby?world.GetRackBounds(rideRack).center-view.transform.position:delta;
            if(nearby && floor.TryPlacementPose(rideItem,rideRack,out var slot))facing=slot.position-view.transform.position;
            var angles=Quaternion.LookRotation(facing).eulerAngles;
            yaw=Mathf.MoveTowardsAngle(yaw,angles.y,240f*dt);
            pitch=Mathf.MoveTowards(pitch,nearby?Mathf.DeltaAngle(0,angles.x):4f,150f*dt);
            transform.rotation=Quaternion.Euler(0,yaw,0);
            view.transform.localRotation=Quaternion.Euler(pitch,0,0);
            if(!PandaSkin.ReducedMotion)
                view.fieldOfView=Mathf.MoveTowards(view.fieldOfView,rideLens+(nearby?0:6f),20f*dt);
            if(atStop)
            {
                if(Mathf.Abs(Mathf.DeltaAngle(yaw,angles.y))>1f || Mathf.Abs(Mathf.DeltaAngle(pitch,angles.x))>1f)return;
                bool owes=chargeRide;
                EndRackRide();
                Stock.RememberPlayer(transform.position,LookAngles);
                if(owes && !Stock.PayRackRide()){StoreRequested?.Invoke("Not enough cash");return;}
                Notify("Place here");Tap();
                return;
            }
            rideSpeed=Mathf.MoveTowards(rideSpeed,nearby?3.6f:9f,20f*dt);
            var step=Vector3.ClampMagnitude(delta,Mathf.Min(rideSpeed*dt,.55f));
            if(controller.isGrounded && gravity<0)gravity=-1.5f;
            gravity=Mathf.Max(-17f,gravity-21f*dt);
            controller.Move(step+Vector3.up*(gravity*dt));
            var travel=transform.position-from;travel.y=0;
            UpdateHandRhythm(travel.magnitude,dt);
            world.WalkThrough(from,transform.position,dt);
            rideAge+=dt;
            rideStalled=travel.magnitude<step.magnitude*.15f || step.sqrMagnitude<.000001f?rideStalled+dt:0;
            if(rideStalled>.55f || rideAge>40f){EndRackRide();Reject("Rack unavailable");}
        }

        void EndRackRide()
        {
            if(rideRack<0)return;
            rideRack=rideItem=-1;
            view.fieldOfView=rideLens;
            hud.Target.enabled=true;
            hud.BlockPads(menuOpen || !isActiveAndEnabled);
            hud.RideControl.gameObject.SetActive(ActiveItem()>=0 && training==Lesson.None);
            nextGuide=nextRefresh=0;
        }
    }
}

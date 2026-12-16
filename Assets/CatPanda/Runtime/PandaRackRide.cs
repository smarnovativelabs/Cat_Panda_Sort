using UnityEngine;

namespace CatPanda
{
    public sealed partial class PandaPlayer
    {
        int rideRack=-1,rideItem=-1;
        float rideLens,rideSpeed,rideStalled,rideAge;
        ParticleSystem rideLines;
        bool chargeRide;
        bool ShowRideButton=>training==Lesson.Ride || (training==Lesson.None && ActiveItem()>=0 && rideRack<0);

        void StartRackRide()
        {
            if(!ready || menuOpen || rideRack>=0 || training!=Lesson.None || !isActiveAndEnabled || Stock==null)return;
            int id=ActiveItem();
            if(id<0)return;
            int target=floor.CanPlace(id,guideRack)?guideRack:-1;
            BeginRackRide(id,target,false);
        }

        void BeginRackRide(int id,int target,bool tutorial)
        {
            if(!PrepareRackRoute(id,target) || !rackRoutes.TryWaypoint(transform.position,out int rack,out var waypoint,out _,out bool nearby))
            {
                Feedback?.Invoke("rack_ride_failed",Variant(id),target);
                Reject("Rack unavailable");return;
            }
            bool alreadyAtRack=nearby && Vector3.ProjectOnPlane(waypoint-transform.position,Vector3.up).sqrMagnitude<.0289f;
            if(!tutorial && !alreadyAtRack && Stock.SupplyBalance("Cash")<PandaFloor.RackRidePrice)
            {
                Feedback?.Invoke("rack_ride_no_cash",Variant(id),rack);
                CashRequired?.Invoke(PandaFloor.RackRidePrice);return;
            }
            rideItem=id;rideRack=rack;chargeRide=!tutorial && !alreadyAtRack;
            rideLens=view.fieldOfView;rideSpeed=0;rideAge=rideStalled=0;
            hud.Target.enabled=false;
            ResetPlacementView();hud.HideInventory();hud.BlockPads(true);
            hud.RideControl.gameObject.SetActive(false);
            LastControlTime=Time.unscaledTime;
            PrepareRackRoute(id,rack);
            if(!alreadyAtRack && !PandaSkin.ReducedMotion)PlayRideLines();
            Feedback?.Invoke("rack_ride_start",Variant(id),rack);
        }

        void PlayRideLines()
        {
            if(!rideLines)
            {
                var effect=view.transform.Find("SpeedEffect");
                if(!effect)
                {
                    // PandaFloorEntry also supports a gameplay camera created at runtime.
                    var prefab=Resources.Load<GameObject>("CatPanda/RackRide/SpeedEffect");
                    if(!prefab)return;
                    effect=Instantiate(prefab,view.transform,false).transform;
                }
                rideLines=effect.GetComponent<ParticleSystem>();
            }
            // Keep the brightest part of each streak outside the carried toy and guide.
            var shape=rideLines.shape;
            var frame=shape.scale;
            frame.x=frame.y*view.aspect*.70f;
            shape.scale=frame;
            rideLines.gameObject.SetActive(true);
            rideLines.Play();
        }

        void StopRideLines()
        {
            if(!rideLines || !rideLines.gameObject.activeSelf)return;
            rideLines.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            rideLines.gameObject.SetActive(false);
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
                EndRackRide("rack_ride_failed");Reject("Rack unavailable");return;
            }
            var delta=waypoint-from;delta.y=0;
            // A guided approach only needs a clear view within placement range.
            // Leave the player room to see the shelves and the carried item.
            if(training==Lesson.Place && (from-floor.RackBase(rideRack)).sqrMagnitude<2.75f*2.75f &&
                FacingLessonShelf && RackInReach(rideRack))
            {
                EndRackRide("rack_ride_complete");
                return;
            }
            bool atStop=nearby && delta.sqrMagnitude<.0289f;
            var facing=nearby?world.GetRackBounds(rideRack).center-view.transform.position:delta;
            if(nearby && training==Lesson.Place)facing=LessonRackTarget-view.transform.position;
            else if(nearby && floor.TryPlacementPose(rideItem,rideRack,out var slot))facing=slot.position-view.transform.position;
            var angles=Quaternion.LookRotation(facing).eulerAngles;
            yaw=Mathf.MoveTowardsAngle(yaw,angles.y,240f*dt);
            pitch=Mathf.MoveTowards(pitch,nearby?Mathf.DeltaAngle(0,angles.x):4f,150f*dt);
            transform.rotation=Quaternion.Euler(0,yaw,0);
            view.transform.localRotation=Quaternion.Euler(pitch,0,0);
            if(!PandaSkin.ReducedMotion)
                view.fieldOfView=Mathf.MoveTowards(view.fieldOfView,rideLens+(nearby?0:12f),(nearby?60f:40f)*dt);
            if(atStop)
            {
                StopRideLines();
                if(Mathf.Abs(Mathf.DeltaAngle(yaw,angles.y))>1f || Mathf.Abs(Mathf.DeltaAngle(pitch,angles.x))>1f)return;
                bool owes=chargeRide;
                int type=Variant(rideItem),rack=rideRack;
                EndRackRide(null);
                Stock.RememberPlayer(transform.position,LookAngles);
                if(owes && !Stock.PayRackRide())
                {
                    Feedback?.Invoke("rack_ride_no_cash",type,rack);
                    CashRequired?.Invoke(PandaFloor.RackRidePrice);return;
                }
                Feedback?.Invoke("rack_ride_complete",type,rack);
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
            if(rideStalled>.55f || rideAge>40f){EndRackRide("rack_ride_failed");Reject("Rack unavailable");}
        }

        void EndRackRide(string outcome="rack_ride_cancel")
        {
            if(rideRack<0)return;
            int item=rideItem,rack=rideRack;
            StopRideLines();
            rideRack=rideItem=-1;
            view.fieldOfView=rideLens;
            hud.Target.enabled=true;
            hud.BlockPads(menuOpen || !isActiveAndEnabled);
            hud.RideControl.gameObject.SetActive(ShowRideButton);
            nextGuide=nextRefresh=0;
            if(outcome!=null)Feedback?.Invoke(outcome,Variant(item),rack);
        }
    }
}

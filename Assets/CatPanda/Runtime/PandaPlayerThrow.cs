using System.Collections.Generic;
using UnityEngine;

namespace CatPanda
{
    public sealed partial class PandaPlayer
    {
        const float ThrowStep=1f/60f;
        readonly Collider[] releaseOverlaps=new Collider[24];

        // Predict the short flight against the room and the procedural pile, then reserve
        // its resting spot before animating. A save or a second drop can happen mid-flight.
        bool TryThrow(int id,Vector3 hand,Quaternion grip,out List<Vector3> path,out Pose landing,out int support)
        {
            path=null;landing=default;support=-1;
            var size=Dimensions(Variant(id))*1.5f;
            var facing=Quaternion.Euler(0,grip.eulerAngles.y,0);
            var eye=view.transform.position;
            var forward=transform.forward;
            world.NearbyFloorToys(eye,5f,nearbyLoose);
            // Draw the toy back toward the eye if its full-size release clips a shelf lip.
            var position=hand;
            for(int attempt=0;;attempt++)
            {
                if(ReleaseClear(eye,position,size,facing))break;
                if(attempt==5)return false;
                position=Vector3.Lerp(hand,eye,attempt*.16f+.16f);
            }
            path=new List<Vector3>(80){position};
            Vector3 velocity=forward*3f+Vector3.up*1.4f;
            Vector3 half=size*.5f;
            for(int frame=0;frame<110;frame++)
            {
                velocity+=Physics.gravity*ThrowStep;
                var travel=velocity*ThrowStep;
                float length=travel.magnitude;
                if(length<.00001f)break;
                var direction=travel/length;
                float distance=length;
                Vector3 normal=Vector3.zero;
                int n=Physics.BoxCastNonAlloc(position,half,direction,obstacleHits,facing,length+.001f,~0,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n;i++)
                {
                    var hit=obstacleHits[i];
                    if(hit.transform.IsChildOf(transform) || hit.distance>distance)continue;
                    normal=hit.normal;distance=hit.distance;
                }
                world.SweepPile(position,direction,half,facing,nearbyLoose,ref distance,ref normal);
                position+=direction*Mathf.Max(0,distance-.001f);
                if(normal.sqrMagnitude>.1f)
                {
                    position+=normal*.002f;
                    // Soft cloth loses most of its energy against a shelf, another toy or the floor.
                    float impact=Vector3.Dot(velocity,normal);
                    if(impact<0)velocity=Vector3.ProjectOnPlane(velocity,normal)*.52f-normal*(impact*.19f);
                    if(normal.y>.55f && velocity.sqrMagnitude<.55f){path.Add(position);break;}
                }
                path.Add(position);
            }
            if(!FindThrowRest(id,position,size,facing,out landing,out support))return false;
            // Settle into the supported upright footprint used by placement, pickup and journal replay.
            for(int i=1;i<=9;i++)path.Add(Vector3.Lerp(position,landing.position,Mathf.SmoothStep(0,1,i/9f)));
            return true;
        }

        bool ReleaseClear(Vector3 eye,Vector3 position,Vector3 size,Quaternion facing)
        {
            var line=position-eye;
            int cast=Physics.RaycastNonAlloc(eye,line.normalized,obstacleHits,line.magnitude,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<cast;i++)if(!obstacleHits[i].transform.IsChildOf(transform))return false;
            int n=Physics.OverlapBoxNonAlloc(position,size*.5f,releaseOverlaps,facing,~0,QueryTriggerInteraction.Ignore);
            if(n==releaseOverlaps.Length)return false;
            for(int i=0;i<n;i++)if(!releaseOverlaps[i].transform.IsChildOf(transform))return false;
            return !world.OverlapsPile(position,size,facing,nearbyLoose);
        }

        bool FindThrowRest(int id,Vector3 contact,Vector3 size,Quaternion facing,out Pose landing,out int support)
        {
            landing=default;support=-1;
            for(int ring=0;ring<=5;ring++)
            {
                int samples=Mathf.Max(1,ring*8);
                for(int i=0;i<samples;i++)
                {
                    float angle=i*2*Mathf.PI/samples;
                    var point=contact+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(ring*.10f);
                    var separation=Vector3.ProjectOnPlane(point-transform.position,Vector3.up);
                    if(separation.magnitude<controller.radius+.5f*Mathf.Max(size.x,size.z))continue;
                    if(Stock!=null && Stock.TryPileLanding(id,point,facing,nearbyLoose,out var pile,out var below)
                        && world.DropRoomClear(pile.position,size,facing))landing=pile;
                    else
                    {
                        if(!world.TryDropPoint(point,size,facing,out var ground))continue;
                        below=-1;landing=new Pose(ground,facing);
                    }
                    var slide=landing.position-contact;
                    if(Physics.Linecast(contact,landing.position,out var hit,~0,QueryTriggerInteraction.Ignore)
                        && hit.distance+.015f<slide.magnitude)continue;
                    support=below;return true;
                }
            }
            return false;
        }
    }
}

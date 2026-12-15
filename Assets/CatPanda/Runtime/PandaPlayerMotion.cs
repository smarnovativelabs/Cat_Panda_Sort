using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace CatPanda
{
    public sealed partial class PandaPlayer
    {
        enum FlightKind { Pick, Place, Drop, Magnet }
        sealed class Flight
        {
            public int id,type;
            public Transform visual;
            public Vector3 start,target;
            public Quaternion from,to;
            public float scale,endScale,progress;
            public Tween motion;
            public Vector2 source,bend;
            public PandaMagnetTrail trail;
            public List<Vector3> dropPath;
            public FlightKind kind;
            public bool rackComplete,floorComplete;
            public float started,delay,travelTime;
            public bool launched;
        }
        readonly List<Flight> flights=new List<Flight>(12);
        readonly Dictionary<int,Stack<Transform>> visualPool=new Dictionary<int,Stack<Transform>>();
        readonly Stack<PandaMagnetTrail> freeTrails=new Stack<PandaMagnetTrail>();
        PandaArt art;
        Transform selectedVisual,visualRoot;
        int selectedVisualType=-1;
        float breathingPhase,stridePhase,walkBlend;
        Vector2 handOffset;
        float handRoll;

        const float BatchFrameTime=.34f, BatchTravelTime=.43f;
        const float SingleFrameTime=.20f, SingleTravelTime=.30f;
        Flight placementFlight;
#if UNITY_EDITOR
        public Vector2 EditorPlacementTiming=>placementFlight==null?Vector2.zero:
            new Vector2(placementFlight.delay,placementFlight.travelTime);
#endif
        int lastLandedRack=-1;
        float lastShelfContact;
        const float PlaceSequenceGap=1.25f;
        bool placementView,cutToSlot,risingFromShelf;
        float frameStarted,frameFromHeight,slotViewHeight,frameTime,returnAt,returnTime;
        Vector3 framingSlot;
        Quaternion frameFrom;

        void UpdateHandRhythm(float distance,float dt)
        {
            if(dt<=0)return;
            // A full stride has two footfalls. Distance comes from the controller after collisions.
            stridePhase=Mathf.Repeat(stridePhase+distance*(2*Mathf.PI/1.70f),2*Mathf.PI);
            breathingPhase=Mathf.Repeat(breathingPhase+dt*(2*Mathf.PI/3.6f),2*Mathf.PI);
            walkBlend=Mathf.MoveTowards(walkBlend,Mathf.Clamp01(distance/(dt*2.7f)),dt*5f);
            if(PandaSkin.ReducedMotion){handOffset=Vector2.zero;handRoll=0;return;}
            float breath=Mathf.Sin(breathingPhase);
            handOffset=new Vector2(.009f*Mathf.Sin(stridePhase)*walkBlend,
                Mathf.Lerp(.0055f*breath,.0115f*Mathf.Cos(2*stridePhase),walkBlend));
            handRoll=Mathf.Lerp(.38f*breath,1.5f*Mathf.Sin(stridePhase),walkBlend);
        }

        void FramePlacement(Flight f,bool single)
        {
            placementFlight=f;
            var slot=view.WorldToViewportPoint(f.target);
            var reach=f.target-view.transform.position;reach.y=0;
            // Sight under the deck above a low or deep slot by bending at the knees.
            slotViewHeight=Mathf.Clamp(f.target.y-transform.position.y+.12f+.22f*reach.magnitude,.60f,EyeHeight);
            if(!placementView && EyeHeight-slotViewHeight<.025f && slot.z>0 &&
               slot.x>.29f && slot.x<.61f && slot.y>.38f && slot.y<.67f)return;
            // Only wait for the camera when it actually needs to reframe a single toy.
            if(single && !PandaSkin.ReducedMotion)f.delay=SingleFrameTime;
            frameTime=single?SingleFrameTime:EyeHeight-slotViewHeight>.08f?.30f:.20f;
            returnAt=f.delay+f.travelTime+(single?.10f:.22f);
            returnTime=single?.20f:.29f;
            frameFrom=view.transform.rotation;
            frameFromHeight=view.transform.localPosition.y;
            framingSlot=f.target;frameStarted=f.started;
            cutToSlot=PandaSkin.ReducedMotion;
            risingFromShelf=false;placementView=true;
        }

        void UpdatePlacementView()
        {
            if(!placementView)
            {
                if(risingFromShelf)
                {
                    float h=Mathf.MoveTowards(view.transform.localPosition.y,EyeHeight,Time.deltaTime*3f);
                    SetViewHeight(h);risingFromShelf=h<EyeHeight;
                }
                return;
            }
            float age=Time.time-frameStarted;
            if(age>=returnAt+returnTime){ResetPlacementView();return;}
            float enter=cutToSlot?1:Mathf.SmoothStep(0,1,age/frameTime);
            float leave=cutToSlot?0:Mathf.SmoothStep(0,1,(age-returnAt)/returnTime);
            SetViewHeight(Mathf.Lerp(Mathf.Lerp(frameFromHeight,slotViewHeight,enter),EyeHeight,leave));
            var delta=framingSlot-view.transform.position;
            if(delta.sqrMagnitude<.01f){ResetPlacementView();return;}
            // Keep the destination near the center-left and leave the right foreground for the hand.
            var composed=Quaternion.LookRotation(delta,Vector3.up)*Quaternion.Euler(3,4,0);
            var rotation=Quaternion.Slerp(frameFrom,composed,enter);
            view.transform.rotation=Quaternion.Slerp(rotation,Quaternion.Euler(pitch,yaw,0),leave);
        }

        void SetViewHeight(float height)
        {
            var p=view.transform.localPosition;p.y=height;view.transform.localPosition=p;
        }

        void ResetPlacementView(bool manualLook=false)
        {
            if(!placementView && !risingFromShelf)return;
            placementView=false;risingFromShelf=manualLook && view.transform.localPosition.y<EyeHeight;
            if(!risingFromShelf)SetViewHeight(EyeHeight);
            view.transform.localRotation=Quaternion.Euler(pitch,0,0);
        }

        Transform Acquire(int type)
        {
            if(!visualRoot)
            {
                visualRoot=new GameObject("Sorting motion pool").transform;
                // The parent is the moving player. Every active proxy receives its world pose in LateUpdate.
                visualRoot.SetParent(transform,false);
            }
            Transform item;
            if(visualPool.TryGetValue(type,out var pool)&&pool.Count>0)
            {item=pool.Pop();item.gameObject.SetActive(true);}
            else item=world.CreateToyVisual(type,visualRoot).transform;
            return item;
        }
        void Release(int type,Transform t)
        {
            if(!t)return;
            t.gameObject.SetActive(false);
            if(!visualPool.TryGetValue(type,out var pool)){pool=new Stack<Transform>();visualPool[type]=pool;}
            pool.Push(t);
        }
        Vector3 Dimensions(int type)
        {
            if(!art)art=PandaArt.Load();
            return art && type>=0 && type<art.toys.Length?art.toys[type].size:Vector3.one*.25f;
        }
        void HandPose(int type,out Vector3 p,out Quaternion q,out float scale)
        {
            const float depth=.72f;
            float verticalSpan=2f*depth*Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            var size=Dimensions(type);
            Rect safe=Screen.safeArea;
            float x=(safe.xMin+safe.width*.718f)/Mathf.Max(1,Screen.width);
            float y=(safe.yMin+safe.height*.29f)/Mathf.Max(1,Screen.height);
            x+=handOffset.x/Mathf.Max(.1f,view.aspect);y+=handOffset.y;
            p=view.ViewportToWorldPoint(new Vector3(x,y,depth));
            // The model faces local +Z. Start with its face toward the player, then add the soft held tilt.
            q=view.transform.rotation*Quaternion.Euler(0,0,handRoll)*Quaternion.Euler(0,180,0)*Quaternion.Euler(-5,-12,-3);
            float targetHeight=.22f*verticalSpan*safe.height/Mathf.Max(1,Screen.height);
            float targetWidth=.205f*verticalSpan*view.aspect*safe.width/Mathf.Max(1,Screen.width);
            scale=Mathf.Min(targetHeight/Mathf.Max(.025f,size.y),targetWidth/Mathf.Max(.025f,size.x+size.z*.18f));
            Vector3 delta=p-view.transform.position;
            float distance=delta.magnitude;
            float fraction=1;
            if(distance>.01f)
            {
                int n=Physics.SphereCastNonAlloc(view.transform.position,.12f,delta/distance,obstacleHits,distance,~0,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n;i++)
                    if(!obstacleHits[i].transform.IsChildOf(transform))fraction=Mathf.Min(fraction,Mathf.Clamp((obstacleHits[i].distance-.03f)/distance,.34f,1f));
            }
            p=view.transform.position+delta*fraction;scale*=fraction*1.12f;
        }
        void StartFlight(int id,int type,FlightKind kind,Vector3 start,Quaternion from,float scale,Vector3 end,Quaternion to,float endScale,float delay=0,bool completed=false,List<Vector3> dropPath=null,bool singlePlacement=false)
        {
            StopFlight(id);
            if(kind==FlightKind.Place||kind==FlightKind.Drop)world.SetHidden(id,true);
            var t=Acquire(type);t.SetPositionAndRotation(start,from);t.localScale=Vector3.one*scale;
            var flight=new Flight{id=id,type=type,kind=kind,start=start,target=end,from=from,to=to,scale=scale,
                endScale=endScale,visual=t,dropPath=dropPath,rackComplete=completed,started=Time.time,delay=delay};
            flights.Add(flight);
            if(kind==FlightKind.Place)
            {
                flight.floorComplete=floor.PlacedCount==floor.ToyCount;
                flight.travelTime=singlePlacement?SingleTravelTime:BatchTravelTime;
                if(!singlePlacement)flight.delay+=BatchFrameTime;
                if(delay==0)FramePlacement(flight,singlePlacement);
                else t.gameObject.SetActive(false);
                return;
            }
            if(kind==FlightKind.Magnet)
            {
                var screen=view.WorldToViewportPoint(start);
                float side=view.transform.InverseTransformPoint(start).x<0?0:1;
                // Behind-camera and off-screen toys enter from their corresponding edge.
                float lane=(id%5)*.058f;
                bool visible=screen.z>view.nearClipPlane && screen.x>0 && screen.x<1 && screen.y>0 && screen.y<1;
                flight.source=visible?(Vector2)screen:new Vector2(side,.28f+lane);
                flight.bend=new Vector2(.29f+.04f*side+lane*.55f,.68f+lane);
                if(!PandaSkin.ReducedMotion)
                {
                    flight.trail=freeTrails.Count>0?freeTrails.Pop():hud.NewTrail();
                    flight.trail.gameObject.SetActive(false);
                }
                t.gameObject.SetActive(false);
            }
            float duration=kind==FlightKind.Magnet?.82f:kind==FlightKind.Drop?(dropPath.Count-1)*ThrowStep:.28f;
            // DOTween owns the flight clock. The hand endpoint stays live while the camera turns.
            flight.motion=DOTween.To(()=>flight.progress,v=>flight.progress=v,1f,duration)
                .SetDelay(delay).SetEase(Ease.Linear).SetUpdate(true).SetTarget(t);
        }
        void StopFlight(int id)
        {
            for(int n=flights.Count-1;n>=0;n--)if(flights[n].id==id)EndFlight(n,false);
        }
        void EndFlight(int i,bool cue)
        {
            var f=flights[i];
            if(f==placementFlight)placementFlight=null;
            f.motion?.Kill();
            if(f.trail){f.trail.gameObject.SetActive(false);freeTrails.Push(f.trail);}
            if(f.kind==FlightKind.Drop||f.kind==FlightKind.Place)world.SetHidden(f.id,false);
            Release(f.type,f.visual);flights.RemoveAt(i);
            if(!cue)return;
            if(f.kind==FlightKind.Place)
            {
                world.ShineOnLanding(f.id);
                int rack=floor.ItemRack(f.id);
                bool followup=rack==lastLandedRack && Time.unscaledTime-lastShelfContact<=PlaceSequenceGap;
                Play(followup?placeFollowupClip:placeClip,.75f);
                lastLandedRack=rack;lastShelfContact=Time.unscaledTime;
                if(f.rackComplete)world.CelebrateRack(rack);
                if(f.floorComplete)Play(floorCompleteClip,.84f);
                else if(f.rackComplete)Play(completeClip,.78f);
            }
            if(f.kind==FlightKind.Drop)Play(dropClip,.75f);
        }
        void UpdateVisuals()
        {
            int active=ActiveItem();
            bool handOccupied=false;
            for(int i=flights.Count-1;i>=0;i--)
            {
                var f=flights[i];
                if(f.kind==FlightKind.Place)
                {
                    float travelAge=Time.time-f.started-f.delay;
                    if(!f.visual.gameObject.activeSelf && travelAge<0)continue;
                    if(!f.visual.gameObject.activeSelf)f.visual.gameObject.SetActive(true);
                    if(!f.launched)
                    {
                        HandPose(f.type,out f.start,out f.from,out f.scale);
                        f.launched=travelAge>=0;
                    }
                    f.progress=Mathf.Clamp01(travelAge/f.travelTime);
                }
                float p=f.progress;
                if(f.kind==FlightKind.Magnet && p<=0)continue;
                bool toHand=f.kind==FlightKind.Pick||f.kind==FlightKind.Magnet;
                if(toHand)HandPose(f.type,out f.target,out f.to,out f.endScale);
                if(p>=1){EndFlight(i,true);continue;}
                float u=p*p*(3f-2f*p);
                const float lift=.08f;
                Vector3 pos=Vector3.LerpUnclamped(f.start,f.target,u)+Vector3.up*(4f*p*(1f-p)*lift);
                if(f.kind==FlightKind.Place&&u>.76f)
                {
                    // Approach the final slot along its entrance axis for the last centimetres.
                    Vector3 inFront=f.target+SlotFacing(f.id)*.10f;
                    Vector3 approach=Vector3.Lerp(inFront,f.target,Mathf.InverseLerp(.76f,1f,u));
                    pos=Vector3.Lerp(pos,approach,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.76f,.92f,u)));
                }
                Quaternion rot=Quaternion.Slerp(f.from,f.to,u);
                if(f.kind==FlightKind.Drop)
                {
                    float frame=p*(f.dropPath.Count-1);
                    int sample=Mathf.Min((int)frame,f.dropPath.Count-2);
                    pos=Vector3.Lerp(f.dropPath[sample],f.dropPath[sample+1],frame-sample);
                    float tumble=Mathf.Sin(Mathf.PI*p);
                    rot=Quaternion.AngleAxis(42*tumble,f.from*Vector3.right)*rot*Quaternion.Euler(0,0,18*tumble);
                }
                float scale=Mathf.Lerp(f.scale,f.endScale,u);
                if(f.kind==FlightKind.Magnet)
                {
                    if(!f.visual.gameObject.activeSelf)f.visual.gameObject.SetActive(true);
                    var hand=view.WorldToViewportPoint(f.target);
                    Vector2 point=hand;
                    if(f.trail)
                    {
                        if(!f.trail.gameObject.activeSelf)f.trail.gameObject.SetActive(true);
                        point=f.trail.Trace(f.source,f.bend,hand,p);
                    }
                    // Keep the toy in front of aisle geometry. Preserve its apparent size at the hand.
                    float depth=Mathf.Min(hand.z,.21f);
                    pos=view.ViewportToWorldPoint(new Vector3(point.x,point.y,depth));
                    scale=f.endScale*(depth/hand.z)*Mathf.Lerp(.22f,1,u);
                    rot=f.to*Quaternion.Euler(0,0,f.trail?Mathf.Sin(p*Mathf.PI)*19:0);
                }
                if(toHand && !PandaSkin.ReducedMotion)rot*=Quaternion.Euler(0,12f*Mathf.Sin(p*Mathf.PI),0);
                f.visual.SetPositionAndRotation(pos,rot);
                f.visual.localScale=Vector3.one*scale;
                float rim=f.kind==FlightKind.Magnet?1:toHand?u:1-u;
                if(rim>.01f)world.DrawHeldOutline(f.type,f.visual,rim);
                if((f.id==active && toHand) || (f.kind==FlightKind.Place && p<.46f))handOccupied=true;
            }
            int desiredType=active>=0&&!handOccupied?Variant(active):-1;
            if(selectedVisualType!=desiredType)
            {
                Release(selectedVisualType,selectedVisual);selectedVisual=null;selectedVisualType=desiredType;
                if(desiredType>=0)selectedVisual=Acquire(desiredType);
            }
            if(selectedVisual)
            {
                HandPose(selectedVisualType,out var p,out var q,out var s);
                selectedVisual.SetPositionAndRotation(p,q);selectedVisual.localScale=Vector3.one*s;
                world.DrawHeldOutline(selectedVisualType,selectedVisual,1);
            }
        }
        void ClearVisuals()
        {
            lastLandedRack=-1;
            for(int i=flights.Count-1;i>=0;i--)EndFlight(i,false);
            Release(selectedVisualType,selectedVisual);selectedVisual=null;selectedVisualType=-1;
        }
    }
}

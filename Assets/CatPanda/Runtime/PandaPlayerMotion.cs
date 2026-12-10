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
            public FlightKind kind;
            public bool rackComplete;
        }
        readonly List<Flight> flights=new List<Flight>(12);
        readonly Dictionary<int,Stack<Transform>> visualPool=new Dictionary<int,Stack<Transform>>();
        PandaArt art;
        Transform selectedVisual,visualRoot;
        int selectedVisualType=-1;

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
            const float depth=.85f;
            float verticalSpan=2f*depth*Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            var size=Dimensions(type);
            Rect safe=Screen.safeArea;
            float x=(safe.xMin+safe.width*.73f)/Mathf.Max(1,Screen.width);
            float y=(safe.yMin+safe.height*.30f)/Mathf.Max(1,Screen.height);
            p=view.ViewportToWorldPoint(new Vector3(x,y,depth));
            // The model faces local +Z. Start with its face toward the player, then add the soft held tilt.
            q=view.transform.rotation*Quaternion.Euler(0,180,0)*Quaternion.Euler(-5,-12,-3);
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
            p=view.transform.position+delta*fraction;scale*=fraction;
        }
        void StartFlight(int id,int type,FlightKind kind,Vector3 start,Quaternion from,float scale,Vector3 end,Quaternion to,float endScale,float delay=0,bool completed=false)
        {
            StopFlight(id);
            if(kind==FlightKind.Place||kind==FlightKind.Drop)world.SetHidden(id,true);
            var t=Acquire(type);t.SetPositionAndRotation(start,from);t.localScale=Vector3.one*scale;
            var flight=new Flight{id=id,type=type,kind=kind,start=start,target=end,from=from,to=to,scale=scale,
                endScale=endScale,visual=t,rackComplete=completed};
            float duration=kind==FlightKind.Magnet?.70f:kind==FlightKind.Drop?.34f:.28f;
            // DOTween owns the flight clock. The hand endpoint stays live while the camera turns.
            flight.motion=DOTween.To(()=>flight.progress,v=>flight.progress=v,1f,duration)
                .SetDelay(delay).SetEase(Ease.Linear).SetUpdate(true).SetTarget(t);
            flights.Add(flight);
        }
        void StopFlight(int id)
        {
            for(int n=flights.Count-1;n>=0;n--)if(flights[n].id==id)EndFlight(n,false);
        }
        void EndFlight(int i,bool cue)
        {
            var f=flights[i];
            f.motion?.Kill();
            if(f.kind==FlightKind.Drop||f.kind==FlightKind.Place)world.SetHidden(f.id,false);
            Release(f.type,f.visual);flights.RemoveAt(i);
            if(!cue)return;
            if(f.kind==FlightKind.Place)
            {
                Play(placeClip,.7f);
                if(f.rackComplete){Play(completeClip,.75f);world.CelebrateRack(floor.ItemRack(f.id));}
            }
            if(f.kind==FlightKind.Drop)Play(dropClip,.46f);
        }
        void UpdateVisuals()
        {
            int active=ActiveItem();
            bool flying=false;
            for(int i=flights.Count-1;i>=0;i--)
            {
                var f=flights[i];
                float p=f.progress;
                bool toHand=f.kind==FlightKind.Pick||f.kind==FlightKind.Magnet;
                if(toHand)HandPose(f.type,out f.target,out f.to,out f.endScale);
                if(p>=1){EndFlight(i,true);continue;}
                float u=p*p*(3f-2f*p);
                float lift=f.kind==FlightKind.Magnet?.3f:f.kind==FlightKind.Drop?.16f:f.kind==FlightKind.Place?.08f:.08f;
                Vector3 pos=Vector3.LerpUnclamped(f.start,f.target,u)+Vector3.up*(4f*p*(1f-p)*lift);
                if(f.kind==FlightKind.Place&&u>.76f)
                {
                    // Approach the final slot along its entrance axis for the last centimetres.
                    Vector3 inFront=f.target+SlotFacing(f.id)*.10f;
                    Vector3 approach=Vector3.Lerp(inFront,f.target,Mathf.InverseLerp(.76f,1f,u));
                    pos=Vector3.Lerp(pos,approach,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.76f,.92f,u)));
                }
                Quaternion rot=Quaternion.Slerp(f.from,f.to,u);
                if(toHand)rot*=Quaternion.Euler(0,12f*Mathf.Sin(p*Mathf.PI),0);
                f.visual.SetPositionAndRotation(pos,rot);
                f.visual.localScale=Vector3.one*Mathf.Lerp(f.scale,f.endScale,u);
                if(f.id==active&&toHand)flying=true;
            }
            int desiredType=active>=0&&!flying?Variant(active):-1;
            if(selectedVisualType!=desiredType)
            {
                Release(selectedVisualType,selectedVisual);selectedVisual=null;selectedVisualType=desiredType;
                if(desiredType>=0)selectedVisual=Acquire(desiredType);
            }
            if(selectedVisual)
            {
                HandPose(selectedVisualType,out var p,out var q,out var s);
                selectedVisual.SetPositionAndRotation(p,q);selectedVisual.localScale=Vector3.one*s;
            }
        }
        void ClearVisuals()
        {
            for(int i=flights.Count-1;i>=0;i--)EndFlight(i,false);
            Release(selectedVisualType,selectedVisual);selectedVisual=null;selectedVisualType=-1;
        }
    }
}

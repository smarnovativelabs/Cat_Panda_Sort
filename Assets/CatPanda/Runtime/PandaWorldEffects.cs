using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatPanda
{
    public sealed partial class PandaWorld
    {
        const float RackWaveDuration=.93f;
        readonly List<int> celebratingRacks=new List<int>(2);
        readonly Matrix4x4[] waveMatrices=new Matrix4x4[InstanceLimit];
        MaterialPropertyBlock waveProps,handProps;
        Material waveMaterial,confettiMaterial;
        ParticleSystem confetti;
        bool motionEnabled;
        float idleSin,idleCos,focusAmount,previousFocusAmount;
        static readonly Vector2[] Phases=CreatePhases();

        static Vector2[] CreatePhases()
        {
            var phases=new Vector2[256];
            for(int i=0;i<phases.Length;i++)
            {
                float angle=i*(2*Mathf.PI/256);
                phases[i]=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            }
            return phases;
        }
        void PrepareToyEffects()
        {
            waveProps=new MaterialPropertyBlock();handProps=new MaterialPropertyBlock();
            handProps.SetColor("_Rim",new Color(.99f,.92f,.72f));handProps.SetColor("_Edge",new Color(.24f,.18f,.14f));
            handProps.SetFloat("_OuterWidth",2.05f);handProps.SetFloat("_InnerWidth",1.25f);
            waveMaterial=new Material(Resources.Load<Shader>("CatPanda/RackWave")){enableInstancing=true};
        }
        internal float PickupScale(int id)
        {
            float hover=id==focus?focusAmount:id==fadingFocus?previousFocusAmount:0;
            return 1.5f*(1+(motionEnabled ? .06f*hover : 0));
        }
        internal void DrawHeldOutline(int type,Transform toy,float opacity)
        {
            if(!view || !view.isActiveAndEnabled)return;
            var model=art.toys[type];var matrix=toy.localToWorldMatrix*model.MeshMatrix;
            handProps.SetFloat(Opacity,.83f*opacity);handProps.SetVector(CenterWS,matrix.MultiplyPoint3x4(model.mesh.bounds.center));
            DrawCue(type,matrix,hoverMaterial,handProps);
        }
        void UpdateToyRhythm()
        {
            motionEnabled=!PandaSkin.ReducedMotion;
            float t=Time.time*2.25f;
            idleSin=Mathf.Sin(t);idleCos=Mathf.Cos(t);
            float blend=FocusBlend;
            focusAmount=Mathf.Lerp(focusStart,1,blend);previousFocusAmount=fadingStart*(1-blend);
            farProps.SetVector("_ToyRhythm",new Vector4(idleSin,idleCos,motionEnabled?1:0,0));
            farProps.SetVector("_HoverIds",new Vector4(focus,fadingFocus,focusAmount,previousFocusAmount));
            for(int i=celebratingRacks.Count-1;i>=0;i--)
            {
                int r=celebratingRacks[i];
                if(motionEnabled && Time.time<fixtures[r].waveStart+RackWaveDuration)continue;
                fixtures[r].celebrating=false;UseWaveMeshes(r,false);celebratingRacks.RemoveAt(i);
            }
            if(!motionEnabled && confetti && confetti.isPlaying)confetti.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        Matrix4x4 ToyPose(int id)
        {
            ref var e=ref entries[id];var m=e.meshMatrix;
            if(!motionEnabled)return m;
            var phase=Phases[(id*73)&255];
            float breath=.016f*(idleSin*phase.x+idleCos*phase.y);
            float pop=0;
            if(e.state==PandaDisplayState.Loose)
                pop=.06f*(id==focus?focusAmount:id==fadingFocus?previousFocusAmount:0);
            else if(e.rack>=0 && fixtures[e.rack].celebrating)
            {
                float u=(Time.time-fixtures[e.rack].waveStart-(e.center.y-.20f)*.37f)/.23f;
                if(u>0 && u<1)pop=.043f*Mathf.Sin(Mathf.PI*u);
            }
            // Deform around the ground or shelf contact, keeping the saved center and slot intact.
            float horizontal=1+pop-breath*.35f,vertical=1+pop+breath;
            float bottom=e.center.y-e.size.y*.5f;
            float rock=idleCos*phase.x-idleSin*phase.y;
            float dx=rock*e.leanAxis.x,dz=rock*e.leanAxis.y;
            m.m00+=dx*m.m10;m.m01+=dx*m.m11;m.m02+=dx*m.m12;m.m03+=dx*(m.m13-bottom);
            m.m20+=dz*m.m10;m.m21+=dz*m.m11;m.m22+=dz*m.m12;m.m23+=dz*(m.m13-bottom);
            m.m00*=horizontal;m.m01*=horizontal;m.m02*=horizontal;m.m03=e.center.x+(m.m03-e.center.x)*horizontal;
            m.m10*=vertical;m.m11*=vertical;m.m12*=vertical;m.m13=bottom+(m.m13-bottom)*vertical;
            m.m20*=horizontal;m.m21*=horizontal;m.m22*=horizontal;m.m23=e.center.z+(m.m23-e.center.z)*horizontal;
            return m;
        }
        void UseWaveMeshes(int rack,bool enabled)
        {
            foreach(int id in fixtures[rack].placed)
            {
                ref var e=ref entries[id];
                e.realAtDistance=enabled;
                if(enabled)e.cell.meshOnlyIds.Add(id);else e.cell.meshOnlyIds.Remove(id);
                e.cell.dirty=true;
            }
        }
        void StartRackWave(int rack)
        {
            ref var bay=ref fixtures[rack];
            if(bay.placed==null || bay.placed.Count==0 || bay.celebrating)return;
            bay.celebrating=true;bay.confettiEmitted=false;bay.waveStart=Time.time+.48f;celebratingRacks.Add(rack);
            UseWaveMeshes(rack,true);
            if(!confetti)PrepareConfetti();
        }
        void DrawRackWaves()
        {
            foreach(int r in celebratingRacks)
            {
                ref var bay=ref fixtures[r];float age=Time.time-bay.waveStart;
                if(age<0)continue;
                if(!bay.confettiEmitted){bay.confettiEmitted=true;EmitConfetti(r);}
                var model=art.toys[floor.RackType(r)];
                waveProps.SetFloat("_WaveHeight",floor.RackBase(r).y+Mathf.Lerp(.03f,1.90f,age/.82f));
                int count=0;
                foreach(int id in bay.placed)
                {
                    var m=ToyPose(id);
                    if(SystemInfo.supportsInstancing)
                    {
                        waveMatrices[count++]=m;
                        if(count==InstanceLimit){DrawWaveBatch(model.mesh,count);count=0;}
                    }
                    else DrawCue(entries[id].type,m,waveMaterial,waveProps);
                }
                if(count>0)DrawWaveBatch(model.mesh,count);
            }
        }
        void DrawWaveBatch(Mesh mesh,int count)
        {
            for(int s=0;s<mesh.subMeshCount;s++)Graphics.DrawMeshInstanced(mesh,s,waveMaterial,waveMatrices,count,waveProps,ShadowCastingMode.Off,false,0,view,LightProbeUsage.Off);
        }
        void PrepareConfetti()
        {
            var go=new GameObject("Rack confetti");go.transform.SetParent(transform,false);
            confetti=go.AddComponent<ParticleSystem>();confetti.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=confetti.main;main.loop=false;main.playOnAwake=false;main.maxParticles=24;main.duration=1.2f;
            main.gravityModifier=.45f;main.simulationSpace=ParticleSystemSimulationSpace.World;
            var emission=confetti.emission;emission.enabled=false;var shape=confetti.shape;shape.enabled=false;
            var sheet=confetti.textureSheetAnimation;sheet.enabled=true;sheet.numTilesX=3;sheet.numTilesY=3;sheet.frameOverTime=new ParticleSystem.MinMaxCurve(0,1);
            var size=confetti.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,
                new AnimationCurve(new Keyframe(0,1),new Keyframe(.70f,.94f),new Keyframe(1,0)));
            confettiMaterial=new Material(Shader.Find("Sprites/Default")){mainTexture=Resources.Load<Texture2D>("CatPanda/RackConfetti")};
            var renderer=confetti.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=confettiMaterial;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }
        void EmitConfetti(int rack)
        {
            var rot=floor.RackRotation(rack);
            var origin=floor.RackBase(rack)+rot*Vector3.forward*.41f+Vector3.up*1.28f;
            confetti.transform.position=origin;confetti.Play();
            var random=new System.Random(42+rack);
            float Sample()=>(float)random.NextDouble();
            for(int i=0;i<24;i++)
            {
                float side=i%2==0?-1:1;
                var piece=new ParticleSystem.EmitParams{position=origin+rot*Vector3.right*(side*.59f),
                    velocity=rot*new Vector3(side*(.23f+Sample()*.58f),1.55f+Sample(),.20f+Sample()*.30f),
                    startLifetime=.85f+Sample()*.32f,startSize=.044f+Sample()*.036f,rotation=Sample()*180,startColor=Color.white};
                confetti.Emit(piece,1);
            }
        }
        void ReleaseToyEffects()
        {
            if(waveMaterial)Destroy(waveMaterial);
            if(confettiMaterial)Destroy(confettiMaterial);
        }
    }
}

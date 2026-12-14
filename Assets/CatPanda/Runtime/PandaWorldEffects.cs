using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatPanda
{
    public sealed partial class PandaWorld
    {
        MaterialPropertyBlock handProps;
        readonly List<(int id,float start)> landings=new List<(int,float)>(12);
        MaterialPropertyBlock glossProps;
        Material glossMaterial,starMaterial,confettiMaterial;
        Mesh stars;
        ParticleSystem confetti;
        bool motionEnabled;
        float focusAmount,previousFocusAmount;
        const float SearchGrowth=.20f, SearchRise=.125f;
        float searchStarted,searchAmount;
        float SearchLift(in Entry e)=>e.type==search && e.state==PandaDisplayState.Loose?SearchRise*searchAmount:0;

        void PrepareToyEffects()
        {
            glossMaterial=new Material(Resources.Load<Shader>("CatPanda/RackWave")){enableInstancing=true};
            glossProps=new MaterialPropertyBlock();
            handProps=new MaterialPropertyBlock();
            handProps.SetColor("_Rim",new Color(.99f,.92f,.72f));handProps.SetColor("_Edge",new Color(.24f,.18f,.14f));
            handProps.SetFloat("_OuterWidth",2.05f);handProps.SetFloat("_InnerWidth",1.25f);
        }
        internal float PickupScale(int id)
        {
            float hover=id==focus?focusAmount:id==fadingFocus?previousFocusAmount:0;
            return 1.5f*(1+(entries[id].type==search?SearchGrowth*searchAmount:motionEnabled?.06f*hover:0));
        }
        internal void DrawHeldOutline(int type,Transform toy,float opacity)
        {
            if(!view || !view.isActiveAndEnabled)return;
            var model=art.toys[type];var matrix=toy.localToWorldMatrix*model.MeshMatrix;
            handProps.SetFloat(Opacity,.83f*opacity);handProps.SetVector(CenterWS,matrix.MultiplyPoint3x4(model.mesh.bounds.center));
            DrawCue(type,matrix,hoverMaterial,handProps);
        }
        internal void ShineOnLanding(int id)=>landings.Add((id,Time.time));
        void PrepareStars()
        {
            // One tiny billboard mesh for all landings. Its white centres stay visible on dark toys.
            var points=new List<Vector3>();
            var colors=new List<Color32>();
            var triangles=new List<int>();
            void Star(float x,float y,float size)
            {
                int first=points.Count;
                var center=new Vector3(x,y,0);
                points.Add(center);colors.Add(Color.white);
                for(int i=0;i<8;i++)
                {
                    float angle=i*Mathf.PI*.25f;
                    var ray=new Vector3(Mathf.Cos(angle)*.77f,Mathf.Sin(angle),0);
                    points.Add(center+ray*(size*(i%2==0?1:.32f)));
                    colors.Add(new Color32(255,195,31,255));
                    triangles.Add(first);triangles.Add(first+1+(i+1)%8);triangles.Add(first+1+i);
                }
            }
            Star(-.44f,.23f,.17f);Star(.34f,.40f,.21f);Star(.51f,-.10f,.12f);Star(-.28f,-.32f,.09f);
            stars=new Mesh{name="Landing sparkles"};
            stars.SetVertices(points);stars.SetColors(colors);stars.SetTriangles(triangles,0);
            stars.UploadMeshData(true);
            starMaterial=new Material(Shader.Find("Sprites/Default")){enableInstancing=true};
        }
        void DrawLandings()
        {
            for(int i=landings.Count-1;i>=0;i--)
            {
                var (id,start)=landings[i];
                ref var toy=ref entries[id];
                float t=(Time.time-start)/.64f;
                if(t>=1 || toy.hidden || toy.state!=PandaDisplayState.Placed){landings.RemoveAt(i);continue;}
                glossProps.SetVector(CenterWS,toy.center);
                glossProps.SetVector(Shine,new Vector4(1/Mathf.Max(.01f,toy.size.x),1/Mathf.Max(.01f,toy.size.y),
                    motionEnabled?Mathf.Lerp(-.86f,.86f,t):0,1-Mathf.SmoothStep(0,1,t)));
                DrawCue(toy.type,toy.meshMatrix,glossMaterial,glossProps);
                if(!motionEnabled)continue;
                if(!stars)PrepareStars();
                float pulse=Mathf.Sin(Mathf.PI*Mathf.Pow(t,.72f));
                float span=Mathf.Max(toy.size.x,toy.size.y);
                var center=toy.center-view.transform.forward*(toy.size.z*.5f);
                var pose=Matrix4x4.TRS(center,view.transform.rotation,Vector3.one*(span*(.72f+.58f*t)));
                glossProps.SetColor("_Color",new Color(1,1,1,Mathf.Min(1,1.65f*pulse)));
                Graphics.DrawMesh(stars,pose,starMaterial,0,view,0,glossProps,ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
            }
        }
        void UpdateToyRhythm()
        {
            motionEnabled=!PandaSkin.ReducedMotion;
            float t=Mathf.Clamp01((Time.unscaledTime-searchStarted)/.2f);
            searchAmount=search<0?0:motionEnabled?1-(1-t)*(1-t)*(1-t):1;
            farProps.SetVector("_SearchPose",new Vector4(SearchGrowth*searchAmount,SearchRise*searchAmount,0,0));
            DrawLandings();
            float blend=FocusBlend;
            focusAmount=Mathf.Lerp(focusStart,1,blend);previousFocusAmount=fadingStart*(1-blend);
            farProps.SetVector("_HoverIds",new Vector4(focus,fadingFocus,motionEnabled?focusAmount:0,motionEnabled?previousFocusAmount:0));
            if(!motionEnabled && confetti && confetti.isPlaying)confetti.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        Matrix4x4 ToyPose(int id)
        {
            ref var e=ref entries[id];var m=e.meshMatrix;
            if(e.state!=PandaDisplayState.Loose)return m;
            if(e.type==search)
                return Matrix4x4.Translate(ToyCenter(id))*Matrix4x4.Scale(Vector3.one*(1+SearchGrowth*searchAmount))*Matrix4x4.Translate(-e.center)*m;
            if(!motionEnabled)return m;
            float hover=id==focus?focusAmount:id==fadingFocus?previousFocusAmount:0;
            if(hover<=0)return m;
            float scale=1+.06f*hover;
            var pivot=e.center-Vector3.up*(e.size.y*.5f);
            return Matrix4x4.Translate(pivot)*Matrix4x4.Scale(Vector3.one*scale)*Matrix4x4.Translate(-pivot)*m;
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
            landings.Clear();
            if(stars)Destroy(stars);
            if(starMaterial)Destroy(starMaterial);
            if(glossMaterial)Destroy(glossMaterial);
            if(confettiMaterial)Destroy(confettiMaterial);
        }
    }
}

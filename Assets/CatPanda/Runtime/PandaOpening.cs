using System;
using DG.Tweening;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

namespace CatPanda
{
    public sealed partial class PandaServices
    {
        // Read the small language table independently of network and commerce startup.
        internal static void PreparePreviewLanguage()
        {
            if(!CurrentFont)LoadLanguage(PlayerPrefs.GetString(LanguageKey,DeviceCode(Application.systemLanguage)));
        }
    }

    public sealed class PandaOpening : MonoBehaviour
    {
        const int PreviewLayer=30;
        const int ShakeChannel=1<<11;
        const double LoadingHintDelay=.4;
        public bool Opaque {get;private set;}
        Camera view;
        GameObject stage,skip;
        CanvasGroup curtain;
        Text loading;
        CinemachineCamera introCamera;
        CinemachineImpulseListener listener;
        CinemachineImpulseSource source;
        Sequence shot;
        Tween fading;
        readonly System.Collections.Generic.List<Mesh> previewMeshes=new System.Collections.Generic.List<Mesh>(2);
        bool closing,revealing;
        double blackSince;
        readonly Vector3 origin=new Vector3(0,220,0);

        public void Begin(Camera camera,bool showIntro)
        {
            view=camera;
            PandaServices.PreparePreviewLanguage();
            BuildOverlay();
            if(!showIntro){Black();return;}
            var prefab=Resources.Load<GameObject>("CatPanda/Opening/Showcase");
            if(!prefab){Debug.LogWarning("Opening preview is unavailable; loading the floor.");Black();return;}
            stage=Instantiate(prefab,origin,Quaternion.identity,transform);
            foreach(var t in stage.GetComponentsInChildren<Transform>(true))t.gameObject.layer=PreviewLayer;
            foreach(var label in stage.GetComponentsInChildren<Text>(true))
            {
                if(PandaServices.CurrentFont)label.font=PandaServices.CurrentFont;
                if(label.name=="Toy name")label.text=PandaServices.Translate(label.text);
            }
            view.enabled=true;view.cullingMask=1<<PreviewLayer;view.clearFlags=CameraClearFlags.SolidColor;
            view.backgroundColor=new Color32(247,211,163,255);view.nearClipPlane=.04f;view.farClipPlane=20;
            var brain=view.GetComponent<CinemachineBrain>();if(!brain)brain=view.gameObject.AddComponent<CinemachineBrain>();
            brain.IgnoreTimeScale=true;
            var rig=new GameObject("Shelf close-up",typeof(CinemachineCamera));rig.transform.SetParent(transform,false);
            var position=origin+new Vector3(-.18f,2.04f,-5.6f);
            var rotation=Quaternion.Euler(10.4f,1.1f,0);
            rig.transform.SetPositionAndRotation(position,rotation);view.transform.SetPositionAndRotation(position,rotation);
            introCamera=rig.GetComponent<CinemachineCamera>();introCamera.Priority=30;
            var lens=introCamera.Lens;lens.FieldOfView=Mathf.Max(28,2*Mathf.Atan(2.65f/(5.6f*Mathf.Max(.5f,view.aspect)))*Mathf.Rad2Deg);
            lens.NearClipPlane=.04f;lens.FarClipPlane=20;introCamera.Lens=lens;
            listener=rig.AddComponent<CinemachineImpulseListener>();listener.ChannelMask=ShakeChannel;listener.Gain=1;
            source=stage.AddComponent<CinemachineImpulseSource>();
            var def=source.ImpulseDefinition;
            def.ImpulseChannel=ShakeChannel;def.ImpulseType=CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            def.ImpulseShape=CinemachineImpulseDefinition.ImpulseShapes.Custom;def.ImpulseDuration=1.12f;
            def.CustomImpulseShape=new AnimationCurve(new Keyframe(0,0),new Keyframe(.10f,.46f),new Keyframe(.22f,-.36f),
                new Keyframe(.39f,.95f),new Keyframe(.53f,-.66f),new Keyframe(.68f,.39f),new Keyframe(.84f,-.21f),new Keyframe(1,0));
            skip.SetActive(true);curtain.alpha=0;loading.gameObject.SetActive(false);
            shot=DOTween.Sequence().SetUpdate(true);
            shot.Insert(0,rig.transform.DOMoveX(position.x+.15f,1.4f).SetEase(Ease.InOutSine));
            shot.InsertCallback(1.45f,()=>{
                if(!PandaSkin.ReducedMotion)source.GenerateImpulseWithVelocity(new Vector3(.085f,.026f,0));
            });
            var moving=stage.transform.Find("Falling toys");
            foreach(var part in stage.GetComponentsInChildren<MeshFilter>())
            {
                if(!part.name.EndsWith(" stocked",StringComparison.Ordinal))continue;
                var stock=part.GetComponent<PandaOpeningStock>();
                if(stock && stock.Prepare(view))
                {
                    if(moving)
                    {
                        string foregroundName="Falling "+part.name.Substring(0,part.name.Length-" stocked".Length);
                        foreach(Transform toy in moving)if(toy.name==foregroundName)toy.gameObject.SetActive(false);
                    }
                    shot.Insert(1.46f,DOTween.To(()=>0f,stock.SetFall,.98f,.98f).SetEase(Ease.Linear));
                }
                else AddStockFall(part);
            }
            if(moving)for(int i=0;i<moving.childCount;i++)
            {
                var toy=moving.GetChild(i);
                if(!toy.gameObject.activeSelf)continue;
                var dest=new Vector3(toy.position.x+(i%2==0?.09f:-.12f),origin.y+.17f,toy.position.z-.46f);
                shot.Insert(1.45f+i*.075f,toy.DOJump(dest,.16f,1,.64f).SetEase(Ease.InQuad));
                shot.Insert(1.45f+i*.075f,toy.DOLocalRotate(new Vector3(10,0,(i%2==0?14:-18)),.64f));
            }
            shot.InsertCallback(2.78f,()=>Close(false));
        }
        // The two display batches contain four vertices per toy. Animate their shared
        // mesh directly for one second; gameplay stock never needs intro physics.
        void AddStockFall(MeshFilter part)
        {
            var mesh=part.mesh;
            previewMeshes.Add(mesh);
            mesh.MarkDynamic();
            var vertices=mesh.vertices;
            var output=new Vector3[vertices.Length];
            int count=vertices.Length/4;
            var starts=new Vector3[count];
            var ends=new Vector3[count];
            var delays=new float[count];
            var turns=new float[count];
            var random=new System.Random(count);
            for(int i=0;i<count;i++)
            {
                var center=(vertices[i*4]+vertices[i*4+2])*.5f;
                starts[i]=center;
                ends[i]=new Vector3(center.x+Mathf.Lerp(-.67f,.67f,(float)random.NextDouble()),
                    .15f+(float)random.NextDouble()*.11f, -1.1f-(float)random.NextDouble()*.98f);
                delays[i]=(float)random.NextDouble()*.2f;
                turns[i]=Mathf.Lerp(-.85f,.85f,(float)random.NextDouble());
            }
            var sign=stage.transform.Find(part.name.Substring(0,part.name.Length-" stocked".Length)+" sign/Stock count");
            var label=sign?sign.GetComponent<Text>():null;
            int previous=-1,total=count+2;
            shot.Insert(1.46f,DOTween.To(()=>0f,elapsed=>{
                int left=0;
                for(int i=0;i<count;i++)
                {
                    float t=Mathf.Clamp01((elapsed-delays[i])/.78f);
                    if(t<.09f)left++;
                    float travel=1-(1-t)*(1-t);
                    var center=Vector3.Lerp(starts[i],ends[i],travel);
                    center.y=Mathf.Lerp(starts[i].y,ends[i].y,t*t)+Mathf.Sin(t*Mathf.PI)*.20f;
                    float angle=turns[i]*travel;
                    float sin=Mathf.Sin(angle),cos=Mathf.Cos(angle);
                    for(int j=0;j<4;j++)
                    {
                        int v=i*4+j;var offset=vertices[v]-starts[i];
                        output[v]=center+new Vector3(offset.x*cos-offset.y*sin,offset.x*sin+offset.y*cos,offset.z);
                    }
                }
                mesh.vertices=output;
                if(label)
                {
                    if(elapsed<.08f)left+=2;
                    if(previous!=left){label.text=left+" / "+total;previous=left;}
                }
            },.98f,.98f).SetEase(Ease.Linear));
            var bounds=mesh.bounds;bounds.Encapsulate(new Vector3(bounds.center.x,-.2f,-2.5f));bounds.Expand(new Vector3(1.6f,.6f,0));
            mesh.bounds=bounds;
        }
        void Update()
        {
            if(Opaque)
            {
                if(!revealing && !loading.gameObject.activeSelf && Time.realtimeSinceStartupAsDouble-blackSince>=LoadingHintDelay)
                    loading.gameObject.SetActive(true);
                return;
            }
            if(closing||!skip||!skip.activeInHierarchy)return;
            if(Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.Space))Close(true);
            if(Input.GetMouseButtonDown(0)&&HitSkip(Input.mousePosition))Close(true);
            for(int i=0;i<Input.touchCount;i++)
            {
                var t=Input.GetTouch(i);if(t.phase==TouchPhase.Began&&HitSkip(t.position))Close(true);
            }
        }
        bool HitSkip(Vector2 p)=>RectTransformUtility.RectangleContainsScreenPoint((RectTransform)skip.transform,p,null);
        void Close(bool skipped)
        {
            if(closing||Opaque)return;
            closing=true;skip.SetActive(false);
            if(skipped){PandaServices.IntroSkipped(shot.Elapsed());if(listener)listener.enabled=false;shot?.Pause();}
            fading=DOTween.To(()=>curtain.alpha,a=>curtain.alpha=a,1,.25f).SetUpdate(true).OnComplete(Black);
        }
        void Black()
        {
            curtain.alpha=1;skip.SetActive(false);loading.gameObject.SetActive(false);
            blackSince=Time.realtimeSinceStartupAsDouble;
            if(listener)listener.enabled=false;
            if(introCamera)introCamera.gameObject.SetActive(false);
            if(stage){stage.SetActive(false);Destroy(stage);}
            Opaque=true;
        }
        public void Reveal(Camera gameplayCamera,Action onPlayable)
        {
            if(revealing||!Opaque)return;
            revealing=true;loading.gameObject.SetActive(false);
            if(view!=gameplayCamera)
            {
                view.enabled=false;var ears=view.GetComponent<AudioListener>();if(ears)ears.enabled=false;
            }
            gameplayCamera.enabled=true;
            var gameEars=gameplayCamera.GetComponent<AudioListener>();if(gameEars)gameEars.enabled=true;
            fading=DOTween.To(()=>curtain.alpha,a=>curtain.alpha=a,0,.30f).SetUpdate(true)
                .OnComplete(()=>{curtain.gameObject.SetActive(false);onPlayable?.Invoke();});
        }
        void BuildOverlay()
        {
            var root=new GameObject("Intro transition",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            root.transform.SetParent(transform,false);var canvas=root.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=800;
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
            var cover=Rect("Fade",root.transform,Vector2.zero,Vector2.one);var fill=cover.gameObject.AddComponent<Image>();fill.color=Color.black;fill.raycastTarget=false;
            curtain=cover.gameObject.AddComponent<CanvasGroup>();curtain.blocksRaycasts=false;
            loading=Label("Loading",cover, new Vector2(.22f,.07f),new Vector2(.78f,.16f),PandaServices.Translate("Loading"),24);
            var box=Rect("Skip",root.transform,new Vector2(.80f,.075f),new Vector2(.965f,.17f));skip=box.gameObject;
            var bg=box.gameObject.AddComponent<Image>();bg.color=new Color32(40,22,22,218);bg.raycastTarget=false;
            PandaSkin.Decorate(bg,"Red");
            var skipText=Label("Label",box,new Vector2(.12f,.12f),new Vector2(.88f,.88f),PandaServices.Translate("Skip"),25);
            PandaSkin.Outline(skipText);
            skip.SetActive(false);
        }
        static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);
            r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;return r;
        }
        static Text Label(string name,Transform parent,Vector2 min,Vector2 max,string value,int size)
        {
            var label=Rect(name,parent,min,max).gameObject.AddComponent<Text>();
            label.font=PandaServices.CurrentFont?PandaServices.CurrentFont:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.alignment=TextAnchor.MiddleCenter;label.fontSize=size;label.text=value;label.color=Color.white;label.raycastTarget=false;return label;
        }
        void OnDestroy()
        {
            shot?.Kill();fading?.Kill();
            foreach(var mesh in previewMeshes)if(mesh)Destroy(mesh);
        }
    }
}

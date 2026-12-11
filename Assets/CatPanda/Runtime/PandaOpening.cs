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
        const float CloseUpAt=1.48f;
        const float SideCut=2.82f;
        const float QuakeAt=3.22f;
        const float AudioImpactAt=2.02f;
        const float ShakeDuration=2.30f;
        const float MinimumShot=5.40f;
        const double LoadingHintDelay=.4;
        public bool Opaque {get;private set;}
        Camera view;
        GameObject stage,skip;
        CanvasGroup curtain;
        Text loading;
        CinemachineCamera introCamera;
        CinemachineImpulseListener listener;
        CinemachineImpulseManager.ImpulseEvent quake;
        Sequence shot;
        Tween fading;
        PandaOpeningStock[] stock;
        Vector3 closeUpTarget;
        CinemachineImpulseSource source;
        bool reduced;
        float shotEnd;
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
            var rig=new GameObject("Aisle tracking camera",typeof(CinemachineCamera));
            rig.transform.SetParent(transform,false);
            introCamera=rig.GetComponent<CinemachineCamera>();introCamera.Priority=30;
            var lens=introCamera.Lens;lens.NearClipPlane=.04f;lens.FarClipPlane=24;introCamera.Lens=lens;
            reduced=PandaSkin.ReducedMotion;
            listener=rig.AddComponent<CinemachineImpulseListener>();
            listener.ChannelMask=ShakeChannel;listener.Gain=1;listener.UseCameraSpace=true;
            source=stage.AddComponent<CinemachineImpulseSource>();
            var def=source.ImpulseDefinition;
            def.ImpulseChannel=ShakeChannel;def.ImpulseType=CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            def.ImpulseShape=CinemachineImpulseDefinition.ImpulseShapes.Custom;def.ImpulseDuration=ShakeDuration;
            def.CustomImpulseShape=new AnimationCurve(
                new Keyframe(0,0),new Keyframe(.038f,-.62f),new Keyframe(.082f,1),new Keyframe(.14f,-.82f),
                new Keyframe(.21f,.53f),new Keyframe(.28f,-.32f),new Keyframe(.34f,.46f),new Keyframe(.40f,-.58f),
                new Keyframe(.47f,.35f),new Keyframe(.54f,-.21f),new Keyframe(.62f,.25f),
                new Keyframe(.70f,-.14f),new Keyframe(.80f,.09f),new Keyframe(.91f,-.035f),new Keyframe(1,0));
            stock=stage.GetComponentsInChildren<PandaOpeningStock>();
            shotEnd=MinimumShot;
            foreach(var rack in stock)
            {
                rack.Prepare(view,reduced);
                shotEnd=Mathf.Max(shotEnd,QuakeAt+rack.SettledAt+.55f);
            }
            closeUpTarget=FindCloseUpTarget();
            SampleShot(0);
            view.transform.SetPositionAndRotation(rig.transform.position,rig.transform.rotation);
            skip.SetActive(true);curtain.alpha=0;loading.gameObject.SetActive(false);
            if(PlayerPrefs.GetInt("CatPanda.Sound",1)!=0)
            {
                var clip=Resources.Load<AudioClip>("CatPanda/Opening/Rack tremor");
                if(clip)
                {
                    var audio=stage.AddComponent<AudioSource>();audio.playOnAwake=false;
                    audio.spatialBlend=0;audio.clip=clip;audio.PlayDelayed(QuakeAt-AudioImpactAt);
                }
            }
            shot=DOTween.Sequence().SetUpdate(true);
            shot.Append(DOTween.To(()=>0f,SampleShot,shotEnd,shotEnd).SetEase(Ease.Linear));
            shot.AppendCallback(()=>Close(false));
        }

        static float ShotEase(float from,float to,float time)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,time));

        Vector3 FindCloseUpTarget()
        {
            // Follow one actual front-row toy in the first bay to move.
            PandaOpeningStock first=null;
            foreach(var bay in stock)
                if(bay.centers.Length>0 && (!first||bay.waveDelay<first.waveDelay))first=bay;
            if(!first)return new Vector3(0,1.45f,-.15f);
            Vector3 seat=first.centers[0];
            foreach(var c in first.centers)
            {
                bool sameDeck=Mathf.Abs(c.y-seat.y)<.01f;
                bool sameRow=Mathf.Abs(c.z-seat.z)<.01f;
                if(c.y>seat.y+.01f || (sameDeck && (c.z<seat.z-.01f || (sameRow && Mathf.Abs(c.x)<Mathf.Abs(seat.x)))))
                    seat=c;
            }
            return first.transform.TransformPoint(seat+Vector3.up*first.toySize.y*.12f)-origin;
        }

        void SampleShot(float time)
        {
            float tremor=time-QuakeAt;
            foreach(var rack in stock)rack.Sample(tremor);
            Vector3 aim;
            float angle,reach,height,fov,dutch=0;
            if(reduced)
            {
                aim=new Vector3(0,.90f,-1.2f);
                angle=18;reach=6.1f;height=2.1f;fov=38;
            }
            else if(time<CloseUpAt)
            {
                // Pass the island displays on the way into the fully stocked wall aisle.
                float u=ShotEase(0,CloseUpAt,time);
                aim=new Vector3(.26f-.23f*u,1.90f-.48f*u,-.68f+.47f*u);
                angle=Mathf.Lerp(23,8,u);reach=Mathf.Lerp(12.4f,8.15f,u);
                height=Mathf.Lerp(3.45f,2.24f,u);fov=Mathf.Lerp(46,38,u);
            }
            else if(time<SideCut)
            {
                float u=ShotEase(CloseUpAt,SideCut,time);
                aim=closeUpTarget+Vector3.right*Mathf.Lerp(-.035f,.017f,u);
                angle=Mathf.Lerp(14f,4f,u);reach=Mathf.Lerp(.95f,.76f,u);
                height=aim.y+Mathf.Lerp(.075f,.035f,u);fov=32f;
            }
            else
            {
                // Cut across the aisle, track the leading edge of the spill, then settle on the floor.
                float push=ShotEase(SideCut,QuakeAt+.35f,time);
                float follow=ShotEase(QuakeAt+.32f,QuakeAt+1.99f,time);
                float coast=ShotEase(QuakeAt+1.40f,shotEnd-.50f,time);
                aim=new Vector3(.24f-.24f*follow,1.22f-.58f*follow,-.08f-.94f*follow-.42f*coast);
                angle=39+3f*push-17f*follow-3f*coast;
                reach=4.76f-.20f*push+.52f*follow+1.14f*coast;
                height=1.30f+.12f*push-.57f*follow+.78f*coast;
                fov=36f+4.5f*follow;
                if(tremor>0 && tremor<ShakeDuration)
                {
                    float pulse=Mathf.SmoothStep(0,1,tremor/.12f)*Mathf.Exp(-1.47f*tremor)
                        *(1-ShotEase(ShakeDuration-.3f,ShakeDuration,tremor));
                    dutch=pulse*(3.9f*Mathf.Sin(tremor*15f)+.9f*Mathf.Sin(tremor*26f));
                    height+=pulse*.052f*Mathf.Sin(tremor*23.1f);
                    if(quake==null)
                    {
                        quake=source.ImpulseDefinition.CreateAndReturnEvent(source.transform.position,new Vector3(.215f,-.13f,.045f));
                        quake.Envelope.HoldForever=true;
                    }
                    quake.StartTime=CinemachineImpulseManager.Instance.CurrentTime-tremor;
                }
            }
            if(tremor<=0 || tremor>=ShakeDuration)StopQuake();
            // Preserve horizontal coverage on narrower landscape tablets.
            float horizontalFit=Mathf.Max(1,1.65f/Mathf.Max(.1f,view.aspect));
            fov=2*Mathf.Atan(Mathf.Tan(fov*.5f*Mathf.Deg2Rad)*horizontalFit)*Mathf.Rad2Deg;
            var offset=Quaternion.Euler(0,-angle,0)*Vector3.back*reach;
            var position=aim+offset;position.y=height;
            introCamera.transform.SetPositionAndRotation(origin+position,Quaternion.LookRotation(aim-position,Vector3.up));
            var lens=introCamera.Lens;lens.FieldOfView=fov;lens.Dutch=dutch;introCamera.Lens=lens;
        }

        void StopQuake()
        {
            if(quake==null)return;
            quake.Envelope.HoldForever=false;
            quake.StartTime=CinemachineImpulseManager.Instance.CurrentTime-ShakeDuration;
            quake=null;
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
            if(skipped)
            {
                PandaServices.IntroSkipped(shot.Elapsed());shot.Pause();StopQuake();
                if(listener)listener.enabled=false;
                var audio=stage.GetComponent<AudioSource>();
                if(audio)
                {
                    audio.Stop();
                    var tap=Resources.Load<AudioClip>("CatPanda/ActionAudio/ButtonRoundPop");
                    if(tap && PlayerPrefs.GetInt("CatPanda.Sound",1)!=0)audio.PlayOneShot(tap,.72f);
                }
            }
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
            var box=Rect("Skip",root.transform,new Vector2(.86f,.040f),new Vector2(.985f,.15f));skip=box.gameObject;
            var badge=Rect("Skip background",box,new Vector2(.14f,.16f),new Vector2(.94f,.79f));
            var bg=badge.gameObject.AddComponent<Image>();bg.color=new Color32(28,25,31,165);bg.raycastTarget=false;

            var skipText=Label("Label",badge,Vector2.zero,Vector2.one,PandaServices.Translate("Skip"),20);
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
            StopQuake();

        }
    }
}

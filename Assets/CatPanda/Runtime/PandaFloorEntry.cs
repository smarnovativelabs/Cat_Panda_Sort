using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatPanda
{
    [DefaultExecutionOrder(-400)]
    public sealed class PandaFloorEntry : MonoBehaviour
    {
        // The 40 x 38 m L-shaped floor has a 55 m diagonal. Allow room for the outer walls.
        public const float ShopFarClip = 60f;
        public bool Ready { get; private set; }
        public bool Playable { get; private set; }
        public Camera View { get; private set; }
        public PandaFloor Floor { get; private set; }
        public PandaWorld World { get; private set; }
        public PandaPlayer Player { get; private set; }
        float nextPoseSave;
        AudioListener ears;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void DirectPlay()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=PandaBoot.ShopScene || FindFirstObjectByType<PandaFloorEntry>())return;
            new GameObject("Floor 1 gameplay").AddComponent<PandaFloorEntry>();
        }

        void Awake()
        {
            foreach(var obj in gameObject.scene.GetRootGameObjects())
            {
                foreach(var candidate in obj.GetComponentsInChildren<Camera>(true))
                {
                    if(candidate.CompareTag("MainCamera")){View=candidate;break;}
                }
                if(View)break;
            }
            if(!View)
            {
                var obj=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener));
                obj.transform.SetParent(transform,false);obj.tag="MainCamera";View=obj.GetComponent<Camera>();
            }
            ears=View.GetComponent<AudioListener>();
            if(!ears)ears=View.gameObject.AddComponent<AudioListener>();
            if(PandaBoot.Active){View.enabled=false;ears.enabled=false;PandaBoot.Active.Register(this);}
        }

        IEnumerator Start()
        {
            var request=Resources.LoadAsync<TextAsset>("CatPanda/Floor1");
            var visuals=Resources.LoadAsync<PandaArt>("CatPanda/Art");
            yield return request;
            var layout=request.asset as TextAsset;
            if(!layout){Debug.LogError("Missing Resources/CatPanda/Floor1.bytes");yield break;}
            Floor=new PandaFloor(layout.bytes,PandaBoot.SaveFile);
            yield return visuals;
            if(!visuals.asset){Debug.LogError("Missing Resources/CatPanda/Art.asset");yield break;}
            var actor=new GameObject("Sorting Player");actor.transform.SetParent(transform,false);
            actor.transform.SetPositionAndRotation(Floor.PlayerPosition,Quaternion.Euler(0,Floor.PlayerLook.x,0));
            View.transform.SetParent(actor.transform,false);
            View.transform.localPosition=Vector3.up*PandaPlayer.EyeHeight;
            View.transform.localRotation=Quaternion.Euler(Floor.PlayerLook.y,0,0);
            View.orthographic=false;View.fieldOfView=65;View.nearClipPlane=.04f;
            View.farClipPlane=ShopFarClip;View.useOcclusionCulling=true;View.cullingMask=~0;
            EnsureFloorColliders();
            Player=actor.AddComponent<PandaPlayer>();Player.enabled=false;
            World=gameObject.AddComponent<PandaWorld>();World.enabled=false;
            var firstView=Floor.PlayerPosition+Vector3.up*PandaPlayer.EyeHeight;
            if(PandaBoot.Active)yield return World.PrepareFirstView(Floor,firstView);
            else World.Begin(Floor,firstView);
            // Journalled receipts also seed returning players once, without changing earlier cash debits on replay.
            Floor.GrantStarterBoosters();
            Player.Begin(Floor,World,View);
            Ready=World.FirstViewReady;
            if(!PandaBoot.Active){SceneVisible();StartControls();}
        }

        void EnsureFloorColliders()
        {
            // The authored environment has perimeter boxes; add a walkable base only where missing.
            Physics.SyncTransforms();
            AddFootprint(new Vector3(-.12f,-.08f,9.48f),new Vector3(27.8f,.16f,19.11f));
            AddFootprint(new Vector3(-6.1f,-.08f,28.37f),new Vector3(40.05f,.16f,19.04f));
        }
        void AddFootprint(Vector3 center,Vector3 size)
        {
            if(Physics.Raycast(center+Vector3.up*.36f,Vector3.down,out var hit,.60f,~0,QueryTriggerInteraction.Ignore) &&
               Mathf.Abs(hit.point.y)<.075f && hit.normal.y>.8f)return;
            var obj=new GameObject("Walkable floor");obj.transform.SetParent(transform,false);obj.transform.position=center;
            obj.isStatic=true;obj.AddComponent<BoxCollider>().size=size;
        }
        internal void SceneVisible(){View.enabled=true;ears.enabled=true;World.enabled=true;}
        internal void StartControls()
        {
            if(Playable)return;
            Playable=true;Player.enabled=true;
            PandaServices.Bind(Player,Floor.SupplyBalance,Floor.GrantSupply);
            PandaServices.LanguageChanged+=RefreshSigns;
            RefreshSigns();
        }
        void RefreshSigns()
        {
            World.LabelFont=PandaServices.CurrentFont;
            // DisplayName is also requested by the player's translated HUD; avoid shaping Arabic twice.
            World.RefreshSigns();
        }
        void Update()
        {
            if(Playable && Time.unscaledTime>=nextPoseSave)
            {
                nextPoseSave=Time.unscaledTime+3f;SavePose();
                if(Time.unscaledTime-Player.LastControlTime>=2f)Floor.CompactIfNeeded();
            }
        }
        void SavePose()
        {
            if(!Playable||Floor==null||!Player||!View)return;
            Floor.RememberPlayer(Player.transform.position,Player.LookAngles);
        }
        void SaveBeforeLeaving()
        {
            SavePose();
            Floor?.CompactIfNeeded();
        }
        void OnApplicationPause(bool paused){if(paused)SaveBeforeLeaving();}
        void OnApplicationQuit(){SaveBeforeLeaving();}
        void OnDestroy()
        {
            SaveBeforeLeaving();PandaServices.LanguageChanged-=RefreshSigns;
            if(Player)PandaServices.Unbind(Player);
            Floor?.Dispose();
        }
    }
}

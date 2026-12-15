using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatPanda
{
    [DisallowMultipleComponent]
    public sealed class PandaBoot : MonoBehaviour
    {
        public const string ShopScene = "Assets/Scenes/Panda_Sort.unity";
        public const string StartScene = "Assets/CatPanda/Scenes/Bootstrap.unity";
        internal const string IntroKey = "CatPanda.Intro.Floor1";
        public static PandaBoot Active { get; private set; }
        internal static string SaveFile
        {
            get
            {
#if UNITY_EDITOR
                if(Application.isBatchMode)
                {
                    var qa=System.Environment.GetEnvironmentVariable("CATPANDA_QA_JOURNAL");
                    if(!string.IsNullOrEmpty(qa))return qa;
                }
#endif
                return Path.Combine(Application.persistentDataPath,"CatPanda","floor1-v1.journal");
            }
        }
        PandaOpening opening;
        PandaFloorEntry floor;
        AsyncOperation loading;
        ThreadPriority previousPriority;
        bool priorityChanged;

        void Awake()
        {
            if(Active && Active!=this){Destroy(gameObject);return;}
            Active=this;
        }
        IEnumerator Start()
        {
            if(Active!=this)yield break;
            var view=GetComponentInChildren<Camera>(true);
            if(!view)
            {
                var rig=new GameObject("Intro Camera",typeof(Camera),typeof(AudioListener));
                rig.transform.SetParent(transform,false);view=rig.GetComponent<Camera>();
            }
            view.tag="MainCamera";
            Application.targetFrameRate=60;
            var services=PandaServices.EnsureStarted();
            bool show=!PlayerPrefs.HasKey(IntroKey) && !(File.Exists(SaveFile) && new FileInfo(SaveFile).Length>4);
            opening=gameObject.AddComponent<PandaOpening>();
            opening.Begin(view,show);
            if(opening.Opaque)opening.ReportLoading(0);
            // Let the lightweight camera present a frame before the heavy scene activation.
            yield return null;
            previousPriority=Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority=ThreadPriority.Low;
            priorityChanged=true;
            loading=SceneManager.LoadSceneAsync(ShopScene,LoadSceneMode.Additive);
            if(loading==null){Debug.LogError("Floor 1 is absent from build settings.");yield break;}
            // Keep the authored scene's activation and component startup behind the
            // opaque transition. The asynchronous scene read runs throughout the shot.
            loading.allowSceneActivation=false;
            while(!opening.Opaque)yield return null;
            // Read the scene while checking connectivity, but never activate it offline.
            while(services.ConnectionBlocked || loading.progress<.9f)
            {
                opening.ReportLoading(.84f*loading.progress/.9f);
                yield return null;
            }
            RestorePriority();
            opening.ReportLoading(.84f);
            loading.allowSceneActivation=true;
            while(!loading.isDone)yield return null;
            opening.ReportLoading(.92f);
            while(!floor || !floor.Ready || services.ConnectionBlocked)yield return null;
            opening.ReportLoading(1);
            SceneManager.SetActiveScene(floor.gameObject.scene);
            floor.SceneVisible();
            opening.Reveal(floor.View,()=>{
                PlayerPrefs.SetInt(IntroKey,1);PlayerPrefs.Save();
                floor.StartControls();
                var intro=gameObject.scene;
                if(intro.IsValid() && intro.isLoaded && intro!=floor.gameObject.scene)
                    SceneManager.UnloadSceneAsync(intro);
            });
        }
        internal void Register(PandaFloorEntry entry){floor=entry;}
        void RestorePriority()
        {
            if(!priorityChanged)return;
            Application.backgroundLoadingPriority=previousPriority;
            priorityChanged=false;
        }
        void OnDestroy()
        {
            RestorePriority();
            if(Active==this)Active=null;
        }
    }
}

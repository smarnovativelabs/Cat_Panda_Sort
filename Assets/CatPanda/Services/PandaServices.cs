using System;
using UnityEngine;

namespace CatPanda
{
    public enum SupplyKind { Cash, Search, Magnet, Slot }

    [Serializable]
    internal sealed class PandaGameplayEvent
    {
        public int floorId=1, sortedCount, rackId=-1, itemCount;
        public string toyType,qualityTier,booster,tutorialStep,milestone,screen,reason,lastAction;
        public int carriedCount=-1;
        public double elapsedSeconds;
    }

    [DefaultExecutionOrder(-900)]
    public sealed partial class PandaServices : MonoBehaviour
    {
        public static PandaServices Instance { get; private set; }
        public InternetConnectivity internet { get; private set; }
        public static event Action<string,string,double> EventObserved;
        public static event Action QualityChanged;
        public PandaPlayer Player { get; private set; }
        Func<string,int> balance;
        Func<string,int,string,bool> grant;
        bool menu, choosingLanguage, reviewOnDismiss;
        int closedFrame=-1;
        float playedSeconds;
        bool backgrounded;
        string lastAction;
        static double pendingIntroSkip=-1;
        LabServiceSettings settings;
#if CATPANDA_LIVE_SERVICES
        SupplyCommerce commerce;
#endif
        public bool Initialized => Player && grant!=null && balance!=null;
        public bool CanInterruptGameplay => Initialized && !ConnectionBlocked && Player.isActiveAndEnabled && !menu && !choosingLanguage && !TutorialActive;
        public int RemainingSlotUpgrades => balance==null?0:Mathf.Max(0,balance("Slot"));
        internal static PandaServices EnsureStarted()
        {
            return Instance?Instance:new GameObject("Cat Panda Services").AddComponent<PandaServices>();
        }
        public static void Bind(PandaPlayer player,Func<string,int> balance,Func<string,int,string,bool> grant)
        {
            if(!player || balance==null || grant==null)throw new ArgumentNullException();
            var self=EnsureStarted();
            if(self.Player)Unbind(self.Player);
            self.Player=player;self.balance=balance;self.grant=grant;
#if CATPANDA_LIVE_SERVICES
            // Start commerce with the player session, after the opening and network check.
            if(!self.commerce)
            {
                self.commerce=self.gameObject.AddComponent<SupplyCommerce>();
                self.commerce.settings=self.settings;
                self.commerce.StatusChanged+=self.OnStatus;
            }
#endif
            self.RecoverReward();
            player.Translate=Translate;player.SettingsRequested=self.OpenSettings;
            player.CatalogueRequested=()=>self.OpenExtraPage(Page.Catalogue);
            player.CapacityRequested=()=>self.OpenExtraPage(Page.Capacity);
            player.StoreRequested=()=>self.OpenExtraPage(Page.Store);
            player.CashRequired=self.ShowCashRequired;
            player.RefillRequested=kind=>{self.refillKind=kind;self.OpenExtraPage(Page.Refill);};
            player.ExternalMenuOpen=()=>self.ConnectionBlocked||self.menu||self.closedFrame==Time.frameCount;
            player.RefreshPreferences();
            player.Feedback+=self.OnFeedback;
            self.choosingLanguage=!PlayerPrefs.HasKey(LanguageKey);
            if(self.ConnectionBlocked && self.connectionGate)player.SetMenu(true);
            self.UpdateConnection();
            self.playedSeconds=0;
            self.lastAction="floor_start";
            self.ApplyFonts();
            if(pendingIntroSkip>=0)
            {
                var skipped=self.GameplayData();skipped.elapsedSeconds=pendingIntroSkip;pendingIntroSkip=-1;
                TrackGameplay("intro_skip",skipped);
            }
            self.TrackFirst("floor_start",self.GameplayData());
            self.ScheduleTutorial();
#if CATPANDA_LIVE_SERVICES
            self.commerce.BindSession(self);
#endif
        }
        public static void Unbind(PandaPlayer player)
        {
            if(!Instance||Instance.Player!=player)return;
            var self=Instance;
            self.EndStoreVisit();
            if(player){player.Train(Lesson.None);player.Feedback-=self.OnFeedback;player.SettingsRequested=null;player.CatalogueRequested=null;player.CapacityRequested=null;player.StoreRequested=null;player.CashRequired=null;player.RefillRequested=null;player.ExternalMenuOpen=null;player.Translate=null;if(self.menu)player.SetMenu(false);}
            self.Player=null;self.balance=null;self.grant=null;self.menu=false;self.choosingLanguage=false;self.reviewOnDismiss=false;
            self.DestroyPanel();self.ClearGuidance();
        }
        void Awake()
        {
            if(Instance && Instance!=this){Destroy(gameObject);return;}
            Instance=this;DontDestroyOnLoad(gameObject);
            LoadLanguage(PlayerPrefs.GetString(LanguageKey,DeviceCode(Application.systemLanguage)));
            ApplyQuality(PlayerPrefs.GetString(QualityKey,"Auto"));
            settings=Resources.Load<LabServiceSettings>("CatPanda/ServiceSettings");
            if(!settings) settings=ScriptableObject.CreateInstance<LabServiceSettings>();
#if CATPANDA_LIVE_SERVICES
            var telemetry=gameObject.AddComponent<LabTelemetry>();telemetry.settings=settings;
#endif
            internet=gameObject.AddComponent<InternetConnectivity>();
            internet.Configure(settings.networkProbeUrl,settings.networkProbeSuccessCode,
                settings.networkFallbackProbeUrl,settings.networkFallbackSuccessCode);
            firstCheckStarted=Time.realtimeSinceStartup;
            StartCoroutine(internet.InitializeRoutine());
        }
        void OnDestroy()
        {
            if(Instance!=this)return;
            if(Player)Unbind(Player);
#if CATPANDA_LIVE_SERVICES
            if(commerce)commerce.StatusChanged-=OnStatus;
#endif
            Instance=null;
        }
        void Update()
        {
            UpdateConnection();
            if(ConnectionBlocked)return;
            if(Player && Player.isActiveAndEnabled && choosingLanguage&&!menu)OpenSettings();
            if(menu && Input.GetKeyDown(KeyCode.Escape) && !choosingLanguage)ClosePanel();
            if(Player && Player.isActiveAndEnabled)
            {
                if(!menu && !choosingLanguage && Application.isFocused)playedSeconds+=Time.unscaledDeltaTime;
                UpdateGuidance();
                CheckReview();
            }
#if CATPANDA_LIVE_SERVICES
            UpdateCountdown(commerce?commerce.AdCountdownSeconds:0);
#endif
        }
        void OnFeedback(string name,int variant,int n)
        {
            lastAction=name;
            TutorialAction(name);
            if(name=="pick"||name=="place")
            {
                string first=name=="pick"?"first_pick":"first_place";
                if(!PlayerPrefs.HasKey("CatPanda.Event."+first))TrackFirst(first,GameplayData(variant));
                if(name=="place" && Player.Stock.PlacedCount%100==0)TrackGameplay("sorting_progress",GameplayData(variant));
                return;
            }
            if(name=="drop")return;
            var data=GameplayData(variant);
            if(name=="magnet"||name=="guide"||name=="search")
            {
                data.booster=name;data.itemCount=n;TrackGameplay("booster_used",data);return;
            }
            if(name=="sorting_milestone")
            {
                data.milestone=Player.Stock.LastMilestone;
                // Finishing a first category can also cross the half-floor threshold.
                if(Player.Stock.FirstCategoryJustCompleted && data.milestone!="first_category")
                {
                    var category=GameplayData(variant);category.milestone="first_category";
                    TrackGameplay(name,category);
                }
            }
            if(name=="rack_assigned"||name=="rack_complete"||name.StartsWith("rack_ride_",StringComparison.Ordinal))
            {
                data.rackId=n;
                if(TutorialActive)data.tutorialStep=lesson.ToString().ToLowerInvariant();
            }
            TrackGameplay(name,data);
            if(name=="floor_complete"){
                reviewOnDismiss=CanInterruptGameplay&&!PlayerPrefs.HasKey("CatPanda.ReviewRequested");
                OpenExtraPage(Page.Complete);
            }
        }
        void ReviewAfterCompletion()
        {
            if(!reviewOnDismiss)return;
            reviewOnDismiss=false;
            if(!CanInterruptGameplay || PlayerPrefs.HasKey("CatPanda.ReviewRequested"))return;
            PlayerPrefs.SetInt("CatPanda.ReviewRequested",1);PlayerPrefs.Save();
            StartCoroutine(NativeStoreReview.Request(result=>Track("review_flow",result.ToString())));
        }
        internal static void IntroSkipped(double seconds)
        {
            pendingIntroSkip=seconds;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetIntroSkip(){pendingIntroSkip=-1;}
        PandaGameplayEvent GameplayData(int variant=-1)
        {
            return new PandaGameplayEvent{sortedCount=Player.Stock.PlacedCount,elapsedSeconds=playedSeconds,
                toyType=variant<0?null:Player.Stock.AnalyticsToyType(variant),qualityTier=ActiveQuality.ToLowerInvariant()};
        }
        // A background transition is a progress snapshot, not proof of abandonment.
        void ProgressSnapshot(string reason)
        {
            if(!Initialized)return;
            var data=GameplayData();
            data.reason=reason;
            data.lastAction=lastAction;
            data.carriedCount=Player.Stock.InventoryCount;
            data.screen=ConnectionBlocked?"offline":menu?page.ToString().ToLowerInvariant():"gameplay";
            if(TutorialActive)data.tutorialStep=lesson.ToString().ToLowerInvariant();
#if CATPANDA_LIVE_SERVICES
            if(commerce && commerce.Busy)data.screen=commerce.PurchaseBusy?"checkout":"ad";
#endif
            TrackGameplay("progress_snapshot",data);
        }
        void OnApplicationPause(bool paused)
        {
            if(paused&&!backgrounded)ProgressSnapshot("background");
            backgrounded=paused;
        }
        void OnApplicationQuit()
        {
            if(!backgrounded)ProgressSnapshot("quit");
        }
        static void TrackGameplay(string name,PandaGameplayEvent data)
        {
            EventObserved?.Invoke(name,data.toyType??data.booster??data.tutorialStep??"floor_1",data.sortedCount);
#if CATPANDA_LIVE_SERVICES
            LabTelemetry.Gameplay(name,data);
#endif
        }
        void TrackFirst(string name,PandaGameplayEvent data)
        {
            string key="CatPanda.Event."+name;
            if(PlayerPrefs.HasKey(key))return;
            PlayerPrefs.SetInt(key,1);PlayerPrefs.Save();TrackGameplay(name,data);
        }
        public static void Track(string name,string context="",double value=0)
        {
            EventObserved?.Invoke(name,context,value);
#if CATPANDA_LIVE_SERVICES
            LabTelemetry.Event(name,context,value);
#endif
        }
        public bool GrantSupply(SupplyKind kind,int quantity,string id)
        {
            return Initialized && quantity>0 && !string.IsNullOrWhiteSpace(id) && grant(kind.ToString(),quantity,id);
        }
        [Serializable] sealed class PendingReward { public SupplyKind kind;public int amount;public string id; }
        const string RewardKey="CatPanda.PendingEarnedReward";
        public bool JournalReward(SupplyKind kind,int amount,string id)
        {
            if(string.IsNullOrEmpty(id)||amount<=0)return false;
            if(PlayerPrefs.HasKey(RewardKey)&&!RecoverReward())return false;
            var reward=new PendingReward{kind=kind,amount=amount,id=id};
            PlayerPrefs.SetString(RewardKey,JsonUtility.ToJson(reward));PlayerPrefs.Save();
            return RecoverReward();
        }
        bool RecoverReward()
        {
            if(!PlayerPrefs.HasKey(RewardKey))return true;
            PendingReward r;
            try{r=JsonUtility.FromJson<PendingReward>(PlayerPrefs.GetString(RewardKey));}
            catch(ArgumentException){return false;}
            if(r==null||!GrantSupply(r.kind,r.amount,r.id))return false;
            PlayerPrefs.DeleteKey(RewardKey);PlayerPrefs.Save();return true;
        }
        public static string Translate(string text)=>TranslateText(text);
        public static string QualityChoice {get;private set;}="Auto";
        public static string ActiveQuality {get;private set;}="Medium";
        const string QualityKey="CatPanda.Quality";
        public static void ApplyQuality(string preference)
        {
            if(preference!="Low"&&preference!="Medium"&&preference!="High")preference="Auto";
            QualityChoice=preference;PlayerPrefs.SetString(QualityKey,preference);
            var effective=preference;
            if(effective=="Auto"){
                int ram=SystemInfo.systemMemorySize;
                effective=Application.isMobilePlatform?(ram==0||ram<=4096?"Low":ram<=6144?"Medium":"High"):"High";
            }
            ActiveQuality=effective;
            Application.targetFrameRate=effective=="Low"?30:60;
            QualitySettings.lodBias=effective=="Low"?.7f:effective=="Medium"?1f:1.4f;
            QualitySettings.antiAliasing=effective=="High"?2:0;
            QualitySettings.shadowDistance=effective=="Low"?8:effective=="Medium"?18:28;
            QualityChanged?.Invoke();
        }
    }
}

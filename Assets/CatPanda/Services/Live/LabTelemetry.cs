#if CATPANDA_LIVE_SERVICES
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Firebase;
using Firebase.Analytics;
using Firebase.Crashlytics;

using UnityEngine;
using UnityEngine.Purchasing;
namespace CatPanda
{
    public sealed class LabTelemetry:MonoBehaviour
    {
        public LabServiceSettings settings;
        
        static LabTelemetry instance;
        FirebaseApp app;BaseTenjin tenjin;bool ready,starting,sessionStarted;
        LabTrackingAuthorization tracking;
        int retryAttempt;
        double retryAt,flushAt;
        Task<DependencyStatus> dependencies;
        TelemetryOutbox outbox;
        bool dirty;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        int debugPurchaseEventsLoaded;
        public string DebugOutboxState=>outbox==null?"Outbox not loaded":
            "Purchase events restored at startup: "+debugPurchaseEventsLoaded+" | queued now: "+outbox.messages.Count(m=>m.kind=="purchase")+
            " | Firebase waiting: "+outbox.messages.Count(m=>m.kind=="purchase"&&!m.firebaseSent)+
            " | Tenjin waiting: "+outbox.messages.Count(m=>m.kind=="purchase"&&!m.tenjinSent);
#endif
        string OutboxPath=>Path.Combine(Application.persistentDataPath,"catpanda-telemetry-outbox.json");
        [Serializable] sealed class StoreReceipt{public string Store,TransactionID,Payload;}
        [Serializable] sealed class GoogleReceipt{public string json,signature;}
        [Serializable] sealed class AdRevenueData{public double revenue;public string ad_revenue_currency="USD",country,network_name,ad_unit_id,format,placement,network_placement,creative_id,revenue_precision;}
        // Match Lab Sorting for new installs. Keep explicit opt-outs from the old Privacy page.
        public static bool AnalyticsAllowed=>PlayerPrefs.GetInt("CatPanda.AnalyticsConsent",1)==1;
        public static bool AttributionAllowed=>PlayerPrefs.GetInt("CatPanda.AttributionConsent",1)==1;
        public static bool DiagnosticsAllowed=>PlayerPrefs.GetInt("CatPanda.DiagnosticsConsent",1)==1;
        public static event Action<string> Observed;
        bool Live=>settings&&settings.enableLiveServices&&!Application.isEditor;
        internal bool ReadyForAttribution(RuntimePlatform platform)
        {
            if(platform!=RuntimePlatform.IPhonePlayer)return true;
            if(!tracking)
            {
                tracking=LabTrackingAuthorization.BeginOn(gameObject);
                tracking.Completed+=Initialize;
            }
            return tracking.Complete && tracking.Authorized;
        }
        void Awake()
        {
            instance=this;outbox=Application.isEditor?new TelemetryOutbox():TelemetryOutbox.Load(OutboxPath);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            debugPurchaseEventsLoaded=outbox.messages.Count(m=>m.kind=="purchase");
            Debug.Log("[IAP TEST] "+DebugOutboxState);
#endif
        }
        void Start(){activeSince=Time.realtimeSinceStartupAsDouble;Initialize();}
        public void Initialize()
        {
            if(starting||!Live)return;
            starting=true;
            try
            {
                // Firebase is independent of ads/ATT; attribution waits for the bounded ATT flow.
                if(AttributionAllowed&&!tenjin&&!string.IsNullOrWhiteSpace(settings.TenjinApiKey)&&(Application.platform==RuntimePlatform.Android||Application.platform==RuntimePlatform.IPhonePlayer)&&ReadyForAttribution(Application.platform))
                {
                    var go=new GameObject("Tenjin");go.transform.SetParent(transform);
                    try{BaseTenjin t=Application.platform==RuntimePlatform.IPhonePlayer?(BaseTenjin)go.AddComponent<IosTenjin>():go.AddComponent<AndroidTenjin>();t.Init(settings.TenjinApiKey);t.OptIn();if(Application.platform==RuntimePlatform.Android)t.SetAppStoreType(AppStoreType.googleplay);t.Connect();tenjin=t;}
                    catch{Destroy(go);Debug.LogWarning("Tenjin initialization unavailable; will retry.");}
                }
                bool firebaseConfigured=Application.platform==RuntimePlatform.IPhonePlayer?settings.iosFirebaseConfigurationAdded:
                    Application.platform==RuntimePlatform.Android&&settings.firebaseConfigurationAdded;
                if(firebaseConfigured&&!ready)
                {
                    // Poll one task on the main thread; never start parallel native dependency repair.
                    if(dependencies==null)dependencies=FirebaseApp.CheckAndFixDependenciesAsync();
                    if(dependencies.IsCompleted)
                    {
                        var completed=dependencies;dependencies=null;
                        if(completed.GetAwaiter().GetResult()==DependencyStatus.Available)
                        {
                            app=FirebaseApp.DefaultInstance;
                            ApplyChoices();
                            Crashlytics.ReportUncaughtExceptionsAsFatal=true;Crashlytics.SetCustomKey("game","cat_panda_sort");
                            ready=true;
                        }
                    }
                }
                if(!sessionStarted){sessionStarted=true;Event("panda_session_start");}
            }
            catch{Debug.LogWarning("Firebase initialization unavailable; will retry.");}
            finally{starting=false;retryAt=Time.realtimeSinceStartupAsDouble+SupplyCommerce.RetryDelay(retryAttempt++);}
        }
        void Update()
        {
            if(!Live)return;
            double now=Time.realtimeSinceStartupAsDouble;
            if(dependencies!=null&&dependencies.IsCompleted||now>=retryAt&&(!ready||!tenjin))Initialize();
            if(now<flushAt)return;flushAt=now+2;Flush();
        }
        void Enqueue(TelemetryMessage message)
        {
            if(!Live)return;
            message.firebaseSent|=!AnalyticsAllowed;
            message.tenjinSent|=!AttributionAllowed;
            if(message.firebaseSent&&message.tenjinSent)return;
            if(outbox==null)outbox=TelemetryOutbox.Load(OutboxPath);
            if(outbox.Add(message)){dirty=true;if(message.kind!="event")Persist();}
        }
        bool Persist(){if(!dirty)return true;if(!outbox.Save(OutboxPath))return false;dirty=false;return true;}
        static void ConfigureFirebase()
        {
            FirebaseAnalytics.SetConsent(new System.Collections.Generic.Dictionary<ConsentType,ConsentStatus>{
                {ConsentType.AnalyticsStorage,AnalyticsAllowed?ConsentStatus.Granted:ConsentStatus.Denied},
                {ConsentType.AdStorage,ConsentStatus.Denied},{ConsentType.AdUserData,ConsentStatus.Denied},{ConsentType.AdPersonalization,ConsentStatus.Denied}});
            FirebaseAnalytics.SetAnalyticsCollectionEnabled(AnalyticsAllowed);
            Crashlytics.IsCrashlyticsCollectionEnabled=DiagnosticsAllowed;
        }
        public void ApplyChoices()
        {
            if(!Live)return;
            if(app!=null)ConfigureFirebase();
            if(tenjin&&!AttributionAllowed){tenjin.OptOut();Destroy(tenjin.gameObject);tenjin=null;}
            if(outbox!=null){
                foreach(var message in outbox.messages){message.firebaseSent|=!AnalyticsAllowed;message.tenjinSent|=!AttributionAllowed;}
                outbox.messages.RemoveAll(m=>m.firebaseSent&&m.tenjinSent);dirty=true;Persist();
            }
            if(!starting)Initialize();
        }
        void Flush()
        {
            if(outbox==null||!Persist())return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(CommerceDebugControls.HoldTelemetry)return;
#endif
            if(outbox.Drain(SendFirebase,SendTenjin)){dirty=true;Persist();}
        }
        bool SendFirebase(TelemetryMessage m)
        {
            if(!ready||!AnalyticsAllowed)return false;
            if(m.kind=="event" && !string.IsNullOrEmpty(m.payload))
                FirebaseAnalytics.LogEvent(m.name,GameplayParameters(JsonUtility.FromJson<PandaGameplayEvent>(m.payload)));
            else if(m.kind=="event")FirebaseAnalytics.LogEvent(m.name,new Parameter("context",m.context??""),new Parameter("value",m.value));
            else if(m.kind=="purchase")FirebaseAnalytics.LogEvent("panda_purchase_delivered",new Parameter("item_id",m.product),new Parameter("currency",m.currency),new Parameter("value",m.value),new Parameter("transaction_id",m.transaction));
            else{var ad=JsonUtility.FromJson<AdRevenueData>(m.payload);FirebaseAnalytics.LogEvent("ad_impression",new Parameter("ad_platform","AppLovin"),new Parameter("ad_source",ad.network_name??""),new Parameter("ad_format",ad.format??""),new Parameter("ad_unit_name",ad.ad_unit_id??""),new Parameter("currency","USD"),new Parameter("value",ad.revenue));}
            return true;
        }
        bool SendTenjin(TelemetryMessage m)
        {
            if(!tenjin||!AttributionAllowed)return false;
            if(m.kind=="event")tenjin.SendEvent(m.name);
            else if(m.kind=="ad")tenjin.AppLovinImpressionFromJSON(m.payload);
            else return SendPurchase(m,tenjin.Transaction);
            return true;
        }
        internal static bool SendPurchase(TelemetryMessage m,Action<string,string,int,double,string,string,string> send)
        {
            string payload=m.appleSignedTransaction,signature=null;
            if(!m.apple||string.IsNullOrWhiteSpace(payload))
            {
                // Older Apple journal entries contain Unity's wrapped App Store receipt.
                if(string.IsNullOrWhiteSpace(m.receipt))return false;
                var receipt=JsonUtility.FromJson<StoreReceipt>(m.receipt);
                if(receipt==null||string.IsNullOrWhiteSpace(receipt.Payload))return false;
                if(m.apple)
                {
                    if(receipt.Store!="AppleAppStore"||receipt.TransactionID!=m.transaction)return false;
                    payload=receipt.Payload;
                }
                else
                {
                    var google=JsonUtility.FromJson<GoogleReceipt>(receipt.Payload);
                    if(google==null||string.IsNullOrEmpty(google.json)||string.IsNullOrEmpty(google.signature))return false;
                    payload=google.json;signature=google.signature;
                }
            }
            send(m.product,m.currency,1,m.value,m.transaction,payload,signature);
            return true;
        }
        public static void Event(string name,string context="",double value=0)
        {
            Observed?.Invoke(name);
            if(instance)instance.Enqueue(new TelemetryMessage{kind="event",name=name,context=context,value=value});
        }
        internal static void Gameplay(string name,PandaGameplayEvent data)
        {
            Observed?.Invoke(name);
            if(instance)instance.Enqueue(new TelemetryMessage{kind="event",name=name,payload=JsonUtility.ToJson(data)});
        }
        static Parameter[] GameplayParameters(PandaGameplayEvent data)
        {
            var fields=new System.Collections.Generic.List<Parameter>{
                new Parameter("floor_id",(long)data.floorId),new Parameter("sorted_count",(long)data.sortedCount),
                new Parameter("quality_tier",data.qualityTier),new Parameter("elapsed_seconds",Math.Round(data.elapsedSeconds,2))};
            if(!string.IsNullOrEmpty(data.toyType))fields.Add(new Parameter("toy_type",data.toyType));
            if(data.rackId>=0)fields.Add(new Parameter("rack_id",(long)data.rackId));
            if(!string.IsNullOrEmpty(data.booster))fields.Add(new Parameter("booster_type",data.booster));
            if(data.itemCount>0)fields.Add(new Parameter("item_count",(long)data.itemCount));
            if(!string.IsNullOrEmpty(data.tutorialStep))fields.Add(new Parameter("tutorial_step",data.tutorialStep));
            if(!string.IsNullOrEmpty(data.milestone))fields.Add(new Parameter("milestone",data.milestone));
            if(!string.IsNullOrEmpty(data.screen))fields.Add(new Parameter("game_screen",data.screen));
            if(!string.IsNullOrEmpty(data.reason))fields.Add(new Parameter("reason",data.reason));
            if(!string.IsNullOrEmpty(data.lastAction))fields.Add(new Parameter("last_action",data.lastAction));
            if(data.carriedCount>=0)fields.Add(new Parameter("carried_count",(long)data.carriedCount));
            return fields.ToArray();
        }
        // Called only after receipt verification and durable reward delivery, before
        // ConfirmPurchase. Failure leaves the order pending so delivery can retry.
        internal static bool RecordDeliveredPurchase(Order order)
        {
            if(Application.isEditor)return true;
            if(!instance)return false;
            if(!instance.settings)return false;
            if(!instance.Live)return true;
            if(!AnalyticsAllowed&&!AttributionAllowed)return true;
            if(order?.Info==null||string.IsNullOrWhiteSpace(order.Info.TransactionID))return false;
            var product=order.CartOrdered.Items().FirstOrDefault()?.Product;if(product==null)return false;
            if(instance.outbox==null)instance.outbox=TelemetryOutbox.Load(instance.OutboxPath);
            var message=PurchaseMessage(order.Info,product,Application.platform==RuntimePlatform.IPhonePlayer);
            message.firebaseSent=!AnalyticsAllowed;message.tenjinSent=!AttributionAllowed;
            // Always save, including duplicate retries: an earlier Add may have succeeded
            // in memory while its disk write failed. Never acknowledge that as durable.
            instance.dirty=true;
            if(!instance.outbox.JournalPurchase(message,instance.OutboxPath))return false;
            instance.dirty=false;
            return true;
        }
        internal static TelemetryMessage PurchaseMessage(IOrderInfo info,Product product,bool apple)
        {
            string signedTransaction=apple?info.Apple?.jwsRepresentation:null;
            return new TelemetryMessage{kind="purchase",transaction=info.TransactionID,product=product.definition.id,
                currency=product.metadata.isoCurrencyCode,value=(double)product.metadata.localizedPrice,apple=apple,
                appleSignedTransaction=signedTransaction,receipt=string.IsNullOrWhiteSpace(signedTransaction)?info.Receipt:null};
        }
        public static void Revenue(MaxSdkBase.AdInfo info)
        {
            if(info==null||info.Revenue<0||double.IsNaN(info.Revenue)||double.IsInfinity(info.Revenue))return;
            Event("ad_revenue",info.NetworkName,info.Revenue);if(!instance)return;
            string country="";try{country=MaxSdk.GetSdkConfiguration().CountryCode;}catch{}
            instance.Enqueue(new TelemetryMessage{kind="ad",payload=JsonUtility.ToJson(new AdRevenueData{revenue=info.Revenue,country=country,network_name=info.NetworkName,ad_unit_id=info.AdUnitIdentifier,format=info.AdFormat,placement=info.Placement,network_placement=info.NetworkPlacement,creative_id=info.CreativeIdentifier,revenue_precision=info.RevenuePrecision})});
        }
        double activeSince=-1;
        void ReportSessionLength(){if(activeSince<0)return;Event("panda_session_length","seconds",Math.Round(Time.realtimeSinceStartupAsDouble-activeSince));activeSince=-1;}
        void OnApplicationPause(bool paused){if(paused){ReportSessionLength();Event("panda_session_pause","floor_1");if(Live)Persist();}else{activeSince=Time.realtimeSinceStartupAsDouble;retryAt=0;try{if(tenjin&&AttributionAllowed)tenjin.Connect();}catch{Destroy(tenjin.gameObject);tenjin=null;}}}
        void OnApplicationQuit(){ReportSessionLength();if(Live&&outbox!=null)Persist();}
        void OnDestroy(){if(tracking)tracking.Completed-=Initialize;if(Live&&outbox!=null)Persist();if(instance==this)instance=null;}
    }
}

#endif

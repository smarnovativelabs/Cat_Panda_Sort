#if UNITY_EDITOR && CATPANDA_LIVE_SERVICES
using System;
using System.IO;
using UnityEngine;

namespace CatPanda
{
    // This runs only in the isolated Play Mode suite. No native SDK, network, or live receipt.
    public static class PandaTelemetryChecks
    {
        static void Check(bool ok,string detail)
        {
            if(!ok)throw new InvalidOperationException("Telemetry: "+detail);
        }
        public static void Run()
        {
            var settings=Resources.Load<LabServiceSettings>("CatPanda/ServiceSettings");
            Check(settings && settings.enableLiveServices && settings.firebaseConfigurationAdded,"Android Firebase settings");
            Check(!string.IsNullOrWhiteSpace(settings.tenjinApiKey),"Android Tenjin configuration");
            string[] keys={"CatPanda.AnalyticsConsent","CatPanda.AttributionConsent","CatPanda.DiagnosticsConsent"};
            var previous=Array.ConvertAll(keys,k=>PlayerPrefs.HasKey(k)?(int?)PlayerPrefs.GetInt(k):null);
            try
            {
                foreach(string key in keys)PlayerPrefs.DeleteKey(key);
                Check(LabTelemetry.AnalyticsAllowed && LabTelemetry.AttributionAllowed && LabTelemetry.DiagnosticsAllowed,"new install defaults");
                for(int mask=0;mask<8;mask++)
                {
                    for(int i=0;i<keys.Length;i++)PlayerPrefs.SetInt(keys[i],(mask>>i)&1);
                    Check(LabTelemetry.AnalyticsAllowed==((mask&1)!=0) && LabTelemetry.AttributionAllowed==((mask&2)!=0) &&
                        LabTelemetry.DiagnosticsAllowed==((mask&4)!=0),"saved preferences "+mask);
                }
            }
            finally
            {
                for(int i=0;i<keys.Length;i++)
                    if(previous[i].HasValue)PlayerPrefs.SetInt(keys[i],previous[i].Value);
                    else PlayerPrefs.DeleteKey(keys[i]);
                PlayerPrefs.Save();
            }
            string path=Path.Combine(Application.temporaryCachePath,"panda-telemetry-"+Guid.NewGuid().ToString("N")+".json");
            try
            {
                var queue=new TelemetryOutbox();
                var data=new PandaGameplayEvent {screen="store",reason="background",sortedCount=37,carriedCount=2,lastAction="pick"};
                queue.Add(new TelemetryMessage{kind="event",name="progress_snapshot",payload=JsonUtility.ToJson(data)});
                var purchase=new TelemetryMessage{kind="purchase",transaction="editor-test",product="pack",currency="USD",value=1};
                Check(queue.JournalPurchase(purchase,path),"purchase journal failed");
                Check(queue.JournalPurchase(purchase,path) && queue.messages.Count==2,"duplicate purchase");
                queue=TelemetryOutbox.Load(path);
                var saved=JsonUtility.FromJson<PandaGameplayEvent>(queue.messages[0].payload);
                Check(saved.sortedCount==37 && saved.carriedCount==2 && saved.screen=="store" &&
                    saved.lastAction=="pick" && saved.reason=="background","snapshot fields lost on disk");
                queue.Drain(m=>m.kind=="event",m=>m.kind=="purchase");
                Check(queue.messages.Count==2 && queue.Save(path),"independent retry checkpoint");
                queue=TelemetryOutbox.Load(path);
                int firebase=0,tenjin=0;
                queue.Drain(m=>{firebase++;return m.kind=="purchase";},m=>{tenjin++;return m.kind=="event";});
                Check(firebase==1 && tenjin==1 && queue.messages.Count==0,"duplicate or lost delivery on retry");
                Check(queue.JournalPurchase(purchase,path) && queue.messages.Count==0,"replay after delivery");
            }
            finally
            {
                foreach(string suffix in new[]{"",".tmp",".bak"})File.Delete(path+suffix);
            }
            Debug.Log("PANDA_TELEMETRY_PASS | defaults, 8 saved choices, snapshot payload, independent retries, purchase deduplication");
        }
    }
}
#endif

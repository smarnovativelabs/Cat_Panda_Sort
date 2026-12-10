#if CATPANDA_LIVE_SERVICES
namespace CatPanda
{
    public sealed partial class SupplyCommerce
    {
        void SubscribeAnalytics(bool attach)
        {
            if(attach){
                MaxSdkCallbacks.Rewarded.OnAdLoadedEvent+=RewardLoaded;
                MaxSdkCallbacks.Rewarded.OnAdDisplayedEvent+=RewardShown;
                MaxSdkCallbacks.Rewarded.OnAdClickedEvent+=RewardClicked;
                MaxSdkCallbacks.Interstitial.OnAdLoadedEvent+=InterLoaded;
                MaxSdkCallbacks.Interstitial.OnAdDisplayedEvent+=InterShown;
                MaxSdkCallbacks.Interstitial.OnAdClickedEvent+=InterClicked;
            }else{
                MaxSdkCallbacks.Rewarded.OnAdLoadedEvent-=RewardLoaded;
                MaxSdkCallbacks.Rewarded.OnAdDisplayedEvent-=RewardShown;
                MaxSdkCallbacks.Rewarded.OnAdClickedEvent-=RewardClicked;
                MaxSdkCallbacks.Interstitial.OnAdLoadedEvent-=InterLoaded;
                MaxSdkCallbacks.Interstitial.OnAdDisplayedEvent-=InterShown;
                MaxSdkCallbacks.Interstitial.OnAdClickedEvent-=InterClicked;
            }
        }
        void RewardLoaded(string id,MaxSdkBase.AdInfo info){if(id==settings.RewardedId)PandaServices.Track("ad_loaded","rewarded");}
        void RewardShown(string id,MaxSdkBase.AdInfo info){if(id==settings.RewardedId)PandaServices.Track("ad_displayed","rewarded");}
        void RewardClicked(string id,MaxSdkBase.AdInfo info){if(id==settings.RewardedId)PandaServices.Track("ad_clicked","rewarded");}
        void InterLoaded(string id,MaxSdkBase.AdInfo info){if(id==settings.InterstitialId)PandaServices.Track("ad_loaded","interstitial");}
        void InterShown(string id,MaxSdkBase.AdInfo info){if(id==settings.InterstitialId)PandaServices.Track("ad_displayed","interstitial");}
        void InterClicked(string id,MaxSdkBase.AdInfo info){if(id==settings.InterstitialId)PandaServices.Track("ad_clicked","interstitial");}
    }
}
#endif

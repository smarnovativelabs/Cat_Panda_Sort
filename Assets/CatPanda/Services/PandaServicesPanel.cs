using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CatPanda
{
    public sealed partial class PandaServices
    {
        enum Page { Pause, Settings, Languages, Store, Privacy, Catalogue, Capacity, Help, Complete, Refill }
        string refillKind;
        static readonly Color Ink=PandaSkin.Ink, Cream=PandaSkin.White;
        Canvas overlay;
        RectTransform safe,card,shade;
        Text status,countdown,networkStatus;
        Page page;
        Rect previousSafe;
        string lastStatus="";
        float nextOfferCheck;
        int lastOffers;
        bool closing;
        Sequence panelMotion;
        CanvasGroup modalGroup;
        ScrollRect storeScroll;
        float storePosition;
        static RectTransform Rect(string name,Transform parent,float l,float b,float r,float t)
        {
            var rt=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rt.SetParent(parent,false);
            rt.anchorMin=new Vector2(l,b);rt.anchorMax=new Vector2(r,t);rt.offsetMin=rt.offsetMax=Vector2.zero;return rt;
        }
        static Image Box(string name,Transform parent,float l,float b,float r,float t,Color color)
        {
            var image=Rect(name,parent,l,b,r,t).gameObject.AddComponent<Image>();image.color=color;
            return image;
        }
        static Text Label(string name,Transform parent,float l,float b,float r,float t,string value,int size,Color color,Font font=null)
        {
            var text=Rect(name,parent,l,b,r,t).gameObject.AddComponent<Text>();
            text.font=font?font:CurrentFont?CurrentFont:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize=size;text.resizeTextForBestFit=true;text.resizeTextMinSize=Mathf.Min(size,13);text.resizeTextMaxSize=size;
            text.alignment=TextAnchor.MiddleCenter;text.color=color;text.text=value;text.raycastTarget=false;return text;
        }
        void ButtonAt(string key,float l,float b,float r,float t,string title,Action click,bool enabled=true,Font font=null,Transform parent=null)
        {
            var hit=Box(key,parent?parent:card,l,b,r,t,Color.clear);
            var image=Box("Face",hit.transform,0,0,1,1,Color.white);

            image.raycastTarget=false;
            if(key=="Close"){image.rectTransform.anchorMin=new Vector2(.13f,.13f);image.rectTransform.anchorMax=new Vector2(.87f,.87f);}
            string skin=key=="Close"?"Close":key=="Resume"||key=="Store"||key.StartsWith("Buy ")||key.StartsWith("Watch ")?"Green":
                key=="Capacity"||key=="Cash pack"?"Gold":key=="Retry"?"Ivory":"Blue";
            PandaSkin.Decorate(image,skin);
            var button=hit.gameObject.AddComponent<Button>();button.targetGraphic=image;button.interactable=enabled;
            PandaSkin.PressFeedback(button,image.rectTransform);
            if(click!=null)button.onClick.AddListener(()=>{if(Player)Player.UiTap();click();});
            if(key=="Close")return;
            string icon=key=="Settings"?"Settings":key=="Graphics"?"GraphicQuality":key=="Store"?"Shop":key=="Capacity"?"Carry":
                key.StartsWith("Watch ")?"Video":key=="Cash pack"?"Cash":key=="Sound"||key=="Language"||
                key=="Privacy"||key=="Retry"?key:null;
            if(icon!=null)
            {
                var badge=Box(icon,image.transform,.07f,.18f,.25f,.82f,Color.white);
                PandaSkin.Decorate(badge,icon);badge.raycastTarget=false;
            }
            bool light=skin=="Gold"||skin=="Ivory";
            var label=Label("Label",image.transform,icon!=null?.26f:.09f,.13f,.90f,.87f,title,26,light?Ink:Cream,font);
            if(!light)PandaSkin.Outline(label);
        }
        void EnsureOverlay()
        {
            if(overlay)return;
            var go=new GameObject("Cat Panda services UI",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            go.transform.SetParent(transform,false);overlay=go.GetComponent<Canvas>();
            overlay.renderMode=RenderMode.ScreenSpaceOverlay;overlay.sortingOrder=520;
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1280,720);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            safe=Rect("Safe area",go.transform,0,0,1,1);SizeSafe();
        }
        void SizeSafe()
        {
            if(!safe || Screen.width<1 || Screen.height<1)return;
            previousSafe=Screen.safeArea;
            safe.anchorMin=new Vector2(previousSafe.xMin/Screen.width,previousSafe.yMin/Screen.height);
            safe.anchorMax=new Vector2(previousSafe.xMax/Screen.width,previousSafe.yMax/Screen.height);
            if(card)FitCard();
        }
        void FitCard()
        {
            Vector2 size;
            switch(page)
            {
                case Page.Pause:size=new Vector2(462,458);break;
                case Page.Store:size=new Vector2(1090,570);break;
                case Page.Languages:size=new Vector2(980,520);break;
                case Page.Refill:case Page.Capacity:size=new Vector2(660,438);break;
                case Page.Catalogue:size=new Vector2(694,594);break;
                case Page.Settings:size=new Vector2(870,568);break;
                default:size=new Vector2(728,490);break;
            }
            var area=safe.rect.size;
            float fit=area.x<21f||area.y<21f?1f:Mathf.Min(1f,(area.x-20f)/size.x,(area.y-20f)/size.y);
            card.anchorMin=card.anchorMax=new Vector2(.5f,.5f);card.sizeDelta=size*Mathf.Max(.1f,fit);
            card.anchoredPosition=Vector2.zero;
        }
        void OnStatus(string message){lastStatus=message;if(status)status.text=Translate(message);}
        void UpdateConnectionLabel(ConnectivityStatus value)
        {
            if(!networkStatus)return;
            string key=value==ConnectivityStatus.Online?"Online":value==ConnectivityStatus.Offline?"Offline":
                value==ConnectivityStatus.NetworkAvailable?"Local network":"Checking connection…";
            networkStatus.text=Translate(key);
        }
        void OpenSettings(){menu=true;if(Player)Player.SetMenu(true);ShowPage(choosingLanguage?Page.Languages:Page.Pause);}
        void ShowPage(Page target)
        {
            bool animate=!card || page!=target;
            if(page==Page.Store && storeScroll)storePosition=storeScroll.horizontalNormalizedPosition;
            if(target==Page.Store && page!=target)storePosition=0;
            DestroyPanel();page=target;EnsureOverlay();
            shade=Box("Modal backdrop",safe,0,0,1,1,new Color32(32,20,18,181)).rectTransform;
            modalGroup=shade.gameObject.AddComponent<CanvasGroup>();
            var panel=Box("Panel",shade,.05f,.035f,.95f,.965f,Color.white);
            PandaSkin.Decorate(panel,"Panel");card=panel.rectTransform;FitCard();
            string title=target==Page.Pause?"PAUSED":target==Page.Settings?"Settings":target==Page.Languages?"Choose language":
                target==Page.Privacy?"Privacy options":target==Page.Catalogue?"ALL ITEMS":
                target==Page.Capacity?"CARRY CAPACITY":target==Page.Help?"HOW TO PLAY":
                target==Page.Complete?"Floor complete":target==Page.Refill?refillKind:"Store";
            var banner=Box("Title banner",card,.21f,.825f,.79f,.97f,Color.white);
            PandaSkin.Decorate(banner,"Red");banner.raycastTarget=false;
            PandaSkin.Outline(Label("Title",banner.transform,.08f,.13f,.92f,.86f,Translate(title),38,Cream));
            if(!choosingLanguage)ButtonAt("Close",.87f,.82f,.98f,.985f,"×",ClosePanel);
            if(animate)panelMotion=PandaSkin.Open(card,modalGroup);
            if(target==Page.Pause)
            {
                ButtonAt("Resume",.17f,.565f,.83f,.735f,Translate("RESUME"),ClosePanel);
                ButtonAt("Settings",.17f,.355f,.83f,.525f,Translate("Settings"),()=>ShowPage(Page.Settings));
                ButtonAt("Store",.17f,.145f,.83f,.315f,Translate("Store"),()=>ShowPage(Page.Store));
                return;
            }
            if(target==Page.Catalogue||target==Page.Capacity||target==Page.Help||target==Page.Complete||target==Page.Refill){DrawExtraPage(target);return;}
            if(target==Page.Languages){
                for(int i=0;i<Codes.Length;i++){
                    int n=i;float x=.035f+(i%5)*.188f,y=.62f-(i/5)*.19f;
                    var f=Resources.Load<Font>("CatPanda/Locale/Fonts/"+FontName(Codes[i]));
                    var titleNative=Codes[i]=="ar"?LabArabic.Shape(Native[i]):Native[i];
                    ButtonAt(Codes[i],x,y,x+.177f,y+.15f,titleNative,()=>SelectLanguage(Codes[n]),true,f);
                }
                return;
            }
            if(target==Page.Privacy){
                bool validPolicy=Uri.TryCreate(settings.privacyPolicyUrl,UriKind.Absolute,out var policy)
                    && policy.Scheme==Uri.UriSchemeHttps && string.IsNullOrEmpty(policy.UserInfo);
                ButtonAt("Privacy policy",.25f,.12f,.75f,.27f,Translate("PRIVACY POLICY"),
                    ()=>Application.OpenURL(policy.AbsoluteUri),validPolicy);
                PrefButton("Analytics","CatPanda.AnalyticsConsent",.07f,.56f,0);
                PrefButton("Attribution","CatPanda.AttributionConsent",.52f,.56f,0);
                PrefButton("Diagnostics","CatPanda.DiagnosticsConsent",.07f,.34f,0);
#if CATPANDA_LIVE_SERVICES
                ButtonAt("Ad privacy",.52f,.34f,.93f,.49f,Translate("Ad privacy"),commerce.ShowPrivacyOptions);
#endif
                return;
            }
            if(target==Page.Settings){
                PrefButton("Sound","CatPanda.Sound",.075f,.685f,1,.265f,.091f);
                PrefButton("Haptics","CatPanda.Haptic",.369f,.685f,1,.265f,.091f);
                PrefButton("Reduced motion",PandaSkin.ReducedMotionKey,.661f,.685f,0,.265f,.091f);
                SettingSlider("LOOK SENSITIVITY","CatPanda.LookSpeed",.525f,.50f,1.80f);
                SettingSlider("MOVE SPEED","CatPanda.MoveSpeed",.407f,.65f,1.50f);
                ButtonAt("Language",.075f,.278f,.49f,.378f,Translate("Language")+" · "+Native[Array.IndexOf(Codes,Language)],()=>ShowPage(Page.Languages));
                ButtonAt("Graphics",.51f,.278f,.925f,.378f,Translate("Quality")+" · "+Translate(QualityChoice),()=>{
                    var levels=new[]{"Auto","Low","Medium","High"};ApplyQuality(levels[(Array.IndexOf(levels,QualityChoice)+1)%4]);PlayerPrefs.Save();ShowPage(page);});
                ButtonAt("Help",.075f,.155f,.339f,.25f,Translate("HOW TO PLAY"),()=>OpenExtraPage(Page.Help));
                ButtonAt("Privacy",.37f,.155f,.634f,.25f,Translate("Privacy options"),()=>ShowPage(Page.Privacy));
#if CATPANDA_LIVE_SERVICES
                ButtonAt("Restore",.661f,.155f,.925f,.25f,Translate("Restore purchases"),commerce.RestorePurchases);
#endif
                ButtonAt("Retry",.69f,.052f,.91f,.136f,Translate("Retry"),()=>{
                    internet.CheckNow();
#if CATPANDA_LIVE_SERVICES
                    if(commerce)commerce.RetryServices();
#endif
                    UpdateConnectionLabel(internet.Status);});
                networkStatus=Label("Network",card,.08f,.046f,.34f,.14f,"",17,Ink);
                status=Label("Settings message",card,.345f,.046f,.67f,.14f,Translate(lastStatus),17,Ink);
                internet.StatusChanged+=UpdateConnectionLabel;
                UpdateConnectionLabel(internet.Status);
            }else ShowStore();
        }
        void SettingSlider(string title,string key,float bottom,float min,float max)
        {
            var row=Box(title,card,.075f,bottom,.925f,bottom+.105f,Color.white);
            PandaSkin.Decorate(row,"Ivory");row.raycastTarget=false;
            var name=Label("Setting",row.transform,.055f,.15f,.40f,.85f,Translate(title),20,Ink);
            name.alignment=TextAnchor.MiddleLeft;
            var hit=Box("Slider",row.transform,.42f,.015f,.824f,.985f,Color.clear);
            var rail=Box("Track",hit.transform,.04f,.36f,.96f,.64f,Color.white);
            PandaSkin.Decorate(rail,"Dark");rail.raycastTarget=false;
            var handles=Rect("Thumb travel",hit.transform,.05f,0,.95f,1);
            var handle=Box("Thumb",handles,0,.2f,0,.8f,Color.white);
            handle.rectTransform.sizeDelta=new Vector2(34,0);PandaSkin.Decorate(handle,"Round");handle.raycastTarget=false;
            var value=Label("Value",row.transform,.835f,.15f,.945f,.85f,"",18,Ink);
            var slider=hit.gameObject.AddComponent<Slider>();
            slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;
            slider.minValue=min;slider.maxValue=max;slider.SetValueWithoutNotify(Mathf.Clamp(PlayerPrefs.GetFloat(key,1),min,max));
            value.text=slider.value.ToString("0.00")+"×";
            slider.onValueChanged.AddListener(v=>{PlayerPrefs.SetFloat(key,v);value.text=v.ToString("0.00")+"×";if(Player)Player.ReadControls();});
        }
        void PrefButton(string label,string key,float x,float y,int defaultValue=1,float width=.41f,float height=.137f)
        {
            bool on=PlayerPrefs.GetInt(key,defaultValue)!=0;
            ButtonAt(label,x,y,x+width,y+height,Translate(label)+" · "+Translate(on?"On":"Off"),()=>{
                PlayerPrefs.SetInt(key,on?0:1);PlayerPrefs.Save();
                if(Player)Player.RefreshPreferences();
#if CATPANDA_LIVE_SERVICES
                if(page==Page.Privacy)
                {
                    var telemetry=GetComponent<LabTelemetry>();
                    if(telemetry)telemetry.ApplyChoices();
                }
#endif
                ShowPage(page);});
        }
        void ShowStore()
        {
            var viewport=Rect("Store viewport",card,.054f,.206f,.946f,.788f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var surface=viewport.gameObject.AddComponent<Image>();surface.color=Color.clear;
            var content=Rect("Products",viewport,0,0,0,1);content.pivot=new Vector2(0,.5f);
            const float width=233f, gap=10f;
            content.sizeDelta=new Vector2(6*(width+gap)-gap,0);
            storeScroll=viewport.gameObject.AddComponent<ScrollRect>();
            storeScroll.horizontal=true;storeScroll.vertical=false;storeScroll.movementType=ScrollRect.MovementType.Clamped;
            storeScroll.viewport=viewport;storeScroll.content=content;
            for(int i=0;i<6;i++)
            {
                bool noAds=i==0,bigCash=i==2;
                var kind=i==3?SupplyKind.Magnet:i==4?SupplyKind.Search:i==5?SupplyKind.Slot:SupplyKind.Cash;
                string title=noAds?"Remove ads":kind==SupplyKind.Slot?"CARRY SLOTS":kind.ToString();
                var tile=Box("Product "+i,content,0,.015f,0,.985f,Color.white);
                tile.rectTransform.pivot=new Vector2(0,.5f);tile.rectTransform.sizeDelta=new Vector2(width,0);
                tile.rectTransform.anchoredPosition=new Vector2(i*(width+gap),0);
                PandaSkin.Decorate(tile,"Panel");
                var ribbon=Box("Product heading",tile.transform,.055f,.775f,.945f,.945f,Color.white);
                PandaSkin.Decorate(ribbon,"Red");ribbon.raycastTarget=false;
                PandaSkin.Outline(Label("Product",ribbon.transform,.10f,.14f,.90f,.86f,Translate(title),22,Cream));
                var icon=Box("Product art",tile.transform,.25f,.475f,.75f,.755f,Color.white);
                PandaSkin.Decorate(icon,noAds?"NoAds":kind==SupplyKind.Slot?"Carry":kind.ToString());icon.raycastTarget=false;
#if CATPANDA_LIVE_SERVICES
                string price=noAds?commerce.RemoveAdsPrice:bigCash?commerce.LargeCashPrice():commerce.Price(kind);
                string amount=noAds?Translate("Remove ads"):"+"+(bigCash?settings.largeCashAmount:commerce.PackAmount(kind))+" "+Translate(kind.ToString());
                Label("Contents",tile.transform,.09f,.365f,.91f,.47f,amount,19,Ink);
                bool available=noAds?!commerce.Busy&&!commerce.AdsRemoved&&price!=null:bigCash?commerce.CanBuyLargeCash:commerce.CanBuy(kind);
                Action buy=noAds?(Action)commerce.BuyRemoveAds:bigCash?(Action)(()=>commerce.BuyLargeCash()):()=>commerce.Buy(kind);
                ButtonAt(noAds?"Remove ads":bigCash?"Cash pack":"Buy "+kind,.072f,.19f,.928f,.36f,
                    price??Translate("Store unavailable."),buy,available,parent:tile.transform);
                if(!noAds&&!bigCash)
                    ButtonAt("Watch "+kind,.072f,.043f,.928f,.18f,Translate("Watch video")+" +"+commerce.AdAmount(kind),
                        ()=>commerce.Watch(kind),commerce.RewardReady&&commerce.AdAmount(kind)>0,parent:tile.transform);
#else
                Label("Price",tile.transform,.10f,.15f,.90f,.31f,Translate("Store unavailable."),19,Ink);
#endif
            }
            Canvas.ForceUpdateCanvases();storeScroll.horizontalNormalizedPosition=storePosition;
            ButtonAt("Previous",.06f,.085f,.16f,.181f,"‹",()=>storeScroll.horizontalNormalizedPosition=Mathf.Clamp01(storeScroll.horizontalNormalizedPosition-.5f));
            ButtonAt("Next",.84f,.085f,.94f,.181f,"›",()=>storeScroll.horizontalNormalizedPosition=Mathf.Clamp01(storeScroll.horizontalNormalizedPosition+.5f));
#if CATPANDA_LIVE_SERVICES
            ButtonAt("Restore",.18f,.085f,.48f,.181f,Translate("Restore purchases"),commerce.RestorePurchases);
            ButtonAt("Privacy",.50f,.085f,.82f,.181f,Translate("Privacy options"),commerce.ShowPrivacyOptions);
#endif
            status=Label("Store message",card,.09f,.019f,.91f,.079f,Translate(lastStatus),17,Ink);
        }

        void ClosePanel()
        {
            if(choosingLanguage||closing||!card)return;
            if(PandaSkin.ReducedMotion){FinishClose();return;}
            closing=true;
            modalGroup.interactable=false;
            panelMotion?.Kill();
            panelMotion=DOTween.Sequence().SetUpdate(true).SetLink(shade.gameObject,LinkBehaviour.KillOnDisable)
                .Append(card.DOScale(.97f,.12f).SetEase(Ease.InCubic))
                .Join(modalGroup.DOFade(0,.12f)).OnComplete(FinishClose);
        }
        void FinishClose()
        {
            DestroyPanel();menu=false;closedFrame=Time.frameCount;
            if(Player)Player.SetMenu(false);
            ReviewAfterCompletion();
        }
        void DestroyPanel()
        {
            closing=false;panelMotion?.Kill();panelMotion=null;
            if(page==Page.Settings && card)PlayerPrefs.Save();
            if(networkStatus && internet)internet.StatusChanged-=UpdateConnectionLabel;
            if(shade){shade.gameObject.SetActive(false);Destroy(shade.gameObject);}
            shade=null;card=null;modalGroup=null;storeScroll=null;status=null;networkStatus=null;
        }
        void UpdateCountdown(float seconds)
        {
            if(seconds<=0){if(countdown)countdown.gameObject.SetActive(false);return;}
            EnsureOverlay();
            if(!countdown)countdown=Label("Ad warning",safe,.22f,.76f,.78f,.87f,"",30,Cream);
            countdown.gameObject.SetActive(true);countdown.text=Translate("Displaying Ad In")+" "+Mathf.CeilToInt(seconds);
        }
        void LateUpdate()
        {
            if(safe && previousSafe!=Screen.safeArea)SizeSafe();
#if CATPANDA_LIVE_SERVICES
            if(!menu||closing||(page!=Page.Store&&page!=Page.Refill)||commerce==null||Time.unscaledTime<nextOfferCheck)return;
            nextOfferCheck=Time.unscaledTime+.5f;
            int hash=commerce.RewardReady?1:0;
            for(int i=0;i<4;i++){
                var kind=(SupplyKind)i;hash=unchecked(hash*31+(commerce.Price(kind)?.GetHashCode()??0));
                hash=unchecked(hash*31+(commerce.CanBuy(kind)?1:0));
                if(balance!=null)hash=unchecked(hash*31+balance(kind.ToString()));
            }
            hash=unchecked(hash*31+(commerce.RemoveAdsPrice?.GetHashCode()??0));
            hash=unchecked(hash*31+(commerce.LargeCashPrice()?.GetHashCode()??0));
            hash=unchecked(hash*31+(commerce.AdsRemoved?1:0));
            if(hash!=lastOffers && (panelMotion==null||!panelMotion.IsActive())){lastOffers=hash;ShowPage(page);}
#endif
        }
    }
}

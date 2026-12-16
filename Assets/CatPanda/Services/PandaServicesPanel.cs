using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CatPanda
{
    public sealed partial class PandaServices
    {
        enum Page { Pause, Settings, Languages, Store, Catalogue, Capacity, Help, Complete, Refill, PurchaseWait, Welcome, Shortfall }
#if CATPANDA_LIVE_SERVICES
        bool dismissedPurchase;
        GameObject resumePurchase;
#endif
        string refillKind;
        RectTransform adBanner;
        int pendingLanguage;
        static readonly Color Ink=PandaSkin.Ink, Cream=PandaSkin.White;
        Canvas overlay;
        RectTransform safe,card,shade;
        Text status,countdown;
        Page page;
        Rect previousSafe;
        string lastStatus="";
        float rewardMessageRemaining;
        float nextOfferCheck;
        int lastOffers;
        bool closing;
        Sequence panelMotion;
        CanvasGroup modalGroup;
        ScrollRect storeScroll;
        float storePosition;
        bool storeVisit;
        void EndStoreVisit()
        {
            if(!storeVisit)return;
            storeVisit=false;
            if(Initialized)TrackGameplay("store_close",GameplayData());
        }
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
        Image ButtonAt(string key,float l,float b,float r,float t,string title,Action click,bool enabled=true,Font font=null,Transform parent=null,string face=null)
        {
            var hit=Box(key,parent?parent:card,l,b,r,t,Color.clear);
            var image=Box("Face",hit.transform,0,0,1,1,Color.white);

            image.raycastTarget=false;
            if(key=="Close"){image.rectTransform.anchorMin=new Vector2(.06f,.06f);image.rectTransform.anchorMax=new Vector2(.94f,.94f);}
            string skin=key=="Close"?"Close":key=="Resume"||key=="Store"||key.StartsWith("Buy ")||key.StartsWith("Watch ")?"Green":
                key=="Capacity"||key=="Cash pack"?"Gold":key=="Retry"?"Ivory":"Blue";
            if(face!=null)skin=face;
            PandaSkin.Decorate(image,skin);
            var button=hit.gameObject.AddComponent<Button>();button.targetGraphic=image;button.interactable=enabled;
            PandaSkin.PressFeedback(button,image.rectTransform);
            if(click!=null)button.onClick.AddListener(()=>{
                if(ConnectionBlocked && key!="Retry connection")return;
                if(Player)Player.UiTap();
                click();
            });
            if(key=="Close")return image;
            string icon=key=="Settings"?"Settings":key=="Graphics"?"GraphicQuality":key=="Store"?"Shop":key=="Capacity"?"Carry":
                key=="Watch Cash"?"Video":key=="Language"||key=="Privacy"?key:null;
            bool centered=key=="Store"||key=="Settings"||key=="Watch Cash";
            if(icon!=null)
            {
                Icon(icon,icon,image.transform,.085f,.205f,centered?.215f:.235f,.795f);
            }
            bool light=skin=="Gold"||skin=="Ivory";
            float left=icon==null?.09f:centered?.225f:.245f;
            var label=Label("Label",image.transform,left,.13f,centered?1-left:.91f,.87f,title,26,light?Ink:Cream,font);
            label.alignByGeometry=true;
            if(!light)PandaSkin.Outline(label);
            return image;
        }
        static Image Icon(string name,string sprite,Transform parent,float l,float b,float r,float t)
        {
            var art=Box(name,parent,l,b,r,t,Color.white);PandaSkin.Decorate(art,sprite);art.raycastTarget=false;return art;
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
            if(connectionGate)
            {
                var bounds=(RectTransform)connectionGate.Find("Safe area");
                bounds.anchorMin=safe.anchorMin;bounds.anchorMax=safe.anchorMax;
            }
            if(card)FitCard();
        }
        void FitCard()
        {
            Vector2 size;
            switch(page)
            {
                case Page.Shortfall:size=new Vector2(554,370);break;
                case Page.Welcome:size=new Vector2(760,470);break;
                case Page.Pause:size=new Vector2(462,458);break;
                case Page.PurchaseWait:size=new Vector2(535,350);break;
                case Page.Store:size=new Vector2(1090,622);break;
                case Page.Languages:size=new Vector2(980,520);break;
                case Page.Refill:case Page.Capacity:size=new Vector2(660,438);break;
                case Page.Catalogue:size=new Vector2(694,640);break;
                case Page.Settings:size=new Vector2(870,506);break;
                default:size=new Vector2(728,490);break;
            }
            var area=safe.rect.size;
            float requiredHeight=page==Page.Welcome?size.y*1.26f:size.y;
            float fit=area.x<21f||area.y<21f?1f:Mathf.Min(1f,(area.x-20f)/size.x,(area.y-20f)/requiredHeight);
            card.anchorMin=card.anchorMax=new Vector2(.5f,.5f);card.sizeDelta=size*Mathf.Max(.1f,fit);
            card.anchoredPosition=page==Page.Welcome?Vector2.down*card.sizeDelta.y*.13f:Vector2.zero;
        }
        void OnStatus(string message)
        {
            rewardMessageRemaining=0;
            lastStatus=message;
            if(status)status.text=Translate(message);
        }
        // Only the currently open Store owns this confirmation. A late ad callback
        // still delivers the reward, even when there is no longer a panel to update.
        public void ShowRewardConfirmation(SupplyKind kind,int amount)
        {
            lastStatus="";
            if(!status || !menu || closing || page!=Page.Store || kind!=SupplyKind.Cash)return;
            status.text=TranslateText("+{0} Cash added!",amount.ToString("N0"));
            rewardMessageRemaining=2.5f;
        }
        void DrawWelcome()
        {
            var art=PandaArt.Load();
            if(art.welcomeLogo)
            {
                var logo=Rect("Cat Panda Sort",card,.34f,.913f,.66f,1.26f).gameObject.AddComponent<RawImage>();
                logo.texture=art.welcomeLogo;logo.raycastTarget=false;
            }
            var banner=Icon("Welcome banner","Red",card,.215f,.79f,.785f,.98f);
            var title=Label("Welcome",banner.transform,.1f,.12f,.9f,.88f,Translate("WELCOME"),44,Cream);
            title.alignByGeometry=true;PandaSkin.Outline(title);
            Label("Greeting",card,.08f,.659f,.92f,.795f,Translate("Welcome to Cat Panda Sort!"),38,Ink);
            Label("Goal",card,.113f,.473f,.887f,.66f,Translate("Pick up the scattered toys and put matching toys together on each shelf."),29,Ink);
            var box=Icon("Box","Carry",card,.117f,.23f,.283f,.465f);
            var pile=Icon("Toy box","Pile",card,.717f,.23f,.883f,.465f);
            PandaSkin.Pop(box.rectTransform,.08f);
            PandaSkin.Pop(pile.rectTransform,.20f);
            void Portrait(string name,int id,float x)
            {
                var toy=Box(name,card,x-.09f,.23f,x+.09f,.465f,Color.white);
                toy.sprite=art.portraits[id];toy.preserveAspect=true;toy.raycastTarget=false;
                PandaSkin.Pop(toy.rectTransform,x<.5f?.12f:.16f);
            }
            Portrait("Mochi Panda",7,.4f);
            Portrait("Rosie Bunny",11,.60f);
            for(int side=-1;side<=1;side+=2)
            {
                float x=.5f+side*.383f;
                var paw=Box("Paw",card,x-.044f,.075f,x+.044f,.189f,new Color32(233,38,47,255));
                paw.sprite=art.paw;paw.preserveAspect=true;paw.raycastTarget=false;
                paw.rectTransform.localRotation=Quaternion.Euler(0,0,-16*side);
            }
            var proceed=ButtonAt("Continue welcome",.255f,.048f,.745f,.216f,Translate("CONTINUE"),ClosePanel,face:"Green");
            var caption=proceed.GetComponentInChildren<Text>();
            caption.resizeTextMaxSize=36;caption.fontSize=36;caption.alignByGeometry=true;
        }
        void OpenSettings(){menu=true;if(Player)Player.SetMenu(true);ShowPage(choosingLanguage?Page.Languages:Page.Pause);}
        void ShowPage(Page target)
        {
            // Store redraws and the temporary checkout screen belong to the same visit.
            if(target==Page.Store && !storeVisit && Initialized)
            {
                storeVisit=true;
                var opened=GameplayData();
                opened.screen=card?page.ToString().ToLowerInvariant():"gameplay";
                TrackGameplay("store_open",opened);
            }
            else if(target!=Page.Store && target!=Page.PurchaseWait)EndStoreVisit();
            bool animate=!card || page!=target;
            if(target==Page.Languages&&animate)pendingLanguage=Mathf.Max(0,Array.IndexOf(Codes,Language));
            if(page==Page.Store && storeScroll)storePosition=storeScroll.horizontalNormalizedPosition;
            if(target==Page.Store && page!=target && page!=Page.PurchaseWait)storePosition=0;
            DestroyPanel();page=target;EnsureOverlay();
            shade=Box("Modal backdrop",safe,0,0,1,1,new Color32(32,20,18,181)).rectTransform;
            modalGroup=shade.gameObject.AddComponent<CanvasGroup>();
            var panel=Box("Panel",shade,.05f,.035f,.95f,.965f,Color.white);
            PandaSkin.Decorate(panel,"Panel");card=panel.rectTransform;FitCard();
            if(target==Page.Welcome)
            {
                DrawWelcome();
                if(animate)panelMotion=PandaSkin.Open(card,modalGroup);
                return;
            }
            string title=target==Page.Shortfall?"Not enough cash":target==Page.Pause?"PAUSED":target==Page.Settings?"Settings":target==Page.Languages?"Choose language":
                target==Page.Catalogue?"ALL ITEMS":
                target==Page.Capacity?"CARRY CAPACITY":target==Page.Help?"HOW TO PLAY":
                target==Page.Complete?"Floor complete":target==Page.Refill?refillKind:"Store";
            float inset=target==Page.Store?.31f:target==Page.Settings?.26f:target==Page.Pause?.20f:.18f;
            bool tall=target==Page.Store||target==Page.Catalogue;
            float top=tall?.965f:.947f;
            float bottom=tall?.834f:target==Page.Pause?.793f:.802f;
            var banner=Icon("Title banner","Red",card,inset,bottom,1-inset,top);
            string emblem=target==Page.Shortfall?"Cash":target==Page.Pause?"Mascot":target==Page.Store?"Shop":
                target==Page.Settings?"Settings":target==Page.Languages?"Language":
                target==Page.Capacity?"Carry":target==Page.Refill?refillKind:target==Page.Help?"Mascot":target==Page.PurchaseWait?"Shop":"Pile";
            var badge=Icon("Page icon",emblem,banner.transform,.083f,.19f,.216f,.81f);
            var heading=Label("Title",banner.transform,.226f,.13f,.774f,.87f,Translate(title),35,Cream);
            heading.alignByGeometry=true;
            PandaSkin.Outline(heading);
            if(!choosingLanguage && target!=Page.PurchaseWait)
            {
                float side=target==Page.Pause?58f:target==Page.Catalogue?72f:68f;
                float y=target==Page.Catalogue?.918f:(top+bottom)*.5f;
                var close=ButtonAt("Close",0,0,0,0,"×",ClosePanel);
                PandaPlayerHud.Dock((RectTransform)close.transform.parent,1,y,-side*.5f-19,0,side,side);
            }
            if(animate)panelMotion=PandaSkin.Open(card,modalGroup);
            if(animate)PandaSkin.Pop(badge.rectTransform,.08f);
#if CATPANDA_LIVE_SERVICES
            if(target==Page.PurchaseWait)
            {
                var parcel=Icon("Purchase icon","Carry",card,.39f,.51f,.61f,.756f);
                PandaSkin.Pop(parcel.rectTransform,.09f);
                Label("Purchase message",card,.08f,.33f,.92f,.50f,Translate("Connecting to store..."),25,Ink);
                var waiting=Rect("Waiting",card,.08f,.08f,.92f,.33f);
                Label("Please wait",waiting,.06f,.49f,.94f,1,Translate("Please wait"),23,Ink);
                PandaSkin.LoadingDots(Rect("Dots",waiting,.375f,.04f,.625f,.46f));
                resumePurchase=ButtonAt("Continue playing",.26f,.098f,.74f,.29f,Translate("RESUME"),ClosePanel,face:"Green").transform.parent.gameObject;
                resumePurchase.SetActive(false);
                return;
            }
#endif
            if(target==Page.Shortfall){DrawShortfall();return;}
            if(target==Page.Pause)
            {
                ButtonAt("Resume",.193f,.558f,.807f,.728f,Translate("RESUME"),ClosePanel);
                ButtonAt("Settings",.193f,.348f,.807f,.518f,Translate("Settings"),()=>ShowPage(Page.Settings),face:"Gold");
                ButtonAt("Store",.193f,.138f,.807f,.308f,Translate("Store"),()=>ShowPage(Page.Store),face:"Blue");
                return;
            }
            if(target==Page.Catalogue||target==Page.Capacity||target==Page.Help||target==Page.Complete||target==Page.Refill){DrawExtraPage(target);return;}
            if(target==Page.Languages){
                for(int i=0;i<Codes.Length;i++){
                    int n=i;float x=.065f+(i%3)*.293f,y=.686f-(i/3)*.112f;
                    var f=Resources.Load<Font>("CatPanda/Locale/Fonts/"+FontName(Codes[i]));
                    var titleNative=Codes[i]=="ar"?LabArabic.Shape(Native[i]):Native[i];
                    ButtonAt(Codes[i],x,y,x+.282f,y+.104f,titleNative,()=>{pendingLanguage=n;ShowPage(Page.Languages);},true,f,
                        face:i==pendingLanguage?"Gold":"Ivory");
                }
                ButtonAt("Apply",.32f,.06f,.68f,.19f,Translate("APPLY"),()=>SelectLanguage(Codes[pendingLanguage]),face:"Green");
                return;
            }
            if(target==Page.Settings){
                bool validPolicy=Uri.TryCreate(settings.privacyPolicyUrl,UriKind.Absolute,out var policy)
                    && policy.Scheme==Uri.UriSchemeHttps && string.IsNullOrEmpty(policy.UserInfo);
                PrefButton("Sound","CatPanda.Sound",.07f,.624f);
                PrefButton("Haptics","CatPanda.Haptic",.515f,.624f);
                SettingSlider("LOOK SENSITIVITY","CatPanda.LookSpeed",.07f,.45f,.50f,1.80f);
                SettingSlider("MOVE SPEED","CatPanda.MoveSpeed",.515f,.45f,.65f,1.50f);
                ButtonAt("Language",.07f,.28f,.485f,.414f,Translate("Language")+" · "+Native[Array.IndexOf(Codes,Language)],()=>ShowPage(Page.Languages));
                ButtonAt("Graphics",.515f,.28f,.93f,.414f,Translate("Quality")+" · "+Translate(QualityChoice),()=>{
                    var levels=new[]{"Auto","Low","Medium","High"};ApplyQuality(levels[(Array.IndexOf(levels,QualityChoice)+1)%4]);PlayerPrefs.Save();ShowPage(page);});
#if CATPANDA_LIVE_SERVICES
                ButtonAt("Help",.07f,.107f,.31f,.235f,Translate("HOW TO PLAY"),()=>OpenExtraPage(Page.Help),face:"Gold");
                ButtonAt("Privacy",.327f,.107f,.647f,.235f,Translate("PRIVACY POLICY"),()=>Application.OpenURL(policy.AbsoluteUri),validPolicy);
                ButtonAt("Restore",.664f,.107f,.93f,.235f,Translate("Restore purchases"),commerce.RestorePurchases);
                status=Label("Settings message",card,.08f,.038f,.92f,.10f,"",18,Ink);
#else
                ButtonAt("Help",.07f,.107f,.485f,.235f,Translate("HOW TO PLAY"),()=>OpenExtraPage(Page.Help),face:"Gold");
                ButtonAt("Privacy",.515f,.107f,.93f,.235f,Translate("PRIVACY POLICY"),()=>Application.OpenURL(policy.AbsoluteUri),validPolicy);
#endif
            }else ShowStore();
        }
        void SettingSlider(string title,string key,float left,float bottom,float min,float max)
        {
            var row=Box(title,card,left,bottom,left+.415f,bottom+.139f,Color.white);
            PandaSkin.Decorate(row,"Ivory");row.raycastTarget=false;
            var name=Label("Setting",row.transform,.074f,.14f,.415f,.86f,Translate(title),19,Ink);
            name.alignment=TextAnchor.MiddleLeft;
            var hit=Box("Slider",row.transform,.425f,.015f,.798f,.985f,Color.clear);
            var rail=Box("Track",hit.transform,.04f,.36f,.96f,.64f,Color.white);
            PandaSkin.Decorate(rail,"Dark");rail.raycastTarget=false;
            var handles=Rect("Thumb travel",hit.transform,.11f,0,.89f,1);
            var handle=Box("Thumb",handles,0,.2f,0,.8f,Color.white);
            handle.rectTransform.sizeDelta=new Vector2(34,0);PandaSkin.Decorate(handle,"Round");handle.raycastTarget=false;
            var value=Label("Value",row.transform,.807f,.15f,.946f,.85f,"",19,Ink);
            var slider=hit.gameObject.AddComponent<Slider>();
            slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;
            slider.minValue=min;slider.maxValue=max;slider.SetValueWithoutNotify(Mathf.Clamp(PlayerPrefs.GetFloat(key,1),min,max));
            string Display(float v)=>v.ToString("0.00")+"×";
            value.text=Display(slider.value);
            slider.onValueChanged.AddListener(v=>{
                PlayerPrefs.SetFloat(key,v);value.text=Display(v);if(Player)Player.ReadControls();
            });
        }
        void PrefButton(string label,string key,float x,float y)
        {
            bool on=PlayerPrefs.GetInt(key,1)!=0;
            Image chip=null;
            Text state=null;
            void RefreshState()
            {
                PandaSkin.Decorate(chip,on?"Green":"Dark");
                state.text=Translate(on?"On":"Off");
            }
            var button=ButtonAt(label,x,y,x+.415f,y+.137f,Translate(label),()=>{
                on=!on;
                PlayerPrefs.SetInt(key,on?1:0);PlayerPrefs.Save();
                if(Player)Player.RefreshPreferences();
                RefreshState();
                PandaSkin.Pulse(chip.rectTransform);
            },face:"Ivory");
            var caption=button.transform.Find("Label").GetComponent<Text>();
            caption.rectTransform.anchorMin=new Vector2(.08f,.13f);
            caption.rectTransform.anchorMax=new Vector2(.605f,.87f);
            chip=Box("State",button.transform,.63f,.16f,.93f,.84f,Color.white);
            chip.raycastTarget=false;
            state=Label("Value",chip.transform,.11f,.09f,.89f,.91f,"",21,Cream);
            state.alignByGeometry=true;
            PandaSkin.Outline(state);
            RefreshState();
        }
        Action refreshStore;
        void ShowStore()
        {
            var viewport=Rect("Store viewport",card,.054f,.245f,.946f,.809f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color=Color.clear;
            var content=Rect("Products",viewport,0,0,0,1);
            content.pivot=new Vector2(0,.5f);
            // Four whole cards fit at a time. Scale both the gap and cards with the safe area.
            const int products=6;
            const float gap=.016f, width=(1f-3*gap)/4;
            float span=products*(width+gap)-gap;
            content.anchorMax=new Vector2(span,1);
            content.offsetMin=content.offsetMax=Vector2.zero;
            storeScroll=viewport.gameObject.AddComponent<PandaStoreScroll>();
            storeScroll.horizontal=true;storeScroll.vertical=false;
            storeScroll.movementType=ScrollRect.MovementType.Clamped;
            storeScroll.decelerationRate=.08f;storeScroll.scrollSensitivity=55;
            storeScroll.viewport=viewport;storeScroll.content=content;

            var track=Box("Store scrollbar",card,.08f,.187f,.92f,.245f,Color.clear);
            Icon("Rail","Dark",track.transform,0,.29f,1,.71f);
            var travel=Rect("Travel",track.transform,.003f,.34f,.997f,.66f);
            var grip=Icon("Thumb","Gold",travel,0,0,1,1);
            var bar=track.gameObject.AddComponent<Scrollbar>();
            bar.targetGraphic=grip;bar.handleRect=grip.rectTransform;
            bar.navigation=new Navigation{mode=Navigation.Mode.None};
            storeScroll.horizontalScrollbar=bar;

            for(int i=0;i<products;i++)
            {
                bool noAds=i==0,bigCash=i==2;
                var kind=i==3?SupplyKind.Magnet:i==4?SupplyKind.Search:i==5?SupplyKind.Slot:SupplyKind.Cash;
                float x=i*(width+gap);
                var tile=Icon("Product "+i,"Panel",content,x/span,.003f,(x+width)/span,.997f);
                string title=noAds?"Remove ads":bigCash?"BIG CASH":kind==SupplyKind.Slot?"CARRY SLOTS":kind.ToString();
                var ribbon=Icon("Product heading","Red",tile.transform,.066f,.801f,.934f,.949f);
                var name=Label("Product",ribbon.transform,.09f,.12f,.91f,.88f,Translate(title),23,Cream);
                name.alignByGeometry=true;PandaSkin.Outline(name);
                var art=Rect("Product art",tile.transform,.205f,.45f,.795f,.771f);
                if(bigCash)
                {
                    Icon("Cash stack","Cash",art,0,.17f,.78f,1);
                    Icon("Cash stack","Cash",art,.22f,0,1,.83f);
                }
                else Icon("Product icon",noAds?"NoAds":kind==SupplyKind.Slot?"Carry":kind.ToString(),art,0,0,1,1);
                PandaSkin.Pop(art,.07f+.035f*(i%4));
                int amount=bigCash?settings.largeCashAmount:kind==SupplyKind.Cash?settings.smallCashAmount:
                    kind==SupplyKind.Magnet?settings.magnetPackAmount:kind==SupplyKind.Search?settings.searchPackAmount:settings.slotPackAmount;
                string contents=noAds?Translate("No forced ads"):"+"+amount.ToString("N0")+" "+Translate(kind==SupplyKind.Slot?"Slots":kind.ToString());
                Label("Contents",tile.transform,.09f,.337f,.91f,.452f,contents,22,Ink);
                var badge=Icon("Price badge","Dark",tile.transform,.104f,.215f,.896f,.33f);
                var price=Label("Price",badge.transform,.085f,.105f,.915f,.895f,Translate("Unavailable"),20,Cream);
                price.alignByGeometry=true;
                Action buy=null;
#if CATPANDA_LIVE_SERVICES
                buy=noAds?(Action)commerce.BuyRemoveAds:bigCash?(Action)(()=>commerce.BuyLargeCash()):()=>commerce.Buy(kind);
#endif
                var face=ButtonAt(noAds?"Remove ads":bigCash?"Cash pack":"Buy "+kind,.085f,.054f,.915f,.206f,
                    Translate("PURCHASE"),buy,false,parent:tile.transform,face:"Green");
#if CATPANDA_LIVE_SERVICES
                var purchase=face.GetComponentInParent<Button>();
                refreshStore+=()=>{
                    string cost=noAds?commerce.RemoveAdsPrice:bigCash?commerce.LargeCashPrice():commerce.Price(kind);
                    bool owned=noAds&&commerce.AdsRemoved;
                    price.text=owned?Translate("ADS REMOVED"):cost??Translate("Unavailable");
                    purchase.interactable=noAds?!commerce.Busy&&!owned&&cost!=null:bigCash?commerce.CanBuyLargeCash:commerce.CanBuy(kind);
                };
#endif
            }
            int reward=settings.rewardedCashAmount;
            Action watch=null;
#if CATPANDA_LIVE_SERVICES
            watch=()=>commerce.Watch(SupplyKind.Cash);
            const float offerLeft=.178f;
#else
            const float offerLeft=.329f;
#endif
            var offer=ButtonAt("Watch Cash",offerLeft,.078f,offerLeft+.342f,.181f,Translate("WATCH AD")+"  +"+reward.ToString("N0"),
                watch,false,face:"Gold");
            Icon("Cash reward","Cash",offer.transform,.788f,.18f,.916f,.82f);
#if CATPANDA_LIVE_SERVICES
            var video=offer.GetComponentInParent<Button>();
            refreshStore+=()=>video.interactable=commerce.RewardReady&&reward>0;
            ButtonAt("Restore",.546f,.078f,.822f,.181f,Translate("Restore purchases"),commerce.RestorePurchases);
#endif
            status=Label("Store message",card,.09f,.025f,.91f,.076f,Translate(lastStatus),18,Ink);
            refreshStore?.Invoke();
            Canvas.ForceUpdateCanvases();
            storeScroll.horizontalNormalizedPosition=storePosition;
        }

        void ClosePanel()
        {
            if(choosingLanguage||closing||!card)return;
#if CATPANDA_LIVE_SERVICES
            if(commerce && commerce.PurchaseBusy && !dismissedPurchase && (page==Page.Store||page==Page.PurchaseWait))
            {
                if(!commerce.CanClosePurchaseUI)return;
                dismissedPurchase=true;
            }
#endif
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
            EndStoreVisit();
            DestroyPanel();menu=false;closedFrame=Time.frameCount;
            if(Player)Player.SetMenu(ConnectionBlocked);
            ReviewAfterCompletion();
        }
        void DestroyPanel()
        {
            closing=false;panelMotion?.Kill();panelMotion=null;
            if(page==Page.Settings && card)PlayerPrefs.Save();
            if(shade){shade.gameObject.SetActive(false);Destroy(shade.gameObject);}
            rewardMessageRemaining=0;
            shade=null;card=null;modalGroup=null;storeScroll=null;refreshStore=null;status=null;
        }
        void UpdateCountdown(float seconds)
        {
            if(seconds<=0){if(adBanner)adBanner.gameObject.SetActive(false);return;}
            EnsureOverlay();
            if(!adBanner)
            {
                var banner=Icon("Ad countdown","Dark",safe,0,0,0,0);
                adBanner=PandaPlayerHud.Dock(banner.rectTransform,.5f,1,0,-111,416,78);
                Icon("Video","Video",adBanner,.067f,.19f,.21f,.81f);
                countdown=Label("Ad warning",adBanner,.228f,.13f,.92f,.87f,"",28,Cream);
                countdown.alignByGeometry=true;
                PandaSkin.Outline(countdown);
            }
            if(adBanner.GetSiblingIndex()!=safe.childCount-1)adBanner.SetAsLastSibling();
            adBanner.gameObject.SetActive(true);
            countdown.text=Translate("Displaying Ad In")+" "+Mathf.CeilToInt(seconds);
        }
        void LateUpdate()
        {
            if(safe && previousSafe!=Screen.safeArea)SizeSafe();
            if(rewardMessageRemaining>0 && status)
            {
                // Do not consume the whole message on a long frame returning from a video.
                rewardMessageRemaining-=Mathf.Min(Time.unscaledDeltaTime,.1f);
                if(rewardMessageRemaining<=0)status.text="";
            }
#if CATPANDA_LIVE_SERVICES
            if(commerce)
            {
                bool waiting=commerce.PurchaseBusy;
                if(!waiting)dismissedPurchase=false;
                if(menu&&!closing && page==Page.Store && waiting&&!dismissedPurchase)ShowPage(Page.PurchaseWait);
                if(menu&&!closing && page==Page.PurchaseWait)
                {
                    if(!waiting)ShowPage(Page.Store);
                    else if(resumePurchase.activeSelf!=commerce.CanClosePurchaseUI)
                    {
                        resumePurchase.SetActive(commerce.CanClosePurchaseUI);
                        card.Find("Waiting").gameObject.SetActive(!commerce.CanClosePurchaseUI);
                        if(commerce.CanClosePurchaseUI)PandaSkin.Pop((RectTransform)resumePurchase.transform);
                        card.Find("Purchase message").GetComponent<Text>().text=Translate(commerce.CanClosePurchaseUI?"Purchase confirmation pending.":"Connecting to store...");
                    }
                }
            }
            if(!menu||closing||(page!=Page.Store&&page!=Page.Refill&&page!=Page.Capacity)||commerce==null||Time.unscaledTime<nextOfferCheck)return;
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
            hash=unchecked(hash*31+(commerce.Busy?1:0));
            if(hash!=lastOffers && (panelMotion==null||!panelMotion.IsActive()))
            {
                lastOffers=hash;
                if(page==Page.Store)refreshStore();
                else ShowPage(page);
            }
#endif
        }
    }

    internal sealed class PandaStoreScroll : ScrollRect
    {
        // A tap to stop a moving shelf must not also buy the product under the finger.
        public override void OnInitializePotentialDrag(UnityEngine.EventSystems.PointerEventData data)
        {
            if(Mathf.Abs(velocity.x)>20f)data.eligibleForClick=false;
            base.OnInitializePotentialDrag(data);
        }
    }
}

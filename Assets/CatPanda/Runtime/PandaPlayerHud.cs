using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatPanda
{
    // All positions are relative to the device safe area. Decorative graphics ignore pointer input.
    internal sealed class PandaPlayerHud
    {
        internal readonly GameObject Root;
        internal readonly RectTransform Safe;
        internal readonly Text Target, Toast, Inventory, Progress, Direction, SearchDirection, Hint;
        internal readonly Image Portrait, RidePortrait, PlaceFill, PrimaryIcon;
        internal readonly Text Primary, Search, Drop, Magnet, Ride, Settings, Empty;
        internal readonly RectTransform Stick, Thumb, TutorialSwipeArea;
        internal readonly RectTransform SearchRefill, MagnetRefill;
        const float StickDiameter=155f, ThumbDiameter=60f, StickHome=115f;
        internal readonly PandaTouchSurface WalkPad,LookPad;
        internal readonly GameObject SettingsPanel;
        internal readonly Text SettingsHeading, SoundSetting, HapticSetting, CloseSetting;
        internal Action OpenCatalogue, OpenStore;
        internal Action<string> OpenRefill;
        internal readonly Text Store, Goal, SearchBalance, MagnetBalance;
        internal readonly Image GoalFill;
        internal readonly Text Wallet, Collected, Items, Capacity;
        internal readonly RectTransform GoalCard, DropControl, RideControl, SelectedCard;
        readonly RectTransform[] sizedActions;
        internal Action OpenCapacity, ToggleInventory;
        RectTransform inventoryRows;
        readonly RectTransform inventoryArrow;
        int inventoryPage;
        RectTransform routeMarker;
        const float MarkerSize=62f;
        internal static readonly Vector2 ArrowAnchor=new Vector2(.5f,.74f);
        internal Vector2 ArrowOrigin=>screenSafe.min+Vector2.Scale(screenSafe.size,ArrowAnchor);
        float markerSince;
        bool toastRaised;
        internal RectTransform GuideControl=>routeMarker;
        Image routeArrow,arrivalFace,arrivalToy;
        CanvasGroup pinGroup;
        readonly Font fallbackFont;
        readonly Action playButton;
        Rect screenSafe;
        int pixelW, pixelH;
        readonly Color navy = new Color32(26,49,52,236);
        readonly Color mint = new Color32(163,233,201,255);
        readonly Color cream = new Color32(250,247,235,255);

        internal PandaPlayerHud(Transform parent, Action interact, Action cycle, Action drop,
            Action search, Action magnet, Action ride, Action settings, Action sound, Action haptics, Action close,Action<Vector2> tap,Action playButton)
        {
            this.playButton=playButton;
            Root = new GameObject("Sorting HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            Root.transform.SetParent(parent,false);
            var canvas = Root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12;
            var scaler = Root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (!EventSystem.current && !UnityEngine.Object.FindFirstObjectByType<EventSystem>())
                new GameObject("Sorting UI Input",typeof(EventSystem),typeof(StandaloneInputModule)).transform.SetParent(parent,false);
            fallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Safe = RectNode("Safe area",Root.transform);
            FitSafe();
            // The floor receives gestures underneath buttons and modal canvases.
            LookPad=TouchZone("Look touchpad",1,1);
            WalkPad=TouchZone("Movement zone",.36f,.78f);
            LookPad.Tap=tap;
            // The tutorial opens this part of the free-look surface between the HUD buttons.
            TutorialSwipeArea=Area("Tutorial swipe area",LookPad.transform,.39f,.11f,.865f,.72f);
            Settings=Tool("Pause","Pause",0,1,45,-51,58,settings);
            Items=Tool("Floor progress • All items","Pile",0,1,146,-51,68,()=>OpenCatalogue?.Invoke(),captionSize:18);
            // Reserve two lines for longer translations above the satchel.
            Items.rectTransform.offsetMin=new Vector2(-30,-5);
            Items.rectTransform.offsetMax=new Vector2(30,26);
            Items.alignment=TextAnchor.UpperCenter;
            Items.raycastTarget=true;
            var inventory=Dock(Panel("Satchel",Safe,0,0,0,0,navy),0,1,146,-129,259,54);
            var satchel=ButtonArt(inventory,"Dark",()=>ToggleInventory?.Invoke());
            Collected=Label("Collected count",satchel,.045f,.13f,.84f,.87f,19,cream);
            inventoryArrow=Dock(Graphic("Expand collected items",satchel,0,0,0,0).rectTransform,.88f,.5f,0,0,22,22);
            PandaSkin.Decorate(inventoryArrow.GetComponent<Image>(),"Guide");
            inventoryArrow.localRotation=Quaternion.Euler(0,0,-90);
            Capacity=Tool("Capacity","Carry",0,1,316,-129,64,()=>OpenCapacity?.Invoke(),false);
            var capacityPlus=Graphic("Increase capacity",ControlRoot(Capacity),0,0,0,0);
            Dock(capacityPlus.rectTransform,1,1,-6,-6,30,30);
            PandaSkin.Decorate(capacityPlus,"Green");
            capacityPlus.raycastTarget=true; // The badge extends beyond the button's corner.
            Label("Plus",capacityPlus.transform,0,0,1,1,24,cream).text="+";
            var selected=Dock(Panel("Selected toy",Safe,0,0,0,0,navy),.5f,0,0,37,304,52);
            SelectedCard=selected;
            var selection=ButtonArt(selected,"Dark",cycle);
            var portraitFrame=Panel("Portrait backing",selection,.065f,.13f,.245f,.87f,cream);
            PandaSkin.Decorate(portraitFrame.GetComponent<Image>(),"Ivory");
            Portrait=Graphic("Held toy portrait",portraitFrame,.19f,.15f,.81f,.85f);Portrait.preserveAspect=true;
            Inventory=Label("Held toy and carry count",selection,.27f,.12f,.90f,.88f,18,cream);
            var floor=Dock(Panel("Floor progress",Safe,0,0,0,0,navy),.5f,1,0,-34,316,52);
            PandaSkin.Decorate(floor.GetComponent<Image>(),"Dark");
            Progress=Label("Sorted count",floor,.08f,.10f,.92f,.90f,21,cream);
            Progress.alignByGeometry=true;
            var track=Panel("Progress track",floor,.18f,.14f,.82f,.19f,new Color32(98,66,47,255));
            PlaceFill=Graphic("Progress fill",track,0,0,0,1);PlaceFill.color=mint;
            Store=Tool("Store","Shop",1,1,-282,-51,68,()=>OpenStore?.Invoke(),captionSize:18);
            Store.raycastTarget=true;
            var wallet=Dock(Panel("Cash balance",Safe,0,0,0,0,navy),1,1,-126,-38,218,53);
            var walletFace=ButtonArt(wallet,"Dark",()=>OpenStore?.Invoke());
            PandaSkin.Decorate(Graphic("Cash icon",walletFace,-.02f,.02f,.26f,.98f),"Cash");
            Wallet=Label("Wallet amount",walletFace,.25f,.10f,.74f,.90f,25,cream);
            var walletPlus=Dock(Graphic("Store shortcut",walletFace,0,0,0,0).rectTransform,.865f,.5f,0,0,34,34);
            PandaSkin.Decorate(walletPlus.GetComponent<Image>(),"Green");
            var plus=Label("Wallet store",walletPlus,0,0,1,1,25,cream);
            plus.text="+";PandaSkin.Outline(plus);
            GoalCard=Dock(Panel("Sorting goal",Safe,0,0,0,0,navy),1,1,-172,-141,312,82);
            PandaSkin.Decorate(GoalCard.GetComponent<Image>(),"Ivory");
            PandaSkin.Decorate(Graphic("Guide cat",GoalCard,.72f,.12f,.90f,.89f),"Mascot");
            Goal=Label("Goal count",GoalCard,.075f,.25f,.74f,.87f,20,PandaSkin.Ink);
            var goalTrack=Panel("Goal track",GoalCard,.13f,.22f,.67f,.28f,new Color32(130,93,59,255));
            GoalFill=Graphic("Goal fill",goalTrack,0,0,0,1);GoalFill.color=new Color32(79,153,87,255);
            // The camera ray uses the viewport centre, even with an asymmetric screen notch.
            var focus=Dock(RectNode("Crosshair",Root.transform),.5f,.5f,0,0,24,24);
            var edge=new Color32(38,22,27,242);
            foreach(var dir in new[]{Vector2.left,Vector2.right,Vector2.up,Vector2.down})
            {
                var p=dir*8;
                var arm=Dock(Panel("Stroke",focus,0,0,0,0,edge),.5f,.5f,p.x,p.y,10,6);
                if(dir.y!=0)arm.localRotation=Quaternion.Euler(0,0,90);
                Panel("Highlight",arm,.12f,.25f,.88f,.75f,Color.white);
            }
            Target=Label("Target name",Safe,.31f,.33f,.69f,.39f,23,cream);
            PandaSkin.Outline(Target,true,2.1f);
            Toast=Label("Status",Safe,.27f,.56f,.73f,.64f,23,cream);
            PandaSkin.Outline(Toast,true);
            Direction=Label("Destination",Safe,.30f,.63f,.70f,.69f,19,new Color32(255,231,176,255));
            PandaSkin.Outline(Direction,true);
            SearchDirection=Label("Search bearing",Safe,.29f,.11f,.71f,.17f,18,cream);
            PandaSkin.Outline(SearchDirection,true);
            Primary=Tool("Interact","Pinch",1,0,-92,92,122,interact,actionHasSound:true);
            PrimaryIcon=ControlRoot(Primary).Find("Face/Icon").GetComponent<Image>();
            // Leave space between the two hit areas even at the largest action scale.
            Drop=Tool("Drop","Throw",1,0,-222,201,90,drop,actionHasSound:true);
            DropControl=ControlRoot(Drop);
            RideControl=Dock(Panel("Rack ride",Safe,0,0,0,0,Color.clear),1,.5f,-236,0,160,86);
            var rideFace=ButtonArt(RideControl,"Green",ride);
            RidePortrait=Graphic("Destination toy",rideFace,.18f,.435f,.42f,.88f);
            RidePortrait.preserveAspect=true;
            PandaSkin.Decorate(Graphic("To rack",rideFace,.43f,.53f,.57f,.77f),"Guide");
            DrawShelf(rideFace);
            Ride=Label("Caption",rideFace,.10f,.175f,.90f,.45f,19,cream);
            Ride.alignByGeometry=true;
            PandaSkin.Outline(Ride,true);
            var fare=Dock(Panel("Ride fare",rideFace,0,0,0,0,navy),.5f,0,0,-6,78,31);
            PandaSkin.Decorate(fare.GetComponent<Image>(),"Dark");
            PandaSkin.Decorate(Graphic("Cash",fare,.095f,.08f,.49f,.92f),"Cash");
            var price=Label("Fare",fare,.46f,.09f,.86f,.91f,19,cream);
            price.alignByGeometry=true;price.text=PandaFloor.RackRidePrice.ToString();
            Search=Tool("Search","Search",1,.5f,-74,26,82,search,actionHasSound:true);
            Magnet=Tool("Magnet","Magnet",1,.5f,-74,-103,82,magnet,actionHasSound:true);
            SearchBalance=BoosterBadge(Search,"Search",out SearchRefill);
            MagnetBalance=BoosterBadge(Magnet,"Magnet",out MagnetRefill);
            Hint=Label("Desktop controls",Safe,.015f,.017f,.22f,.085f,14,cream,TextAnchor.LowerLeft);
            Hint.gameObject.SetActive(false);
            Stick=Dock(Panel("Move pad",WalkPad.transform,0,0,0,0,navy),0,0,StickHome,StickHome,StickDiameter,StickDiameter);
            PandaSkin.Decorate(Stick.GetComponent<Image>(),"Stick");
            Thumb=Dock(Panel("Move thumb",Stick,0,0,0,0,cream),.5f,.5f,0,0,ThumbDiameter,ThumbDiameter);
            PandaSkin.Decorate(Thumb.GetComponent<Image>(),"Thumb");
            WalkPad.Stick=Stick;WalkPad.Thumb=Thumb;WalkPad.StickGroup=Stick.gameObject.AddComponent<CanvasGroup>();WalkPad.Rest();
            sizedActions=new[]{ControlRoot(Primary),DropControl,RideControl,ControlRoot(Search),ControlRoot(Magnet)};
            SettingsPanel=Panel("Settings backdrop",Safe,0,0,1,1,new Color32(13,29,32,180)).gameObject;
            SettingsPanel.GetComponent<Image>().raycastTarget=true;
            var dialog=Panel("Settings card",SettingsPanel.transform,.24f,.22f,.76f,.80f,navy);
            PandaSkin.Decorate(dialog.GetComponent<Image>(),"Panel");
            SettingsHeading=Label("Settings title",dialog,.07f,.79f,.93f,.94f,24,PandaSkin.Ink);
            SoundSetting=Button("Sound",dialog,.10f,.53f,.90f,.70f,cream,navy,sound);
            HapticSetting=Button("Haptics",dialog,.10f,.32f,.90f,.49f,cream,navy,haptics);
            CloseSetting=Button("Close",dialog,.25f,.08f,.75f,.25f,mint,navy,close);
            SettingsPanel.SetActive(false);
            Empty=Label("Finish",Safe,.19f,.67f,.81f,.76f,26,cream);
            PandaSkin.Outline(Empty,true);
        }
        void DrawShelf(RectTransform face)
        {
            var wood=new Color32(84,42,15,255);
            var trim=new Color32(255,196,44,255);
            var rack=Panel("Shelf",face,.60f,.47f,.79f,.85f,wood);
            Panel("Frame",rack,.07f,.07f,.93f,.94f,new Color32(26,198,183,255));
            for(int i=0;i<2;i++)
            {
                float y=.13f+.37f*i;
                Panel("Bay",rack,.15f,y,.85f,y+.27f,new Color32(2,87,91,255));
                Panel("Shelf edge",rack,.1f,y-.05f,.9f,y+.02f,Color.white);
            }
            Panel("Crown",rack,.04f,.82f,.96f,.96f,trim);
        }
        internal PandaMagnetTrail NewTrail()
        {
            var area=Area("Magnet trail",Root.transform,0,0,1,1);
            area.SetAsFirstSibling();
            var trail=area.gameObject.AddComponent<PandaMagnetTrail>();
            trail.raycastTarget=false;
            return trail;
        }
        PandaTouchSurface TouchZone(string name,float right,float top)
        {
            var image=Graphic(name,Safe,0,0,right,top);image.color=Color.clear;image.raycastTarget=true;
            return image.gameObject.AddComponent<PandaTouchSurface>();
        }
        internal void BlockPads(bool block)
        {
            WalkPad.Blocked=LookPad.Blocked=block;WalkPad.ResetGesture();LookPad.ResetGesture();
        }
        internal void ApplySizes(float joystick,float action,bool teachingMove=false)
        {
            joystick=Mathf.Clamp(joystick,.85f,1.15f);action=Mathf.Clamp(action,.85f,1.15f);
            if(teachingMove)joystick*=1.2f;
            Stick.sizeDelta=Vector2.one*StickDiameter*joystick;
            Thumb.sizeDelta=Vector2.one*ThumbDiameter*joystick;
            Stick.anchoredPosition=Vector2.one*(StickHome+(Stick.sizeDelta.x-StickDiameter)*.5f);
            WalkPad.Rest();
            foreach(var control in sizedActions)control.localScale=Vector3.one*action;
        }

        internal static RectTransform Dock(RectTransform r,float ax,float ay,float x,float y,float width,float height)
        {
            r.anchorMin=r.anchorMax=new Vector2(ax,ay);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(width,height);return r;
        }
        internal static RectTransform ControlRoot(Text label)=>label.GetComponentInParent<Button>(true).GetComponent<RectTransform>();
        Text Tool(string name,string icon,float ax,float ay,float x,float y,float size,Action action,bool caption=true,bool actionHasSound=false,int captionSize=16)
        {
            var hit=Dock(Panel(name,Safe,0,0,0,0,Color.clear),ax,ay,x,y,size,caption?size+24:size);
            var face=ButtonArt(hit,icon=="Hand"||icon=="Pause"?icon:"Round",action,actionHasSound);
            if(caption)face.offsetMin=new Vector2(0,24);
            if(icon!="Hand"&&icon!="Pause")PandaSkin.Decorate(Graphic("Icon",face,.19f,.19f,.81f,.81f),icon);
            bool booster=name=="Search"||name=="Magnet";
            if(actionHasSound)
            {
                float width=booster?size+24f:size*.78f;
                var plate=Dock(Panel("Caption plate",hit,0,0,0,0,navy),.5f,0,0,11,width,booster?25:21);
                PandaSkin.Decorate(plate.GetComponent<Image>(),"Dark");
                plate.GetComponent<Image>().raycastTarget=false;
            }
            var label=Label("Caption",hit,0,0,1,0,captionSize,cream);
            float captionMargin=booster?0:actionHasSound?-size*.12f:22;
            label.rectTransform.offsetMin=new Vector2(-captionMargin,booster?1:0);
            label.rectTransform.offsetMax=new Vector2(captionMargin,booster?21:23);
            if(booster)label.alignByGeometry=true;
            PandaSkin.Outline(label,true);label.enabled=caption;
            return label;
        }
        Text BoosterBadge(Text label,string kind,out RectTransform refillFace)
        {
            var root=ControlRoot(label);
            var count=Dock(Panel(kind+" stock",root,0,0,0,0,navy),0,1,4,-9,38,32);
            var hit=Dock(Panel("Refill "+kind,root,0,0,0,0,Color.clear),1,1,-1,-6,40,40);
            refillFace=ButtonArt(hit,"Round",()=>OpenRefill?.Invoke(kind));
            Label("Refill",refillFace,0,0,1,1,25,PandaSkin.Ink).text="+";
            return Label("Quantity",count,.06f,.06f,.94f,.94f,20,cream);
        }
        internal void SetBoosterCount(Text count,int uses)
        {
            count.text=uses.ToString();
            PandaSkin.Decorate(count.transform.parent.GetComponent<Image>(),"Dark");
        }
        internal void HideInventory()
        {
            if(inventoryRows){inventoryRows.gameObject.SetActive(false);UnityEngine.Object.Destroy(inventoryRows.gameObject);}
            inventoryRows=null;
            inventoryArrow.localRotation=Quaternion.Euler(0,0,-90);
        }
        internal void ToggleList(PandaFloor stock,Func<int,Sprite> portrait,Func<string,string> translate,Action<int> select)
        {
            if(inventoryRows){HideInventory();return;}
            inventoryPage=0;DrawList(stock,portrait,translate,select);
        }
        void DrawList(PandaFloor stock,Func<int,Sprite> portrait,Func<string,string> translate,Action<int> select)
        {
            HideInventory();
            var ids=new System.Collections.Generic.List<int>();
            var counts=new System.Collections.Generic.Dictionary<int,int>();
            for(int i=0;i<stock.InventoryCount;i++)
            {
                int id=stock.HeldAt(i),type=stock.ToyType(id);
                if(counts.ContainsKey(type))counts[type]++;else{counts.Add(type,1);ids.Add(id);}
            }
            int pages=Mathf.Max(1,(ids.Count+3)/4);
            inventoryPage=Mathf.Clamp(inventoryPage,0,pages-1);
            int rows=Mathf.Min(4,ids.Count-inventoryPage*4);
            // Tuck the drawer under the header so the border is continuous, even when empty.
            var header=ControlRoot(Collected);
            int height=52+Mathf.Max(1,rows)*50+(pages>1?50:0);
            inventoryRows=Dock(Panel("Carried toys",header,0,0,0,0,cream),.5f,1,0,-13-height*.5f,header.rect.width,height);
            inventoryRows.SetAsFirstSibling();
            PandaSkin.Decorate(inventoryRows.GetComponent<Image>(),"Panel");
            inventoryRows.GetComponent<Image>().raycastTarget=true;
            inventoryArrow.localRotation=Quaternion.Euler(0,0,90);
            if(rows==0)Label("Empty",inventoryRows,.08f,.12f,.92f,.56f,19,PandaSkin.Ink).text=translate("Empty hands");
            for(int n=0;n<rows;n++)
            {
                int id=ids[inventoryPage*4+n],type=stock.ToyType(id);
                var row=Dock(Panel("Select held toy",inventoryRows,0,0,0,0,cream),.5f,1,0,-64-50*n,228,46);
                var face=ButtonArt(row,stock.SelectedId>=0 && type==stock.ToyType(stock.SelectedId)?"Gold":"Ivory",()=>{HideInventory();select(id);});
                var tile=Panel("Toy portrait tile",face,.055f,.095f,.25f,.905f,cream);
                PandaSkin.Decorate(tile.GetComponent<Image>(),"Dark");
                var toy=Graphic("Toy",tile,.14f,.11f,.86f,.89f);toy.sprite=portrait(type);toy.preserveAspect=true;
                var label=Label("Toy name",face,.25f,.10f,.91f,.90f,16,PandaSkin.Ink);
                label.text=translate(stock.DisplayName(type))+" ×"+counts[type];
            }
            if(pages>1)
            {
                var next=Dock(Panel("More carried toys",inventoryRows,0,0,0,0,cream),.5f,0,0,34,170,44);
                var face=ButtonArt(next,"Blue",()=>{inventoryPage=(inventoryPage+1)%pages;DrawList(stock,portrait,translate,select);});
                Label("Page",face,.12f,.12f,.88f,.88f,18,cream).text=(inventoryPage+1)+" / "+pages+"  ›";
            }
        }

        internal void FitSafe()
        {
            Rect rect=Screen.safeArea;
            if (screenSafe==rect && pixelW==Screen.width && pixelH==Screen.height) return;
            screenSafe=rect; pixelW=Mathf.Max(1,Screen.width); pixelH=Mathf.Max(1,Screen.height);
            Safe.anchorMin=new Vector2(rect.xMin/pixelW,rect.yMin/pixelH);
            Safe.anchorMax=new Vector2(rect.xMax/pixelW,rect.yMax/pixelH);
            Safe.offsetMin=Safe.offsetMax=Vector2.zero;
        }

        int earned,spent;
        RectTransform cashLayer;
        Text credit,debit;
        Tween creditFade,debitFade;

        internal void CashChanged(int delta)
        {
            if(delta>0)earned+=delta;
            else spent-=delta;
        }
        internal void ShowCashChanges(int balance)
        {
            if(earned==0 && spent==0)return;
            Wallet.text=balance.ToString("N0");
            if(!cashLayer)
            {
                cashLayer=Area("Cash feedback",Safe,0,0,1,1);
                var overlay=cashLayer.gameObject.AddComponent<Canvas>();
                overlay.overrideSorting=true;overlay.sortingOrder=525;
                credit=CashLabel("Cash earned",-177, new Color32(150,255,168,255));
                debit=CashLabel("Cash spent",-76, new Color32(255,159,150,255));
            }
            if(earned>0)
            {
                ShowDelta(credit,"+"+earned.ToString("N0"),ref creditFade);
                if(!PandaSkin.ReducedMotion)FlyCash();
            }
            if(spent>0)ShowDelta(debit,"−"+spent.ToString("N0"),ref debitFade);
            PandaSkin.Pulse(Wallet.rectTransform);
            earned=spent=0;
        }
        Text CashLabel(string name,float x,Color tint)
        {
            var label=Label(name,cashLayer,0,0,0,0,29,tint);
            Dock(label.rectTransform,1,1,x,-81,100,33);
            PandaSkin.Outline(label,true);
            label.gameObject.SetActive(false);
            return label;
        }
        static void ShowDelta(Text label,string amount,ref Tween fade)
        {
            fade?.Kill();
            label.gameObject.SetActive(true);label.text=amount;
            var c=label.color;c.a=1;label.color=c;
            fade=label.DOFade(0,.24f).SetDelay(1.1f).SetUpdate(true).SetLink(label.gameObject)
                .OnComplete(()=>label.gameObject.SetActive(false));
        }
        void FlyCash()
        {
            var end=(Vector2)cashLayer.InverseTransformPoint(Wallet.rectTransform.position);
            for(int i=0;i<3;i++)
            {
                var note=Graphic("Earned cash",cashLayer,.5f,.5f,.5f,.5f);
                PandaSkin.Decorate(note,"Cash");
                var rect=note.rectTransform;rect.sizeDelta=new Vector2(41,33);
                var start=new Vector2(i*22-22,-38+12*(i%2));
                rect.anchoredPosition=start;rect.localRotation=Quaternion.Euler(0,0,12*(i-1));
                DOTween.Sequence().SetUpdate(true).SetLink(note.gameObject)
                    .AppendInterval(i*.085f)
                    .Append(rect.DOAnchorPos(start+new Vector2(-10,32),.14f).SetEase(Ease.OutQuad))
                    .Append(rect.DOAnchorPos(end,.48f).SetEase(Ease.InQuad))
                    .Join(rect.DOScale(.52f,.48f))
                    .OnComplete(()=>UnityEngine.Object.Destroy(note.gameObject));
            }
        }
        internal void Dispose()
        {
            OpenCatalogue=OpenStore=OpenCapacity=ToggleInventory=null;OpenRefill=null;
        }
        internal Vector2 PinAnchor(Vector2 pixel)
        {
            // The tip is the pivot. Leave the counter and selected toy card clear
            // even when the canvas changes aspect between layout and rendering.
            var p=Rect.PointToNormalized(screenSafe,pixel);
            float x=(MarkerSize*.5f+4f)/Mathf.Max(1,Safe.rect.width);
            float y=1f/Mathf.Clamp(Safe.rect.height,240,720);
            return new Vector2(Mathf.Clamp(p.x,x,1-x),Mathf.Clamp(p.y,70*y,1-(MarkerSize+66)*y));
        }
        void RaiseToast(bool raised)
        {
            if(toastRaised==raised)return;
            toastRaised=raised;
            float offset=raised?.15f:0;
            Toast.rectTransform.anchorMin=new Vector2(.27f,.56f+offset);
            Toast.rectTransform.anchorMax=new Vector2(.73f,.64f+offset);
        }
        internal void GuideMarker(Vector2 screenAnchor,float rotation,bool pin,Sprite portrait)
        {
            if(!routeMarker)
            {
                routeMarker=Area("Rack route marker",Safe,.5f,.72f,.5f,.72f);
                routeMarker.sizeDelta=Vector2.one*MarkerSize;
                routeArrow=MakeGuideShape("Direction arrow",false);
                arrivalFace=MakeGuideShape("Rack pin",true);
                pinGroup=arrivalFace.gameObject.AddComponent<CanvasGroup>();
                arrivalToy=Graphic("Selected toy",arrivalFace.transform,.23f,.34f,.77f,.88f);
                arrivalToy.preserveAspect=true;
            }
            if(!routeMarker.gameObject.activeSelf || arrivalFace.enabled!=pin)
                markerSince=PandaSkin.ReducedMotion?float.NegativeInfinity:Time.unscaledTime;
            float t=Mathf.Clamp01((Time.unscaledTime-markerSince)/.12f);
            routeMarker.localScale=Vector3.one*Mathf.SmoothStep(.82f,1f,t);
            routeMarker.gameObject.SetActive(true);
            routeMarker.anchorMin=routeMarker.anchorMax=screenAnchor;
            routeMarker.pivot=pin?new Vector2(.5f,0):new Vector2(.5f,.5f);
            routeMarker.anchoredPosition=Vector2.zero;
            routeArrow.enabled=!pin;routeArrow.rectTransform.localRotation=Quaternion.Euler(0,0,rotation);
            arrivalFace.enabled=arrivalToy.enabled=pin;
            if(pin)arrivalToy.sprite=portrait;
            RaiseToast(pin && Mathf.Abs(screenAnchor.x-.5f)<.24f && screenAnchor.y>.46f && screenAnchor.y<.66f);
        }
        PandaGuideShape MakeGuideShape(string name,bool pin)
        {
            var shape=Area(name,routeMarker,0,0,1,1).gameObject.AddComponent<PandaGuideShape>();
            shape.IsPin=pin;shape.raycastTarget=false;
            return shape;
        }
        internal void DimPin(bool preview){if(pinGroup)pinGroup.alpha=preview?.76f:1f;}
        internal void HideGuideMarker(){if(routeMarker)routeMarker.gameObject.SetActive(false);RaiseToast(false);}
        static RectTransform RectNode(string name,Transform parent)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);return r;
        }
        static RectTransform Area(string name,Transform parent,float x0,float y0,float x1,float y1)
        {
            var r=RectNode(name,parent);r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);
            r.offsetMin=r.offsetMax=Vector2.zero;return r;
        }
        Image Graphic(string name,Transform parent,float x0,float y0,float x1,float y1)
        {
            var r=Area(name,parent,x0,y0,x1,y1);var img=r.gameObject.AddComponent<Image>();img.raycastTarget=false;
            return img;
        }
        RectTransform Panel(string name,Transform parent,float x0,float y0,float x1,float y1,Color c)
        {
            var img=Graphic(name,parent,x0,y0,x1,y1);img.color=c;
            return img.rectTransform;
        }
        Text Label(string name,Transform parent,float x0,float y0,float x1,float y1,int size,Color color,TextAnchor align=TextAnchor.MiddleCenter)
        {
            var r=Area(name,parent,x0,y0,x1,y1);var txt=r.gameObject.AddComponent<Text>();
            txt.font=PandaServices.CurrentFont ? PandaServices.CurrentFont : fallbackFont;
            txt.color=color;txt.fontSize=size;txt.alignment=align;txt.raycastTarget=false;
            txt.resizeTextForBestFit=true;txt.resizeTextMinSize=10;txt.resizeTextMaxSize=size;
            return txt;
        }
        RectTransform ButtonArt(RectTransform root,string skin,Action callback,bool actionHasSound=false)
        {
            var hit=root.GetComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
            var art=Graphic("Face",root,0,0,1,1);
            PandaSkin.Decorate(art,skin);
            var button=root.gameObject.AddComponent<Button>();button.targetGraphic=art;
            PandaSkin.PressFeedback(button,art.rectTransform);
            button.onClick.AddListener(()=>
            {
                if(!button.IsInteractable())return;
                if(!actionHasSound)playButton();
                callback?.Invoke();
            });
            return art.rectTransform;
        }
        Text Button(string name,Transform parent,float x0,float y0,float x1,float y1,Color bg,Color ink,Action callback)
        {
            string skin=name=="Interact"?"Gold":name=="Close"?"Green":name=="Drop"?"Red":"Blue";
            string icon=name=="Interact"?"Hand":name=="Store"?"Shop":
                name.StartsWith("Refill ")?name.Substring(7):name;
            var r=Panel(name,parent,x0,y0,x1,y1,bg);
            var art=ButtonArt(r,skin,callback);
            if(name=="Search" || name=="Magnet" || name=="Store" || name.StartsWith("Refill "))
                PandaSkin.ExtendHitHeight(r,art,.14f);
            bool hasIcon=name!="Close" && PandaSkin.Get(icon);
            if(hasIcon)PandaSkin.Decorate(Graphic("Icon",art,.07f,.19f,.32f,.81f),icon);
            var txt=Label(name+" label",art,hasIcon?.32f:.105f,.14f,.89f,.86f,18,
                skin=="Gold"?PandaSkin.Ink:PandaSkin.White);
            if(skin!="Gold")PandaSkin.Outline(txt);
            return txt;
        }
    }
}

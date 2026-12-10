using System;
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
        internal readonly Text Target, Toast, Inventory, Progress, Direction, Hint;
        internal readonly Image Portrait, PlaceFill;
        internal readonly Text Primary, Search, Drop, Magnet, Guide, Settings, Empty;
        internal readonly RectTransform Stick, Thumb;
        internal readonly GameObject SettingsPanel;
        internal readonly Text SettingsHeading, SoundSetting, HapticSetting, CloseSetting;
        internal Action OpenCatalogue, OpenStore;
        internal Action<string> OpenRefill;
        internal readonly Text Store, Goal, SearchBalance, MagnetBalance;
        internal readonly Image GoalFill;
        internal readonly Text Wallet, Collected, Items, Capacity;
        internal readonly RectTransform GoalCard, DropControl, GuideControl, SelectedCard;
        internal Action OpenCapacity, ToggleInventory;
        RectTransform inventoryRows;
        int inventoryPage;
        RectTransform routeMarker;
        Image routeArrow,arrivalFace,arrivalToy;
        CanvasGroup pinGroup;
        readonly Font font;
        Rect screenSafe;
        int pixelW, pixelH;
        readonly Color navy = new Color32(26,49,52,236);
        readonly Color mint = new Color32(163,233,201,255);
        readonly Color cream = new Color32(250,247,235,255);

        internal PandaPlayerHud(Transform parent, Action interact, Action cycle, Action drop,
            Action search, Action magnet, Action guide, Action settings, Action sound, Action haptics, Action close)
        {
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
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Safe = RectNode("Safe area",Root.transform);
            FitSafe();
            Settings=Tool("Pause","Pause",0,1,45,-51,58,settings);
            Items=Tool("Floor progress • All items","Pile",0,1,126,-51,58,()=>OpenCatalogue?.Invoke());
            var inventory=Dock(Panel("Satchel",Safe,0,0,0,0,navy),0,1,146,-129,259,54);
            var satchel=ButtonArt(inventory,"Dark",()=>ToggleInventory?.Invoke());
            Collected=Label("Collected count",satchel,.09f,.13f,.91f,.87f,19,cream);
            Capacity=Tool("Capacity","Carry",0,1,301,-126,46,()=>OpenCapacity?.Invoke(),false);
            var selected=Dock(Panel("Selected toy",Safe,0,0,0,0,navy),.5f,0,0,37,304,52);
            SelectedCard=selected;
            var selection=ButtonArt(selected,"Dark",cycle);
            Portrait=Graphic("Held toy portrait",selection,.08f,.12f,.24f,.88f);Portrait.preserveAspect=true;
            Inventory=Label("Held toy and carry count",selection,.27f,.12f,.90f,.88f,18,cream);
            var floor=Dock(Panel("Floor progress",Safe,0,0,0,0,navy),.5f,1,0,-34,316,52);
            PandaSkin.Decorate(floor.GetComponent<Image>(),"Dark");
            Progress=Label("Sorted count",floor,.10f,.23f,.9f,.89f,21,cream);
            var track=Panel("Progress track",floor,.15f,.18f,.85f,.24f,new Color32(98,66,47,255));
            PlaceFill=Graphic("Progress fill",track,0,0,0,1);PlaceFill.color=mint;
            Store=Tool("Store","Shop",1,1,-282,-52,58,()=>OpenStore?.Invoke());
            var wallet=Dock(Panel("Cash balance",Safe,0,0,0,0,navy),1,1,-126,-38,218,53);
            var walletFace=ButtonArt(wallet,"Dark",()=>OpenStore?.Invoke());
            PandaSkin.Decorate(Graphic("Cash icon",walletFace,.07f,.14f,.32f,.86f),"Cash");
            Wallet=Label("Wallet amount",walletFace,.31f,.14f,.80f,.86f,23,cream);
            Label("Wallet store",walletFace,.78f,.16f,.92f,.84f,22,mint).text="+";
            GoalCard=Dock(Panel("Sorting goal",Safe,0,0,0,0,navy),1,1,-172,-141,312,82);
            PandaSkin.Decorate(GoalCard.GetComponent<Image>(),"Ivory");
            PandaSkin.Decorate(Graphic("Guide cat",GoalCard,.72f,.12f,.90f,.89f),"Mascot");
            Goal=Label("Goal count",GoalCard,.08f,.30f,.72f,.83f,18,PandaSkin.Ink);
            var goalTrack=Panel("Goal track",GoalCard,.13f,.22f,.67f,.28f,new Color32(130,93,59,255));
            GoalFill=Graphic("Goal fill",goalTrack,0,0,0,1);GoalFill.color=new Color32(79,153,87,255);
            var focus=Dock(Panel("Aim dot",Safe,0,0,0,0,navy),.5f,.5f,0,0,8,8);
            Panel("Dot",focus,.25f,.25f,.75f,.75f,cream);
            Target=Label("Target name",Safe,.31f,.33f,.69f,.39f,20,cream);
            PandaSkin.Outline(Target,true);
            Toast=Label("Status",Safe,.27f,.56f,.73f,.64f,23,cream);
            PandaSkin.Outline(Toast,true);
            Direction=Label("Destination",Safe,.30f,.63f,.70f,.69f,19,mint);
            PandaSkin.Outline(Direction,true);
            Primary=Tool("Interact","Hand",1,0,-91,94,108,interact);
            Drop=Tool("Drop","Drop",1,0,-207,196,77,drop);
            DropControl=ControlRoot(Drop);
            Guide=Tool("Rack guide","Guide",1,0,-224,84,81,guide);GuideControl=ControlRoot(Guide);
            Search=Tool("Search","Search",1,.5f,-72,54,72,search);
            Magnet=Tool("Magnet","Magnet",1,.5f,-72,-58,72,magnet);
            SearchBalance=Badge("Refill Search",-144,64,()=>OpenRefill?.Invoke("Search"));
            MagnetBalance=Badge("Refill Magnet",-144,-48,()=>OpenRefill?.Invoke("Magnet"));
            Hint=Label("Desktop controls",Safe,.015f,.017f,.22f,.085f,14,cream,TextAnchor.LowerLeft);
            Hint.gameObject.SetActive(false);
            Stick=Dock(Panel("Move pad",Safe,0,0,0,0,navy),0,0,103,103,145,145);
            PandaSkin.Decorate(Stick.GetComponent<Image>(),"Stick");
            Thumb=Dock(Panel("Move thumb",Stick,0,0,0,0,cream),.5f,.5f,0,0,49,49);
            PandaSkin.Decorate(Thumb.GetComponent<Image>(),"Thumb");
            Stick.gameObject.SetActive(Input.touchSupported);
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

        internal static RectTransform Dock(RectTransform r,float ax,float ay,float x,float y,float width,float height)
        {
            r.anchorMin=r.anchorMax=new Vector2(ax,ay);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(width,height);return r;
        }
        static RectTransform ControlRoot(Text label)=>label.GetComponentInParent<Button>().GetComponent<RectTransform>();
        Text Tool(string name,string icon,float ax,float ay,float x,float y,float size,Action action,bool caption=true)
        {
            var hit=Dock(Panel(name,Safe,0,0,0,0,Color.clear),ax,ay,x,y,size,caption?size+24:size);
            var face=ButtonArt(hit,icon=="Hand"||icon=="Pause"?icon:"Round",action);
            if(caption)face.offsetMin=new Vector2(0,24);
            if(icon!="Hand"&&icon!="Pause")PandaSkin.Decorate(Graphic("Icon",face,.19f,.19f,.81f,.81f),icon);
            var label=Label("Caption",hit,0,0,1,0,16,cream);
            label.rectTransform.offsetMin=new Vector2(-22,0);label.rectTransform.offsetMax=new Vector2(22,23);
            PandaSkin.Outline(label,true);label.enabled=caption;
            return label;
        }
        Text Badge(string name,float x,float y,Action action)
        {
            var hit=Dock(Panel(name,Safe,0,0,0,0,Color.clear),1,.5f,x,y,60,46);
            var face=ButtonArt(hit,"Ivory",action);
            face.offsetMin=new Vector2(0,6);face.offsetMax=new Vector2(0,-6);
            return Label("Quantity",face,.14f,.15f,.86f,.85f,16,PandaSkin.Ink);
        }
        internal void HideInventory()
        {
            if(inventoryRows){inventoryRows.gameObject.SetActive(false);UnityEngine.Object.Destroy(inventoryRows.gameObject);}
            inventoryRows=null;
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
            int height=18+Mathf.Max(1,rows)*50+(pages>1?50:0);
            inventoryRows=Dock(Panel("Carried toys",Safe,0,0,0,0,cream),0,1,158,-160-height*.5f,282,height);
            PandaSkin.Decorate(inventoryRows.GetComponent<Image>(),"Panel");
            if(rows==0)Label("Empty",inventoryRows,.08f,.1f,.92f,.9f,18,PandaSkin.Ink).text=translate("Empty hands");
            for(int n=0;n<rows;n++)
            {
                int id=ids[inventoryPage*4+n],type=stock.ToyType(id);
                var row=Dock(Panel("Select held toy",inventoryRows,0,0,0,0,cream),.5f,1,0,-34-50*n,252,46);
                var face=ButtonArt(row,id==stock.SelectedId?"Gold":"Ivory",()=>{HideInventory();select(id);});
                var toy=Graphic("Toy",face,.08f,.12f,.24f,.88f);toy.sprite=portrait(type);toy.preserveAspect=true;
                var label=Label("Toy name",face,.25f,.10f,.91f,.90f,16,PandaSkin.Ink);
                label.text=translate(stock.DisplayName(type))+" ×"+counts[type];if(PandaServices.CurrentFont)label.font=PandaServices.CurrentFont;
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

        internal void Dispose()
        {
            OpenCatalogue=OpenStore=OpenCapacity=ToggleInventory=null;OpenRefill=null;
        }
        internal void GuideMarker(Vector2 screenAnchor,float rotation,bool pin,Sprite portrait)
        {
            if(!routeMarker)
            {
                routeMarker=Area("Rack route marker",Safe,.5f,.72f,.5f,.72f);
                routeMarker.sizeDelta=new Vector2(56,56);
                routeArrow=MakeGuideShape("Direction arrow",false);
                arrivalFace=MakeGuideShape("Rack pin",true);
                pinGroup=arrivalFace.gameObject.AddComponent<CanvasGroup>();
                arrivalToy=Graphic("Selected toy",arrivalFace.transform,.23f,.34f,.77f,.88f);
                arrivalToy.preserveAspect=true;
            }
            routeMarker.gameObject.SetActive(true);
            routeMarker.anchorMin=routeMarker.anchorMax=screenAnchor;
            routeMarker.pivot=pin?new Vector2(.5f,0):new Vector2(.5f,.5f);
            routeMarker.anchoredPosition=Vector2.zero;
            routeArrow.enabled=!pin;routeArrow.rectTransform.localRotation=Quaternion.Euler(0,0,rotation);
            arrivalFace.enabled=arrivalToy.enabled=pin;
            if(pin)arrivalToy.sprite=portrait;
        }
        PandaGuideShape MakeGuideShape(string name,bool pin)
        {
            var shape=Area(name,routeMarker,0,0,1,1).gameObject.AddComponent<PandaGuideShape>();
            shape.IsPin=pin;shape.raycastTarget=false;
            return shape;
        }
        internal void DimPin(bool preview){if(pinGroup)pinGroup.alpha=preview?.76f:1f;}
        internal void HideGuideMarker(){if(routeMarker)routeMarker.gameObject.SetActive(false);}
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
            txt.font=font;txt.color=color;txt.fontSize=size;txt.alignment=align;txt.raycastTarget=false;
            txt.resizeTextForBestFit=true;txt.resizeTextMinSize=10;txt.resizeTextMaxSize=size;
            return txt;
        }
        RectTransform ButtonArt(RectTransform root,string skin,Action callback)
        {
            var hit=root.GetComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
            var art=Graphic("Face",root,0,0,1,1);
            PandaSkin.Decorate(art,skin);
            var button=root.gameObject.AddComponent<Button>();button.targetGraphic=art;
            PandaSkin.PressFeedback(button,art.rectTransform);
            button.onClick.AddListener(()=>callback?.Invoke());
            return art.rectTransform;
        }
        Text Button(string name,Transform parent,float x0,float y0,float x1,float y1,Color bg,Color ink,Action callback)
        {
            string skin=name=="Interact"?"Gold":name=="Close"?"Green":name=="Drop"?"Red":"Blue";
            string icon=name=="Interact"?"Hand":name=="Rack guide"?"Guide":name=="Store"?"Shop":
                name.StartsWith("Refill ")?name.Substring(7):name;
            var r=Panel(name,parent,x0,y0,x1,y1,bg);
            var art=ButtonArt(r,skin,callback);
            if(name=="Search" || name=="Magnet" || name=="Rack guide" || name=="Store" || name.StartsWith("Refill "))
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

using UnityEngine;
using UnityEngine.UI;

namespace CatPanda
{
    public sealed partial class PandaServices
    {
        int cataloguePage;
        int helpPage;
        const int PageSize=5;
        static readonly string[] helpArt={"Stick",null,"Pinch","Drop","Search","Magnet","Guide","Carry"};
        void OpenExtraPage(Page target)
        {
            if(!Player||choosingLanguage||closing)return;
            menu=true;Player.SetMenu(true);
            if(target==Page.Help)helpPage=0;
            if(target==Page.Catalogue)cataloguePage=0;
            ShowPage(target);
        }
        void DrawExtraPage(Page target)
        {
            var floor=Player?Player.Stock:null;
            if(floor==null)return;
            if(target==Page.Refill||target==Page.Capacity)
            {
                DrawSupplyChoices(floor,target==Page.Capacity?"Slot":refillKind);
                return;
            }
            if(target==Page.Catalogue)
            {
                var art=PandaArt.Load();int pages=(floor.VariantCount+PageSize-1)/PageSize;
                cataloguePage=Mathf.Clamp(cataloguePage,0,pages-1);
                Label("Sorted total",card,.14f,.746f,.86f,.827f,Translate("ITEMS SORTED")+"   "+floor.PlacedCount.ToString("N0")+" / "+floor.ToyCount.ToString("N0"),22,Ink);
                for(int j=0;j<PageSize;j++)
                {
                    int type=cataloguePage*PageSize+j;if(type>=floor.VariantCount)break;
                    float top=.743f-j*.113f;
                    var row=Box("Toy row",card,.075f,top-.106f,.925f,top,Color.white);
                    PandaSkin.Decorate(row,"Ivory");row.raycastTarget=false;
                    var icon=Rect("Front portrait",row.transform,.055f,.167f,.22f,.833f).gameObject.AddComponent<Image>();
                    icon.sprite=art.portraits[type];icon.preserveAspect=true;icon.raycastTarget=false;
                    PandaSkin.Pop(icon.rectTransform,j*.032f);
                    var name=Label("Toy name",row.transform,.245f,.13f,.64f,.87f,Translate(floor.DisplayName(type)),22,Ink);
                    name.alignment=TextAnchor.MiddleLeft;
                    var count=Box("Count chip",row.transform,.65f,.17f,.945f,.83f,Color.white);
                    PandaSkin.Decorate(count,"Dark");count.raycastTarget=false;
                    Label("Sorted copies",count.transform,.10f,.14f,.90f,.86f,floor.VariantPlaced(type)+" / "+floor.VariantTotal(type),18,Cream);
                }
                ButtonAt("Previous",.085f,.059f,.34f,.153f,Translate("PREVIOUS"),()=>{cataloguePage--;ShowPage(target);},cataloguePage>0);
                Label("Page",card,.36f,.059f,.64f,.153f,(cataloguePage+1)+" / "+pages,22,Ink);
                ButtonAt("Next",.66f,.059f,.915f,.153f,Translate("NEXT"),()=>{cataloguePage++;ShowPage(target);},cataloguePage+1<pages);
                return;
            }
            if(target==Page.Help)
            {
                if(helpPage==(int)Lesson.Look)
                    Rect("Lesson illustration",card,.10f,.44f,.31f,.75f).gameObject.AddComponent<PandaSwipeCue>().raycastTarget=false;
                else
                {
                    var picture=Icon("Lesson illustration",helpArt[helpPage],card,.10f,.44f,.31f,.75f);
                    if(helpPage==(int)Lesson.Move)Icon("Joystick thumb","Thumb",picture.transform,.31f,.31f,.69f,.69f);
                }
                PandaSkin.Pop((RectTransform)card.Find("Lesson illustration"));
                Label("Step",card,.34f,.671f,.90f,.78f,(helpPage+1)+" / "+lessonText.Length,24,Ink);
                Label("Instruction",card,.34f,.45f,.90f,.67f,LessonCopy(lessonText[helpPage]),31,Ink);
                ButtonAt("Replay tutorial",.25f,.29f,.75f,.44f,Translate("REPLAY TUTORIAL"),()=>{
                    ClosePanel();BeginTutorial(true);
                });
                ButtonAt("Previous",.12f,.12f,.43f,.28f,Translate("PREVIOUS"),()=>{helpPage--;ShowPage(target);},helpPage>0);
                ButtonAt("Next",.57f,.12f,.88f,.28f,Translate(helpPage+1<lessonText.Length?"NEXT":"Close"),()=>{
                    if(++helpPage<lessonText.Length)ShowPage(target);
                    else ClosePanel();
                });
                return;
            }
            var mascot=Icon("Completed floor mascot","Mascot",card,.37f,.50f,.63f,.78f);
            PandaSkin.Pop(mascot.rectTransform,.10f);
            Label("All toys sorted",card,.12f,.31f,.88f,.49f,Translate("ITEMS SORTED")+"\n"+floor.PlacedCount.ToString("N0")+" / "+floor.ToyCount.ToString("N0"),34,Ink);
            ButtonAt("Catalogue",.28f,.11f,.72f,.28f,Translate("ALL ITEMS"),()=>OpenExtraPage(Page.Catalogue));
        }
        int requiredPrice;
        void ShowCashRequired(int price)
        {
            requiredPrice=price;
            OpenExtraPage(Page.Shortfall);
        }
        void DrawShortfall()
        {
            int wallet=Player.Stock.SupplyBalance("Cash");
            var balance=Icon("Balance panel","Ivory",card,.125f,.48f,.875f,.74f);
            Icon("Cash","Cash",balance.transform,.07f,.15f,.27f,.85f);
            Label("Wallet",balance.transform,.28f,.15f,.92f,.85f,Translate("Cash balance")+"   "+wallet,27,Ink);
            Label("Missing cash",card,.10f,.31f,.90f,.49f,Translate("More cash needed")+"   "+Mathf.Max(0,requiredPrice-wallet),25,Ink);
            ButtonAt("Store",.21f,.07f,.79f,.29f,Translate("OPEN STORE"),()=>ShowPage(Page.Store),face:"Green");
        }
        void DrawSupplyChoices(PandaFloor floor,string kind)
        {
            bool capacity=kind=="Slot";
            int pack=floor.BundleAmount(kind),price=floor.BundleCost(kind);
            string balance=capacity?floor.InventoryCapacity+" / "+PandaFloor.MaximumCapacity:floor.SupplyBalance(kind).ToString();
            var stock=Icon("Owned supply","Ivory",card,.09f,.67f,.50f,.79f);
            Icon("Supply icon",capacity?"Carry":kind,stock.transform,.08f,.185f,.29f,.815f);
            Label("Balance",stock.transform,.31f,.12f,.88f,.88f,balance,22,Ink);
            var wallet=Icon("Cash balance","Ivory",card,.52f,.67f,.91f,.79f);
            Icon("Cash icon","Cash",wallet.transform,.10f,.185f,.33f,.815f);
            Label("Wallet",wallet.transform,.34f,.12f,.88f,.88f,floor.SupplyBalance("Cash").ToString("N0"),22,Ink);
            var cash=Icon("Cash offer","Panel",card,.067f,.215f,.49f,.64f);
            Icon("Offer icon","Cash",cash.transform,.31f,.565f,.69f,.866f);
            Label("Bundle quantity",cash.transform,.09f,.363f,.91f,.565f,"+"+pack+" "+Translate(capacity&&pack!=1?"CARRY SLOTS":kind),22,Ink);
            ButtonAt("Bundle "+kind,.09f,.106f,.91f,.358f,Translate("Cash")+" "+price,()=>{
                if(floor.SupplyBalance("Cash")<price){ShowCashRequired(price);return;}
                if(floor.BuyBundle(kind))
                {
                    Track("supply_cash_purchase",kind,pack);
                    Player.UiRefill();
                    ShowPage(page);
                    PandaSkin.Pulse((RectTransform)card.Find("Owned supply"));
                }
            },pack>0,parent:cash.transform,face:"Gold");
            var video=Icon("Video offer","Panel",card,.51f,.215f,.933f,.64f);
            Icon("Offer icon","Video",video.transform,.31f,.565f,.69f,.866f);
#if CATPANDA_LIVE_SERVICES
            var supply=capacity?SupplyKind.Slot:kind=="Search"?SupplyKind.Search:SupplyKind.Magnet;
            int reward=commerce.AdAmount(supply);
            if(capacity)reward=Mathf.Min(reward,PandaFloor.MaximumCapacity-floor.InventoryCapacity);
            Label("Reward quantity",video.transform,.09f,.363f,.91f,.565f,"+"+reward+" "+Translate(capacity&&reward!=1?"CARRY SLOTS":kind),22,Ink);
            ButtonAt("Watch "+kind,.09f,.106f,.91f,.358f,Translate("Watch video"),()=>commerce.Watch(supply),reward>0&&commerce.RewardReady,parent:video.transform);
#else
            Label("Video status",video.transform,.08f,.10f,.92f,.48f,Translate("Store unavailable."),20,Ink);
#endif
            ButtonAt("Store",.31f,.055f,.69f,.186f,Translate("Store"),()=>ShowPage(Page.Store));
        }
    }
}

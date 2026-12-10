using UnityEngine;
using UnityEngine.UI;

namespace CatPanda
{
    public sealed partial class PandaServices
    {
        int cataloguePage;
        int helpPage;
        const int PageSize=5;
        static readonly string[] instructions={
            "Drag on the right side of the screen to look around.",
            "Tap PICK to grab the item you are aiming at.",
            "Find an empty rack on this floor, or one holding the same item.",
            "Select a carried item to guide SEARCH and MAGNET.",
            "Increase your permanent carry capacity."
        };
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
            if(target==Page.Refill)
            {
                int amount=floor.BundleAmount(refillKind),cost=floor.BundleCost(refillKind);
                var icon=Box("Booster",card,.16f,.615f,.31f,.785f,Color.white);
                PandaSkin.Decorate(icon,refillKind);icon.raycastTarget=false;
                Label("Supply balance",card,.30f,.634f,.83f,.77f,Translate(refillKind)+"   "+floor.SupplyBalance(refillKind),26,Ink);
                var coin=Box("Cash icon",card,.11f,.426f,.22f,.55f,Color.white);
                PandaSkin.Decorate(coin,"Cash");coin.raycastTarget=false;
                Label("Wallet",card,.22f,.42f,.48f,.555f,Translate("Cash")+" "+floor.SupplyBalance("Cash"),18,Ink);
                ButtonAt("Bundle "+refillKind,.072f,.238f,.487f,.413f,"+"+amount+"  ·  "+cost+" "+Translate("Cash"),()=>{
                    if(floor.BuyBundle(refillKind)){Track("supply_cash_purchase",refillKind,amount);ShowPage(page);}
                },floor.SupplyBalance("Cash")>=cost);
#if CATPANDA_LIVE_SERVICES
                var supply=refillKind=="Search"?SupplyKind.Search:SupplyKind.Magnet;
                Label("Video offer",card,.53f,.42f,.90f,.555f,"+"+commerce.AdAmount(supply)+" "+Translate(refillKind),21,Ink);
                ButtonAt("Watch "+refillKind,.513f,.238f,.928f,.413f,Translate("Watch video"),()=>commerce.Watch(supply),commerce.RewardReady);
#endif
                ButtonAt("Store",.31f,.080f,.69f,.214f,Translate("Store"),()=>ShowPage(Page.Store));
                return;
            }
            if(target==Page.Catalogue)
            {
                var art=PandaArt.Load();int pages=(floor.VariantCount+PageSize-1)/PageSize;
                cataloguePage=Mathf.Clamp(cataloguePage,0,pages-1);
                for(int j=0;j<PageSize;j++)
                {
                    int type=cataloguePage*PageSize+j;if(type>=floor.VariantCount)break;
                    float top=.796f-j*.121f;
                    var row=Box("Toy row",card,.075f,top-.108f,.925f,top,Color.white);
                    PandaSkin.Decorate(row,"Ivory");row.raycastTarget=false;
                    var icon=Rect("Front portrait",row.transform,.055f,.08f,.22f,.92f).gameObject.AddComponent<Image>();
                    icon.sprite=art.portraits[type];icon.preserveAspect=true;icon.raycastTarget=false;
                    var name=Label("Toy name",row.transform,.245f,.13f,.64f,.87f,Translate(floor.DisplayName(type)),22,Ink);
                    name.alignment=TextAnchor.MiddleLeft;
                    var count=Box("Count chip",row.transform,.65f,.17f,.945f,.83f,Color.white);
                    PandaSkin.Decorate(count,"Dark");count.raycastTarget=false;
                    Label("Sorted copies",count.transform,.10f,.14f,.90f,.86f,floor.VariantPlaced(type)+" / "+floor.VariantTotal(type),18,Cream);
                }
                ButtonAt("Previous",.085f,.075f,.32f,.17f,Translate("PREVIOUS"),()=>{cataloguePage--;ShowPage(target);},cataloguePage>0);
                Label("Page",card,.36f,.075f,.64f,.17f,(cataloguePage+1)+" / "+pages,21,Ink);
                ButtonAt("Next",.68f,.075f,.915f,.17f,Translate("NEXT"),()=>{cataloguePage++;ShowPage(target);},cataloguePage+1<pages);
                return;
            }
            if(target==Page.Capacity)
            {
                Label("Carry limit",card,.09f,.60f,.91f,.77f,Translate("CARRY CAPACITY")+"   "+floor.InventoryCapacity+" / "+PandaFloor.MaximumCapacity,32,Ink);
                Label("Wallet",card,.1f,.46f,.90f,.59f,Translate("Cash")+"   "+floor.SupplyBalance("Cash"),24,Ink);
                string[] kinds={"Search","Magnet","Slot"};
                for(int i=0;i<kinds.Length;i++)
                {
                    string kind=kinds[i];int qty=floor.BundleAmount(kind),price=floor.BundleCost(kind);float left=.07f+i*.295f;
                    string title=Translate(kind)+" +"+qty+"\n"+Translate("Cash")+" "+price;
                    ButtonAt("Bundle "+kind,left,.17f,left+.275f,.38f,title,()=>{
                        if(floor.BuyBundle(kind)){Track("supply_cash_purchase",kind,qty);ShowPage(target);}
                    },qty>0&&floor.SupplyBalance("Cash")>=price);
                }
                return;
            }
            if(target==Page.Help)
            {
                Label("Step",card,.20f,.65f,.80f,.77f,(helpPage+1)+" / "+instructions.Length,24,Ink);
                Label("Instruction",card,.11f,.45f,.89f,.65f,Translate(instructions[helpPage]),32,Ink);
                ButtonAt("Replay tutorial",.25f,.29f,.75f,.44f,Translate("REPLAY TUTORIAL"),()=>{
                    ClosePanel();BeginTutorial(true);
                });
                ButtonAt("Previous",.12f,.12f,.43f,.28f,Translate("PREVIOUS"),()=>{helpPage--;ShowPage(target);},helpPage>0);
                ButtonAt("Next",.57f,.12f,.88f,.28f,Translate(helpPage+1<instructions.Length?"NEXT":"Close"),()=>{
                    if(++helpPage<instructions.Length)ShowPage(target);
                    else ClosePanel();
                });
                return;
            }
            Label("All toys sorted",card,.15f,.42f,.85f,.72f,Translate("ITEMS SORTED")+"\n"+floor.PlacedCount.ToString("N0")+" / "+floor.ToyCount.ToString("N0"),34,Ink);
            ButtonAt("Catalogue",.30f,.15f,.70f,.32f,Translate("ALL ITEMS"),()=>OpenExtraPage(Page.Catalogue));
        }
    }
}

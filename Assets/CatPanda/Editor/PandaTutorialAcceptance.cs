using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Object=UnityEngine.Object;

namespace CatPanda.Editor
{
    public static partial class PandaPlayAcceptance
    {
        static PointerEventData lessonPointer;
        static GameObject lessonPad;
        static int lessonDestination,lessonCash;
        static Vector3 afterWalk;
        static readonly int[] sampleToys=new int[25];
        static readonly Matrix4x4[] samplePose=new Matrix4x4[25];
        static void CheckEastAisle(PandaFloorEntry entry)
        {
            var cc=entry.Player.GetComponent<CharacterController>();
            var spawn=cc.transform.position;
            var start=new Vector3(11.4975f,.00345f,29.28386f);
            var direction=Quaternion.Euler(0,188.3262f,0)*Vector3.forward;
            try
            {
                cc.enabled=false;cc.transform.position=start;cc.enabled=true;Physics.SyncTransforms();
                for(int i=0;i<120;i++)cc.Move(direction*.05f-Vector3.up*.025f);
                float distance=Vector3.Dot(cc.transform.position-start,direction);
                Require(distance>5.9f,"Blocked in the east aisle after "+distance+" m.");
                var post=GameObject.Find("Pillar.004").GetComponent<BoxCollider>();
                Require(post.enabled && post.bounds.Contains(new Vector3(5.53f,.65f,28.39f)) &&
                    post.bounds.size.x<1.3f,"Rear pillar is no longer solid or extends beyond the mesh.");
                Debug.Log("PANDA_EAST_AISLE_PASS | travelled "+distance+" m, pillar "+post.bounds);
            }
            finally{cc.enabled=false;cc.transform.position=spawn;cc.enabled=true;Physics.SyncTransforms();}
        }
        static void TapToolPage(string name,int expected,bool onButton)
        {
            var floor=Object.FindFirstObjectByType<PandaFloorEntry>().Floor;
            int search=floor.SupplyBalance("Search"),magnet=floor.SupplyBalance("Magnet");
            Require(PlayerPrefs.GetInt("CatPanda.TutorialStep",-1)==expected,"Missing "+name+" guide.");
            Require(GameObject.Find("Next") && GameObject.Find("Tutorial hand"),"Missing Next prompt for "+name);
            var control=ButtonIn("Sorting HUD",name).GetComponent<RectTransform>();
            var point=onButton?ScreenAt(control,new Vector2(.5f,.5f)):new Vector2(Screen.width*.2f,Screen.height*.35f);
            if(name=="Magnet")point=ScreenAt(ButtonIn("Cat Panda services UI","Next").GetComponent<RectTransform>(),new Vector2(.5f,.5f));
            var down=TouchDown(name=="Magnet"?"Next":"Tutorial action",point,42,out var tap);
            ExecuteEvents.Execute(down,tap,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(down,tap,ExecuteEvents.pointerClickHandler);
            Require(!GameObject.Find("Modal backdrop") && floor.SupplyBalance("Search")==search &&
                floor.SupplyBalance("Magnet")==magnet,"Guide activated "+name);
        }
        static void CheckReadingDelay(string name)
        {
            Require(!GameObject.Find("Tutorial hand") && !GameObject.Find("Next"),"Early Next prompt for "+name);
            int saved=PlayerPrefs.GetInt("CatPanda.TutorialStep",-1);
            VerifyTouchBlocked(ButtonIn("Sorting HUD",name).GetComponent<RectTransform>());
            Require(PlayerPrefs.GetInt("CatPanda.TutorialStep",-1)==saved,"Early tap advanced "+name);
        }
        static void CheckVariantMotion(PandaFloorEntry entry,bool first)
        {
            if(first)
            {
                System.Array.Fill(sampleToys,-1);
                for(int id=0;id<entry.Floor.ToyCount;id++)
                {
                    int type=entry.Floor.ToyType(id);
                    if(sampleToys[type]<0 && (entry.Floor.DisplayCenter(id)-entry.Player.transform.position).sqrMagnitude>49 && entry.Floor.ToyState(id)==PandaDisplayState.Loose && entry.World.TryEditorDisplayMatrix(id,out samplePose[type]))
                        sampleToys[type]=id;
                }
                return;
            }
            for(int type=0;type<sampleToys.Length;type++)
                Require(sampleToys[type]>=0 && entry.World.TryEditorDisplayMatrix(sampleToys[type],out var moved) &&
                    moved==samplePose[type],"Distant resting toy moved for variant "+type);
            Debug.Log("PANDA_TOY_MOTION_PASS | all 25 distant variants stationary");
        }
        static void VerifyTouchBlocked(RectTransform control)
        {
            Canvas.ForceUpdateCanvases();
            var data=new PointerEventData(EventSystem.current){position=ScreenAt(control,new Vector2(.5f,.5f))};
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(data,hits);
            Require(hits.Count>0 && hits[0].gameObject.name=="Blocked touches","AwesomeMask did not intercept "+control.name);
            var hit=hits[0].gameObject;
            ExecuteEvents.ExecuteHierarchy(hit,data,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hit,data,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hit,data,ExecuteEvents.pointerClickHandler);
        }
        static void SwipeLesson(float degrees)
        {
            var swipe=GameObject.Find("Look touchpad").GetComponent<RectTransform>();
            var start=degrees<0?new Vector2(.70f,.48f):new Vector2(.50f,.36f);
            var surface=TouchDown("Look touchpad",ScreenAt(swipe,start),32,out var pointer);
            Drag(surface,pointer,Vector2.right*(degrees*.01f*Mathf.Max(240,Screen.height)/PlayerPrefs.GetFloat("CatPanda.LookSpeed",1)));
            ExecuteEvents.Execute(surface,pointer,ExecuteEvents.pointerUpHandler);
        }
        static void CheckTutorialControls()
        {
            var entry=Object.FindFirstObjectByType<PandaFloorEntry>();
            switch(step)
            {
                case 52:
                    if(GameObject.Find("Modal backdrop"))return;
                    PressHud("Pause");PressPage("Settings");PressPage("Help");PressPage("Replay tutorial");
                    NextPanelStep(53,.5f);break;
                case 53:
                    if(GameObject.Find("Modal backdrop"))return;
                    CheckVariantMotion(entry,true);
                    var stick=GameObject.Find("Move pad").GetComponent<RectTransform>();
                    Require(stick.rect.width>145 && GameObject.Find("Tutorial hand").GetComponent<UnityEngine.UI.Image>().sprite.name=="TutorialHand",
                        "Missing enlarged joystick or pointing glove.");
                    Capture("tutorial-move");
                    NextPanelStep(136,.08f);break;
                case 136:
                    stick=GameObject.Find("Move pad").GetComponent<RectTransform>();
                    lessonPad=TouchDown("Movement zone",ScreenAt(stick,new Vector2(.5f,.5f)),31,out lessonPointer);
                    Drag(lessonPad,lessonPointer,Vector2.up*60);
                    NextPanelStep(54,0);break;
                case 54:
                    if(PlayerPrefs.GetInt("CatPanda.TutorialStep")!=1)return;
                    ExecuteEvents.Execute(lessonPad,lessonPointer,ExecuteEvents.pointerUpHandler);
                    VerifyTouchBlocked(GameObject.Find("Move pad").GetComponent<RectTransform>());
                    VerifyTouchBlocked(ButtonIn("Sorting HUD","Interact").GetComponent<RectTransform>());
                    VerifyTouchBlocked(ButtonIn("Sorting HUD","Search").GetComponent<RectTransform>());
                    var swipe=GameObject.Find("Tutorial swipe area").GetComponent<RectTransform>();
                    Require(swipe.anchorMax.x-swipe.anchorMin.x>.45f && swipe.anchorMax.y-swipe.anchorMin.y>.55f,
                        "Touchpad tutorial opening is too small.");
                    Capture("tutorial-look");
                    afterWalk=entry.Player.transform.position;
                    Require(afterWalk.z-PandaFloor.Spawn.z>=1.49f &&
                        Mathf.Abs(afterWalk.x-PandaFloor.Spawn.x)<.12f,"Tutorial did not walk straight from spawn.");
                    NextPanelStep(55,.12f);break;
                case 55:
                    SwipeLesson(-25);
                    NextPanelStep(56,.12f);break;
                case 56:
                    SwipeLesson(25);
                    NextPanelStep(57,.18f);break;
                case 57:
                    Require(PlayerPrefs.GetInt("CatPanda.TutorialStep")==2,"Allowed swipe did not enter pickup.");
                    if(!GameObject.Find("Tutorial hand"))return;
                    VerifyTouchBlocked(ButtonIn("Sorting HUD","Store").GetComponent<RectTransform>());
                    CheckVariantMotion(entry,false);
                    Capture("tutorial-pick");
                    NextPanelStep(110,.06f);break;
                case 110:
                    var action=ButtonIn("Sorting HUD","Interact").GetComponent<RectTransform>();
                    Require(GameObject.Find("Tutorial hand"),"Missing guided hand.");
                    var down=TouchDown("Interact",ScreenAt(action,new Vector2(.5f,.5f)),33,out var tap);
                    ExecuteEvents.Execute(down,tap,ExecuteEvents.pointerUpHandler);
                    ExecuteEvents.Execute(down,tap,ExecuteEvents.pointerClickHandler);
                    Require(entry.Floor.InventoryCount==1 && PlayerPrefs.GetInt("CatPanda.TutorialStep")==3,"Pickup must lead straight to Place.");
                    Require(entry.Floor.SelectedId==0,"First guided pickup missed the starter panda.");
                    lessonDestination=entry.Floor.ChooseRack(entry.Floor.SelectedId,entry.Player.transform.position);
                    lessonCash=entry.Floor.SupplyBalance("Cash");
                    NextPanelStep(127,.12f);break;
                case 127:
                    if(!GameObject.Find("Tutorial hand"))return;
                    int hit=entry.World.AimRack(entry.View.ViewportPointToRay(new Vector3(.5f,.5f)),3.5f);
                    Require(hit==lessonDestination && entry.Floor.SupplyBalance("Cash")==lessonCash,
                        "Tutorial must face the nearest valid rack for free. Expected "+lessonDestination+", hit "+hit+
                        " at "+entry.Player.transform.position+" with "+entry.Floor.SupplyBalance("Cash")+" cash.");
                    CheckPrimaryButton(true);
                    Require(Vector3.Distance(afterWalk,entry.Player.transform.position)<.1f,
                        "Tutorial needed an extra ride after walking straight to the first shelf.");
                    Debug.Log("PANDA_FIRST_WALK_PASS | panda pickup and direct placement aim at rack "+(hit+1)+" from "+afterWalk);
                    Capture("tutorial-place");
                    Debug.Log("PANDA_TUTORIAL_MASK_PASS | outside Pick/Store/stick taps blocked, movement and swipe passed, selected pickup reachable.");
                    NextPanelStep(17,.15f);break;
            }
        }
    }
}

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
        static readonly int[] sampleToys=new int[25];
        static readonly Matrix4x4[] samplePose=new Matrix4x4[25];
        static void CheckVariantMotion(PandaFloorEntry entry,bool first)
        {
            if(first)
            {
                System.Array.Fill(sampleToys,-1);
                for(int id=0;id<entry.Floor.ToyCount;id++)
                {
                    int type=entry.Floor.ToyType(id);
                    if(sampleToys[type]<0 && entry.Floor.ToyState(id)==PandaDisplayState.Loose && entry.World.TryEditorDisplayMatrix(id,out samplePose[type]))
                        sampleToys[type]=id;
                }
                return;
            }
            for(int type=0;type<sampleToys.Length;type++)
                Require(sampleToys[type]>=0 && entry.World.TryEditorDisplayMatrix(sampleToys[type],out var moved) &&
                    moved!=samplePose[type],"No animated display pose for variant "+type);
            Debug.Log("PANDA_TOY_MOTION_PASS | all 25 variant display matrices animated in Play Mode");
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
                    lessonPad=TouchDown("Movement zone",ScreenAt(stick,new Vector2(.5f,.5f)),31,out lessonPointer);
                    Drag(lessonPad,lessonPointer,Vector2.up*60);
                    NextPanelStep(54,0);break;
                case 54:
                    if(PlayerPrefs.GetInt("CatPanda.TutorialStep")!=1)return;
                    ExecuteEvents.Execute(lessonPad,lessonPointer,ExecuteEvents.pointerUpHandler);
                    VerifyTouchBlocked(GameObject.Find("Move pad").GetComponent<RectTransform>());
                    var feet=PandaFloor.Spawn;feet.y=entry.Player.transform.position.y;
                    var eye=feet+Vector3.up*PandaPlayer.EyeHeight;
                    entry.Player.SetEditorView(feet,eye+Quaternion.Euler(25,3.7f,0)*Vector3.forward);
                    NextPanelStep(55,.12f);break;
                case 55:
                    SwipeLesson(-25);
                    NextPanelStep(56,.12f);break;
                case 56:
                    SwipeLesson(25);
                    NextPanelStep(57,.18f);break;
                case 57:
                    Require(PlayerPrefs.GetInt("CatPanda.TutorialStep")==2,"Allowed swipe did not enter pickup.");
                    VerifyTouchBlocked(ButtonIn("Sorting HUD","Store").GetComponent<RectTransform>());
                    CheckVariantMotion(entry,false);
                    var action=ButtonIn("Sorting HUD","Interact").GetComponent<RectTransform>();
                    var down=TouchDown("Interact",ScreenAt(action,new Vector2(.5f,.5f)),33,out var tap);
                    ExecuteEvents.Execute(down,tap,ExecuteEvents.pointerUpHandler);
                    Debug.Log("PANDA_TUTORIAL_MASK_PASS | outside Pick/Store/stick taps blocked, movement and swipe passed, selected pickup reachable.");
                    NextPanelStep(17,.15f);break;
            }
        }
    }
}

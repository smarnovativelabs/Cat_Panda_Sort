using System.Collections.Generic;
using Crazyminds.AwesomeMask;
using UnityEngine;
using UnityEngine.UI;

namespace CatPanda
{
    internal enum Lesson { None=-1, Move, Look, Pick, Place, Search, Magnet, Capacity }

    public sealed partial class PandaPlayer
    {
        Lesson training=Lesson.None;
        int lessonToy=-1,lessonRack=-1;
        internal bool AllowsLesson(Lesson step)=>training==Lesson.None || training==step;
        bool CanSeek=>training==Lesson.Pick || training==Lesson.Place;
        bool LessonWalk=>AllowsLesson(Lesson.Move)||CanSeek;
        bool LessonLook=>AllowsLesson(Lesson.Look)||CanSeek;
        readonly List<Button> disabledLessonButtons=new List<Button>();
        internal bool LessonReady=>training==Lesson.Pick?lessonToy>=0 && aimingToy==lessonToy:
            training==Lesson.Place && lessonRack>=0 && aimingRack==lessonRack && aimingToy<0;
        internal RectTransform LessonStick=>hud.Stick;
        internal RectTransform LessonDrop=>hud.DropControl;
        internal RectTransform LessonSwipe=>hud.TutorialSwipeArea;
        internal RectTransform LessonButton(Lesson step)
        {
            var label=step==Lesson.Search?hud.Search:step==Lesson.Magnet?hud.Magnet:
                step==Lesson.Capacity?hud.Capacity:hud.Primary;
            return PandaPlayerHud.ControlRoot(label);
        }
        internal void Train(Lesson step)
        {
            nextGuide=0;
            foreach(var b in disabledLessonButtons)if(b)b.interactable=true;
            disabledLessonButtons.Clear();
            training=step;lessonToy=lessonRack=-1;
            if(hud==null || !hud.Root)return;
            hud.WalkPad.ResetGesture();hud.LookPad.ResetGesture();
            hud.RideControl.gameObject.SetActive(step==Lesson.None && ActiveItem()>=0 && rideRack<0);
            if(step==Lesson.None)return;
            hud.HideInventory();
            RectTransform allowed=(step==Lesson.Move||step==Lesson.Look)?null:LessonButton(step);
            foreach(var button in hud.Safe.GetComponentsInChildren<Button>(true))
                if(button.interactable && button.transform!=allowed && !(step==Lesson.Place && button.transform==LessonDrop)){button.interactable=false;disabledLessonButtons.Add(button);}
            if(step==Lesson.Pick)lessonToy=aimingToy;
            if(step!=Lesson.Place || ActiveItem()<0)return;
            UpdateGuide();
            lessonRack=guideRack>=0?guideRack:floor.ChooseRack(ActiveItem(),transform.position);
            nextGuide=0;
        }
        internal bool LessonTargetScreen(out Vector2 screen)
        {
            screen=default;
            Vector3 target;
            if(training==Lesson.Pick && lessonToy>=0)target=world.ToyCenter(lessonToy);
            else if(training==Lesson.Place && lessonRack>=0)target=world.RackPosition(lessonRack);
            else return false;
            var p=view.WorldToScreenPoint(target);screen=p;
            return p.z>view.nearClipPlane && Screen.safeArea.Contains(screen);
        }
    }

    public sealed partial class PandaServices
    {
        RectTransform spotlight;
        AwesomeMaskHollow[] apertures;
        readonly Vector3[] controlCorners=new Vector3[4];

        void CreateSpotlight()
        {
            if(spotlight)return;
            spotlight=Rect("Tutorial spotlight",overlay.transform,0,0,1,1);
            spotlight.SetAsFirstSibling();
            var foreground=Box("Blocked touches",spotlight,0,0,1,1,new Color32(19,29,35,146));
            foreground.material=Resources.Load<Material>("CatPanda/TutorialMask/AwesomeMaskForeground");
            var mask=foreground.gameObject.AddComponent<AwesomeMask>();
            var material=Resources.Load<Material>("CatPanda/TutorialMask/AwesomeMaskHollow");
            apertures=new AwesomeMaskHollow[4];
            for(int i=0;i<apertures.Length;i++)
            {
                var rect=Rect("Tutorial opening",spotlight,0,0,0,0);
                var hole=rect.gameObject.AddComponent<AwesomeMaskHollow>();hole.material=material;hole.raycastTarget=false;
                apertures[i]=hole;mask.Add(hole);
            }
            foreground.transform.SetAsLastSibling();
            Canvas.willRenderCanvases+=AlignSpotlight;
        }
        void AlignSpotlight()
        {
            if(spotlight && spotlight.gameObject.activeInHierarchy)RefreshSpotlight(true);
        }
        void CloseSpotlight()
        {
            Canvas.willRenderCanvases-=AlignSpotlight;
            RemoveWidget(ref spotlight);
        }
        static Camera CanvasCamera(RectTransform control)
        {
            var canvas=control.GetComponentInParent<Canvas>().rootCanvas;
            return canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
        }
        void FitOpening(int i,Vector2 min,Vector2 max)
        {
            var rect=apertures[i].rectTransform;
            var bounds=spotlight.rect;
            rect.anchorMin=rect.anchorMax=Vector2.zero;rect.pivot=Vector2.zero;
            Vector2 pos=min-bounds.min,size=max-min;
            if(rect.anchoredPosition!=pos)rect.anchoredPosition=pos;
            if(rect.sizeDelta!=size)rect.sizeDelta=size;
            if(!rect.gameObject.activeSelf)rect.gameObject.SetActive(true);
        }
        void FollowControl(int index,RectTransform target)
        {
            target.GetWorldCorners(controlCorners);
            var source=CanvasCamera(target);var destination=CanvasCamera(spotlight);
            var lower=RectTransformUtility.WorldToScreenPoint(source,controlCorners[0]);
            var upper=RectTransformUtility.WorldToScreenPoint(source,controlCorners[2]);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(spotlight,lower,destination,out var min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(spotlight,upper,destination,out var max);
            FitOpening(index,min-Vector2.one*4,max+Vector2.one*4);
        }
        void RefreshSpotlight(bool visible)
        {
            if(!spotlight)return;
            if(spotlight.gameObject.activeSelf!=visible)spotlight.gameObject.SetActive(visible);
            if(!visible)return;
            int used=0;
            bool navigate=(lesson==Lesson.Pick||lesson==Lesson.Place) && !Player.LessonReady;
            if(lesson==Lesson.Move||navigate)FollowControl(used++,Player.LessonStick);
            if(lesson==Lesson.Look||navigate)FollowControl(used++,Player.LessonSwipe);
            if(lesson>=Lesson.Pick && !navigate)FollowControl(used++,Player.LessonButton(lesson));
            if(lesson==Lesson.Place)FollowControl(used++,Player.LessonDrop);
            if(Player.LessonTargetScreen(out var point) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(spotlight,point,CanvasCamera(spotlight),out var local))
            {
                var extent=lesson==Lesson.Pick?new Vector2(43,43):new Vector2(64,39);
                FitOpening(used++,local-extent,local+extent);
            }
            for(;used<apertures.Length;used++)if(apertures[used].gameObject.activeSelf)apertures[used].gameObject.SetActive(false);
        }
    }
}

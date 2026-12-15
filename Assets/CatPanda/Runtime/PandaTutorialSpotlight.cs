using System.Collections.Generic;
using Crazyminds.AwesomeMask;
using UnityEngine;
using UnityEngine.UI;

namespace CatPanda
{
    internal enum Lesson { None=-1, Move, Look, Pick, Place, Search, Magnet, Capacity, Ride }

    public sealed partial class PandaPlayer
    {
        Lesson training=Lesson.None;
        int lessonToy=-1,lessonRack=-1;
        internal bool AllowsLesson(Lesson step)=>training==Lesson.None || training==step;
        float nextLessonScan;
        bool centered,approachTried,manualApproach;
        internal bool CanSeek=>training==Lesson.Pick?lessonToy<0:
            training==Lesson.Place && rideRack<0 && (lessonRack<0 || manualApproach);
        internal bool FinishingLessonPlacement=>training==Lesson.Search &&
            (placementFlight!=null || (lastLandedRack>=0 && Time.unscaledTime-lastShelfContact<.5f));
        bool LessonWalk=>AllowsLesson(Lesson.Move)||CanSeek;
        bool LessonLook=>AllowsLesson(Lesson.Look)||CanSeek;
        readonly List<Button> disabledLessonButtons=new List<Button>();
        internal bool LessonReady=>centered && rideRack<0 && (training==Lesson.Pick?lessonToy>=0 && aimingToy==lessonToy:
            training==Lesson.Place && lessonRack>=0 && aimingRack==lessonRack && aimingToy<0);
        internal RectTransform LessonStick=>hud.Stick;
        internal RectTransform LessonDrop=>hud.DropControl;
        internal RectTransform LessonGuide=>hud.GuideControl;
        internal RectTransform LessonSwipe=>hud.TutorialSwipeArea;
        internal RectTransform LessonButton(Lesson step)
        {
            if(step==Lesson.Ride)return hud.RideControl;
            var label=step==Lesson.Search?hud.Search:step==Lesson.Magnet?hud.Magnet:
                step==Lesson.Capacity?hud.Capacity:hud.Primary;
            return PandaPlayerHud.ControlRoot(label);
        }
        internal void Train(Lesson step)
        {
            if(training==Lesson.Place && rideRack>=0)EndRackRide();
            nextGuide=0;
            foreach(var b in disabledLessonButtons)if(b)b.interactable=true;
            disabledLessonButtons.Clear();
            bool resize=training==Lesson.Move || step==Lesson.Move;
            training=step;lessonToy=lessonRack=-1;centered=approachTried=manualApproach=false;
            if(hud==null || !hud.Root)return;
            if(resize)ReadControls();
            hud.WalkPad.ResetGesture();hud.LookPad.ResetGesture();
            hud.RideControl.gameObject.SetActive(ShowRideButton);
            if(step==Lesson.Ride && ActiveItem()<0)
            {
                // The demonstration follows placement, so the real hand is usually empty.
                int type=lastLandedRack>=0?floor.RackType(lastLandedRack):-1;
                hud.RidePortrait.sprite=type>=0?world.Portrait(type):PandaSkin.Get("Mascot");
                hud.RidePortrait.enabled=true;
            }
            if(step==Lesson.None)return;
            hud.HideInventory();
            RectTransform allowed=(step==Lesson.Move||step==Lesson.Look)?null:LessonButton(step);
            foreach(var button in hud.Safe.GetComponentsInChildren<Button>(true))
                if(button.interactable && button.transform!=allowed && !(step==Lesson.Place && button.transform==LessonDrop)){button.interactable=false;disabledLessonButtons.Add(button);}
            if(step==Lesson.Pick)
            {
                // The movement lesson takes us past the original crosshair. Keep the
                // starter panda if reachable, otherwise use the normal nearby search.
                lessonToy=floor.PlacedCount==0 && floor.InventoryCount==0 && VisibleLessonToy(0)?0:aimingToy;
                nextLessonScan=0;
            }
            if(step!=Lesson.Place || ActiveItem()<0)return;
            lessonRack=floor.ChooseRack(ActiveItem(),transform.position);
            UpdateGuide();
            nextGuide=0;
        }
        void GuideTutorialPick()
        {
            // A freshly thrown tutorial toy owns its landing spot while its proxy is still in flight.
            foreach(var f in flights)
                if(f.id==lessonToy && f.kind==FlightKind.Drop)return;
            if(lessonToy<0 && aimingToy>=0)nextLessonScan=0;
            if(Time.unscaledTime>=nextLessonScan)
            {
                nextLessonScan=Time.unscaledTime+.2f;
                if(!VisibleLessonToy(lessonToy))
                {
                    lessonToy=VisibleLessonToy(aimingToy)?aimingToy:-1;
                    if(lessonToy<0)
                    {
                        world.NearbyFloorToys(view.transform.position,3.5f,nearbyLoose);
                        float best=float.PositiveInfinity;
                        foreach(int id in nearbyLoose)
                        {
                            float distance=(world.ToyCenter(id)-view.transform.position).sqrMagnitude;
                            if(distance>=best || !VisibleLessonToy(id))continue;
                            lessonToy=id;best=distance;
                        }
                    }
                }
            }
            if(LessonReady)return;
            if(!IsLoose(lessonToy)){centered=false;return;}
            centered=TurnToLessonTarget(world.ToyCenter(lessonToy)) && aimingToy==lessonToy;
        }
        void GuideTutorialPlacement()
        {
            if(lessonRack<0 || rideRack>=0 || LessonReady)return;
            // Only offer manual controls when the route failed or was interrupted.
            manualApproach=approachTried && (!FacingLessonShelf || !RackInReach(lessonRack));
            if(manualApproach){centered=false;return;}
            if(!TurnToLessonTarget(LessonRackTarget)){centered=false;return;}
            centered=FacingLessonShelf && aimingRack==lessonRack && aimingToy<0;
            if(centered){nextGuide=0;return;}
            // Rotation alone cannot make a distant shelf reachable. Use the existing
            // collision-aware route once, without opening the paid ride or spending cash.
            if(approachTried){manualApproach=true;return;}
            approachTried=true;
            BeginRackRide(ActiveItem(),lessonRack,true);
        }
        bool FacingLessonShelf
        {
            get
            {
                // A ray can hit the thin end of a shelf even though its slots are hidden.
                var offset=transform.position-floor.RackBase(lessonRack);
                offset.y=0;
                float facing=Vector3.Dot(offset.normalized,floor.RackRotation(lessonRack)*Vector3.forward);
                return floor.IsIslandBin(lessonRack)?Mathf.Abs(facing)>.45f:facing>.45f;
            }
        }
        Vector3 LessonRackTarget
        {
            get
            {
                // Frame the top shelf and its pin together. Very close to the rack,
                // use the board itself as the interaction surface.
                var bounds=world.GetRackBounds(lessonRack);
                if((transform.position-floor.RackBase(lessonRack)).sqrMagnitude<1.9f*1.9f)
                    return world.RackPosition(lessonRack)-Vector3.up*.12f;
                return new Vector3(bounds.center.x,bounds.max.y-.15f,bounds.center.z);
            }
        }
        bool TurnToLessonTarget(Vector3 target)
        {
            var direction=target-view.transform.position;
            if(direction.sqrMagnitude<.0001f)return false;
            var angles=Quaternion.LookRotation(direction).eulerAngles;
            float turn=PandaSkin.ReducedMotion?360f:155f*Time.unscaledDeltaTime;
            float tilt=Mathf.DeltaAngle(0,angles.x);
            yaw=Mathf.MoveTowardsAngle(yaw,angles.y,turn);
            pitch=Mathf.MoveTowards(pitch,tilt,turn);
            transform.rotation=Quaternion.Euler(0,yaw,0);
            view.transform.localRotation=Quaternion.Euler(pitch,0,0);
            ReadAim(view.ViewportPointToRay(new Vector3(.5f,.5f)),out aimingRack,out aimingToy,out aimingStock);
            return Mathf.Abs(Mathf.DeltaAngle(yaw,angles.y))<.1f && Mathf.Abs(pitch-tilt)<.1f;
        }
        bool VisibleLessonToy(int id)
        {
            if(!IsLoose(id))return false;
            var delta=world.ToyCenter(id)-view.transform.position;
            if(delta.sqrMagnitude>3.5f*3.5f || delta.sqrMagnitude<.001f || Mathf.Abs(delta.normalized.y)>.963f)return false;
            ReadAim(new Ray(view.transform.position,delta.normalized),out _,out int first);
            return first==id;
        }
        internal bool LessonTargetScreen(out Vector2 screen)
        {
            screen=default;
            Vector3 target;
            if(training==Lesson.Pick && lessonToy>=0)target=world.ToyCenter(lessonToy);
            else if(training==Lesson.Place && lessonRack>=0)target=LessonRackTarget;
            else return false;
            var p=view.WorldToScreenPoint(target);screen=p;
            return p.z>view.nearClipPlane && Screen.safeArea.Contains(screen);
        }
    }

    public sealed partial class PandaServices
    {
        RectTransform spotlight,lessonHand;
        Image dimmer;
        Button toolTap;
        AwesomeMask inputMask;
        bool[] interactiveHoles;
        AwesomeMaskHollow[] apertures;
        readonly Vector3[] controlCorners=new Vector3[4];

        void CreateSpotlight()
        {
            if(spotlight)return;
            spotlight=Rect("Tutorial spotlight",overlay.transform,0,0,1,1);
            spotlight.SetAsFirstSibling();
            var foreground=Box("Blocked touches",spotlight,0,0,1,1,new Color32(19,29,35,146));
            dimmer=foreground;
            foreground.material=Resources.Load<Material>("CatPanda/TutorialMask/AwesomeMaskForeground");
            inputMask=foreground.gameObject.AddComponent<AwesomeMask>();
            var material=Resources.Load<Material>("CatPanda/TutorialMask/AwesomeMaskHollow");
            apertures=new AwesomeMaskHollow[5];
            interactiveHoles=new bool[apertures.Length];
            for(int i=0;i<apertures.Length;i++)
            {
                var rect=Rect("Tutorial opening",spotlight,0,0,0,0);
                var hole=rect.gameObject.AddComponent<AwesomeMaskHollow>();hole.material=material;hole.raycastTarget=false;
                apertures[i]=hole;
            }
            foreground.transform.SetAsLastSibling();
            var hand=Box("Tutorial hand",spotlight,0,0,0,0,Color.white);
            hand.sprite=Resources.Load<Sprite>("CatPanda/TutorialHand");
            hand.preserveAspect=true;hand.raycastTarget=false;
            lessonHand=hand.rectTransform;
            lessonHand.anchorMin=lessonHand.anchorMax=new Vector2(.5f,.5f);
            // Align gestures to the illustrated fingertip, independent of the wrist.
            lessonHand.pivot=new Vector2(.14f,.95f);
            lessonHand.sizeDelta=new Vector2(74,85);
            // Holes reveal the real HUD. The last sibling eats taps even inside those holes.
            var tap=Box("Tutorial action",spotlight,0,0,1,1,Color.clear);
            toolTap=tap.gameObject.AddComponent<Button>();
            toolTap.transition=Selectable.Transition.None;
            toolTap.navigation=new Navigation{mode=Navigation.Mode.None};
            toolTap.onClick.AddListener(()=>{Player.UiTap();AdvanceTools();});
            tap.gameObject.SetActive(false);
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
        void FitOpening(int i,Vector2 min,Vector2 max,bool interactive=false)
        {
            // A visible toy, guide or booster is not an input hole.
            if(interactiveHoles[i]!=interactive)
            {
                if(interactive)inputMask.Add(apertures[i]);else inputMask.Remove(apertures[i]);
                interactiveHoles[i]=interactive;
            }
            var rect=apertures[i].rectTransform;
            var bounds=spotlight.rect;
            rect.anchorMin=rect.anchorMax=Vector2.zero;rect.pivot=Vector2.zero;
            Vector2 pos=min-bounds.min,size=max-min;
            if(rect.anchoredPosition!=pos)rect.anchoredPosition=pos;
            if(rect.sizeDelta!=size)rect.sizeDelta=size;
            if(!rect.gameObject.activeSelf)rect.gameObject.SetActive(true);
        }
        Rect ControlBounds(RectTransform target)
        {
            target.GetWorldCorners(controlCorners);
            var source=CanvasCamera(target);var destination=CanvasCamera(spotlight);
            var lower=RectTransformUtility.WorldToScreenPoint(source,controlCorners[0]);
            var upper=RectTransformUtility.WorldToScreenPoint(source,controlCorners[2]);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(spotlight,lower,destination,out var min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(spotlight,upper,destination,out var max);
            return new Rect(min,max-min);
        }
        void FollowControl(int index,RectTransform target,bool interactive=true)
        {
            var bounds=ControlBounds(target);
            var padding=Vector2.one*(target==Player.LessonStick?25:4);
            FitOpening(index,bounds.min-padding,bounds.max+padding,interactive);
        }
        void ShowTool(RectTransform control)
        {
            var bounds=ControlBounds(control);
            var min=bounds.min;var max=bounds.max;
            if(lesson==Lesson.Ride){min-=new Vector2(5,26);max+=Vector2.one*5;}
            else
            {
                min-=new Vector2(lesson==Lesson.Capacity?0:17,2);
                max+=new Vector2(20,15);
            }
            FitOpening(0,min,max);

            // Keep the card beside its button, with room below Next for the pointing hand.
            var area=ControlBounds(safe);
            var half=lessonPanel.sizeDelta*.5f;
            float x=lesson==Lesson.Capacity?max.x+24+half.x:min.x-24-half.x;
            float y=Mathf.Clamp(bounds.center.y,area.yMin+half.y+104,area.yMax-half.y-38);
            var position=new Vector2(Mathf.Clamp(x,area.xMin+half.x+12,area.xMax-half.x-12),y)-area.center;
            if(lessonPanel.anchoredPosition!=position)lessonPanel.anchoredPosition=position;
        }
        void AnimateLessonHand(RectTransform target,bool tools)
        {
            var bounds=ControlBounds(target);
            bool still=PandaSkin.ReducedMotion;
            float t=still?.5f:Mathf.Repeat(Time.unscaledTime,1f);
            Vector2 tip=bounds.center;
            float rotation=0,scale=1;
            bool mirror=false;
            if(tools)
            {
                float gap=still?10:14+7*Mathf.Cos(t*Mathf.PI*2);
                tip.y=bounds.yMin-gap;
                rotation=-32;
            }
            else if(target==Player.LessonStick || target==Player.LessonSwipe)
            {
                float drag=still?.5f:.5f-.5f*Mathf.Cos(Time.unscaledTime*Mathf.PI*2/1.6f);
                if(target==Player.LessonStick)tip.y+=Mathf.Lerp(-.12f,.43f,drag)*bounds.height;
                else tip.x+=Mathf.Lerp(-.26f,.26f,drag)*bounds.width;
                scale=.92f;
            }
            else
            {
                // Approach the near edge, compress for the press, then release.
                float away=t<.4f?Mathf.SmoothStep(30,0,t/.4f):Mathf.SmoothStep(0,30,(t-.65f)/.35f);
                tip.x=bounds.xMin+bounds.width*.15f-away;
                tip.y+=10;
                mirror=true;rotation=-55;
                if(!still && t>=.4f && t<.65f)scale=.9f;
            }
            lessonHand.anchoredPosition=tip;
            lessonHand.localRotation=Quaternion.Euler(0,0,rotation);
            lessonHand.localScale=new Vector3(mirror?-scale:scale,scale,1);
        }
        void RefreshSpotlight(bool visible)
        {
            if(!spotlight)return;
            if(spotlight.gameObject.activeSelf!=visible)spotlight.gameObject.SetActive(visible);
            if(!visible)return;
            bool tools=lesson>=Lesson.Search;
            bool landing=Player.FinishingLessonPlacement;
            bool canAdvance=tools && !landing && readingTime>=ToolReadingTime;
            if(toolTap.gameObject.activeSelf!=canAdvance)toolTap.gameObject.SetActive(canAdvance);
            bool aiming=(lesson==Lesson.Pick||lesson==Lesson.Place) && !Player.LessonReady;
            dimmer.color=landing?Color.clear:new Color32(19,20,28,(byte)(tools?205:aiming?65:146));
            int used=0;
            RectTransform handTarget=null;
            if(tools)
            {
                ShowTool(Player.LessonButton(lesson));used++;
                if(canAdvance)handTarget=lessonNext;
            }
            else
            {
                if(lesson==Lesson.Move || Player.CanSeek)FollowControl(used++,Player.LessonStick);
                if(lesson==Lesson.Look || Player.CanSeek)FollowControl(used++,Player.LessonSwipe);
                if(lesson==Lesson.Move || Player.CanSeek)handTarget=Player.LessonStick;
                else if(lesson==Lesson.Look)handTarget=Player.LessonSwipe;
                else if(!aiming)
                {
                    handTarget=Player.LessonButton(lesson);
                    FollowControl(used++,handTarget);
                }
                if(lesson==Lesson.Place)
                {
                    if(!aiming || Player.CanSeek)FollowControl(used++,Player.LessonDrop);
                    if(Player.LessonGuide && Player.LessonGuide.gameObject.activeSelf)FollowControl(used++,Player.LessonGuide,false);
                }
                if(Player.LessonTargetScreen(out var point) &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(spotlight,point,CanvasCamera(spotlight),out var local))
                {
                    var extent=lesson==Lesson.Pick?new Vector2(52,52):new Vector2(106,69);
                    FitOpening(used++,local-extent,local+extent);
                }
            }
            if(lessonHand.gameObject.activeSelf!=(handTarget!=null))lessonHand.gameObject.SetActive(handTarget!=null);
            if(handTarget)AnimateLessonHand(handTarget,tools);
            for(;used<apertures.Length;used++)if(apertures[used].gameObject.activeSelf)apertures[used].gameObject.SetActive(false);
        }
    }
}

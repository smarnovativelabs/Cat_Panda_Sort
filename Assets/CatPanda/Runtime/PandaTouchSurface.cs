using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CatPanda
{
    public sealed class PandaTouchSurface : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IEndDragHandler
    {
        internal RectTransform Stick,Thumb;
        internal CanvasGroup StickGroup;
        internal Action<Vector2> Tap;
        internal bool Blocked;
        internal Vector2 Move {get;private set;}
        Vector2 home,start,last,look;
        int finger=int.MinValue;
        float downAt,travel;
        bool Gesture=>finger!=int.MinValue;

        internal void Rest(){if(Stick)home=Stick.anchoredPosition;ResetGesture();}
        internal Vector2 ConsumeLook(){var delta=look;look=Vector2.zero;return delta;}
        public void OnPointerDown(PointerEventData e)
        {
            if(Blocked||Gesture||e.button!=PointerEventData.InputButton.Left||Cursor.lockState==CursorLockMode.Locked)return;
            finger=e.pointerId;start=last=e.position;downAt=Time.unscaledTime;travel=0;
            if(!Stick)return;
            StickGroup.alpha=1f;
            if(!RectTransformUtility.RectangleContainsScreenPoint(Stick,e.position,e.pressEventCamera))
            {
                var zone=(RectTransform)transform;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(zone,e.position,e.pressEventCamera,out var p);
                var half=Stick.rect.size*.5f;var area=zone.rect;
                p.x=Mathf.Clamp(p.x,area.xMin+half.x,area.xMax-half.x);
                p.y=Mathf.Clamp(p.y,area.yMin+half.y,area.yMax-half.y);
                Stick.position=zone.TransformPoint(p);
            }
            ReadStick(e);
        }
        public void OnDrag(PointerEventData e)
        {
            if(Blocked||finger!=e.pointerId)return;
            if(Stick)ReadStick(e);
            else
            {
                var delta=e.position-last;last=e.position;travel+=delta.magnitude;
                look+=delta*(100f/Mathf.Max(240,Screen.height));
            }
        }
        void ReadStick(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Stick,e.position,e.pressEventCamera,out var point);
            float radius=Stick.rect.width*.35f;
            var axis=Vector2.ClampMagnitude(point/radius,1f);
            Move=axis.normalized*Mathf.InverseLerp(.12f,1f,axis.magnitude);
            Thumb.anchoredPosition=Move*radius;
        }
        public void OnPointerUp(PointerEventData e)
        {
            if(finger!=e.pointerId)return;
            float slop=Screen.height*.018f;
            bool tap=!Stick&&!Blocked&&Time.unscaledTime-downAt<.28f&&travel<slop&&(e.position-start).magnitude<slop;
            for(int i=0;tap&&finger>=0&&i<Input.touchCount;i++)
            {
                var touch=Input.GetTouch(i);if(touch.fingerId==finger&&touch.phase==TouchPhase.Canceled)tap=false;
            }
            Release();
            if(tap)Tap?.Invoke(e.position);
        }
        public void OnEndDrag(PointerEventData e){if(finger==e.pointerId)Release();}
        void Release()
        {
            finger=int.MinValue;Move=Vector2.zero;
            if(Stick){Stick.anchoredPosition=home;Thumb.anchoredPosition=Vector2.zero;}
            if(StickGroup)StickGroup.alpha=.55f;
        }
        internal void ResetGesture(){look=Vector2.zero;Release();}
        void OnDisable(){ResetGesture();}
        void OnApplicationPause(bool paused){if(paused)ResetGesture();}
    }
}

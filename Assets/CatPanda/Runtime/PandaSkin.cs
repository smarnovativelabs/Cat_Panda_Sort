using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatPanda
{
    internal static class PandaSkin
    {
        internal static readonly Color Ink = new Color32(73, 33, 18, 255);
        internal static readonly Color White = new Color32(255, 251, 240, 255);
        internal const string ReducedMotionKey = "CatPanda.ReducedMotion";
        internal static bool ReducedMotion => PlayerPrefs.GetInt(ReducedMotionKey, 0) != 0;
        static Dictionary<string, Sprite> sprites;

        internal static Sprite Get(string name)
        {
            if (sprites == null)
            {
                sprites = new Dictionary<string, Sprite>();
                foreach (var sprite in Resources.LoadAll<Sprite>("CatPanda/DesignerSkin"))
                    sprites[sprite.name] = sprite;
            }
            sprites.TryGetValue(name, out var result);
            return result;
        }

        internal static void Decorate(Image image, string name)
        {
            var sprite = Get(name);
            if (!sprite) return;
            image.sprite = sprite;
            image.color = Color.white;
            bool sliced = sprite.border.sqrMagnitude > 0;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.preserveAspect = !sliced;
            if (sliced && name == "Panel") image.pixelsPerUnitMultiplier = 1.5f;
            else if (sliced)
            {
                var fit = image.GetComponent<PandaCapFit>();
                if (!fit) fit = image.gameObject.AddComponent<PandaCapFit>();
                fit.Refresh();
            }
        }

        internal static void Outline(Text label, bool overScene=false, float sceneWidth=1.8f)
        {
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = overScene ? new Color32(40,18,12,255) : new Color32(50,21,15,215);
            float width=overScene?sceneWidth:1.1f;
            outline.effectDistance = new Vector2(width, -width);
        }

        internal static void PressFeedback(Button button, RectTransform visual)
        {
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, .98f, .9f);
            colors.pressedColor = new Color(.88f, .79f, .71f);
            colors.disabledColor = new Color(.72f, .7f, .67f, .86f);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.gameObject.AddComponent<PandaPressMotion>().Visual = visual;
        }

        // Keep the authored face in place while giving the transparent button root
        // extra height. The caller reserves the surrounding vertical gap in its layout.
        internal static void ExtendHitHeight(RectTransform hit, RectTransform face, float minimumParentFraction)
        {
            float height=hit.anchorMax.y-hit.anchorMin.y;
            if(height>=minimumParentFraction || height<=0f)return;
            float extra=(minimumParentFraction-height)*.5f;
            hit.anchorMin-=new Vector2(0,extra);
            hit.anchorMax+=new Vector2(0,extra);
            float inset=extra/minimumParentFraction;
            face.anchorMin=new Vector2(0,inset);
            face.anchorMax=new Vector2(1,1-inset);
        }

        internal static void Pulse(RectTransform face,float peak=1.06f)
        {
            face.DOKill();face.localScale=Vector3.one;
            if(ReducedMotion)return;
            DOTween.Sequence().SetTarget(face).SetUpdate(true).SetLink(face.gameObject,LinkBehaviour.KillOnDisable)
                .Append(face.DOScale(peak,.07f)).Append(face.DOScale(1f,.14f).SetEase(Ease.OutCubic));
        }
        internal static void Pop(RectTransform art,float delay=0)
        {
            if(ReducedMotion)return;
            art.localScale=Vector3.one*.78f;
            art.DOScale(1f,.26f).SetEase(Ease.OutBack,1.55f).SetDelay(delay)
                .SetUpdate(true).SetLink(art.gameObject,LinkBehaviour.KillOnDisable);
        }
        internal static void LoadingDots(RectTransform area)
        {
            bool animate=!ReducedMotion;
            var sequence=animate?DOTween.Sequence().SetUpdate(true).SetLoops(-1)
                .SetLink(area.gameObject,LinkBehaviour.KillOnDisable):null;
            for(int i=0;i<3;i++)
            {
                var dot=new GameObject("Dot",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                dot.transform.SetParent(area,false);
                dot.raycastTarget=false;
                Decorate(dot,"Round");
                var rt=PandaPlayerHud.Dock(dot.rectTransform,.5f,.5f,(i-1)*33,0,19,19);
                if(!animate)continue;
                sequence.Insert(i*.14f,rt.DOAnchorPosY(9,.18f).SetEase(Ease.OutSine))
                    .Insert(i*.14f+.18f,rt.DOAnchorPosY(0,.18f).SetEase(Ease.InSine));
            }
            sequence?.AppendInterval(.32f);
        }
        internal static Sequence Open(RectTransform panel,CanvasGroup backdrop)
        {
            if(ReducedMotion)return null;
            var finalPosition=panel.anchoredPosition;
            backdrop.alpha=0;panel.localScale=Vector3.one*.93f;
            panel.anchoredPosition=finalPosition+Vector2.down*16f;
            return DOTween.Sequence().SetUpdate(true).SetLink(backdrop.gameObject,LinkBehaviour.KillOnDisable)
                .Append(backdrop.DOFade(1f,.16f))
                .Join(panel.DOScale(1f,.26f).SetEase(Ease.OutBack,1.45f))
                .Join(panel.DOAnchorPos(finalPosition,.24f).SetEase(Ease.OutCubic));
        }
    }

    // In a nine-slice only the center stretches. Match the source end-cap radius
    // to the short dimension when a safe-area or localized layout resizes.
    [ExecuteAlways]
    internal sealed class PandaCapFit : MonoBehaviour
    {
        Image image;
        void OnEnable() { Refresh(); }
        void OnCanvasHierarchyChanged() { Refresh(); }
        void OnRectTransformDimensionsChange() { Refresh(); }
        internal void Refresh()
        {
            if (!image) image = GetComponent<Image>();
            if (!image || !image.sprite) return;
            var rect = image.rectTransform.rect;
            float shortSide = Mathf.Min(rect.width, rect.height);
            if (shortSide < 1f) return;
            float ppu = image.canvas ? image.canvas.referencePixelsPerUnit / image.sprite.pixelsPerUnit : 1f;
            image.pixelsPerUnitMultiplier = image.sprite.rect.height * ppu / shortSide;
        }
    }

    internal sealed class PandaPressMotion : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler, ICancelHandler
    {
        internal RectTransform Visual;
        Tween motion;
        bool pressed,hovered;
        public void OnPointerEnter(PointerEventData e)
        {
            if(e.pointerId>=0 || pressed || !Visual || !GetComponent<Button>().IsInteractable() || PandaSkin.ReducedMotion)return;
            hovered=true;motion?.Kill();
            motion=Visual.DOScale(1.018f,.12f).SetEase(Ease.OutCubic).SetUpdate(true);
        }
        public void OnPointerDown(PointerEventData e)
        {
            if(!Visual||!GetComponent<Button>().IsInteractable()||PandaSkin.ReducedMotion)return;
            pressed=true;motion?.Kill();
            motion=Visual.DOScale(.94f,.075f).SetEase(Ease.OutCubic).SetUpdate(true);
        }
        public void OnPointerUp(PointerEventData e)
        {
            if(!pressed)return;
            pressed=false;motion?.Kill();
            if(PandaSkin.ReducedMotion){Visual.localScale=Vector3.one;return;}
            motion=DOTween.Sequence().SetUpdate(true).Append(Visual.DOScale(1.025f,.055f)).Append(Visual.DOScale(hovered?1.018f:1f,.10f).SetEase(Ease.OutCubic));
        }
        public void OnPointerExit(PointerEventData e)
        {
            if(pressed){ResetFace();return;}
            if(!hovered || !Visual)return;
            hovered=false;motion?.Kill();
            motion=Visual.DOScale(1,.10f).SetEase(Ease.OutCubic).SetUpdate(true);
        }
        public void OnCancel(BaseEventData e)=>ResetFace();
        void OnDisable()=>ResetFace();
        void ResetFace(){pressed=hovered=false;motion?.Kill();motion=null;if(Visual)Visual.localScale=Vector3.one;}
    }
}

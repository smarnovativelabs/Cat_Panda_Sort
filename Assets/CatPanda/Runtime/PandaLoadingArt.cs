using UnityEngine;

namespace CatPanda
{
    // A small, independent reference set so startup never has to load the gameplay catalogue.
    public sealed class PandaLoadingArt : ScriptableObject
    {
        public Texture2D illustration,track,fill;
    }

    // Size against the live canvas, including when a render target or window changes mid-load.
    internal sealed class PandaLoadingLayout : MonoBehaviour
    {
        RectTransform board,left,right;
        float aspect;
        public void Fit(RectTransform illustration,RectTransform leftEdge,RectTransform rightEdge,float ratio)
        {
            board=illustration;left=leftEdge;right=rightEdge;aspect=ratio;
            OnRectTransformDimensionsChange();
        }
        void OnRectTransformDimensionsChange()
        {
            if(!board)return;
            var area=((RectTransform)transform).rect;
            float width=area.height*aspect;
            float extra=Mathf.Max(0,(area.width-width)*.5f);
            board.sizeDelta=new Vector2(width,0);
            left.offsetMin=new Vector2(-extra,0);
            right.offsetMax=new Vector2(extra,0);
        }
    }
}

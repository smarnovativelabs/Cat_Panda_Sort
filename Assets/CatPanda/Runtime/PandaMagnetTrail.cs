using UnityEngine;
using UnityEngine.UI;

namespace CatPanda
{
    // The hand and the trail share a viewport curve, including when the player turns mid-pull.
    public sealed class PandaMagnetTrail : Image
    {
        Vector2 start,bend,end;
        float progress;

        internal Vector2 Trace(Vector2 origin,Vector2 control,Vector2 hand,float t)
        {
            start=origin;bend=control;end=hand;progress=t;
            SetVerticesDirty();
            return Point(t);
        }

        Vector2 Point(float t)
        {
            float u=1-t;
            return start*(u*u)+bend*(2*u*t)+end*(t*t);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var area=rectTransform.rect;
            float size=area.height/720f;
            float fade=Mathf.Clamp01((1-progress)*5);
            Ribbon(12,new Color(.06f,.75f,1,.34f*fade));
            Ribbon(5,new Color(.36f,.98f,1,.9f*fade));
            Ribbon(2, new Color(1,1,.9f,fade));

            void Ribbon(float halfWidth,Color tint)
            {
                const int steps=14;
                for(int n=0;n<=steps;n++)
                {
                    float fraction=(float)n/steps;
                    float t=Mathf.Lerp(Mathf.Max(0,progress-.35f),Mathf.Max(0,progress-.045f),fraction);
                    var p=area.min+area.size*Point(t);
                    var tangent=area.size*Vector2.Lerp(bend-start,end-bend,t);
                    var width=Vector2.Perpendicular(tangent.normalized)*(halfWidth*size*fraction);
                    int i=mesh.currentVertCount;
                    var c=tint;c.a*=fraction;
                    mesh.AddVert(p-width,c,Vector2.zero);
                    mesh.AddVert(p+width,c,Vector2.zero);
                    if(n==0)continue;
                    mesh.AddTriangle(i-2,i-1,i);
                    mesh.AddTriangle(i,i-1,i+1);
                }
            }
        }
    }
}

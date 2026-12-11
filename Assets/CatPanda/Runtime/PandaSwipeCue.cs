using UnityEngine;
using UnityEngine.UI;

namespace CatPanda
{
    // Small eye and direction marks identify the look surface without covering the toys.
    public sealed class PandaSwipeCue : Image
    {
        protected override void OnPopulateMesh(VertexHelper m)
        {
            m.Clear();
            var r=GetPixelAdjustedRect();var center=r.center;
            var dark=new Color32(56,33,26,255);var light=new Color32(255,247,225,255);
            void Oval(float w,float h,Color32 tint,bool eye)
            {
                int first=m.currentVertCount;m.AddVert(center,tint,Vector2.zero);
                for(int i=0;i<32;i++)
                {
                    float a=i*Mathf.PI/16f;float x=Mathf.Cos(a),y=Mathf.Sin(a);
                    if(eye)y*=1f-.48f*Mathf.Abs(x);
                    m.AddVert(center+new Vector2(x*w*r.width,y*h*r.height),tint,Vector2.zero);
                }
                for(int i=0;i<32;i++)m.AddTriangle(first,first+1+i,first+1+(i+1)%32);
            }
            Oval(.29f,.29f,dark,true);Oval(.235f,.215f,light,true);Oval(.064f,.115f,dark,false);
            for(int side=-1;side<=1;side+=2)
            {
                int i=m.currentVertCount;
                void Point(float x,float y)=>m.AddVert(center+new Vector2(side*x*r.width,y*r.height),light,Vector2.zero);
                Point(.34f,.105f);Point(.40f,.105f);Point(.465f,0);Point(.40f,-.105f);Point(.34f,-.105f);Point(.408f,0);
                m.AddTriangle(i,i+1,i+5);m.AddTriangle(i+1,i+2,i+5);m.AddTriangle(i+2,i+3,i+5);m.AddTriangle(i+3,i+4,i+5);
            }
        }
    }
}

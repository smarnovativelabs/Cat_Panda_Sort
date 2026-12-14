using UnityEngine;
using UnityEngine.UI;

namespace CatPanda
{
    // The guide uses the canvas's white texture alongside other solid HUD graphics.
    public sealed class PandaGuideShape : Image
    {
        internal bool IsPin;
        static readonly Color32 Edge=new Color32(72,38,23,255), Amber=new Color32(255,191,49,255),
            Cream=new Color32(255,243,216,255);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect=GetPixelAdjustedRect();
            float size=Mathf.Min(rect.width,rect.height);
            if(IsPin)
            {
                Pin(mesh,rect.center,size,Edge);
                Pin(mesh,rect.center+Vector2.up*size*.015f,size*.86f,Amber);
                Disc(mesh,rect.center+Vector2.up*size*.11f,size*.275f,Cream);
            }
            else
            {
                Chevron(mesh,rect.center,size,Edge);
                Chevron(mesh,rect.center,size*.76f,Amber);
                int i=mesh.currentVertCount;
                mesh.AddVert(rect.center+new Vector2(-.20f,.20f)*size,Cream,Vector2.zero);
                mesh.AddVert(rect.center+new Vector2(-.10f,.23f)*size,Cream,Vector2.zero);
                mesh.AddVert(rect.center+new Vector2(.23f,.025f)*size,Cream,Vector2.zero);
                mesh.AddTriangle(i,i+1,i+2);
            }
        }
        static void Chevron(VertexHelper m,Vector2 center,float s,Color32 c)
        {
            int i=m.currentVertCount;
            void Point(float x,float y)=>m.AddVert(center+new Vector2(x,y)*s,c,Vector2.zero);
            Point(-.43f,.31f);Point(-.13f,.35f);Point(.49f,0);
            Point(-.13f,-.35f);Point(-.43f,-.31f);Point(-.12f,0);
            m.AddTriangle(i,i+1,i+5);m.AddTriangle(i+1,i+2,i+5);
            m.AddTriangle(i+2,i+3,i+5);m.AddTriangle(i+3,i+4,i+5);
        }
        static void Pin(VertexHelper m,Vector2 center,float s,Color32 c)
        {
            int start=m.currentVertCount;
            var mid=center+Vector2.up*s*.11f;
            m.AddVert(mid,c,Vector2.zero);
            for(int i=0;i<=28;i++)
            {
                float a=Mathf.Lerp(-40f,220f,i/28f)*Mathf.Deg2Rad;
                m.AddVert(mid+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(s*.38f),c,Vector2.zero);
                if(i>0)m.AddTriangle(start,start+i,start+i+1);
            }
            m.AddVert(center-Vector2.up*s*.49f,c,Vector2.zero);
            m.AddTriangle(start,start+29,start+30);m.AddTriangle(start,start+30,start+1);
        }
        static void Disc(VertexHelper m,Vector2 center,float radius,Color32 c)
        {
            int start=m.currentVertCount;m.AddVert(center,c,Vector2.zero);
            for(int i=0;i<28;i++)
            {
                float a=i*Mathf.PI/14f;
                m.AddVert(center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,c,Vector2.zero);
            }
            for(int i=0;i<28;i++)m.AddTriangle(start,start+1+i,start+1+(i+1)%28);
        }
    }
}

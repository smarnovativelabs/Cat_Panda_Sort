using System.Collections.Generic;
using System.Text;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatPanda
{
    // One printable mesh for this floor. Each island has two physical faces, so walking
    // or turning the camera never rebuilds the mesh or changes the position of a sign.
    [RequireComponent(typeof(MeshFilter),typeof(MeshRenderer))]
    public sealed class PandaRackBoards : MonoBehaviour
    {
        const int FontSize=64;
        static readonly Color32 Face=new Color32(25,67,64,255), Rim=new Color32(194,215,189,255);
        static readonly Color32 Cream=new Color32(255,232,194,255);
        static readonly Color32 Ink=new Color32(70,46,22,255), Wood=new Color32(162,117,66,255);
        readonly List<PandaRackSign> signs=new List<PandaRackSign>();
        readonly List<Vector3> pos=new List<Vector3>(), uv=new List<Vector3>(), shape=new List<Vector3>();
        readonly List<Vector4> pivots=new List<Vector4>();
        readonly List<Color32> color=new List<Color32>();
        readonly List<int> indices=new List<int>();
        readonly HashSet<char> letters=new HashSet<char>();
        readonly StringBuilder alphabet=new StringBuilder();
        string requested="";
        Font font;
        Material print;
        Mesh mesh;
        Tween pulseClock;
        bool dirty=true;
        Vector3 pivot,right,up,depth;
        Vector4 pulse;
        public static PandaRackBoards Create(Transform parent,Texture atlas)
        {
            var go=new GameObject("Rack boards");go.transform.SetParent(parent,false);
            var boards=go.AddComponent<PandaRackBoards>();
            boards.mesh=new Mesh{name="Rack board faces and print"};boards.mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh=boards.mesh;
            boards.print=new Material(Resources.Load<Shader>("CatPanda/RackBoard")){name="Shared rack print",mainTexture=atlas};
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=boards.print;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            boards.SetFont(null);
            boards.UseLetters("0123456789/");
            Font.textureRebuilt+=boards.AtlasRebuilt;
            return boards;
        }
        internal void Register(PandaRackSign sign){signs.Add(sign);dirty=true;}
        public void SetFont(Font value)
        {
            if(!value)value=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(font==value)return;
            font=value;dirty=true;
        }
        internal void UseLetters(string text)
        {
            if(text==null)return;
            foreach(char c in text)if(letters.Add(c))alphabet.Append(c);
        }
        internal void Invalidate(){dirty=true;}
        public void Guide(Vector3 point,bool active)
        {
            var p=transform.InverseTransformPoint(point);
            print.SetVector("_GuideAnchor",new Vector4(p.x,0,p.z,active?1:0));
        }
        internal float BeginPulse()
        {
            float now=Time.time;
            pulseClock?.Kill();
            print.SetFloat("_BoardClock",now);
            pulseClock=DOVirtual.Float(now,now+.32f,.32f,t=>print.SetFloat("_BoardClock",t)).SetEase(Ease.Linear).SetLink(gameObject);
            dirty=true;return now;
        }
        void AtlasRebuilt(Font changed){if(changed==font)dirty=true;}
        void OnDestroy()
        {
            Font.textureRebuilt-=AtlasRebuilt;
            if(mesh)Destroy(mesh);
            if(print)Destroy(print);
        }
        void LateUpdate()
        {
            if(!dirty || !font)return;
            if(requested.Length!=alphabet.Length)requested=alphabet.ToString();
            font.RequestCharactersInTexture(requested,FontSize,FontStyle.Normal);
            print.SetTexture("_FontTex",font.material.mainTexture);
            dirty=false;
            pos.Clear();uv.Clear();shape.Clear();pivots.Clear();color.Clear();indices.Clear();
            foreach(var sign in signs)
            {
                if(!sign.Icon)continue;
                WriteFace(sign,false);
                if(sign.Island)WriteFace(sign,true);
            }
            mesh.Clear();mesh.SetVertices(pos);mesh.SetColors(color);mesh.SetUVs(0,uv);
            mesh.SetUVs(1,shape);mesh.SetUVs(2,pivots);mesh.SetTriangles(indices,0,false);
            mesh.RecalculateBounds();
        }
        void WriteFace(PandaRackSign sign,bool back)
        {
            var tr=sign.transform;var q=tr.localRotation;
            pivot=tr.localPosition;
            right=q*Vector3.right*(back?-sign.Size:sign.Size);
            up=q*Vector3.up*sign.Size;
            depth=q*Vector3.forward*(back?-sign.Size:sign.Size);
            pulse=new Vector4(pivot.x,pivot.y,pivot.z,sign.PulseTime);
            float foot=(sign.Rim-tr.position.y-.02f)/sign.Size;
            float postHeight=-.1f-foot;
            float y=foot+postHeight*.5f;
            float side=back?-1:1;
            if(sign.Island)
            {
                Rounded(.439f*side,y,.026f,postHeight,0,0,Wood);
                Rounded(-.473f*side,y,.026f,postHeight,0,0,Wood);
            }
            else Rounded(0,y,.073f,postHeight,0,.018f,Wood);
            bool empty=string.IsNullOrEmpty(sign.Amount);
            float width=empty?1.4125f:2f,height=empty?.5125f:.70f;
            const float edge=.018f;
            Rounded(0,0,width,height,.105f,-.004f,Rim,true);
            Rounded(0,0,width-edge*2,height-edge*2,.105f-edge,-.006f,Face);
            if(!empty)Rounded(-.631f,0,.55f,.55f,.275f,-.010f,Cream);
            Portrait(sign.Icon,empty?-.485f:-.631f,empty?.35f:.495f);
            if(empty){Text(sign.Title,.175f,0,.82f,.18f,Color.white);return;}

            // Align both the name and the count capsule to the same optical centre.
            const float column=.31f;
            Text(sign.Title,column,.133f,1.08f,.209f,Color.white);
            Rounded(column,-.147f,.79f,.247f,.1235f,-.014f,Cream);
            Text(sign.Amount,column,-.147f,.67f,.159f,Ink);
        }
        void Rounded(float x,float y,float w,float h,float radius,float z,Color32 tint,bool rim=false)
        {
            var data=new Vector3(w*.5f,h*.5f,radius);
            Quad(x-w*.5f,y-h*.5f,x+w*.5f,y+h*.5f,z,tint,rim?-1:0,data,
                new Vector2(-1,-1),new Vector2(-1,1),Vector2.one,new Vector2(1,-1));
        }
        void Portrait(Sprite sprite,float x,float size)
        {
            var rect=sprite.rect;float scale=size/Mathf.Max(rect.width,rect.height);
            float w=rect.width*scale*.5f,h=rect.height*scale*.5f;
            var tex=sprite.texture;
            float l=rect.xMin/tex.width,r=rect.xMax/tex.width,b=rect.yMin/tex.height,t=rect.yMax/tex.height;
            Quad(x-w,-h,x+w,h,-.019f,Color.white,1,Vector3.zero,new Vector2(l,b),new Vector2(l,t),new Vector2(r,t),new Vector2(r,b));
        }
        void Text(string text,float cx,float cy,float maxW,float maxH,Color32 tint)
        {
            if(string.IsNullOrEmpty(text))return;
            int cursor=0,minX=int.MaxValue,maxX=int.MinValue,minY=int.MaxValue,maxY=int.MinValue;
            foreach(char c in text)
            {
                if(!font.GetCharacterInfo(c,out var g,FontSize))continue;
                if(g.maxX>g.minX && g.maxY>g.minY)
                {
                    minX=Mathf.Min(minX,cursor+g.minX);maxX=Mathf.Max(maxX,cursor+g.maxX);
                    minY=Mathf.Min(minY,g.minY);maxY=Mathf.Max(maxY,g.maxY);
                }
                cursor+=g.advance;
            }
            if(maxX<=minX||maxY<=minY)return;
            float scale=Mathf.Min(maxW/(maxX-minX),maxH/(maxY-minY));
            float x=cx-(minX+maxX)*.5f*scale,y=cy-(minY+maxY)*.5f*scale;
            foreach(char c in text)
            {
                if(!font.GetCharacterInfo(c,out var g,FontSize))continue;
                if(g.maxX>g.minX && g.maxY>g.minY)
                    Quad(x+g.minX*scale,y+g.minY*scale,x+g.maxX*scale,y+g.maxY*scale,-.023f,tint,2,Vector3.zero,
                        g.uvBottomLeft,g.uvTopLeft,g.uvTopRight,g.uvBottomRight);
                x+=g.advance*scale;
            }
        }
        void Quad(float x0,float y0,float x1,float y1,float z,Color32 tint,float layer,Vector3 data,Vector2 bl,Vector2 tl,Vector2 tr,Vector2 br)
        {
            int i=pos.Count;
            var origin=pivot+depth*z;
            var left=origin+right*x0;var lower=up*y0;var upper=up*y1;var other=origin+right*x1;
            Vertex(left+lower,bl);Vertex(left+upper,tl);Vertex(other+upper,tr);Vertex(other+lower,br);
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);indices.Add(i);indices.Add(i+2);indices.Add(i+3);
            void Vertex(Vector3 p,Vector2 coord)
            {
                pos.Add(p);color.Add(tint);uv.Add(new Vector3(coord.x,coord.y,layer));shape.Add(data);pivots.Add(pulse);
            }
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace CatPanda
{
    // Centers and launch paths are in bay space. Only merchandise still touching a shelf
    // inherits its rocking pose. Airborne and landed merchandise stays in the shop frame.
    public sealed class PandaOpeningStock : MonoBehaviour
    {
        public Mesh toy;
        public Material surface,shadowMaterial;
        public Vector3 meshOffset,meshScale=Vector3.one,toySize;
        public Quaternion meshRotation=Quaternion.identity;
        public Vector3[] centers;
        public Transform fixture;
        public float waveDelay;
        public Text quantity;

        struct Spill
        {
            public float slips,release,flight,spin;
            public Vector3 lip,start,contact,rest;
            public Quaternion launchRotation,restRotation;
        }

        static readonly Quaternion Facing=Quaternion.Euler(0,180,0);
        const float Gravity=9.8f, Hop=.32f, RestTime=.34f, RockDuration=2.7f;
        Camera view;
        Spill[] paths;
        Matrix4x4 meshSpace;
        Matrix4x4[] matrices;
        Mesh cards,shadows;
        Vector3[] cardVertices,shadowVertices;
        Color32[] shadowColors;
        const int ShadowSides=12;
        readonly Vector2[] rim=new Vector2[ShadowSides];
        int shown=-1;
        bool reduced;
        float sampled=float.NaN;
        float settleTime;
        public float SettledAt=>waveDelay+settleTime;

        public void Prepare(Camera camera,bool reducedMotion)
        {
            view=camera;reduced=reducedMotion;
            int count=centers.Length;
            paths=new Spill[count];
            meshSpace=Matrix4x4.TRS(meshOffset,meshRotation,meshScale);
            if(toy && surface && SystemInfo.supportsInstancing)
            {
                matrices=new Matrix4x4[count];
                GetComponent<MeshRenderer>().enabled=false;
            }
            else
            {
                cards=GetComponent<MeshFilter>().mesh;cards.MarkDynamic();
                cardVertices=new Vector3[count*4];
                cards.bounds=new Bounds(new Vector3(0,1,-2),new Vector3(5,4,6));
            }
            var random=new System.Random(173+Mathf.RoundToInt(waveDelay*1000));
            float front=float.PositiveInfinity,back=float.NegativeInfinity;
            foreach(var center in centers){front=Mathf.Min(front,center.z);back=Mathf.Max(back,center.z);}
            settleTime=RockDuration;
            for(int i=0;i<count;i++)
            {
                var c=centers[i];
                // Back rows follow through the space opened by the departing front row.
                float depth=Mathf.InverseLerp(front,back,c.z);
                float noise=(float)random.NextDouble();
                float level=Mathf.InverseLerp(.35f,1.45f,c.y);
                float lane=Mathf.InverseLerp(-.6f,.6f,c.x);
                ref var p=ref paths[i];
                p.slips=.20f+(1-level)*.60f+lane*.27f+noise*.16f+depth*.43f;
                p.lip=new Vector3(c.x+.035f*(noise-.5f),c.y,-.33f-toySize.z*.55f);
                p.release=p.slips+.13f+Mathf.Abs(c.z-p.lip.z)*.56f;
                var launch=Rock(p.release);
                p.start=launch.position+launch.rotation*p.lip;
                p.launchRotation=launch.rotation*Facing;
                p.spin=(noise-.5f)*110;
                float roll=noise<.28f?0:noise<.64f?-90:90;
                p.restRotation=Quaternion.Euler(0,(float)random.NextDouble()*360f,0)*Quaternion.Euler(0,0,roll);
                float spread=c.x*1.18f+(noise-.5f)*.15f+(depth-.5f)*.11f;
                // Keep the landing footprint inside the aisle that separates the two banks.
                float pitch=Mathf.Min(.382f,1.5f*Mathf.Max(toySize.x,toySize.z)+.025f);
                float reach=.64f+(level*6f+1f-depth)*pitch+((float)random.NextDouble()-.5f)*.12f;
                p.rest=new Vector3(spread,1.5f*(roll==0?toySize.y:toySize.x)*.5f,-reach);
                p.contact=p.rest+new Vector3((.5f-noise)*.15f,0,.14f+level*.58f+(1-depth)*.12f);
                p.flight=(.22f+Mathf.Sqrt(.22f*.22f+2*Gravity*Mathf.Max(.01f,p.start.y-p.contact.y)))/Gravity;
                settleTime=Mathf.Max(settleTime,p.release+p.flight+Hop+RestTime);
            }
            CreateShadows(count);
            Sample(0);
        }

        Pose Rock(float t)
        {
            if(t<=0 || t>=RockDuration)return Pose.identity;
            float envelope=Mathf.SmoothStep(0,1,t/.14f)*Mathf.Exp(-1.13f*t)
                *(1-Mathf.SmoothStep(0,1,(t-2.20f)/.50f));
            float side=Mathf.Sin(t*15.4f)*envelope, pitch=Mathf.Sin(t*12.7f-.3f)*envelope;
            float lean=side*(reduced?2.4f:7.6f), tip=pitch*(reduced?2.2f:7.4f);
            float lift=.79f*Mathf.Abs(Mathf.Sin(lean*Mathf.Deg2Rad))+.30f*Mathf.Abs(Mathf.Sin(tip*Mathf.Deg2Rad));
            return new Pose(new Vector3(side*.055f,lift,pitch*.022f),Quaternion.Euler(tip,0,lean));
        }

        public void Sample(float quakeTime)
        {
            float t=Mathf.Clamp(quakeTime-waveDelay,0,settleTime);
            if(t==sampled)return;
            sampled=t;
            var rock=Rock(t);
            fixture.SetLocalPositionAndRotation(rock.position,rock.rotation);
            int onShelf=centers.Length;
            var world=transform.localToWorldMatrix;
            for(int i=0;i<paths.Length;i++)
            {
                var p=paths[i];
                float scale=1;
                Vector3 pos;
                Quaternion rot;
                bool detached=t>=p.release;
                if(!detached)
                {
                    float slip=Mathf.InverseLerp(p.slips,p.release,t);
                    var seat=Vector3.Lerp(centers[i],p.lip,slip*slip);
                    pos=rock.position+rock.rotation*seat;rot=rock.rotation*Facing;
                }
                else
                {
                    onShelf--;
                    float air=t-p.release;
                    float f=Mathf.Clamp01(air/p.flight);
                    float bounce=Mathf.Clamp01((air-p.flight)/Hop);
                    float settle=Mathf.Clamp01((air-p.flight-Hop)/RestTime);
                    float skid=.77f*(1-(1-bounce)*(1-bounce))+.23f*(1-(1-settle)*(1-settle));
                    pos=Vector3.Lerp(p.start,p.contact,f)+skid*(p.rest-p.contact);
                    pos.y=air<p.flight?p.start.y+.22f*air-.5f*Gravity*air*air
                        :p.rest.y+(.075f+.045f*centers[i].y)*4*bounce*(1-bounce);
                    rot=Quaternion.Slerp(p.launchRotation,p.restRotation,Mathf.SmoothStep(0,1,f))
                        *Quaternion.Euler(58*Mathf.Sin(f*Mathf.PI),p.spin*Mathf.Sin(f*Mathf.PI),
                        14*Mathf.Sin(bounce*Mathf.PI));
                    scale=1+.5f*Mathf.SmoothStep(0,1,f);
                }
                if(matrices!=null)matrices[i]=world*Matrix4x4.TRS(pos,rot,Vector3.one*scale)*meshSpace;
                else WriteCard(i,pos,rot,scale);
                WriteShadow(i,pos,scale,detached);
            }
            if(cards)cards.vertices=cardVertices;
            if(shadows){shadows.vertices=shadowVertices;shadows.colors32=shadowColors;}
            if(quantity && shown!=onShelf){quantity.text=onShelf+" / "+centers.Length;shown=onShelf;}
        }

        void WriteCard(int i,Vector3 pos,Quaternion rotation,float scale)
        {
            // The portrait already faces the aisle in its authored XY plane.
            var q=rotation*Quaternion.Inverse(Facing);
            var right=q*Vector3.right*(toySize.x*.5f*scale);
            var up=q*Vector3.up*(toySize.y*.5f*scale);
            int v=i*4;
            cardVertices[v]=pos-right-up;cardVertices[v+1]=pos-right+up;
            cardVertices[v+2]=pos+right+up;cardVertices[v+3]=pos+right-up;
        }

        void CreateShadows(int count)
        {
            if(!shadowMaterial)return;
            var go=new GameObject("Toy contact shadows",typeof(MeshFilter),typeof(MeshRenderer));
            go.layer=gameObject.layer;go.transform.SetParent(transform,false);
            var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=shadowMaterial;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            shadows=new Mesh{name="Opening floor contacts"};shadows.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh=shadows;
            // The last ellipse grounds the fixture itself in the baked showroom.
            int plinth=count;
            int shadowCount=count+1;
            shadowVertices=new Vector3[shadowCount*(ShadowSides+1)];shadowColors=new Color32[shadowVertices.Length];
            int[] indices=new int[shadowCount*ShadowSides*3];
            for(int j=0;j<ShadowSides;j++)
            {
                float a=2*Mathf.PI*j/ShadowSides;rim[j]=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                for(int i=0;i<shadowCount;i++)
                {
                    int first=i*(ShadowSides+1),k=(i*ShadowSides+j)*3;
                    indices[k]=first;indices[k+1]=first+1+(j+1)%ShadowSides;indices[k+2]=first+1+j;
                }
            }
            int baseVertex=plinth*(ShadowSides+1);
            shadowVertices[baseVertex]=new Vector3(0,.006f,0);
            shadowColors[baseVertex]=new Color32(38,25,34,142);
            for(int j=0;j<ShadowSides;j++)
                shadowVertices[baseVertex+1+j]=new Vector3(rim[j].x*1.18f,.006f,rim[j].y*.57f);
            shadows.vertices=shadowVertices;shadows.colors32=shadowColors;shadows.triangles=indices;
            shadows.bounds=new Bounds(new Vector3(0,.04f,-2),new Vector3(5,.5f,6));
        }

        void WriteShadow(int i,Vector3 pos,float scale,bool visible)
        {
            if(!shadows)return;
            int v=i*(ShadowSides+1);
            float height=Mathf.Max(0,pos.y-toySize.y*.5f*scale);
            var center=new Vector3(pos.x+.035f*height,.007f,pos.z+.04f*height);
            shadowVertices[v]=center;
            shadowColors[v]=new Color32(40,22,32,visible?(byte)(145f/(1+3*height)):(byte)0);
            float width=toySize.x*scale*(.7f+.21f*height);
            for(int j=0;j<ShadowSides;j++)
                shadowVertices[v+1+j]=center+new Vector3(rim[j].x*width,0,rim[j].y*width*.70f);
        }

        void LateUpdate()
        {
            if(matrices==null || !view || !view.enabled)return;
            Graphics.DrawMeshInstanced(toy,0,surface,matrices,matrices.Length,null,ShadowCastingMode.Off,false,gameObject.layer,view,LightProbeUsage.Off);
        }

        void OnDestroy(){if(cards)Destroy(cards);if(shadows)Destroy(shadows);}
    }
}

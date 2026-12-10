Shader "CatPanda/Rack Board"
{
    Properties
    {
        _MainTex ("Toy portrait atlas", 2D) = "white" {}
        _FontTex ("Font atlas", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest+20" "RenderType"="TransparentCutout" "IgnoreProjector"="True" "DisableBatching"="True" }
        Cull Back ZWrite On ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _FontTex;
            float4 _GuideAnchor;
            float _BoardClock;
            struct Input { float4 vertex:POSITION; fixed4 color:COLOR; float3 uv:TEXCOORD0; float3 shape:TEXCOORD1; float4 pivot:TEXCOORD2; };
            struct Output { float4 vertex:SV_POSITION; fixed4 color:COLOR; float3 uv:TEXCOORD0; float3 shape:TEXCOORD1; };
            Output vert(Input v)
            {
                Output o;
                float3 toCamera=_WorldSpaceCameraPos-mul(unity_ObjectToWorld,float4(v.pivot.xyz,1)).xyz;
                float t=saturate((_BoardClock-v.pivot.w)/.32);
                float pulse=1+.045*sin(t*UNITY_PI*2)*(1-t);
                float visible=step(dot(toCamera,toCamera),484);
                v.vertex.xyz=v.pivot.xyz+(v.vertex.xyz-v.pivot.xyz)*pulse*visible;
                float2 guide=v.pivot.xz-_GuideAnchor.xz;
                o.vertex=UnityObjectToClipPos(v.vertex);o.color=v.color;o.uv=v.uv;o.shape=v.shape;
                if(v.uv.z<-.5 && _GuideAnchor.w>.5 && dot(guide,guide)<.001) o.color=fixed4(.639,.914,.788,1);
                return o;
            }
            fixed4 frag(Output i):SV_Target
            {
                fixed4 c=i.color;
                if(i.uv.z>1.5) c.a*=tex2D(_FontTex,i.uv.xy).a;
                else if(i.uv.z>.5) c*=tex2D(_MainTex,i.uv.xy);
                else
                {
                    float2 p=abs(i.uv.xy)*i.shape.xy-i.shape.xy+i.shape.z;
                    float d=length(max(p,0))+min(max(p.x,p.y),0)-i.shape.z;
                    c.a*=saturate(.5-d/max(fwidth(d),.0001));
                }
                clip(c.a-.03);return c;
            }
            ENDCG
        }
    }
}

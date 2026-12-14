Shader "CatPanda/Shelf landing gloss"
{
    SubShader
    {
        Tags { "Queue"="Transparent-4" }
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Offset -1,-1
            Cull Back
            Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct Input { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 position : SV_POSITION; float2 local : TEXCOORD0; };
            float3 _CenterWS;
            float4 _Shine;

            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                o.position=UnityObjectToClipPos(v.vertex);
                float3 delta=mul(unity_ObjectToWorld,v.vertex).xyz-_CenterWS;
                o.local=mul((float3x3)UNITY_MATRIX_V,delta).xy*_Shine.xy;
                return o;
            }
            half star(float2 uv)
            {
                uv=abs(uv);
                return 1-smoothstep(.02,.16,uv.x+uv.y+42*uv.x*uv.y);
            }
            fixed4 frag(Output i) : SV_Target
            {
                float d=abs(i.local.x-.48*i.local.y-_Shine.z);
                half glint=star(i.local-float2(.15,.18))+star(i.local+float2(.21,.04));
                half streak=1-smoothstep(.025,.18,d);
                half3 light=half3(1,.73,.27)*(.28*_Shine.w+.84*streak)+glint;
                return half4(light,saturate(2.8*_Shine.w));
            }
            ENDCG
        }
    }
}

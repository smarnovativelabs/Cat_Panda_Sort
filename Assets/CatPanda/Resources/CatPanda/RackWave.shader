Shader "CatPanda/Rack completion wave"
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
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct Input { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 position : SV_POSITION; float height : TEXCOORD0; };
            float _WaveHeight;

            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                o.position=UnityObjectToClipPos(v.vertex);
                o.height=mul(unity_ObjectToWorld,v.vertex).y;
                return o;
            }
            fixed4 frag(Output i) : SV_Target
            {
                float distance=abs(i.height-_WaveHeight);
                return fixed4(1,.91,.57,(1-smoothstep(.045,.25,distance))*.65);
            }
            ENDCG
        }
    }
}

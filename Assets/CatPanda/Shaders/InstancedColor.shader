Shader "CatPanda/Instanced Color"
{
    Properties { _Color ("Color", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            fixed4 _Color;
            struct Vertex { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 pos : SV_POSITION; UNITY_FOG_COORDS(0) };

            Varyings vert(Vertex input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.pos = UnityObjectToClipPos(input.vertex);
                UNITY_TRANSFER_FOG(output, output.pos);
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                fixed4 color = _Color;
                UNITY_APPLY_FOG(input.fogCoord, color);
                return color;
            }
            ENDCG
        }
    }
}

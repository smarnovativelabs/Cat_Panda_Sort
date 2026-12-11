Shader "CatPanda/FarToys"
{
 Properties { _MainTex ("Portraits",2D)="white"{} _SearchType ("Search",Float)=-1 }
 SubShader { Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" } Pass { Cull Off
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "UnityCG.cginc"
 sampler2D _MainTex; float _SearchType; float4 _PileStep, _PilePrevStep; float _PileClock;
 float4 _ToyRhythm, _HoverIds;
 struct Vertex {float4 vertex:POSITION;float2 uv:TEXCOORD0;float2 corner:TEXCOORD1;float2 typeId:TEXCOORD2;float3 up:TEXCOORD3;};
 struct Varying {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half selected:TEXCOORD1;UNITY_FOG_COORDS(2)};
 float4 pulseAt(float2 pos,float4 step) {
    float age=_PileClock-step.w;
    if(step.z<=0 || age<0 || age>=.46)return 0;
    float2 delta=pos-step.xy;float d=length(delta);
    float front=saturate(1-abs(d-age*3.8)/.52);
    float s=front*front*(3-2*front)*saturate(1-d/1.45)*(1-age/.46)*step.z;
    return float4(delta.x*.052*s/max(.08,d),.011*s,delta.y*.052*s/max(.08,d),.075*s);
 }
 Varying vert(Vertex v) {
    Varying o;
    float4 a=pulseAt(v.vertex.xz,_PileStep), b=pulseAt(v.vertex.xz,_PilePrevStep);
    float4 w=v.typeId.x<0?float4(0,0,0,0):(a.w>=b.w?a:b);
    v.vertex.y*=1-w.w;v.vertex.xyz+=w.xyz;
    float3 centre=UnityObjectToViewPos(v.vertex);
    float2 corner=v.corner;
    float phase=frac(v.typeId.y*73.0/256.0)*6.283185;
    float breath=.016*dot(_ToyRhythm.xy,float2(cos(phase),sin(phase)))*_ToyRhythm.z;
    float pop=.06*(_HoverIds.z*(abs(v.typeId.y-_HoverIds.x)<.4)+_HoverIds.w*(abs(v.typeId.y-_HoverIds.y)<.4))*_ToyRhythm.z;
    corner.x*=1+pop-.35*breath;
    corner.x+=(abs(v.corner.y)+v.corner.y)*.016*(_ToyRhythm.y*cos(phase)-_ToyRhythm.x*sin(phase))*_ToyRhythm.z;
    corner.y+=(abs(corner.y)+corner.y)*(pop+breath);
    if(dot(v.up,v.up)>.5){
        float2 projected=mul((float3x3)UNITY_MATRIX_V,v.up).xy;
        float len=length(projected);
        float2 up=len>.01?projected/len:float2(0,1);
        corner=float2(up.y,-up.x)*corner.x+up*corner.y*lerp(.60,1,saturate(len));
    }
    corner.y*=1-w.w;
    o.pos=mul(UNITY_MATRIX_P,float4(centre.xy+corner,centre.z,1));
    o.uv=v.uv; o.selected=1-step(.4,abs(_SearchType-v.typeId.x));
    UNITY_TRANSFER_FOG(o,o.pos);return o;
 }
 fixed4 frag(Varying i):SV_Target {
    fixed4 c=tex2D(_MainTex,i.uv);clip(c.a-.45);
    c.rgb=lerp(c.rgb,half3(1,.74,.24),i.selected*.22);
    UNITY_APPLY_FOG(i.fogCoord,c);return c;
 }
 ENDCG
 } }
}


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
 float4 _HoverIds, _SearchTile, _SearchPose;
 struct Vertex {float4 vertex:POSITION;float2 uv:TEXCOORD0;float2 corner:TEXCOORD1;float2 typeId:TEXCOORD2;float3 up:TEXCOORD3;};
 struct Varying {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 tile:TEXCOORD1;UNITY_FOG_COORDS(2)};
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
    bool match=v.typeId.x>=0 && abs(_SearchType-v.typeId.x)<.4;
    if(match)v.vertex.y+=_SearchPose.y;
    float4 a=pulseAt(v.vertex.xz,_PileStep), b=pulseAt(v.vertex.xz,_PilePrevStep);
    float4 w=v.typeId.x<0?float4(0,0,0,0):(a.w>=b.w?a:b);
    v.vertex.y*=1-w.w;v.vertex.xyz+=w.xyz;
    float3 centre=UnityObjectToViewPos(v.vertex);
    float2 corner=v.corner;
    float pop=v.typeId.x<0?0:.06*(_HoverIds.z*(abs(v.typeId.y-_HoverIds.x)<.4)+_HoverIds.w*(abs(v.typeId.y-_HoverIds.y)<.4));
    // Expand only the matching quad, leaving room to sample its own atlas silhouette.
    o.uv=v.uv;o.tile=0;
    if(match)
    {
        float2 halfTile=_SearchTile.xy*.5;
        float2 middle=v.uv-sign(corner)*halfTile;
        // RenderTexture projections may invert Y. Stay bounded even at the far clip.
        float pixels=max(1,abs(corner.y*UNITY_MATRIX_P[1][1])*_ScreenParams.y/max(.01,-centre.z));
        float scale=clamp(18.0/pixels,1+_SearchPose.x,2.4);
        float radius=clamp(3.5/(pixels*scale),.028,.19);
        float padding=1+2*radius;
        corner*=scale*padding;
        o.uv=middle+(v.uv-middle)*padding;
        o.tile=float3(middle,radius);pop=0;
    }
    corner.x*=1+pop;
    corner.y+=(abs(corner.y)+corner.y)*pop;
    if(dot(v.up,v.up)>.5){
        float2 projected=mul((float3x3)UNITY_MATRIX_V,v.up).xy;
        float len=length(projected);
        float2 up=len>.01?projected/len:float2(0,1);
        corner=float2(up.y,-up.x)*corner.x+up*corner.y*lerp(.60,1,saturate(len));
    }
    corner.y*=1-w.w;
    o.pos=mul(UNITY_MATRIX_P,float4(centre.xy+corner,centre.z,1));

    UNITY_TRANSFER_FOG(o,o.pos);return o;
 }
 half coverage(float2 uv,float2 centre)
 {
    float2 delta=abs(uv-centre);
    half inside=all(delta<_SearchTile.xy*.498);
    return tex2D(_MainTex,uv).a*inside;
 }
 fixed4 frag(Varying i):SV_Target {
    fixed4 c=tex2D(_MainTex,i.uv);
    UNITY_BRANCH if(i.tile.z>0)
    {
        // Sample only inside this portrait. Padding must never expose adjacent tiles.
        if(any(abs(i.uv-i.tile.xy)>=_SearchTile.xy*.498))c.a=0;
        if(c.a<.45)
        {
            float2 r=_SearchTile.xy*i.tile.z;
            half ring=0;
            [unroll] for(int k=0;k<8;k++)
            {
                float a=k*.78539816;
                ring=max(ring,coverage(i.uv+float2(cos(a),sin(a))*r,i.tile.xy));
            }
            clip(ring-.24);
            return fixed4(lerp(half3(.28,.12,.01),half3(1,.82,.08),smoothstep(.24,.73,ring)),1);
        }
        c.rgb=lerp(c.rgb,half3(1,.83,.29),.13);
    }
    clip(c.a-.45);
    UNITY_APPLY_FOG(i.fogCoord,c);return c;
 }
 ENDCG
 } }
}


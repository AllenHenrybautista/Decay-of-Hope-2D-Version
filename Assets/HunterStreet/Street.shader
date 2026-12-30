Shader "Hope/Street"
{
Properties { [HideInInspector] _MobileCars("Movable cars",Float)=0  [HideInInspector] _XZ("XZ authoring",Float)=0  _Surfaces("Street atlas",2D)="white"{}  [PerRendererData] _MainTex("Sprite",2D)="white"{} _Mode("Surface",Float)=0 [Enum(Off,0,On,1)] _Write("Write depth",Float)=1 }
SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Geometry"}
 Pass {
 Cull Off ZWrite [_Write] Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 sampler2D _MainTex, _Surfaces;
 float _Indoors;
 float4 _MainTex_TexelSize;
 float _StreetTime, _Mode, _MobileCars, _XZ, _DecaySceneView;
 float3 _StreetFocus;
 struct MeshIn {float3 p:POSITION; float4 c:COLOR; float2 uv:TEXCOORD0;};
 struct Pixel {float4 clip:SV_POSITION;float4 col:COLOR;float3 p:TEXCOORD0;float2 uv:TEXCOORD1;};
 float hash(float2 p){
    float3 v=frac(p.xyx*.1031); v+=dot(v,v.yzx+33.33);return frac((v.x+v.y)*v.z);
 }
 float noise(float2 p){
    float2 f=frac(p); p=floor(p);f=f*f*(3-2*f);
    return lerp(lerp(hash(p),hash(p+float2(1,0)),f.x),lerp(hash(p+float2(0,1)),hash(p+1),f.x),f.y);
 }
 Pixel vert(MeshIn i){
    Pixel o;
    if(_Mode==4){
        float fall=frac(_StreetTime*1.47+i.c.r)*8;
        i.p.z+=fall;
        i.p.x-=fall*.14;
    }
    o.p=TransformObjectToWorld(i.p);
    o.clip=TransformWorldToHClip(o.p);
    o.uv=i.uv;o.col=i.c;return o;
 }
 float3 lamp(float3 p,float3 pos,float3 hue,float strength,float wet){
    float3 d=p-pos;
    float glint=saturate(-d.y)*exp2(-abs(d.x)*1.8-abs(d.y)*.29)*wet;
    return hue*(strength/(1+dot(d,d)*.91)+glint*2.55);
 }
 float3 surface(float2 coord,float2 tile){
    float2 uv=1-abs(frac(coord*.5)*2-1);
    return tex2D(_Surfaces,(tile+.012+uv*.976)*.5).rgb;
 }
 float4 frag(Pixel i):SV_Target{
    float3 p=i.p;
    if (_XZ>.5) p=float3((p.x+p.z)*.707107,(p.z-p.x)*.707107,-p.y);
    bool editing = _XZ>.5 || _DecaySceneView>.5;
    float2 q=float2(p.x-p.y,p.x+p.y)*.707107;
    float h=-p.z;
    float2 block=frac((q+float2(13,10))/26)*26-float2(13,10);
    if(!editing && _Mode==0 && h>.35 && p.y<_StreetFocus.y-.65){
        float2 proj=float2(p.x-_StreetFocus.x,(p.y-_StreetFocus.y)*.55+(h-.7)*.83);
        clip(length(proj)-1.6);
    }
    float fog=editing ? 0 : saturate((p.y-_StreetFocus.y-.5)*.092);
    float3 mist=float3(.105,.258,.304);
    if(_Mode==2) return float4(.006,.013,.02,.79*saturate(1-dot(i.uv,i.uv)));
    if(_Mode==3) return float4(i.col.rgb,pow(saturate(1-length(i.uv)),3)*.45);
    if(_Mode==4) return float4(.68,.87,1,.09+i.col.g*.32);
    float4 c=i.col;c.a=1;
    float wet=0;
    if(_Mode==1){
        c*=tex2D(_MainTex,i.uv);clip(c.a-.26);
    }else{
        float2 uv=q+float2(.48,1)*h;
        float grit=hash(floor(uv*81));
        float stain=noise(uv*2.1)+noise(uv*8)*.45;
        float3 n=abs(normalize(cross(ddx(p),ddy(p))));
        float2 wall=float2(q.x,h);
        float2 proj=lerp(wall,q,step(.6,n.z));
        float3 masonry=surface(proj/3.9,float2(1,1));
        float3 steel=surface((proj+.62*q.y)/2.7,float2(0,0));
        float3 skin=(block.y>=-.1 && h>.14)?masonry:steel;
        c.rgb*=.26+skin*1.64+.17*stain+.1*grit;
        if(h<.14 && h>=0){
            float3 paving=block.y>=-2 || block.y<=-9 || abs(block.x)>9 ? surface(q/3,float2(1,0)):surface(q/5,float2(0,1));
            c.rgb=i.col.rgb*(.18+2.75*paving);
        }
        if(h<.14 && _Indoors<.5){
            float2 rip=p.xy*float2(7,42);
            float rain=noise(rip+float2(0,_StreetTime*.83));
            float pool=smoothstep(.5,.78,stain);
            wet=(.04+pool)*(.12+rain*rain*1.95+step(.94,grit)*.82);
            c.rgb+=float3(.023,.08,.11)*wet;
            float2 cell=p.xy*1.5;
            float phase=frac(_StreetTime*1.35+hash(floor(cell)));
            float radius=length(frac(cell)-.5);
            c.rgb+=.23*pool*(1-phase)*saturate(1-abs(radius-phase*.36)*47);
            if(block.y>-2) c.rgb*=.73+.27*step(.017,min(frac(q.x),frac(q.y)));
        }
    }
    float3 light=float3(.31,.45,.53);
    float3 local=float3(float2(block.x+block.y,block.y-block.x)*.707107,p.z);
    light+=lamp(local,float3(-1.3,.45,-2.2),float3(1,.49,.16),5.1,wet);
    light+=lamp(local,float3(-9.19,1.414,-2.95),float3(.18,.65,1),4,wet);
    if(_Indoors>.5)light=float3(.67,.65,.58)+lamp(local,float3(1,2,-2),float3(1,.56,.2),3,0);
    light+=lamp(p,float3(3.32,1.91,-2.14),float3(1,.475,.112),5.3,wet);
    light+=lamp(p,float3(-3.75,6.15,-2.6),float3(.23,.75,1),3.2,wet);
    light+=lamp(p,float3(6.36,-7.77,-1.85),float3(.15,.94,.77),3.5,wet);
    if(_Mode==1) light=clamp(light,float3(1.04,1.10,1.16),float3(1.55,1.23,1.16));
    // Lift only the dark midtones of the survivor's cap and jacket in rain.
    if(_Mode==1 && _MainTex_TexelSize.z==1920) c.rgb=pow(saturate(c.rgb),.79);
    float3 rgb=c.rgb*light;

    float2 lampDelta=float2(p.x-2.86,(p.y-1.41)*.43+(h-2.53)*.9);
    float glow=exp2(-length(lampDelta)*2.15);
    if(_Mode==0 && p.y>1) rgb+=float3(.86,.38,.052)*glow;
    if(_Mode==0 && h<.14){
        float ribbon=exp2(-abs(p.x-2.92)*1.67)*saturate(1.6-p.y)*exp2(-abs(p.y-1)*.32);
        rgb+=float3(.93,.43,.095)*ribbon*wet;
    }
    if(_MobileCars<.5 && _Mode==0 && h<.14){
        float2 extents=float2(1.65,.78);
        float d1=length(max(abs(block-float2(-4,-5))-extents,0));
        float d2=length(max(abs(block-float2(-4,-5))-extents,0));
        float coverage=1-smoothstep(0,.49,min(d1,d2));
        rgb*=1-.85*coverage;
    }
    if(_Mode==0 && i.col.r>.97)rgb+=i.col.rgb;
    return float4(lerp(rgb,mist,fog),c.a);
 }
 ENDHLSL
 }
}
}

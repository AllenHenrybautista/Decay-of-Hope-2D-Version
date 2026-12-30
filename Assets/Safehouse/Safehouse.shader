Shader "Decay/Safehouse"
{
 Properties {
 [PerRendererData] _MainTex("Artwork",2D)="white"{}
 _Mode("Layer",Float)=0
 }
 SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" }
 Blend SrcAlpha OneMinusSrcAlpha
 Cull Off ZWrite Off
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex;
 float4 _MainTex_TexelSize;
 float _Mode;
 struct v2f {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR;};
 v2f vert(appdata_full v){
 v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord;o.color=v.color;return o;
 }
 float4 frag(v2f i):SV_Target{
 float2 uv=i.uv;
 float t=_Time.y;
 float f=.075*sin(t*8.4)+.04*sin(t*16)+.062*sin(t*3.5+sin(t*5));
 float4 c=tex2D(_MainTex,uv)*i.color;
 // Recolor the neon sign and its halo only on the clinic print in Props.
 if(_Mode==0 && _MainTex_TexelSize.z==1254 && _MainTex_TexelSize.w==1254){
     float2 signUV=uv-float2(.285,.257);
     float halo=1-smoothstep(.038,.06,length(signUV*float2(1,1.23)));
     float reflection=1-smoothstep(.029,.048,abs(uv.x-.28));
     halo=max(halo,reflection*smoothstep(.082,.11,uv.y)*(1-smoothstep(.169,.2,uv.y)));
     float red=saturate((c.r-max(c.g,c.b))*18);
     red*=max(smoothstep(.218,.235,uv.y),smoothstep(-.17,-.03,c.b-c.g));
     c.rgb=lerp(c.rgb,float3(c.g,c.r,lerp(c.b,c.r,.24)),halo*red);
 }
 // The circled medical marker is printed on the map beside the red route.
 if(_Mode==0 && _MainTex_TexelSize.z==1774 && _MainTex_TexelSize.w==887){
     float2 marker=(uv-float2(.223,.427))*float2(2,1);
     float ink=(1-smoothstep(.036,.043,length(marker)))*smoothstep(.48,.76,(c.r-c.g)/max(.001,c.r));
     c.rgb=lerp(c.rgb,float3(c.g,c.r,c.b),ink);
 }
 if(_Mode==1){
 float x=uv.x*170;
 float h=frac(sin(floor(x)*72.451)*42781);
 float y=frac(uv.y*3+t*(.4+h*1.4)+h*14);
 float streak=saturate(1-abs(frac(x)-.5)*9)*pow(y,9);
 return float4(.36,.64,.95,.44*streak*h*smoothstep(0,.16,uv.y)*smoothstep(.05,.34,uv.x));
 }
 if(_Mode==2){
 float2 d=(uv-float2(.5,.40))*float2(1.1,1.7);
 c.rgb+=float3(1,.48,.075)*exp(-dot(d,d)*48)*(.22+f);
 }
 if(_Mode==3){
 float2 d=uv-float2(.628,.39);
 c.rgb+=float3(.2,1,.06)*exp(-dot(d,d)*1100)*pow(saturate(sin(t*3)),8);
 }
 if(_Mode==4)return float4(0,0,0,c.a*.56);
 if(_Mode==5){
 float2 d=uv-.5;
 return float4(1,.39,.035,exp(-dot(d,d)*19)*(.14+f*.45));
 }
 c.rgb*=1+f*smoothstep(.23,.9,uv.x);
 return c;
 }
 ENDCG
 }
 }
}
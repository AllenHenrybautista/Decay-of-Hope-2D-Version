Shader "Decay/Wreck Fire" {
Properties { _Ground("Reflection",Float)=0 }
SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent" }
 Pass {
 ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float _Ground;
 struct V {float4 clip:SV_POSITION;float2 uv:TEXCOORD0;float seed:TEXCOORD1;};
 V vert(float3 pos:POSITION,float2 uv:TEXCOORD0) {
 V o;float3 base=TransformObjectToWorld(float3(0,0,0));
 float3 pt=TransformObjectToWorld(pos);
 if(_Ground<.5){
 float3 up=TransformObjectToWorldDir(float3(0,1,0));
 float3 right=UNITY_MATRIX_V[0].xyz;
 float3 vertical=UNITY_MATRIX_V[1].xyz;
 float tilt=dot(up,vertical);
 pt=base+right*pos.x+lerp(vertical,up,saturate(tilt))*pos.y;
 }
 o.clip=TransformWorldToHClip(pt);o.uv=uv;o.seed=frac(dot(base,float3(.129,.321,.583)))*41;return o;
 }
 float hash(float2 p){float3 a=frac(p.xyx*.1031);a+=dot(a,a.yzx+33.33);return frac((a.x+a.y)*a.z);}
 float noise(float2 p){float2 a=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);}
 float4 frag(V i):SV_Target{
 float t=_Time.y+i.seed;
 float2 u=i.uv;
 float pulse=.84+.1*sin(t*8)+.06*sin(t*19);
 if(_Ground>.5){
 float d=length(u);
 float water=noise(u*float2(22,96)+t*.9);
 float a=saturate(1-d);
 return float4(1,.205,.016,pulse*a*a*(.62+water*.64));
 }
 float2 p=floor(u*float2(108,170))/float2(108,170);
 float y=p.y,x=p.x+.18*y-.04*sin(4*y+t*1.5);
 float2 q=float2(x*4,y*8-t*1.35);
 float n=noise(q)*.55+noise(q*2.3)*.3+noise(q*5.1)*.15;
 float smoke=smoothstep(.0,.33,y)*(1-smoothstep(.50,.98,y))*smoothstep(.05,.65,n-abs(x+.16*y)*(.85-y*.35)+.1);
 float edge=abs(x+.12*(noise(q*1.5)-.5));
 float tongues=noise(float2(x*13+sin(12*y-t*3)*.48,y*5-t*2.1));
 float heat=1.36-3.72*y-edge*2.44+(n-.5)*.73+(tongues-.5)*.91+.068*sin(t*8);
 heat-=.25*smoothstep(.31,.49,y);
 float fire=smoothstep(.02,.15,heat);
 float halo=exp(-6*length(float2(x,y*1.4)));
 float3 col=lerp(float3(.035,.035,.045),float3(.16,.13,.115),n);
 col=lerp(col,float3(1,.19,.009),saturate(halo*2.7));
 float3 hot=lerp(float3(1,.115,.004),float3(1,.61,.042),smoothstep(.1,.65,heat));
 hot=lerp(hot,float3(1,.97,.62),smoothstep(.55,.9,heat));
 float2 e=float2(x*14,y*19-t*3);
 float spark=step(.935,hash(floor(e)))*step(.66,frac(e.x))*step(.54,frac(e.y))*(1-smoothstep(.2,.62,y))*step(abs(x),.59);
 float a=max(max(smoke*.94,halo*pulse),max(fire,spark));
 return float4(lerp(lerp(col,hot,fire),float3(1,.52,.035),spark),a*smoothstep(0,.055,y)*(1-smoothstep(.84,1,abs(p.x))));
 }
 ENDHLSL
 }
}
}
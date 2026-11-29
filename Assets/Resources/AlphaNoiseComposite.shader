// ActiveBlock/BlockCompose/EdgeMask/GlowMask arithmetic adapted from
// https://github.com/Phira-Pro/Phira-Pro/tree/main/prpr/src/core (GPL-3.0).
Shader "Hidden/AlphaNoiseComposite"
{
    Properties {
        _MainTex("Scene",2D)="white" {}
        _Styles("Zone styles",2D)="red" {}
        _TouchHover("Touch hover",2D)="black" {}
        _TouchNoise("Touch noise",2D)="gray" {}
        _Masks("Zone masks",2D)="black" {}
        _DisplaceTex("Displacement",2D)="gray" {}
        _SparkTex("Edge sparks",2D)="black" {}
        _AlphaClipSpace("RenderGraph Quad",Float)=0
        _BlitScaleBias("Blit Scale Bias",Vector)=(1,1,0,0)
        _PlayfieldRect("Playfield Rect",Vector)=(0,0,1,1)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex,_DisplaceTex,_SparkTex,_Masks,_Styles;
        sampler2D _TouchHover,_TouchNoise;
        int _NoiseTouchCount; float4 _NoiseTouches[33];
        float4 _MainTex_TexelSize,_OutputSize;
        float _ZoneTime,_FirstRing,_GlowWeight,_AlphaClipSpace; float4 _BlitScaleBias,_PlayfieldRect;
        struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; };
        v2f vert(appdata_img v) { v2f o; o.vertex=_AlphaClipSpace>.5 ? float4(v.vertex.x*2-1,1-v.vertex.y*2,0,1) : UnityObjectToClipPos(v.vertex); o.uv=_AlphaClipSpace>.5 ? v.texcoord*_BlitScaleBias.xy+_BlitScaleBias.zw : v.texcoord; return o; }
        float2 mirrorUV(float2 uv) { return 1-abs(frac(uv*.5)*2-1); }
        float noise(float2 uv) { return tex2D(_DisplaceTex,mirrorUV(uv)).r; }
        float2 displaced(float2 uv,float speed)
        {
            const float2 d=float2(.70703125,.70703125);
            float t=_ZoneTime/20*speed;
            float a=noise(uv+d*t)-.5;
            float b=noise(uv+float2(-d.y,d.x)*t)-.5;
            return d*a+float2(-d.y,d.x)*b;
        }
        float4 compose(v2f i):SV_Target
        {
            float2 warped=i.uv+displaced(i.uv*float2(2.13,1.02),2.59)*.1;
            return tex2D(_MainTex,warped).rrrr;
        }
        float4 seed(v2f i):SV_Target
        {
            float mask=tex2D(_MainTex,i.uv).r;
            return float4(mask,0,0,mask);
        }
        float4 expand(v2f i):SV_Target
        {
            float4 previous=tex2D(_MainTex,i.uv);
            float maximum=previous.r;
            [unroll] for(int y=-1;y<=1;y++)
            [unroll] for(int x=-1;x<=1;x++)
                maximum=max(maximum,tex2D(_MainTex,i.uv+float2(x,y)*_MainTex_TexelSize.xy).r);
            float delta=maximum-previous.r;
            return float4(maximum,max(previous.g,delta*_FirstRing),previous.b+delta*_GlowWeight,previous.a);
        }
        float3 rgb2hsv(float3 c)
        {
            float4 K=float4(0,-1.0/3,2.0/3,-1);
            float4 p=lerp(float4(c.bg,K.wz),float4(c.gb,K.xy),step(c.b,c.g));
            float4 q=lerp(float4(p.xyw,c.r),float4(c.r,p.yzx),step(p.x,c.r));
            float d=q.x-min(q.w,q.y),e=1e-10;
            return float3(abs(q.z+(q.w-q.y)/(6*d+e)),d/(q.x+e),q.x);
        }
        float3 hsv2rgb(float3 c)
        {
            float3 p=abs(frac(c.xxx+float3(1,2.0/3,1.0/3))*6-3);
            return c.z*lerp(float3(1,1,1),saturate(p-1),c.y);
        }
        float3 overlay(float3 a,float3 b) { return lerp(2*a*b,1-2*(1-a)*(1-b),step(.5,a)); }

        // Touch layer adapted from Phira-Pro's block_touch.rs and block_shader_full.frag.
        float touchMask(float2 uv,float2 baseSize,float aspect)
        {
            uv=(floor(uv*baseSize)+.5)/baseSize;
            float mask=0;
            [loop] for(int k=0;k<_NoiseTouchCount;k++)
            {
                float4 touch=_NoiseTouches[k];
                float2 spriteUV=(uv-touch.xy)*float2(aspect,1)/(touch.w*touch.z)+.5;
                if(all(spriteUV>=0) && all(spriteUV<=1))
                {
                    float4 sprite=tex2D(_TouchHover,spriteUV);
                    mask=round(saturate(sprite.r*sprite.a+mask*(1-sprite.a))*255)/255;
                }
            }
            return mask;
        }

        float touchHash(float2 seed)
        {
            seed+=dot(seed.xyx,seed.yxx+33.33);
            return frac(seed.x*(seed.x+seed.y));
        }

        float2 touchDirection(float tick)
        {
            float seed=frac(tick*.1031);
            return float2(touchHash(float2(seed,.381470025)),touchHash(float2(seed,.93821007)))*2-1;
        }

        float3 touchEffect(float2 uv,float2 baseSize,float3 tint)
        {
            const float2 direction=float2(.70710678,.70710678);
            const float2 perpendicular=float2(-.70710678,.70710678);
            float aspect=_OutputSize.x/_OutputSize.y;
            if(touchMask(uv,baseSize,aspect)<=0) return 0;

            float2 displacementUV=uv*float2(.55,.3);
            float scroll=_ZoneTime/20*2.9;
            float2 first=(floor((displacementUV+direction*scroll)*_OutputSize.xy/8)+.5)*8/_OutputSize.xy;
            float2 second=(floor((displacementUV+perpendicular*scroll)*_OutputSize.xy/8)+.5)*8/_OutputSize.xy;
            float2 warp=(direction*(noise(first)-.5)+perpendicular*(noise(second)-.5))*.08;
            float hover=touchMask(uv+warp,baseSize,aspect);

            float cycle=_ZoneTime*60;
            float tick=floor(cycle);
            float2 drift=lerp(touchDirection(tick),touchDirection(tick+1),smoothstep(0,1,frac(cycle)));
            float2 noiseUV=uv*float2(1.5,1.46)+drift*.03;
            float2 jitter=(tex2D(_TouchNoise,mirrorUV(noiseUV)).rg*2-1)*.11;
            float2 position=(uv*float2(aspect,1)+jitter)/.11;
            float2 cell=floor(position);
            float phase=_ZoneTime*9.3;
            float2 seed=frac((cell+floor(phase))*.1031);
            float2 nextSeed=frac((cell+floor(phase)+1)*.1031);
            float2 from=float2(touchHash(seed),touchHash(frac((cell.yx+floor(phase)+17.17)*.1031)));
            float2 to=float2(touchHash(nextSeed),touchHash(frac((cell.yx+floor(phase)+18.17)*.1031)));
            float2 cellCenter=lerp(from,to,smoothstep(0,1,frac(phase)));
            float pattern=smoothstep(.34,.97,length(frac(position)-cellCenter));
            float3 grain=smoothstep(-.52,1.48,hover)*saturate(pattern*(1+tint));
            float3 glow=smoothstep(0,1,hover)*tint;
            return saturate(overlay(grain,glow))+glow*.5;
        }

        float4 active(v2f i):SV_Target
        {
            float4 scene=tex2D(_MainTex,i.uv);
            if(_AlphaClipSpace>.5 && (i.uv.x<_PlayfieldRect.x || i.uv.y<_PlayfieldRect.y || i.uv.x>_PlayfieldRect.z || i.uv.y>_PlayfieldRect.w)) return scene;
            float4 masks=tex2D(_Masks,i.uv);
            // Native Compose and Edge use positionUV-sampled 1/8 and 1/4 camera
            // pixels respectively; only Glow interpolates at full resolution.
            float2 baseSize=max(1,floor(_OutputSize.xy/8));
            float2 effectSize=baseSize*2;
            float fill=tex2D(_Masks,(floor(i.uv*baseSize)+.5)/baseSize).a;
            float edge=tex2D(_Masks,(floor(i.uv*effectSize)+.5)/effectSize).g;
            float glow=masks.b;
            if(fill+edge+glow<.0001) return scene;
            float2 styleUV=i.uv+displaced(i.uv*float2(2.13,1.02),2.59)*.1;
            float4 style=tex2D(_Styles,styleUV);
            float2 d=float2(.70703125,.70703125);
            float t=_ZoneTime/20*1.5;
            float2 ua=i.uv*float2(.8,.3)+d*t;
            float2 ub=i.uv*float2(.8,.3)+float2(-d.y,d.x)*t;
            // Native scene/displacement pixel scale: six full-resolution pixels.
            ua=(floor(ua*_OutputSize.xy/6)+.5)*6/_OutputSize.xy;
            ub=(floor(ub*_OutputSize.xy/6)+.5)*6/_OutputSize.xy;
            float a=noise(ua),b=noise(ub),average=(a+b)*.5;
            float2 offset=d*(a-.5)+float2(-d.y,d.x)*(b-.5);
            float2 sceneUV=(floor(i.uv*_OutputSize.xy/6)+.5)*6/_OutputSize.xy+offset*.15;
            float2 sceneSize=max(1,floor(_OutputSize.xy/3));
            sceneUV=(floor(saturate(sceneUV)*sceneSize)+.5)/sceneSize;
            float3 background=tex2D(_MainTex,_AlphaClipSpace>.5 ? clamp(sceneUV,_PlayfieldRect.xy,_PlayfieldRect.zw) : sceneUV).rgb;
            float spark=tex2D(_SparkTex,frac(i.uv*float2(3,1.2)+offset*2.39)).r;
            // Native SparkTint is red with a small animated hue component.
            float3 sparkColor=spark*lerp(style.rgb,1,.28490567)*average*5.69;
            float3 hsv=rgb2hsv(background)+sparkColor*.2;
            float3 mixed=saturate(overlay(hsv2rgb(hsv),sparkColor));
            float3 tint=lerp(.23549296,.7132075,style.rgb)-average*.411;
            float3 region=lerp(tint,mixed,.667)*fill;
            float effectiveGlow=(1-fill-edge)*glow;
            region+=lerp(style.rgb,1,.33018857)*edge*.8;
            region+=lerp(style.rgb,1,.17924517)*effectiveGlow*.8;
            float alpha=fill*.667+edge*.8+effectiveGlow*.8;
            float3 result=region*style.a+scene.rgb*(1-alpha*style.a);
            [branch] if(_NoiseTouchCount>0 && fill>0)
            {
                float3 tint=saturate((style.rgb-84.0/255.0)/(1-84.0/255.0));
                result+=touchEffect(i.uv,baseSize,tint)*fill*style.a;
            }
            return float4(result,scene.a);
        }
        ENDCG
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment compose
            #pragma target 3.0
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment seed
            #pragma target 3.0
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment expand
            #pragma target 3.0
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment active
            #pragma target 3.0
        ENDCG }
    }
}

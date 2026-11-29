Shader "Hidden/AlphaVignette"
{
    SubShader { Pass {
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask RGB
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #include "UnityCG.cginc"
        float4 _Field; float _Aspect,_Strength,_Gradient;
        struct Output { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
        Output vert(uint id:SV_VertexID) {
            Output o; float2 uv=float2((id<<1)&2,id&2);
            o.position=float4(uv*2-1,0,1); o.uv=uv;
            #if UNITY_UV_STARTS_AT_TOP
            o.uv.y=1-o.uv.y;
            #endif
            return o;
        }
        float4 frag(Output i):SV_Target {
            if(any(i.uv<_Field.xy)||any(i.uv>_Field.zw)) return 0;
            float2 size=max(.0001,_Field.zw-_Field.xy);
            float2 positionUV=(i.uv-_Field.xy)/size-.5;
            positionUV.x*=_Aspect*size.x/size.y;
            float radius=lerp(.72,0,_Strength);
            float visible=1-smoothstep(radius-.025,radius,length(positionUV));
            if(_Gradient>.5) visible=(1-smoothstep(radius,radius+.18,length(positionUV)))*(1-smoothstep(.95,1,_Strength));
            return float4(0,0,0,1-visible);
        }
        ENDHLSL
    } }
}

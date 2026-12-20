Shader "Skyrelay/DistantRain" {
SubShader {
    Tags { "Queue"="Transparent-19" "RenderType"="Transparent" "DisableBatching"="True" }
    Pass {
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_instancing
        #include "UnityCG.cginc"
        struct Input {
            float4 vertex:POSITION;
            float2 uv:TEXCOORD0;
            float4 motion:TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Output {
            float4 vertex:SV_POSITION;
            half2 uv:TEXCOORD0;
            half fade:TEXCOORD1;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        float _Clock;
        float4 _Mist;
        Output vert(Input v) {
            Output o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float t=frac(v.motion.x+_Clock*v.motion.y);
            float3 pos=v.vertex.xyz+float3(2.8,-18,0)*t;
            o.vertex=UnityObjectToClipPos(pos);
            o.uv=v.uv;
            o.fade=saturate(min(t,1-t)*5);
            return o;
        }
        half4 frag(Output i):SV_Target {
            half a=saturate(1-dot(i.uv,i.uv));
            return half4(_Mist.rgb,_Mist.a*i.fade*a*a);
        }
        ENDHLSL
    }
}
}

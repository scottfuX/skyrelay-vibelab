Shader "Skyrelay/Cloudbank" {
Properties { _Mask ("Cloud", 2D) = "white" {} }
SubShader {
    Tags { "Queue"="Transparent-20" "RenderType"="Transparent" }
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
            half4 tint:COLOR;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        sampler2D _Mask;
        float _Clock;
        half4 _Mist;
        Output vert(Input v) {
            Output o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float phase=v.motion.x+_Clock*v.motion.y;
            o.uv=v.uv;
            o.tint=_Mist;
            v.vertex.x+=sin(phase)*v.motion.z;
            v.vertex.y+=.13*sin(phase*1.3);
            v.vertex.z+=.54*cos(phase);
            o.tint.rgb*=.81+.34*v.uv.y;
            if(v.motion.x>15) o.uv.x=-o.uv.x;
            o.tint.a*=v.motion.w*(.59+.062*cos(phase*2));
            o.vertex=UnityObjectToClipPos(v.vertex);
            return o;
        }
        half4 frag(Output i):SV_Target {
            half a=tex2D(_Mask,i.uv*.5+.5).r;
            return half4(i.tint.rgb,i.tint.a*a);
        }
        ENDHLSL
    }
}
}

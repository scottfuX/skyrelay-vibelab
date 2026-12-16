Shader "Skyrelay/Course" {
SubShader {
    Tags { "Queue"="Transparent+5" "RenderType"="Transparent" }
    Pass {
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        HLSLPROGRAM
        #pragma target 3.0
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_instancing
        #include "UnityCG.cginc"
        struct Input {
            float4 vertex:POSITION;
            float2 uv:TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Output {
            float4 vertex:SV_POSITION;
            float2 uv:TEXCOORD0;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        float _Clock, _Marks;
        half3 _Dye;

        Output vert(Input v) {
            Output o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.vertex = UnityObjectToClipPos(v.vertex);
            o.uv = v.uv;
            return o;
        }
        half4 frag(Output i):SV_Target {
            float across = i.uv.y * 2 - 1;
            float aa = max(.018, fwidth(across)*.58);
            float y = abs(across);
            float u = i.uv.x;
            float shape, shine, opacity;
            if (_Marks > 0) {
                // One continuous thread, with feathered chevrons moving towards the target.
                float phase = u*_Marks - _Clock*.86;
                float chevron = abs(frac(phase + y*.075 + .5)-.5);
                float arrow = max((chevron-.031)*9, y-.76);
                shape = min(y-.155, arrow);
                shine = .28 + .62*saturate(1-chevron*6);
                opacity = smoothstep(0,.055,min(u,1-u));
            } else {
                // Four compass points separate the selection ring from the solid ownership ring.
                float arc = abs(frac(u*4 + .5)-.5);
                shape = min(max(y-.19, (.106-arc)*8), y+arc*10-.73);
                shine = .45 + .33*cos(u*25.13274 - _Clock*2.4);
                opacity = .95;
            }
            half face = 1-smoothstep(-aa,aa,shape);
            half edge = 1-smoothstep(.079-aa,.079+aa,shape);
            half glow = .25*saturate(1-y*1.15);
            half3 tint = lerp(_Dye, half3(1,1,.87), shine*saturate(.48-2.5*shape));
            half3 rgb = lerp(_Dye,half3(.012,.055,.11),edge*.88);
            return half4(lerp(rgb,tint,face),opacity*max(glow,edge));
        }
        ENDHLSL
    }
}
}

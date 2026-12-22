Shader "Skyrelay/Skyline" {
SubShader {
    Tags { "Queue"="Transparent-25" "RenderType"="Transparent" }
    Pass {
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_instancing
        #include "UnityCG.cginc"
        struct Input {
            float4 position:POSITION;
            float4 motion:TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Output {
            float4 position:SV_POSITION;
            half4 color:COLOR;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        float4 _Flight;
        Output vert(Input v) {
            Output o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float t=_Flight.x;
            float4 m=v.motion;
            if (m.x<.5) {
                float u=frac((t+3)/39)*39;
                v.position.x+=u*2.6-29;
                v.position.y+=.84*sin(u*.56)+m.z*(.47+sin(t*6.2+m.y));
                o.color=half4(.016,.065,.11,.89*_Flight.y*saturate(min(u,25-u)));
            } else if (m.x<1.5) {
                o.color=half4(1,.53,.155,m.w*_Flight.z*(.73+.24*sin(m.y+t*.88)));
            } else {
                float u=frac((t+16)/21)*21;
                v.position.xy+=float2(14,-.65)+float2(-6,-2.06)*u;
                o.color=half4(.62,.87,1,.86*_Flight.z*m.w*smoothstep(0,.55,u)*(1-smoothstep(1.42,2.25,u)));
            }
            o.position=UnityObjectToClipPos(v.position);
            return o;
        }
        half4 frag(Output i):SV_Target { return i.color; }
        ENDHLSL
    }
}
}

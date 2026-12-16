Shader "Skyrelay/Wisp" {
SubShader {
    Tags { "Queue"="Transparent" "RenderType"="Transparent" }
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
            half4 color:COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Output {
            float4 vertex:SV_POSITION;
            half4 color:COLOR;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Output vert(Input v) {
            Output o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.vertex=UnityObjectToClipPos(v.vertex);
            o.color=v.color;
            return o;
        }
        half4 frag(Output i):SV_Target { return i.color; }
        ENDHLSL
    }
}
}

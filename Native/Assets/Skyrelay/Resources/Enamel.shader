Shader "Skyrelay/Enamel" {
SubShader {
    Tags { "RenderType"="Opaque" }
    Pass {
        Cull Off
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_instancing
        #include "UnityCG.cginc"
        struct Input {
            float4 vertex:POSITION;
            float3 normal:NORMAL;
            float4 color:COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Output {
            float4 vertex:SV_POSITION;
            half3 color:COLOR;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        float3 _Sun, _Fill;
        float _Swim;
        Output vert(Input v) {
            Output o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 n=UnityObjectToWorldNormal(v.normal);
            half diffuse=saturate(dot(n,normalize(float3(-8,12,-5))));
            half3 light=lerp(half3(.43,.27,.32),_Fill,n.y*.5+.5)+diffuse*_Sun;
            v.vertex.y+=_Swim*smoothstep(.55,5.75,-v.vertex.x)*sin(_Time.y*1.75+v.vertex.x*.63);
            o.vertex=UnityObjectToClipPos(v.vertex);
            o.color=lerp(v.color.rgb*light,half3(.31,.66,.93),.28*_Swim);
            return o;
        }
        half4 frag(Output i):SV_Target { return half4(i.color,1); }
        ENDHLSL
    }
}
}

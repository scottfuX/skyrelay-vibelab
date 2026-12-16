Shader "Skyrelay/Deck" {
Properties { _MainTex("Atlas", 2D) = "white" {} }
SubShader {
    Tags { "Queue"="Transparent+20" "RenderType"="Transparent" }
    Pass {
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        HLSLPROGRAM
        #pragma target 3.0
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_instancing
        #pragma multi_compile_local _ LETTERING
        #include "UnityCG.cginc"
        struct Input {
            float4 vertex:POSITION;
            float2 uv:TEXCOORD0;
            half4 color:COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Output {
            float4 vertex:SV_POSITION;
            float2 uv:TEXCOORD0;
            half4 color:COLOR;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        Output vert(Input v) {
            Output o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.vertex = UnityObjectToClipPos(v.vertex);
            o.uv = v.uv;
            o.color = v.color;
            return o;
        }
        half4 frag(Output i):SV_Target {
            half4 texel = tex2D(_MainTex, i.uv);
            #if LETTERING
                // Distance is encoded at 25/255 per atlas texel. Keep edges one display pixel wide.
                float2 pixel = fwidth(i.uv) * _MainTex_TexelSize.zw;
                float smoothing = max(.012, .049 * max(pixel.x, pixel.y));
                half face = smoothstep(.482-smoothing, .482+smoothing, texel.r);
                half shade = tex2D(_MainTex, i.uv + float2(0, _MainTex_TexelSize.y*1.55)).r;
                half under = .43*saturate(i.color.r*3)*smoothstep(.42-smoothing, .52+smoothing, shade);
                half a = face + under*(1-face);
                return half4(i.color.rgb * face/max(a,.001), a);
            #else
                return texel;
            #endif
        }
        ENDHLSL
    }
}
}

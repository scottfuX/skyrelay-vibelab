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
        float3 _Sun, _Fill, _Dye;
        float _Swim, _Flutter, _Breeze;
        Output vert(Input v) {
            Output o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 n=UnityObjectToWorldNormal(v.normal);
            half diffuse=saturate(dot(n,normalize(float3(-8,12,-5))));
            half3 light=lerp(half3(.24,.22,.32),_Fill,n.y*.5+.5)+diffuse*_Sun;
            v.vertex.y+=_Swim*smoothstep(.55,5.75,-v.vertex.x)*sin(_Breeze*1.75+v.vertex.x*.63);
            v.vertex.z+=_Flutter*max(v.vertex.x,0)*.24*sin(_Breeze*4.6-v.vertex.x*10);
            o.vertex=UnityObjectToClipPos(v.vertex);
            half3 enamel = v.color.r > 1.5 ? _Dye * (v.color.r > 2.5 ? .38 : 1) : v.color.rgb;
            // Jade ground cover, warm sunlit faces and a cool bounce on shaded stone.
            half grass = saturate((enamel.g - max(enamel.r,enamel.b)) * 5);
            enamel = lerp(enamel, half3(.025,.3,.197) + .26*enamel, grass*.74);
            half3 glaze = enamel*light + half3(.013,.022,.039)*(1-diffuse);
            half glint = saturate(dot(n,normalize(float3(-.23,.86,-.47))));
            glaze += .105*pow(glint,18)*half3(1,.87,.62);
            o.color=lerp(glaze,half3(.31,.66,.93),.28*_Swim);
            return o;
        }
        half4 frag(Output i):SV_Target { return half4(i.color,1); }
        ENDHLSL
    }
}
}

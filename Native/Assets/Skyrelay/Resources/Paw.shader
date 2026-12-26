Shader "Skyrelay/Paw" {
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
            float3 coat:TEXCOORD0;
            half4 color:COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Output {
            float4 position:SV_POSITION;
            half3 normal:TEXCOORD0;
            half3 view:TEXCOORD1;
            half3 coat:TEXCOORD2;
            half4 color:COLOR;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Output vert(Input v) {
            Output o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.position=UnityObjectToClipPos(v.vertex);
            o.normal=UnityObjectToWorldNormal(v.normal);
            o.view=normalize(WorldSpaceViewDir(v.vertex));
            o.color=v.color;
            o.coat=v.coat;
            return o;
        }
        half4 frag(Output i):SV_Target {
            half3 n=normalize(i.normal), eye=normalize(i.view);
            half3 key=normalize(half3(-.46,.75,-.5));
            half diffuse=saturate(.52+.48*dot(n,key));
            half edge=1-saturate(dot(n,eye));
            half3 fill=lerp(half3(.38,.30,.37),half3(1,.98,.95),diffuse);
            half3 velvet=half3(.16,.125,.09)*edge*edge;
            half glint=pow(saturate(dot(n,normalize(key+eye))),22);
            // Two soft ginger patches tucked into the outside of the heel.
            half3 a=(i.coat-half3(35,-12,8))*half3(.055,.066,.073);
            half3 b=(i.coat-half3(25,-22,10))*half3(.106,.129,.103);
            half patch=1-smoothstep(.79,1.15,min(dot(a,a),dot(b,b)));
            half3 fur=i.color.rgb*(1-patch*half3(.015,.29,.48));
            return half4(fur*fill+velvet+glint*(.014+.062*i.color.a),1);
        }
        ENDHLSL
    }
}
}

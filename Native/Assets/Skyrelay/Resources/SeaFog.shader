Shader "Skyrelay/SeaFog" {
SubShader {
    Tags { "Queue"="Transparent-8" "RenderType"="Transparent" }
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
            half4 field:COLOR;
            half2 relief:TEXCOORD0;
            half2 state:TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Output {
            float4 vertex:SV_POSITION;
            half4 tint:COLOR;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        float4 _Tide;
        Output vert(Input v) {
            Output o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float2 p=v.vertex.xz;
            half swell=sin(1.7*p.x+.67*p.y-_Tide.x*.55);
            half curl=cos(2.48*p.y-1.22*p.x+_Tide.x*.71);
            half crest=.52*swell+.28*curl+.2*sin(dot(p,float2(3.87,2.61))-_Tide.x*.47);
            half shore=lerp(v.field.r,v.field.g,_Tide.z);
            half bank=shore+.133*crest*saturate(shore*4);
            half state=lerp(v.state.x,v.state.y,_Tide.z);
            half mound=saturate(state)*v.relief.x;
            half known=saturate(-state)*v.relief.x;
            half fog=smoothstep(.05,.91,bank);
            half rim=4*fog*(1-fog);
            half height=.51*v.field.a+.49*(crest*.5+.5);
            v.vertex.y+=.14*crest+.12*fog+.13*rim+.37*mound-.21*known;
            half3 deep=lerp(half3(.16,.31,.48),half3(.019,.043,.112),_Tide.y);
            half3 foam=lerp(half3(.67,.80,.86),half3(.13,.235,.39),_Tide.y);
            half3 mist=lerp(deep,foam,saturate(.06+.51*height+.29*rim));
            mist=lerp(mist,foam*(.97+.49*v.relief.y),mound*.74);
            mist+=rim*_Tide.w*half3(.086,.057,.12);
            o.tint=half4(mist,saturate(fog*v.field.b*(.74+.12*height-.47*known)+.26*mound));
            o.vertex=UnityObjectToClipPos(v.vertex);
            return o;
        }
        half4 frag(Output i):SV_Target { return i.tint; }
        ENDHLSL
    }
}
}

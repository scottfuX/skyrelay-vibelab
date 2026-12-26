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
                float rank=floor((m.y+1)*.5);
                float side=frac(.5*m.y)*4-1;
                float phase=t*.29-1.08-rank*.075;
                float glide=smoothstep(-.6,.12,sin(t*1.58+m.y*.45));
                float3 p=v.position.xyz;
                p.y+=m.z*(glide*sin(t*8.3+m.y*1.91)+.16);
                float yaw=atan2(-5*sin(phase),12*cos(phase));
                float bank=.52*sin(phase)+.14*sin(t*1.7+m.y);
                p.yz=float2(p.y*cos(bank)-p.z*sin(bank),p.y*sin(bank)+p.z*cos(bank));
                p.xz=float2(p.x*cos(yaw)-p.z*sin(yaw),p.x*sin(yaw)+p.z*cos(yaw));
                v.position.xyz=p+float3(12*sin(phase),-2+.83*cos(phase*2)+side*rank*.34+.28*sin(t*2+m.y),
                    21+5*cos(phase)+side*rank*.63);
                o.color=half4(lerp(half3(.014,.045,.096),half3(.48,.74,.91),_Flight.z),.94);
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

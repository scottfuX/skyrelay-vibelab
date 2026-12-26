Shader "Skyrelay/Horizon" {
Properties {
    _MainTex ("Chapter", 2D) = "white" {}
    _Midnight ("Night", 2D) = "white" {}
}
SubShader {
    Tags { "Queue"="Geometry+490" "RenderType"="Opaque" }
    Pass {
        ZWrite Off
        HLSLPROGRAM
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
            half3 direction:TEXCOORD1;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        sampler2D _MainTex, _Midnight;
        half3 _Tint;
        half _Blend;
        half3 _Weather;
        float3 _Centre;
        Output vert(Input v) {
            Output o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            // Rotate each view ray into eye space, dropping translation (including eye offsets).
            // Keep each eye's own asymmetric projection. Geometry in front still wins depth.
            float3 ray=mul(unity_ObjectToWorld,v.vertex).xyz-_Centre;
            float3 dir=mul((float3x3)UNITY_MATRIX_V,ray);
            o.vertex=mul(UNITY_MATRIX_P,float4(dir,1));
            #if defined(UNITY_REVERSED_Z)
                o.vertex.z=0;
            #else
                o.vertex.z=o.vertex.w;
            #endif
            o.direction=ray;
            o.uv=v.uv;
            return o;
        }
        half4 frag(Output i):SV_Target {
            half3 c=tex2D(_MainTex,i.uv).rgb;
            if (_Blend>0) c=lerp(c,tex2D(_Midnight,i.uv).rgb,_Blend);
            half3 p=normalize(i.direction);
            // Keep the lower bowl quiet behind the table. Retain the skyline and weather.
            half low=1-smoothstep(-.71,-.06,p.y);
            c=lerp(c,half3(.27,.47,.67),.33*low);
            half sun=saturate(dot(p,half3(.587,-.004,.809)));
            half rays=.5+.5*cos(24*p.x+15*p.y-11*p.z);
            c+=_Weather.x*half3(.45,.245,.062)*pow(sun,12)*(.47+.53*rays*rays);
            c=lerp(c,c*.48+half3(.055,.095,.158),_Weather.y);
            if(_Weather.z>0) {
                // Broad, low-contrast sunshower bow in the same direction for both eyes.
                half r=length(p.xy-half2(-.57,-.54));
                half3 bands=saturate(1-abs(r-half3(.568,.55,.532))*51);
                c+=.38*_Weather.z*bands*saturate(p.z*4)*smoothstep(-.39,-.12,p.y);
            }
            return half4(c*_Tint,1);
        }
        ENDHLSL
    }
}
}

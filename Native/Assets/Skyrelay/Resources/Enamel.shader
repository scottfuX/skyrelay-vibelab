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
        float4 _Depth, _Haze;
        float3 _Weather;
        float4x4 _Board;
        float _Gust, _Relic, _ActiveSite;
        float _Night, _Lamps, _Swim, _Flutter, _Breeze, _Stride;
        Output vert(Input v) {
            Output o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 n=UnityObjectToWorldNormal(v.normal);
            half diffuse=saturate(dot(n,normalize(float3(-8,12,-5))));
            half3 light=lerp(half3(.24,.22,.32),_Fill,n.y*.5+.5)+diffuse*_Sun;
            light=lerp(light,light*half3(.19,.32,.56),_Night*saturate(-n.y));
            if (_Swim>0) {
                float tail=smoothstep(.55,5.75,-v.vertex.x);
                float fin=smoothstep(1.13,3.4,abs(v.vertex.z))*step(-2.,v.vertex.x);
                float wave=_Breeze*1.85+v.vertex.x*.63;
                v.vertex.y+=_Swim*(1.45*tail*sin(wave)+fin*sin(_Breeze*1.53-abs(v.vertex.z)*.46));
                v.vertex.x+=_Swim*fin*.35*cos(_Breeze*1.53);
                v.vertex.z+=_Swim*tail*.38*cos(wave);
            }
            v.vertex.z+=_Flutter*max(v.vertex.x,0)*.24*sin(_Breeze*4.6-v.vertex.x*10);
            float run=step(.001,_Stride);
            float gait=sin(_Breeze*16.0+_Stride);
            float boot=run*smoothstep(.095,.045,v.vertex.y);
            float side=v.vertex.x<0?-1:1;
            v.vertex.z+=boot*side*gait*.068;
            v.vertex.y+=boot*max(0,side*gait)*.036;
            v.vertex.y+=run*smoothstep(.155,.28,abs(v.vertex.x))*gait*.045;
            v.vertex.y+=run*smoothstep(.08,.24,v.vertex.z)*step(.06,v.vertex.y)*sin(_Breeze*14.0+_Stride-v.vertex.z*9.0)*.028;
            if(v.color.a < 0 && _Relic < .5) {
                float pennant=step(v.color.a,-1.5);
                float flex=sin(_Breeze*(1.53+pennant*(1.4+_Gust*1.65))+v.vertex.z*3.4);
                v.vertex.z+=lerp(.018,pennant*(.09+.11*_Gust)*saturate((-v.vertex.x-.84)*3),pennant)*flex;
            }
            o.vertex=UnityObjectToClipPos(v.vertex);
            half3 enamel = v.color.r > 1.5 ? _Dye * (v.color.r > 2.5 ? .38 : 1) : v.color.rgb;
            // Jade ground cover, warm sunlit faces and a cool bounce on shaded stone.
            half grass = saturate((enamel.g - max(enamel.r,enamel.b)) * 5);
            enamel = lerp(enamel, half3(.025,.3,.197) + .26*enamel, grass*.46);
            float3 world=mul(unity_ObjectToWorld,v.vertex).xyz;
            float3 board=mul(_Board,float4(world,1)).xyz;
            half shadow=smoothstep(-.68,.83,sin(board.x*.72+board.z*.46-_Breeze*.69));
            light+=_Weather.x*diffuse*half3(.14,.056,.005);
            light*=1-(_Weather.y*(.10+.47*shadow)+_Weather.z*.17+(.19*_Weather.x+.22*_Night)*shadow)*half3(1,.89,.58);
            half3 glaze = enamel*light + half3(.013,.022,.039)*(1-diffuse)*(1-.67*_Night);
            half glint = saturate(dot(n,normalize(float3(-.23,.86,-.47))));
            glaze += .068*pow(glint,18)*lerp(half3(1,.87,.62),half3(.11,.25,.51),_Night);
            // Preserve faction stripes under moonlight, without brightening entire roofs.
            glaze+=_Night*step(1.5,v.color.r)*enamel*half3(.32,.22,.12);
            half3 lamp=v.color.a>.88 ? half3(.98,.48,.094) :
                v.color.a>.58 ? half3(.91,.166,.019)*(.85+.12*sin(_Breeze*3.1)) :
                v.color.a>.31 ? half3(.04,.51,.68) : half3(1,.55,.14);
            glaze=lerp(glaze,lamp,saturate((_Lamps+.32*_ActiveSite)*v.color.a));
            half edge=saturate(.58*n.z+.31*n.x+.18*n.y);
            glaze+=edge*half3(.019,.041,.074)*(.22+.78*_Night);
            glaze+=_Night*(1-.81*_Swim)*saturate(n.y+.27)*half3(.011,.023,.038);
            if (_Relic>.5) {
                half3 shale=lerp(half3(.056,.141,.199),half3(.012,.027,.081),_Night);
                glaze=shale*(.73+.72*diffuse+.15*n.y);
            }
            float depth=distance(_WorldSpaceCameraPos,world)*_Depth.x-_Depth.y;
            glaze=lerp(glaze,_Haze.rgb,smoothstep(-1,6,depth)*_Depth.z);
            o.color=lerp(glaze,half3(.31,.66,.93),.28*_Swim)*(1-.72*_Swim*_Night);
            return o;
        }
        half4 frag(Output i):SV_Target { return half4(i.color,1); }
        ENDHLSL
    }
}
}

Shader "CardGame/WhiteTide/Interior"
{
    Properties
    {
        _MainTex ("Room painting", 2D) = "white" {}
        _NoiseTex ("Mist", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Foot, _Grade, _Weather, _Hearth;
            CBUFFER_END

            struct Vertex { float3 p : POSITION; float2 uv : TEXCOORD0; };
            struct Varying { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };

            Varying Vert(Vertex v)
            {
                Varying o;
                float3 w = TransformObjectToWorld(v.p);
                o.world = w.xy;
                o.pos = TransformWorldToHClip(w);
                o.uv = v.uv;
                return o;
            }

            float bell(float2 p, float k) { return exp2(-dot(p,p)*k); }
            float noise(float2 p) { return SAMPLE_TEXTURE2D(_NoiseTex,sampler_NoiseTex,p).r; }

            half4 Frag(Varying i) : SV_Target
            {
                float2 p = i.world;
                float2 uv = i.uv;
                float t = _Weather.x;
                float court = _Weather.y;
                float frozen = _Weather.z;
                float settle = _Weather.w;
                float2 drift = float2(t*.021,-t*.003);
                float haze = noise(p*float2(.00089,.0034) + drift);
                float beamX = (p.x - _Grade.w + (540-p.y)*.31);
                float streaks = noise(float2(beamX*.002-t*.002,t*.011));
                float shafts = bell(float2(beamX,p.y-397)/float2(315,440),1.13);
                float edge = dot((uv-.5)*1.66,(uv-.5)*1.66);
                float3 moon = float3(.165,.615,.94);

                float3 col = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
                col *= _Grade.xyz * (1-.36*smoothstep(.26,1.23,edge));
                // Keep the snow-lit windows cool. Flame and window warmth are painted separately.
                float luma = dot(col,float3(.37,.52,.11));
                float steel = saturate((col.b-col.r)*4+.15);
                col += moon*(.029+luma*.13)*steel*shafts*(.26+streaks*1.4);
                col += moon*.008*haze*haze*(.28+court)*(1-frozen);

                float2 h = p - _Hearth.xy;
                float hot = bell(h/float2(225,178),1.72)*_Hearth.z;
                float glimmer = 1+.046*sin(t*5.4)+.026*cos(t*8.21);
                float pulse = lerp(glimmer,1,frozen);
                float3 amber = float3(1,.301,.044);
                col += amber*(.05+luma*.66)*hot*pulse;
                col += float3(.16,.066,.013)*bell((h+float2(0,162))/float2(188,77),1.3)*court*_Hearth.z;
                col += amber*.041*settle*bell((p-_Hearth.xy)/float2(530,306),1.6);

                // Same lantern, board contact and cast shadow as the dock, projected onto this floor.
                float hand = bell((p-_Foot.xy)/float2(126,70),1.55);
                float contact = bell((p-_Foot.zw)/float2(56,13),1.7);
                float cast = bell((p-_Foot.zw+float2(16,12))/float2(100,30),2);
                float ground = dot(col,float3(1.85,.91,.26))+.042;
                col += ground*float3(2.92,1.03,.216)*hand*.55*glimmer;
                col *= (1-.97*contact)*(1-.53*cast);
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}

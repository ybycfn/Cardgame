Shader "CardGame/WhiteTide/Ink"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Lamp;
                float4 _Mood;
            CBUFFER_END
            struct In { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            struct Out { float4 p: SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; float3 objectPos : TEXCOORD2; half4 c : COLOR; };
            Out Vert(In v)
            {
                Out o;
                o.objectPos=v.p.xyz;
                o.w = TransformObjectToWorld(v.p.xyz);
                o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(v.n);
                o.c = v.c;
                return o;
            }
            half4 Frag(Out i) : SV_Target
            {
                float3 n = normalize(i.n + .00001);
                n *= n.z > .001 ? -1.0 : 1.0;
                float top = saturate(dot(n,normalize(float3(.32,.95,-.34))));
                float rim = pow(1-saturate(-n.z),3)*(.15+.85*top);
                float3 toLamp = _Lamp.xyz-i.w;
                float fire = saturate(dot(n,normalize(toLamp))*.8+.36) * 2.6 / (1 + dot(toLamp,toLamp)*.0010);
                float2 p = floor(i.objectPos.xy*.82 + i.objectPos.zy*float2(.51,.09));
                float grain = frac(52.982*frac(dot(p,float2(.06711,.00584))))-.5;
                float3 c = i.c.rgb*(1+.41*grain);
                c *= float3(.35,.48,.64)+top*float3(.62,.79,1.0);
                c += rim * float3(.18,.41,.63) * (.82+.3*grain);
                c += (i.c.rgb*2 + .06) * float3(1,.39,.075) * fire * _Lamp.w;
                c += (1-i.c.a)*float3(1.5,.54,.053)*_Lamp.w;
                c *= (1 - .18*_Mood.x)*(.94+grain*.07);
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}

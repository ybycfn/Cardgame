Shader "CardGame/WhiteTide/Celestial"
{
    Properties
    {
        _NoiseTex ("Celestial current", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Flight;
            CBUFFER_END
            struct In {float4 p:POSITION; float3 n:NORMAL; float3 uv:TEXCOORD0;};
            struct Out {float4 p:SV_POSITION; float3 n:TEXCOORD0; float3 uv:TEXCOORD1;};
            Out Vert(In v)
            {
                Out o;
                o.p=TransformObjectToHClip(v.p.xyz);
                o.n=TransformObjectToWorldNormal(v.n);
                o.uv=v.uv;
                return o;
            }
            float N(float2 uv){ return SAMPLE_TEXTURE2D(_NoiseTex,sampler_NoiseTex,uv).r; }
            float brush(float f, float k) { return 1-smoothstep(k,k+max(.0001,fwidth(f)),abs(f)); }
            half4 Frag(Out i):SV_Target
            {
                float3 n=normalize(i.n+.00001);
                n *= n.z>0?-1:1;
                float u=i.uv.x,v=i.uv.y;
                float t=_Flight.x;
                float2 q=float2(u,v*.18)+float2(t*.014,0);
                float mist=N(q*.93)*.6+.4*N(q*2.6);
                float pigment=N(q*21);
                float rim=pow(1-saturate(-n.z),2.5);
                float3 gold=float3(1.42,.777,.244);
                float3 cyan=float3(.141,.824,1.15);
                float3 c=lerp(float3(.007,.044,.094),float3(.028,.263,.343),mist*mist);
                if(i.uv.z<.5)
                {
                    float side=v+.13*sin(u*9)-.17*sin(u*19+.8);
                    float jaw=-.06-.13*sin(u*19)-u*.37;
                    float boundary=lerp(jaw,side-v-.46,smoothstep(.18,.47,u));
                    float under=1-smoothstep(boundary-.02,boundary+.015,v);
                    float throat=(v-boundary-.18*u)*48+u*8.5;
                    float ribs=smoothstep(-.74,.96,cos(throat));
                    float3 belly=lerp(float3(.045,.223,.304),float3(.39,.81,.8),.69*ribs+.29*mist);
                    c=lerp(c,belly,under*(1-smoothstep(.41,.77,u)));
                    c+=float3(.035,.173,.252)*smoothstep(.28,.96,v);
                    // Gilded jaw, tapering ribbons and rice-grain stars fixed to the skin.
                    c+=gold*brush(v-boundary,.006)*.82*(1-smoothstep(.17,.34,u));
                    float arc=v-.32*cos(u*18+.08)-.06*sin(u*51)+.12;
                    float inlay=brush(arc,.008)+.47*brush(arc-.092,.003);
                    float arc2=v-.39*sin(u*12.5+.2)+.114*sin(u*35);
                    inlay+=brush(arc2,.005)*.59;
                    c+=inlay*gold*.8*smoothstep(.18,.32,u)*(1-smoothstep(.8,1,u));
                    float pin=N(float2(u*2.71,v*.843));
                    c+=gold*smoothstep(.85,.991,pin)*(.66+.33*sin(6*t+u*154));
                    c+=cyan*pow(saturate(mist-.27),3)*1.6;
                }
                else
                {
                    float pleat=sin((v+sin(u*6)*.013)*42);
                    c=lerp(c,cyan*.46,u*u);
                    c+=gold*(brush(v,.023)+brush(1-v,.018)+brush(1-u,.013))*.95;
                    c+=cyan*smoothstep(.36,.98,pleat)*.17*u;
                    c+=gold*(1-smoothstep(0,.12,abs(v-.22)))*.22;
                }
                c*=.89+.22*pigment;
                c+=float3(.24,.92,1)*rim;
                c+=gold*pow(saturate(n.y*.93+n.x*.28),9)*.52;
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}

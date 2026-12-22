Shader "CardGame/WhiteTide/Spark"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+30" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct In { float4 p : POSITION; float3 uv : TEXCOORD0; half4 c : COLOR; };
            struct Out { float4 p : SV_POSITION; float3 uv : TEXCOORD0; half4 c : COLOR; };
            Out Vert(In v)
            {
                Out o;
                o.p = TransformObjectToHClip(v.p.xyz);
                o.uv = v.uv;
                o.c = v.c;
                return o;
            }
            half4 Frag(Out i) : SV_Target
            {
                float2 p = i.uv.xy;
                float shape = i.uv.z;
                float r2 = dot(p,p);
                half fade = saturate(1-r2);
                half alpha = 0;
                half3 c = i.c.rgb;
                if(shape < .5)
                    fade = fade*fade*(.24+.76*exp2(-11*r2));
                else if(shape < 1.5)
                    fade = smoothstep(1,.06,r2);
                else if(shape < 2.5)
                    fade = saturate(1-p.y*p.y);
                else if(shape < 3.5)
                {
                    // 飞灯纸面，最下方是一道竹骨。
                    float x = abs(p.x);
                    fade = (1-smoothstep(.66+.1*p.y,.8+.1*p.y,x)) * smoothstep(1,.82,abs(p.y));
                    c *= 1-.46*p.y-.62*smoothstep(.73,.78,-p.y);
                    alpha = fade*.44;
                }
                else if(shape < 4.5)
                {
                    fade = saturate(1-r2);
                    alpha=fade;
                }
                else if(shape < 5.5)
                {
                    fade = 1-smoothstep(.016,.063,abs(r2-.77));
                }
                else
                {
                    fade = 1;
                }
                return half4(c*fade*i.c.a,alpha*i.c.a);
            }
            ENDHLSL
        }
    }
}

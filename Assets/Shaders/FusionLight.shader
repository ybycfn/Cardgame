Shader "CardGame/FusionLight"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            // Sparks output zero alpha (additive). The shade variant attenuates the scene.
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ FUSION_SHADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _SourceCenter, _TargetCenter;
                float _FocusScale;
                float _Dim;
            CBUFFER_END

            struct Vertex { float3 pos : POSITION; half4 color : COLOR; float3 shape : TEXCOORD0; };
            struct Interpolator
            {
                float4 pos : SV_POSITION;
                #if defined(FUSION_SHADE)
                    float4 offset : TEXCOORD0;
                #else
                    half4 color : COLOR;
                    float3 shape : TEXCOORD0;
                #endif
            };
            Interpolator Vert(Vertex v)
            {
                Interpolator o;
                o.pos = TransformObjectToHClip(v.pos);
                #if defined(FUSION_SHADE)
                    float2 viewPos = TransformWorldToView(TransformObjectToWorld(v.pos)).xy;
                    o.offset = float4(viewPos - TransformWorldToView(_SourceCenter.xyz).xy,
                                      viewPos - TransformWorldToView(_TargetCenter.xyz).xy);
                #else
                    o.color = v.color;
                    o.shape = v.shape;
                #endif
                return o;
            }
            half4 Frag(Interpolator i) : SV_Target
            {
                #if defined(FUSION_SHADE)
                float d2 = min(dot(i.offset.xy, i.offset.xy), dot(i.offset.zw, i.offset.zw));
                return half4(0, 0, 0, _Dim * smoothstep(.42, 1.75, d2 / max(1, _FocusScale * _FocusScale)));
                #else
                float2 p = i.shape.xy;
                // A trail fades across its width only. Points also fall off along their length.
                float r2 = p.y*p.y + i.shape.z*p.x*p.x;
                float falloff = saturate(1 - r2);
                float light = falloff*falloff * (.22 + .78*exp2(-16*r2));
                return half4(i.color.rgb * (i.color.a * light), 0);
                #endif
            }
            ENDHLSL
        }
    }
}

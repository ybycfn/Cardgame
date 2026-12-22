Shader "CardGame/Battle25DStage"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Slot ("Deployment slot", Float) = 0
        _Stone ("Stone shading", Range(0,1)) = 0
        _Dissolve ("Dissolve", Range(0,1)) = 0
        _Pulse ("Edge and hit light", Range(0,1)) = 0
        _EdgeColor ("Edge color", Color) = (1,.72,.27,1)
        _Opacity ("Effect opacity", Range(0,1)) = 1
        _GlowShape ("Effect mask (0 solid, 1 ribbon, 2 round)", Float) = 0
        _TerrainPattern ("Terrain pattern (0 none, 1 lava, 2 thorns, 3 holy)", Float) = 0
        _SrcBlend ("Source blend", Float) = 1
        _DstBlend ("Destination blend", Float) = 0
        _ZWrite ("Write depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
                half _Stone, _Slot;
                half _Dissolve;
                half _Pulse;
                half4 _EdgeColor;
                half _Opacity;
                half _GlowShape;
                half _TerrainPattern;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color;
                return output;
            }

            half Noise(float2 cell)
            {
                float3 p = frac(float3(cell.xyx) * .1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            half SmoothNoise(float2 cell)
            {
                float2 baseCell = floor(cell);
                half2 t = frac(cell);
                t = t * t * (3 - 2 * t);
                return lerp(
                    lerp(Noise(baseCell), Noise(baseCell + float2(1, 0)), t.x),
                    lerp(Noise(baseCell + float2(0, 1)), Noise(baseCell + float2(1, 1)), t.x), t.y);
            }

            half TerrainAlpha(float2 uv)
            {
                float2 centered = uv * 2 - 1;
                half frame = 1 - smoothstep(.72, 1, max(abs(centered.x), abs(centered.y)));
                half glyph;
                if (_TerrainPattern < 1.5)
                {
                    float vein = sin(centered.x * 12 + sin(centered.y * 8) * 1.35 + centered.y * 6);
                    glyph = (1 - smoothstep(.07, .38, abs(vein))) * (.76 + .24 * sin(_Time.y * 2.5 + uv.y * 6));
                }
                else if (_TerrainPattern < 2.5)
                {
                    float thorn = abs(frac((centered.x - abs(centered.y) * .68) * 4) - .5);
                    glyph = 1 - smoothstep(.026, .12, thorn);
                }
                else
                {
                    float radius = length(centered);
                    glyph = 1 - smoothstep(.018, .075, min(abs(radius - .52), abs(radius - .30)));
                }
                return frame * (.14 + .86 * glyph);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Slot > .5)
                {
                    // Cut corners, hairline inset and a stronger rim for legal targets.
                    float2 p = abs(input.uv * 2 - 1);
                    float d = min(1 - max(p.x, p.y), (1.88 - p.x - p.y) * .707);
                    float aa = max(.001, fwidth(d));
                    float edge = 1 - smoothstep(.007 + .022 * _Pulse, .007 + .022 * _Pulse + aa, d);
                    float corner = smoothstep(.64, .91, min(p.x, p.y));
                    float inlay = 1 - smoothstep(.003, .003 + aa, abs(d - .052));
                    float light = saturate(edge + inlay * (.20 + .8 * corner) + corner * .17);
                    float halo = exp(-d * 10) * (.12 + .68 * _Pulse);
                    half3 ink = half3(.009, .015, .043) + _Tint.rgb * (.024 + halo);
                    half3 rgb = lerp(ink, _Tint.rgb * (1 + _Pulse * .6), light);
                    return half4(rgb, smoothstep(0, aa, d) * saturate(.56 + light * .4 + _Pulse * .23));
                }
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * _Tint;
                if (_Stone > 0)
                {
                    half facing = saturate(dot(normalize(input.normalWS), half3(-.47, .76, -.44)));
                    float2 stoneUV = input.positionWS.xz + input.positionWS.y * half2(.71, .29);
                    half grain = Noise(floor(stoneUV * 42));
                    half strata = sin(stoneUV.y * 16 + sin(stoneUV.x * 6) * .9) * .5 + .5;
                    color.rgb *= lerp(1, (.38 + .73 * facing) * (.86 + .19 * grain + .07 * strata), _Stone);
                }
                if (_Dissolve > 0)
                {
                    // From the top edge down, with a broken luminous boundary.
                    half noise = SmoothNoise(input.uv * 20) * .20 + SmoothNoise(input.uv * 56) * .08;
                    half remaining = (1 - input.uv.y) * .68 + noise - _Dissolve;
                    clip(remaining);
                    color.rgb = lerp(color.rgb, _EdgeColor.rgb * 1.5, 1 - smoothstep(.004, .075, remaining));
                }
                if (_Pulse > 0)
                {
                    half2 border = min(input.uv, 1 - input.uv);
                    half edge = 1 - smoothstep(.02, .22, min(border.x, border.y));
                    color.rgb += _EdgeColor.rgb * _Pulse * (.19 + .63 * edge);
                }
                if (_GlowShape > 1.5)
                {
                    float2 offset = input.uv * 2 - 1;
                    half gradient = saturate(1 - dot(offset, offset));
                    color.a *= gradient * gradient * input.color.a;
                }
                else if (_GlowShape > .5)
                {
                    half gradient = saturate(1 - abs(input.uv.y * 2 - 1));
                    color.a *= gradient * gradient * input.color.a;
                }
                if (_TerrainPattern > .5) color.a *= TerrainAlpha(input.uv);
                color.a *= _Opacity;
                return color;
            }
            ENDHLSL
        }
    }
}

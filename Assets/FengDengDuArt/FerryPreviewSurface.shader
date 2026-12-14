Shader "FengDengDu/Preview Surface"
{
    Properties
    {
        _BaseColor ("Surface color", Color) = (.45,.51,.60,1)
        _Mode ("Surface (0 Stone, 1 Wood, 2 Water, 3 Ice, 4 Light)", Float) = 0
        _Roughness ("Roughness", Range(0,1)) = .76
        _Variation ("Surface variation", Range(0,1)) = .32
        _LampPosition ("Lantern position", Vector) = (5.25,1.95,2.05,0)
        _LampStrength ("Lantern spill", Range(0,3)) = 1.2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _LampPosition;
                float _Mode, _Roughness, _Variation, _LampStrength;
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
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                output.normal = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(.1031, .11369));
                p += dot(p, p.yx + 19.19);
                return frac((p.x + p.y) * p.x);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x),
                            lerp(Hash(i + float2(0,1)), Hash(i + 1), f.x), f.y);
            }

            float Fractal(float2 p)
            {
                return Noise(p) * .55 + Noise(p * 2.13 + 4) * .28 + Noise(p * 5.12 - 7) * .17;
            }

            float BrokenVein(float2 p)
            {
                float warp = Noise(p * 1.14) * .55 + Noise(p * 3.7) * .12;
                float veinDistance = abs(frac(p.x * .53 + p.y * .37 + warp) - .5);
                return (1 - smoothstep(.012, .044, veinDistance)) * smoothstep(.41, .64, Noise(p * 1.9 + 12));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normal);
                float3 p = input.world;
                float2 xz = p.xz;
                float3 view = GetWorldSpaceNormalizeViewDir(p);
                float3 moon = normalize(float3(-.56, .83, -.32));
                float3 lampDelta = _LampPosition.xyz - p;
                float lampDist = length(lampDelta);
                float3 lampDir = lampDelta / max(.01, lampDist);
                float spill = pow(saturate(1 - lampDist / 5.45), 2) * _LampStrength;
                half3 warm = half3(1, .32, .075);
                half3 baseColor = _BaseColor.rgb;

                if (_Mode > 3.5)
                {
                    float brightness = 1.18 + .77 * Fractal(input.uv * 5.5 + float2(2, _Time.y * .19));
                    return half4(baseColor * brightness, 1);
                }

                if (_Mode > 1.5 && _Mode < 2.5)
                {
                    float2 drift = float2(_Time.y * .12, _Time.y * .055);
                    float wave = sin(xz.y * 4.5 + Fractal(xz * .53 + drift) * 8 + _Time.y * .35);
                    float currents = Fractal(float2(xz.x * .31, xz.y * 1.28) + drift);
                    float fine = Noise(float2(xz.x * .64, xz.y * 4.1) + drift * .5);
                    float ripple = pow(saturate(sin(xz.y * 17 + Fractal(xz * .67 - drift) * 15) * .5 + .5), 11);
                    ripple *= saturate((Noise(float2(xz.x * .85, xz.y * 2.1) - drift) - .30) * 2.9);
                    half3 water = baseColor * (.67 + currents * .65 + wave * .105);
                    water += half3(.025, .051, .072) * pow(saturate((wave * .45 + .55) * fine), 3);
                    float reflected = exp(-abs(xz.x - _LampPosition.x) * (1.32 + fine * 2)) *
                        saturate(1 - abs(xz.y - _LampPosition.z) * .11) * pow(fine, 3);
                    float shore = 1 - smoothstep(0, 1.6, length(max(abs(xz) - float2(4.86, 3.92), 0)));
                    return half4(water * (1 - shore * .23) + warm * reflected * .20 + half3(.019,.028,.035) * ripple, 1);
                }

                float2 q = abs(n.y) > .54 ? xz : float2(p.x + p.z, p.y);
                float grain = Fractal(q * 1.23);
                float flecks = Noise(q * 34.1);
                float vein = BrokenVein(q * 1.55) * .29 + BrokenVein(q.yx * 3.6 + 9) * .16;
                float tone = (grain - .48) * 1.26 + (flecks - .48) * .30 - vein;
                if (_Mode > .5 && _Mode < 1.5)
                {
                    float2 wood = input.uv * float2(8, 1.4);
                    float rings = sin(wood.x * 15 + Fractal(wood) * 10);
                    tone = Fractal(wood * 1.8) - .35 + rings * .23;
                }
                if (_Mode > 2.5)
                {
                    tone = (grain - .35) * .8 - vein * 1.4;
                }

                float halfLambert = saturate(dot(n, moon) * .70 + .22);
                float contact = lerp(.55, 1.03, input.color.r);
                half3 ambient = lerp(half3(.50,.59,.74), half3(.94,1.01,1.13), halfLambert) * contact;
                float3 halfLight = normalize(moon + view);
                float gloss = pow(saturate(dot(n, halfLight)), lerp(9.0, 64.0, _Roughness));
                float warmGloss = pow(saturate(dot(n, normalize(lampDir + view))), 20);
                half3 surface = baseColor * (1 + tone * _Variation * 2.05);
                half3 lit = surface * ambient;
                lit += half3(.09,.12,.16) * gloss * (1 - _Roughness);
                lit += (surface * 1.64 + .09 + warmGloss * .22) * warm * spill *
                    (.22 + .78 * saturate(dot(n, lampDir)));
                return half4(lit, 1);
            }
            ENDHLSL
        }
    }
}
Shader "CardGame/WhiteTide/Paint"
{
    Properties
    {
        _MainTex ("Artwork", 2D) = "white" {}
        _NoiseTex ("Mist", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _State ("Light, lost, hover, flare", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_local _ WT_SKY WT_DECK WT_LIGHT WT_BOAT WT_MIRROR WT_FRINGE WT_WAVE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _State, _Weather, _Foot, _Lamps, _Beam;
            CBUFFER_END

            struct Vertex { float3 p : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct Varying
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half4 c : COLOR;
            };
            Varying Vert(Vertex v)
            {
                Varying o;
                o.world = TransformObjectToWorld(v.p);
                o.pos = TransformWorldToHClip(o.world);
                o.uv = v.uv;
                o.c = v.c;
                return o;
            }
            float N(float2 p) { return SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p).r; }
            float field(float2 p) { return N(p)*.57 + N(p*2.27)*.28 + N(p*5.2)*.15; }
            float bell(float2 p, float k) { return exp2(-dot(p,p)*k); }
            half4 Frag(Varying input) : SV_Target
            {
                float2 uv = input.uv, w = input.world.xy;
                float t = _Weather.x, gale = _Weather.y, dawn = _Weather.z;
                float drift = _Weather.w;
            #if defined(WT_SKY)
                // 远岸以上保持笔触。随视距改变水面波长，映月的高光在波峰聚拢。
                float depth = saturate((.431-uv.y)*5.0);
                float wave = 0;
                float2 sampleUv = uv;
                if(uv.y < .431)
                {
                    float2 g = float2(uv.x*4.0, log(.032 + depth)*3.1 - uv.y*22);
                    float n = N(g + float2(t*.07,t*.22));
                    wave = (n + .55*N(g*float2(1.72,2.3) - float2(t*.18,t*.15)) - .77);
                    sampleUv.x += wave*(.005 + .015*gale)*depth;
                    sampleUv.y += wave*(.007 + .012*gale)*depth;
                }
                float3 c = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,sampleUv).rgb;
                float2 mistUV = float2(uv.x*.9-drift*.0028,uv.y*3.4);
                float mist = field(mistUV + float2(.08,t*.003));
                float low = exp2(-abs(uv.y-.454)*21);
                c += (.14+.55*gale) * low * saturate(mist-.30)*float3(.45,.79,.94);
                float2 moon = (uv-float2(.618,.778))*float2(1.78,1);
                float moonLight = bell(moon,15);
                c += moonLight*float3(.11,.1,.053);
                c += float3(.52,.75,.88) * depth * max(0,wave-.12)*(.08+c.r*.6);
                c = lerp(c,c*float3(.22,.32,.48),gale*.78);
                c = lerp(c,c*float3(1.38,1.04,.82)+float3(.24,.096,.034)*(low+.2+moonLight*.4),dawn);
                float edges = smoothstep(.18,.75,length((uv-.5)*float2(1.13,1.3)));
                c *= 1.0 - edges*.47;
                return half4(c,1);
            #elif defined(WT_DECK)
                float4 p = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
                float onTop = smoothstep(.48,.535,uv.y);
                float lampDist = min(abs(w.x),abs(abs(w.x)-_Lamps.w));
                float3 offsetX=(w.x+float3(_Lamps.w,0,-_Lamps.w))/152;
                float3 pool=exp2(-offsetX*offsetX*1.54);
                float2 d = float2(lampDist,w.y+210);
                float flicker = 1+.046*sin(t*5.4+w.x*.012)+.026*cos(t*8.21+w.y*.01);
                float illum = dot(pool,_Lamps.xyz) * exp2(-d.y*d.y*.000087) * flicker;
                float2 offset = w - _Foot.xy;
                float hand = bell(offset / float2(126,70),1.55);
                float occlusion = bell((w-_Foot.zw)/float2(56,13),1.7);
                float cast = bell((w-_Foot.zw+float2(16,12))/float2(100,30),2);
                float baseShadow = bell(d/float2(88,21),1.4);
                p.rgb *= float3(.51,.59,.68) * (.4+.6*onTop) * (1-gale*.47);
                float luma = dot(p.rgb,float3(1.85,.91,.26))+.035;
                p.rgb += luma * float3(2.92,1.03,.216)*(illum+hand*.51) * onTop;
                p.rgb *= (1-.97*occlusion)*(1-.53*cast)*(1-.87*baseShadow);
                p.rgb += .04 * float3(.3,.66,1.0)*_Beam.y*onTop;
                return p*_Tint;
            #elif defined(WT_LIGHT)
                float4 p = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
                float2 d = (uv - float2(.5,.505))*float2(1,2);
                float flame = _State.x;
                float flicker = .98 + .049*sin(t*6+w.x*.01)+.026*cos(t*13.74);
                float glass = smoothstep(.13,.45,p.g) * (1-smoothstep(.22,.27,abs(d.x))) *
                              (1-smoothstep(.266,.334,abs(d.y)));
                float3 base = p.rgb*float3(.55,.66,.8);
                float3 light = lerp(float3(.062,.27,.38),float3(1.42,.49,.067),saturate(flame*1.4));
                float spirit = bell(d,12)*(.85+.15*sin(t*3.1+d.y*6));
                float fiber = N(w*float2(.009,.02))*.14 + .055*sin(w.y*2.2);
                float3 paper = light * (.13+.85*spirit+flame*.16+fiber)*flicker;
                paper += float3(.92,.59,.28)*flame*spirit*spirit;
                base = lerp(base,paper,glass);
                base += (float3(.96,.36,.061)*flame*bell(d,3)+.15*_State.z)*(.13+p.rgb);
                base += _State.w*float3(1,.7,.28)*(.07+spirit*.8);
                base *= 1 - .76*_State.y;
                return half4(base,p.a)*_Tint;
            #elif defined(WT_BOAT)
                float4 p = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
                p.rgb *= lerp(float3(.57,.64,.74),float3(1.3,1,.8),smoothstep(.15,.93,p.r));
                p.rgb += float3(1,.52,.14)*p.r*p.r*.24*(.91+.1*sin(t*4));
                p.a *= smoothstep(.086,.113,uv.y);
                return p*_Tint;
            #elif defined(WT_MIRROR)
                float rip = N(float2(w.x*.002+t*.04,w.y*.023+t*.19))-.5;
                float2 mirrored = float2(uv.x+rip*.066,.102+(1-uv.y)*.75+rip*.19);
                float4 p = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,mirrored);
                p.rgb = p.rgb*float3(.8,.64,.56)+float3(.004,.017,.03);
                p.a *= .7*uv.y*uv.y;
                return p*_Tint;
            #elif defined(WT_FRINGE)
                float4 p = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
                p.rgb *= lerp(float3(.36,.48,.62),float3(1.03,.75,.78),saturate((p.r-p.g)*4));
                return p*_Tint;
            #elif defined(WT_WAVE)
                float2 q=float2(w.x*.00083+t*.105+uv.y*uv.y*.151,t*.17-uv.y*.58);
                float flow = field(q);
                float cells=N(q*float2(3.04,2.21)+t*.038);
                float tip=smoothstep(.905,.991,uv.y+.088*(cells-.5));
                float filaments=1-smoothstep(.02,.067,abs(.6-flow));
                float crest=smoothstep(.51,.99,uv.y);
                float veins=pow(saturate((cells-.55)*2.6),3);
                float foam=saturate(tip*.95+crest*(veins*.55+filaments*.15));
                float3 water=lerp(float3(.006,.028,.077),float3(.037,.27,.35),uv.y*uv.y*(.4+flow));
                water+=float3(.07,.35,.42)*pow(saturate(flow-.21),2.1);
                water=lerp(water,float3(.65,.86,.92),foam);
                return half4(water, smoothstep(.08,.55,uv.y)*input.c.a);
            #else
                return SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv)*_Tint;
            #endif
            }
            ENDHLSL
        }
    }
}

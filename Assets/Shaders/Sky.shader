// Niebo zmieniające się z porą dnia (decyzja gracza): błękit w dzień, pomarańczowo-różowy horyzont przy wschodzie
// i zachodzie, ciemnogranatowe (nie czarne) niebo nocą z księżycem i gwiazdami, a do tego chmury pierzaste
// i kłębiaste, powoli płynące z wiatrem, najlepiej widoczne nad horyzontem.
//
// Kolory i kierunki ustawia co klatkę SkyView (z zegara gry). Chmury leżą na dwóch płaszczyznach nad ziemią
// (kłębiaste niżej, pierzaste wyżej): dzięki temu nad horyzontem gęstnieją i maleją, jak prawdziwe.
Shader "Osada/Sky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.32, 0.52, 0.85, 1)
        _HorizonColor ("Horizon", Color) = (0.74, 0.82, 0.9, 1)
        _GlowColor ("Sunset glow", Color) = (1, 0.5, 0.35, 1)
        _SunColor ("Sun", Color) = (1, 0.95, 0.85, 1)
        _SunDir ("Direction to sun", Vector) = (0, 0.7, -0.7, 0)
        _Night ("Night (0..1)", Float) = 0
        _Sunset ("Sunset (0..1)", Float) = 0
        _CloudLight ("Cloud light", Color) = (1, 1, 1, 1)
        _CloudShade ("Cloud shade", Color) = (0.62, 0.67, 0.75, 1)
        _CloudCover ("Cumulus cover", Range(0, 1)) = 0.42
        _CirrusCover ("Cirrus cover", Range(0, 1)) = 0.5
        _Wind ("Wind (xy: direction * speed, sky units/s)", Vector) = (0.006, 0.002, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor, _HorizonColor, _GlowColor, _SunColor, _CloudLight, _CloudShade;
                float4 _SunDir, _Wind;
                float _Night, _Sunset, _CloudCover, _CirrusCover;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.dir = v.positionOS;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Hash3(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float a = Hash(i), b = Hash(i + float2(1, 0)), c = Hash(i + float2(0, 1)), d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p, int octaves)
            {
                float sum = 0, amp = 0.5;
                for (int k = 0; k < octaves; k++)
                {
                    sum += amp * ValueNoise(p);
                    p = p * 2.03 + float2(1.7, 9.2);
                    amp *= 0.5;
                }
                return sum;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 v = normalize(i.dir);
                float3 sun = normalize(_SunDir.xyz);
                float up = v.y;

                // Niebo: od horyzontu do zenitu, pod horyzontem ciut ciemniej (tam i tak jest ziemia albo mgła).
                float h = saturate(up);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(h, 0.45));
                sky = lerp(sky, _HorizonColor.rgb * 0.85, saturate(-up * 6));

                // Zachód i wschód: pomarańczowo-różowa łuna nad horyzontem, najmocniejsza po stronie słońca.
                float toSun = dot(normalize(float3(v.x, 0, v.z) + 1e-5), normalize(float3(sun.x, 0, sun.z) + 1e-5)) * 0.5 + 0.5;
                float band = exp(-max(up, 0) * 7) * (1 - saturate(-up * 8));
                half3 glow = lerp(half3(0.95, 0.45, 0.55), _GlowColor.rgb, toSun);
                sky = lerp(sky, glow, _Sunset * band * (0.35 + 0.65 * pow(toSun, 2)));

                // Gwiazdy: tylko nocą, słabną przy horyzoncie.
                float stars = 0;
                if (_Night > 0.01 && up > 0)
                {
                    float3 p = v * 220;
                    float3 cell = floor(p);
                    float r = Hash3(cell);
                    if (r > 0.978)
                    {
                        float3 c = cell + 0.5 + (float3(Hash3(cell + 1.3), Hash3(cell + 7.1), Hash3(cell + 3.7)) - 0.5) * 0.6;
                        float d = length(p - c);
                        float twinkle = 0.75 + 0.25 * sin(_Time.y * (1.5 + r * 30) + r * 100);
                        stars = smoothstep(0.25, 0.0, d) * (0.35 + 0.65 * (r - 0.978) / 0.022) * twinkle;
                    }
                    stars *= _Night * smoothstep(0.0, 0.25, up);
                }
                sky += stars * half3(0.9, 0.93, 1.0) * 2.5;

                // Słońce: tarcza i poświata. Księżyc: jasna tarcza po przeciwnej stronie nieba.
                float sd = dot(v, sun);
                sky += _SunColor.rgb * (smoothstep(0.99965, 0.9999, sd) * 6 + pow(saturate(sd), 300) * 0.5 + pow(saturate(sd), 12) * 0.12 * (1 - _Night));
                float md = dot(v, -sun);
                float moonDisc = smoothstep(0.99955, 0.9998, md);
                float2 moonUv = float2(dot(v, normalize(cross(sun, float3(0, 1, 0)))), v.y);
                half moonShade = 0.8 + 0.2 * ValueNoise(moonUv * 1800);
                sky = lerp(sky, half3(0.92, 0.94, 0.98) * moonShade, moonDisc * _Night);
                sky += half3(0.5, 0.6, 0.8) * pow(saturate(md), 60) * 0.15 * _Night;

                // Chmury na płaszczyźnie nad ziemią: przy horyzoncie gęstsze i mniejsze.
                float2 wind = _Wind.xy * _Time.y;
                if (up > 0.005)
                {
                    float2 plane = v.xz / (up + 0.06);
                    // Pierzaste: wysoko, cienkie smugi rozciągnięte wzdłuż wiatru.
                    float2 cp = plane * 0.55 + wind * 0.6;
                    float2 streak = float2(cp.x * 0.35 + cp.y * 0.2, cp.y * 2.6 - cp.x * 0.4);
                    float cirrus = Fbm(streak * 1.4 + 11.3, 5);
                    cirrus = smoothstep(1 - _CirrusCover * 0.9, 1.0, cirrus + 0.25) * 0.55;
                    // Kłębiaste: niżej, puszyste, z jasnym wierzchem od strony słońca i ciemniejszym spodem.
                    float2 kp = plane * 1.1 + wind;
                    float shape = Fbm(kp * 0.9, 5) + 0.3 * Fbm(kp * 3.1 + 5.2, 3);
                    float cover = 1.0 - _CloudCover * 0.6;
                    float cumulus = smoothstep(cover - 0.07, cover + 0.07, shape);
                    float ahead = Fbm((kp + normalize(sun.xz + 1e-4) * 0.08) * 0.9, 5) + 0.3 * Fbm((kp + normalize(sun.xz + 1e-4) * 0.08) * 3.1 + 5.2, 3);
                    float lit = saturate(0.5 + (shape - ahead) * 9) * saturate(0.6 + (shape - cover) * 2.5);
                    half3 cloudColor = lerp(_CloudShade.rgb, _CloudLight.rgb, lit);
                    // Zanikają tuż nad horyzontem (rozmywają się w mgle) i nie zasłaniają całkiem gwiazd nocą.
                    float fade = smoothstep(0.005, 0.08, up);
                    sky = lerp(sky, lerp(_CloudShade.rgb, _CloudLight.rgb, 0.85), cirrus * fade * (1 - 0.4 * _Night));
                    sky = lerp(sky, cloudColor, cumulus * fade * (1 - 0.35 * _Night));
                }
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}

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
        _CirrusCover ("Cirrus cover", Range(0, 1)) = 0.5
        _Wind ("Cirrus wind (xy, sky units/s)", Vector) = (0.02, 0.007, 0, 0)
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
            #include "Clouds.hlsl"
            float _CloudRadius;
            float _CloudTime;

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor, _HorizonColor, _GlowColor, _SunColor, _CloudLight, _CloudShade;
                float4 _SunDir, _Wind;
                float _Night, _Sunset, _CirrusCover;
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

                // [decyzja gracza] Słońce, które gracz widzi i które wędruje z godziną: wyraźna tarcza (ok. 2,5°,
                // większa niż prawdziwa, żeby było ją widać z daleka) z poświatą. Księżyc: jasna tarcza po przeciwnej stronie.
                float sd = dot(v, sun);
                float sunDisc = smoothstep(0.99895, 0.99925, sd);
                sky += _SunColor.rgb * (sunDisc * 8 + pow(saturate(sd), 900) * 1.2 + pow(saturate(sd), 60) * 0.25
                                        + pow(saturate(sd), 8) * 0.12) * (1 - _Night);
                float md = dot(v, -sun);
                float moonDisc = smoothstep(0.99915, 0.9994, md);
                float2 moonUv = float2(dot(v, normalize(cross(sun, float3(0, 1, 0)))), v.y);
                half moonShade = 0.78 + 0.22 * ValueNoise(moonUv * 900);
                sky = lerp(sky, half3(0.92, 0.94, 0.98) * moonShade, moonDisc * _Night);
                sky += half3(0.5, 0.6, 0.8) * pow(saturate(md), 60) * 0.15 * _Night;

                if (up > 0.002)
                {
                    float fade = smoothstep(0.002, 0.06, up);
                    // Pierzaste: bardzo wysoko, cienkie smugi rozciągnięte wzdłuż wiatru, powoli płyną.
                    float2 plane = v.xz / (up + 0.06);
                    float2 cp = plane * 0.55 + _Wind.xy * _CloudTime;   // czas gry (SkyView): przy x2, x4 szybciej, przy pauzie stoją
                    float2 streak = float2(cp.x * 0.35 + cp.y * 0.2, cp.y * 2.6 - cp.x * 0.4);
                    float cirrus = Fbm(streak * 1.4 + 11.3, 5);
                    cirrus = smoothstep(1 - _CirrusCover * 0.9, 1.0, cirrus + 0.25) * 0.5;
                    sky = lerp(sky, lerp(_CloudShade.rgb, _CloudLight.rgb, 0.85), cirrus * fade * (1 - 0.4 * _Night));

                    // Kłębiaste: ta sama warstwa chmur w świecie co cienie na ziemi i chmury widziane z góry
                    // (Clouds.hlsl). Widać je, gdy kamera jest pod chmurami; przy horyzoncie gęstnieją i maleją.
                    float3 cam = GetCameraPositionWS();
                    if (cam.y < _CloudHeight)
                    {
                        float t = (_CloudHeight - cam.y) / up;
                        float2 xz = cam.xz + v.xz * t;
                        int oct = t < 6000 ? 6 : t < 20000 ? 4 : 3;
                        float d = CloudDensity(xz, oct);
                        float ahead = CloudDensity(xz + normalize(sun.xz + 1e-4) * 70, oct > 4 ? 4 : oct);
                        float lit = saturate(0.55 + (d - ahead) * 2.2) * saturate(0.45 + d * 0.8);
                        half3 cloudColor = lerp(_CloudShade.rgb, _CloudLight.rgb, lit);
                        // Daleko chmury rozpływają się w barwie horyzontu.
                        float far = smoothstep(9000, 45000, t);
                        cloudColor = lerp(cloudColor, _HorizonColor.rgb, far * 0.7);
                        float cumulus = smoothstep(0.03, 0.4, d) * fade * (1 - far * 0.5);
                        // Bliżej niż ok. 5 km chmury są bryłami 3D (Osada/CloudLayer); niebo rysuje tylko dalsze.
                        cumulus *= smoothstep(_CloudRadius * 0.8, _CloudRadius * 1.05, t * length(v.xz));
                        // Słońce za chmurą: chmura świeci jaśniej na brzegu (prześwit).
                        cloudColor += _SunColor.rgb * pow(saturate(sd), 40) * 0.5 * (1 - d) * (1 - _Night);
                        sky = lerp(sky, cloudColor, cumulus * (1 - 0.35 * _Night));
                    }
                }
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}

// Kwiaty między trawą (decyzja gracza: pojedyncze kwiaty, tylko wokół kamery, do ok. 140 m).
//
// Działa jak trawa (Osada/Grass): FlowerView rysuje jedną siatkę kwiatu (łodyżka i główka) wiele tysięcy razy
// w dwóch pierścieniach wokół kamery. Oczko siatki jest przyklejone do świata; z niego liczymy losowe
// przesunięcie, obrót i wielkość. Czy w oczku rośnie kwiat i jaki, mówi mapa trawy (MapView.WithFlowers):
// B gęstość (szansa na kwiat), A rodzaj. Rodzaj czytamy bez filtrowania (Load), żeby na granicy dwóch łąk
// nie wychodził rodzaj „pośredni”.
//
// Siatka kwiatu: uv.x mówi, z której części jest wierzchołek (0 łodyżka, 1 płatek, 2 środek główki),
// uv.y to wysokość na łodyżce (0..1, do wiatru). Łodyżka ma wysokość 1 (skaluje ją shader), a główka jest
// w metrach względem czubka łodyżki (y = 1 + przesunięcie).
Shader "Osada/Flowers"
{
    Properties
    {
        _WindStrength ("Wind strength", Float) = 0.3
        _WindSpeed ("Wind speed", Float) = 1.2
        _WindScale ("Wind gust size (m)", Float) = 30
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Flowers"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile _ _LIGHT_COOKIES   // cienie chmur (SkyView: tekstura na świetle słońca)

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "CloudShade.hlsl"
            #include "Wind.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _WindStrength;
                float _WindSpeed;
                float _WindScale;
            CBUFFER_END

            // Wspólne z trawą (ustawia MapView).
            TEXTURE2D(_GrassHeightMap);  SAMPLER(sampler_GrassHeightMap);
            TEXTURE2D(_GrassMap);                                           // B gęstość kwiatów, A rodzaj
            TEXTURE2D(_GrassColorMap);   SAMPLER(sampler_GrassColorMap);
            float _GrassMapSize;

            // Inne dla każdego pierścienia (ustawia FlowerView).
            float4 _FlowerGrid;   // xy: pierwsze oczko, z: rozmiar oczka (m), w: oczek na bok
            float4 _FlowerFade;   // x..y: odległość, na której kwiaty rosną; z..w: na której maleją
            float2 _FlowerScale;  // x: mnożnik szansy (większe oczka), y: mnożnik wielkości główki

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                uint instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half3 color : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            float Hash(float2 p, uint seed)
            {
                uint2 q = (uint2)(int2)p;
                uint h = q.x * 1597334677u ^ q.y * 3812015801u ^ seed * 2654435769u;
                h ^= h >> 15; h *= 0x2c1b3c6du;
                h ^= h >> 12; h *= 0x297a2d39u;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216.0;
            }

            // Barwa płatków i środka główki dla rodzaju (1 rumianek, 2 mniszek, 3 kaczeniec, 4 dzwonek,
            // 5 kwiaty halne, 6 wrzos). r: los kwiatu (kwiaty halne mają różne kolory).
            void Colors(int kind, float r, out half3 petal, out half3 center)
            {
                petal = half3(0.95, 0.95, 0.9);
                center = half3(0.95, 0.78, 0.15);
                if (kind == 2)      { petal = half3(1.0, 0.8, 0.12);  center = half3(0.95, 0.62, 0.06); }
                else if (kind == 3) { petal = half3(1.0, 0.86, 0.05); center = half3(0.85, 0.72, 0.1); }
                else if (kind == 4) { petal = half3(0.42, 0.42, 0.88); center = half3(0.32, 0.28, 0.72); }
                else if (kind == 5)
                {
                    center = half3(0.95, 0.85, 0.3);
                    if (r < 0.25)      petal = half3(0.95, 0.5, 0.7);    // różowe
                    else if (r < 0.45) petal = half3(0.95, 0.95, 0.92);  // białe
                    else if (r < 0.65) petal = half3(1.0, 0.85, 0.2);    // żółte
                    else if (r < 0.85) petal = half3(0.62, 0.36, 0.86);  // fioletowe
                    else               petal = half3(0.4, 0.55, 0.95);   // niebieskie
                }
                else if (kind == 6) { petal = half3(0.56, 0.27, 0.56); center = half3(0.42, 0.22, 0.4); }
            }

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                uint n = (uint)_FlowerGrid.w;
                float2 cell = _FlowerGrid.xy + float2(input.instanceID % n, input.instanceID / n);
                float spacing = _FlowerGrid.z;
                float2 xz = (cell + float2(Hash(cell, 11), Hash(cell, 12))) * spacing;
                float2 uv = xz / _GrassMapSize;
                bool inside = uv.x >= 0 && uv.x < 1 && uv.y >= 0 && uv.y < 1;

                int2 texel = clamp((int2)xz, 0, (int)_GrassMapSize - 1);
                half4 data = LOAD_TEXTURE2D(_GrassMap, texel);
                int kind = (int)round(data.a * 255.0 / 36.0);
                float dist = distance(xz, _WorldSpaceCameraPos.xz);
                float grow = saturate((dist - _FlowerFade.x) / max(_FlowerFade.y - _FlowerFade.x, 0.001));
                float shrink = saturate((_FlowerFade.w - dist) / max(_FlowerFade.w - _FlowerFade.z, 0.001));
                float keep = Hash(cell, 13);
                float size = grow * shrink * (keep < data.b * _FlowerScale.x ? 1 : 0) * (inside && kind > 0 ? 1 : 0);
                if (size < 0.02)
                {
                    o.positionCS = float4(2, 2, 2, 1);
                    return o;
                }

                float ground = SAMPLE_TEXTURE2D_LOD(_GrassHeightMap, sampler_GrassHeightMap, uv, 0).r;
                float angle = Hash(cell, 14) * 6.2832;
                float s, c;
                sincos(angle, s, c);
                float r = Hash(cell, 15);
                // Wysokość łodyżki (m) i wielkość główki: kaczeniec niski z dużą główką, wrzos niski i szeroki.
                float height = 0.5 + Hash(cell, 16) * 0.2;      // nad trawą
                float head = 1.0;
                if (kind == 2) head = 1.2;
                else if (kind == 3) { height = 0.38 + Hash(cell, 16) * 0.1; head = 1.3; }
                else if (kind == 4) head = 0.9;
                else if (kind == 5) { height = 0.3 + Hash(cell, 16) * 0.1; head = 0.8; }
                else if (kind == 6) { height = 0.3 + Hash(cell, 16) * 0.12; head = 1.1; }
                // [decyzja gracza z 2026-12-28: kwiaty różnej wysokości i wielkości, ale bez przesady; liczby: propozycja Claude]
                // Większe kwiaty są zwykle też wyższe, ale nie zawsze.
                float big = Hash(cell, 17);
                height *= lerp(0.7, 1.3, big * 0.6 + Hash(cell, 24) * 0.4);
                head *= _FlowerScale.y * lerp(0.75, 1.35, big);

                float3 p = input.positionOS;
                bool stem = input.uv.x < 0.5;
                // Łodyżka: y razy wysokość. Główka: czubek łodyżki + przesunięcie w metrach razy wielkość główki.
                float y = stem ? p.y * height : height + (p.y - 1) * head;
                float2 h2 = stem ? p.xz : p.xz * head;
                if (kind == 6 && !stem)
                {
                    // Wrzos: kępka, a nie płaska główka. Płatki stoją prawie pionowo (im dalej od środka, tym
                    // wyżej), więc z każdej strony widać fioletową miotełkę; środek nisko, w kępce.
                    float r = length(p.xz);
                    y = height * 0.3 + r * head * 1.6;
                    h2 = p.xz * head * 0.8;
                }
                p = float3(h2.x * c - h2.y * s, y, h2.x * s + h2.y * c) * size;

                // Wiatr: kwiat kołysze się jak trawa (fale przez łąkę i drżenie), mocniej u góry.
                float t = _Time.y * _WindSpeed;
                float2 windDir = OsadaWindDir();
                float gust = sin(dot(xz, windDir) / _WindScale * 6.2832 - t * 1.7) * 0.5 + 0.5;
                gust *= gust;
                float flutter = sin(t * 3.7 + Hash(cell, 18) * 6.2832) * 0.3;
                float up = saturate(p.y / max(height, 0.01));
                float wave = OsadaGust(xz, _Time.y);   // silny powiew (Wind.hlsl)
                p.xz += windDir * (gust + flutter + 0.2 + wave * 2.2) * _WindStrength * OsadaWindAt(ground) * up * up * height;

                float3 positionWS = float3(xz.x, ground - 0.03, xz.y) + p;
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = stem ? float3(0, 1, 0) : normalize(lerp(input.normalOS, float3(0, 1, 0), 0.4));

                half3 petal, center;
                Colors(kind, r, petal, center);
                // [decyzja gracza 2026-12-13: styl wersji 3] Kwiaty kolorowe, ale trochę przygaszone (nasycenie ok. -15%).
                petal = lerp(dot(petal, half3(0.3, 0.59, 0.11)).xxx, petal, 0.85);
                center = lerp(dot(center, half3(0.3, 0.59, 0.11)).xxx, center, 0.85);
                half3 grass = SAMPLE_TEXTURE2D_LOD(_GrassColorMap, sampler_GrassColorMap, uv, 0).rgb * 0.85;
                o.color = input.uv.x < 0.5 ? grass : input.uv.x < 1.5 ? petal : center;
                o.color *= 0.9 + Hash(cell, 19) * 0.2;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1, 1, 1, 1));
                half ndl = saturate(dot(n, light.direction)) * 0.6 + 0.4;
                half3 lit = input.color * light.color * ndl * light.shadowAttenuation + input.color * SampleSH(n) * OsadaAmbientCloudShade(input.positionWS);
                return half4(MixFog(lit, input.fogFactor), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}

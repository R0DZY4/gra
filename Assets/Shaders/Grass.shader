// Trawa (decyzja gracza: teren ma wyglądać jak z prawdziwego świata, z trawą).
//
// Jak to działa (wszystko na karcie graficznej, bez obiektu ani macierzy na każdą kępkę):
//   - GrassView rysuje jedną siatkę kępki (kilka źdźbeł) wiele tysięcy razy, w dwóch pierścieniach wokół kamery:
//     bliskim (gęsto, małe kępki) i dalszym (rzadziej, większe kępki). Na granicy pierścieni kępki
//     jednych płynnie maleją, a drugich rosną, więc nic nie „wyskakuje”.
//   - Numer kępki wyznacza jej oczko w siatce świata (siatka jest przyklejona do świata, nie do kamery,
//     więc kępki nie pływają, gdy kamera się rusza). Z oczka liczymy losowe przesunięcie, obrót, wysokość.
//   - Wysokość ziemi bierzemy z tekstury wysokości mapy, a gęstość i wysokość trawy z mapy trawy
//     (MapView: gęsto na łąkach, rzadko w lesie, nic w wodzie, na skale i w śniegu).
//   - Kolor: kolor ziemi pod kępką (ta sama mapa kolorów co teren), u nasady ciemniejszy, na końcach jaśniejszy.
//   - Wiatr: fale przechodzące przez łąkę plus drobne drżenie; zginają się końce źdźbeł, nie nasady.
//   - Światło: rozproszone z cieniami, prześwitywanie pod słońce, mgła. Trawa nie rzuca cienia (za drogo).
Shader "Osada/Grass"
{
    Properties
    {
        _WindStrength ("Wind strength", Float) = 0.35
        _WindSpeed ("Wind speed", Float) = 1.2
        _WindScale ("Wind gust size (m)", Float) = 30
        _BaseDarkness ("Base darkness", Range(0, 1)) = 0.45
        _TipLight ("Tip brightness", Float) = 1.25
        _Translucency ("Translucency", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Grass"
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
            #include "Facets.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _WindStrength;
                float _WindSpeed;
                float _WindScale;
                half _BaseDarkness;
                half _TipLight;
                half _Translucency;
            CBUFFER_END

            // Wspólne dla całej mapy (ustawia MapView).
            TEXTURE2D(_GrassHeightMap);  SAMPLER(sampler_GrassHeightMap);   // wysokość ziemi (m), 1 piksel = 1 m
            TEXTURE2D(_GrassMap);        SAMPLER(sampler_GrassMap);         // R gęstość, G wysokość trawy
            TEXTURE2D(_GrassColorMap);   SAMPLER(sampler_GrassColorMap);    // kolor ziemi
            float _GrassMapSize;                                            // bok mapy w metrach

            // Inne dla każdego pierścienia (ustawia GrassView).
            float4 _GrassGrid;   // xy: pierwsze oczko siatki (w oczkach), z: rozmiar oczka (m), w: oczek na bok
            float4 _GrassFade;   // x..y: odległość, na której kępki rosną; z..w: odległość, na której maleją
            float2 _GrassScale;  // rozmiar kępek w tym pierścieniu (x: szerokość, y: wysokość)

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;     // x: numer listka (0..5), y: 0 nasada … 1 koniec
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

            // Losowa liczba 0..1 dla oczka siatki (na liczbach całkowitych, więc tak samo w każdym miejscu mapy).
            float Hash(float2 p, uint seed)
            {
                uint2 q = (uint2)(int2)p;
                uint h = q.x * 1597334677u ^ q.y * 3812015801u ^ seed * 2654435769u;
                h ^= h >> 15; h *= 0x2c1b3c6du;
                h ^= h >> 12; h *= 0x297a2d39u;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216.0;
            }

            // Łagodny szum 0..1 z oczkiem size metrów: placki niższej i wyższej trawy.
            float Patches(float2 xz, float size, uint seed)
            {
                float2 p = xz / size, c = floor(p), t = p - c;
                t = t * t * (3 - 2 * t);
                return lerp(lerp(Hash(c, seed), Hash(c + float2(1, 0), seed), t.x),
                            lerp(Hash(c + float2(0, 1), seed), Hash(c + float2(1, 1), seed), t.x), t.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                uint n = (uint)_GrassGrid.w;
                float2 cell = _GrassGrid.xy + float2(input.instanceID % n, input.instanceID / n);
                float spacing = _GrassGrid.z;
                float2 xz = (cell + float2(Hash(cell, 1), Hash(cell, 2))) * spacing;
                float2 uv = xz / _GrassMapSize;

                half4 grass = SAMPLE_TEXTURE2D_LOD(_GrassMap, sampler_GrassMap, uv, 0);
                float dist = distance(xz, _WorldSpaceCameraPos.xz);
                float grow = saturate((dist - _GrassFade.x) / max(_GrassFade.y - _GrassFade.x, 0.001));
                float shrink = saturate((_GrassFade.w - dist) / max(_GrassFade.w - _GrassFade.z, 0.001));
                float keep = Hash(cell, 3);
                float size = grow * shrink * (keep < grass.r ? 1 : 0)
                             * saturate((grass.r - keep) * 8 + 0.3)            // na skraju łąki kępki są mniejsze
                             * step(0, uv.x) * step(uv.x, 1) * step(0, uv.y) * step(uv.y, 1);
                if (size < 0.02)
                {
                    o.positionCS = float4(2, 2, 2, 1);   // poza ekranem: kępka znika
                    return o;
                }

                float ground = SAMPLE_TEXTURE2D_LOD(_GrassHeightMap, sampler_GrassHeightMap, uv, 0).r;
                float angle = Hash(cell, 4) * 6.2832;
                float s, c;
                sincos(angle, s, c);
                // [decyzja gracza z 2026-12-28: trawa różnej wysokości i różnie wyglądająca; rodzaje i liczby: propozycja Claude]
                // Placki po kilka metrów: w jednych trawa niska, w innych wysoka i więcej w nich wysokich kępek.
                float patch = smoothstep(0.3, 0.75, Patches(xz, 6, 21));
                // Rodzaj kępki: niska i szeroka, zwykła, wysoka, kilka bardzo wysokich, przeschniętych źdźbeł.
                float kind = Hash(cell, 10) + (patch - 0.5) * 0.4, rnd = Hash(cell, 5);
                float kindHeight = 0.9 + rnd * 0.4, kindWidth = 1, dry = 0;
                float blade = input.uv.x;
                bool hidden = false;
                if (kind > 0.95)      { kindHeight = 2.5 + rnd * 0.8; kindWidth = 1.1; dry = 1; hidden = blade > 2.5; }
                else if (kind > 0.72) { kindHeight = 1.7 + rnd * 0.7; kindWidth = 1.3; dry = 0.2; }
                else if (kind < 0.28) { kindHeight = 0.5 + rnd * 0.25; kindWidth = 1.5; }
                // Do tego każdy listek innej długości.
                float height = (0.24 + grass.g * 0.4) * kindHeight * (0.75 + 0.7 * patch);
                height = min(height, 1.0) * (0.6 + 0.5 * Hash(cell * 7 + blade, 22));   // m
                float width = (0.85 + Hash(cell, 6) * 0.3) * kindWidth;
                if (hidden)
                {
                    o.positionCS = float4(2, 2, 2, 1);
                    return o;
                }
                float3 p = input.positionOS;
                p = float3((p.x * c - p.z * s) * width * _GrassScale.x, p.y * height * _GrassScale.y,
                           (p.x * s + p.z * c) * width * _GrassScale.x) * size;

                // Wiatr: fale idące przez łąkę i drżenie pojedynczych kępek; zginają się końce.
                // Do tego od czasu do czasu silny powiew (Wind.hlsl): pas pochylonej, jaśniejszej trawy.
                float t = _Time.y * _WindSpeed;
                float2 windDir = OsadaWindDir();
                float gust = sin(dot(xz, windDir) / _WindScale * 6.2832 - t * 1.7) * 0.5 + 0.5;
                gust = gust * gust;
                float flutter = sin(t * 4.3 + Hash(cell, 7) * 6.2832) * 0.25;
                float wave = OsadaGust(xz, _Time.y);
                float bend = (gust + flutter + 0.25 + wave * 2.2) * _WindStrength * OsadaWindAt(ground) * input.uv.y * input.uv.y;
                p.xz += windDir * bend * p.y;
                p.y -= bend * bend * 0.3 * p.y;

                float3 positionWS = float3(xz.x, ground - 0.05, xz.y) + p;
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                // Normalna bliżej pionu niż źdźbło: kępka świeci jak miękka całość, a nie zbiór blaszek.
                float3 bladeN = float3(input.normalOS.x * c - input.normalOS.z * s, input.normalOS.y,
                                       input.normalOS.x * s + input.normalOS.z * c);
                o.normalWS = normalize(lerp(bladeN, float3(0, 1, 0), 0.6));

                half3 baseColor = SAMPLE_TEXTURE2D_LOD(_GrassColorMap, sampler_GrassColorMap, uv, 0).rgb;
                if (_OsadaFacet.x > 0)
                    baseColor = OsadaFaceColor(OsadaFindFacet(xz).id);   // ten sam kolor co ściana ziemi pod kępką
                half shade = lerp(1 - _BaseDarkness, _TipLight, input.uv.y);
                half tint = 0.76 + Hash(cell, 8) * 0.42;
                half3 col = baseColor * shade * tint;
                // Niektóre kępki bardziej żółte (suche końce).
                col = lerp(col, col * half3(1.15, 1.05, 0.7), step(0.8, Hash(cell, 9)) * input.uv.y);
                // Odcień kępki: jedne chłodniejsze, inne cieplejsze; wysokie źdźbła mają słomiane końce.
                col *= lerp(half3(0.84, 1, 1.02), half3(1.22, 1.06, 0.74), Hash(cell, 23));
                col = lerp(col, dot(baseColor, half3(0.3, 0.59, 0.11)) * half3(1.75, 1.5, 0.8), dry * 0.6 * input.uv.y * input.uv.y);
                // W powiewie trawa się kładzie i widać jaśniejszy, srebrzysty spód źdźbeł.
                col *= 1 + wave * 0.6 * input.uv.y;
                o.color = col;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1, 1, 1, 1));
                half shadow = light.shadowAttenuation;
                half ndl = saturate(dot(n, light.direction)) * 0.75 + 0.25;
                // Prześwitywanie: patrząc pod słońce, źdźbła się żarzą.
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half back = pow(saturate(dot(-view, light.direction)), 4) * _Translucency;
                half3 lit = input.color * light.color * (ndl + back) * shadow + input.color * SampleSH(n) * OsadaAmbientCloudShade(input.positionWS);
                lit = MixFog(lit, input.fogFactor);
                return half4(lit, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}

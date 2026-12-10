// Woda (decyzje gracza: „żeby woda rzeczywiście była wodą”, „naturalnie się zachowywała”,
// jasny, nasycony, lekko stylizowany wygląd z pianą, błyskami słońca i odbiciem nieba).
//
// Jak to działa:
//   - Siatka wody ma w UV0 kierunek i prędkość nurtu (m/s, osie X i Z świata),
//     a w kolorze wierzchołka: r = jasność (za granicą mapy ciemniej), g = ile piany przy brzegu,
//     a = krycie (0 na brzegu siatki).
//   - Fale to tekstura normalnych przesuwana z nurtem w dwóch fazach, które się przenikają (flow map),
//     plus wolne fale od wiatru. Kanał alfa tej tekstury to szum piany, płynący razem z wodą.
//   - Głębokość: z tekstury głębi kamery liczymy, ile wody jest pod lustrem w pionie (do piany i brzegu)
//     i wzdłuż promienia widzenia (do koloru). Płytko woda jest jasna, turkusowa i przejrzysta, głęboko ciemniejsza.
//   - Przy brzegu woda rytmicznie podchodzi i cofa się, a za nią przesuwa się pasek piany.
//   - Światło: rozproszone z cieniami, błyski słońca (Blinn-Phong) i odbicie zależne od kąta patrzenia (Fresnel):
//     brzegi, drzewa i góry z obrazu sceny (odbicie w ekranie), a reszta to niebo.
Shader "Osada/Water"
{
    Properties
    {
        _NormalMap ("Wave normals + foam noise (A)", 2D) = "bump" {}
        _ShallowColor ("Shallow color", Color) = (0.32, 0.80, 0.76, 1)
        _DeepColor ("Deep color", Color) = (0.05, 0.34, 0.52, 1)
        _Absorption ("Depth absorption (1/m)", Float) = 0.55
        _ShallowAlpha ("Alpha at the shore", Range(0, 1)) = 0.45
        _EdgeSoftness ("Shore edge softness (m)", Float) = 0.06

        _WaveScale ("Wave size (m)", Float) = 9
        _WaveStrength ("Wave strength", Range(0, 2)) = 0.55
        _FlowCycle ("Flow cycle (s)", Float) = 2.5
        _WindSpeed ("Wind waves speed (m/s)", Float) = 0.25

        _FoamColor ("Foam color", Color) = (0.95, 0.98, 1, 1)
        _FoamDepth ("Shore foam depth (m)", Float) = 0.35
        _FoamScale ("Foam noise size (m)", Float) = 3
        _ShoreWavePeriod ("Shore wave period (s)", Float) = 4
        _ShoreWaveReach ("Shore wave reach (m of depth)", Float) = 0.05

        _SunGloss ("Sun highlight sharpness", Float) = 180
        _SunStrength ("Sun highlight strength", Float) = 1.4
        _SkyReflection ("Sky reflection", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile _ _LIGHT_COOKIES   // cienie chmur (SkyView: tekstura na świetle słońca)

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "CloudShade.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _NormalMap_ST;
                half4 _ShallowColor;
                half4 _DeepColor;
                float _Absorption;
                half _ShallowAlpha;
                float _EdgeSoftness;
                float _WaveScale;
                half _WaveStrength;
                float _FlowCycle;
                float _WindSpeed;
                half4 _FoamColor;
                float _FoamDepth;
                float _FoamScale;
                float _ShoreWavePeriod;
                float _ShoreWaveReach;
                float _SunGloss;
                half _SunStrength;
                half _SkyReflection;
            CBUFFER_END
            half _OsadaNight;   // 0 dzień, 1 noc (ustawia SkyView)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 flow : TEXCOORD0;   // nurt w m/s (X, Z świata)
                half4 color : COLOR;       // r: jasność, g: piana przy brzegu, b: woda stojąca, a: krycie przy brzegu siatki
                float2 extra : TEXCOORD1;  // x: bród (0..1)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 flow : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                half4 color : TEXCOORD4;
                half ford : TEXCOORD5;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.flow = input.flow;
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                o.color = input.color;
                o.ford = input.extra.x;
                return o;
            }

            // Próbka tekstury fal: xy normalnej (z = 1 dopisujemy później) i szum piany w alfie.
            half3 SampleWave(float2 uv)
            {
                half4 t = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv);
                return half3(t.rg * 2 - 1, t.a);
            }

            // Odbicie w ekranie: idziemy odbitym promieniem od lustra coraz dłuższymi krokami i patrzymy, czy punkt
            // schował się za czymś z obrazu sceny (tekstura głębi). Trafienie dopracowujemy połowieniem kroku.
            // Wynik: rgb barwa odbitego miejsca, a pewność (0 nic, przy brzegu ekranu i daleko zanika).
            half4 TraceReflection(float3 origin, float3 dir)
            {
                float stepLen = 1.5;
                float3 p = origin + dir * 0.5;
                float travelled = 0;
                [loop]
                for (int k = 0; k < 28; k++)
                {
                    float3 prev = p;
                    p += dir * stepLen;
                    travelled += stepLen;
                    float4 clip = TransformWorldToHClip(p);
                    if (clip.w <= 0)
                        break;
                    float2 uv = ComputeScreenPos(clip).xy / clip.w;
                    if (any(uv < 0) || any(uv > 1))
                        break;
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    float diff = clip.w - sceneEye;
                    if (diff > 0)
                    {
                        // Za grubą przeszkodą (np. punkt daleko za trzciną czy pniem bliżej kamery) to nie trafienie,
                        // ale promień idzie dalej: za przeszkodą może trafić w drzewo czy brzeg (gęste bagno).
                        if (diff > 3 + stepLen * 2)
                        {
                            stepLen *= 1.18;
                            continue;
                        }
                        float3 a = prev, b = p;
                        for (int r = 0; r < 5; r++)
                        {
                            float3 m = (a + b) * 0.5;
                            float4 mc = TransformWorldToHClip(m);
                            float2 muv = ComputeScreenPos(mc).xy / mc.w;
                            if (mc.w > LinearEyeDepth(SampleSceneDepth(muv), _ZBufferParams)) b = m; else a = m;
                        }
                        float4 bc = TransformWorldToHClip(b);
                        float2 buv = ComputeScreenPos(bc).xy / bc.w;
                        // Daleki obraz (niebo) nie jest trafieniem: niebo bierzemy z mapy otoczenia.
                        float rawDepth = SampleSceneDepth(buv);
                        #if UNITY_REVERSED_Z
                            if (rawDepth <= 0.00001) break;
                        #else
                            if (rawDepth >= 0.99999) break;
                        #endif
                        float2 edge = saturate(min(buv, 1 - buv) * 12);
                        half confidence = edge.x * edge.y * saturate(1 - travelled / 400);
                        return half4(SampleSceneColor(buv), confidence);
                    }
                    stepLen *= 1.18;
                }
                return half4(0, 0, 0, 0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 xz = input.positionWS.xz;
                float2 flow = input.flow;

                // --- Fale płynące z nurtem: dwie fazy, każda przeskakuje, gdy jej waga jest zerowa.
                float t = _Time.y / _FlowCycle;
                float phaseA = frac(t), phaseB = frac(t + 0.5);
                half wA = 1 - abs(1 - 2 * phaseA);
                float2 shiftA = flow * _FlowCycle * phaseA, shiftB = flow * _FlowCycle * phaseB;
                half3 wa = SampleWave((xz - shiftA) / _WaveScale);
                half3 wb = SampleWave((xz - shiftB) / _WaveScale + float2(0.37, 0.71));
                half2 nFlow = wa.xy * wA + wb.xy * (1 - wA);

                // Wolne fale od wiatru, także na stojącej wodzie.
                float2 wind = float2(0.8, 0.6) * _WindSpeed * _Time.y;
                half3 ww = SampleWave((xz + wind) / (_WaveScale * 2.7) + float2(0.5, 0.2));
                half speed = length(flow);
                half2 nxy = (nFlow * (1 + speed * 0.5) + ww.xy * 0.6) * _WaveStrength;
                // Woda stojąca (mokradła, kolor B): prawie gładka, tylko lekkie zmarszczki od wiatru.
                half still = input.color.b;
                nxy *= lerp(1, 0.35, still);
                // Bród (decyzja gracza: jak prawdziwy): płytka woda na kamieniach jest mocno pomarszczona.
                half ford = input.ford;
                nxy *= 1 + 0.2 * ford;
                half3 normalWS = normalize(half3(nxy.x, 1, nxy.y));

                // Szum piany płynie z wodą (osobna skala, żeby nie pokrywał się z falami).
                half fa = SampleWave((xz - shiftA) / _FoamScale + float2(0.13, 0.29)).z;
                half fb = SampleWave((xz - shiftB) / _FoamScale + float2(0.61, 0.07)).z;
                half foamNoise = fa * wA + fb * (1 - wA);

                // --- Ile wody jest pod lustrem.
                float3 toSurface = input.positionWS - _WorldSpaceCameraPos;
                float3 rayDir = normalize(toSurface);
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float eyeDiff = max(0, sceneEye - input.screenPos.w);
                float camForward = max(0.05, dot(rayDir, -UNITY_MATRIX_V[2].xyz));
                float rayDepth = eyeDiff / camForward;           // wzdłuż promienia
                float depth = rayDepth * abs(rayDir.y);           // w pionie

                // --- Fale przy brzegu: woda podchodzi i się cofa, z lekkim przesunięciem wzdłuż brzegu.
                half surge = 0.5 + 0.5 * sin(_Time.y * 6.2832 / _ShoreWavePeriod + foamNoise * 2.5);
                float shoreDepth = depth - _ShoreWaveReach * (1 - surge);

                // --- Kolor wody: od turkusu przy brzegu do ciemnego błękitu w nurcie.
                half deep = 1 - exp(-rayDepth * _Absorption * (1 + 3 * still));
                deep *= 1 - 0.6 * ford;   // bród: jaśniejsza woda, widać kamieniste dno
                half3 color = lerp(_ShallowColor.rgb, _DeepColor.rgb, deep);
                // Woda stojąca jest ciemna i mętna (brunatnozielona), bez turkusu.
                color = lerp(color, lerp(half3(0.17, 0.21, 0.14), half3(0.05, 0.09, 0.075), deep), still);
                half alpha = lerp(_ShallowAlpha, 0.96, deep);
                alpha = lerp(alpha, lerp(0.7, 0.94, deep), still);

                // --- Światło: rozproszone z cieniami.
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light light = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));
                half shadow = light.shadowAttenuation;
                half ndotl = saturate(dot(normalWS, light.direction));
                color *= SampleSH(half3(0, 1, 0)) * 0.6 * OsadaAmbientCloudShade(input.positionWS) + light.color * (0.45 + 0.55 * ndotl * shadow);

                // --- Odbicie (decyzja gracza: realistyczne odbicie w wodzie): brzeg, drzewa i góry z obrazu sceny,
                // a gdzie odbity promień nic nie trafi albo wychodzi poza ekran, niebo. Siła wg Fresnela, jak na
                // prawdziwej wodzie: z góry woda jest przejrzysta, pod małym kątem prawie lustrem.
                half3 viewWS = -rayDir;
                // Do odbicia fale są łagodniejsze niż do światła, żeby odbite brzegi drżały, a nie rozpadały się.
                half3 reflN = normalize(lerp(half3(0, 1, 0), normalWS, 0.45));
                float3 reflDir = reflect(rayDir, reflN);
                half3 sky = GlossyEnvironmentReflection(reflDir, 0.08h, 1.0h);
                sky *= 1 - 0.6 * _OsadaNight;   // nocą niebo w wodzie ciemniejsze (SkyView)
                half4 hit = TraceReflection(input.positionWS, reflDir);
                half3 reflected = lerp(sky, hit.rgb, hit.a);
                half cosV = saturate(dot(reflN, viewWS));
                half fresnel = 0.02 + 0.98 * pow(1 - cosV, 5);
                // [propozycja Claude] Trochę mocniej niż w naturze (z góry gra patrzy prawie pionowo), stojąca woda mocniej.
                // Woda bagna (decyzja gracza: poprawić odbicie na bagnach): ciemne lustro, nie mleczna tafla. Niebo
                // odbija się w niej słabiej, a brzegi, drzewa i trzciny mocniej, bo to one dają realizm.
                // Stała dokładka odbicia (żeby z góry było coś widać) na bagnie jest mała: z góry widać ciemną, torfową
                // wodę, a pod małym kątem lustro z trzcinami, drzewami i niebem (Fresnel).
                half reflection = saturate((fresnel + lerp(0.1, 0.03, still)) * _SkyReflection * 2) * (1 - 0.5 * ford);
                reflected *= lerp(1, 0.75, still * (1 - hit.a));   // niebo w ciemnej, mętnej wodzie przygaszone
                color = lerp(color, reflected, reflection);
                alpha = max(alpha, reflection);

                // --- Piana: pasek przy brzegu (idzie za falą).
                half shore = 1 - saturate(shoreDepth / _FoamDepth);
                // Siła piany (0..1) mówi, jaką część powierzchni piana zakrywa: piana pojawia się najpierw
                // tam, gdzie szum jest najwyższy, więc przy małej sile to pojedyncze strzępy, a nie biała plama.
                half shoreFoam = saturate((shore * shore * 1.4 * input.color.g - (1 - foamNoise)) * 6);
                // Biała woda (wodospad i kocioł pod nim): gdzie nurt jest bardzo szybki, piana kryje prawie wszystko.
                half white = saturate((speed - 2.5) / 2.0);
                half whiteFoam = saturate((white * 1.4 - (1 - foamNoise) * 0.8) * 3);
                // Bród: piana na kamieniach, w drobnych płatach i smugach płynących z nurtem.
                half fordFoam = saturate((ford * 0.12 - (1 - foamNoise)) * 5) * 0.7;
                half foam = max(max(shoreFoam, whiteFoam), fordFoam);
                half3 foamLit = _FoamColor.rgb * (SampleSH(half3(0, 1, 0)) * 0.5 + light.color * (0.5 + 0.5 * shadow));
                foamLit *= lerp(1, 0.8 + 0.2 * foamNoise, white);   // smugi w spadającej wodzie
                color = lerp(color, foamLit, foam);
                alpha = lerp(alpha, 1, foam);

                // --- Błyski słońca na falach (nie na pianie i nie w cieniu).
                half3 h = normalize(light.direction + viewWS);
                half nh = saturate(dot(normalWS, h));
                half spec = pow(nh, _SunGloss) * _SunStrength;
                spec += pow(nh, _SunGloss * 6) * _SunStrength * 2; // drobne iskry
                color += light.color * spec * shadow * (1 - foam);
                alpha = saturate(alpha + spec * shadow);

                // Jasność (za granicą mapy ciemniej) i miękki, ruchomy brzeg.
                color *= input.color.r;
                alpha *= saturate(shoreDepth / _EdgeSoftness);
                // Brzeg wyznacza tylko głębokość (przecięcie lustra z terenem). Wierzchołki dołożone wokół wody
                // (Grow) leżą pod gruntem, więc nie trzeba ich dodatkowo wygaszać; wygaszanie po wierzchołkach
                // rysowało brzeg w ząbki siatki co 2 m.

                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}

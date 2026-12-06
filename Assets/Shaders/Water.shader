// Woda (decyzja gracza: „żeby woda na mapie rzeczywiście była wodą”).
// Na razie: fale płynące z nurtem i kolor zależny od głębokości. Bez odbicia nieba, odblasku słońca
// i piany (decyzja gracza: „na razie nie dodawaj”).
//
// Jak to działa:
//   - Siatka wody ma w UV0 kierunek i prędkość nurtu (m/s w osiach X i Z świata). Fale to tekstura normalnych
//     przesuwana z nurtem w dwóch fazach, które się przenikają (tzw. flow map), żeby się nie rozciągała.
//     Do tego wolna, druga warstwa fal od wiatru, żeby stojąca woda też żyła.
//   - Głębokość: porównujemy odległość do dna (tekstura głębi kamery) z odległością do lustra wody.
//     Płytko woda jest jasna i przejrzysta, głęboko ciemna i nieprzejrzysta.
Shader "Osada/Water"
{
    Properties
    {
        _NormalMap ("Wave normals (tileable)", 2D) = "bump" {}
        _ShallowColor ("Shallow color", Color) = (0.36, 0.55, 0.52, 1)
        _DeepColor ("Deep color", Color) = (0.07, 0.20, 0.30, 1)
        _Absorption ("Depth absorption (1/m)", Float) = 0.9
        _ShallowAlpha ("Alpha at the shore", Range(0, 1)) = 0.35
        _EdgeSoftness ("Shore edge softness (m)", Float) = 0.12
        _WaveScale ("Wave size (m)", Float) = 9
        _WaveStrength ("Wave strength", Range(0, 2)) = 0.6
        _FlowCycle ("Flow cycle (s)", Float) = 2.5
        _WindSpeed ("Wind waves speed (m/s)", Float) = 0.25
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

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
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 flow : TEXCOORD0; // nurt w m/s (X, Z świata)
                half4 color : COLOR;     // r: jasność (za granicą mapy przyciemniona), a: 0 na brzegu siatki, 1 w wodzie
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 flow : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                half2 shade : TEXCOORD4; // x: jasność, y: krycie przy brzegu siatki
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
                o.shade = input.color.ra;
                return o;
            }

            // Normalna z tekstury: zapisana jako (n * 0.5 + 0.5) w RGB, oś Z w górę tekstury.
            half3 SampleWave(float2 uv)
            {
                half3 n = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv).rgb * 2 - 1;
                return n;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 xz = input.positionWS.xz;

                // Dwie fazy fal płynących z nurtem; każda „przeskakuje” wtedy, gdy jej waga jest zerowa.
                float t = _Time.y / _FlowCycle;
                float phaseA = frac(t), phaseB = frac(t + 0.5);
                float2 shift = input.flow * _FlowCycle / _WaveScale;
                float2 uv = xz / _WaveScale;
                half3 nA = SampleWave(uv - shift * phaseA);
                half3 nB = SampleWave(uv - shift * phaseB + float2(0.37, 0.71));
                half wA = 1 - abs(1 - 2 * phaseA);
                half3 nFlow = nA * wA + nB * (1 - wA);

                // Wolne fale od wiatru (także na stojącej wodzie), w innej skali, żeby nie było widać powtórzeń.
                float2 wind = float2(0.8, 0.6) * _WindSpeed * _Time.y;
                half3 nWind = SampleWave(xz / (_WaveScale * 2.7) + wind / (_WaveScale * 2.7) + float2(0.5, 0.2));

                half3 n = half3(nFlow.xy + nWind.xy * 0.6, 1);
                n.xy *= _WaveStrength;
                half3 normalWS = normalize(half3(n.x, n.z, n.y));

                // Grubość wody wzdłuż promienia widzenia.
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float thickness = max(0, sceneDepth - input.screenPos.w);

                half deep = 1 - exp(-thickness * _Absorption);
                half3 color = lerp(_ShallowColor.rgb, _DeepColor.rgb, deep);
                half alpha = lerp(_ShallowAlpha, 1, deep);
                alpha *= saturate(thickness / _EdgeSoftness); // miękki brzeg zamiast ostrej krawędzi
                alpha *= saturate(input.shade.y * 2);         // brzeg siatki gaśnie, bez kanciastych schodków

                // Oświetlenie: tylko rozproszone (bez połysku), z cieniami.
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light light = GetMainLight(shadowCoord);
                half ndotl = saturate(dot(normalWS, light.direction));
                half3 lit = SampleSH(normalWS) + light.color * ndotl * light.shadowAttenuation;
                color *= lit * input.shade.x;

                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}

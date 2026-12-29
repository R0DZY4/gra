// Woda spadająca z progu (WaterView.Falls): przejrzysta, turkusowa tafla, a przed nią osobne białe i bladoniebieskie pasma.
// UV0: x w poprzek progu, y w dół spadku (m). UV1: x położenie w poprzek pasma (-1..1), y rodzaj (0 tafla, 1 pasmo,
// 3 spadający płatek, 4 płat piany na wodzie, 5 kropla). Cząsteczki (3–5) porusza Vert: UV0 to wtedy róg kształtu (m), UV2 to ruch
// (faza, obiegi na sekundę, zasięg, położenie w poprzek), a UV3 próg (kierunek w dół rzeki, zasięg spadania, wysokość).
// Tafla: piana z rzeki płynie po niej dalej (RiverFoam). UV2 to wtedy nurt (x, z), siła nurtu do wyglądu i ilość piany, a UV4 punkt
// krawędzi progu (x, z) i odległość od brzegu.
// Kolor: r jasność, g jak bardzo pasmo jest białe (0 = bladoniebieskie). Światło liczone jak w Osada/Water.
Shader "Osada/Waterfall"
{
    Properties
    {
        _NormalMap ("Wave normals + foam noise (A)", 2D) = "bump" {}
        _ShallowColor ("Shallow color", Color) = (0.36, 0.76, 0.62, 1)
        _DeepColor ("Deep color", Color) = (0.07, 0.33, 0.42, 1)
        _FoamColor ("Foam color", Color) = (0.95, 0.98, 1, 1)
        _RiverFoamColor ("River foam color", Color) = (0.95, 0.98, 1, 1)
        _PaleColor ("Pale strand color", Color) = (0.66, 0.85, 0.87, 1)
        _FallSpeed ("Fall speed (m/s)", Float) = 3
        _SheetColor ("Sheet color", Color) = (0.31, 0.64, 0.67, 1)
        _SheetAlpha ("Sheet alpha", Range(0, 1)) = 0.8
    }
    SubShader
    {
        // Po rzece: tafla wisi przed kotłem i zasłania jego wodę.
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+1" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Waterfall"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile _ _LIGHT_COOKIES

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/CloudShade.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _NormalMap_ST;
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                half4 _RiverFoamColor;
                half4 _PaleColor;
                half4 _SheetColor;
                float _FallSpeed;
                half _SheetAlpha;
            CBUFFER_END
            half _OsadaNight;   // 0 dzień, 1 noc (ustawia SkyView)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 strand : TEXCOORD1;
                float4 motion : TEXCOORD2;
                float4 fall : TEXCOORD3;
                float4 river : TEXCOORD4;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float2 strand : TEXCOORD2;
                half3 normalWS : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                half4 color : TEXCOORD5;
                float4 water : TEXCOORD6;
                float4 river : TEXCOORD7;
                nointerpolation float4 fall : TEXCOORD8;
            };

            // Droga wody w poziomie za krawędzią progu; ten sam łuk co siatka tafli (WaterView.Falls, Out).
            float Over(float t, float reach)
            {
                float left = 1 - t;
                return t < 0 ? 2.7 * reach * t : reach * (0.85 * (1 - left * left * left) + 0.15 * t);
            }

            // Miejsce wierzchołka cząsteczki w tej chwili.
            float3 Fly(Attributes input)
            {
                float t = frac(input.motion.x + _Time.y * input.motion.y);
                float3 down = float3(input.fall.x, 0, input.fall.y), side = float3(-input.fall.y, 0, input.fall.x);
                float2 corner = input.uv;
                if (input.strand.y < 3.5)   // płatek: leci po łuku wody i układa się wzdłuż niego
                {
                    // Wyrasta jeszcze na rzece i razem z nią przelewa się przez krawędź.
                    float grown = smoothstep(0, 0.35, t);
                    t = t * 1.25 - 0.25;
                    float drop = max(t, 0), left = 1 - drop;
                    float3 along = normalize(down * input.fall.z * (2.55 * left * left + 0.15) - float3(0, 2 * input.fall.w * drop, 0));
                    return input.positionOS.xyz + down * (Over(t, input.fall.z) + 0.18 * saturate(drop * 6))
                           + float3(0, 0.1 * (1 - saturate(drop * 6)) - input.fall.w * drop * drop, 0)
                           + (side * corner.x + along * corner.y) * grown;
                }
                if (input.strand.y < 4.5)   // płat piany: odpływa i maleje
                    return input.positionOS.xyz + down * (0.1 + t * input.motion.z) + side * (input.motion.w * 0.2 * t) + float3(0, 0.05, 0)
                           + (side * corner.x + down * corner.y) * max(0.05, 1.15 - t);
                // kropla: łuk w górę i do przodu, zwrócona do kamery
                float3 centre = input.positionOS.xyz + down * (0.2 + t * input.motion.z) + float3(0, 4 * input.motion.z * t * (1 - t), 0);
                return centre + UNITY_MATRIX_V[0].xyz * corner.x + UNITY_MATRIX_V[1].xyz * corner.y;
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 position = input.positionOS.xyz;
                if (input.strand.y > 2.5)
                    position = Fly(input);
                VertexPositionInputs p = GetVertexPositionInputs(position);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = input.uv;
                o.strand = input.strand;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                o.color = input.color;
                o.water = input.motion;
                o.river = input.river;
                o.fall = input.fall;
                return o;
            }

            half Noise(float2 uv) { return SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv).a; }

            half Streak(float2 p, float2 dir)
            {
                half sum = 0;
                [unroll]
                for (int k = -3; k <= 3; k++)
                    sum += Noise((p + dir * (k * 1.7)) / 22.0);
                return sum / 7;
            }

            // Piana rzeki przelewająca się przez próg: te same wzory, liczby i miejsca co w Osada/Water (_FlowCycle 2,5, _FoamScale 3,
            // _FoamDepth 0,35), więc nad krawędzią tafla ma dokładnie tę pianę, którą zakrywa. Za krawędzią wzór płynie dalej w dół
            // i rozciąga się, bo woda przyspiesza.
            half RiverFoam(Varyings input)
            {
                float y = input.uv.y;   // m drogi wody za krawędzią
                float2 xz = input.river.xy + input.fall.xy * (y < 0 ? y : 3 * log(1 + y / 3));
                float2 flow = input.water.xy;
                half speed = input.water.z;
                const float cycle = 2.5;
                float t = _Time.y / cycle, phaseA = frac(t), phaseB = frac(t + 0.5);
                half wA = 1 - abs(1 - 2 * phaseA);
                half noise = Noise((xz - flow * cycle * phaseA) / 3 + float2(0.13, 0.29)) * wA
                           + Noise((xz - flow * cycle * phaseB) / 3 + float2(0.61, 0.07)) * (1 - wA);

                // Przy brzegu: na rzece z głębokości, od krawędzi z odległości od brzegu, bo pod taflą nie ma już dna.
                float3 ray = input.positionWS - _WorldSpaceCameraPos;
                float eye = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float scene = LinearEyeDepth(SampleSceneDepth(input.positionCS.xy / _ScaledScreenParams.xy), _ZBufferParams);
                float depth = max(0, scene - eye) / max(eye, 0.05) * abs(ray.y);
                half force = smoothstep(0.3, 0.8, speed);
                half byDepth = 1 - saturate(depth / (0.35 * lerp(0.8, 1.8, force)));
                half byEdge = 0.74 * (1 - saturate(input.river.z / 5));
                half shore = lerp(byDepth, byEdge, smoothstep(-5, -1.5, y));
                half patches = smoothstep(0.35, 0.75, Noise(xz / 90 + float2(0.41, 0.17)));
                half amount = lerp(0.35 + 0.75 * patches, 0.65 + 0.75 * patches, force) * input.water.w;
                half foam = saturate((shore * shore * amount - (1 - noise)) * 6);

                // W nurcie: pasma piany z bystrzy.
                float2 dir = flow / max(length(flow), 0.001);
                float longCycle = cycle * 1.7, s = _Time.y / longCycle, a = frac(s), b = frac(s + 0.5);
                half sA = 1 - abs(1 - 2 * a);
                half raw = Streak(xz - flow * longCycle * a, dir) * sA + Streak(xz - flow * longCycle * b + float2(7.3, 13.1), dir) * (1 - sA);
                raw = 0.55 + (raw - 0.55) / sqrt(sA * sA + (1 - sA) * (1 - sA));
                half streak = smoothstep(0.42, 0.7, raw);
                foam = max(foam, saturate((smoothstep(1.2, 2.6, speed) * 0.75 - (1 - streak * noise)) * 4) * 0.8);

                // Niżej przejmują ją pasma i płatki.
                return foam * (1 - smoothstep(0.15, 0.6, y / max(input.fall.w, 3)));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float kind = input.strand.y;
                float fall = input.uv.y - _Time.y * _FallSpeed;
                // Szum wyciągnięty w dół spadku i płynący z wodą.
                half wide = Noise(float2(input.uv.x / 5.0, fall / 16.0));
                half fine = Noise(float2(input.uv.x / 2.2 + 0.37, fall / 9.0 + 0.61));

                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1, 1, 1, 1));
                half3 sky = SampleSH(half3(0, 1, 0));
                half3 n = normalize(input.normalWS + half3(0, 0.0001, 0));
                n = n.y < 0 ? -n : n;
                half ndotl = saturate(dot(n, light.direction));
                half3 waterLight = sky * 0.6 * OsadaAmbientCloudShade(input.positionWS) + light.color * (0.45 + 0.55 * ndotl * light.shadowAttenuation);
                half3 foamLight = sky * 0.5 + light.color * (0.5 + 0.5 * light.shadowAttenuation);

                half3 color;
                half alpha;
                if (kind < 0.5)
                {
                    // Na krawędzi woda ma jeszcze barwę rzeki, a turkus przychodzi dopiero w spadku.
                    half fallen = smoothstep(-0.5, 5.0, input.uv.y);
                    half3 water = lerp(lerp(_ShallowColor.rgb, _DeepColor.rgb, 0.58), _SheetColor.rgb, fallen);
                    color = water * (0.85 + 0.3 * wide) * waterLight;
                    // Jak na rzece: trochę odbitego nieba, najwięcej tam, gdzie tafla dopiero się przegina.
                    half3 view = normalize(_WorldSpaceCameraPos - input.positionWS);
                    half3 mirrored = GlossyEnvironmentReflection(reflect(-view, n), 0.3h, 1.0h);
                    color = lerp(color, mirrored * (1 - 0.6 * _OsadaNight), 0.12 + 0.06 * saturate(n.y));
                    alpha = _SheetAlpha + 0.1 * (fine - 0.5) + 0.2 * saturate(n.y);
                    alpha = max(alpha, 1 - smoothstep(1, 4, input.uv.y));   // na przegięciu kryje, żeby nie prześwitywał koniec siatki rzeki
                    half foam = RiverFoam(input);
                    color = lerp(color, lerp(_RiverFoamColor.rgb, _FoamColor.rgb, saturate(input.uv.y / 3)) * foamLight, foam);
                    alpha = lerp(alpha, 1, foam);
                }
                else
                {
                    color = lerp(_PaleColor.rgb, _FoamColor.rgb, input.color.g) * foamLight * (0.9 + 0.1 * wide);
                    // Czyste krawędzie jak na makiecie: kształt daje sama siatka.
                    alpha = 1;
                }
                color *= input.color.r;
                color = MixFog(color, input.fogFactor);
                return half4(color, saturate(alpha * input.color.a));
            }
            ENDHLSL
        }
    }
    FallBack Off
}

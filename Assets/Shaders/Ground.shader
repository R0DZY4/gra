// Ziemia low-poly (decyzja gracza z 2026-12-28: teren w stylu drzew, wersja delikatna; wcześniej drobna, realistyczna faktura).
//
// Jak to działa:
//   - Kształt terenu się nie zmienia. Ściany (nieregularne trójkąty) istnieją tylko w cieniowaniu i kolorze: Facets.hlsl.
//   - _ColorMap to kolor terenu (1 piksel = 1 m na mapie), _MaterialMap mówi, z czego jest ziemia: R ziemia, G skała,
//     B śnieg, A żwir, a reszta to trawa. Liczy je MapView. Ściana bierze z nich jeden kolor.
//   - Bardzo daleko, gdy ściana ma kilka pikseli, płynnie przechodzi w gładki kolor z mapy, żeby nic nie migotało.
//
// Teren Unity rysuje ten shader bez instancingu (Terrain.drawInstanced = false), więc w UV0 dostajemy
// położenie na terenie 0..1, a normalne są w wierzchołkach.
Shader "Osada/Ground"
{
    Properties
    {
        _ColorMap ("Color map", 2D) = "white" {}
        _MaterialMap ("Material weights (R soil, G rock, B snow, A gravel)", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-100" "RenderPipeline" = "UniversalPipeline" "TerrainCompatible" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_ColorMap);       SAMPLER(sampler_ColorMap);
        TEXTURE2D(_MaterialMap);    SAMPLER(sampler_MaterialMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _ColorMap_ST;
            float4 _MaterialMap_ST;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Ground"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile _ _LIGHT_COOKIES   // cienie chmur (SkyView: tekstura na świetle słońca)
            #pragma multi_compile_local _ _OSADA_CAVE   // ziemia przy jaskini (CaveMesh): kolor i płaskie ściany z wierzchołków

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "CloudShade.hlsl"
            #include "Wind.hlsl"
            #include "Facets.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            #if _OSADA_CAVE
                float4 color : COLOR;       // rgb: kolor, a: ile go jest (reszta z mapy)
                float2 extra : TEXCOORD1;   // x: ile płaskiej ściany, y: jasność
            #endif
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            #if _OSADA_CAVE
                float4 color : TEXCOORD4;
                float2 extra : TEXCOORD5;
            #endif
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
            #if _OSADA_CAVE
                o.color = input.color;
                o.extra = input.extra;
            #endif
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 pos = input.positionWS;
                half3 macro = SAMPLE_TEXTURE2D(_ColorMap, sampler_ColorMap, input.uv).rgb;
                half4 m = SAMPLE_TEXTURE2D(_MaterialMap, sampler_MaterialMap, input.uv);
                float3 dx = ddx(pos), dy = ddy(pos);
                float pixel = max(length(dx.xz), length(dy.xz));                 // m terenu na piksel
                float pixelMean = sqrt(length(dx.xz) * length(dy.xz));           // to samo, uśrednione pod małym kątem
                half near = _OsadaFacet.x > 0 ? saturate(_OsadaFacet.x / max(pixelMean, 1e-4) * 0.25 - 0.5) : 0;
                float2 gustAt = pos.xz;
                half3 albedo = macro;
                half grass = saturate(1 - m.r - m.g - m.b - m.a), snow = m.b;
                float3 normalWS = n;
                [branch] if (near > 0)
                {
                    OsadaFacet facet = OsadaFindFacet(pos.xz);
                    if (OsadaFaceStored(facet.id) && OsadaFaceStored(facet.neighbour))
                    {
                        OsadaFace face = OsadaLoadFace(facet.id);
                        // Wygładzona krawędź: domieszka sąsiada.
                        float across = saturate(0.5 - facet.edge / max(pixel, 1e-4));
                        [branch] if (across > 0)
                        {
                            OsadaFace other = OsadaLoadFace(facet.neighbour);
                            face.color = lerp(face.color, other.color, across);
                            face.normal = lerp(face.normal, other.normal, across);
                            face.grass = lerp(face.grass, other.grass, across);
                            face.snow = lerp(face.snow, other.snow, across);
                        }
                        albedo = lerp(macro, face.color, near);
                        normalWS = normalize(lerp(n, face.normal, near));
                        grass = lerp(grass, face.grass, near);
                        snow = lerp(snow, face.snow, near);
                        gustAt = lerp(pos.xz, (facet.v0 + facet.v1 + facet.v2) / 3, near);
                    }
                }

            #if _OSADA_CAVE
                normalWS = normalize(lerp(normalWS, n, input.extra.x));
                albedo = lerp(albedo, input.color.rgb, input.color.a) * input.extra.y;
                grass *= 1 - input.color.a;
                snow *= 1 - input.color.a;
            #endif

                // Powiew przechodzący przez łąkę (Wind.hlsl): pas trawy pochylonej z wiatrem jest jaśniejszy,
                // srebrzysty, i widać go też z daleka, gdzie źdźbeł już nie rysujemy.
                half gust = OsadaGust(gustAt, _Time.y) * grass;
                albedo *= 1 + gust * half3(0.28, 0.3, 0.26);

                // Światło liczymy sami (rozproszone + odbicie nieba + lekki połysk śniegu): dane o świetle,
                // które Unity podaje zwykłym obiektom, przy terenie rysowanym bez instancingu bywają puste.
                Light light = GetMainLight(TransformWorldToShadowCoord(pos), pos, half4(1, 1, 1, 1));
                half3 ambient = SampleSH(normalWS) * OsadaAmbientCloudShade(pos);
                half aoDirect = 1, aoIndirect = 1;
            #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
                aoDirect = ao.directAmbientOcclusion;
                aoIndirect = ao.indirectAmbientOcclusion;
            #endif
                half ndl = saturate(dot(normalWS, light.direction));
                half3 color = albedo * (light.color * ndl * light.shadowAttenuation * aoDirect + ambient * aoIndirect);
                // Śnieg lekko błyszczy w słońcu.
                float3 view = GetWorldSpaceNormalizeViewDir(pos);
                half spec = pow(saturate(dot(normalWS, normalize(light.direction + view))), 40) * 0.25 * snow;
                color += light.color * spec * light.shadowAttenuation;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirection = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            Varyings NormalsVert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }

        // Liczenie ścian do tekstur, raz na mapę (MapView.BakeFacets). Znacznik LightMode sprawia, że nie rysuje ich kamera.
        Pass
        {
            Name "BakeFaceColor"
            Tags { "LightMode" = "OsadaBake" }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex BakeVert
            #pragma fragment BakeColorFrag
            #include "FacetBake.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "BakeFaceShape"
            Tags { "LightMode" = "OsadaBake" }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex BakeVert
            #pragma fragment BakeShapeFrag
            #include "FacetBake.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}

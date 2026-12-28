// Ziemia (decyzja gracza: teren ma wyglądać jak z prawdziwego świata).
//
// Jak to działa:
//   - _ColorMap to kolor dużych płatów terenu (1 piksel = 1 m na mapie): odcienie trawy, las, skała w warstwach,
//     śnieg, dno rzeki. Liczy go MapView, jak dotąd.
//   - _MaterialMap mówi, z czego jest ziemia w danym miejscu: R ziemia, G skała, B śnieg, A żwir, a reszta to trawa.
//   - Z bliska na kolor nakładamy drobne tekstury tych warstw (GroundTextures): mnożą kolor i dodają
//     nierówności, które wydobywa światło. Na granicach warstwy mieszają się według wysokości faktury
//     (np. kamienie wystają ponad trawę), a nie równym przenikaniem.
//   - Skała na stromych ścianach jest rzutowana z trzech stron, żeby się nie rozciągała.
//   - Z daleka drobne tekstury zanikają (i tak ich nie widać, a powtarzanie się wzoru byłoby widoczne).
//
// Teren Unity rysuje ten shader bez instancingu (Terrain.drawInstanced = false), więc w UV0 dostajemy
// położenie na terenie 0..1, a normalne są w wierzchołkach.
Shader "Osada/Ground"
{
    Properties
    {
        _ColorMap ("Color map", 2D) = "white" {}
        _MaterialMap ("Material weights (R soil, G rock, B snow, A gravel)", 2D) = "black" {}
        _DetailAlbedo ("Detail albedo array", 2DArray) = "" {}
        _DetailNormals ("Detail normals array", 2DArray) = "" {}
        _TileA ("Tile meters: grass, soil, rock, snow", Vector) = (3, 4, 16, 7)
        _TileB ("Tile meters: gravel", Vector) = (3, 0, 0, 0)
        _DetailStrength ("Detail strength", Range(0, 1)) = 1
        _DetailFar ("Detail fade distance (m)", Float) = 450
        _BlendDepth ("Height blend depth", Range(0.01, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-100" "RenderPipeline" = "UniversalPipeline" "TerrainCompatible" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_ColorMap);       SAMPLER(sampler_ColorMap);
        TEXTURE2D(_MaterialMap);    SAMPLER(sampler_MaterialMap);
        TEXTURE2D_ARRAY(_DetailAlbedo);  SAMPLER(sampler_DetailAlbedo);
        TEXTURE2D_ARRAY(_DetailNormals); SAMPLER(sampler_DetailNormals);

        CBUFFER_START(UnityPerMaterial)
            float4 _ColorMap_ST;
            float4 _MaterialMap_ST;
            float4 _TileA;
            float4 _TileB;
            half _DetailStrength;
            float _DetailFar;
            half _BlendDepth;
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "CloudShade.hlsl"
            #include "Wind.hlsl"
            #include "Facets.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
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
                return o;
            }

            // Próbka warstwy rzutowanej z góry: mnożnik koloru (rgb) i wysokość (a), oraz nierówność (xy, z).
            void SampleTop(float2 xz, int layer, float tile, out half4 albedo, out half3 normalTS)
            {
                float2 uv = xz / tile;
                albedo = SAMPLE_TEXTURE2D_ARRAY(_DetailAlbedo, sampler_DetailAlbedo, uv, layer);
                normalTS = SAMPLE_TEXTURE2D_ARRAY(_DetailNormals, sampler_DetailNormals, uv, layer).xyz * 2 - 1;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 pos = input.positionWS;
                half3 macro = SAMPLE_TEXTURE2D(_ColorMap, sampler_ColorMap, input.uv).rgb;
                half4 m = SAMPLE_TEXTURE2D(_MaterialMap, sampler_MaterialMap, input.uv);
                half w[5] = { saturate(1 - m.r - m.g - m.b - m.a), m.r, m.g, m.b, m.a };

                float dist = distance(pos, _WorldSpaceCameraPos);
                half fade = saturate(1 - (dist - _DetailFar * 0.4) / (_DetailFar * 0.6)) * _DetailStrength;

                float pixel = max(length(ddx(pos.xz)), length(ddy(pos.xz)));   // m terenu na piksel
                float2 gustAt = pos.xz;
                half3 albedo = macro;
                float3 normalWS = n;
                if (_OsadaFacet.x > 0)
                {
                    // Ziemia low-poly (Facets.hlsl). Z daleka, gdy trójkąt ma kilka pikseli, zostaje gładka ziemia: nic nie migocze.
                    OsadaFacet facet = OsadaFindFacet(pos.xz);
                    OsadaFace face = OsadaShadeFacet(facet.id);
                    float across = saturate(0.5 - facet.edge / max(pixel, 1e-4));   // wygładzona krawędź: domieszka sąsiada
                    if (across > 0)
                    {
                        OsadaFace other = OsadaShadeFacet(facet.neighbour);
                        face.color = lerp(face.color, other.color, across);
                        face.material = lerp(face.material, other.material, across);
                        face.normal = lerp(face.normal, other.normal, across);
                        face.center = lerp(face.center, other.center, across);
                    }
                    half near = saturate(_OsadaFacet.x / max(pixel, 1e-4) * 0.25 - 0.5);
                    albedo = lerp(macro, face.color, near);
                    m = lerp(m, face.material, near);
                    normalWS = normalize(lerp(n, face.normal, near));
                    gustAt = lerp(pos.xz, face.center, near);
                    fade = 1;
                }
                else if (fade > 0.001)
                {
                    // Wektory styczne terenu: oś X świata i oś Z świata, położone na zboczu.
                    float3 t = normalize(float3(n.y, -n.x, 0));
                    float3 b = cross(t, n);
                    float tiles[5] = { _TileA.x, _TileA.y, _TileA.z, _TileA.w, _TileB.x };

                    half4 alb[5];
                    half3 nrm[5];
                    [unroll] for (int k0 = 0; k0 < 5; k0++)
                    {
                        int k = k0;
                        if (k == 2)
                            continue;
                        SampleTop(pos.xz, k, tiles[k], alb[k], nrm[k]);
                    }

                    // Skała z trzech stron (wagi według kierunku zbocza).
                    float3 tw = pow(abs(n), 4);
                    tw /= (tw.x + tw.y + tw.z);
                    float rockTile = tiles[2];
                    half4 ax = SAMPLE_TEXTURE2D_ARRAY(_DetailAlbedo, sampler_DetailAlbedo, pos.zy / rockTile, 2);
                    half4 ay = SAMPLE_TEXTURE2D_ARRAY(_DetailAlbedo, sampler_DetailAlbedo, pos.xz / rockTile, 2);
                    half4 az = SAMPLE_TEXTURE2D_ARRAY(_DetailAlbedo, sampler_DetailAlbedo, pos.xy / rockTile, 2);
                    alb[2] = ax * tw.x + ay * tw.y + az * tw.z;
                    half3 nx = SAMPLE_TEXTURE2D_ARRAY(_DetailNormals, sampler_DetailNormals, pos.zy / rockTile, 2).xyz * 2 - 1;
                    half3 ny = SAMPLE_TEXTURE2D_ARRAY(_DetailNormals, sampler_DetailNormals, pos.xz / rockTile, 2).xyz * 2 - 1;
                    half3 nz = SAMPLE_TEXTURE2D_ARRAY(_DetailNormals, sampler_DetailNormals, pos.xy / rockTile, 2).xyz * 2 - 1;
                    // Nierówności skały od razu w świecie (metoda „whiteout” dla trzech rzutów).
                    float3 rockN = normalize(
                        tw.x * float3(abs(nx.z) * n.x, nx.y + n.y, nx.x + n.z) +
                        tw.y * float3(ny.x + n.x, abs(ny.z) * n.y, ny.y + n.z) +
                        tw.z * float3(nz.x + n.x, nz.y + n.y, abs(nz.z) * n.z));
                    nrm[2] = half3(0, 0, 1);

                    // Mieszanie według wysokości faktury.
                    half best = 0;
                    half hgt[5];
                    [unroll] for (int k1 = 0; k1 < 5; k1++)
                    {
                        int k = k1;
                        hgt[k] = w[k] > 0.001 ? alb[k].a + w[k] * 1.5 : -10;
                        best = max(best, hgt[k]);
                    }
                    half sum = 0;
                    half bw[5];
                    [unroll] for (int k2 = 0; k2 < 5; k2++)
                    {
                        int k = k2;
                        bw[k] = max(hgt[k] - best + _BlendDepth, 0);
                        sum += bw[k];
                    }
                    half3 mult = 0;
                    float3 detailN = 0;
                    [unroll] for (int k3 = 0; k3 < 5; k3++)
                    {
                        int k = k3;
                        half bk = bw[k] / max(sum, 1e-4);
                        mult += alb[k].rgb * 2 * bk;
                        if (k == 2)
                            detailN += rockN * bk;
                        else
                            detailN += normalize(t * nrm[k].x + b * nrm[k].y + n * nrm[k].z) * bk;
                    }
                    albedo = macro * lerp(1, mult, fade);
                    normalWS = normalize(lerp(n, normalize(detailN), fade));
                }

                // Powiew przechodzący przez łąkę (Wind.hlsl): pas trawy pochylonej z wiatrem jest jaśniejszy,
                // srebrzysty, i widać go też z daleka, gdzie źdźbeł już nie rysujemy.
                half gust = OsadaGust(gustAt, _Time.y) * saturate(1 - m.r - m.g - m.b - m.a);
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
                half spec = pow(saturate(dot(normalWS, normalize(light.direction + view))), 40) * 0.25 * m.b * fade;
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
    }
    FallBack Off
}

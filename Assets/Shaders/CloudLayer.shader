// Warstwa chmur widziana z góry (decyzja gracza: po pełnym oddaleniu kamery chmury są widoczne, jakby się wyszło
// ponad chmury). Kilka poziomych płatów na wysokości chmur (Clouds.hlsl), każdy wyżej rzadszy: z góry chmury mają
// grubość. Płaty są widoczne tylko od góry (Cull Back); spod chmur chmury rysuje niebo (Osada/Sky) tą samą funkcją.
// Kolor wierzchołka R: numer płatu (0..1). Barwy chmur ustawia SkyView (te same co na niebie).
Shader "Osada/CloudLayer"
{
    Properties
    {
        _Opacity ("Opacity", Range(0, 1)) = 0.9
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CloudLayer"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Clouds.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Opacity;
            CBUFFER_END

            half4 _CloudLightColor, _CloudShadeColor;
            float4 _CloudSunDir;

            struct Attributes { float3 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half layer : TEXCOORD1; half fogFactor : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.layer = v.color.r;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 xz = i.positionWS.xz;
                float d = CloudDensity(xz, 6);
                // Wyższe płaty tylko w grubszym środku chmury: chmura ma kopułę.
                float threshold = 0.05 + i.layer * 0.5;
                half a = smoothstep(threshold, threshold + 0.3, d);
                if (a <= 0.001)
                    discard;
                // Kłęby na wierzchu: drobny szum płynący razem z chmurą.
                float billow = CloudFbm((xz + _CloudOffset.xy) / 90.0 + 7.1, 4);
                // Strona od słońca jaśniejsza, od cienia ciemniejsza; wyższe płaty i środek chmury jaśniejsze.
                float2 toSun = normalize(_CloudSunDir.xz + 1e-4);
                float ahead = CloudDensity(xz + toSun * 120, 4);
                half lit = saturate(0.02 + i.layer * 0.4 + d * 0.3 + (d - ahead) * 2.0 + (billow - 0.5) * 1.5);
                half3 color = lerp(_CloudShadeColor.rgb * 0.7, _CloudLightColor.rgb, lit);
                // Kamera przechodząca przez chmury: płat tuż przy niej zanika, a nie przecina obrazu ostrą krawędzią.
                float above = GetCameraPositionWS().y - i.positionWS.y;
                a *= saturate(above / 60) * _Opacity * saturate(0.75 + billow * 0.5);
                return half4(MixFog(color, i.fogFactor), a);
            }
            ENDHLSL
        }
    }
}

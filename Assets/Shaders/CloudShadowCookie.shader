// Cienie chmur (decyzja gracza): tekstura na świetle słońca (light cookie URP), liczona co klatkę z warstwy chmur
// (Clouds.hlsl). Dla każdego punktu tekstury bierzemy promień światła, szukamy, gdzie przecina wysokość chmur,
// i patrzymy, czy jest tam chmura. Cień pada więc dokładnie tam, gdzie chmura zasłania słońce (albo księżyc),
// a tekstura działa we wszystkich shaderach, także drzew (URP Lit).
//
// SkyView rysuje ją przez Graphics.Blit. _LightToWorld: macierz światła (lokalna → świat), _CookieCenter: środek
// obszaru w układzie światła (xy), _CookieSize: bok obszaru (m).
Shader "Hidden/Osada/CloudShadowCookie"
{
    Properties
    {
        _ShadowStrength ("Shadow strength", Float) = 0.42
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Clouds.hlsl"

            float4x4 _LightToWorld;
            float4 _CookieCenter;
            float _CookieSize;
            float _ShadowStrength;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 local = _CookieCenter.xy + (i.uv - 0.5) * _CookieSize;
                float3 origin = mul(_LightToWorld, float4(local, 0, 1)).xyz;
                float3 forward = normalize(mul(_LightToWorld, float4(0, 0, 1, 0)).xyz);
                float t = (_CloudHeight - origin.y) / min(forward.y, -0.01);
                float3 p = origin + forward * t;
                float cloud = CloudDensity(p.xz, 4);
                half v = 1 - _ShadowStrength * cloud;
                return half4(v, v, v, 1);
            }
            ENDHLSL
        }
    }
}

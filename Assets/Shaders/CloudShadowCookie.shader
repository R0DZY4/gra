// Cienie chmur (decyzja gracza): tekstura na świetle słońca (light cookie URP), liczona co klatkę.
// Przebieg 0 rysuje bryły chmur (CloudField) widziane od strony światła, przebieg 1 lekko rozmywa brzegi i ustala siłę
// cienia. Cień pada więc dokładnie tam, gdzie chmura zasłania słońce (albo księżyc), ma jej kształt, a tekstura
// działa we wszystkich shaderach, także drzew (URP Lit).
//
// SkyView ustawia: _WorldToLight: macierz świata do układu światła, _CookieCenter: środek obszaru w układzie światła (xy),
// _CookieSize: bok obszaru (m).
Shader "Hidden/Osada/CloudShadowCookie"
{
    Properties
    {
        _MainTex ("Clouds seen from the light", 2D) = "black" {}
        _ShadowStrength ("Shadow strength", Float) = 0.42
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            Name "Clouds"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4x4 _WorldToLight;
            float4 _CookieCenter;
            float _CookieSize;

            struct Attributes { float3 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };

            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float2 local = mul(_WorldToLight, float4(TransformObjectToWorld(v.positionOS), 1)).xy;
                float2 clip = (local - _CookieCenter.xy) / _CookieSize * 2;
            #if UNITY_UV_STARTS_AT_TOP
                clip.y = -clip.y;
            #endif
                return float4(clip, 0.5, 1);
            }

            half4 Frag() : SV_Target
            {
                return 1;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Soften"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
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
                half cloud = 0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                        cloud += SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, i.uv + float2(x, y) * 1.5 * _MainTex_TexelSize.xy, 0).r;
                half v = 1 - _ShadowStrength * cloud / 9;
                return half4(v, v, v, 1);
            }
            ENDHLSL
        }
    }
}

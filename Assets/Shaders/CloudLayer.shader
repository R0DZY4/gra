// Chmury low-poly [decyzja gracza z 2026-12-29]: kanciaste bryły z płaskimi ściankami (CloudField), widoczne z dołu,
// z boku i z góry. Jasny wierzch, chłodny, szary spód, ścianki od słońca jaśniejsze; barwy zmieniają się z porą dnia.
// Zastąpiły miękkie chmury liczone promieniem przez warstwę (decyzja z 2026-12-10).
// Tuż przy kamerze i na granicy widoczności chmura płynnie zanika, więc przelot nie zasłania widoku: przebieg Depth zapisuje
// najbliższą ściankę, a przebieg Clouds maluje tylko ją (bez prześwitywania dalszych kłębów).
Shader "Osada/CloudLayer"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        half4 _CloudLightColor, _CloudShadeColor, _CloudSunColor;
        float4 _CloudSunDir;
        float _CloudRadius, _OsadaNight;

        struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            nointerpolation float3 normalWS : TEXCOORD1;
            float height : TEXCOORD2;               // 0 spód chmury, ok. 0,5 wierzch
        };

        Varyings Vert(Attributes v)
        {
            Varyings o;
            UNITY_SETUP_INSTANCE_ID(v);
            o.positionWS = TransformObjectToWorld(v.positionOS);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.height = v.positionOS.y;
            return o;
        }

        // Tuż przy kamerze i na granicy widoczności chmura zanika.
        float Visible(float3 positionWS)
        {
            float3 cam = GetCameraPositionWS();
            return saturate((length(positionWS - cam) - 120) / 350) * saturate((_CloudRadius - length(positionWS.xz - cam.xz)) / 1300);
        }
        ENDHLSL

        Pass
        {
            Name "Depth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ZTest LEqual
            Cull Back
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            #pragma multi_compile_instancing

            half4 FragDepth(Varyings i) : SV_Target
            {
                clip(Visible(i.positionWS) - 0.01);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Clouds"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Equal
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            half4 Frag(Varyings i) : SV_Target
            {
                float3 cam = GetCameraPositionWS();
                float3 dir = i.positionWS - cam;
                float dist = length(dir);
                dir /= dist;

                float3 n = normalize(i.normalWS);
                float3 sun = normalize(_CloudSunDir.xyz);
                float up = smoothstep(0, 1, n.y * 0.5 + 0.5);
                half3 color = lerp(_CloudShadeColor.rgb * 0.7, _CloudLightColor.rgb * 0.64, up);
                color *= lerp(0.88, 1, saturate(i.height * 4));
                color += _CloudSunColor.rgb * (saturate(dot(n, sun)) * 0.4 + 0.18 * pow(saturate(dot(dir, sun)), 6));
                // Rano i wieczorem całe chmury łapią barwę niskiego słońca.
                color += _CloudSunColor.rgb * half3(1, 0.72, 0.62) * (saturate(1 - sun.y * 2.5) * (1 - _OsadaNight) * 0.3);
                // Nocą chmury ciemne, tylko trochę jaśniejsze od nieba.
                color *= lerp(half3(1, 1, 1), half3(0.38, 0.45, 0.6), _OsadaNight);
                // Mgła odległości, barwa nieba nad horyzontem.
                float fog = saturate((dist - 2500) / 5000) * 0.85;
                return half4(lerp(color, unity_FogColor.rgb, fog), Visible(i.positionWS));
            }
            ENDHLSL
        }
    }
}

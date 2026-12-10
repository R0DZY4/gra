// Lekka mgła nad bagnami (decyzja gracza): niska, cienka i nierówna, powoli płynąca. Jest zawsze i nie zależy
// od pory dnia ani roku.
//
// MistView buduje kilka cienkich warstw siatki nisko nad ziemią i wodą. Kolor wierzchołka (alfa) to gęstość
// mgły w tym miejscu i na tej wysokości. Shader mnoży ją przez dwie warstwy szumu, które powoli płyną
// w różne strony: stąd płaty i prześwity zmieniające się w czasie. To nie jest mgła przestrzenna, więc kosztuje mało.
Shader "Osada/SwampMist"
{
    Properties
    {
        _Color ("Color", Color) = (0.86, 0.9, 0.88, 1)
        _Opacity ("Opacity", Float) = 0.32
        _NoiseTex ("Noise (R)", 2D) = "white" {}
        _DriftSpeed ("Drift speed (m/s)", Float) = 0.25
        _SwayMeters ("Sway (m)", Float) = 3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "SwampMist"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Opacity;
                float4 _NoiseTex_ST;
                float _DriftSpeed;
                float _SwayMeters;
            CBUFFER_END

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half2 density : TEXCOORD1;   // x: gęstość, y: numer warstwy (0..1)
                half fogFactor : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.density = half2(v.color.a, v.color.r);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _DriftSpeed;
                float2 p = i.positionWS.xz;
                // Duże płaty (ok. 70 m) i drobniejsze kłęby (ok. 25 m), płynące w różne strony; każda warstwa
                // (inna wysokość) ma trochę inne przesunięcie, więc warstwy się nie pokrywają.
                float layer = i.density.y * 4.25;
                // [decyzja gracza] Mgła lekko kołysze się na boki: płaty wolno przesuwają się tam i z powrotem.
                // [propozycja Claude] Ok. 3 m w każdą stronę, jeden ruch w tę i z powrotem co ok. 20–30 s.
                // Faza zmienia się z miejscem (co ok. 60 m) i z warstwą, więc nie przesuwa się cała mgła naraz,
                // tylko faluje.
                float phase = p.x / 60 + p.y / 85 + layer * 1.7;
                float2 sway = float2(sin(_Time.y * 0.27 + phase), cos(_Time.y * 0.21 + phase * 1.3)) * _SwayMeters;
                p += sway;
                half big = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, (p + float2(t, t * 0.35) + layer * 13) / 70).r;
                half small = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, (p + float2(-t * 0.6, t * 0.8) + layer * 29) / 25).r;
                // Więcej prześwitów: mgła w smugach i kłębach, a nie równą białą płachtą.
                half mist = saturate((big * 0.7 + small * 0.55 - 0.46) * 2.4);
                mist *= mist * (3 - 2 * mist);

                // Z góry warstwy są cienkie; z boku nakładają się, więc tam słabiej, żeby nie wyszła ściana.
                float3 view = normalize(GetCameraPositionWS() - i.positionWS);
                // Z góry mgła jest cienka i prześwituje (widać przez nią wodę i jej odbicia).
                half side = 0.75 - 0.4 * abs(view.y);
                // Miękkie styki: gdzie warstwa mgły przecina brzeg, pień czy trzcinę, zanika płynnie, bez ostrej linii.
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                half soft = saturate((sceneEye - i.screenPos.w) / 1.2);
                // Tuż przy kamerze mgła znika (nie zasłania widoku przy zbliżeniu).
                half nearFade = saturate((distance(GetCameraPositionWS(), i.positionWS) - 4) / 10);

                Light light = GetMainLight();
                half3 lit = _Color.rgb * (light.color * 0.6 * saturate(light.direction.y + 0.25) + SampleSH(half3(0, 1, 0)));
                half alpha = saturate(i.density.x * mist * side * soft * nearFade * _Opacity);
                half3 color = MixFog(lit, i.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}

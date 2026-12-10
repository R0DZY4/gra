// Chmury 3D (decyzje gracza z 2026-12-10: realistyczne chmury 3D, widoczne z góry po pełnym oddaleniu kamery,
// na różnych wysokościach). Rysowane na pudle wokół kamery (SkyView): dla każdego piksela idziemy promieniem
// przez warstwę chmur (Clouds.hlsl) i zbieramy światło. W każdym kroku patrzymy też kilka kroków w stronę słońca:
// im więcej chmury nad punktem, tym ciemniej, więc chmura ma jasny wierzch i ciemny spód.
// Promień kończy się na terenie (tekstura głębi), więc góry i drzewa zasłaniają chmury i na odwrót.
// Dalej niż ok. 5 km chmury rysuje niebo (Osada/Sky).
Shader "Osada/CloudLayer"
{
    Properties
    {
        _Extinction ("Extinction (1/m at full density)", Float) = 0.012
        _Steps ("Steps", Range(16, 96)) = 64
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CloudVolume"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Clouds.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Extinction;
                float _Steps;
            CBUFFER_END

            half4 _CloudLightColor, _CloudShadeColor, _CloudSunColor;
            float4 _CloudSunDir;
            float _CloudRadius;

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float IGN(float2 pixel)
            {
                return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 cam = GetCameraPositionWS();
                float3 dir = normalize(i.positionWS - cam);

                // Odcinek promienia w warstwie chmur.
                float yMin = _CloudHeight - CLOUD_BASE_SPREAD * 0.5 - 80;   // spód może zwisać niżej
                float yMax = _CloudHeight + CLOUD_BASE_SPREAD * 0.5 + 60 + CLOUD_MAX_THICKNESS;
                float dy = abs(dir.y) < 1e-4 ? 1e-4 : dir.y;
                float ta = (yMin - cam.y) / dy, tb = (yMax - cam.y) / dy;
                float t0 = max(0, min(ta, tb));
                float t1 = max(ta, tb);
                if (cam.y > yMin && cam.y < yMax)
                    t0 = 0;
                // Teren zasłania chmury.
                float2 uv = i.positionCS.xy / _ScaledScreenParams.xy;
                float raw = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                bool sky = raw <= 0.00001;
            #else
                bool sky = raw >= 0.99999;
            #endif
                float sceneT = 1e9;
                if (!sky)
                {
                    float eye = LinearEyeDepth(raw, _ZBufferParams);
                    sceneT = eye / max(0.01, dot(dir, -UNITY_MATRIX_V[2].xyz));
                    t1 = min(t1, sceneT);
                }
                // Promień przez warstwę chmur najwyżej 4 km (dalej chmury zanikają), żeby kroki były gęste.
                t1 = min(t1, min(_CloudRadius * 1.5, t0 + 4000));
                if (t1 <= t0)
                    discard;

                float3 sun = normalize(_CloudSunDir.xyz);
                float cosAngle = dot(dir, sun);
                // Światło rozprasza się głównie do przodu: chmury pod słońce mają jasne brzegi.
                float phase = 0.75 + 1.6 * pow(saturate(cosAngle), 6) + 0.15 * cosAngle * cosAngle;

                int steps = (int)_Steps;
                float stepLen = max((t1 - t0) / steps, 8);
                float t = t0 + stepLen * IGN(i.positionCS.xy);
                float transmittance = 1;
                half3 color = 0;
                float firstHit = -1;
                [loop]
                for (int k = 0; k < steps && t < t1; k++)
                {
                    float3 p = cam + dir * t;
                    float coverage = CloudCoverage(p.xz);
                    if (coverage > 0.001)
                    {
                        float base = CloudBase(p.xz);
                        float h;
                        float d = CloudDensity3D(p, coverage, base, h);
                        // Chmury zanikają przy krawędzi obszaru (dalej rysuje je niebo).
                        d *= saturate((_CloudRadius - length(p.xz - cam.xz)) / 1500) * saturate((t0 + 4000 - t) / 1200);
                        // Tuż przy kamerze chmura zanika: przelot przez chmurę nie zasłania całego widoku.
                        d *= saturate((t - 120) / 350);
                        if (d > 0.005)
                        {
                            if (firstHit < 0) firstHit = t;
                            // Ile chmury między punktem a słońcem.
                            float optical = 0, ls = 30;
                            float3 lp = p;
                            [unroll]
                            for (int j = 0; j < 5; j++)
                            {
                                lp += sun * ls;
                                float hh;
                                optical += CloudDensity3D(lp, hh) * ls;
                                ls *= 1.7;
                            }
                            // Słońce przez chmurę: mocne wygaszanie (chmura rzuca cień sama na siebie) plus słabsze,
                            // dalekie rozproszenie wewnątrz chmury, żeby cień w środku nie był czarny.
                            float sunT = exp(-optical * _Extinction * 1.6) + 0.3 * exp(-optical * _Extinction * 0.3);
                            // „Proszek”: brzegi i wnętrze od strony słońca nie są płasko białe.
                            float powder = 1 - exp(-d * 4);
                            // Światło nieba: od dołu chmura widzi ciemną ziemię, więc spód jest szary, a wierzch jasny.
                            float up = smoothstep(0, 1, h);
                            half3 ambient = lerp(_CloudShadeColor.rgb * 0.42, _CloudLightColor.rgb * 0.8, up);
                            half3 lit = _CloudSunColor.rgb * sunT * phase * lerp(0.45, 1, powder) + ambient;
                            float a = 1 - exp(-d * _Extinction * stepLen);
                            color += transmittance * a * lit;
                            transmittance *= 1 - a;
                            if (transmittance < 0.02)
                                break;
                        }
                    }
                    t += stepLen;
                }
                // Mgła odległości tak jak na reszcie świata (liniowa, barwa nieba nad horyzontem).
                if (firstHit > 0)
                {
                    float fog = saturate((firstHit - 2500) / 5000) * 0.85;
                    color = lerp(color, unity_FogColor.rgb * (1 - transmittance), fog);
                }

                // Dalekie chmury (dalej niż bryły 3D) jako płaski obraz na wysokości chmur, także przed dalekim
                // terenem. Bez tego dalekie chmury rysowało tylko niebo, więc ich dół był ucięty po linii wzgórz
                // (decyzja gracza: chmury niezależne od wysokości terenu). Gdy kamera jest pod chmurami, nad
                // horyzontem rysuje je niebo (Osada/Sky), więc tu tylko przed terenem.
                float tp = (_CloudHeight - cam.y) / dy;
                if (tp > 0 && tp < sceneT && !(sky && cam.y < _CloudHeight))
                {
                    float3 pp = cam + dir * tp;
                    float near3D = saturate((_CloudRadius - length(pp.xz - cam.xz)) / 1500) * saturate((t0 + 4000 - tp) / 1200);
                    float d = CloudDensity(pp.xz, 5);
                    float ahead = CloudDensity(pp.xz + normalize(sun.xz + 1e-4) * 70, 4);
                    float lit = saturate(0.55 + (d - ahead) * 2.2) * saturate(0.45 + d * 0.8);
                    half3 flat = lerp(_CloudShadeColor.rgb, _CloudLightColor.rgb, lit) * 0.85 + _CloudSunColor.rgb * 0.15 * lit;
                    float far = smoothstep(9000, 45000, tp);
                    float fa = smoothstep(0.03, 0.4, d) * (1 - near3D) * (1 - far * 0.5) * saturate(abs(dir.y) * 60);
                    flat = lerp(flat, unity_FogColor.rgb, saturate((tp - 2500) / 5000) * 0.85);
                    color += transmittance * fa * flat;
                    transmittance *= 1 - fa;
                }
                float alpha = 1 - transmittance;
                if (alpha <= 0.002)
                    discard;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}

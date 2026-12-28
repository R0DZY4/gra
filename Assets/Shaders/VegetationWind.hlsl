// Kołysanie brył roślin (Osada/Vegetation) na wietrze: przesuwa wierzchołek w bryle przed zwykłym przejściem URP Lit.
#ifndef OSADA_VEGETATION_WIND_INCLUDED
#define OSADA_VEGETATION_WIND_INCLUDED

#include "Wind.hlsl"

// Materiał (VegetationView). Poza UnityPerMaterial: te rośliny rysujemy przez RenderMeshInstanced, bez SRP Batchera.
float _Sway;
float _Flutter;

float3 OsadaSwayObject(float3 positionOS)
{
    if (_Sway <= 0 && _Flutter <= 0)
        return positionOS;
    float3 root = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
    float3 upAxis = float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21);
    float height = length(upAxis);
    // Leżące drzewa i kłody się nie kołyszą; lekko pochylone tak.
    float upright = saturate(upAxis.y / max(height, 0.0001));
    upright = upright * upright * upright * upright;
    float3 positionWS = mul(UNITY_MATRIX_M, float4(positionOS, 1)).xyz;
    float3 offsetWS = OsadaSway(root, height, positionOS.y, _Sway, _Flutter, positionWS) * upright;
    return positionOS + mul((float3x3)UNITY_MATRIX_I_M, offsetWS);
}

// Wołane na początku przejścia: ustawia numer kopii (dla macierzy bryły) i przesuwa wierzchołek.
#define OSADA_SWAY(input, field) \
    UNITY_SETUP_INSTANCE_ID(input); \
    input.field.xyz = OsadaSwayObject(input.field.xyz)

// Odcień całego drzewa (decyzja gracza z 2026-12-11): przesunięcie UV w palecie koloru (VegetationView.BuildTonePalette).
// x: jasność (ujemne ciemniej), y: barwa (ujemne żółciej, dodatnie bardziej sino). Tylko gdy _TintVariation > 0 (korony).
float _TintVariation;
// [decyzja gracza 2026-12-28] Każde drzewo ma własny, wyraźnie inny kolor niż sąsiednie: dodatkowy odcień bez płatów (korony drzew).
float _TreeTint;

float OsadaToneHash(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
}

// Szum wartości: łagodne płaty, -1..1.
float OsadaToneNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float2 u = f * f * (3 - 2 * f);
    float a = OsadaToneHash(i), b = OsadaToneHash(i + float2(1, 0));
    float c = OsadaToneHash(i + float2(0, 1)), d = OsadaToneHash(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y) * 2 - 1;
}

// [propozycja Claude] Rozrzut: każde drzewo osobno (jasność ±0,10, barwa ±0,12) i płaty o okresie ok. 60–75 m
// (jasność ±0,08, barwa ±0,15), żeby las z góry był cętkowany kępami.
float2 OsadaTreeTone(float3 rootWS, float variation, float treeTint)
{
    float2 p = rootWS.xz;
    float2 own = float2(OsadaToneHash(p * 0.731 + 3.1), OsadaToneHash(p * 0.457 + 9.7)) * 2 - 1;
    float2 patch = float2(OsadaToneNoise(p / 60 + 11.3), OsadaToneNoise(p / 75 + 47.9));
    // Barwa rozłożona równo na prawie całą paletę, jasność ok. ±22%.
    return (own * float2(0.10, 0.12) + patch * float2(0.08, 0.15)) * variation + own * float2(0.36, 0.42) * treeTint;
}

// Wołane po OSADA_SWAY (numer kopii już ustawiony): dodaje odcień drzewa do UV.
#define OSADA_TONE(input) \
    if (_TintVariation > 0) \
        input.texcoord += OsadaTreeTone(float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23), _TintVariation, _TreeTint)

#endif

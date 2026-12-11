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

#endif

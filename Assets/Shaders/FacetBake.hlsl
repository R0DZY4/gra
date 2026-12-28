// Liczenie ścian ziemi low-poly (Facets.hlsl) do tekstur, raz przy tworzeniu mapy. Używają tego tylko przebiegi „Bake…”
// w Ground.shader.
#ifndef OSADA_FACET_BAKE_INCLUDED
#define OSADA_FACET_BAKE_INCLUDED

#include "Facets.hlsl"

// Dwie warstwy terenu: 0 mapa, 1 bliska okolica. xy: początek (m), z: bok (m), w: mnożnik wysokości (m).
float4 _OsadaGround0, _OsadaGround1;
TEXTURE2D(_OsadaColor0); TEXTURE2D(_OsadaColor1);
TEXTURE2D(_OsadaMaterial0); TEXTURE2D(_OsadaMaterial1);
TEXTURE2D(_OsadaHeight0); TEXTURE2D(_OsadaHeight1);
float4 _OsadaHeightRes;    // punktów wysokości na bok w każdej warstwie

bool OsadaOnMap(float2 p)
{
    float2 a = (p - _OsadaGround0.xy) / _OsadaGround0.z;
    return all(a >= 0) && all(a <= 1);
}

float OsadaGroundHeight(float2 p)
{
    bool map = OsadaOnMap(p);
    float4 g = map ? _OsadaGround0 : _OsadaGround1;
    float res = map ? _OsadaHeightRes.x : _OsadaHeightRes.y;
    float2 uv = ((p - g.xy) / g.z * (res - 1) + 0.5) / res;
    float h = map ? SAMPLE_TEXTURE2D_LOD(_OsadaHeight0, sampler_LinearClamp, uv, 0).r
                  : SAMPLE_TEXTURE2D_LOD(_OsadaHeight1, sampler_LinearClamp, uv, 0).r;
    return h * g.w;
}

// Kolor ściany i to, z czego jest: R ziemia, G skała, B śnieg, A żwir, reszta to trawa.
void OsadaGroundLook(float2 p, out half3 color, out half4 material)
{
    bool map = OsadaOnMap(p);
    float4 g = map ? _OsadaGround0 : _OsadaGround1;
    float2 uv = (p - g.xy) / g.z;
    float lod = max(0, log2(_OsadaFacet.x * 0.3));     // tylko mapa ma gęste piksele (1 m)
    color = map ? SAMPLE_TEXTURE2D_LOD(_OsadaColor0, sampler_LinearClamp, uv, lod).rgb
                : SAMPLE_TEXTURE2D_LOD(_OsadaColor1, sampler_LinearClamp, uv, 0).rgb;
    material = map ? SAMPLE_TEXTURE2D_LOD(_OsadaMaterial0, sampler_LinearClamp, uv, lod)
                   : SAMPLE_TEXTURE2D_LOD(_OsadaMaterial1, sampler_LinearClamp, uv, 0);
}

OsadaFace OsadaShadeFacet(int3 id)
{
    OsadaFace o;
    half4 material;
    float2 v0, v1, v2;
    OsadaFacetCorners(id, v0, v1, v2);
    OsadaGroundLook((v0 + v1 + v2) / 3, o.color, material);
    float h0 = OsadaGroundHeight(v0);
    float h1 = OsadaGroundHeight(v1) - h0, h2 = OsadaGroundHeight(v2) - h0;
    float2 e1 = v1 - v0, e2 = v2 - v0;
    float det = e1.x * e2.y - e1.y * e2.x;
    float2 grad = float2(h1 * e2.y - h2 * e1.y, h2 * e1.x - h1 * e2.x) / det;
    // Łąka spokojna, zbocza, skały i śnieg ostre.
    float sharp = max(smoothstep(0.2, 0.7, length(grad)), saturate(material.g + material.b));
    grad *= lerp(_OsadaFacet.y, _OsadaFacet.z, sharp);
    o.normal = normalize(float3(-grad.x, 1, -grad.y));
    float rnd = (OsadaFacetHash(id + int3(0, 0, 11)) & 0xFFFF) / 32768.0 - 1;
    // Boki skał różnią się jasnością zależnie od strony świata, więc bryła góry jest czytelna także w cieniu.
    float side = dot(grad, float2(-0.8, 0.6)) / max(length(grad), 0.05);
    o.color *= 1 + rnd * lerp(_OsadaFacetTone.x, _OsadaFacetTone.y, sharp) + side * _OsadaFacet.w * sharp;
    o.grass = saturate(1 - material.r - material.g - material.b - material.a);
    o.snow = material.b;
    return o;
}

float4 BakeVert(uint id : SV_VertexID) : SV_POSITION
{
    return GetFullScreenTriangleVertexPosition(id);
}

OsadaFace BakeFace(float4 positionCS)
{
    uint2 p = (uint2)positionCS.xy;
    return OsadaShadeFacet(int3((int2)uint2(p.x / 2, p.y) + (int2)_OsadaFaceGrid.xy, p.x % 2));
}

half4 BakeColorFrag(float4 positionCS : SV_POSITION) : SV_Target
{
    return half4(BakeFace(positionCS).color, 1);
}

float4 BakeShapeFrag(float4 positionCS : SV_POSITION) : SV_Target
{
    OsadaFace f = BakeFace(positionCS);
    return float4(f.normal.x, f.normal.z, f.grass, f.snow);
}

#endif

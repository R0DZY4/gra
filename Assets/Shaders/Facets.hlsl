// Ziemia low-poly (decyzja gracza z 2026-12-28: teren w stylu drzew, z widocznych, płaskich trójkątnych ścian).
//
// Wysokość terenu się nie zmienia, zmienia się tylko cieniowanie i kolor. Świat jest podzielony na nieregularne
// trójkąty (siatka o boku _OsadaFacet.x metrów, z losowo przesuniętymi wierzchołkami). Każdy trójkąt ma:
//   - jedno nachylenie: płaszczyzna przez wysokości ziemi w jego trzech wierzchołkach,
//   - jeden kolor: z mapy kolorów w środku trójkąta, z lekko losową jasnością.
// Siatka jest przyklejona do świata, a mapa, bliska i daleka okolica czytają te same dane, więc trójkąt przecięty
// granicą mapy wygląda po obu stronach tak samo.
#ifndef OSADA_FACETS_INCLUDED
#define OSADA_FACETS_INCLUDED

float4 _OsadaFacet;        // x: bok trójkąta (m; 0 = wyłączone), y: wyrazistość nachyleń na łące, z: na stromym, w: niewykorzystane
float4 _OsadaFacetTone;    // x: różnice jasności na łące, y: na stromym
// Trzy warstwy terenu: 0 mapa, 1 bliska okolica, 2 daleka. xy: początek (m), z: bok (m), w: mnożnik wysokości (m).
float4 _OsadaGround0, _OsadaGround1, _OsadaGround2;
TEXTURE2D(_OsadaColor0); TEXTURE2D(_OsadaColor1); TEXTURE2D(_OsadaColor2);
TEXTURE2D(_OsadaMaterial0); TEXTURE2D(_OsadaMaterial1); TEXTURE2D(_OsadaMaterial2);
TEXTURE2D(_OsadaHeight0); TEXTURE2D(_OsadaHeight1); TEXTURE2D(_OsadaHeight2);
float4 _OsadaHeightRes;    // punktów wysokości na bok w każdej warstwie

struct OsadaFacet
{
    float2 v0, v1, v2;     // wierzchołki (x, z świata)
    int3 id;               // xy: oczko, z: 0 trójkąt „w górę”, 1 „w dół”
    int3 neighbour;        // trójkąt za najbliższą krawędzią
    float edge;            // m do najbliższej krawędzi
};

struct OsadaFace
{
    half3 color;
    half4 material;        // R ziemia, G skała, B śnieg, A żwir
    float3 normal;
    float2 center;
};

uint OsadaFacetHash(int3 c)
{
    uint h = (uint)c.x * 1597334677u ^ (uint)c.y * 3812015801u ^ (uint)c.z * 2654435769u;
    h ^= h >> 15; h *= 0x2c1b3c6du;
    h ^= h >> 12; h *= 0x297a2d39u;
    h ^= h >> 15;
    return h;
}

float2 OsadaFacetVertex(int2 c)
{
    uint h = OsadaFacetHash(int3(c, 7));
    float a = (h & 0xFFFF) / 65536.0 * 6.2831853;
    float r = 0.12 + 0.18 * ((h >> 16) / 65536.0);     // do 0,3 boku: trójkąty nigdy się nie odwracają
    return (float2(c.x + 0.5 * c.y, 0.8660254 * c.y) + float2(cos(a), sin(a)) * r) * _OsadaFacet.x;
}

void OsadaFacetCorners(int3 id, out float2 v0, out float2 v1, out float2 v2)
{
    if (id.z == 0)
    {
        v0 = OsadaFacetVertex(id.xy);
        v1 = OsadaFacetVertex(id.xy + int2(1, 0));
        v2 = OsadaFacetVertex(id.xy + int2(0, 1));
    }
    else
    {
        v0 = OsadaFacetVertex(id.xy + int2(1, 1));
        v1 = OsadaFacetVertex(id.xy + int2(0, 1));
        v2 = OsadaFacetVertex(id.xy + int2(1, 0));
    }
}

float OsadaEdgeDistance(float2 a, float2 b, float2 p)
{
    float2 e = b - a, d = p - a;
    return (e.x * d.y - e.y * d.x) / length(e);
}

// Trójkąt, w którym leży punkt: zaczynamy od równej siatki i w razie potrzeby przechodzimy przez krawędź do sąsiada.
OsadaFacet OsadaFindFacet(float2 p)
{
    float s = _OsadaFacet.x;
    float b = p.y / (0.8660254 * s), a = p.x / s - 0.5 * b;
    OsadaFacet f = (OsadaFacet)0;
    f.id = int3(floor(a), floor(b), frac(a) + frac(b) < 1 ? 0 : 1);
    [loop] for (int k = 0; k < 4; k++)
    {
        OsadaFacetCorners(f.id, f.v0, f.v1, f.v2);
        float d0 = OsadaEdgeDistance(f.v1, f.v2, p), d1 = OsadaEdgeDistance(f.v2, f.v0, p), d2 = OsadaEdgeDistance(f.v0, f.v1, p);
        f.edge = min(d0, min(d1, d2));
        int3 step = f.id.z == 0
            ? (d0 == f.edge ? int3(0, 0, 1) : d1 == f.edge ? int3(-1, 0, 1) : int3(0, -1, 1))
            : (d0 == f.edge ? int3(0, 0, -1) : d1 == f.edge ? int3(1, 0, -1) : int3(0, 1, -1));
        f.neighbour = f.id + step;
        if (f.edge >= 0)
            break;
        f.id = f.neighbour;
    }
    return f;
}

int OsadaGroundLayer(float2 p)
{
    float2 a = (p - _OsadaGround0.xy) / _OsadaGround0.z, b = (p - _OsadaGround1.xy) / _OsadaGround1.z;
    if (all(a >= 0) && all(a <= 1)) return 0;
    if (all(b >= 0) && all(b <= 1)) return 1;
    return 2;
}

float OsadaGroundHeight(float2 p)
{
    int k = OsadaGroundLayer(p);
    float4 g = k == 0 ? _OsadaGround0 : k == 1 ? _OsadaGround1 : _OsadaGround2;
    float res = k == 0 ? _OsadaHeightRes.x : k == 1 ? _OsadaHeightRes.y : _OsadaHeightRes.z;
    float2 uv = ((p - g.xy) / g.z * (res - 1) + 0.5) / res;
    float h;
    if (k == 0) h = SAMPLE_TEXTURE2D_LOD(_OsadaHeight0, sampler_LinearClamp, uv, 0).r;
    else if (k == 1) h = SAMPLE_TEXTURE2D_LOD(_OsadaHeight1, sampler_LinearClamp, uv, 0).r;
    else h = SAMPLE_TEXTURE2D_LOD(_OsadaHeight2, sampler_LinearClamp, uv, 0).r;
    return h * g.w;
}

void OsadaGroundLook(float2 p, out half3 color, out half4 material)
{
    int k = OsadaGroundLayer(p);
    float4 g = k == 0 ? _OsadaGround0 : k == 1 ? _OsadaGround1 : _OsadaGround2;
    float2 uv = (p - g.xy) / g.z;
    float lod = max(0, log2(_OsadaFacet.x * 0.3));     // tylko mapa ma gęste piksele (1 m)
    if (k == 0)
    {
        color = SAMPLE_TEXTURE2D_LOD(_OsadaColor0, sampler_LinearClamp, uv, lod).rgb;
        material = SAMPLE_TEXTURE2D_LOD(_OsadaMaterial0, sampler_LinearClamp, uv, lod);
    }
    else if (k == 1)
    {
        color = SAMPLE_TEXTURE2D_LOD(_OsadaColor1, sampler_LinearClamp, uv, 0).rgb;
        material = SAMPLE_TEXTURE2D_LOD(_OsadaMaterial1, sampler_LinearClamp, uv, 0);
    }
    else
    {
        color = SAMPLE_TEXTURE2D_LOD(_OsadaColor2, sampler_LinearClamp, uv, 0).rgb;
        material = SAMPLE_TEXTURE2D_LOD(_OsadaMaterial2, sampler_LinearClamp, uv, 0);
    }
}

OsadaFace OsadaShadeFacet(int3 id)
{
    OsadaFace o;
    float2 v0, v1, v2;
    OsadaFacetCorners(id, v0, v1, v2);
    o.center = (v0 + v1 + v2) / 3;
    OsadaGroundLook(o.center, o.color, o.material);
    float h0 = OsadaGroundHeight(v0);
    float h1 = OsadaGroundHeight(v1) - h0, h2 = OsadaGroundHeight(v2) - h0;
    float2 e1 = v1 - v0, e2 = v2 - v0;
    float det = e1.x * e2.y - e1.y * e2.x;
    float2 grad = float2(h1 * e2.y - h2 * e1.y, h2 * e1.x - h1 * e2.x) / det;
    // Łąka spokojna, zbocza, skały i śnieg ostre.
    float sharp = max(smoothstep(0.2, 0.7, length(grad)), saturate(o.material.g + o.material.b));
    grad *= lerp(_OsadaFacet.y, _OsadaFacet.z, sharp);
    o.normal = normalize(float3(-grad.x, 1, -grad.y));
    float rnd = (OsadaFacetHash(id + int3(0, 0, 11)) & 0xFFFF) / 32768.0 - 1;
    o.color *= 1 + rnd * lerp(_OsadaFacetTone.x, _OsadaFacetTone.y, sharp);
    return o;
}

#endif

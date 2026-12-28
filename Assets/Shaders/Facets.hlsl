// Ziemia low-poly (decyzja gracza z 2026-12-28: teren w stylu drzew, z widocznych, płaskich trójkątnych ścian).
//
// Wysokość terenu się nie zmienia, zmienia się tylko cieniowanie i kolor. Świat jest podzielony na nieregularne
// trójkąty (siatka o boku _OsadaFacet.x metrów, z losowo przesuniętymi wierzchołkami). Każdy trójkąt ma:
//   - jedno nachylenie: płaszczyzna przez wysokości ziemi w jego trzech wierzchołkach,
//   - jeden kolor: z mapy kolorów w środku trójkąta, z lekko losową jasnością.
// Siatka jest przyklejona do świata, a mapa i bliska okolica czytają te same dane, więc trójkąt przecięty granicą mapy
// wygląda po obu stronach tak samo.
//
// Kolor i nachylenie wszystkich ścian liczymy raz, przy tworzeniu mapy (przebiegi „Bake…” w Ground.shader, wołane przez
// MapView.BakeFacets), i zapisujemy w dwóch teksturach: piksel to jedna ściana. W grze shader tylko znajduje ścianę
// i odczytuje ją z tekstury. Liczenie tego dla każdego piksela wyraźnie zwalniało grę.
// Daleka okolica (ponad 1 km od mapy) ścian nie ma: z takiej odległości i tak byłyby mniejsze niż kilka pikseli.
#ifndef OSADA_FACETS_INCLUDED
#define OSADA_FACETS_INCLUDED

float4 _OsadaFacet;        // x: bok trójkąta (m; 0 = wyłączone), y: wyrazistość nachyleń na łące, z: na stromym, w: cieniowanie boków skał
float4 _OsadaFacetTone;    // x: różnice jasności na łące, y: na stromym
// Gotowe ściany: kolor (rgb) oraz nachylenie (xy: normalna x i z, z: ile trawy, w: ile śniegu).
TEXTURE2D(_OsadaFaceColor);
TEXTURE2D(_OsadaFaceShape);
float4 _OsadaFaceGrid;      // xy: pierwsze oczko siatki w teksturze, zw: ile oczek (w poziomie po dwa piksele na oczko)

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
    float3 normal;
    half grass, snow;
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
    // Przesunięcie do 0,21 boku w każdej osi: trójkąty nigdy się nie odwracają.
    float2 jitter = (float2(h & 0xFFFF, h >> 16) / 65535.0 - 0.5) * 0.42;
    return (float2(c.x + 0.5 * c.y, 0.8660254 * c.y) + jitter) * _OsadaFacet.x;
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

int3 OsadaFaceTexel(int3 id)
{
    int2 c = id.xy - (int2)_OsadaFaceGrid.xy;
    return int3(c.x * 2 + id.z, c.y, 0);
}

bool OsadaFaceStored(int3 id)
{
    int2 c = id.xy - (int2)_OsadaFaceGrid.xy;
    return all(c >= 0) && all(c < (int2)_OsadaFaceGrid.zw);
}

half3 OsadaFaceColor(int3 id)
{
    return LOAD_TEXTURE2D(_OsadaFaceColor, OsadaFaceTexel(id).xy).rgb;
}

OsadaFace OsadaLoadFace(int3 id)
{
    OsadaFace o;
    o.color = OsadaFaceColor(id);
    float4 s = LOAD_TEXTURE2D(_OsadaFaceShape, OsadaFaceTexel(id).xy);
    o.normal = float3(s.x, sqrt(saturate(1 - dot(s.xy, s.xy))), s.y);
    o.grass = s.z;
    o.snow = s.w;
    return o;
}

#endif

// Chmury w świecie (decyzje gracza z 2026-12-10): kłębiaste chmury 3D nad mapą, płynące z wiatrem, na różnych
// wysokościach; po pełnym oddaleniu kamery widać je z góry. Tę samą funkcję widzą:
//   - Osada/CloudLayer: chmury 3D (promień przez warstwę chmur) w promieniu ok. 5 km od kamery,
//   - Osada/Sky: dalekie chmury na niebie za tym promieniem (płaski obraz, bo z daleka i tak nie widać bryły),
//   - Hidden/Osada/CloudShadowCookie: cienie chmur na ziemi, dzięki czemu cień leży pod swoją chmurą.
//
// Globalne wartości ustawia SkyView:
//   _CloudHeight: średnia wysokość podstawy chmur (m), _CloudOffset: przesunięcie z wiatrem (xy) i powolna zmiana
//   kształtu (zw), _CloudCover: 0..1, _CloudShapeTex: powtarzalny szum (r: zarys chmur, g: wysokość podstawy,
//   b: powolna zmiana kształtu), _CloudNoise3D: powtarzalny szum 3D (kłęby).
#ifndef OSADA_CLOUDS_INCLUDED
#define OSADA_CLOUDS_INCLUDED

float _CloudHeight;
float4 _CloudOffset;
float _CloudCover;
TEXTURE2D(_CloudShapeTex);
SAMPLER(sampler_CloudShapeTex);
TEXTURE3D(_CloudNoise3D);
SAMPLER(sampler_CloudNoise3D);

// [propozycja Claude] Wzór zarysu powtarza się co 5,2 km (chmury ok. 200–700 m); podstawa chmur zmienia się
// na odległości kilku kilometrów o ok. ±150 m; grubość od ok. 60 m (strzępy) do ok. 420 m (duże kłęby).
#define CLOUD_TILE 5200.0
#define CLOUD_BASE_SPREAD 300.0
#define CLOUD_MAX_THICKNESS 360.0

// Zarys chmur w punkcie (x, z) świata: 0 brak, 1 środek dużej chmury.
float CloudCoverage(float2 xz)
{
    float r = SAMPLE_TEXTURE2D_LOD(_CloudShapeTex, sampler_CloudShapeTex, (xz + _CloudOffset.xy) / CLOUD_TILE, 0).r;
    float b = SAMPLE_TEXTURE2D_LOD(_CloudShapeTex, sampler_CloudShapeTex, (xz + _CloudOffset.zw) / (CLOUD_TILE * 2.3) + 0.37, 0).b;
    float shape = r + 0.35 * b;
    float cover = 0.93 - _CloudCover * 0.55;
    return smoothstep(cover - 0.05, cover + 0.2, shape);
}

// Dawna nazwa (niebo i cienie): to samo co zarys.
float CloudDensity(float2 xz, int octaves)
{
    return CloudCoverage(xz);
}

// [decyzja gracza] Chmury na różnych wysokościach: podstawa chmury zależy od miejsca (płynie razem z chmurą).
float CloudBase(float2 xz)
{
    float g = SAMPLE_TEXTURE2D_LOD(_CloudShapeTex, sampler_CloudShapeTex, (xz + _CloudOffset.xy) / (CLOUD_TILE * 1.6) + 0.71, 0).g;
    return _CloudHeight + (saturate((g - 0.3) / 0.4) - 0.5) * CLOUD_BASE_SPREAD;
}

// Gęstość chmury 3D w punkcie świata (0..1). heightFrac: wysokość w chmurze (0 spód, 1 wierzch).
float CloudDensity3D(float3 p, float coverage, float base, out float heightFrac)
{
    float3 q = float3(p.x + _CloudOffset.x, p.y, p.z + _CloudOffset.y);
    // [decyzja gracza: spód chmury nie jest płaski] Spód faluje: w jednym miejscu chmura zwisa niżej, w innym
    // jest podwinięta (ok. ±70 m), a im mniejsza chmura, tym wyżej zaczyna się jej spód.
    float lump = SAMPLE_TEXTURE3D_LOD(_CloudNoise3D, sampler_CloudNoise3D, float3(q.x / 260.0, 0.37, q.z / 260.0), 0).r;
    base += (0.5 - lump) * 140 + (1 - coverage) * 60;
    float top = base + 60 + CLOUD_MAX_THICKNESS * coverage;
    float h = (p.y - base) / (top - base);
    heightFrac = h;
    if (coverage <= 0.001 || h <= 0 || h >= 1)
        return 0;
    // Zaokrąglony spód i kopuła na wierzchu.
    float dome = smoothstep(0, 0.3, h) * (1 - h * h);
    // Kłęby: szum 3D płynący z wiatrem, mocniej wygryza brzegi niż środek.
    float n1 = SAMPLE_TEXTURE3D_LOD(_CloudNoise3D, sampler_CloudNoise3D, q / 420.0, 0).r;
    float n2 = SAMPLE_TEXTURE3D_LOD(_CloudNoise3D, sampler_CloudNoise3D, q / 130.0 + 0.5, 0).r;
    float detail = n1 * 0.65 + n2 * 0.35;
    // Brzegi chmury mocniej wygryzione niż środek: kłęby z wyraźnym zarysem, nie mgiełka.
    // Przy spodzie wygryza mocniej: spód rozpada się na kłęby, a nie jest równą płaszczyzną.
    float erode = detail * lerp(0.75, 0.4, coverage) * lerp(1.35, 1, saturate(h * 3));
    return saturate((coverage * dome - erode + 0.14) * 5);
}

float CloudDensity3D(float3 p, out float heightFrac)
{
    return CloudDensity3D(p, CloudCoverage(p.xz), CloudBase(p.xz), heightFrac);
}

#endif

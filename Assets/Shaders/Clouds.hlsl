// Chmury w świecie (decyzja gracza): jedna warstwa kłębiastych chmur na stałej wysokości nad mapą, płynąca
// z wiatrem. Tę samą funkcję widzą: niebo (Osada/Sky, gdy kamera jest pod chmurami), warstwa chmur widziana
// z góry (Osada/CloudLayer, gdy kamera wyjdzie ponad chmury) i cienie chmur na ziemi (Osada/CloudShadowCookie).
// Dzięki temu cień zawsze leży pod swoją chmurą.
//
// Globalne wartości ustawia co klatkę SkyView:
//   _CloudHeight: wysokość spodu chmur (m), _CloudOffset.xy: przesunięcie z wiatrem (m), _CloudCover: 0..1.
#ifndef OSADA_CLOUDS_INCLUDED
#define OSADA_CLOUDS_INCLUDED

float _CloudHeight;
float4 _CloudOffset;
float _CloudCover;

float CloudHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float CloudValueNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    float a = CloudHash(i), b = CloudHash(i + float2(1, 0)), c = CloudHash(i + float2(0, 1)), d = CloudHash(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float CloudFbm(float2 p, int octaves)
{
    float sum = 0, amp = 0.5;
    for (int k = 0; k < octaves; k++)
    {
        sum += amp * CloudValueNoise(p);
        p = p * 2.03 + float2(1.7, 9.2);
        amp *= 0.5;
    }
    return sum;
}

// Kształt chmur w punkcie (x, z) świata: 0 brak, 1 środek chmury. octaves: mniej dla dalekich chmur i cieni.
// [propozycja Claude] Chmury ok. 200–700 m, z drobniejszymi kłębami na brzegach. Wolniejsza, duża zmiana kształtu
// (chmury rosną i zanikają) przez drugie przesunięcie w innym kierunku.
float CloudDensity(float2 xz, int octaves)
{
    float2 p = (xz + _CloudOffset.xy) / 650.0;
    float2 q = (xz + _CloudOffset.zw) / 2600.0;
    float shape = CloudFbm(p, octaves) + 0.35 * CloudFbm(q + 3.7, 3);
    float cover = 0.93 - _CloudCover * 0.55;
    return smoothstep(cover - 0.05, cover + 0.2, shape);
}

#endif

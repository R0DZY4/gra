// Wiatr wspólny dla trawy, kwiatów, drzew, krzaków i trzciny (decyzja gracza z 2026-12-11).
//
// - Stały, lekki powiew: rośliny kołyszą się wolno, każda trochę w innym rytmie.
// - Od czasu do czasu przez łąkę przechodzi silniejszy powiew: pas szerokości kilkudziesięciu metrów
//   idzie z wiatrem, trawa się w nim pochyla i jaśnieje (widać spód źdźbeł), a drzewa mocniej się przechylają.
//   Powiew nie jest nieskończoną linią: każdy ma swoje miejsca, gdzie jest silny, i miejsca, gdzie go nie ma.
// - Na halach (wysoko w górach) wieje mocniej.
//
// MapView ustawia _OsadaWind: xy kierunek wiatru, z wysokość (m), od której zaczynają się hale,
// w zakres wysokości (m), na którym wiatr rośnie do pełnej siły hali.
#ifndef OSADA_WIND_INCLUDED
#define OSADA_WIND_INCLUDED

float4 _OsadaWind;

float2 OsadaWindDir()
{
    return dot(_OsadaWind.xy, _OsadaWind.xy) > 0.0001 ? normalize(_OsadaWind.xy) : float2(0.8, 0.6);
}

// Siła wiatru na danej wysokości: 1 w dolinach, do 2,2 na halach.
float OsadaWindAt(float y)
{
    return _OsadaWind.w > 0 ? 1 + 1.2 * saturate((y - _OsadaWind.z) / _OsadaWind.w) : 1;
}

float OsadaWindHash(float n)
{
    return frac(sin(n * 12.9898 + 4.1414) * 43758.5453);
}

// Powiew przechodzący przez łąkę: 0 (nic) .. 1 (środek silnego powiewu).
// [propozycja Claude] Front idzie z prędkością 8 m/s, kolejne co ok. 600 m, więc przez jedno miejsce
// powiew przechodzi mniej więcej co 75 s, a połowa z nich jest słaba albo omija dane miejsce.
float OsadaGust(float2 xz, float t)
{
    const float speed = 8.0;
    const float spacing = 600.0;
    float2 d = OsadaWindDir();
    float along = dot(xz, d);
    float across = dot(xz, float2(-d.y, d.x));
    float phase = (t * speed - along) / spacing;
    float k = floor(phase);
    float behind = frac(phase) * spacing;                      // m za czołem powiewu
    float band = smoothstep(0, 7, behind) * exp(-behind / 22);  // ostre czoło, łagodny ogon
    // Gdzie powiew jest silny (plamy po ok. 150–300 m w poprzek wiatru), inne dla każdego powiewu.
    float o = OsadaWindHash(k) * 100;
    float patch = sin(across / 95 + o) * 0.6 + sin(across / 41 + o * 1.7) * 0.4;
    patch = saturate(patch * 1.6 + 0.35);
    float strength = 0.45 + 0.55 * OsadaWindHash(k + 17.3);
    return band * patch * strength;
}

// Przesunięcie (m, w świecie) punktu rośliny na wietrze.
// root: podstawa rośliny w świecie, height: wysokość rośliny (m), h: wysokość punktu na roślinie (0 podstawa .. 1 czubek),
// sway: jak mocno roślina się przechyla (część wysokości), flutter: drżenie liści (m), seedPos: punkt do losowego drżenia.
float3 OsadaSway(float3 root, float height, float h, float sway, float flutter, float3 seedPos)
{
    float t = _Time.y;
    float2 d = OsadaWindDir();
    float wind = OsadaWindAt(root.y);
    float phase = dot(root.xz, float2(0.137, 0.091));
    float slow = sin(t * 1.05 + phase) * 0.6 + sin(t * 0.41 + phase * 1.7) * 0.4;   // -1..1
    float gust = OsadaGust(root.xz, t);
    float bend = saturate(h);
    bend *= bend;
    float lean = (0.35 + 0.3 * slow + 1.4 * gust) * sway * wind * height * bend;
    float side = sin(t * 1.63 + phase * 2.3) * 0.22 * sway * wind * height * bend;
    float3 offset = float3(d.x * lean - d.y * side, 0, d.y * lean + d.x * side);
    offset.y = -0.25 * (lean * lean + side * side) / max(height, 0.5);              // czubek lekko opada, gdy się chyli
    // Drżenie liści i źdźbeł: szybkie, inne w każdym miejscu korony, silniejsze w powiewie.
    float f = sin(t * 5.3 + dot(seedPos, float3(1.7, 2.9, 1.3))) * flutter * wind * (1 + 1.5 * gust) * saturate(h * 2 - 0.5);
    offset += float3(f, f * 0.4, -f * 0.7);
    return offset;
}

#endif

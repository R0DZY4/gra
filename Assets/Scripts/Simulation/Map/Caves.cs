// Jaskinie: pięć rodzajów z makiety wybranej przez gracza (decyzja gracza z 2026-12-29, „tak jak jest na makiecie”):
//   A Cliff: szeroki otwór u stóp skalnej ściany, B Crevice: szczelina między głazami w lesie, C Water: jaskinia, z której
//   wypływa strumyk, D Sinkhole: zapadlisko w łące, E Mountain: otwór na półce w połowie skalnej ściany góry.
// Kształt ziemi, położenie kamieni, drzew i paproci oraz wymiary (m) są przepisane z makiety liczba w liczbę.
// Tylko wygląd: wysokości w MapData się nie zmieniają (tak samo jak przy źródłach, Springs.cs). Widoczną ziemię rysuje
// osobna, gęsta siatka (CaveMesh), a rysowany teren jest pod nią obniżony (TerrainAt).
// [propozycja Claude] Na skraju makieta płynnie przechodzi w teren mapy, a miejsce jest dobierane tak, żeby zbocze mapy
// jak najlepiej pasowało do makiety (Fit).
//
// Układ jaskini: across w prawo (patrząc na otwór), along od otworu w stronę patrzącego.
using System;
using System.Collections.Generic;
using Osada.Simulation.Core;

namespace Osada.Simulation.Map
{
    public enum CaveKind : byte { Cliff, Crevice, Water, Sinkhole, Mountain }

    // Kamień z makiety: miejsce, promień, wysokość względem promienia.
    public readonly struct CaveSpot
    {
        public readonly float X, Z, Size, Flat;
        public CaveSpot(float x, float z, float size, float flat = 0) => (X, Z, Size, Flat) = (x, z, size, flat);
    }

    // Wymiary i rozmieszczenie jednego rodzaju, z makiety.
    public sealed class CaveShape
    {
        public int Seed;
        public float Radius = 13f, CenterZ = 1f;       // wielkość całego miejsca i środek (along)
        public float Rx, Ry, Depth = 3.6f;             // otwór: pół szerokości, wysokość, głębokość
        public float MouthZ, MouthY;                   // gdzie jest otwór (E: na półce)
        public float Hill;                             // wysokość ściany
        public int Arch;                               // ile głazów w łuku nad otworem (w rzędzie, bez jednego)
        public float ArchSize;
        public bool Terraced, Vines, Mossy;
        public CaveSpot[] Rocks = Array.Empty<CaveSpot>(), Ferns = Array.Empty<CaveSpot>(), Spruces = Array.Empty<CaveSpot>(),
                          Leafy = Array.Empty<CaveSpot>(), BackRocks = Array.Empty<CaveSpot>(), BackFerns = Array.Empty<CaveSpot>();

        static CaveSpot[] Spots(params float[] v)   // po trzy liczby
        {
            var spots = new CaveSpot[v.Length / 3];
            for (int k = 0; k < spots.Length; k++)
                spots[k] = new CaveSpot(v[k * 3], v[k * 3 + 1], v[k * 3 + 2]);
            return spots;
        }

        static CaveSpot[] Tall(params float[] v)    // po cztery liczby
        {
            var spots = new CaveSpot[v.Length / 4];
            for (int k = 0; k < spots.Length; k++)
                spots[k] = new CaveSpot(v[k * 4], v[k * 4 + 1], v[k * 4 + 2], v[k * 4 + 3]);
            return spots;
        }

        public static CaveShape Of(CaveKind kind) => shapes[(int)kind];

        static readonly CaveShape[] shapes =
        {
            new CaveShape
            {
                Terraced = true, Seed = 7, Rx = 2.7f, Ry = 2.5f, Hill = 7.5f, Arch = 7, ArchSize = 1.45f, Vines = true,
                Rocks = Spots(-2.4f, 2, 0.7f, 2.6f, 1.8f, 0.8f, -1.2f, 3, 0.4f, 1.5f, 3.4f, 0.45f, 3.4f, 3.2f, 0.5f, -3.8f, 2.6f, 0.9f,
                    0.4f, 4.6f, 0.3f, -2.2f, 4.4f, 0.35f, 4.8f, 1.6f, 1, -5.8f, 1.4f, 1.1f, 6.8f, 1.4f, 0.9f, 2.4f, 5.4f, 0.28f),
                Ferns = Spots(-3.2f, 3.4f, 0.8f, 3.9f, 2.4f, 0.8f, -4.8f, 2.8f, 0.7f, 2.9f, 4.3f, 0.6f, 5.6f, 3, 0.7f),
                Spruces = Spots(-6, -6, 6.4f, -2.4f, -7.4f, 6.8f, 2.6f, -6.8f, 6.4f, 6.6f, -5.4f, 6.6f, -9.8f, -2, 6, 10, -1, 5.8f),
                Leafy = Spots(-8.6f, 5.6f, 4.8f, 9, 5.4f, 4.6f)
            },
            new CaveShape
            {
                Seed = 21, Rx = 0.75f, Ry = 2.7f, Hill = 5, Mossy = true, Arch = 4, ArchSize = 1.85f,
                BackRocks = Tall(0.1f, -4, 2.5f, 1.4f, -2.4f, -4.5f, 2, 1.15f, 2.5f, -4.6f, 2.1f, 1.15f, 0.5f, -6.4f, 1.25f, 0.85f, -3.9f, -5.9f, 0.95f, 0.85f,
                    4.3f, -6, 0.85f, 0.85f, 1.8f, -7, 0.7f, 0.85f, -0.3f, -8.1f, 0.55f, 0.85f, -2.7f, -7.6f, 0.5f, 0.85f, -5.2f, -4.4f, 0.7f, 0.85f,
                    5.6f, -4.3f, 0.65f, 0.85f, 2.2f, -8.9f, 0.35f, 0.85f, -1.2f, -9.4f, 0.3f, 0.85f),
                BackFerns = Spots(-3.2f, -7, 0.8f, 3.4f, -6.4f, 0.8f, 1.2f, -8.2f, 0.7f, -1.7f, -6.1f, 0.7f, -5, -5.6f, 0.7f, 5.2f, -5.4f, 0.7f),
                Rocks = Tall(-3.9f, 1, 1.3f, 1, 4, 0.6f, 1.4f, 1, -1.9f, 2.6f, 0.6f, 0.8f, 2.1f, 2.4f, 0.7f, 0.8f, -5.6f, 2.2f, 0.8f, 0.8f, 5.8f, 2.6f, 0.6f, 0.8f,
                    0.9f, 3.8f, 0.35f, 0.8f, -3, 4.4f, 0.4f, 0.8f, 3.6f, -3.6f, 1.5f, 1, -3.8f, -3.8f, 1.5f, 1),
                Ferns = Spots(-1.3f, 1.9f, 0.8f, 1.4f, 1.7f, 0.8f, -2.7f, 3.2f, 0.95f, 3, 3.1f, 0.9f, -4.4f, 3.3f, 0.8f, 4.7f, 2, 0.85f, 0.3f, 5, 0.7f,
                    -1.4f, 5.2f, 0.8f, 2.2f, 5.6f, 0.75f),
                Spruces = Spots(-6.6f, -1.6f, 7.4f, -8.8f, 2, 7, 6.8f, -1.4f, 7.6f, 9.2f, 1.8f, 6.8f, -1.6f, -7, 7.2f, 3, -7.4f, 7, -6, -6, 7, 7, -6, 6.8f,
                    10, -3.4f, 6.4f, -10.6f, -3, 6.4f),
                Leafy = Spots(-6.8f, 7, 5, 8, 6.6f, 5.2f)
            },
            new CaveShape
            {
                Terraced = true, Seed = 33, Rx = 2, Ry = 2.1f, Hill = 6.8f, Arch = 6, ArchSize = 1.4f, Vines = true,
                Rocks = Spots(-1.7f, 1.6f, 0.55f, 1.9f, 1.5f, 0.6f, -0.4f, 3.2f, 0.35f, 2.5f, 3.4f, 0.5f, -1.4f, 5.4f, 0.45f, 1.8f, 6.4f, 0.4f, 0.6f, 8.6f, 0.35f,
                    3.4f, 9.2f, 0.45f, -3.4f, 2.2f, 0.9f, 4, 1.6f, 0.9f, -5.6f, 1.4f, 1, 6.2f, 1.6f, 1),
                Ferns = Spots(-2.4f, 2.6f, 0.8f, 3.1f, 2.4f, 0.85f, -0.9f, 4.3f, 0.7f, 2.3f, 5, 0.75f, -1.6f, 6.6f, 0.7f, 3.2f, 7.6f, 0.7f),
                Spruces = Spots(-6, -6, 6.6f, -1.6f, -7.4f, 6.8f, 3.4f, -6.6f, 6.4f, 7.4f, -4.8f, 6.4f, -9.6f, -1.6f, 6),
                Leafy = Spots(-7.6f, 6, 4.8f, 9, 4.8f, 5)
            },
            new CaveShape
            {
                Seed = 45, CenterZ = 0,
                Rocks = Spots(6.2f, 2.6f, 0.6f, -6, -3.2f, 0.7f, 5.4f, -4.4f, 0.45f, -5.2f, 4.6f, 0.4f),
                Spruces = Spots(-8.4f, -6.4f, 6.4f, -5, -9.6f, 6.8f, 7.4f, -7.6f, 6.6f),
                Leafy = Spots(-10, 1.4f, 5, 9.8f, 0.6f, 4.8f, 1.6f, -10, 5)
            },
            new CaveShape
            {
                Radius = 18, CenterZ = -1, Rx = 2.3f, Ry = 2.5f, Depth = 4, MouthZ = -2.6f, MouthY = 7, Hill = 18, Arch = 7, ArchSize = 1.4f,
                Terraced = true,
                Spruces = Spots(-9, 6.5f, 7, -12, 4.6f, 6.6f, -6.4f, 9, 6.2f, 9, 7, 7, 12.6f, 4.8f, 6.6f, 6.6f, 10, 6, -12, 9, 6, 14, 1.4f, 6,
                    3.9f, -0.2f, 2.6f, -4, -0.3f, 2, -9, -5, 3.2f, 9.4f, -5.6f, 3)
            }
        };

        static float S(float a, float b, float v) => Noise.SmoothStep(a, b, v);
        static float Sin(float v) => MathF.Sin(v);

        // Schodki co step metrów: półki i pionowe ściany.
        static float Step(float v, float step)
        {
            float f = v / step, l = MathF.Floor(f);
            return (l + S(0.5f, 1, f - l)) * step;
        }

        // Kształt dziury zapadliska: odległość od środka, po poprawce na nieregularny brzeg.
        public static float PitDistance(float x, float z) => MathF.Sqrt(x * x + z * z) / PitEdge(MathF.Atan2(z, x));
        public static float PitEdge(float a) => 1 + 0.13f * Sin(a * 3 + 1) + 0.08f * Sin(a * 5);

        static float Flat(float x, float z) => -0.035f * z + 0.12f * Sin(x * 0.8f + z * 0.5f);

        // Wysokość ziemi z makiety. tunnel: z wykopem pod otwór (false: to, co jest nad otworem).
        public static float Height(CaveKind kind, float x, float z, bool tunnel)
        {
            var o = Of(kind);
            float ax = MathF.Abs(x);
            if (kind == CaveKind.Sinkhole)
                return 0.25f * Sin(x * 0.35f) + 0.2f * Sin(z * 0.4f) - 5.6f * (1 - S(1.9f, 3.5f, PitDistance(x, z)));
            if (kind == CaveKind.Mountain)
                return MountainHeight(o, x, z, ax, tunnel);
            float w = z + 0.45f * Sin(x * 0.8f) + 0.25f * Sin(x * 1.9f), flat = Flat(x, z);
            float steep = o.Hill * (1 - S(-2.9f, -0.3f, w)), soft = o.Hill * 0.85f * (1 - S(-10, 1, z));
            float y = flat + (o.Terraced ? steep + (soft - steep) * S(4.5f, 11, ax) : soft);
            if (o.Terraced)
            {
                float zb = z + 0.45f * Sin(x * 0.95f + 0.6f) + 0.25f * Sin(x * 2.1f + 1);
                float m = 4.7f * (1 - S(-3.6f, 0, zb)) + (o.Hill - 4.2f) * (1 - S(-9.5f, -3.4f, z + 0.8f * Sin(x * 0.5f)));
                m += (soft - m) * S(6, 12, ax);
                m += (Step(m, 1.5f) - m) * 0.62f * S(0.7f, 1.9f, m);
                y = flat + m + (0.3f * Sin(x * 0.8f + z * 0.6f) + 0.2f * Sin(x * 1.9f - z * 1.1f)) * S(4, 6, m);
            }
            if (tunnel && z < 0.9f)
            {
                float dig = o.Terraced ? (1 - S(o.Rx + 0.1f, o.Rx + 0.7f, ax)) * S(-o.Depth - 1.1f, -o.Depth - 0.6f, z)
                                       : (1 - S(o.Rx - 0.25f, o.Rx + 0.3f, ax)) * S(-o.Depth - 0.3f, -o.Depth + 0.1f, z);
                y += (Math.Min(y, flat) - y) * dig;
            }
            return y;
        }

        static float MountainHeight(CaveShape o, float x, float z, float ax, bool tunnel)
        {
            const float s = 1.9f;
            float ledge = o.MouthY, mouth = o.MouthZ;
            float w = z + 0.9f * Sin(x * 0.42f + 1) + 0.45f * Sin(x * 1.3f), foot = 2 * (1 - S(0.5f, 6, w));
            float y = foot + 12.5f * (1 - S(-6.6f, 1.2f, w)) + 3.6f * (1 - S(-16, -6, w));
            y *= 1 - 0.3f * S(8, 17, ax);
            y += (Step(y, s) - y) * 0.6f * S(2, 4, y);
            float zf = z - 1.1f + 0.3f * Sin(x * 1.15f + 0.4f) + 0.35f * Sin(x * 0.6f + 2);
            float front = ledge * (1 - S(-0.8f, 4.6f, zf));
            front += (Step(front, s) - front) * 0.6f * S(0.8f, 2.2f, front) * (1 - S(5.9f, 6.9f, front));
            float zb = z + 0.4f * Sin(x * 0.95f + 0.6f) + 0.25f * Sin(x * 2.1f + 1);
            float back = 4.3f * (1 - S(mouth - 1.3f, mouth - 0.1f, zb)) + 3.2f * (1 - S(-9.8f, -3.8f, zb))
                + 2.1f * (1 - S(-16, -8.5f, z + 0.8f * Sin(x * 0.5f)));
            back += (Step(back + ledge, s) - back - ledge) * 0.6f * S(3, 4.6f, back);
            float middle = front + back + foot * S(0.2f, 1.5f, z) * Math.Max(0, 1 - front / ledge);
            y += (middle - y) * (1 - S(3.6f, 6.8f, ax));
            y += (0.35f * Sin(x * 0.8f + z * 0.6f) + 0.22f * Sin(x * 1.9f - z * 1.1f)) * S(11, 14, y);
            if (tunnel && z < 0)
                y += (Math.Min(y, ledge) - y) * (1 - S(o.Rx + 0.1f, o.Rx + 0.7f, ax)) * S(mouth - o.Depth - 1.1f, mouth - o.Depth - 0.6f, z);
            return y + (-0.05f * z + 0.18f * Sin(x * 0.6f + z * 0.4f)) * S(0, 3, z);
        }
    }

    public sealed class CaveData
    {
        public CaveKind Kind;
        public float X, Z, DirX, DirZ;   // środek otworu (u stóp ściany) i kierunek, w który wychodzi
        public float Level;              // wysokość, na której makieta ma zero (m)
        public int Variant;              // los strumyka
        // Strumyk (tylko Water): oś w układzie jaskini, lustro i pół szerokości.
        public readonly List<Vec2> Stream = new List<Vec2>();
        public readonly List<float> StreamLevels = new List<float>(), StreamHalfWidths = new List<float>();
        public float MinX, MinZ, MaxX, MaxZ;   // prostokąt, w którym jaskinia cokolwiek zmienia

        public CaveShape Shape => CaveShape.Of(Kind);
        public bool Near(float x, float z) => x > MinX && z > MinZ && x < MaxX && z < MaxZ;
        public Vec2 At(float across, float along) => new Vec2(X - DirZ * across + DirX * along, Z + DirX * across + DirZ * along);
        public Vec2 Local(float x, float z) => new Vec2(-(x - X) * DirZ + (z - Z) * DirX, (x - X) * DirX + (z - Z) * DirZ);

        // Ile makiety, a ile terenu mapy (1 = sama makieta).
        public float Weight(float across, float along)
        {
            var o = Shape;
            float dz = along - o.CenterZ, r = MathF.Sqrt(across * across + dz * dz) / o.Radius;
            return 1 - Noise.SmoothStep(0.66f, 0.97f, r);
        }

        // Odległość od osi strumyka (m); level: lustro, half: pół szerokości, t: 0 w jaskini … 1 na końcu.
        public float StreamDistance(float across, float along, out float level, out float half, out float t)
        {
            float best = 1000f;
            level = half = t = 0;
            for (int k = 0; k + 1 < Stream.Count; k++)
            {
                Vec2 a = Stream[k], b = Stream[k + 1];
                float ex = b.X - a.X, ez = b.Y - a.Y;
                float s = Math.Clamp(((across - a.X) * ex + (along - a.Y) * ez) / (ex * ex + ez * ez), 0, 1);
                float ox = across - a.X - ex * s, oz = along - a.Y - ez * s, d = ox * ox + oz * oz;
                if (d >= best * best)
                    continue;
                best = MathF.Sqrt(d);
                level = StreamLevels[k] + (StreamLevels[k + 1] - StreamLevels[k]) * s;
                half = StreamHalfWidths[k] + (StreamHalfWidths[k + 1] - StreamHalfWidths[k]) * s;
                t = (k + s) / (Stream.Count - 1);
            }
            return best;
        }

        // Najbliższe miejsce obok wody: kamień, paproć albo drzewo z makiety odsuwa się, gdy strumyk płynie tędy.
        public Vec2 BesideStream(float across, float along, float margin)
        {
            if (Stream.Count == 0)
                return new Vec2(across, along);
            for (int k = 0; k < 24; k++)
            {
                float d = StreamDistance(across, along, out _, out float half, out _);
                if (d >= half + margin)
                    break;
                float left = StreamDistance(across - 0.2f, along, out _, out _, out _), right = StreamDistance(across + 0.2f, along, out _, out _, out _);
                across += left > right ? -0.25f : 0.25f;
            }
            return new Vec2(across, along);
        }

        public const float BankReach = 3.9f;   // m od osi strumyka, do ilu sięga gęsta siatka

        // Jak głęboko punkt leży w obszarze jaskini (m); ujemne na zewnątrz.
        public float Inside(float across, float along)
        {
            var o = Shape;
            float dz = along - o.CenterZ, inside = o.Radius - MathF.Sqrt(across * across + dz * dz);
            return Stream.Count == 0 || inside > 2f ? inside : Math.Max(inside, BankReach - StreamDistance(across, along, out _, out _, out _));
        }

        // Ziemia bez strumyka.
        internal float DryHeight(MapData map, float across, float along, bool tunnel = true)
        {
            var p = At(across, along);
            float h = map.HeightAt(p.X, p.Y), w = Weight(across, along);
            return w <= 0 ? h : h + (Level + CaveShape.Height(Kind, across, along, tunnel) - h) * w;
        }

        // Widoczna ziemia w punkcie jaskini.
        public float Height(MapData map, float across, float along, bool tunnel = true)
        {
            float y = DryHeight(map, across, along, tunnel);
            if (Stream.Count == 0 || !tunnel || along < Stream[0].Y)   // skała nad tunelem i za nim zostaje cała
                return y;
            // Koryto jak na makiecie: dno 0,4 m niżej niż brzeg, lustro 0,13 m pod brzegiem.
            float n = StreamDistance(across, along, out float level, out float half, out float t);
            float edge = half * 1.736f, soft = 0.05f + 1.55f * Noise.SmoothStep(0.5f, 2.5f, along);   // przy ścianie brzeg jest wąski
            if (n > edge + soft)
                return y;
            float bank = level + 0.13f, bed = n < edge ? bank - (0.22f + 0.25f * half) * (1 - n / edge) : bank + (y - bank) * Noise.SmoothStep(0, soft, n - edge);
            return bed + (y - bed) * Noise.SmoothStep(0.93f, 1f, t);   // koniec strumyka wsiąka w ziemię
        }

        // Wysokość rysowanego terenu: pod gęstą siatką niżej niż ona, na skraju zwykła.
        public float TerrainAt(MapData map, float x, float z)
        {
            float h = map.HeightAt(x, z);
            var c = Local(x, z);
            float t = Noise.SmoothStep(0.6f, 1.6f, Inside(c.X, c.Y));
            if (t <= 0)
                return h;
            float low = h;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var p = Local(x + dx, z + dz);
                low = Math.Min(low, Height(map, p.X, p.Y));
            }
            return Math.Max(0, h + (low - 0.4f - h) * t);
        }
    }

    public static class Caves
    {
        const int N = MapData.Resolution;
        const float Border = 60f;

        public static bool Covers(MapData map, float x, float z, float margin)
        {
            foreach (var c in map.Caves)
                if (x > c.MinX - margin && z > c.MinZ - margin && x < c.MaxX + margin && z < c.MaxZ + margin)
                {
                    var p = c.Local(x, z);
                    if (c.Inside(p.X, p.Y) > -margin)
                        return true;
                }
            return false;
        }

        // Wysokość widocznej ziemi: przy jaskini z gęstej siatki, wszędzie indziej z mapy.
        public static float SurfaceAt(MapData map, float x, float z)
        {
            foreach (var c in map.Caves)
                if (c.Near(x, z))
                {
                    var p = c.Local(x, z);
                    if (c.Inside(p.X, p.Y) > 0)
                        return c.Height(map, p.X, p.Y);
                }
            return map.HeightAt(x, z);
        }

        // [decyzja gracza z 2026-12-29] Wszystkie pięć rodzajów na losowych mapach. [propozycja Claude] Losowo 1–3 na mapę, każda innego
        // rodzaju; gdy brakuje dobrych miejsc, mniej. Wołane na samym końcu, z własnym losem: wysokości i reszta mapy się nie zmieniają.
        public static void Place(MapData map, MapRandom r)
        {
            int wanted = 1 + r.Next(3);
            var kinds = new List<CaveKind> { CaveKind.Cliff, CaveKind.Crevice, CaveKind.Water, CaveKind.Sinkhole, CaveKind.Mountain };
            while (wanted > 0 && kinds.Count > 0)
            {
                int k = r.Next(kinds.Count);
                var kind = kinds[k];
                kinds.RemoveAt(k);
                // Brak miejsca na wylosowany rodzaj: próbujemy następnego.
                if (PlaceOne(map, r, kind))
                    wanted--;
            }
        }

        const int Tries = 60;
        const float CavesApart = 250f, StartClearance = 60f, StreamStartGap = 30f, FallClearance = 60f;

        // Największa średnia różnica między terenem a makietą na jej skraju (m).
        static float MaxError(CaveKind kind) => kind switch
        {
            CaveKind.Mountain => 2.7f,
            CaveKind.Sinkhole => 0.6f,
            CaveKind.Crevice => 1f,
            _ => 1.5f
        };

        static bool PlaceOne(MapData map, MapRandom r, CaveKind kind)
        {
            // Los z lepszej połowy miejsc, żeby jaskinia nie stała zawsze w tym jednym najlepszym.
            var sites = Sites(map, kind, MaxError(kind));
            int good = (sites.Count + 1) / 2;
            for (int t = 0; t < Tries && good > 0; t++)
            {
                var site = sites[r.Next(good)];
                if (Create(map, kind, site.x, site.z, site.dirX, site.dirZ) != null)
                    return true;
            }
            return false;
        }

        // --- Dopasowanie miejsca ---------------------------------------------------------------

        const int Ring = 24;
        static readonly float[] RingAt = { 0.78f, 0.95f };

        // Jak bardzo (m) teren mapy różni się od makiety na jej skraju; level: na jakiej wysokości ją postawić.
        static float Fit(MapData map, CaveKind kind, float x, float z, float dirX, float dirZ, (Vec2 at, float y)[] ring, out float level)
        {
            Span<float> d = stackalloc float[Ring * 2];
            float sum = 0;
            for (int k = 0; k < ring.Length; k++)
            {
                var p = ring[k].at;
                d[k] = map.HeightAt(x - dirZ * p.X + dirX * p.Y, z + dirX * p.X + dirZ * p.Y) - ring[k].y;
                sum += d[k];
            }
            level = sum / ring.Length;
            float error = 0;
            foreach (float v in d)
                error += (v - level) * (v - level);
            return MathF.Sqrt(error / ring.Length);
        }

        static (Vec2, float)[] RingOf(CaveKind kind)
        {
            var o = CaveShape.Of(kind);
            var ring = new (Vec2, float)[Ring * 2];
            for (int k = 0; k < ring.Length; k++)
            {
                float a = k % Ring * MathF.PI * 2 / Ring, r = o.Radius * RingAt[k / Ring], x = MathF.Cos(a) * r, z = o.CenterZ + MathF.Sin(a) * r;
                ring[k] = (new Vec2(x, z), CaveShape.Height(kind, x, z, true));
            }
            return ring;
        }

        // Miejsca na jaskinię danego rodzaju, od najlepiej dopasowanego. error: średnia różnica od makiety (m).
        public static List<(float error, float x, float z, float dirX, float dirZ)> Sites(MapData map, CaveKind kind, float maxError)
        {
            var sites = new List<(float error, float x, float z, float dirX, float dirZ)>();
            var ring = RingOf(kind);
            float reach = kind == CaveKind.Mountain ? 12 : 8;
            for (float z = Border; z < N - Border; z += 6)
            for (float x = Border; x < N - Border; x += 6)
            {
                float gx = map.HeightAt(x - reach, z) - map.HeightAt(x + reach, z), gz = map.HeightAt(x, z - reach) - map.HeightAt(x, z + reach);
                float len = MathF.Sqrt(gx * gx + gz * gz), slope = len / (2 * reach);
                if (kind == CaveKind.Sinkhole ? slope > 0.08f : slope < 0.15f)
                    continue;
                float dirX = len > 1e-3f ? gx / len : 0, dirZ = len > 1e-3f ? gz / len : 1;
                float error = Fit(map, kind, x, z, dirX, dirZ, ring, out _);
                if (error < maxError && Suits(map, kind, x, z, dirX, dirZ))
                    sites.Add((error, x, z, dirX, dirZ));
            }
            sites.Sort((a, b) => a.error != b.error ? a.error.CompareTo(b.error) : a.z != b.z ? a.z.CompareTo(b.z) : a.x.CompareTo(b.x));
            return sites;
        }

        // Rodzaj miejsca: szczelina w lesie, zapadlisko na łące, jaskinia E w górach, żadna w wodzie ani przy śniegu.
        static bool Suits(MapData map, CaveKind kind, float x, float z, float dirX, float dirZ)
        {
            var type = map.TypeAt(x, z);
            if (kind == CaveKind.Mountain ? type != TerrainType.Mountain : type != TerrainType.Meadow && type != TerrainType.Hill && kind == CaveKind.Sinkhole)
                return false;
            float radius = CaveShape.Of(kind).Radius;
            int trees = 0;
            for (int k = 0; k < 80; k++)
            {
                float a = k % 16 * MathF.PI / 8, r = k < 16 ? radius * 0.6f : k < 32 ? radius + 4 : k < 48 ? 40 : k < 64 ? 65 : 90;   // 80 m od śniegu gra nie sadzi drzew
                int cx = (int)(x + MathF.Cos(a) * r), cz = (int)(z + MathF.Sin(a) * r);
                if (!MapData.InBounds(cx, cz))
                    continue;
                int i = MapData.Index(cx, cz);
                // Biel na szczytach widać już trochę niżej, niż zaczyna się ziemia rodzaju Snow (MapView.MountainColor).
                bool white = !map.Recipe.RoundedMountains && (map.Types[i] == TerrainType.Peak ? map.Heights[i] > 70 : map.Types[i] == TerrainType.Mountain && map.Heights[i] > 82);
                if (map.Ground[i] == GroundKind.Snow || white || k < 32 && (map.WaterDepth[i] > 0 || map.StillWater[i] > 0 || map.Wetland[i] != WetlandKind.None))
                    return false;
                if (kind != CaveKind.Mountain && k < 16 && (map.Ground[i] == GroundKind.Rock || map.Ground[i] == GroundKind.Scree))
                    return false;
                if (k < 32 && map.Forest[i] != 0)
                    trees++;
            }
            if (kind == CaveKind.Crevice && trees < 22 || kind == CaveKind.Sinkhole && trees > 6)
                return false;
            float sx = x - map.StartPosition.X, sz = z - map.StartPosition.Y;
            if (sx * sx + sz * sz < StartClearance * StartClearance)
                return false;
            foreach (var s in map.Springs)
            {
                if ((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) < 60 * 60)
                    return false;
                foreach (var p in s.Stream)
                    if ((p.X - x) * (p.X - x) + (p.Y - z) * (p.Y - z) < (radius + 8) * (radius + 8))
                        return false;
            }
            foreach (var fall in map.Waterfalls)
                if ((fall.X - x) * (fall.X - x) + (fall.Z - z) * (fall.Z - z) < FallClearance * FallClearance)
                    return false;
            foreach (var other in map.Caves)
                if ((other.X - x) * (other.X - x) + (other.Z - z) * (other.Z - z) < CavesApart * CavesApart)
                    return false;
            foreach (var gully in map.Gullies)
                foreach (var bed in gully.Bed)
                    if ((bed.X - x) * (bed.X - x) + (bed.Y - z) * (bed.Y - z) < (radius + 12) * (radius + 12))
                        return false;
            return true;
        }

        // Stawia jaskinię w podanym miejscu: usuwa stąd drzewa i kamienie mapy, sadzi drzewa z makiety.
        // null: strumyk nie ma dokąd spłynąć.
        public static CaveData Create(MapData map, CaveKind kind, float x, float z, float dirX, float dirZ)
        {
            var c = new CaveData { Kind = kind, X = x, Z = z, DirX = dirX, DirZ = dirZ, Variant = (int)(Noise.Hash((int)x, (int)z, map.Seed) & 0x7FFFFFF) };
            Fit(map, kind, x, z, dirX, dirZ, RingOf(kind), out c.Level);
            var o = c.Shape;
            if (kind == CaveKind.Water && !TraceStream(map, c))
                return null;
            var middle = c.At(0, o.CenterZ);
            float reach = o.Radius + 2;
            (c.MinX, c.MinZ, c.MaxX, c.MaxZ) = (middle.X - reach, middle.Y - reach, middle.X + reach, middle.Y + reach);
            foreach (var s in c.Stream)
            {
                var p = c.At(s.X, s.Y);
                c.MinX = Math.Min(c.MinX, p.X - 6);
                c.MinZ = Math.Min(c.MinZ, p.Y - 6);
                c.MaxX = Math.Max(c.MaxX, p.X + 6);
                c.MaxZ = Math.Max(c.MaxZ, p.Y + 6);
            }
            if (c.MinX < 4 || c.MinZ < 4 || c.MaxX > N - 4 || c.MaxZ > N - 4)
                return null;

            map.Trees.RemoveAll(tree =>
            {
                float far = Math.Max(Math.Max(c.MinX - tree.X, tree.X - c.MaxX), Math.Max(c.MinZ - tree.Z, tree.Z - c.MaxZ));
                if (far > 12)
                    return false;
                var p = c.Local(tree.X, tree.Z);
                float inside = c.Inside(p.X, p.Y);
                // Leżące drzewo ma kilkanaście metrów długości. Korony dużych drzew nie wchodzą w miejsce jaskini.
                bool lying = tree.Kind >= TreeKind.FallenConifer || tree.Kind == TreeKind.DeadLog;
                bool front = p.Y > 0 && p.Y < o.Radius + 14 && MathF.Abs(p.X) < 7;   // przed otworem wolno, żeby było go widać
                return inside > (lying ? -12f : -1.5f) || front;
            });
            map.Rocks.RemoveAll(rock =>
            {
                var p = c.Local(rock.X, rock.Z);
                return c.Near(rock.X, rock.Z) && c.Inside(p.X, p.Y) > -rock.Size;
            });
            void Plant(CaveSpot[] spots, TreeKind tree, float full)
            {
                foreach (var s in spots)
                {
                    var beside = c.BesideStream(s.X, s.Z, 1.2f);
                    var p = c.At(beside.X, beside.Y);
                    map.Trees.Add(new TreeData { X = p.X, Z = p.Y, Kind = tree, Size = s.Size / full, Height = 1 });
                }
            }
            Plant(o.Spruces, TreeKind.Conifer, 12f);
            Plant(o.Leafy, TreeKind.Maple, 9.5f);
            map.Caves.Add(c);
            return c;
        }


        // [decyzja gracza z 2026-12-29] Strumyk C na każdej mapie płynie inaczej: losowy kierunek, zakręty, szerokość i długość.
        // [liczby: propozycja Claude] 18–80 m długości, 1–1,9 m szerokości; na skraju makiety przejmuje go spadek terenu,
        // a na końcu zwęża się i wsiąka w trawę.
        const float MinCaveStream = 18f, MaxCaveStream = 80f, StreamStep = 0.7f, StreamWaterGap = 18f;

        static bool TraceStream(MapData map, CaveData c)
        {
            var r = new MapRandom((uint)c.Variant);
            float length = r.Range(MinCaveStream + 4, MaxCaveStream), width = r.Range(0.5f, 0.95f);
            float turn = r.Range(-0.4f, 0.4f);                                                  // w którą stronę wychodzi z jaskini
            float wide = r.Range(0.3f, 0.85f), wideStep = r.Range(2.2f, 4.2f), wideAt = r.Range(0f, 6.28f);   // duże zakola
            float fine = r.Range(0.1f, 0.4f), fineStep = r.Range(0.9f, 1.6f), fineAt = r.Range(0f, 6.28f);    // drobne skręty
            float x = r.Range(-0.35f, 0.35f), z = -3.4f, hx = MathF.Sin(turn), hz = MathF.Cos(turn), gone = 0;
            while (gone < length)
            {
                var w = c.At(x, z);
                if (w.X < 20 || w.Y < 20 || w.X > N - 20 || w.Y > N - 20 || NearWet(map, w) || Springs.WaterDistance(map, w.X, w.Y) < 8
                    || Vec2.Distance(w, map.StartPosition) < StreamStartGap)
                    break;
                c.Stream.Add(new Vec2(x, z));
                if (z < 0.6f)
                {
                    z += StreamStep;   // w tunelu prosto
                    continue;
                }
                gone += StreamStep;
                float outside = 1 - c.Weight(x, z);
                if (outside > 0)
                {
                    float H(float dx, float dz) { var p = c.At(x + dx, z + dz); return map.HeightAt(p.X, p.Y); }
                    float gx = H(-3, 0) - H(3, 0), gz = H(0, -3) - H(0, 3), g = MathF.Sqrt(gx * gx + gz * gz) + 1e-4f;
                    if (g > 6 * 0.5f)
                        break;   // za stromo: brzeg byłby poszarpany
                    float pull = Math.Min(1, g / 0.3f) * 0.25f * outside, nx = hx + gx / g * pull, nz = hz + gz / g * pull, len = MathF.Sqrt(nx * nx + nz * nz);
                    (hx, hz) = (nx / len, nz / len);
                }
                float bend = (wide * MathF.Sin(gone / wideStep + wideAt) + fine * MathF.Sin(gone / fineStep + fineAt)) * Math.Min(1, gone / 3f);
                float cos = MathF.Cos(bend), sin = MathF.Sin(bend);
                x += (hx * cos + hz * sin) * StreamStep;
                z += (hz * cos - hx * sin) * StreamStep;
            }
            float level = float.MaxValue;
            for (int k = 0; k < c.Stream.Count; k++)
            {
                float h = c.DryHeight(map, c.Stream[k].X, c.Stream[k].Y);
                level = Math.Min(level - 0.004f, h - 0.13f);
                if (h - level > 0.9f)
                {
                    c.Stream.RemoveRange(k, c.Stream.Count - k);   // dalej teren się podnosi
                    break;
                }
                c.StreamLevels.Add(level);
            }
            int count = c.Stream.Count;
            for (int k = 0; k < count; k++)
            {
                float s = k * StreamStep, wobble = 1 + 0.12f * MathF.Sin(s / 1.7f + fineAt) + 0.08f * MathF.Sin(s / 0.8f + wideAt);
                c.StreamHalfWidths.Add(width * (k < 6 ? 1 : wobble) * (1 - 0.75f * Noise.SmoothStep(count * 0.45f, count - 1, k)));
            }
            return count * StreamStep >= MinCaveStream + 4;
        }

        static bool NearWet(MapData map, Vec2 p)
        {
            for (int k = 0; k < 12; k++)
            {
                int cx = (int)(p.X + MathF.Cos(k * MathF.PI / 6) * StreamWaterGap), cz = (int)(p.Y + MathF.Sin(k * MathF.PI / 6) * StreamWaterGap);
                int i = MapData.Index(Math.Clamp(cx, 0, N - 1), Math.Clamp(cz, 0, N - 1));
                if (map.WaterDepth[i] > 0 || map.StillWater[i] > 0)
                    return true;
            }
            return false;
        }

        // Okolica pod mapą (MapBackdrop) leży tylko 0,5 m pod terenem: pod jaskinią schodzi niżej, żeby nie zasłoniła dziury i tunelu.
        public static void LowerBackdrop(MapData map, MapBackdrop backdrop)
        {
            foreach (var c in map.Caves)
            {
                float s = backdrop.Spacing, reach = c.Shape.Radius + 1.5f * s;
                int x0 = (int)((c.X - reach - backdrop.Origin) / s), x1 = (int)((c.X + reach - backdrop.Origin) / s) + 1;
                int z0 = (int)((c.Z - reach - backdrop.Origin) / s), z1 = (int)((c.Z + reach - backdrop.Origin) / s) + 1;
                for (int z = Math.Max(z0, 0); z <= Math.Min(z1, backdrop.Samples - 1); z++)
                for (int x = Math.Max(x0, 0); x <= Math.Min(x1, backdrop.Samples - 1); x++)
                    if (backdrop.IsHidden(x, z))
                        backdrop.Heights[z * backdrop.Samples + x] = Math.Min(backdrop.Heights[z * backdrop.Samples + x], c.Level - 8f);
            }
        }
    }
}

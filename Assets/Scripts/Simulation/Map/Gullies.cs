// Jary (decyzja gracza): rozcięcia w kształcie litery V w zboczach wzgórz, 5–20 m głębokości, rozgałęzione,
// zarośnięte lasem lub krzakami, z kamieniami i suchym korytem na dnie.
// [propozycja Claude, przyjęta przez gracza]
//   - tylko wygląd: jar zmienia kształt terenu, ale nie to, gdzie można chodzić (rodzaj terenu i koszty ruchu
//     zostają, las w jarze jest rzadki, więc też nie spowalnia),
//   - losowo kilka do kilkunastu na mapę, tylko na zboczach wzgórz, z dala od wody,
//   - bez pionowych ścian: zbocza jaru mają ok. 30–37° (0,6–0,75 m na m).
// [propozycja Claude] Jar zaczyna się wyżej na stoku i biegnie w dół najbardziej stromą drogą, 60–220 m;
// najgłębszy jest w środkowej części, a u wylotu płynnie wychodzi na płaskie. Dno zawsze opada (suche koryto
// okresowego potoku). Do jaru dochodzą 0–2 boczne, płytsze odnogi.
using System;
using System.Collections.Generic;
using Osada.Simulation.Core;

namespace Osada.Simulation.Map
{
    // Jeden jar albo jego odnoga: linia dna (punkty co 2 m, od góry do wylotu) i największa głębokość (m).
    public sealed class GullyData
    {
        public readonly List<Vec2> Bed = new List<Vec2>();
        public float Depth;
        public bool Branch;
    }

    internal static class Gullies
    {
        const int N = MapData.Resolution;
        const float Step = 2f;          // m między punktami dna
        const float Margin = 70f;       // m od brzegu mapy
        const float WaterClearance = 35f;

        // Wycina jary w map.Heights (metry). Zwraca komórki dna (suche koryto), żeby po BuildGround oznaczyć je żwirem.
        public static List<int> Carve(MapData map, MapRandom r)
        {
            var bedCells = new List<int>();
            int wanted = 4 + r.Next(10);
            var bedMask = new bool[N * N];
            for (int tries = 0; tries < 600 && CountMain(map) < wanted; tries++)
            {
                float x = r.Range(Margin, N - Margin), z = r.Range(Margin, N - Margin);
                float maxLength = r.Range(60f, 220f), depth = r.Range(5f, 20f);
                int branches = r.Next(3);
                float wobble = r.Range(0f, 1000f);
                int i = MapData.Index((int)x, (int)z);
                if (map.Types[i] != TerrainType.Hill || MapGenerator.SlopeAt(map.Heights, (int)x, (int)z) < 0.12f)
                    continue;
                if (!FarFromWater(map, x, z, WaterClearance) || NearOtherGully(map, x, z, 140f))
                    continue;
                var bed = Trace(map, x, z, maxLength, wobble, bedMask, out _);
                if (bed.Count * Step < 60f)
                    continue;
                var gully = new GullyData { Depth = depth };
                gully.Bed.AddRange(bed);
                CarveBed(map, gully, bedMask, bedCells, wobble);
                map.Gullies.Add(gully);

                for (int b = 0; b < branches; b++)
                {
                    int j = (int)(bed.Count * r.Range(0.3f, 0.7f));
                    var p = bed[j];
                    var dir = bed[Math.Min(j + 2, bed.Count - 1)] - bed[Math.Max(j - 2, 0)];
                    dir = dir * (1f / MathF.Max(dir.Length, 1e-3f));
                    float side = r.NextFloat() < 0.5f ? -1f : 1f, off = r.Range(30f, 55f), back = r.Range(10f, 30f);
                    var start = p + new Vec2(-dir.Y, dir.X) * (side * off) - dir * back;
                    if (start.X < Margin || start.Y < Margin || start.X > N - Margin || start.Y > N - Margin)
                        continue;
                    if (map.Types[MapData.Index((int)start.X, (int)start.Y)] != TerrainType.Hill)
                        continue;
                    var branch = Trace(map, start.X, start.Y, 120f, wobble + 77 * (b + 1), bedMask, out bool joined);
                    if (!joined || branch.Count * Step < 24f)
                        continue;
                    var g = new GullyData { Depth = depth * r.Range(0.35f, 0.6f), Branch = true };
                    g.Bed.AddRange(branch);
                    CarveBed(map, g, bedMask, bedCells, wobble + 31 * (b + 1));
                    map.Gullies.Add(g);
                }
            }
            return bedCells;
        }

        static int CountMain(MapData map)
        {
            int c = 0;
            foreach (var g in map.Gullies)
                if (!g.Branch)
                    c++;
            return c;
        }

        // Dno biegnie w dół stoku (najbardziej stromo, z lekkim wężykiem). Kończy się u podnóża (płasko), przy wodzie,
        // w górach albo (dla odnogi) w dnie innego jaru: joined.
        static List<Vec2> Trace(MapData map, float x, float z, float maxLength, float wobble, bool[] bedMask, out bool joined)
        {
            var pts = new List<Vec2> { new Vec2(x, z) };
            joined = false;
            Vec2 dir = new Vec2(0, 0);
            int flat = 0;
            for (float len = 0; len < maxLength; len += Step)
            {
                var g = Gradient(map, x, z);
                float gl = g.Length;
                if (gl < 0.04f)
                    flat++;
                else
                    flat = 0;
                if (flat > 4)
                    break;
                var down = gl > 1e-4f ? g * (-1f / gl) : dir;
                var d = dir.Length < 1e-4f ? down : dir * 0.6f + down * 0.4f;
                float a = (Noise.Fbm(len / 40f, wobble, 991, 2) - 0.5f) * 1.2f;   // łagodne zakręty dna
                float ca = MathF.Cos(a), sa = MathF.Sin(a);
                d = new Vec2(d.X * ca - d.Y * sa, d.X * sa + d.Y * ca);
                d = d * (1f / MathF.Max(d.Length, 1e-4f));
                dir = d;
                x += d.X * Step;
                z += d.Y * Step;
                if (x < Margin * 0.5f || z < Margin * 0.5f || x > N - Margin * 0.5f || z > N - Margin * 0.5f)
                    break;
                int i = MapData.Index((int)x, (int)z);
                var t = map.Types[i];
                if (t != TerrainType.Hill && t != TerrainType.Meadow)
                    break;
                if (!FarFromWater(map, x, z, WaterClearance))
                    break;
                pts.Add(new Vec2(x, z));
                if (bedMask[i])
                {
                    joined = true;
                    break;
                }
            }
            return pts;
        }

        static Vec2 Gradient(MapData map, float x, float z)
        {
            int cx = Math.Clamp((int)x, 3, N - 4), cz = Math.Clamp((int)z, 3, N - 4);
            float dx = map.Heights[MapData.Index(cx + 3, cz)] - map.Heights[MapData.Index(cx - 3, cz)];
            float dz = map.Heights[MapData.Index(cx, cz + 3)] - map.Heights[MapData.Index(cx, cz - 3)];
            return new Vec2(dx / 6f, dz / 6f);
        }

        // Przekrój V: dno wąskie (ok. 1,5 m), zbocza ok. 0,6–0,75 m na m, nierówne (szum). Teren tylko obniżamy.
        static void CarveBed(MapData map, GullyData gully, bool[] bedMask, List<int> bedCells, float seed)
        {
            var bed = gully.Bed;
            int n = bed.Count;
            var level = new float[n];
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)Math.Max(1, n - 1);
                float along = k * Step, toEnd = (n - 1 - k) * Step;
                // Głowa jaru jest dość stroma (ok. 15 m), wylot długi (do ok. 40% długości, najwyżej ok. 60 m).
                float depth = gully.Depth * Noise.SmoothStep(0, 15f, along)
                    * Noise.SmoothStep(0, MathF.Min(60f, 0.4f * n * Step), toEnd)
                    * (0.8f + 0.4f * Noise.Fbm(t * 4f, seed, 993, 2));
                level[k] = HeightAt(map, bed[k]) - depth;
                if (k > 0)
                    level[k] = MathF.Min(level[k], level[k - 1] - 0.03f);
            }
            // Zasięg z zapasem: zbocze wzgórza w bok od jaru też się wznosi, a ucięty stożek robiłby uskok na skraju.
            float reach = gully.Depth / 0.6f + 60f;
            for (int k = 0; k < n; k++)
            {
                var p = bed[k];
                int x0 = Math.Max(0, (int)(p.X - reach)), x1 = Math.Min(N - 1, (int)(p.X + reach));
                int z0 = Math.Max(0, (int)(p.Y - reach)), z1 = Math.Min(N - 1, (int)(p.Y + reach));
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - p.X, dz = z + 0.5f - p.Y;
                    float d = MathF.Sqrt(dx * dx + dz * dz);
                    if (d > reach || level[k] + (d - 0.8f) * 0.6f >= map.Heights[MapData.Index(x, z)])
                        continue;
                    int i = MapData.Index(x, z);
                    float wall = 0.6f + 0.15f * Noise.Fbm(x / 9f, z / 9f, 995, 2);
                    float target = level[k] + MathF.Max(0, d - 0.8f) * wall;
                    if (target >= map.Heights[i])
                        continue;
                    map.Heights[i] = target;
                    // Zarośnięty jar: rzadki las i krzaki na zboczach i dnie (Forest 1 nie zmienia kosztu ruchu).
                    if (map.Forest[i] == 0 && d < gully.Depth / 0.6f + 3f)
                        map.Forest[i] = 1;
                    if (d < 1.6f && !bedMask[i])
                    {
                        bedMask[i] = true;
                        bedCells.Add(i);
                    }
                }
            }
        }

        static float HeightAt(MapData map, Vec2 p) =>
            map.Heights[MapData.Index(Math.Clamp((int)p.X, 0, N - 1), Math.Clamp((int)p.Y, 0, N - 1))];

        static bool FarFromWater(MapData map, float x, float z, float radius)
        {
            int cx = (int)x, cz = (int)z, step = 5;
            for (int dz = -(int)radius; dz <= radius; dz += step)
            for (int dx = -(int)radius; dx <= radius; dx += step)
            {
                if (dx * dx + dz * dz > radius * radius)
                    continue;
                int px = Math.Clamp(cx + dx, 0, N - 1), pz = Math.Clamp(cz + dz, 0, N - 1);
                int i = MapData.Index(px, pz);
                var t = map.Types[i];
                if (map.WaterDepth[i] > 0 || t == TerrainType.DeepWater || t == TerrainType.ShallowWater)
                    return false;
            }
            return true;
        }

        static bool NearOtherGully(MapData map, float x, float z, float radius)
        {
            foreach (var g in map.Gullies)
                foreach (var p in g.Bed)
                    if ((p.X - x) * (p.X - x) + (p.Y - z) * (p.Y - z) < radius * radius)
                        return true;
            return false;
        }
    }
}

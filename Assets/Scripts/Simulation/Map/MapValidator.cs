// Sprawdzenie grywalności wylosowanej mapy (zasady z sekcji 5.2 dokumentu):
//   - góry zajmują najwyżej około 1/4 mapy,
//   - rzeki nie biegną tuż przy brzegu mapy,
//   - jest miejsce startu: łąka blisko lasu i wody, z płaskim terenem pod pierwsze budynki,
//   - z miejsca startu da się dojść do większości mapy, choćby przez brody.
// Gdy mapa nie przejdzie, generator losuje kolejną próbę z tego samego ziarna.
using System;
using System.Collections.Generic;
using Osada.Simulation.Core;

namespace Osada.Simulation.Map
{
    public sealed class MapValidation
    {
        public bool Passed;
        public string FailReason = "";      // krótki opis po angielsku, do podglądu w grze
        public float MountainShare;         // część mapy zajęta przez góry (0..1)
        public float ReachableShare;        // część przejezdnego terenu osiągalna ze startu (0..1)
    }

    public static class MapValidator
    {
        // [propozycja Claude] Progi zasad grywalności.
        const float MaxMountainShare = 0.25f;
        const float MinRiverEdgeDistance = 40f;  // m
        const float MinReachableShare = 0.85f;
        const float StartEdgeMargin = 150f;      // m, start nie przy brzegu mapy
        const float StartForestRadius = 60f;     // m, las najdalej tyle od startu
        const float StartWaterRadius = 80f;      // m, woda najdalej tyle od startu
        const float StartClearRadius = 12f;      // m, tyle wolnej, płaskiej łąki wokół startu
        const float StartMaxSlope = 3f;          // m różnicy wysokości na tym obszarze

        const int N = MapData.Resolution;

        public static MapValidation Validate(MapData map, MapRandom r)
        {
            var result = new MapValidation();

            int mountains = 0;
            foreach (var t in map.Types)
                if (t == TerrainType.Mountain || t == TerrainType.Peak)
                    mountains++;
            result.MountainShare = mountains / (float)(N * N);
            if (result.MountainShare > MaxMountainShare)
                return Fail(result, "too many mountains");

            if (!RiversAwayFromEdges(map))
                return Fail(result, "river too close to map edge");

            if (!FindStart(map, r, out var start))
                return Fail(result, "no good start position");
            map.StartPosition = start;

            result.ReachableShare = ReachableShare(map, start);
            if (result.ReachableShare < MinReachableShare)
                return Fail(result, "too much of the map unreachable");

            result.Passed = true;
            return result;
        }

        static MapValidation Fail(MapValidation result, string reason)
        {
            result.Passed = false;
            result.FailReason = reason;
            return result;
        }

        // Rzeka wpływa na mapę z brzegu, ale potem (od 15% do 85% biegu) trzyma się z dala od brzegów.
        static bool RiversAwayFromEdges(MapData map)
        {
            foreach (var river in map.Rivers)
            {
                int n = river.Points.Count;
                for (int i = n * 15 / 100; i < n - n * 15 / 100; i++)
                {
                    var p = river.Points[i];
                    float toEdge = MathF.Min(MathF.Min(p.X, MapData.SizeMeters - p.X), MathF.Min(p.Y, MapData.SizeMeters - p.Y));
                    if (toEdge < MinRiverEdgeDistance)
                        return false;
                }
            }
            return true;
        }

        // Szukamy miejsca startu na siatce co 8 m. Spośród dobrych miejsc wybieramy to bliżej środka mapy,
        // z odrobiną losowości, żeby start nie był zawsze dokładnie w środku.
        static bool FindStart(MapData map, MapRandom r, out Vec2 start)
        {
            const int cell = 8;
            const int cn = N / cell;

            // Dla każdego kwadratu 8×8 m: czy jest w nim las, czy jest woda.
            var hasForest = new bool[cn * cn];
            var hasWater = new bool[cn * cn];
            for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                int i = MapData.Index(x, z), c = z / cell * cn + x / cell;
                if (map.Forest[i] > 0)
                    hasForest[c] = true;
                var t = map.Types[i];
                if (t == TerrainType.ShallowWater || t == TerrainType.DeepWater)
                    hasWater[c] = true;
            }

            int margin = (int)(StartEdgeMargin / cell);
            int forestCells = (int)(StartForestRadius / cell), waterCells = (int)(StartWaterRadius / cell);
            float bestScore = float.MaxValue;
            start = default;
            for (int cz = margin; cz < cn - margin; cz++)
            for (int cx = margin; cx < cn - margin; cx++)
            {
                float px = cx * cell + cell / 2f, pz = cz * cell + cell / 2f;
                if (!IsClearMeadow(map, px, pz))
                    continue;
                if (!AnyWithin(hasForest, cn, cx, cz, forestCells) || !AnyWithin(hasWater, cn, cx, cz, waterCells))
                    continue;

                float toCenter = Vec2.Distance(new Vec2(px, pz), new Vec2(N / 2f, N / 2f)) / MapData.SizeMeters;
                float score = toCenter + r.NextFloat() * 0.25f;
                if (score < bestScore)
                {
                    bestScore = score;
                    start = new Vec2(px, pz);
                }
            }
            return bestScore < float.MaxValue;
        }

        // Wokół punktu jest łąka bez lasu i wody, prawie płaska.
        static bool IsClearMeadow(MapData map, float px, float pz)
        {
            float minH = float.MaxValue, maxH = float.MinValue;
            for (float dz = -StartClearRadius; dz <= StartClearRadius; dz += 3)
            for (float dx = -StartClearRadius; dx <= StartClearRadius; dx += 3)
            {
                if (dx * dx + dz * dz > StartClearRadius * StartClearRadius)
                    continue;
                int x = (int)(px + dx), z = (int)(pz + dz);
                int i = MapData.Index(x, z);
                if (map.Types[i] != TerrainType.Meadow || map.Forest[i] != 0 || map.Wetland[i] != WetlandKind.None)
                    return false;
                minH = MathF.Min(minH, map.Heights[i]);
                maxH = MathF.Max(maxH, map.Heights[i]);
            }
            return maxH - minH <= StartMaxSlope;
        }

        static bool AnyWithin(bool[] grid, int cn, int cx, int cz, int radius)
        {
            for (int z = Math.Max(0, cz - radius); z <= Math.Min(cn - 1, cz + radius); z++)
            for (int x = Math.Max(0, cx - radius); x <= Math.Min(cn - 1, cx + radius); x++)
            {
                int dx = x - cx, dz = z - cz;
                if (dx * dx + dz * dz <= radius * radius && grid[z * cn + x])
                    return true;
            }
            return false;
        }

        // Przeszukiwanie wszerz po siatce co 4 m: ile przejezdnego terenu da się osiągnąć ze startu.
        static float ReachableShare(MapData map, Vec2 start)
        {
            const int cell = 4;
            const int cn = N / cell;
            var passable = new bool[cn * cn];
            int passableCount = 0;
            for (int cz = 0; cz < cn; cz++)
            for (int cx = 0; cx < cn; cx++)
            {
                if (map.Costs.IsPassable(cx * cell + cell / 2, cz * cell + cell / 2))
                {
                    passable[cz * cn + cx] = true;
                    passableCount++;
                }
            }

            var visited = new bool[cn * cn];
            var queue = new Queue<int>();
            int first = (int)(start.Y / cell) * cn + (int)(start.X / cell);
            if (!passable[first])
                return 0;
            visited[first] = true;
            queue.Enqueue(first);
            int reached = 0;
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                reached++;
                int cx = c % cn, cz = c / cn;
                Visit(cx + 1, cz);
                Visit(cx - 1, cz);
                Visit(cx, cz + 1);
                Visit(cx, cz - 1);
            }
            return reached / (float)passableCount;

            void Visit(int x, int z)
            {
                if (x < 0 || z < 0 || x >= cn || z >= cn)
                    return;
                int c = z * cn + x;
                if (!passable[c] || visited[c])
                    return;
                visited[c] = true;
                queue.Enqueue(c);
            }
        }
    }
}

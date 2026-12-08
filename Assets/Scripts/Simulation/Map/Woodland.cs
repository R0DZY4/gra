// Drzewa poza zwartym lasem i polany w lesie (decyzja gracza):
//   - polany: w głębi dużych lasów otwarte, nieregularne płaty łąki (ok. 20–60 m), na skraju rzadszy las,
//   - samotne drzewa: pojedyncze, rozłożyste drzewa na łąkach, z dala od lasu (na mokrej łące samotna wierzba),
//   - kępy: małe grupki 3–7 drzew na łące,
//   - brzozy na wrzosowiskach (te na skraju lasu wybiera PlaceTrees).
// [propozycja Claude: liczby] Kilkadziesiąt samotnych drzew i ok. 15–30 kęp na mapę; polany tylko tam,
// gdzie las ciągnie się co najmniej ok. 50 m w każdą stronę.
using System;

namespace Osada.Simulation.Map
{
    internal static class Woodland
    {
        const int N = MapData.Resolution;
        const float ClearingScale = 55f;     // m, wielkość plam szumu, z których powstają polany
        const float ClearingThreshold = 0.7f; // im wyżej, tym rzadsze i mniejsze polany
        const float ClearingEdge = 0.05f;     // szerokość (w szumie) pasa rzadszego lasu wokół polany
        const float DeepRadius = 50f;         // m, jak daleko las musi sięgać wokół polany

        // Wycina polany w gęstym lesie. Wołane zaraz po BuildForest, przed rodzajem ziemi i drzewami.
        public static void MakeClearings(byte[] forest, int s)
        {
            var result = (byte[])forest.Clone();
            System.Threading.Tasks.Parallel.For(0, N, z =>
            {
                for (int x = 0; x < N; x++)
                {
                    int i = MapData.Index(x, z);
                    if (forest[i] != 2)
                        continue;
                    float c = Noise.Fbm(x / ClearingScale, z / ClearingScale, s + 130, 3);
                    if (c < ClearingThreshold - ClearingEdge)
                        continue;
                    // Polana tylko w głębi lasu: im mniej lasu dookoła, tym wyższy próg (płynnie, bez cięcia).
                    float deep = ForestAround(forest, x, z);
                    float threshold = ClearingThreshold + (1 - deep) * 1.2f;
                    if (c > threshold)
                        result[i] = 0;
                    else if (c > threshold - ClearingEdge)
                        result[i] = 1;
                }
            });
            Array.Copy(result, forest, forest.Length);
        }

        // Jaka część punktów wokół (dwa pierścienie) leży w lesie, 0..1.
        static float ForestAround(byte[] forest, int x, int z)
        {
            int inside = 0, total = 0;
            for (int ring = 1; ring <= 2; ring++)
            {
                float radius = DeepRadius * ring / 2f;
                int count = ring * 6;
                for (int k = 0; k < count; k++)
                {
                    float a = (k + 0.5f * ring) * MathF.PI * 2 / count;
                    int px = (int)(x + MathF.Cos(a) * radius), pz = (int)(z + MathF.Sin(a) * radius);
                    total++;
                    if (px >= 0 && pz >= 0 && px < N && pz < N && forest[MapData.Index(px, pz)] != 0)
                        inside++;
                }
            }
            return inside / (float)total;
        }

        // Samotne drzewa i kępy na łąkach. Wołane po zwykłym lesie (osobny los, żeby las się nie zmieniał).
        public static void PlaceMeadowTrees(MapData map, MapRandom r)
        {
            int s = map.NoiseSeed;
            const int loneBlock = 48;
            for (int bz = 0; bz < N / loneBlock; bz++)
            for (int bx = 0; bx < N / loneBlock; bx++)
            {
                float x = bx * loneBlock + r.NextFloat() * loneBlock, z = bz * loneBlock + r.NextFloat() * loneBlock;
                float chance = r.NextFloat(), size = r.Range(1.1f, 1.5f);
                if (chance > 0.07f || !OpenMeadow(map, x, z, 14f))
                    continue;
                // Na mokrej łące samotna wierzba (łęg), gdzie indziej rozłożyste drzewo liściaste.
                var ground = map.GroundAt(x, z);
                var kind = ground == GroundKind.WetMeadow ? TreeKind.Riparian : TreeKind.Solitary;
                map.Trees.Add(new TreeData { X = x, Z = z, Size = size, Kind = kind });
            }

            const int clumpBlock = 96;
            for (int bz = 0; bz < N / clumpBlock; bz++)
            for (int bx = 0; bx < N / clumpBlock; bx++)
            {
                float x = bx * clumpBlock + r.NextFloat() * clumpBlock, z = bz * clumpBlock + r.NextFloat() * clumpBlock;
                float chance = r.NextFloat();
                int count = 3 + r.Next(5);
                float spread = r.Range(5f, 11f);
                if (chance > 0.14f || !OpenMeadow(map, x, z, 18f))
                    continue;
                for (int k = 0; k < count; k++)
                {
                    float a = r.NextFloat() * MathF.PI * 2, d = MathF.Sqrt(r.NextFloat()) * spread;
                    float px = x + MathF.Cos(a) * d, pz = z + MathF.Sin(a) * d;
                    float size = r.Range(0.8f, 1.2f);
                    if (!OpenMeadow(map, px, pz, 0f))
                        continue;
                    int i = MapData.Index((int)px, (int)pz);
                    var kind = MapGenerator.ChooseTreeKind(s, px, pz, map.Heights[i], map.Types[i], map.Ground[i]);
                    map.Trees.Add(new TreeData { X = px, Z = pz, Size = size, Kind = kind });
                }
            }
        }

        // [decyzja gracza] Brzozy na wrzosowiskach: rzadko rozsiane, gęściej w płatach (brzezina na wrzosowisku).
        public static void PlaceHeathBirches(MapData map, MapRandom r)
        {
            int s = map.NoiseSeed;
            const int block = 16;
            for (int bz = 0; bz < N / block; bz++)
            for (int bx = 0; bx < N / block; bx++)
            {
                float x = bx * block + r.NextFloat() * block, z = bz * block + r.NextFloat() * block;
                float chance = r.NextFloat(), size = r.Range(0.8f, 1.15f);
                if (map.GroundAt(x, z) != GroundKind.Heath || !OpenMeadow(map, x, z, 0f))
                    continue;
                float patch = Noise.Fbm(x / 150f, z / 150f, s + 980, 2);
                if (chance > (patch > 0.55f ? 0.4f : 0.05f))
                    continue;
                map.Trees.Add(new TreeData { X = x, Z = z, Size = size, Kind = TreeKind.Birch });
            }
        }

        // Otwarta łąka: bez lasu (także w promieniu clear), wody, mokradeł, łach i stromizny.
        static bool OpenMeadow(MapData map, float x, float z, float clear)
        {
            if (x < 2 || z < 2 || x >= N - 2 || z >= N - 2)
                return false;
            int cx = (int)x, cz = (int)z;
            int i = MapData.Index(cx, cz);
            var t = map.Types[i];
            if ((t != TerrainType.Meadow && t != TerrainType.Hill) || map.Forest[i] != 0)
                return false;
            if (MapGenerator.SlopeAt(map.Heights, cx, cz) > 0.45f)
                return false;
            for (int dz = -2; dz <= 2; dz += 2)
            for (int dx = -2; dx <= 2; dx += 2)
            {
                int k = MapData.Index(cx + dx, cz + dz);
                var g = map.Ground[k];
                if (map.WaterDepth[k] > 0 || map.StillWater[k] > 0 || map.Wetland[k] != WetlandKind.None
                    || g == GroundKind.Gravel || g == GroundKind.RiverBed || g == GroundKind.Rock || g == GroundKind.Scree)
                    return false;
            }
            if (clear > 0)
                for (int k = 0; k < 8; k++)
                {
                    float a = k * MathF.PI / 4;
                    int px = Math.Clamp((int)(x + MathF.Cos(a) * clear), 0, N - 1), pz = Math.Clamp((int)(z + MathF.Sin(a) * clear), 0, N - 1);
                    if (map.Forest[MapData.Index(px, pz)] != 0)
                        return false;
                }
            return true;
        }
    }
}

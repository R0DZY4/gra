// Drzewa poza zwartym lasem i polany w lesie (decyzja gracza):
//   - polany: w głębi dużych lasów otwarte, nieregularne płaty łąki (ok. 20–60 m), na skraju rzadszy las,
//   - samotne drzewa: pojedyncze, rozłożyste drzewa na łąkach, z dala od lasu (na mokrej łące samotna wierzba),
//   - kępy: małe grupki 3–7 drzew na łące,
//   - brzozy na wrzosowiskach (te na skraju lasu wybiera PlaceTrees).
// [propozycja Claude: liczby] Kilkadziesiąt samotnych drzew i ok. 15–30 kęp na mapę; polany tylko tam,
// gdzie las ciągnie się co najmniej ok. 50 m w każdą stronę.
using System;
using System.Collections.Generic;
using Osada.Simulation.Core;

namespace Osada.Simulation.Map
{
    internal static class Woodland
    {
        const int N = MapData.Resolution;
        const float ClearingScale = 55f;     // m, wielkość plam szumu, z których powstają polany
        const float ClearingThreshold = 0.7f; // im wyżej, tym rzadsze i mniejsze polany
        const float ClearingEdge = 0.05f;     // szerokość (w szumie) pasa rzadszego lasu wokół polany
        const float DeepRadius = 50f;         // m, jak daleko las musi sięgać wokół polany

        // [decyzja gracza] Wielkość drzew zależy od miejsca, a nie tylko od losu (las z jednakowych drzew wyglądał
        // jak posadzony):
        //   - w głębi lasu i w dolinach rosną najwyższe, stare drzewa;
        //   - na skraju lasu i na wiatrołomach (płaty młodnika w lesie) młodsze i niższe;
        //   - im wyżej w górach, tym drzewa niższe, przysadziste, karłowate.
        // Do tego lekkie pochylenie: każde drzewo trochę inaczej, na skraju lasu ku światłu (na otwartą stronę),
        // wysoko w górach mocniej i częściej z wiatrem. Samotne drzewa na łąkach to stare, rozłożyste drzewa:
        // zmienia je tylko wysokość w górach. Wołane po rozmieszczeniu wszystkich drzew. [liczby: propozycja Claude]
        public static void ShapeTrees(MapData map)
        {
            const int cell = 4, n = N / cell;
            // Odległość od skraju lasu (m), na siatce co 4 m.
            var depth = new float[n * n];
            for (int cz = 0; cz < n; cz++)
            for (int cx = 0; cx < n; cx++)
                depth[cz * n + cx] = map.Forest[MapData.Index(cx * cell + cell / 2, cz * cell + cell / 2)] != 0 ? float.MaxValue : 0;
            Chamfer(depth, n, cell);
            // Dolina: teren niżej niż średnio w promieniu ok. 100 m (siatka co 16 m).
            const int coarse = 16, cn = N / coarse;
            var mean = new float[cn * cn];
            for (int cz = 0; cz < cn; cz++)
            for (int cx = 0; cx < cn; cx++)
                mean[cz * cn + cx] = map.Heights[MapData.Index(cx * coarse + coarse / 2, cz * coarse + coarse / 2)];
            mean = BoxBlur(mean, cn, 6);

            int s = map.NoiseSeed;
            float windAngle = (Noise.Hash(s, 1301, 7) & 0xFFFF) / 65536f * MathF.PI * 2;
            float windX = MathF.Cos(windAngle), windZ = MathF.Sin(windAngle);
            for (int k = 0; k < map.Trees.Count; k++)
            {
                var tree = map.Trees[k];
                int x = Math.Clamp((int)tree.X, 0, N - 1), z = Math.Clamp((int)tree.Z, 0, N - 1);
                float height = map.Heights[MapData.Index(x, z)];
                int gx = Math.Min(x / cell, n - 1), gz = Math.Min(z / cell, n - 1);
                float inside = depth[gz * n + gx];
                float valley = Noise.SmoothStep(3f, -6f, height - Sample(mean, cn, coarse, tree.X, tree.Z));
                float alt = Noise.SmoothStep(MapGenerator.HillMeters + 8f, MapGenerator.HillMeters + 45f, height);
                uint hash = Noise.Hash(s + 1303, (int)(tree.X * 16), (int)(tree.Z * 16));
                float roll = (hash & 0xFFFF) / 65536f, roll2 = (hash >> 16) / 65536f;

                float age = 1;
                if (tree.Kind != TreeKind.Solitary)
                {
                    float interior = Noise.SmoothStep(4f, 40f, inside);
                    age = 0.75f + 0.35f * interior + 0.15f * valley * interior;
                    // Wiatrołom: płat młodnika w głębi lasu; tu i ówdzie zostało stare drzewo.
                    float windthrow = Noise.SmoothStep(0.66f, 0.72f, Noise.Fbm(tree.X / 60f, tree.Z / 60f, s + 1302, 3))
                                      * Noise.SmoothStep(10f, 25f, inside);
                    if (roll < 0.08f)
                        windthrow = 0;
                    age += (0.6f - age) * windthrow;
                }
                tree.Size *= age * (1 - 0.4f * alt);
                tree.Height = 1 - 0.35f * alt;

                // Pochylenie: każde trochę inaczej (1–4°), na skraju lasu ku otwartej stronie, w górach z wiatrem.
                float lean = 1f + 3f * roll2;
                float dirAngle = roll * MathF.PI * 2;
                float lx = MathF.Cos(dirAngle) * lean, lz = MathF.Sin(dirAngle) * lean;
                float edge = tree.Kind == TreeKind.Solitary ? 0 : 1 - Noise.SmoothStep(2f, 14f, inside);
                if (edge > 0)
                {
                    float ox = depth[gz * n + Math.Max(gx - 1, 0)] - depth[gz * n + Math.Min(gx + 1, n - 1)];
                    float oz = depth[Math.Max(gz - 1, 0) * n + gx] - depth[Math.Min(gz + 1, n - 1) * n + gx];
                    float len = MathF.Sqrt(ox * ox + oz * oz);
                    if (len > 1e-3f)
                    {
                        lx += ox / len * 4f * edge;
                        lz += oz / len * 4f * edge;
                    }
                }
                // Na stromej ścianie (przełom) drzewo wyrasta krzywo, odchylone od zbocza w dół (do ok. 14°).
                float hgx = map.Heights[MapData.Index(Math.Min(x + 1, N - 1), z)] - map.Heights[MapData.Index(Math.Max(x - 1, 0), z)];
                float hgz = map.Heights[MapData.Index(x, Math.Min(z + 1, N - 1))] - map.Heights[MapData.Index(x, Math.Max(z - 1, 0))];
                float steep = MathF.Sqrt(hgx * hgx + hgz * hgz) * 0.5f;
                if (steep > 0.6f)
                {
                    float crooked = 14f * Noise.SmoothStep(0.6f, 1.4f, steep) / (2f * steep);
                    lx -= hgx * crooked;
                    lz -= hgz * crooked;
                }
                lx += windX * 6f * alt;
                lz += windZ * 6f * alt;
                tree.LeanX = lx;
                tree.LeanZ = lz;
                map.Trees[k] = tree;
            }
        }

        // Odległość (m) od najbliższej komórki z wartością 0 (dwa przejścia, kroki proste i ukośne).
        static void Chamfer(float[] d, int n, float step)
        {
            float diag = step * 1.4142f;
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int i = z * n + x;
                float v = d[i];
                if (x > 0) v = MathF.Min(v, d[i - 1] + step);
                if (z > 0)
                {
                    v = MathF.Min(v, d[i - n] + step);
                    if (x > 0) v = MathF.Min(v, d[i - n - 1] + diag);
                    if (x < n - 1) v = MathF.Min(v, d[i - n + 1] + diag);
                }
                d[i] = v;
            }
            for (int z = n - 1; z >= 0; z--)
            for (int x = n - 1; x >= 0; x--)
            {
                int i = z * n + x;
                float v = d[i];
                if (x < n - 1) v = MathF.Min(v, d[i + 1] + step);
                if (z < n - 1)
                {
                    v = MathF.Min(v, d[i + n] + step);
                    if (x < n - 1) v = MathF.Min(v, d[i + n + 1] + diag);
                    if (x > 0) v = MathF.Min(v, d[i + n - 1] + diag);
                }
                d[i] = v;
            }
            // Las bez skraju na całej mapie (teoretycznie): bardzo daleko od skraju.
            for (int i = 0; i < d.Length; i++)
                if (d[i] == float.MaxValue)
                    d[i] = 1000f;
        }

        // Średnia w kwadracie (2r+1)×(2r+1) komórek (przy brzegu mniej komórek).
        static float[] BoxBlur(float[] src, int n, int r)
        {
            var tmp = new float[n * n];
            var dst = new float[n * n];
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                float sum = 0;
                int c = 0;
                for (int k = Math.Max(0, x - r); k <= Math.Min(n - 1, x + r); k++, c++)
                    sum += src[z * n + k];
                tmp[z * n + x] = sum / c;
            }
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                float sum = 0;
                int c = 0;
                for (int k = Math.Max(0, z - r); k <= Math.Min(n - 1, z + r); k++, c++)
                    sum += tmp[k * n + x];
                dst[z * n + x] = sum / c;
            }
            return dst;
        }

        // Wartość siatki co `step` m w punkcie (x, z) m, płynnie (dwuliniowo).
        static float Sample(float[] grid, int n, int step, float x, float z)
        {
            float fx = Math.Clamp(x / step - 0.5f, 0, n - 1.001f), fz = Math.Clamp(z / step - 0.5f, 0, n - 1.001f);
            int x0 = (int)fx, z0 = (int)fz;
            float tx = fx - x0, tz = fz - z0;
            int x1 = Math.Min(x0 + 1, n - 1), z1 = Math.Min(z0 + 1, n - 1);
            float a = grid[z0 * n + x0] + (grid[z0 * n + x1] - grid[z0 * n + x0]) * tx;
            float b = grid[z1 * n + x0] + (grid[z1 * n + x1] - grid[z1 * n + x0]) * tx;
            return a + (b - a) * tz;
        }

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

        // [decyzja gracza] Hala żyje: pojedyncze świerki i ich kępy rozrzucone po całej hali (Beskidy). Wiatr i wysokość
        // robią je niższe i pochylone (ShapeTrees). [propozycja Claude] Kępy co ok. 50 m: w kępie świerk na ok. 150 m²,
        // poza kępami pojedynczy na ok. 2000 m².
        public static void PlaceAlpineSpruces(MapData map, MapRandom r)
        {
            if (!map.Recipe.RoundedMountains)
                return;
            const int block = 5;
            int s = map.NoiseSeed;
            for (int bz = 0; bz < N / block; bz++)
            for (int bx = 0; bx < N / block; bx++)
            {
                float x = bx * block + r.NextFloat() * block, z = bz * block + r.NextFloat() * block;
                float chance = r.NextFloat(), size = r.Range(0.55f, 1.05f);
                int i = MapData.Index(Math.Min((int)x, N - 1), Math.Min((int)z, N - 1));
                if (map.Ground[i] != GroundKind.AlpineMeadow || map.Types[i] == TerrainType.Peak || map.Forest[i] != 0
                    || map.WaterDepth[i] > 0 || map.StillWater[i] > 0)
                    continue;
                float clump = Noise.Fbm(x / 50f, z / 50f, s + 1311, 3);
                if (chance > (clump > 0.6f ? 0.16f : 0.0125f))   // [decyzja gracza 2026-12-13] kępy rzadsze (było 0,25)
                    continue;
                map.Trees.Add(new TreeData { X = x, Z = z, Size = size, Kind = TreeKind.Conifer });
            }
        }
        public static void PlaceHeathBirches(MapData map, MapRandom r)
        {
            int s = map.NoiseSeed;
            // [decyzja gracza: rzadziej i nie jedna przy drugiej] Kratka 24 m, a brzoza stoi co najmniej 15 m od innej.
            const int block = 24;
            var placed = new List<Vec2>();
            for (int bz = 0; bz < N / block; bz++)
            for (int bx = 0; bx < N / block; bx++)
            {
                float x = bx * block + r.NextFloat() * block, z = bz * block + r.NextFloat() * block;
                float chance = r.NextFloat(), size = r.Range(0.8f, 1.15f);
                if (map.GroundAt(x, z) != GroundKind.Heath || !OpenMeadow(map, x, z, 0f))
                    continue;
                float patch = Noise.Fbm(x / 150f, z / 150f, s + 980, 2);
                if (chance > (patch > 0.55f ? 0.3f : 0.03f))
                    continue;
                bool crowded = false;
                foreach (var q in placed)
                    if ((q.X - x) * (q.X - x) + (q.Y - z) * (q.Y - z) < 15f * 15f) { crowded = true; break; }
                if (crowded)
                    continue;
                placed.Add(new Vec2(x, z));
                map.Trees.Add(new TreeData { X = x, Z = z, Size = size, Kind = TreeKind.Birch });
            }
        }

        // [decyzja gracza] Uschnięte drzewa: stojące nagie pnie złamane na różnej wysokości, pnie z kilkoma
        // gołymi gałęziami, przewrócone kłody (często leżące w wodzie) i niskie pniaki. Najwięcej w biomie bagien,
        // trochę w olsach, pojedyncze przy starorzeczach. [liczby: propozycja Claude] Na bagnie średnio jedno
        // na ok. 210 m², w olsie na ok. 900 m², przy starorzeczu na ok. 3000 m²; w głębszej wodzie (ponad
        // ok. 1 m) nic nie stoi. Wołane po ShapeTrees (uschnięte drzewa mają własną wielkość) i z własnym
        // losem, więc reszta drzew się nie zmienia.
        public static void PlaceDeadTrees(MapData map, MapRandom r)
        {
            const int block = 6;
            for (int bz = 0; bz < N / block; bz++)
            for (int bx = 0; bx < N / block; bx++)
            {
                float x = bx * block + r.NextFloat() * block, z = bz * block + r.NextFloat() * block;
                float chance = r.NextFloat(), pick = r.NextFloat(), size = r.Range(0.7f, 1.3f);
                float leanAngle = r.NextFloat() * MathF.PI * 2, lean = r.NextFloat();
                int cx = Math.Min((int)x, N - 1), cz = Math.Min((int)z, N - 1);
                int i = MapData.Index(cx, cz);
                var wet = map.Wetland[i];
                float density = wet == WetlandKind.Swamp ? 0.17f
                    : wet == WetlandKind.AlderCarr ? 0.04f
                    : NearOxbow(map, cx, cz) ? 0.012f : 0;
                if (chance >= density)
                    continue;
                var t = map.Types[i];
                float water = map.StillWater[i];
                if (map.WaterDepth[i] > 0 || MapGenerator.IsWater(t) || t == TerrainType.Peak || water > 1.0f)
                    continue;
                if (wet == WetlandKind.Oxbow || (wet == WetlandKind.None && water > 0))
                    continue; // przy starorzeczu tylko na brzegu, nie w samej wodzie
                bool inWater = water > 0.05f;
                TreeKind kind;
                if (inWater)
                    // W wodzie: przewrócone kłody i sterczące pnie, rzadziej całe martwe drzewa.
                    kind = pick < 0.45f ? TreeKind.DeadLog : pick < 0.85f ? TreeKind.DeadSnag : TreeKind.DeadBranched;
                else
                    kind = pick < 0.35f ? TreeKind.DeadSnag : pick < 0.6f ? TreeKind.DeadBranched
                        : pick < 0.8f ? TreeKind.DeadLog : TreeKind.DeadStump;
                // Martwe pnie stoją krzywo: pochylenie do ok. 12°, kłody i pniaki leżą/stoją prosto.
                float tilt = kind == TreeKind.DeadSnag || kind == TreeKind.DeadBranched ? lean * lean * 12f : 0;
                map.Trees.Add(new TreeData
                {
                    X = x, Z = z, Size = size, Kind = kind,
                    LeanX = MathF.Cos(leanAngle) * tilt, LeanZ = MathF.Sin(leanAngle) * tilt
                });
            }
        }

        // [decyzja gracza] Powalone drzewa w lasach i na polanach, rzadko: z koroną albo sama kłoda (bez korony).
        // [propozycja Claude] W lesie średnio jedno na ok. 5700 m², na polanach i łąkach do ok. 25 m od lasu jedno
        // na ok. 20 000 m²; z koroną ok. 55%, iglaste lub liściaste jak las wokół. Nie w wodzie, nie na stromym
        // zboczu, nie na skale i śniegu. Własny los i na końcu listy drzew, więc reszta lasu się nie zmienia.
        public static void PlaceFallenTrees(MapData map, MapRandom r)
        {
            int s = map.NoiseSeed;
            const int block = 20;
            for (int bz = 0; bz < N / block; bz++)
            for (int bx = 0; bx < N / block; bx++)
            {
                float x = bx * block + r.NextFloat() * block, z = bz * block + r.NextFloat() * block;
                float chance = r.NextFloat(), crown = r.NextFloat(), size = r.Range(0.75f, 1.15f);
                int cx = Math.Min((int)x, N - 1), cz = Math.Min((int)z, N - 1);
                int i = MapData.Index(cx, cz);
                var t = map.Types[i];
                var g = map.Ground[i];
                if (MapGenerator.IsWater(t) || t == TerrainType.Peak || map.WaterDepth[i] > 0 || map.StillWater[i] > 0
                    || map.Wetland[i] != WetlandKind.None || g == GroundKind.Rock || g == GroundKind.Snow
                    || g == GroundKind.Gravel || g == GroundKind.RiverBed || MapGenerator.SlopeAt(map.Heights, cx, cz) > 0.5f)
                    continue;
                float want;
                if (map.Forest[i] != 0)
                    want = 0.07f;
                else
                {
                    bool nearForest = false;
                    for (int k = 0; k < 8 && !nearForest; k++)
                    {
                        float a = k * MathF.PI / 4;
                        int px = Math.Clamp((int)(x + MathF.Cos(a) * 25f), 0, N - 1), pz = Math.Clamp((int)(z + MathF.Sin(a) * 25f), 0, N - 1);
                        nearForest = map.Forest[MapData.Index(px, pz)] != 0;
                    }
                    want = nearForest ? 0.02f : 0f;
                }
                if (chance >= want)
                    continue;
                TreeKind kind;
                if (crown > 0.55f)
                    kind = TreeKind.FallenLog;
                else
                    kind = MapGenerator.ChooseTreeKind(s, x, z, map.Heights[i], t, g) == TreeKind.Conifer
                        ? TreeKind.FallenConifer : TreeKind.FallenDeciduous;
                map.Trees.Add(new TreeData { X = x, Z = z, Size = size, Kind = kind });
            }
        }

        // Czy w promieniu ok. 12 m jest woda starorzecza.
        static bool NearOxbow(MapData map, int cx, int cz)
        {
            for (int dz = -12; dz <= 12; dz += 3)
            for (int dx = -12; dx <= 12; dx += 3)
            {
                int x = cx + dx, z = cz + dz;
                if (x < 0 || z < 0 || x >= N || z >= N)
                    continue;
                int k = MapData.Index(x, z);
                if (map.Wetland[k] == WetlandKind.Oxbow && map.StillWater[k] > 0)
                    return true;
            }
            return false;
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

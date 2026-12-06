// Generator losowej mapy-pogórza (sekcja 5.2 dokumentu, przepis ze szkicu krajobraz-v6.html).
//
// Kolejność budowy jednej mapy:
//   1. losujemy przepis (gdzie góry, skąd i dokąd rzeki, ile potoków itd.),
//   2. wysokość terenu: pofałdowane wzgórza + góry na brzegach + pasma + masywy,
//   3. rzeki: wijące się krzywe, które żłobią doliny; głębokość decyduje o głębokiej wodzie i brodach,
//   4. rodzaj terenu z wysokości: łąka, wzgórze, góry, szczyt,
//   5. potoki spływają w dół do rzek, a jeśli utkną w dołku, tworzą tam bagienko,
//   6. bagna przy rzekach i w nizinach,
//   7. las w skupiskach, potem pojedyncze drzewa,
//   8. sprawdzenie grywalności (MapValidator). Jeśli mapa nie przejdzie, losujemy kolejną próbę.
//
// Wszystko zależy tylko od ziarna, więc to samo ziarno zawsze daje tę samą mapę.
// Wewnątrz generatora wysokość jest „względna” (0 to dno doliny, ok. 1 to szczyty).
// Na końcu zamieniamy ją na metry.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Osada.Simulation.Core;

namespace Osada.Simulation.Map
{
    public static class MapGenerator
    {
        const int MaxAttempts = 20;
        const int N = MapData.Resolution;

        // [propozycja Claude] Skala wysokości: wysokość względna 1.0 to 120 m.
        public const float HeightScale = 120f;

        // Przepis ze szkicu był robiony dla mapy 1 km. Na większej mapie wzgórza, lasy i grzbiety
        // zachowują tę samą wielkość w metrach, a jest ich po prostu więcej.
        internal const float FeatureScale = MapData.SizeMeters / 1024f;

        // Wysokości względne (z przepisu w szkicu).
        internal const float WaterLevelN = 0.08f;   // poziom wody w rzekach
        internal const float LandMinN = 0.09f;      // ląd zawsze trochę nad wodą (ok. 1,2 m)
        internal const float BankMinN = 0.0822f;    // tuż przy rzece ląd może zejść do ok. 0,25 m nad wodę
        const float HillN = 0.3f;          // od tej wysokości: wzgórze
        const float MountainN = 0.58f;     // od tej: góry (nie do przejścia)
        const float PeakN = 0.92f;         // od tej: śnieżny szczyt

        internal const float ValleyFalloffMeters = 60f;  // jak szeroko rzeka obniża teren wokół siebie
        const float StreamRadiusMeters = 1.6f;  // potok ma ok. 3 m szerokości
        const float SinkSwampRadiusMeters = 30f;
        // [propozycja Claude] Gdzie może być bagno (decyzja gracza: „woda pojawia się inteligentnie”, nie na zboczach gór).
        const float SinkSwampMaxN = 0.2f;          // dołek z bagnem: najwyżej ok. 14 m nad rzeką (niziny)
        const float SinkSwampMaxRelief = 0.04f;    // i w płaskiej okolicy: do ok. 5 m różnicy wysokości w promieniu 24 m
        const float SinkSwampFillN = 0.0125f;      // woda wypełnia dołek do ok. 1,5 m nad dnem
        internal const float RiverSwampMaxN = 0.105f; // bagno przy rzece tylko na płaskim dnie doliny (do ok. 3 m nad wodą)
        const int StreamCell = 4;               // potoki szukają drogi w dół na siatce co 4 m

        // Buduje mapę z ziarna. Próbuje kolejnych wariantów, aż któryś przejdzie sprawdzenie grywalności.
        public static MapData Generate(int seed)
        {
            MapData map = null;
            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                map = GenerateAttempt(seed, attempt);
                if (map.Validation.Passed)
                    return map;
            }
            return map; // żadna próba nie przeszła: zwracamy ostatnią, widok pokaże ostrzeżenie
        }

        public static MapData GenerateAttempt(int seed, int attempt)
        {
            var r = new MapRandom(Noise.Hash(seed, attempt, 7919));
            int s = (int)(r.NextUInt() % 100000); // ziarno szumu
            var recipe = MapRecipe.CreateRandom(r);
            var map = new MapData(seed, attempt, recipe) { NoiseSeed = s };

            var h = new float[N * N];          // wysokość względna
            var riverDepth = new float[N * N]; // względna głębokość rzeki (0..1)
            var isRiver = new bool[N * N];
            var riverDist = new float[N * N];  // odległość do najbliższej rzeki w metrach
            Array.Fill(riverDist, float.MaxValue);
            var landFloor = new float[N * N];  // najniższa dozwolona wysokość lądu (przy rzekach niżej)
            Array.Fill(landFloor, LandMinN);

            BuildHeights(recipe, s, h);
            BuildRivers(map, recipe, r, s, h, riverDepth, isRiver, riverDist, landFloor);
            ClassifyTerrain(map.Types, h, riverDepth, isRiver);
            BuildStreams(map.Types, h, recipe, r);
            BuildSwamps(map.Types, h, riverDist, recipe, s);
            BuildForest(map.Forest, map.Types, h, recipe, s);
            ConvertToMeters(map, h, riverDepth, isRiver, landFloor);
            PlaceTrees(map, new MapRandom(Noise.Hash(seed, attempt, 4242)));

            map.Costs = new MovementCostGrid(map);
            map.Validation = MapValidator.Validate(map, new MapRandom(Noise.Hash(seed, attempt, 31337)));
            return map;
        }

        // --- 2. Wysokość terenu ---------------------------------------------------------------

        static void BuildHeights(MapRecipe p, int s, float[] h)
        {
            Parallel.For(0, N, z =>
            {
                for (int x = 0; x < N; x++)
                    h[MapData.Index(x, z)] = BaseHeight(p, s, (x + 0.5f) / N, (z + 0.5f) / N);
            });
        }

        // Wysokość względna terenu (bez rzek) w punkcie (u, v). 0..1 to mapa, ale funkcja działa
        // także poza nią: z niej powstaje okolica za brzegiem mapy (MapBackdrop).
        // F (FeatureScale) utrzymuje wielkość wzgórz i grzbietów w metrach, niezależnie od rozmiaru mapy.
        internal static float BaseHeight(MapRecipe p, int s, float u, float v)
        {
            const float F = FeatureScale;

            // Pofałdowane wzgórza.
            float hgt = 0.18f + p.HillAmplitude * (Noise.WarpedFbm(u * p.HillFrequency * F, v * p.HillFrequency * F, s) - 0.35f);

            // Góry na brzegach. Odległości od brzegów: północ, wschód, południe, zachód.
            // Poza mapą góry tworzą grzbiet wzdłuż brzegu i opadają dalej w okolicę,
            // a wzdłuż brzegu, za narożnikami mapy, stopniowo się kończą.
            float edgeMask = 0;
            for (int k = 0; k < 4; k++)
            {
                if (!p.EdgeMountains[k])
                    continue;
                float d = k == 0 ? 1 - v : k == 1 ? 1 - u : k == 2 ? v : u;
                float along = k == 0 || k == 2 ? u : v;
                float jag = (Noise.Fbm(u * 6 * F + k * 3, v * 6 * F, s + 50) - 0.5f) * 0.12f / F;
                float mask = Noise.SmoothStep(p.EdgeWidth / F + jag, 0, MathF.Abs(d));
                float beyondCorner = MathF.Max(-along, along - 1);
                if (beyondCorner > 0)
                    mask *= Noise.SmoothStep(0.35f, 0.05f, beyondCorner);
                edgeMask = MathF.Max(edgeMask, mask);
            }
            float ridges = Noise.Ridged(u * 3.2f * F, v * 3.2f * F, s + 90);
            if (edgeMask > 0)
                hgt += edgeMask * p.EdgeStrength * (0.65f + 0.7f * ridges) * MountainDetail(s, u, v);

            // Pojedyncze grzbiety wśród wzgórz.
            hgt += p.InnerRidges * Noise.SmoothStep(0.55f, 0.85f, ridges)
                   * Noise.SmoothStep(0.45f, 0.7f, Noise.Fbm(u * 2 * F, v * 2 * F, s + 33)) * 2.2f;

            return hgt + MountainsHeight(p.Ranges, p.Massifs, s, u, v);
        }

        // Rzeźba gór: ostre granie, żebra i żleby między nimi (szum wieloskalowych grzbietów
        // z lekko wykrzywionymi współrzędnymi). Mnożnik ok. 0,45–1,4 (średnio 0,83): granie wyżej, żleby niżej.
        internal static float MountainDetail(int s, float u, float v)
        {
            const float F = FeatureScale;
            float wu = (Noise.Fbm(u * 6 * F, v * 6 * F, s + 141, 3) - 0.5f) * 0.03f / F;
            float wv = (Noise.Fbm(u * 6 * F + 4.1f, v * 6 * F, s + 142, 3) - 0.5f) * 0.03f / F;
            float rm = Noise.RidgedMulti((u + wu) * 9 * F, (v + wv) * 9 * F, s + 140);
            return 0.45f + 1.0f * rm;
        }

        // Wysokość, którą dokładają pasma górskie i masywy. Używane dla mapy i dla gór w okolicy.
        // Długość pasm rośnie z mapą, szerokość trochę wolniej.
        internal static float MountainsHeight(List<MountainRange> ranges, List<Massif> massifs, int s, float u, float v)
        {
            const float F = FeatureScale;
            float widthScale = 1f / MathF.Sqrt(F);
            float hgt = 0;
            if (ranges.Count > 0)
            {
                float jag = (Noise.Fbm(u * 7 * F, v * 7 * F, s + 60) - 0.5f) * 0.07f / F;
                const float crest = 1;
                foreach (var range in ranges)
                {
                    float vx = range.B.X - range.A.X, vy = range.B.Y - range.A.Y;
                    float t = Clamp01(((u - range.A.X) * vx + (v - range.A.Y) * vy) / (vx * vx + vy * vy));
                    float dx = u - (range.A.X + vx * t), dy = v - (range.A.Y + vy * t);
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    float width = range.Width * widthScale * (0.55f + 0.45f * MathF.Sin(MathF.PI * t)); // pasmo niższe na końcach
                    if (d > width * 2.2f + 0.05f)
                        continue; // daleko od pasma: nic nie dokłada
                    float core = Noise.SmoothStep(width + jag, 0, d);
                    float foot = Noise.SmoothStep(width * 2.2f + jag, 0, d); // pogórze dookoła
                    hgt += (core * 0.75f + foot * 0.25f) * range.Strength * crest;
                }
            }

            if (massifs.Count > 0)
            {
                float jag = (Noise.Fbm(u * 8 * F, v * 8 * F, s + 65) - 0.5f) * 0.05f / F;
                const float crest = 1;
                foreach (var m in massifs)
                {
                    float dx = u - m.Center.X, dy = v - m.Center.Y;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    float radius = m.Radius * widthScale;
                    if (d > radius * 2.2f + 0.05f)
                        continue;
                    hgt += (Noise.SmoothStep(radius + jag, 0, d) * 0.75f
                            + Noise.SmoothStep(radius * 2.2f + jag, 0, d) * 0.25f) * m.Strength * crest;
                }
            }
            return hgt > 0 ? hgt * MountainDetail(s, u, v) : 0;
        }

        // --- 3. Rzeki --------------------------------------------------------------------------

        static void BuildRivers(MapData map, MapRecipe p, MapRandom r, int s,
                                float[] h, float[] riverDepth, bool[] isRiver, float[] riverDist, float[] landFloor)
        {
            foreach (var rr in p.Rivers)
            {
                Vec2 to = rr.To;
                if (rr.JoinsMainRiver)
                {
                    // Dopływ kończy się w głównej rzece, mniej więcej w połowie jej biegu.
                    var main = map.Rivers[0].Points;
                    to = main[(int)(main.Count * 0.55f)] * (1f / MapData.SizeMeters);
                }

                var path = BuildRiverPath(rr, rr.From, to, r, s + map.Rivers.Count * 17);
                for (int f = 0; f < rr.Fords; f++)
                    path.FordPositions.Add(r.Range(0.15f, 0.85f));
                map.Rivers.Add(path);

                CarveRiver(path, rr, s, h, riverDepth, isRiver, riverDist, landFloor);
            }
        }

        // Krzywa rzeki: prosta od źródła do ujścia, wygięta falą i szumem (meandry).
        static RiverPath BuildRiverPath(RiverRecipe rr, Vec2 from, Vec2 to, MapRandom r, int s)
        {
            const int n = 60;
            var path = new RiverPath { JoinsMainRiver = rr.JoinsMainRiver };
            var dir = to - from;
            float len = dir.Length;
            var normal = new Vec2(-dir.Y / len, dir.X / len);
            float phase = r.NextFloat() * 10, waves = 2 + r.NextFloat() * 2.5f;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float envelope = MathF.Sin(MathF.PI * t); // na brzegach mapy rzeka się nie wygina
                float off = rr.Meander * envelope *
                            (MathF.Sin(t * waves * MathF.PI + phase) * 0.6f + (Noise.Fbm(t * 4, 0.5f, s) * 2 - 1) * 0.9f);
                var point = from + dir * t + normal * off;
                path.Points.Add(point * MapData.SizeMeters);
            }
            return path;
        }

        static void CarveRiver(RiverPath path, RiverRecipe rr, int s,
                               float[] h, float[] riverDepth, bool[] isRiver, float[] riverDist, float[] landFloor)
        {
            // Najpierw dla każdej komórki w pobliżu: odległość od rzeki i miejsce wzdłuż rzeki (0..1).
            // Każdy wiersz liczymy osobno (równolegle), sprawdzając tylko odcinki rzeki, które go dotyczą.
            var dist = new float[N * N];
            var along = new float[N * N];
            Array.Fill(dist, float.MaxValue);
            float reach = rr.HalfWidthMeters * 1.5f + MaxValleyReachMeters + 4;
            int segments = path.Points.Count - 1;
            Parallel.For(0, N, z =>
            {
                float pz = z + 0.5f;
                for (int i = 0; i < segments; i++)
                {
                    Vec2 a = path.Points[i], b = path.Points[i + 1];
                    if (pz < MathF.Min(a.Y, b.Y) - reach || pz > MathF.Max(a.Y, b.Y) + reach)
                        continue;
                    int x0 = ClampCell(MathF.Min(a.X, b.X) - reach), x1 = ClampCell(MathF.Max(a.X, b.X) + reach);
                    float vx = b.X - a.X, vy = b.Y - a.Y, vv = vx * vx + vy * vy;
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f;
                        float t = Clamp01(((px - a.X) * vx + (pz - a.Y) * vy) / vv);
                        float dx = px - (a.X + vx * t), dz = pz - (a.Y + vy * t);
                        float d = MathF.Sqrt(dx * dx + dz * dz);
                        int idx = MapData.Index(x, z);
                        if (d < dist[idx])
                        {
                            dist[idx] = d;
                            along[idx] = (i + t) / segments;
                        }
                    }
                }
            });

            // Potem żłobimy dolinę i ustalamy głębokość wody.
            Parallel.For(0, N, z =>
            {
                for (int x = 0; x < N; x++)
                {
                    int i = MapData.Index(x, z);
                    float d = dist[i];
                    if (d == float.MaxValue)
                        continue;
                    float bt = along[i];
                    float halfWidth = rr.HalfWidthMeters * (0.65f + 0.8f * Noise.Fbm(bt * 5, 1.7f, s + 7));
                    // Charakter brzegu bierzemy z najbliższego punktu rzeki, żeby cały przekrój doliny był jednolity.
                    float fi = bt * segments;
                    int si = Math.Min((int)fi, segments - 1);
                    Vec2 a = path.Points[si], b = path.Points[si + 1];
                    float ft = fi - si;
                    float gentle = BankGentleness(s, a.X + (b.X - a.X) * ft, a.Y + (b.Y - a.Y) * ft);

                    ShapeValley(gentle, d, halfWidth, ref h[i], ref landFloor[i]);
                    if (d < riverDist[i])
                        riverDist[i] = d;

                    if (d < halfWidth)
                    {
                        float depth = 0.55f + 0.5f * Noise.Fbm(bt * 7, 3.1f, s + 11);
                        depth *= MathF.Min(1, rr.HalfWidthMeters * 0.9f / halfWidth); // szersze odcinki są płytsze
                        foreach (float ford in path.FordPositions)
                        {
                            float k = (bt - ford) / 0.025f;
                            depth *= 1 - 0.8f * MathF.Exp(-k * k); // bród: tu rzeka jest płytka
                        }
                        depth *= BankProfile(gentle, d, halfWidth);
                        if (depth > riverDepth[i])
                            riverDepth[i] = depth;
                        isRiver[i] = true;
                    }
                }
            });
        }

        // --- Kształt doliny rzecznej (wspólny dla mapy i okolicy za brzegiem) ------------------

        // [propozycja Claude] Brzegi zmieniają się wzdłuż rzeki:
        //   0 = stromo: wąska dolina, ląd tuż nad wodą opada szybko (jak dotąd),
        //   1 = łagodnie: szeroka dolina z płaskimi łąkami nad wodą i płytkim, długim zejściem do wody.
        // Szum jest liczony od pozycji na mapie, więc ten sam brzeg ma ten sam charakter także w okolicy.
        const float MaxFlatMeters = 70f;     // płaska łąka nad wodą w najłagodniejszych miejscach
        const float MaxExtraFalloff = 200f;  // o ile szersze są zbocza doliny w najłagodniejszych miejscach
        const float MaxBeachMeters = 30f;    // długość łagodnego zejścia do wody
        internal const float MaxValleyReachMeters = MaxFlatMeters + ValleyFalloffMeters + MaxExtraFalloff;

        internal static float BankGentleness(int s, float x, float z) =>
            Noise.SmoothStep(0.3f, 0.7f, Noise.Fbm(x / 700f, z / 700f, s + 21)); // zmienia się powoli, bez nagłych ścian

        // Obniża teren wokół rzeki (h względne) i ustala, jak nisko może zejść ląd przy wodzie (landFloor).
        internal static void ShapeValley(float gentle, float d, float halfWidth, ref float h, ref float landFloor)
        {
            float flat = MaxFlatMeters * gentle;
            float falloff = ValleyFalloffMeters + MaxExtraFalloff * gentle;
            float valley = Noise.SmoothStep(halfWidth + flat, halfWidth + flat + falloff, d);
            h = MathF.Min(h, WaterLevelN + (h - 0.06f) * valley);

            // Ląd przy samej wodzie jest tylko trochę wyżej niż woda, dalej wraca do zwykłego minimum.
            float beach = 3f + MaxBeachMeters * gentle;
            float floor = BankMinN + (LandMinN - BankMinN) * Noise.SmoothStep(halfWidth, halfWidth + beach, d);
            if (floor < landFloor)
                landFloor = floor;
        }

        // Jak głęboko jest w danym miejscu koryta (0 przy brzegu, 1 w nurcie). Łagodne brzegi mają długą płyciznę.
        internal static float BankProfile(float gentle, float d, float halfWidth) =>
            MathF.Pow(1 - d / halfWidth, 1 + 1.5f * gentle);

        // --- 4. Rodzaj terenu ------------------------------------------------------------------

        // Głęboka woda zaczyna się od tej względnej głębokości. Płytsza woda to płycizna lub bród.
        const float DeepWaterThreshold = 0.3f;

        static void ClassifyTerrain(TerrainType[] types, float[] h, float[] riverDepth, bool[] isRiver)
        {
            for (int i = 0; i < types.Length; i++)
            {
                if (isRiver[i])
                    types[i] = riverDepth[i] > DeepWaterThreshold ? TerrainType.DeepWater : TerrainType.ShallowWater;
                else
                    types[i] = ClassifyLand(h[i]);
            }
        }

        internal static TerrainType ClassifyLand(float hN) =>
            hN > PeakN ? TerrainType.Peak
            : hN > MountainN ? TerrainType.Mountain
            : hN > HillN ? TerrainType.Hill
            : TerrainType.Meadow;

        // --- 5. Potoki -------------------------------------------------------------------------

        static void BuildStreams(TerrainType[] types, float[] h, MapRecipe p, MapRandom r)
        {
            const int cn = N / StreamCell;
            float CoarseHeight(int cx, int cz) => h[MapData.Index(cx * StreamCell + 2, cz * StreamCell + 2)];
            var points = new List<Vec2>();
            var visited = new bool[cn * cn];
            var parent = new int[cn * cn];
            var flood = new bool[cn * cn];
            var route = new List<int>();

            // Liczba potoków w przepisie jest na 1 km²; większa mapa ma ich proporcjonalnie więcej.
            int streams = (int)(p.Streams * FeatureScale * FeatureScale);
            for (int k = 0; k < streams; k++)
            {
                // Źródło: na wzgórzu lub zboczu góry.
                int sx = 0, sz = 0;
                for (int tries = 0; tries < 200; tries++)
                {
                    sx = r.Next(N);
                    sz = r.Next(N);
                    float sh = h[MapData.Index(sx, sz)];
                    if (sh > 0.5f && sh < 0.85f)
                        break;
                }

                int cx = sx / StreamCell, cz = sz / StreamCell;
                bool endsInHollow = false;
                points.Clear();
                Array.Clear(visited, 0, visited.Length);
                for (int step = 0; step < 3000; step++)
                {
                    var here = types[MapData.Index(cx * StreamCell + 2, cz * StreamCell + 2)];
                    if (step > 2 && IsWater(here))
                        break; // dopłynął do rzeki lub innego potoku
                    points.Add(new Vec2(cx * StreamCell + 2.5f, cz * StreamCell + 2.5f));
                    visited[cz * cn + cx] = true;

                    // Idziemy do najniższego sąsiada (z odrobiną losowości, żeby potok się wił).
                    int bx = -1, bz = -1;
                    float hereH = CoarseHeight(cx, cz), best = hereH;
                    for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0)
                            continue;
                        int nx = cx + dx, nz = cz + dz;
                        if (nx < 0 || nz < 0 || nx >= cn || nz >= cn || visited[nz * cn + nx])
                            continue;
                        float nh = CoarseHeight(nx, nz) + (r.NextFloat() - 0.5f) * 0.0015f;
                        if (nh < best)
                        {
                            best = nh;
                            bx = nx;
                            bz = nz;
                        }
                    }
                    if (bx < 0)
                    {
                        // Dołek bez odpływu. Na brzegu mapy potok po prostu wypływa poza mapę.
                        bool interior = cx > 0 && cz > 0 && cx < cn - 1 && cz < cn - 1;
                        if (!interior)
                            break;
                        // [propozycja Claude] Woda zbiera się w bagno tylko w niskim, płaskim zagłębieniu.
                        // Na zboczu wzgórza czy góry dołek szybko się wypełnia i potok płynie dalej w dół.
                        if (hereH < SinkSwampMaxN && Relief(h, cx * StreamCell + 2, cz * StreamCell + 2, 24) < SinkSwampMaxRelief)
                        {
                            endsInHollow = true;
                            break;
                        }
                        // Woda wypełnia dołek i przelewa się przez najniższe miejsce na jego brzegu.
                        // Potok płynie wąskim korytem prosto do tego przelewu, a nie rozlewa się po dołku.
                        int outlet = FindOutlet(cx, cz, hereH, cn, CoarseHeight, visited, parent, flood);
                        if (outlet < 0)
                            break;
                        route.Clear();
                        for (int c = outlet; c != cz * cn + cx; c = parent[c])
                            route.Add(c);
                        for (int j = route.Count - 1; j > 0; j--)
                        {
                            int c = route[j];
                            visited[c] = true;
                            points.Add(new Vec2((c % cn) * StreamCell + 2.5f, (c / cn) * StreamCell + 2.5f));
                        }
                        bx = outlet % cn;
                        bz = outlet / cn;
                    }
                    cx = bx;
                    cz = bz;
                }

                for (int i = 0; i + 1 < points.Count; i++)
                    StampSegment(points[i], points[i + 1], StreamRadiusMeters, types, t =>
                        t != TerrainType.Peak && t != TerrainType.DeepWater && t != TerrainType.ShallowWater,
                        TerrainType.Stream);

                if (endsInHollow && points.Count > 0)
                    FillHollowWithSwamp(points[points.Count - 1], types, h);
            }
        }

        // Szuka przelewu z dołka (na siatce potoków): zalewa okolicę od najniższych pól, aż trafi na pole
        // niższe niż dno dołka, czyli za jego brzegiem. Zwraca to pole (albo -1), a parent prowadzi z niego
        // z powrotem do dołka najniższą drogą przez brzeg.
        static int FindOutlet(int cx, int cz, float bottom, int cn, Func<int, int, float> height,
                              bool[] visited, int[] parent, bool[] seen)
        {
            const int MaxCells = 6000; // dołek do ok. 300 × 300 m; większy uznajemy za bezodpływowy
            Array.Clear(seen, 0, seen.Length);
            var heap = new List<(float h, int c)>();
            void Push(float hh, int c)
            {
                heap.Add((hh, c));
                for (int i = heap.Count - 1; i > 0;)
                {
                    int up = (i - 1) / 2;
                    if (heap[up].h <= heap[i].h)
                        break;
                    (heap[up], heap[i]) = (heap[i], heap[up]);
                    i = up;
                }
            }
            (float h, int c) Pop()
            {
                var top = heap[0];
                heap[0] = heap[heap.Count - 1];
                heap.RemoveAt(heap.Count - 1);
                for (int i = 0; ;)
                {
                    int a = i * 2 + 1, b = a + 1, m = i;
                    if (a < heap.Count && heap[a].h < heap[m].h) m = a;
                    if (b < heap.Count && heap[b].h < heap[m].h) m = b;
                    if (m == i)
                        break;
                    (heap[m], heap[i]) = (heap[i], heap[m]);
                    i = m;
                }
                return top;
            }

            int start = cz * cn + cx;
            seen[start] = true;
            Push(bottom, start);
            for (int count = 0; heap.Count > 0 && count < MaxCells; count++)
            {
                var (hh, c) = Pop();
                int px = c % cn, pz = c / cn;
                if (c != start && !visited[c] && height(px, pz) < bottom)
                    return c;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = px + dx, nz = pz + dz;
                    if (nx < 0 || nz < 0 || nx >= cn || nz >= cn)
                        continue;
                    int nc = nz * cn + nx;
                    if (seen[nc] || visited[nc])
                        continue;
                    seen[nc] = true;
                    parent[nc] = c;
                    // Kolejność: po wysokości przelewu (najwyższy punkt na drodze), więc woda idzie przez najniższy brzeg.
                    Push(MathF.Max(hh, height(nx, nz)), nc);
                    if (nx == 0 || nz == 0 || nx == cn - 1 || nz == cn - 1)
                        return nc; // przelew za brzeg mapy
                }
            }
            return -1;
        }

        // [propozycja Claude] Bagno w zagłębieniu: woda wypełnia dołek do pewnego poziomu, więc bagno
        // zajmuje tylko najniższe miejsca w promieniu SinkSwampRadiusMeters (do ok. 1,5 m nad dnem dołka),
        // a nie równe koło wchodzące na zbocza.
        static void FillHollowWithSwamp(Vec2 center, TerrainType[] types, float[] h)
        {
            int cx = ClampCell(center.X), cz = ClampCell(center.Y);
            float level = h[MapData.Index(cx, cz)] + SinkSwampFillN;
            int rad = (int)SinkSwampRadiusMeters;
            for (int z = Math.Max(0, cz - rad); z <= Math.Min(N - 1, cz + rad); z++)
            for (int x = Math.Max(0, cx - rad); x <= Math.Min(N - 1, cx + rad); x++)
            {
                int dx = x - cx, dz = z - cz;
                if (dx * dx + dz * dz > rad * rad)
                    continue;
                int i = MapData.Index(x, z);
                if ((types[i] == TerrainType.Meadow || types[i] == TerrainType.Hill) && h[i] < level)
                    types[i] = TerrainType.Swamp;
            }
        }

        // Różnica wysokości (względna) między najwyższym a najniższym punktem w kwadracie o promieniu radius m.
        static float Relief(float[] h, int x, int z, int radius)
        {
            float min = float.MaxValue, max = float.MinValue;
            for (int dz = -radius; dz <= radius; dz += 4)
            for (int dx = -radius; dx <= radius; dx += 4)
            {
                int px = Math.Clamp(x + dx, 0, N - 1), pz = Math.Clamp(z + dz, 0, N - 1);
                float v = h[MapData.Index(px, pz)];
                min = MathF.Min(min, v);
                max = MathF.Max(max, v);
            }
            return max - min;
        }

        // Ustawia rodzaj terenu w pasie wokół odcinka a–b, tam gdzie pozwala warunek.
        static void StampSegment(Vec2 a, Vec2 b, float radius, TerrainType[] types,
                                 Func<TerrainType, bool> canReplace, TerrainType newType)
        {
            int x0 = ClampCell(MathF.Min(a.X, b.X) - radius), x1 = ClampCell(MathF.Max(a.X, b.X) + radius);
            int z0 = ClampCell(MathF.Min(a.Y, b.Y) - radius), z1 = ClampCell(MathF.Max(a.Y, b.Y) + radius);
            float vx = b.X - a.X, vy = b.Y - a.Y, vv = vx * vx + vy * vy;
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                float px = x + 0.5f, pz = z + 0.5f;
                float t = vv > 0 ? Clamp01(((px - a.X) * vx + (pz - a.Y) * vy) / vv) : 0;
                float dx = px - (a.X + vx * t), dz = pz - (a.Y + vy * t);
                if (dx * dx + dz * dz > radius * radius)
                    continue;
                int i = MapData.Index(x, z);
                if (canReplace(types[i]))
                    types[i] = newType;
            }
        }

        static bool IsWater(TerrainType t) =>
            t == TerrainType.DeepWater || t == TerrainType.ShallowWater || t == TerrainType.Stream;

        // --- 6. Bagna przy rzekach i w nizinach ------------------------------------------------

        static void BuildSwamps(TerrainType[] types, float[] h, float[] riverDist, MapRecipe p, int s)
        {
            Parallel.For(0, N, z =>
            {
                for (int x = 0; x < N; x++)
                {
                    int i = MapData.Index(x, z);
                    if (types[i] != TerrainType.Meadow && types[i] != TerrainType.Hill)
                        continue;
                    float m = Noise.Fbm((x + 0.5f) / N * 5 * FeatureScale, (z + 0.5f) / N * 5 * FeatureScale, s + 70);
                    bool nearRiver = riverDist[i] < p.SwampNearRiverMeters + 60 * m;
                    if (nearRiver && h[i] < RiverSwampMaxN && m > p.SwampThreshold)
                        types[i] = TerrainType.Swamp;
                }
            });
        }

        // --- 7. Las ----------------------------------------------------------------------------

        static void BuildForest(byte[] forest, TerrainType[] types, float[] h, MapRecipe p, int s)
        {
            Parallel.For(0, N, z =>
            {
                for (int x = 0; x < N; x++)
                {
                    int i = MapData.Index(x, z);
                    forest[i] = ForestDensity(p, s, (x + 0.5f) / N, (z + 0.5f) / N, types[i], h[i]);
                }
            });
        }

        // Gęstość lasu w punkcie (u, v): 0 brak, 1 skraj lasu, 2 gęsty las. Działa też poza mapą.
        internal static byte ForestDensity(MapRecipe p, int s, float u, float v, TerrainType t, float hN)
        {
            float freq = p.ForestFrequency * FeatureScale;
            float f = Noise.WarpedFbm(u * freq, v * freq, s + 120);
            if ((t == TerrainType.Meadow || t == TerrainType.Hill) && f > p.ForestThreshold)
                return f > p.ForestThreshold + 0.06f ? (byte)2 : (byte)1;
            if (t == TerrainType.Mountain && f > p.ForestThreshold + 0.04f && hN < 0.66f)
                return 1; // rzadkie drzewa u stóp gór
            if (t == TerrainType.Swamp && f > p.ForestThreshold - 0.05f)
                return 1; // rzadkie drzewa na bagnach
            return 0;
        }

        static void PlaceTrees(MapData map, MapRandom r)
        {
            // Las dzielimy na kwadraty 4×4 m. W każdym może stać jedno drzewo w losowym miejscu.
            const int block = 4;
            for (int bz = 0; bz < N / block; bz++)
            for (int bx = 0; bx < N / block; bx++)
            {
                float x = bx * block + r.NextFloat() * block;
                float z = bz * block + r.NextFloat() * block;
                float chance = r.NextFloat();
                float size = r.Range(0.8f, 1.3f);

                int i = MapData.Index((int)x, (int)z);
                byte f = map.Forest[i];
                if (f == 0 || chance > (f == 2 ? 0.8f : 0.3f))
                    continue;
                var t = map.Types[i];
                if (t == TerrainType.Peak || IsWater(t) || map.WaterDepth[i] > 0) // także nie w oczkach bagna
                    continue;
                var kind = ChooseTreeKind(map.NoiseSeed, x, z, map.Heights[i], t);
                map.Trees.Add(new TreeData { X = x, Z = z, Size = size, Kind = kind });
            }
        }

        // Rodzaj drzewa: w dolinach i przy wodzie przeważają liściaste, wyżej iglaste. Drzewostany tworzą
        // płaty po kilkaset metrów (szum), więc lasy są mieszane, ale nie „pstrokate”. Na bagnach tylko liściaste.
        internal static TreeKind ChooseTreeKind(int s, float x, float z, float heightMeters, TerrainType t)
        {
            if (t == TerrainType.Swamp)
                return TreeKind.Deciduous;
            float stands = Noise.Fbm(x / 260f, z / 260f, s + 150, 3);
            float k = stands + (heightMeters - 30f) / 70f;
            if (t == TerrainType.Mountain)
                k += 0.3f;
            return k > 0.62f ? TreeKind.Conifer : TreeKind.Deciduous;
        }

        // --- Wysokość w metrach ----------------------------------------------------------------

        static void ConvertToMeters(MapData map, float[] h, float[] riverDepth, bool[] isRiver, float[] landFloor)
        {
            map.WaterLevel = WaterLevelN * HeightScale;
            float maxHeight = 0;
            for (int i = 0; i < h.Length; i++)
            {
                float meters;
                if (isRiver[i])
                {
                    float depth = RiverDepthMeters(riverDepth[i]);
                    map.WaterDepth[i] = depth;
                    meters = map.WaterLevel - depth;
                }
                else
                {
                    meters = MathF.Max(h[i], landFloor[i]) * HeightScale;
                    if (map.Types[i] == TerrainType.Stream)
                    {
                        meters -= 0.6f; // koryto potoku
                        map.WaterDepth[i] = 0.3f;
                    }
                    else if (map.Types[i] == TerrainType.Swamp)
                    {
                        // Oczka wody na bagnie: lustro 0,1 m pod gruntem, dno do 0,7 m pod lustrem.
                        // Oczka tylko tam, gdzie jest płasko: na pochyłym gruncie woda by spłynęła.
                        float pond = SwampPond(i % N, i / N) * Noise.SmoothStep(0.08f, 0.03f, GroundSlope(h, landFloor, i % N, i / N));
                        if (pond > 0)
                        {
                            float depth = 0.1f + 0.6f * pond;
                            meters -= 0.1f + depth;
                            map.WaterDepth[i] = depth;
                        }
                    }
                }
                map.Heights[i] = meters;
                if (meters > maxHeight)
                    maxHeight = meters;
            }
            map.MaxHeight = maxHeight;
        }

        // Spadek gruntu (m na m) w komórce, liczony na odcinku 4 m.
        static float GroundSlope(float[] h, float[] landFloor, int x, int z)
        {
            float G(int px, int pz)
            {
                int i = MapData.Index(Math.Clamp(px, 0, N - 1), Math.Clamp(pz, 0, N - 1));
                return MathF.Max(h[i], landFloor[i]);
            }
            return (MathF.Abs(G(x + 2, z) - G(x - 2, z)) + MathF.Abs(G(x, z + 2) - G(x, z - 2))) * HeightScale / 4f;
        }

        // Głębokość wody w metrach ze względnej głębokości koryta (0..1). Przy brzegu ok. 0,2 m.
        internal static float RiverDepthMeters(float relativeDepth) => 0.2f + relativeDepth * 3.5f;

        // Oczko wody na bagnie w komórce (x, z): 0 to brak wody, 1 to środek oczka.
        // Nieregularne kształty: większe rozlewiska (kilkanaście–kilkadziesiąt metrów) i drobne kałuże.
        internal static float SwampPond(int x, int z)
        {
            float big = Noise.WarpedFbm(x / 40f, z / 40f, 9);
            float small = Noise.Fbm(x / 9f, z / 9f, 19, 3);
            float w = MathF.Max(big - 0.52f, (small - 0.66f) * 0.8f);
            return w > 0 ? Clamp01(w / 0.1f) : 0;
        }

        static float Clamp01(float t) => t < 0 ? 0 : t > 1 ? 1 : t;
        static int ClampCell(float meters) => Math.Clamp((int)MathF.Floor(meters), 0, N - 1);
    }
}

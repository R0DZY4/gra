// Generator losowej mapy-pogórza (sekcja 5.2 dokumentu, przepis ze szkicu krajobraz-v6.html).
//
// Kolejność budowy jednej mapy:
//   1. losujemy przepis (gdzie góry, skąd i dokąd rzeki itd.),
//   2. wysokość terenu: pofałdowane wzgórza + góry na brzegach + pasma + masywy,
//      potem erozja wodna (Erosion), która rzeźbi żleby i podnóża jak w prawdziwych górach,
//   3. rzeki: dolina wije się dużymi łukami, a koryto meandruje w dolinie (RiverShape); rzeka żłobi dolinę,
//      z biegiem robi się szersza, a jej lustro łagodnie opada; głębokość decyduje o głębokiej wodzie i brodach,
//   4. rodzaj terenu z wysokości: łąka, wzgórze, góry, szczyt,
//   5. las w skupiskach, potem pojedyncze drzewa,
//   6. sprawdzenie grywalności (MapValidator). Jeśli mapa nie przejdzie, losujemy kolejną próbę.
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
        internal const float HillMeters = HillN * HeightScale;
        const float MountainN = 0.58f;     // od tej: góry (nie do przejścia)
        const float PeakN = 0.92f;         // od tej: śnieżny szczyt
        const float RoundedPeakN = 1.08f;  // w górach zaokrąglonych (prawie bez śniegu)
        // [propozycja Claude] W górach zaokrąglonych od tej wysokości (ok. 105 m, z wahaniami) na wierzchołkach hale.
        internal const float RoundedMeadowN = 0.87f;

        internal const float ValleyFalloffMeters = 60f;  // jak szeroko rzeka obniża teren wokół siebie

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
            // [propozycja Claude] Mniej więcej co druga mapa ma góry zaokrąglone, zalesione (jak Beskidy).
            // Osobny los z hasha, więc reszta przepisu jest taka sama jak dawniej.
            recipe.RoundedMountains = (Noise.Hash(seed, attempt, 5353) & 0xFFFF) < 0x8000;
            recipe.Bedrock = recipe.RoundedMountains ? Bedrock.Sandstone : (Bedrock)(Noise.Hash(seed, attempt, 5454) % 3);
            var map = new MapData(seed, attempt, recipe) { NoiseSeed = s };

            var h = new float[N * N];          // wysokość względna
            var riverDepth = new float[N * N]; // względna głębokość rzeki (0..1)
            var isRiver = new bool[N * N];
            var riverLevel = new float[N * N]; // względna wysokość lustra rzeki w komórce z wodą
            var landFloor = new float[N * N];  // najniższa wysokość lądu (przy rzece: tuż nad jej lustrem)
            var floorDist = new float[N * N];  // odległość od rzeki, która ustaliła landFloor
            Array.Fill(landFloor, LandMinN);
            Array.Fill(floorDist, float.MaxValue);

            BuildHeights(recipe, s, h);
            Erosion.Apply(h, new MapRandom(Noise.Hash(seed, attempt, 2718)), recipe.RoundedMountains ? Erosion.RoundedMaxCutMeters : Erosion.MaxCutMeters);
            var rivers = new RiverCells(riverDepth, riverLevel, isRiver, landFloor, floorDist);
            BuildRivers(map, recipe, r, s, h, rivers);
            ClassifyTerrain(map.Types, h, riverDepth, isRiver, s, recipe.RoundedMountains);
            BuildForest(map.Forest, map.Types, h, recipe, s);
            Woodland.MakeClearings(map.Forest, s);
            ConvertToMeters(map, h, rivers);
            // Jary dopiero teraz, w metrach: rodzaj terenu (a więc i koszty ruchu) jest już ustalony.
            var gullyBeds = Gullies.Carve(map, new MapRandom(Noise.Hash(seed, attempt, 7171)));
            GorgeWalls.Terrace(map);
            var waterDistance = BuildGround(map, isRiver);
            foreach (int i in gullyBeds)
                map.Ground[i] = GroundKind.Gravel;   // suche, kamieniste koryto na dnie jaru
            GorgeWalls.Dress(map, waterDistance, WaterCell);
            ApplyRiverFeatures(map, rivers);
            MarkWaterfallRocks(map);
            Wetlands.BuildLakes(map, new MapRandom(Noise.Hash(seed, attempt, 6262)));
            Wetlands.BuildSwamp(map, waterDistance, WaterCell, new MapRandom(Noise.Hash(seed, attempt, 6464)));
            Wetlands.Build(map, waterDistance, WaterCell, new MapRandom(Noise.Hash(seed, attempt, 6161)));
            Wetlands.BuildPonds(map, new MapRandom(Noise.Hash(seed, attempt, 6363)));
            PlaceTrees(map, new MapRandom(Noise.Hash(seed, attempt, 4242)));
            Woodland.PlaceMeadowTrees(map, new MapRandom(Noise.Hash(seed, attempt, 4444)));
            Woodland.PlaceHeathBirches(map, new MapRandom(Noise.Hash(seed, attempt, 4545)));
            Woodland.PlaceAlpineSpruces(map, new MapRandom(Noise.Hash(seed, attempt, 4747)));
            Woodland.ShapeTrees(map);
            Woodland.PlaceDeadTrees(map, new MapRandom(Noise.Hash(seed, attempt, 4646)));
            Woodland.PlaceFallenTrees(map, new MapRandom(Noise.Hash(seed, attempt, 4848)));
            Rocks.Place(map, new MapRandom(Noise.Hash(seed, attempt, 4343)));
            // Kształt progów i kotłów dopiero tu: wszystkie losowania mapy są już za nami, więc zmienia się tylko okolica wodospadu.
            if (Waterfalls.Shape(map))
                MarkWaterfallRocks(map);
            Waterfalls.PlaceTrees(map);

            map.Costs = new MovementCostGrid(map);
            map.Validation = MapValidator.Validate(map, new MapRandom(Noise.Hash(seed, attempt, 31337)));
            // Źródła i jaskinie na samym końcu, tylko jako wygląd: nie zmieniają kosztów ruchu, grywalności ani reszty mapy.
            if (map.Validation.Passed)
            {
                Springs.Place(map, new MapRandom(Noise.Hash(seed, attempt, 8181)));
                Caves.Place(map, new MapRandom(Noise.Hash(seed, attempt, 8282)));
            }
            return map;
        }

        // --- 2. Wysokość terenu ---------------------------------------------------------------

        // Wysokość liczymy co 2 m i płynnie rozkładamy na komórki (4 razy szybciej; drobniejsze szczegóły
        // i tak wygładza erozja, która działa na siatce co 4 m).
        static void BuildHeights(MapRecipe p, int s, float[] h)
        {
            const int step = 2, nodes = N / step + 1;
            var coarse = new float[nodes * nodes];
            Parallel.For(0, nodes, z =>
            {
                for (int x = 0; x < nodes; x++)
                    coarse[z * nodes + x] = BaseHeight(p, s, (x * step + 0.5f) / N, (z * step + 0.5f) / N);
            });
            Parallel.For(0, N, z =>
            {
                int z0 = z / step;
                float tz = (z % step) / (float)step;
                for (int x = 0; x < N; x++)
                {
                    int x0 = x / step;
                    float tx = (x % step) / (float)step;
                    int i = z0 * nodes + x0;
                    float a = coarse[i] + (coarse[i + 1] - coarse[i]) * tx;
                    float b = coarse[i + nodes] + (coarse[i + nodes + 1] - coarse[i + nodes]) * tx;
                    h[MapData.Index(x, z)] = a + (b - a) * tz;
                }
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

            float ridges = Noise.Ridged(u * 3.2f * F, v * 3.2f * F, s + 90);

            // Pojedyncze grzbiety wśród wzgórz.
            hgt += p.InnerRidges * Noise.SmoothStep(0.55f, 0.85f, ridges)
                   * Noise.SmoothStep(0.45f, 0.7f, Noise.Fbm(u * 2 * F, v * 2 * F, s + 33)) * 2.2f;

            return hgt + MountainsHeight(p.Ranges, p.Massifs, s, u, v, p.RoundedMountains);
        }

        // Rzeźba gór: ostre granie, żebra i żleby między nimi (szum wieloskalowych grzbietów
        // z lekko wykrzywionymi współrzędnymi) plus szerokie garby. Mnożnik ok. 0,6–1,4: granie wyżej, przełęcze niżej.
        internal static float MountainDetail(int s, float u, float v)
        {
            const float F = FeatureScale;
            float wu = (Noise.Fbm(u * 6 * F, v * 6 * F, s + 141, 3) - 0.5f) * 0.03f / F;
            float wv = (Noise.Fbm(u * 6 * F + 4.1f, v * 6 * F, s + 142, 3) - 0.5f) * 0.03f / F;
            // Grzbiety szersze i łagodniej zróżnicowane niż dawniej (było jak rząd iglic); żleby rzeźbi potem erozja.
            float rm = Noise.RidgedMulti((u + wu) * 6 * F, (v + wv) * 6 * F, s + 140);
            float broad = Noise.Fbm(u * 3 * F, v * 3 * F, s + 143, 3);
            return 0.5f + 0.6f * rm + 0.35f * broad;
        }

        // Rzeźba gór zaokrąglonych (jak Beskidy): tylko łagodne garby i siodła, bez ostrych grzbietów.
        // Mnożnik ok. 0,85–1,15. [propozycja Claude]
        internal static float RoundedDetail(int s, float u, float v)
        {
            const float F = FeatureScale;
            float broad = Noise.Fbm(u * 3 * F, v * 3 * F, s + 143, 3);
            float knolls = Noise.Fbm(u * 7 * F, v * 7 * F, s + 144, 3);
            return 0.75f + 0.35f * broad + 0.15f * knolls;
        }

        // Przekrój góry zaokrąglonej: okrągły, szeroki wierzchołek i długie, łagodnie wklęsłe zbocze.
        internal static float RoundedProfile(float x)
        {
            if (x >= 1)
                return 0;
            if (x < 0)
                x = 0;
            return 1 - x * x * (3 - 2 * x);
        }

        internal static float Profile(float x, bool rounded) => rounded ? RoundedProfile(x) : MountainProfile(x);

        // Wysokość, którą dokładają pasma górskie i masywy. Używane dla mapy i dla gór w okolicy.
        // Długość pasm rośnie z mapą, szerokość trochę wolniej.
        // [decyzja gracza: góry jak w rzeczywistości, bez prostych grzbietów] Pasmo nie jest prostym wałem:
        //   - grań wije się łukiem z drobnymi zakrętami;
        //   - wzdłuż niej są szczyty i przełęcze, a pasmo jest miejscami szersze, miejscami węższe;
        //   - od grani odchodzą w bok boczne grzbiety (żebra), krótsze i niższe;
        //   - zarys pasma i masywu jest postrzępiony (zatoki dolin, wysunięte ostrogi).
        // Zbocze opada płynnie od grani do podnóża, bez półki w połowie. Sąsiednie pasma, masywy i żebra łączą się
        // łagodnie (gładkie maksimum), bez ostrej krawędzi tam, gdzie się spotykają. [liczby: propozycja Claude]
        // Góry zaokrąglone (rounded): okrągłe wierzchołki, długie łagodne grzbiety [propozycja Claude].
        internal static float MountainsHeight(List<MountainRange> ranges, List<Massif> massifs, int s, float u, float v,
                                              bool rounded)
        {
            const float F = FeatureScale;
            // [propozycja Claude] 1,4: pasma i masywy szersze niż dawniej (były wąskimi grzbietami).
            float widthScale = 1.4f / MathF.Sqrt(F) * (rounded ? 0.82f : 1f);
            if (ranges.Count == 0 && massifs.Count == 0)
                return 0;
            // Postrzępiony zarys: punkt przesunięty szumem (zatoki i ostrogi na skraju gór).
            // Drugie, szersze przesunięcie (kilkadziesiąt metrów): bez niego podnóże wzdłuż prostszego odcinka grani
            // dawało granicę skał jak od linijki, długą na kilkaset metrów.
            float wu = u + (Noise.Fbm(u * 5 * F, v * 5 * F, s + 61, 3) - 0.5f) * 0.05f / F
                         + (Noise.Fbm(u * 2 * F, v * 2 * F, s + 63, 2) - 0.5f) * 0.12f / F;
            float wv = v + (Noise.Fbm(u * 5 * F + 7.3f, v * 5 * F, s + 62, 3) - 0.5f) * 0.05f / F
                         + (Noise.Fbm(u * 2 * F + 3.1f, v * 2 * F, s + 64, 2) - 0.5f) * 0.12f / F;
            float hgt = 0;
            foreach (var range in ranges)
            {
                var shape = RangeShape.For(range, s, widthScale, rounded);
                if (wu < shape.MinX || wu > shape.MaxX || wv < shape.MinY || wv > shape.MaxY)
                    continue;
                hgt = SmoothMax(hgt, shape.Height(wu, wv));
            }
            foreach (var m in massifs)
            {
                float dx = wu - m.Center.X, dy = wv - m.Center.Y;
                float d = MathF.Sqrt(dx * dx + dy * dy);
                float radius = m.Radius * widthScale;
                if (d > radius * 2.6f)
                    continue;
                // Masyw nie jest kołem: promień zmienia się z kierunkiem (płaty i wcięcia).
                float ax = d > 1e-5f ? dx / d : 1, ay = d > 1e-5f ? dy / d : 0;
                float lobes = 0.7f + 0.6f * Noise.Fbm(ax * 1.6f + m.Center.X * 9, ay * 1.6f + m.Center.Y * 9, s + 66, 3);
                hgt = SmoothMax(hgt, Profile(d / (radius * 1.9f * lobes), rounded) * m.Strength);
            }
            // Góry zaokrąglone są pełniejsze (okrągły wierzchołek), więc trochę niższe i węższe: inaczej zajmowały dwa razy
            // więcej mapy niż skaliste.
            return hgt > 0 ? hgt * (rounded ? 0.85f * RoundedDetail(s, u, v) : MountainDetail(s, u, v)) : 0;
        }

        // Przekrój góry: 1 na grani, 0 u podnóża (x = 1), płynnie, bez półki. Grań lekko zaostrzona.
        internal static float MountainProfile(float x)
        {
            if (x >= 1)
                return 0;
            if (x < 0)
                x = 0;
            float smooth = 1 - x * x * (3 - 2 * x);
            return smooth * (0.45f + 0.55f * (1 - x));
        }

        // Gładkie maksimum: jak Max, ale tam, gdzie wartości są bliskie, łączy je łagodnie (bez ostrej krawędzi).
        // Norma p = 8: gdy jedna z wartości jest zerem, wynik to dokładnie druga (bez schodka na skraju zasięgu gór).
        internal static float SmoothMax(float a, float b)
        {
            if (a <= 0)
                return MathF.Max(b, 0);
            if (b <= 0)
                return a;
            float hi = MathF.Max(a, b), lo = MathF.Min(a, b) / hi;
            float lo2 = lo * lo, lo4 = lo2 * lo2;
            return hi * MathF.Pow(1 + lo4 * lo4, 0.125f);
        }

        // Kształt pasma liczony raz z jego przepisu: wijąca się grań (łamana) z szerokością i wysokością w każdym
        // punkcie oraz boczne żebra. Zależy tylko od pasma i ziarna szumu, więc mapa i okolica widzą to samo.
        internal sealed class RangeShape
        {
            const int CrestPoints = 40;
            const float FootReach = 2.1f; // podnóże sięga tyle szerokości grani od niej (średnio)
            const float ReachWobble = 0.2f; // o tyle (w obie strony) zasięg podnóża zmienia się z miejscem
            int salt;
            bool rounded;
            Vec2[] crest;
            float[] width, height;
            readonly List<(Vec2 a, Vec2 b, float w, float h0, float h1)> spurs = new List<(Vec2, Vec2, float, float, float)>();
            public float MinX, MaxX, MinY, MaxY;

            public static RangeShape For(MountainRange range, int s, float widthScale, bool rounded)
            {
                if (range.Shape is RangeShape ready)
                    return ready;
                lock (range)
                {
                    if (range.Shape == null)
                        range.Shape = Build(range, s, widthScale, rounded);
                    return (RangeShape)range.Shape;
                }
            }

            static RangeShape Build(MountainRange range, int s, float widthScale, bool rounded)
            {
                var shape = new RangeShape();
                int salt = (int)(Noise.Hash(s, (int)(range.A.X * 10000), (int)(range.A.Y * 10000)) % 100000);
                shape.salt = salt;
                shape.rounded = rounded;
                var r = new MapRandom(Noise.Hash(salt, 41, 43));
                var along = range.B - range.A;
                float length = along.Length;
                var dir = along * (1f / MathF.Max(length, 1e-5f));
                var normal = new Vec2(-dir.Y, dir.X);
                float bend = r.Range(-0.35f, 0.35f);   // łuk całego pasma (część długości)
                float baseWidth = range.Width * widthScale;
                shape.crest = new Vec2[CrestPoints];
                shape.width = new float[CrestPoints];
                shape.height = new float[CrestPoints];
                for (int i = 0; i < CrestPoints; i++)
                {
                    float t = i / (float)(CrestPoints - 1);
                    float wobble = (Noise.Fbm(t * 3.2f, 0.7f, salt + 1, 3) - 0.5f) * 0.45f;
                    float off = length * (bend * MathF.Sin(MathF.PI * t) + wobble * 0.35f);
                    shape.crest[i] = range.A + along * t + normal * off;
                    // Pasmo niższe i węższe na końcach, a po drodze szersze i węższe odcinki.
                    float ends = MathF.Max(0f, MathF.Sin(MathF.PI * t));
                    shape.width[i] = baseWidth * (0.45f + 0.55f * ends) * (0.65f + 0.7f * Noise.Fbm(t * 4f, 1.9f, salt + 2, 2));
                    // Szczyty i przełęcze wzdłuż grani.
                    float peaks = Noise.Fbm(t * 6f, 3.1f, salt + 3, 3);
                    // Góry zaokrąglone: długie grzbiety z łagodnymi siodłami zamiast wyraźnych szczytów i przełęczy.
                    float relief = rounded ? 0.85f + 0.25f * peaks : 0.72f + 0.5f * peaks;
                    shape.height[i] = range.Strength * (0.55f + 0.45f * MathF.Sqrt(ends)) * relief;
                }
                // Boczne żebra: krótsze, niższe grzbiety odchodzące od grani na boki.
                int spurCount = 3 + r.Next(5);
                for (int k = 0; k < spurCount; k++)
                {
                    int i = Math.Clamp((int)(r.Range(0.12f, 0.88f) * (CrestPoints - 1)), 1, CrestPoints - 2);
                    var tangent = shape.crest[i + 1] - shape.crest[i - 1];
                    tangent = tangent * (1f / MathF.Max(tangent.Length, 1e-5f));
                    float side = r.NextFloat() < 0.5f ? -1 : 1;
                    float angle = r.Range(-0.7f, 0.7f);
                    var outward = new Vec2(-tangent.Y, tangent.X) * side;
                    var spurDir = outward * MathF.Cos(angle) + tangent * MathF.Sin(angle);
                    float spurLength = shape.width[i] * r.Range(1.3f, 2.6f);
                    shape.spurs.Add((shape.crest[i], shape.crest[i] + spurDir * spurLength,
                        shape.width[i] * r.Range(0.35f, 0.55f), shape.height[i] * r.Range(0.6f, 0.8f), shape.height[i] * r.Range(0.15f, 0.3f)));
                }
                shape.MinX = shape.MinY = float.MaxValue;
                shape.MaxX = shape.MaxY = float.MinValue;
                for (int i = 0; i < CrestPoints; i++)
                    shape.Grow(shape.crest[i], shape.width[i] * FootReach * (1 + ReachWobble));
                foreach (var sp in shape.spurs)
                {
                    shape.Grow(sp.a, sp.w * FootReach * (1 + ReachWobble));
                    shape.Grow(sp.b, sp.w * FootReach * (1 + ReachWobble));
                }
                return shape;
            }

            void Grow(Vec2 p, float reach)
            {
                MinX = MathF.Min(MinX, p.X - reach);
                MaxX = MathF.Max(MaxX, p.X + reach);
                MinY = MathF.Min(MinY, p.Y - reach);
                MaxY = MathF.Max(MaxY, p.Y + reach);
            }

            public float Height(float u, float v)
            {
                float best = 0;
                // Zasięg podnóża zmienia się z miejscem (co ok. 250 m): wzdłuż prostszego odcinka grani granica
                // skał nie biegnie jak od linijki, tylko wcina się w zbocze i wychodzi na łąkę.
                // 0,97: wahania zasięgu nie powiększają średnio gór.
                float reach = FootReach * 0.97f * (1 + ReachWobble * (2 * Noise.Fbm(u * 8f, v * 8f, salt + 9, 3) - 1));
                for (int i = 0; i < CrestPoints - 1; i++)
                {
                    float t = SegmentT(crest[i], crest[i + 1], u, v, out float d);
                    float w = width[i] + (width[i + 1] - width[i]) * t;
                    if (d > w * reach)
                        continue;
                    float hh = height[i] + (height[i + 1] - height[i]) * t;
                    best = MathF.Max(best, Profile(d / (w * reach), rounded) * hh);
                }
                foreach (var sp in spurs)
                {
                    float t = SegmentT(sp.a, sp.b, u, v, out float d);
                    float w = sp.w * (1 - 0.4f * t);
                    if (d > w * reach)
                        continue;
                    best = SmoothMax(best, Profile(d / (w * reach), rounded) * (sp.h0 + (sp.h1 - sp.h0) * t));
                }
                return best;
            }

            static float SegmentT(Vec2 a, Vec2 b, float u, float v, out float d)
            {
                float vx = b.X - a.X, vy = b.Y - a.Y;
                float t = Clamp01(((u - a.X) * vx + (v - a.Y) * vy) / MathF.Max(vx * vx + vy * vy, 1e-10f));
                float dx = u - (a.X + vx * t), dy = v - (a.Y + vy * t);
                d = MathF.Sqrt(dx * dx + dy * dy);
                return t;
            }
        }

        // --- 3. Rzeki --------------------------------------------------------------------------

        // [propozycja Claude] Spadek rzek: główna rzeka opada na mapie o ok. 8 m, dopływy ok. 4 m na kilometr.
        internal const float MainRiverDrop = 8f;
        internal const float TributarySlope = 0.004f;

        sealed class RiverCells
        {
            public readonly float[] Depth, Level, Floor, FloorDist;
            public readonly bool[] IsRiver;
            // Suche miejsca w korycie: łacha żwirowa (1) albo wyspa (2) i ich wysokość nad lustrem (m).
            public readonly float[] Dry = new float[N * N];
            public readonly byte[] Feature = new byte[N * N];

            public RiverCells(float[] depth, float[] level, bool[] isRiver, float[] floor, float[] floorDist)
            {
                Depth = depth;
                Level = level;
                IsRiver = isRiver;
                Floor = floor;
                FloorDist = floorDist;
            }
        }

        static void BuildRivers(MapData map, MapRecipe p, MapRandom r, int s, float[] h, RiverCells cells)
        {
            bool hasTributary = p.Rivers.Exists(x => x.JoinsMainRiver);
            // [propozycja Claude] 0–2 wodospady na mapę, tylko tam, gdzie teren wzdłuż rzeki naturalnie stromo opada.
            var fallRandom = new MapRandom(Noise.Hash(s, 5151, 77));
            int fallsLeft = fallRandom.Next(3);
            foreach (var rr in p.Rivers)
            {
                int k = map.Rivers.Count;
                Vec2 to = rr.To;
                float mouthLevel = WaterLevelN * HeightScale;
                if (rr.JoinsMainRiver)
                {
                    // Dopływ kończy się w głównej rzece, mniej więcej w połowie jej biegu, na wysokości jej lustra.
                    var main = map.Rivers[0];
                    int join = (int)(main.Points.Count * JoinAt);
                    to = main.Points[join] * (1f / MapData.SizeMeters);
                    mouthLevel = main.Levels[join];
                }

                var valley = BuildValley(rr, rr.From, to, r, s + k * 17);
                // Pętle meandrów nie mogą dotykać sąsiednich pętli tej samej rzeki (koryto rozwidlałoby się wokół
                // wyspy, co wygląda nienaturalnie). Jeśli dotykają, meandry są łagodniejsze.
                float sinuosity = rr.Sinuosity;
                var points = RiverShape.Meanders(valley, rr.HalfWidthMeters, sinuosity, s + k * 31 + 5, 150f, 150f);
                for (int tries = 0; tries < 8 && RiverShape.TouchesItself(points, rr.HalfWidthMeters * 1.6f); tries++)
                {
                    sinuosity *= 0.85f;
                    points = RiverShape.Meanders(valley, rr.HalfWidthMeters, sinuosity, s + k * 31 + 5, 150f, 150f);
                }
                // Rzeki nie przechodzą przez siebie: rzeka kończy się tam, gdzie pierwszy raz dotyka wcześniejszej
                // rzeki (wpada do niej). Dalszy bieg znika, a rzeka staje się dopływem (za mapą nie płynie dalej).
                bool joins = rr.JoinsMainRiver;
                int mouth = MouthAtEarlierRiver(map, points, rr.HalfWidthMeters * 1.4f, out var into, out int intoAt);
                if (mouth >= 0)
                {
                    points.RemoveRange(mouth + 1, points.Count - mouth - 1);
                    ShapeMouth(points, into, intoAt, rr.HalfWidthMeters * 1.3f);
                    // Łuk ujścia też nie może skręcać ciaśniej niż zwykłe zakole (koniec w nurcie zostaje).
                    points = RiverShape.LimitCurvature(points, RiverShape.MinRadiusPerHalfWidth * rr.HalfWidthMeters, 1);
                    joins = true;
                }
                var path = new RiverPath { JoinsMainRiver = joins };
                path.Points.AddRange(points);

                float length = (points.Count - 1) * RiverShape.Step;
                for (int i = 0; i < points.Count; i++)
                {
                    float t = i / (float)(points.Count - 1);
                    // Z biegiem rzeka jest szersza, a poniżej ujścia dopływu jeszcze trochę.
                    float width = rr.HalfWidthMeters * (0.8f + 0.4f * t) * WidthVariation(map, points[i], i * RiverShape.Step, s + k * 17);
                    if (k == 0 && hasTributary)
                        width *= 1 + 0.2f * Noise.SmoothStep(JoinAt - 0.02f, JoinAt + 0.03f, t);
                    path.HalfWidths.Add(width);
                    float level = rr.JoinsMainRiver
                        ? mouthLevel + TributarySlope * length * (1 - t)
                        : mouthLevel + MainRiverDrop * (k == 0 ? 1f : 0.75f) * (1 - t);
                    path.Levels.Add(level);
                }
                for (int f = 0; f < rr.Fords; f++)
                    path.FordPositions.Add(r.Range(0.15f, 0.85f));
                // [decyzja gracza] Bród jak prawdziwy: rzeka rozlewa się tu szerzej i płycej.
                // [propozycja Claude] Do ok. 1,25 raza szerzej, płynnie na ok. 2×5% długości rzeki.
                for (int i = 0; i < points.Count; i++)
                {
                    float t = i / (float)(points.Count - 1), wide = 0;
                    foreach (float ford in path.FordPositions)
                    {
                        float u = (t - ford) / 0.03f;
                        wide = MathF.Max(wide, MathF.Exp(-u * u));
                    }
                    float wider = path.HalfWidths[i] * (1 + 0.25f * wide);
                    // Na zakręcie najwyżej tyle, żeby łuk był nadal łagodny (promień co najmniej ok. 3 szerokości).
                    int kk = Math.Max(2, (int)MathF.Round(wider / RiverShape.Step));
                    if (wide > 0.01f && i - kk >= 0 && i + kk < points.Count)
                    {
                        var d0 = points[i] - points[i - kk];
                        var d1 = points[i + kk] - points[i];
                        float turn = MathF.Abs(MathF.Atan2(d0.X * d1.Y - d0.Y * d1.X, d0.X * d1.X + d0.Y * d1.Y));
                        if (turn > 1e-4f)
                            wider = MathF.Min(wider, 0.5f * (d0.Length + d1.Length) / turn / 3.1f);
                    }
                    path.HalfWidths[i] = MathF.Max(path.HalfWidths[i], wider);
                }
                int firstTouch = AlignToEarlierRivers(map, path);
                for (int f = 0; f < 2 && fallsLeft > 0; f++)
                    if (TryWaterfall(map, path, k == 0 && hasTributary, h, firstTouch - 10))
                        fallsLeft--;
                map.Rivers.Add(path);

                CarveRiver(map, path, s + k * 13, h, cells);
            }
        }

        // [decyzja gracza] Koryto nie ma stałej szerokości: są dłuższe szersze i węższe odcinki (co kilkaset metrów),
        // drobne przewężenia i rozlewiska (co ok. 100 m), a przy łagodnych brzegach rzeka rozlewa się szerzej,
        // w stromej dolinie jest węższa. Zmiany są płynne. [liczby: propozycja Claude]
        static float WidthVariation(MapData map, Vec2 p, float dist, int s)
        {
            float reach = Noise.SmoothStep(0.25f, 0.75f, Noise.Fbm(dist / 420f, 3.3f, s + 71, 3));
            float local = Noise.Fbm(dist / 110f, 6.1f, s + 73, 2);
            float gentle = BankGentleness(map.NoiseSeed, p.X, p.Y);
            float v = (0.62f + 0.76f * reach) * (0.85f + 0.3f * local) * (0.88f + 0.24f * gentle);
            return Math.Clamp(v, MinWidthFactor, MaxWidthFactor);
        }

        const float MinWidthFactor = 0.55f, MaxWidthFactor = 1.6f;

        const float JoinAt = 0.55f; // w którym miejscu biegu głównej rzeki wpada dopływ

        // Indeks pierwszego styku koryta z wcześniejszą rzeką (into, jej punkt intoAt). -1, gdy styku nie ma.
        static int MouthAtEarlierRiver(MapData map, List<Vec2> pts, float halfWidth, out RiverPath into, out int intoAt)
        {
            into = null;
            intoAt = 0;
            if (map.Rivers.Count == 0)
                return -1;
            float Nearest(int i, out float otherHalfWidth, out RiverPath river, out int at)
            {
                float best = float.MaxValue;
                otherHalfWidth = 0;
                river = null;
                at = 0;
                foreach (var other in map.Rivers)
                    for (int j = 0; j < other.Points.Count; j++)
                    {
                        float dx = other.Points[j].X - pts[i].X, dz = other.Points[j].Y - pts[i].Y;
                        float d = dx * dx + dz * dz;
                        if (d < best)
                        {
                            best = d;
                            otherHalfWidth = other.HalfWidths[j];
                            river = other;
                            at = j;
                        }
                    }
                return MathF.Sqrt(best);
            }
            for (int i = 0; i < pts.Count; i++)
            {
                float d = Nearest(i, out float ohw, out into, out intoAt);
                if (d > ohw + halfWidth + 2f)
                    continue;
                return Math.Max(i, 2); // pierwszy styk; łuk ujścia (ShapeMouth) doprowadzi dopływ do nurtu
            }
            return -1;
        }

        // Ujście dopływu: rzeki nie łączą się pod kątem prostym, tylko dopływ skręca z prądem rzeki, do której wpada,
        // i wchodzi do niej pod ostrym kątem (ok. 25°). Przebudowujemy ostatnie ok. 160 m dopływu: płynny łuk
        // (krzywa Hermite'a) od jego dotychczasowego biegu do punktu w nurcie trochę niżej w biegu tamtej rzeki.
        const float MouthAngle = 0.45f;   // rad, ok. 25°
        const int MouthPoints = 40;       // ok. 160 m przebudowanego biegu

        static void ShapeMouth(List<Vec2> pts, RiverPath into, int at, float halfWidth)
        {
            if (into == null)
                return;
            // Widać tylko kąt w miejscu, gdzie brzegi naprawdę się spotykają: łuk może wejść w koryto wcześniej,
            // niż zakładaliśmy (prosto na rzekę albo przed jej zakrętem). Próbujemy więc kilku początków łuku
            // i miejsc ujścia i bierzemy pierwszy wariant z ostrym kątem (albo najostrzejszy).
            List<Vec2> best = null;
            float bestAngle = float.MaxValue;
            for (int back = MouthPoints; back <= MouthPoints + 90 && bestAngle > MouthMaxAngle; back += 15)
                for (int extra = 0; extra <= 24 && bestAngle > MouthMaxAngle; extra += 6)
                {
                    var candidate = MouthCurve(pts, into, at + extra, halfWidth, back);
                    float angle = AngleWhereBanksMeet(into, candidate, halfWidth);
                    if (angle < bestAngle)
                    {
                        bestAngle = angle;
                        best = candidate;
                    }
                }
            pts.Clear();
            pts.AddRange(best);
        }

        const float MouthMaxAngle = 0.9f; // rad, ok. 50°: ostrzejszy kąt ujścia wystarcza

        // Kąt między biegiem dopływu a biegiem rzeki into w pierwszym punkcie, w którym ich koryta się stykają.
        static float AngleWhereBanksMeet(RiverPath into, List<Vec2> pts, float halfWidth)
        {
            for (int i = 3; i < pts.Count; i++)
            {
                float best = float.MaxValue;
                int bj = 0;
                for (int j = 0; j < into.Points.Count; j++)
                {
                    float dx = into.Points[j].X - pts[i].X, dz = into.Points[j].Y - pts[i].Y;
                    float d = dx * dx + dz * dz;
                    if (d < best)
                    {
                        best = d;
                        bj = j;
                    }
                }
                if (MathF.Sqrt(best) > into.HalfWidths[bj] + halfWidth)
                    continue;
                var a = pts[i] - pts[i - 3];
                var b = into.Points[Math.Min(bj + 3, into.Points.Count - 1)] - into.Points[Math.Max(bj - 3, 0)];
                float cos = (a.X * b.X + a.Y * b.Y) / MathF.Max(a.Length * b.Length, 0.0001f);
                return MathF.Acos(Math.Clamp(cos, -1f, 1f));
            }
            return 0;
        }

        static List<Vec2> MouthCurve(List<Vec2> original, RiverPath into, int at, float halfWidth, int back)
        {
            var pts = new List<Vec2>(original);
            int n = into.Points.Count;
            Vec2 DirAt(int j)
            {
                var v = into.Points[Math.Min(j + 3, n - 1)] - into.Points[Math.Max(j - 3, 0)];
                return v * (1f / MathF.Max(v.Length, 0.001f));
            }
            int startIndex = Math.Max(2, pts.Count - 1 - back);
            var start = pts[startIndex];
            var inDir = pts[startIndex] - pts[startIndex - 2];
            inDir = inDir * (1f / MathF.Max(inDir.Length, 0.001f));

            // Ostatni odcinek jest prosty i przecina brzeg rzeki pod kątem MouthAngle, z prądem. Zaczyna się w punkcie
            // entry poza jej korytem, po stronie dopływu. Punkt ujścia przesuwamy w dół biegu rzeki tak daleko,
            // żeby entry leżał niżej w jej biegu niż początek przebudowy (inaczej łuk zawracałby pod prąd).
            int target = Math.Min(at + 6, n - 1);
            Vec2 end, endDir, entry;
            float straight;
            while (true)
            {
                var d = DirAt(target);
                var normal = new Vec2(-d.Y, d.X);
                end = into.Points[target];
                float side = MathF.Sign((start.X - end.X) * normal.X + (start.Y - end.Y) * normal.Y);
                if (side == 0)
                    side = 1;
                endDir = d * MathF.Cos(MouthAngle) - normal * (side * MathF.Sin(MouthAngle));
                straight = (into.HalfWidths[target] + halfWidth + 12f) / MathF.Sin(MouthAngle);
                entry = end - endDir * straight;
                var ahead = entry - start;
                if (ahead.X * d.X + ahead.Y * d.Y > 20f || target >= n - 1)
                    break;
                target = Math.Min(target + 3, n - 1);
            }

            // Łuk (krzywa Hermite'a) od dotychczasowego biegu do entry, potem prosty odcinek do ujścia.
            float span = Vec2.Distance(start, entry);
            var t0 = inDir * (span * 0.6f);
            var t1 = endDir * (span * 0.6f);
            var dense = new List<Vec2>();
            for (int k = 0; k <= 200; k++)
            {
                float u = k / 200f, u2 = u * u, u3 = u2 * u;
                dense.Add(start * (2 * u3 - 3 * u2 + 1) + t0 * (u3 - 2 * u2 + u) + entry * (-2 * u3 + 3 * u2) + t1 * (u3 - u2));
            }
            for (int k = 1; k <= 40; k++)
                dense.Add(entry + (end - entry) * (k / 40f));
            pts.RemoveRange(startIndex + 1, pts.Count - startIndex - 1);
            float walked = 0, next = RiverShape.Step;
            for (int k = 1; k < dense.Count; k++)
            {
                float seg = Vec2.Distance(dense[k - 1], dense[k]);
                while (walked + seg >= next)
                {
                    float f = (next - walked) / MathF.Max(seg, 0.0001f);
                    pts.Add(dense[k - 1] + (dense[k] - dense[k - 1]) * f);
                    next += RiverShape.Step;
                }
                walked += seg;
            }
            if (Vec2.Distance(pts[pts.Count - 1], end) > 0.5f)
                pts.Add(end);
            return pts;
        }

        // Gdzie koryto rzeki styka się z korytem wcześniejszej (dopływ przy ujściu, rzeka przecinająca inną), lustro
        // musi być wspólne, inaczej woda ma schodki. Dopływ meandruje i często dotyka rzeki głównej wcześniej niż
        // w punkcie ujścia, wyżej w jej biegu. W punktach styku rzeka przejmuje więc lustro wcześniejszej rzeki,
        // a między nimi i poza nimi zachowuje swój spadek (poprawka zmienia się liniowo, przed pierwszym
        // i za ostatnim stykiem jest stała). Zwraca indeks pierwszego styku (albo liczbę punktów, gdy styku nie ma).
        static int AlignToEarlierRivers(MapData map, RiverPath path)
        {
            var pts = path.Points;
            int n = pts.Count;
            var fix = new float[n];
            var anchored = new bool[n];
            int first = n, last = -1;
            for (int i = 0; i < n; i++)
            {
                foreach (var other in map.Rivers)
                {
                    float best = float.MaxValue;
                    int bj = 0;
                    for (int j = 0; j < other.Points.Count; j++)
                    {
                        float dx = other.Points[j].X - pts[i].X, dz = other.Points[j].Y - pts[i].Y;
                        float d = dx * dx + dz * dz;
                        if (d < best)
                        {
                            best = d;
                            bj = j;
                        }
                    }
                    float touch = other.HalfWidths[bj] + path.HalfWidths[i] + 4f;
                    if (best > touch * touch)
                        continue;
                    fix[i] = other.Levels[bj] - path.Levels[i];
                    anchored[i] = true;
                    first = Math.Min(first, i);
                    last = i;
                    break;
                }
            }
            if (last < 0)
                return n;
            for (int i = 0; i < n; i++)
            {
                if (anchored[i])
                    continue;
                if (i < first)
                    fix[i] = fix[first];
                else if (i > last)
                    fix[i] = fix[last];
                else
                {
                    int a = i - 1, b = i + 1;
                    while (!anchored[a]) a--;
                    while (!anchored[b]) b++;
                    fix[i] = fix[a] + (fix[b] - fix[a]) * (i - a) / (float)(b - a);
                }
            }
            for (int i = 0; i < n; i++)
                path.Levels[i] += fix[i];
            // Rzeka nigdzie nie płynie pod górę (punkty styku zostają, jak są).
            for (int i = 1; i < n; i++)
                if (!anchored[i] && path.Levels[i] > path.Levels[i - 1])
                    path.Levels[i] = path.Levels[i - 1];
            return first;
        }

        // --- Wodospad -----------------------------------------------------------------------------

        // [propozycja Claude] Próg ma od 4 do 14 m (ok. 1/3 spadku terenu). Szukamy miejsca, gdzie teren wzdłuż rzeki (przed wyżłobieniem
        // doliny) najmocniej opada: przy górach, w wąwozie, przy przecięciu pasma. Rzeka powyżej progu płynie wyżej
        // o jego wysokość, więc teren wyżej w biegu musi być na tyle wysoki, żeby nie płynęła po nasypie.
        // Najwyżej jeden wodospad na odcinek, a dwa na jednej rzece daleko od siebie. Brody bez zmian.
        // [decyzja gracza 2026-12-29] Czy to wysoki próg, czy kaskada z trzech progów, i jak wygląda teren przy nich: Waterfalls.cs.
        const float FallMinDrop = 14f;   // m: o tyle co najmniej opada teren na 120 m wzdłuż rzeki
        const int FallRamp = 2;          // punkty koryta (po 4 m), na których woda spada z progu

        // Po bokach progu skały (decyzja gracza: bardziej naturalnie). [propozycja Claude] Goła skała obejmuje próg
        // nieregularną plamą: najszerzej przy samym progu (ok. 10–18 m od wody w bok), w górę rzeki krótko
        // (ok. 10–20 m), w dół wzdłuż kotła coraz węższym pasem przy brzegu (do ok. 30–45 m). Skraj jest
        // poszarpany, z językami trawy, a dalej od wody skała zostaje tylko na stromych miejscach. Bez drzew.
        static void MarkWaterfallRocks(MapData map)
        {
            foreach (var f in map.Waterfalls)
            {
                // Kaskada jest niższa i spokojniejsza: węższy pas skał, ale przy każdym progu.
                if (f.Kind == WaterfallKind.Cascade)
                    foreach (var step in f.Steps)
                        MarkRocksAt(map, step.X, step.Z, step.DirX, step.DirZ, f.HalfWidth, 0.6f);
                else
                    MarkRocksAt(map, f.X, f.Z, f.DirX, f.DirZ, f.HalfWidth, 1f);
            }
        }

        // scale: jak daleko od progu sięga skała (1 = wysoki próg).
        static void MarkRocksAt(MapData map, float fx, float fz, float dirX, float dirZ, float halfWidth, float scale)
        {
            int x0 = ClampCell(fx - 70), x1 = ClampCell(fx + 70), z0 = ClampCell(fz - 70), z1 = ClampCell(fz + 70);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = MapData.Index(x, z);
                if (map.WaterDepth[i] > 0)
                    continue;
                float dx = x + 0.5f - fx, dz = z + 0.5f - fz;
                float along = (dx * dirX + dz * dirZ) / scale;            // dodatnie w dół rzeki
                float bank = (MathF.Abs(dx * -dirZ + dz * dirX) - halfWidth) / scale;   // m od brzegu w bok
                float coarse = Noise.Fbm(x / 14f, z / 14f, map.NoiseSeed + 950, 3) - 0.5f;
                float fine = Noise.Fbm(x / 4f, z / 4f, map.NoiseSeed + 952, 2) - 0.5f;
                // Szerokość pasa skały w bok od wody: szeroko przy progu, w górę rzeki szybko znika,
                // w dół maleje wzdłuż kotła.
                float upstream = Noise.SmoothStep(-20f + coarse * 12f, -6f, along);
                float downstream = 1 - Noise.SmoothStep(8f, 42f + coarse * 14f, along);
                float width = (4f + 12f * MathF.Exp(-along * along / 300f)) * upstream * downstream;
                if (scale < 1f && width < 0.5f)
                    continue;
                width *= 1 + coarse * 0.9f + fine * 0.5f;
                float slope = SlopeAt(map.Heights, x, z);
                // [decyzja gracza: bez skały na płaskim] Goła skała tylko tam, gdzie teren się wznosi lub opada (brzegi
                // kotła, boki progu); płaski brzeg przy wodzie to kamienisty żwir, dalej zwykła łąka.
                bool rock = (bank < width && slope > 0.25f + coarse * 0.15f) || (bank < width * 2.2f && slope > 0.45f + coarse * 0.2f);
                if (!rock && bank < width * 0.45f && bank < 6f)
                {
                    map.Ground[i] = GroundKind.Gravel;
                    map.Forest[i] = 0;
                    continue;
                }
                // Języki trawy wchodzą w skałę dalej od wody.
                if (rock && bank > 3f && coarse + fine * 0.6f > 0.22f)
                    rock = false;
                if (!rock)
                    continue;
                map.Ground[i] = GroundKind.Rock;
                map.Forest[i] = 0;
            }
        }

        // Ile terenu w punkcie leży „nad progiem” (1) albo „pod progiem” (0). Ciągłe w przestrzeni: zależy od odległości
        // od linii progu (prostopadłej do nurtu). Teren schodzi dopiero poniżej progu, więc kocioł otaczają skalne
        // brzegi, a w bok od rzeki zejście jest coraz dłuższe (bez prostej ściany przez całą dolinę).
        static float FallUpstream(RiverPath path, int f, float x, float z)
        {
            FallFrame(path, path.FallIndices[f], out var at, out var dir);
            return FallUpstreamAt(at, dir, x, z);
        }

        static float FallUpstreamAt(Vec2 at, Vec2 dir, float x, float z)
        {
            float dx = x - at.X, dz = z - at.Y;
            float along = dx * dir.X + dz * dir.Y;
            float across = MathF.Abs(-dx * dir.Y + dz * dir.X);
            const float ramp = FallRamp * RiverShape.Step;
            return 1 - Noise.SmoothStep(-ramp, 12f + 1.2f * across, along);
        }

        static void FallFrame(RiverPath path, int index, out Vec2 at, out Vec2 dir)
        {
            var pts = path.Points;
            at = pts[index];
            dir = pts[Math.Min(index + 3, pts.Count - 1)] - pts[Math.Max(index - 3, 0)];
            dir = dir * (1f / MathF.Max(dir.Length, 0.001f));
        }

        static bool TryWaterfall(MapData map, RiverPath path, bool mainWithTributary, float[] h, int maxIndex)
        {
            var pts = path.Points;
            int n = pts.Count;
            const int L = 15, Smooth = 5;
            var terrain = new float[n];
            for (int i = 0; i < n; i++)
            {
                int x = Math.Clamp((int)pts[i].X, 0, N - 1), z = Math.Clamp((int)pts[i].Y, 0, N - 1);
                terrain[i] = h[MapData.Index(x, z)] * HeightScale;
            }
            var smooth = new float[n];
            for (int i = 0; i < n; i++)
            {
                float sum = 0;
                int c = 0;
                for (int j = Math.Max(0, i - Smooth); j <= Math.Min(n - 1, i + Smooth); j++, c++)
                    sum += terrain[j];
                smooth[i] = sum / c;
            }

            int best = -1;
            float bestDrop = FallMinDrop, bestHeight = 0;
            // Próg nie leży w miejscu styku z inną rzeką (maxIndex: kawałek przed pierwszym stykiem).
            for (int i = Math.Max(L, (int)(n * 0.12f)); i < Math.Min(Math.Min(n - L, (int)(n * 0.88f)), maxIndex); i++)
            {
                float t = i / (float)(n - 1);
                bool clash = mainWithTributary && MathF.Abs(t - JoinAt) < 0.06f;
                foreach (float ford in path.FordPositions)
                    clash |= MathF.Abs(t - ford) < 0.06f;
                foreach (int other in path.FallIndices)
                    clash |= Math.Abs(i - other) < n / 4;
                if (clash)
                    continue;
                float drop = smooth[i - L] - smooth[i + L];
                if (drop <= bestDrop)
                    continue;
                float height = Math.Clamp(drop * 0.35f, 4f, 14f);
                // Wyżej w biegu teren musi być ponad nowym lustrem.
                bool high = true;
                for (int j = 0; j < i && high; j++)
                    high = smooth[j] >= path.Levels[j] + height + 1f;
                if (!high)
                    continue;
                // Cała rzeka nad progiem musi leżeć po górnej stronie linii progu (pętla wracająca za linię
                // płynęłaby wyżej niż jej brzegi).
                FallFrame(path, i, out var at, out var fdir);
                bool upstreamSide = true;
                for (int j = 0; j < i - FallRamp && upstreamSide; j++)
                    upstreamSide = (pts[j].X - at.X) * fdir.X + (pts[j].Y - at.Y) * fdir.Y <= -FallRamp * RiverShape.Step;
                if (!upstreamSide)
                    continue;
                // A rzeka od ok. 40 m pod progiem musi leżeć w pełni po dolnej stronie (inaczej jej brzegi wyszłyby
                // wysoko ponad wodę).
                bool downstreamSide = true;
                for (int j = i + 10; j < n && downstreamSide; j++)
                    downstreamSide = FallUpstreamAt(at, fdir, pts[j].X, pts[j].Y) < 0.03f;
                if (!downstreamSide)
                    continue;
                best = i;
                bestDrop = drop;
                bestHeight = height;
            }
            if (best < 0)
                return false;

            for (int j = 0; j < best; j++)
                path.Levels[j] += bestHeight * Math.Clamp((best - j) / (float)FallRamp, 0f, 1f);
            path.FallIndices.Add(best);
            path.FallHeights.Add(bestHeight);
            var dir = pts[Math.Min(best + 3, n - 1)] - pts[Math.Max(best - 3, 0)];
            dir = dir * (1f / MathF.Max(dir.Length, 0.001f));
            map.Waterfalls.Add(new WaterfallData
            {
                X = pts[best].X, Z = pts[best].Y, DirX = dir.X, DirZ = dir.Y,
                HalfWidth = path.HalfWidths[best], River = map.Rivers.Count, Index = best,
                Top = path.Levels[best - FallRamp], Bottom = path.Levels[best]
            });
            return true;
        }

        // Dolina rzeki: prosta od źródła do ujścia, wygięta dużymi łukami (fala i szum). Gęsta łamana w metrach.
        static List<Vec2> BuildValley(RiverRecipe rr, Vec2 from, Vec2 to, MapRandom r, int s)
        {
            const int n = 240;
            var line = new List<Vec2>(n + 1);
            var dir = to - from;
            float len = dir.Length;
            var normal = new Vec2(-dir.Y / len, dir.X / len);
            float phase = r.NextFloat() * 10, waves = 1.5f + r.NextFloat() * 2f;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float envelope = MathF.Sin(MathF.PI * t); // na brzegach mapy dolina się nie wygina
                float off = rr.Meander * envelope *
                            (MathF.Sin(t * waves * MathF.PI + phase) * 0.6f + (Noise.Fbm(t * 4, 0.5f, s) * 2 - 1) * 0.9f);
                line.Add((from + dir * t + normal * off) * MapData.SizeMeters);
            }
            return line;
        }

        // Przełom (decyzja gracza) tylko tam, gdzie rzeka przecina pasmo: góry muszą stać po obu jej stronach
        // (ok. 30–90 m od brzegu). Rzeka płynąca tylko u stóp gór ma zwykłą dolinę. Wynik 0..1 dla punktów rzeki,
        // wygładzony wzdłuż biegu (ok. ±50 m), żeby przełom zaczynał się i kończył płynnie.
        static float[] GorgeFactors(RiverPath path, float[] h)
        {
            var pts = path.Points;
            int n = pts.Count;
            var raw = new float[n];
            for (int i = 0; i < n; i++)
            {
                var dir = pts[Math.Min(i + 2, n - 1)] - pts[Math.Max(i - 2, 0)];
                dir = dir * (1f / MathF.Max(dir.Length, 1e-4f));
                var normal = new Vec2(-dir.Y, dir.X);
                float left = 0, right = 0;
                for (float off = 30f; off <= 90f; off += 20f)
                {
                    float dist = path.HalfWidths[i] + off;
                    left = MathF.Max(left, HeightNear(h, pts[i] + normal * dist));
                    right = MathF.Max(right, HeightNear(h, pts[i] - normal * dist));
                }
                raw[i] = Noise.SmoothStep(MountainN - 0.12f, MountainN + 0.02f, MathF.Min(left, right));
            }
            var smooth = new float[n];
            const int w = 12;
            for (int i = 0; i < n; i++)
            {
                float sum = 0;
                int c = 0;
                for (int j = Math.Max(0, i - w); j <= Math.Min(n - 1, i + w); j++, c++)
                    sum += raw[j];
                smooth[i] = sum / c;
            }
            return smooth;
        }

        static float HeightNear(float[] h, Vec2 p) =>
            h[MapData.Index(Math.Clamp((int)p.X, 0, N - 1), Math.Clamp((int)p.Y, 0, N - 1))];

        // Ten sam współczynnik jako gładkie pole na mapie (siatka co 8 m, czytana dwuliniowo). Brany z najbliższego
        // punktu rzeki przeskakiwałby między pętlami meandrów i robił uskoki.
        // [decyzja gracza: ściany nie wszędzie takie same] Druga siatka (cliff, 0..1) mówi, jak stroma jest tu ściana:
        // po zewnętrznej stronie zakola stromo i skaliście, po wewnętrznej łagodniej i w lesie, a do tego plamy
        // co ok. 150–200 m (miejscami urwisko, miejscami zalesiony stok aż do wody). Strona zakola jest uśredniona
        // z okolicznych punktów rzeki z wagami, więc siatka jest gładka także między pętlami. [liczby: propozycja Claude]
        const int GorgeCell = MapData.GorgeCell;

        static (float[] gorge, float[] cliff) GorgeField(RiverPath path, float[] factors, float[] bends, int s)
        {
            int g = MapData.GorgeCount;
            var field = new float[g * g];
            var outerSum = new float[g * g];
            var weightSum = new float[g * g];
            const float inner = 120f, outer = 220f, sideReach = 160f;
            for (int i = 0; i < path.Points.Count; i++)
            {
                if (factors[i] <= 0.001f)
                    continue;
                var p = path.Points[i];
                var dir = path.Points[Math.Min(i + 1, path.Points.Count - 1)] - path.Points[Math.Max(i - 1, 0)];
                float len = MathF.Max(dir.Length, 1e-4f);
                float bendStrength = Noise.SmoothStep(0.05f, 0.5f, MathF.Abs(bends[i])) * MathF.Sign(bends[i]);
                int r = (int)(outer / GorgeCell) + 1, cx = (int)(p.X / GorgeCell), cz = (int)(p.Y / GorgeCell);
                for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int gx = cx + dx, gz = cz + dz;
                    if (gx < 0 || gz < 0 || gx >= g || gz >= g)
                        continue;
                    float ox = gx * GorgeCell - p.X, oz = gz * GorgeCell - p.Y;
                    float dist = MathF.Sqrt(ox * ox + oz * oz);
                    float v = factors[i] * (1 - Noise.SmoothStep(inner, outer, dist));
                    int c = gz * g + gx;
                    if (v > field[c])
                        field[c] = v;
                    if (dist < sideReach)
                    {
                        // sideOffset * bend < 0 to strona zewnętrzna zakola (jak w CarveCell).
                        float side = (dir.X * oz - dir.Y * ox) / len;
                        float sideSign = Noise.SmoothStep(-6f, 6f, side) * 2f - 1f;
                        float w = factors[i] * MathF.Exp(-dist * dist / (70f * 70f));
                        outerSum[c] += w * -sideSign * bendStrength;
                        weightSum[c] += w;
                    }
                }
            }
            var cliff = new float[g * g];
            for (int gz = 0; gz < g; gz++)
            for (int gx = 0; gx < g; gx++)
            {
                int c = gz * g + gx;
                float outerSide = weightSum[c] > 1e-4f ? outerSum[c] / weightSum[c] : 0;
                float patches = Noise.Fbm(gx * GorgeCell / 170f, gz * GorgeCell / 170f, s + 960, 3) - 0.5f;
                cliff[c] = Clamp01(0.4f + 0.55f * outerSide + 1.3f * patches);
            }
            return (field, cliff);
        }

        static float GorgeAt(float[] field, float x, float z) => MapData.SampleGorgeGrid(field, x, z);

        static void CarveRiver(MapData map, RiverPath path, int s, float[] h, RiverCells cells)
        {
            var pts = path.Points;
            int segments = pts.Count - 1;
            float maxHalf = 0;
            foreach (float w in path.HalfWidths)
                maxHalf = MathF.Max(maxHalf, w);
            float reach = maxHalf * 1.5f + MaxValleyReachMeters + 4;
            var bends = SmoothBends(pts, path.HalfWidths, RiverShape.Curvature(pts));
            var (gorgeAt, cliffAt) = GorgeField(path, GorgeFactors(path, h), bends, s);
            // [propozycja Claude] W górach zaokrąglonych (jak Beskidy) przełom to stromy, zalesiony stok, nie skalne urwisko.
            if (map.Recipe.RoundedMountains)
                for (int c = 0; c < cliffAt.Length; c++)
                    cliffAt[c] *= 0.3f;
            // Na mapę: przełom najsilniejszej rzeki w danym miejscu (widok, las na zboczach, rumowisko).
            for (int c = 0; c < gorgeAt.Length; c++)
                if (gorgeAt[c] > map.Gorge[c])
                {
                    map.Gorge[c] = gorgeAt[c];
                    map.Cliff[c] = cliffAt[c];
                }

            // Fragmenty rzeki z prostokątami granicznymi, żeby szybko pomijać te daleko.
            const int chunk = 16;
            int chunks = (segments + chunk - 1) / chunk;
            var box = new (float minX, float minZ, float maxX, float maxZ)[chunks];
            for (int c = 0; c < chunks; c++)
            {
                float a0 = float.MaxValue, b0 = float.MaxValue, a1 = float.MinValue, b1 = float.MinValue;
                for (int i = c * chunk; i <= Math.Min(segments, (c + 1) * chunk); i++)
                {
                    a0 = MathF.Min(a0, pts[i].X);
                    a1 = MathF.Max(a1, pts[i].X);
                    b0 = MathF.Min(b0, pts[i].Y);
                    b1 = MathF.Max(b1, pts[i].Y);
                }
                box[c] = (a0, b0, a1, b1);
            }

            // Najbliższy punkt rzeki liczymy w dwóch krokach: dla kratek 8×8 m wybieramy odcinki, które mogą być
            // najbliższe dla którejkolwiek komórki kratki, a potem dla komórek sprawdzamy tylko te odcinki.
            const int block = 8;
            const float halfDiagonal = block * 0.7072f;
            int blocks = N / block;
            // Dane rzeki w zwykłych tablicach, a odcinki z gotowym wektorem i długością: pętla niżej przechodzi
            // przez miliony komórek, a w Mono (Unity) dostęp przez List i wywołania z „out” są dużo wolniejsze.
            // Rachunki są te same co w SegmentDistance, więc wynik się nie zmienia.
            var ax = new float[segments];
            var az = new float[segments];
            var vxs = new float[segments];
            var vzs = new float[segments];
            var vvs = new float[segments];
            var lens = new float[segments];
            for (int i = 0; i < segments; i++)
            {
                ax[i] = pts[i].X;
                az[i] = pts[i].Y;
                vxs[i] = pts[i + 1].X - pts[i].X;
                vzs[i] = pts[i + 1].Y - pts[i].Y;
                vvs[i] = vxs[i] * vxs[i] + vzs[i] * vzs[i];
                lens[i] = MathF.Sqrt(vvs[i]);
            }
            var levels = path.Levels.ToArray();
            var halves = path.HalfWidths.ToArray();
            var fallAt = path.FallIndices.ToArray();
            var fallHeight = path.FallHeights.ToArray();
            Parallel.For(0, blocks, bz =>
            {
                var candidates = new int[64];
                var nearDist = new float[64];
                var cellDist = new float[64];
                var cellT = new float[64];
                for (int bx = 0; bx < blocks; bx++)
                {
                    float cx = bx * block + block * 0.5f, cz = bz * block + block * 0.5f;
                    float best = float.MaxValue;
                    int count = 0;
                    for (int c = 0; c < chunks; c++)
                    {
                        var bb = box[c];
                        float m = reach + halfDiagonal;
                        if (cx < bb.minX - m || cx > bb.maxX + m || cz < bb.minZ - m || cz > bb.maxZ + m)
                            continue;
                        for (int i = c * chunk; i < Math.Min(segments, (c + 1) * chunk); i++)
                        {
                            float d = SegmentDistance(pts[i], pts[i + 1], cx, cz, out _, out _);
                            if (d > reach + halfDiagonal)
                                continue;
                            if (count == candidates.Length)
                            {
                                Array.Resize(ref candidates, count * 2);
                                Array.Resize(ref nearDist, count * 2);
                                Array.Resize(ref cellDist, count * 2);
                                Array.Resize(ref cellT, count * 2);
                            }
                            candidates[count] = i;
                            nearDist[count] = d;
                            count++;
                            best = MathF.Min(best, d);
                        }
                    }
                    if (count == 0)
                        continue;
                    // Odcinek dalej od środka kratki niż najbliższy + przekątna (+ pas uśredniania doliny) nie może
                    // mieć znaczenia dla żadnej komórki.
                    int kept = 0;
                    for (int k = 0; k < count; k++)
                        if (!(nearDist[k] > best + 2 * halfDiagonal + ValleyBlendMeters))
                            candidates[kept++] = candidates[k];
                    count = kept;

                    for (int z = bz * block; z < bz * block + block; z++)
                    for (int x = bx * block; x < bx * block + block; x++)
                    {
                        float px = x + 0.5f, pz = z + 0.5f;
                        float d = float.MaxValue, seg = 0, side = 0, bestT = 0.5f;
                        int bestI = 0;
                        for (int k = 0; k < count; k++)
                        {
                            // Jak SegmentDistance: odległość od odcinka, położenie na nim i strona.
                            int i = candidates[k];
                            float vx = vxs[i], vz = vzs[i], vv = vvs[i];
                            float t = vv > 0 ? Clamp01(((px - ax[i]) * vx + (pz - az[i]) * vz) / vv) : 0;
                            float dx = px - (ax[i] + vx * t), dz = pz - (az[i] + vz * t);
                            float di = MathF.Sqrt(dx * dx + dz * dz);
                            cellDist[k] = di;
                            cellT[k] = t;
                            if (di < d)
                            {
                                d = di;
                                seg = i + t;
                                side = vv > 0 ? (vx * dz - vz * dx) / lens[i] : 0;
                                bestI = i;
                                bestT = t;
                            }
                        }
                        if (d > reach)
                            continue;
                        // Dolina poza korytem: lustro i szerokość rzeki uśrednione po wszystkich jej odcinkach
                        // niewiele dalszych niż najbliższy (wagi maleją płynnie z odległością). Brane z samego
                        // najbliższego odcinka przeskakiwały tam, gdzie dwie pętle rzeki są tak samo daleko,
                        // i na zboczu wyrastał prosty uskok wysoki na kilka metrów.
                        float wsum = 0, valleyLevel = 0, valleyHalf = 0;
                        for (int k = 0; k < count; k++)
                        {
                            float w = Noise.SmoothStep(ValleyBlendMeters, 0, cellDist[k] - d);
                            if (w <= 0)
                                continue;
                            int i = candidates[k];
                            float t = cellT[k];
                            wsum += w;
                            // Lustro bez progów wodospadów (próg dokłada potem płynnie FallUpstream w CarveCell).
                            float level = levels[i] + (levels[i + 1] - levels[i]) * t;
                            for (int f = 0; f < fallAt.Length; f++)
                                level -= fallHeight[f] * Clamp01((fallAt[f] - (i + t)) / FallRamp);
                            valleyLevel += w * level;
                            valleyHalf += w * (halves[i] + (halves[i + 1] - halves[i]) * t);
                        }
                        valleyLevel /= wsum;
                        valleyHalf /= wsum;
                        // Najbliższy jest punkt załamania biegu (koniec odcinka, od zewnątrz zakrętu): oba sąsiednie
                        // odcinki są tak samo blisko, a strona liczona z kierunku jednego z nich bywała odwrotna.
                        // Takie komórki trafiały na drugi brzeg koryta: wąskie pasy głębokiej wody w poprzek łachy,
                        // garby skarpy i przerwy w łachach. Stronę bierzemy więc z kierunku rzeki w tym punkcie.
                        int vertex = bestT <= 0f ? bestI : bestT >= 1f ? bestI + 1 : -1;
                        if (vertex > 0 && vertex < pts.Count - 1)
                        {
                            var tangent = pts[vertex + 1] - pts[vertex - 1];
                            float cross = tangent.X * (pz - pts[vertex].Y) - tangent.Y * (px - pts[vertex].X);
                            side = cross >= 0 ? d : -d;
                        }
                        CarveCell(path, pts, segments, bends, gorgeAt, cliffAt, s, h, cells, x, z, d, seg, side, valleyLevel, valleyHalf);
                    }
                }
            });
        }

        internal static readonly float DeepWaterMeters = RiverDepthMeters(DeepWaterThreshold);   // m: od tej głębokości woda jest głęboka
        const float ValleyBlendMeters = 40f; // [propozycja Claude] pas, na którym dolina uśrednia sąsiednie odcinki rzeki
        const float FloorBlendMeters = 30f;  // [propozycja Claude] jak szybko maleje waga rzeki przy łączeniu dna dolin
        const float BankWobble = 0.3f;       // [propozycja Claude] jak mocno faluje linia brzegu (część półszerokości)

        // Odległość punktu od odcinka a–b, położenie najbliższego punktu na odcinku (0..1)
        // i odległość ze znakiem w poprzek (dodatnia po lewej stronie, patrząc od a do b).
        static float SegmentDistance(Vec2 a, Vec2 b, float px, float pz, out float t, out float side)
        {
            float vx = b.X - a.X, vy = b.Y - a.Y, vv = vx * vx + vy * vy;
            t = vv > 0 ? Clamp01(((px - a.X) * vx + (pz - a.Y) * vy) / vv) : 0;
            float dx = px - (a.X + vx * t), dz = pz - (a.Y + vy * t);
            side = vv > 0 ? (vx * dz - vy * dx) / MathF.Sqrt(vv) : 0;
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        // Zakole w każdym punkcie biegu (-1..1): z krzywizny, a potem uśrednione wzdłuż rzeki na ok. dwóch
        // szerokościach koryta. Nurt przechodzi wtedy od jednego brzegu do drugiego na kilkudziesięciu metrach,
        // jak w prawdziwej rzece. Wcześniej, gdy rzeka szybko zmieniała kierunek skrętu, nurt przeskakiwał
        // na drugi brzeg na kilku metrach i w poprzek dna zostawał wąski, głęboki rów.
        static float[] SmoothBends(List<Vec2> pts, List<float> halfWidths, float[] curvature)
        {
            int n = pts.Count;
            var raw = new float[n];
            for (int i = 0; i < n; i++)
                raw[i] = Math.Clamp(curvature[i] * halfWidths[i] * 4f, -1f, 1f);
            var sum = new float[n + 1];
            for (int i = 0; i < n; i++)
                sum[i + 1] = sum[i] + raw[i];
            var smooth = new float[n];
            for (int i = 0; i < n; i++)
            {
                int w = Math.Clamp((int)(halfWidths[i] * 2f / RiverShape.Step), 3, 12);
                int a = Math.Max(0, i - w), b = Math.Min(n - 1, i + w);
                smooth[i] = (sum[b + 1] - sum[a]) / (b - a + 1);
            }
            return smooth;
        }

        static void CarveCell(RiverPath path, List<Vec2> pts, int segments, float[] bends, float[] gorgeAt, float[] cliffAt, int s, float[] h,
                              RiverCells cells, int x, int z, float d, float fi, float sideOffset,
                              float valleyLevel, float valleyHalfWidth)
        {
            int idx = MapData.Index(x, z);
            int si = Math.Min((int)fi, segments - 1);
            float ft = fi - si;
            float bt = fi / segments;
            float halfWidth = path.HalfWidths[si] + (path.HalfWidths[si + 1] - path.HalfWidths[si]) * ft;
            float levelN = (path.Levels[si] + (path.Levels[si + 1] - path.Levels[si]) * ft) / HeightScale;
            // [decyzja gracza] Brzeg nie jest równą linią: każdy brzeg osobno ma płytkie zatoczki i cyple
            // (co ok. 10–30 m, do ok. 1/5 szerokości). Przesuwamy odległość od osi tylko przy korycie, dalej od
            // rzeki zmiana zanika, więc dolina zostaje bez zmian. [liczby: propozycja Claude]
            if (d < 2.5f * halfWidth) // dalej zmiana i tak wynosi zero (szumu nie liczymy)
            {
                float n = (Noise.Fbm((x + 0.5f) / 28f, (z + 0.5f) / 28f, s + 75, 3) - 0.5f) * 2f
                        + (Noise.Fbm((x + 0.5f) / 9f, (z + 0.5f) / 9f, s + 76, 2) - 0.5f) * 0.6f;
                float near = 1 - Noise.SmoothStep(1.2f * halfWidth, 2.5f * halfWidth, d);
                float shifted = MathF.Max(0, d - BankWobble * n * halfWidth * near);
                if (d > 1e-4f)
                    sideOffset *= shifted / d;
                d = shifted;
            }
            // Charakter brzegu liczymy w samym punkcie terenu (szum zmienia się powoli, więc przekrój doliny
            // i tak jest prawie jednolity). Brany z najbliższego punktu rzeki przeskakiwał między pętlami meandrów
            // i robił pionowe ściany.
            float gentle = BankGentleness(s, x + 0.5f, z + 0.5f);
            float gorgeHere = GorgeAt(gorgeAt, x + 0.5f, z + 0.5f);
            float cliffHere = GorgeAt(cliffAt, x + 0.5f, z + 0.5f);

            // Przy wodospadzie próg jest ostry tylko w korycie. Poziom doliny wokół liczymy z położenia względem
            // linii progu (FallUpstream), a nie z najbliższego punktu rzeki: najbliższy punkt przeskakuje między
            // pętlami rzeki nad i pod progiem i robiłby ściany.
            // valleyLevel jest już bez progów wodospadów: dokładamy je płynnie z położenia względem linii progu.
            float landLevelN = valleyLevel / HeightScale;
            for (int f = 0; f < path.FallIndices.Count; f++)
                landLevelN += path.FallHeights[f] * FallUpstream(path, f, x + 0.5f, z + 0.5f) / HeightScale;

            // [decyzja gracza] Ściana przełomu nie jest prosta i sztywna. [propozycja Claude] Jej linia ma wysunięte
            // ostrogi i wcięte zatoki (co ok. 50–120 m, do ok. 30 m w każdą stronę, i drobniej co ok. 20–40 m). Dzięki temu
            // ściana nie biegnie w stałej odległości od rzeki. Przy samej wodzie bez zmian.
            float wallD = d;
            if (gorgeHere > 0.01f && d > halfWidth)
            {
                float wob = (Noise.Fbm((x + 0.5f) / 85f, (z + 0.5f) / 85f, s + 971, 3) - 0.5f) * 2f * 30f
                          + (Noise.Fbm((x + 0.5f) / 28f, (z + 0.5f) / 28f, s + 972, 2) - 0.5f) * 2f * 9f;
                float away = Noise.SmoothStep(halfWidth, halfWidth + 25f, d);
                wallD = MathF.Max(halfWidth, d + wob * gorgeHere * away);
            }
            float floor = d < halfWidth
                ? ShapeValley(gentle, d, halfWidth, levelN, ref h[idx], 1f, gorgeHere, cliffHere)
                : ShapeValley(gentle, wallD, valleyHalfWidth, landLevelN, ref h[idx],
                              // Rzeźba działa dopiero przy stoku ponad 8 m nad doliną: niżej szumu nie liczymy.
                              MathF.Max(0, h[idx] - landLevelN) * HeightScale > 8f ? ValleyRelief(s, x + 0.5f, z + 0.5f) : 1f,
                              gorgeHere, cliffHere);
            // Najniższa wysokość lądu: średnia z rzek ważona odległością (bliższa rzeka liczy się dużo bardziej).
            // Brana z samej najbliższej rzeki przeskakiwała tam, gdzie dwie rzeki o różnym lustrze są tak samo
            // daleko, i między nimi stała prosta ściana (do ok. 10 m). Floor/FloorDist to tu suma i suma wag.
            float weight = MathF.Exp(-d / FloorBlendMeters);
            if (cells.FloorDist[idx] == float.MaxValue)
            {
                cells.FloorDist[idx] = 0;
                cells.Floor[idx] = 0;
            }
            cells.FloorDist[idx] += weight;
            cells.Floor[idx] += weight * floor;
            if (d >= halfWidth)
                return;

            // Dalej już tylko koryto (komórki doliny skończyły powyżej), więc brody, wodospady, podmyty brzeg
            // zakola i ujście liczymy dopiero tutaj.
            float bend = bends[si] + (bends[si + 1] - bends[si]) * ft;
            // Ujście dopływu (toEnd: ile metrów do końca jego biegu, za końcem ujemne). Łuk ujścia bywa ciaśniejszy
            // niż szerokość koryta: od wewnątrz najbliższy punkt rzeki przeskakuje wtedy między dwoma odcinkami,
            // a niesymetryczny profil zakola robił dwie linie nurtu i progi na dnie. Przy ujściu profil jest więc
            // symetryczny i liczony z samej odległości od rzeki (ona się nie urywa).
            float toEnd = float.MaxValue, mouthZone = 0;
            if (path.JoinsMainRiver)
            {
                float beyond = MathF.Sqrt(MathF.Max(0, d * d - sideOffset * sideOffset));
                toEnd = (segments - fi) * RiverShape.Step - beyond;
                mouthZone = 1 - Noise.SmoothStep(MouthZoneMeters, 2 * MouthZoneMeters, toEnd);
                bend *= 1 - mouthZone;
            }
            float fordWeight = 0;
            for (int k0 = 0; k0 < path.FordPositions.Count; k0++)
            {
                float k = (bt - path.FordPositions[k0]) / 0.02f;
                fordWeight = MathF.Max(fordWeight, MathF.Exp(-k * k));
            }
            bool nearFall = false;
            for (int f = 0; f < path.FallIndices.Count; f++)
                if (MathF.Abs(fi - path.FallIndices[f]) * RiverShape.Step < 70f)
                    nearFall = true;
            // [decyzja gracza] Na zewnątrz ostrego zakola koryto jest strome i głębokie (rzeka podmywa brzeg),
            // a od wewnątrz łagodne. sideOffset * bend < 0 to strona zewnętrzna.
            // Dawniej brzeg nad wodą był tu jeszcze podnoszony garbem (skarpa ok. 2,5 m), ale garb opadał dalej
            // od rzeki z powrotem i robił nienaturalne wały i rowy (decyzja gracza: usunąć), więc go nie ma.
            float cut = sideOffset * bend < 0 && !nearFall
                ? Noise.SmoothStep(0.35f, 0.8f, MathF.Abs(bend)) * (1 - fordWeight) : 0;
            // Kształt koryta zależy od zakola; kształt doliny poza nim od samego miejsca (gentle), inaczej na
            // granicy, gdzie najbliższy punkt rzeki przeskakuje między pętlami, wyrastały uskoki.
            float channelGentle = gentle * (1 - cut);

            float depth = (0.6f + 0.4f * Noise.Fbm(bt * 7, 3.1f, s + 11)) * (0.85f + 0.3f * bt);
            // Kocioł pod wodospadem: głębiej przez ok. 30 m poniżej progu.
            foreach (int fall in path.FallIndices)
            {
                float below = (fi - fall) * RiverShape.Step;
                if (below > -4f && below < 40f)
                    depth *= 1 + 1.2f * MathF.Exp(-(below - 10f) * (below - 10f) / 200f);
            }
            float across = (MathF.Abs(sideOffset) + (d - MathF.Abs(sideOffset)) * mouthZone) * MathF.Sign(sideOffset) / halfWidth;
            float profile = RiverShape.CrossProfile(channelGentle, Math.Clamp(across, -1f, 1f), bend);
            depth *= profile;
            // Bród: płaskie, płytkie dno (ok. 1 m wody) na prawie całej szerokości, przy brzegach jak wszędzie.
            // Wcześniej mnożyliśmy całą głębokość przez 0,2 i prawie cały bród miał po 20–40 cm wody:
            // piana przy brzegu wychodziła wtedy na środek rzeki, a brzeg był poszarpany.
            float fordBed = FordDepth * MathF.Pow(profile, 0.35f);
            depth += (MathF.Min(depth, fordBed) - depth) * fordWeight;
            // Ujście: dopływ kończy się w nurcie rzeki, do której wpada. Na ostatnich ok. 2 szerokościach jego nurt
            // płynnie się spłyca, a za ostatnim punktem znika, i zostaje dno tamtej rzeki (głębokości łączy max).
            // Wcześniej za końcem dopływu liczyła się głębokość jak w jego nurcie (odległość w poprzek ≈ 0),
            // aż do promienia koryta, i na styku było urwane, ciemne „wgłębienie”.
            if (path.JoinsMainRiver)
            {
                depth *= Noise.SmoothStep(0, MouthFadeWidths * halfWidth, toEnd);
                // Za końcem dopływu woda jest tylko tam, gdzie płynie tamta rzeka (nie wystaje za jej brzeg).
                if (toEnd <= 0 && !cells.IsRiver[idx])
                    return;
            }

            // Łacha i wyspa: suche miejsca w korycie (nie przy brodach i wodospadach).
            byte feature = 0;
            float shoal = 0;
            float dry = nearFall ? 0 : DryFeature(path, s, x + 0.5f, z + 0.5f, fi, sideOffset / halfWidth, halfWidth, bend,
                                                  fordWeight, out feature, out shoal);
            // Przy łasze i wyspie dno łagodnie wychodzi do góry: bez pionowej ściany wody wokół suchego miejsca.
            depth *= 1 - 0.9f * shoal;
            if (dry > 0)
            {
                // Inna rzeka mogła już tu płynąć: wtedy zostaje woda.
                if (!cells.IsRiver[idx])
                {
                    cells.Dry[idx] = dry;
                    cells.Feature[idx] = feature;
                    cells.Level[idx] = levelN;
                }
                return;
            }
            cells.Feature[idx] = 0;
            // Gdzie koryta się nakładają, lustro zostaje z rzeki, która była tu pierwsza (poziomy w miejscu styku
            // są już wyrównane, AlignToEarlierRivers), a głębokość z głębszej. Inaczej lustro byłoby mozaiką z dwóch rzek.
            if (!cells.IsRiver[idx])
            {
                cells.Depth[idx] = depth;
                cells.Level[idx] = levelN;
            }
            else if (depth > cells.Depth[idx])
                cells.Depth[idx] = depth;
            cells.IsRiver[idx] = true;
        }

        // Strefa ujścia (m przed końcem dopływu): pełna do tej odległości, zanika do dwa razy dalszej. Ujście pod
        // ostrym kątem sprawia, że dopływ płynie w korycie tamtej rzeki przez kilkadziesiąt metrów. [propozycja Claude]
        const float MouthZoneMeters = 40f;
        const float MouthFadeWidths = 1.8f; // na ilu połowach szerokości dopływ spłyca się przed końcem [propozycja Claude]

        // [decyzja gracza] Wysokość suchego miejsca nad lustrem (m) albo 0, gdy tu jest woda.
        //  - Łacha żwirowa: od wewnątrz ostrego zakola płycizna wychodzi nad wodę (pas do ok. 45% szerokości koryta).
        //  - Wyspa z wierzbami: na szerokich, prostych odcinkach, wydłużona, w środku koryta, ok. 30–80 m długa.
        // across: położenie w poprzek koryta (-1..1), bend: zakole (-1..1, znak mówi, po której stronie jest środek łuku).
        static float DryFeature(RiverPath path, int s, float x, float z, float fi, float across, float halfWidth, float bend,
                                float fordWeight, out byte feature, out float shoal)
        {
            feature = 0;
            shoal = 0;
            int salt = s + path.Points.Count * 7;
            float open = 1 - fordWeight;

            float bar = Noise.SmoothStep(0.45f, 0.85f, MathF.Abs(bend)) * open;
            if (bar > 0 && across * bend > 0)
            {
                float edge = 1 - 0.45f * bar + (Noise.Fbm(x / 9f, z / 9f, salt + 1, 2) - 0.5f) * 0.12f;
                float a = MathF.Abs(across);
                shoal = bar * (1 - Noise.SmoothStep(0, 0.3f, edge - a));
                if (a > edge)
                {
                    feature = 1;
                    return 0.1f + 0.35f * Noise.SmoothStep(edge, 1f, a);
                }
            }

            float along = fi * RiverShape.Step;
            float wide = Noise.SmoothStep(10.5f, 13f, halfWidth) * (1 - Noise.SmoothStep(0.15f, 0.3f, MathF.Abs(bend))) * open;
            if (wide > 0)
            {
                // Rzadko (pojedyncze wyspy co kilkaset metrów), z zaokrąglonymi końcami: bez drobnych wysepek z 1–2 drzew.
                float islandNoise = Noise.Fbm(along / 70f, 4.7f, salt + 2, 2);
                float envelope = Noise.SmoothStep(0.74f, 0.8f, islandNoise) * wide;
                float center = (Noise.Fbm(along / 80f, 7.7f, salt + 3, 2) - 0.5f) * 0.3f;
                float half = 0.32f * MathF.Pow(envelope, 0.35f);
                float off = MathF.Abs(across - center);
                // Płycizna wokół wyspy: ok. 1/3 szerokości połowy koryta, a przed jej zaokrąglonymi końcami dłuższa
                // i łagodna (szersze progi szumu niż sama wyspa). Inaczej dno za końcem wyspy urywało się o ok. 2 m.
                float soft = Noise.SmoothStep(0.6f, 0.8f, islandNoise) * wide;
                float around = soft * (1 - Noise.SmoothStep(0, 0.35f + 0.3f * (1 - envelope), off - half));
                shoal = MathF.Max(shoal, around);
                // Wyspa tylko tam, gdzie szum w pobliżu (±30 m wzdłuż rzeki) wyraźnie przekracza próg. Gdy ledwo
                // go muska, powstawał skrawek lądu 1×3 m z drzewem w środku nurtu.
                if (envelope > 0.2f && off < half && IslandPeak(along, salt) > 0.79f)
                {
                    feature = 2;
                    float q = off / half;
                    return 0.1f + 1.1f * (1 - q * q) * envelope;
                }
            }
            return 0;
        }

        // Największa wartość szumu wysp w promieniu 30 m wzdłuż rzeki.
        static float IslandPeak(float along, int salt)
        {
            float peak = 0;
            for (int k = -6; k <= 6; k++)
                peak = MathF.Max(peak, Noise.Fbm((along + k * 5f) / 70f, 4.7f, salt + 2, 2));
            return peak;
        }

        // Łachy dostają ziemię żwirową i nie mają drzew, wyspy porastają wierzby (łęg).
        static void ApplyRiverFeatures(MapData map, RiverCells cells)
        {
            int s = map.NoiseSeed;
            for (int i = 0; i < cells.Feature.Length; i++)
            {
                if (cells.Feature[i] == 1)
                {
                    map.Ground[i] = GroundKind.Gravel;
                    map.Forest[i] = 0;
                }
                else if (cells.Feature[i] == 2)
                {
                    map.Ground[i] = GroundKind.WetMeadow;
                    int x = i % N, z = i / N;
                    map.Forest[i] = cells.Dry[i] > 0.55f && Noise.Fbm(x / 7f, z / 7f, s + 951, 2) > 0.4f ? (byte)2 : (byte)0;
                }
            }
        }

        // --- Kształt doliny rzecznej (wspólny dla mapy i okolicy za brzegiem) ------------------

        // [propozycja Claude] Brzegi zmieniają się wzdłuż rzeki:
        //   0 = stromo: wąska dolina, ląd tuż nad wodą opada szybko,
        //   1 = łagodnie: szeroka dolina z płaskimi łąkami nad wodą i płytkim, długim zejściem do wody.
        // Szum jest liczony od pozycji na mapie, więc ten sam brzeg ma ten sam charakter także w okolicy.
        const float MaxFlatMeters = 70f;     // płaska łąka nad wodą w najłagodniejszych miejscach
        const float MaxExtraFalloff = 200f;  // o ile szersze są zbocza doliny w najłagodniejszych miejscach
        const float MaxBeachMeters = 30f;    // długość łagodnego zejścia do wody
        const float MaxValleySlope = 0.55f;  // m na m (ok. 30°): najbardziej strome zbocze doliny rzecznej
        internal const float MaxValleyReachMeters = MaxFlatMeters + ValleyFalloffMeters + MaxExtraFalloff;

        internal static float BankGentleness(int s, float x, float z) =>
            Noise.SmoothStep(0.3f, 0.7f, Noise.Fbm(x / 700f, z / 700f, s + 21)); // zmienia się powoli, bez nagłych ścian

        // Obniża teren wokół rzeki (h względne) do jej lustra (levelN) i zwraca najniższą wysokość lądu w tym miejscu:
        // tuż przy wodzie ląd jest tylko trochę nad lustrem, a dalej wraca do zwykłego minimum. Rzeka wyżej w biegu
        // (wyższe lustro) podnosi dno doliny, żeby nie płynęła po nasypie ponad okolicznymi łąkami.
        // [propozycja Claude] Rzeźba zbocza doliny: gdzie wartość > 1, stok trzyma się wyżej (żebro), gdzie < 1,
        // schodzi niżej (żleb). Plamy co ok. 40 m. Bez tego dolina ścinała górę w gładką, płaską ścianę.
        internal static float ValleyRelief(int s, float x, float z) =>
            MathF.Pow(2f, (Noise.Fbm(x / 40f, z / 40f, s + 69, 3) - 0.5f) * 2.4f);

        // [decyzja gracza] Przełom: tam, gdzie rzeka przecina pasmo gór, dolina jest węższa i głębsza, ze stromymi,
        // skalnymi ścianami w kolorze skały gór. [propozycja Claude, przyjęta przez gracza] Tylko tam, gdzie rzeka sama
        // przecina góry (więc nie na każdej mapie), a strome ściany tylko w górach: na lądzie obowiązuje zasada
        // „bez pionowych ścian”. [liczby: propozycja Claude] W górach (płynnie od ok. 40 m do ok. 75 m wysokości terenu) dolina
        // traci płaskie łąki i długie zejście do wody, a jej zbocza mogą mieć do ok. 1,7 m na m (ok. 60°); skałę
        // na takich ścianach rysuje widok (stromo = skała).
        const float GorgeSlope = 1.7f;
        const float GorgeGentleSlope = 0.85f;

        internal static float ShapeValley(float gentle, float d, float halfWidth, float levelN, ref float h, float relief = 1f,
                                          float gorgeAt = 0f, float cliff = 1f)
        {
            float gorge = gorgeAt * Noise.SmoothStep(MountainN - 0.25f, MountainN + 0.05f, h);
            float flat = MaxFlatMeters * gentle * (1 - gorge);
            float falloff = ValleyFalloffMeters * (1 - 0.75f * gorge) + MaxExtraFalloff * gentle * (1 - gorge);
            // Zbocze doliny nie bywa bardziej strome niż ok. MaxValleySlope: gdy teren jest wysoko nad rzeką
            // (np. góra), zbocze robi się szersze zamiast urwiska (SmoothStep jest w środku 1,5 raza bardziej
            // stromy niż średnio). Najwyżej do pełnego zasięgu doliny. W przełomie ściany mogą być strome.
            float dropMeters = MathF.Max(0, h - levelN) * HeightScale;
            // Stromizna ściany zmienia się wzdłuż przełomu (cliff): urwisko do GorgeSlope, łagodniejszy, zalesiony stok
            // ok. 0,85 m na m (ok. 40°).
            float wallSlope = GorgeGentleSlope + (GorgeSlope - GorgeGentleSlope) * cliff;
            float maxSlope = MaxValleySlope + (wallSlope - MaxValleySlope) * gorge;
            falloff = MathF.Min(MathF.Max(falloff, 1.5f * dropMeters / maxSlope), ValleyFalloffMeters + MaxExtraFalloff);
            float valley = Noise.SmoothStep(halfWidth + flat, halfWidth + flat + falloff, d);
            // Rzeźba tylko tam, gdzie dolina wcina się wysoko w teren (stok góry): łąki i płaskie brzegi bez zmian.
            // W przełomie bez rzeźby: ściana i tak jest stroma, a żebra robiłyby z niej uskoki.
            // Na łagodniejszych odcinkach przełomu rzeźba wraca: żleby (zielone rynny) i żebra między nimi.
            // [decyzja gracza: bez prostych, sztywnych ścian] Na urwisku zostaje ok. 40% rzeźby: płytkie żleby i żebra.
            relief += (1f - relief) * gorge * Noise.SmoothStep(0.25f, 0.6f, cliff) * 0.6f;
            if (relief != 1f)
                valley = MathF.Pow(valley, 1 + (relief - 1) * Noise.SmoothStep(8f, 25f, dropMeters));
            h = MathF.Min(h, levelN + (h + 0.02f - levelN) * valley);

            float beach = 3f + MaxBeachMeters * gentle * (1 - gorge);
            if (d < halfWidth + beach)
                return levelN + (BankMinN - WaterLevelN) + (LandMinN - BankMinN) * Noise.SmoothStep(halfWidth, halfWidth + beach, d);
            return LandMinN + (levelN - WaterLevelN) * (1 - Noise.SmoothStep(halfWidth + beach, halfWidth + flat + falloff, d));
        }

        // Jak głęboko jest w danym miejscu koryta (0 przy brzegu, 1 w nurcie). Łagodne brzegi mają długą płyciznę.
        internal static float BankProfile(float gentle, float d, float halfWidth) =>
            MathF.Pow(1 - d / halfWidth, 1 + 1.5f * gentle);

        // --- 4. Rodzaj terenu ------------------------------------------------------------------

        // Głęboka woda zaczyna się od tej względnej głębokości. Płytsza woda to płycizna lub bród.
        const float DeepWaterThreshold = 0.3f;
        const float FordDepth = 0.24f; // względna głębokość dna w brodzie (poniżej DeepWaterThreshold, więc da się przejść)

        static void ClassifyTerrain(TerrainType[] types, float[] h, float[] riverDepth, bool[] isRiver, int s, bool rounded)
        {
            Parallel.For(0, N, z =>
            {
                for (int x = 0; x < N; x++)
                {
                    int i = MapData.Index(x, z);
                    if (isRiver[i])
                        types[i] = riverDepth[i] > DeepWaterThreshold ? TerrainType.DeepWater : TerrainType.ShallowWater;
                    else
                        types[i] = ClassifyLand(h[i], s, (x + 0.5f) / N, (z + 0.5f) / N, rounded);
                }
            });
        }

        // Granica skał (i śniegu) nie leży na jednej poziomicy: zmienia się z miejscem o kilka metrów (co ok. 100 m).
        // Przy stałym progu długie, równe zbocze dawało granicę skał prostą jak od linijki. [propozycja Claude]
        // Góry zaokrąglone (jak Beskidy) prawie bez śniegu: szczyt ze śniegiem dopiero od ok. 130 m, czyli rzadko
        // [propozycja Claude]. Nadal są to góry: nie da się po nich chodzić ani budować.
        internal static TerrainType ClassifyLand(float hN, int s, float u, float v, bool rounded)
        {
            // +0,008 (ok. 1 m): wahania progu nie powiększają gór (na wklęsłym podnóżu niższy próg zyskuje więcej niż wyższy traci).
            // Szum liczymy tylko blisko progów (wahania sięgają najwyżej ok. 0,12): dalej wynik i tak ten sam.
            float peakN = rounded ? RoundedPeakN : PeakN;
            bool nearEdge = MathF.Abs(hN - MountainN) < 0.13f || MathF.Abs(hN - peakN) < 0.13f;
            float jitter = nearEdge ? (Noise.Fbm(u * 20f, v * 20f, s + 67, 3) - 0.5f) * 0.22f + 0.008f : 0f;
            return hN > peakN + jitter ? TerrainType.Peak
                : hN > MountainN + jitter ? TerrainType.Mountain
                : hN > HillN ? TerrainType.Hill
                : TerrainType.Meadow;
        }

        internal static bool IsWater(TerrainType t) => t == TerrainType.DeepWater || t == TerrainType.ShallowWater;

        // --- 5. Las ----------------------------------------------------------------------------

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
            // [decyzja gracza] Góry zaokrąglone (jak Beskidy): las iglasty prawie po sam wierzchołek, z polanami;
            // na wierzchołkach (powyżej ok. 96 m) hale z pojedynczymi kępami drzew [progi: propozycja Claude].
            // Także wysokie wzgórza u ich stóp porasta las, a nie hala.
            if (p.RoundedMountains && (t == TerrainType.Mountain || t == TerrainType.Peak || hN > Ground.HighN))
            {
                // [decyzja gracza] Nierówna górna granica lasu: las wchodzi na halę językami (ok. 100 m), a pod halą
                // rzednie stopniowo (pas ok. 5 m wysokości). [liczby: propozycja Claude]
                float tongues = (Noise.Fbm(u * N / 90f, v * N / 90f, s + 131, 3) - 0.5f) * 0.09f;
                if (hN + tongues > RoundedMeadowN - 0.02f)
                    return f > p.ForestThreshold + 0.1f ? (byte)1 : (byte)0;
                if (hN + tongues > RoundedMeadowN - 0.06f)
                    return f > p.ForestThreshold - 0.26f ? (byte)1 : (byte)0;
                return f > p.ForestThreshold - 0.2f ? (byte)2 : f > p.ForestThreshold - 0.26f ? (byte)1 : (byte)0;
            }
            if ((t == TerrainType.Meadow || t == TerrainType.Hill) && f > p.ForestThreshold)
                return f > p.ForestThreshold + 0.06f ? (byte)2 : (byte)1;
            if (t == TerrainType.Mountain && f > p.ForestThreshold + 0.04f && hN < 0.66f)
                return 1; // rzadkie drzewa u stóp gór
            return 0;
        }

        static void PlaceTrees(MapData map, MapRandom r)
        {
            // Las dzielimy na kwadraty 4×4 m. W każdym może stać jedno drzewo w losowym miejscu.
            // [decyzja gracza 2026-12-13] Las rzadszy (nowe modele drzew mają szersze korony): mniej drzew
            // i żadne nie stoi tuż przy drugim. [liczby: propozycja Claude] gęsty las ok. 0,5 zamiast 0,8 drzewa
            // na kwadrat, skraj 0,2 zamiast 0,3, a od najbliższego drzewa lasu co najmniej MinTreeGap.
            // Los zużywany tak samo jak wcześniej, więc reszta mapy (polany, kamienie, krzaki) się nie zmienia.
            const int block = 4;
            const float MinTreeGap = 3.5f;
            const int bn = N / block;
            var placedX = new float[bn * bn];
            var placedZ = new float[bn * bn];
            Array.Fill(placedX, float.NaN);
            for (int bz = 0; bz < bn; bz++)
            for (int bx = 0; bx < bn; bx++)
            {
                float x = bx * block + r.NextFloat() * block;
                float z = bz * block + r.NextFloat() * block;
                float chance = r.NextFloat();
                float size = r.Range(0.85f, 1.15f); // resztę wielkości dokłada miejsce (Woodland.ShapeTrees)
                // Sąsiednie kwadraty już rozpatrzone (lewy i trzy w rzędzie wyżej): czy stoi tam drzewo za blisko.
                bool crowded = false;
                for (int dz = -1; dz <= 0 && !crowded; dz++)
                for (int dx = -1; dx <= 1 && !crowded; dx++)
                {
                    if (dz == 0 && dx >= 0)
                        continue;
                    int nx = bx + dx, nz = bz + dz;
                    if (nx < 0 || nx >= bn || nz < 0)
                        continue;
                    float ox = placedX[nz * bn + nx], oz = placedZ[nz * bn + nx];
                    crowded = !float.IsNaN(ox) && (ox - x) * (ox - x) + (oz - z) * (oz - z) < MinTreeGap * MinTreeGap;
                }
                if (crowded)
                    continue;

                // Zaokrąglenie float może dać dokładnie N na ostatnim kwadracie: trzymamy się w mapie.
                int i = MapData.Index(Math.Min((int)x, N - 1), Math.Min((int)z, N - 1));
                byte f = map.Forest[i];
                // [decyzja gracza] Las nie jest równo rozsypany: skupiska i prześwity (co ok. 30 m), a płaty
                // starszych, większych i młodszych, mniejszych drzew (co ok. 100 m). [liczby: propozycja Claude]
                float clusters = Math.Clamp(0.9f + 1.1f * (Noise.Fbm(x / 30f, z / 30f, map.NoiseSeed + 161, 2) - 0.5f) * 2f, 0.2f, 1.25f);
                size *= 0.8f + 0.45f * Noise.Fbm(x / 110f, z / 110f, map.NoiseSeed + 162, 2);
                if (f == 0 || chance > (f == 2 ? 0.5f : 0.2f) * clusters)
                    continue;
                var t = map.Types[i];
                if (t == TerrainType.Peak || IsWater(t) || map.StillWater[i] > 0.08f)
                    continue;
                // W olsie olchy; na bagnie kępy olch i wierzb (łęg) na przemian.
                var kind = map.Wetland[i] == WetlandKind.AlderCarr ? TreeKind.Alder
                    : map.Wetland[i] == WetlandKind.Swamp && Noise.Fbm(x / 40f, z / 40f, map.NoiseSeed + 925, 2) > 0.5f ? TreeKind.Alder
                    : ChooseTreeKind(map.NoiseSeed, x, z, map.Heights[i], t, map.Ground[i]);
                // [decyzja gracza] Brzozy: na skraju lasu (płatami, z liściastymi i iglastymi), pojedynczo w głębi.
                // Los z hasha pozycji, a nie z r: reszta lasu zostaje taka sama jak bez brzóz.
                if (kind == TreeKind.Deciduous || (kind == TreeKind.Conifer && f == 1))
                {
                    float roll = (Noise.Hash(map.NoiseSeed + 977, (int)(x * 8), (int)(z * 8)) & 0xFFFFFF) / 16777216f;
                    float patch = Noise.Fbm(x / 90f, z / 90f, map.NoiseSeed + 978, 2);
                    if (roll < (f == 1 ? 0.15f + 0.6f * patch : 0.03f))
                        kind = TreeKind.Birch;
                }
                if (kind == TreeKind.Deciduous)
                    kind = ChooseBroadleaf(map, x, z, f);
                placedX[bz * bn + bx] = x;
                placedZ[bz * bn + bx] = z;
                map.Trees.Add(new TreeData { X = x, Z = z, Size = size, Kind = kind });
            }
        }

        // [decyzja gracza 2026-12-13] Gatunek w lesie liściastym: dąb (Deciduous), buk, jesion albo klon.
        // [propozycja Claude] Los z hasha pozycji, a nie z r: reszta lasu (miejsca, wielkości) zostaje taka sama.
        //   - buk: płatami po ok. 150–250 m (buczyny) na zboczach wzgórz i nisko w górach, w płacie prawie sam buk;
        //   - jesion: w wilgotnych dolinach, gdzie w promieniu ok. 25 m jest mokra łąka, mokradło albo woda stojąca;
        //     poza tym pojedynczo nisko w dolinach;
        //   - klon: pojedynczo i w małych grupkach (płatki ok. 25 m), częściej na skraju lasu;
        //   - reszta to dąb.
        static TreeKind ChooseBroadleaf(MapData map, float x, float z, byte forest)
        {
            int s = map.NoiseSeed;
            int cx = Math.Min((int)x, N - 1), cz = Math.Min((int)z, N - 1);
            float height = map.Heights[MapData.Index(cx, cz)];
            uint hash = Noise.Hash(s + 991, (int)(x * 8), (int)(z * 8));
            float roll = (hash & 0xFFFF) / 65536f, roll2 = (hash >> 16) / 65536f;

            // Jesion: wilgoć w pobliżu.
            bool wet = false;
            for (int k = 0; k < 8 && !wet; k++)
            {
                float a = k * MathF.PI / 4f;
                int px = Math.Clamp((int)(x + MathF.Cos(a) * 25f), 0, N - 1), pz = Math.Clamp((int)(z + MathF.Sin(a) * 25f), 0, N - 1);
                int j = MapData.Index(px, pz);
                wet = map.Ground[j] == GroundKind.WetMeadow || map.Wetland[j] != WetlandKind.None || map.StillWater[j] > 0
                      || IsWater(map.Types[j]);
            }
            float lowland = 1 - Noise.SmoothStep(HillMeters - 14f, HillMeters - 2f, height);
            if (roll < (wet ? 0.55f : 0.08f * lowland))
                return TreeKind.Ash;

            // Buk: płaty na zboczach wzgórz i nisko w górach.
            float upland = Noise.SmoothStep(HillMeters - 8f, HillMeters + 6f, height);
            float beechPatch = Noise.Fbm(x / 200f, z / 200f, s + 992, 3);
            if (upland > 0 && roll2 < upland * Noise.SmoothStep(0.5f, 0.58f, beechPatch) * 0.9f)
                return TreeKind.Beech;

            // Klon: pojedynczo i w małych grupkach.
            float mapleClump = Noise.Fbm(x / 25f, z / 25f, s + 993, 2);
            float maple = (mapleClump > 0.6f ? 0.45f : 0.07f) * (forest == 1 ? 1.5f : 1f);
            if (roll2 > 1 - maple)
                return TreeKind.Maple;
            return TreeKind.Deciduous;
        }

        // Rodzaj drzewa: na mokrej łące łęg (wierzby, olchy), w dolinach przeważają liściaste, wyżej iglaste.
        // Drzewostany tworzą płaty po kilkaset metrów (szum), więc lasy są mieszane, ale nie „pstrokate”.
        internal static TreeKind ChooseTreeKind(int s, float x, float z, float heightMeters, TerrainType t, GroundKind ground)
        {
            if (ground == GroundKind.WetMeadow)
                return TreeKind.Riparian;
            float stands = Noise.Fbm(x / 260f, z / 260f, s + 150, 3);
            float k = stands + (heightMeters - 30f) / 70f;
            if (t == TerrainType.Mountain)
                k += 0.3f;
            return k > 0.62f ? TreeKind.Conifer : TreeKind.Deciduous;
        }

        // --- 6. Rodzaj ziemi --------------------------------------------------------------------

        // Rodzaj ziemi w każdej komórce (Ground.cs) i las przycięty do ziemi, na której rośnie.
        static float[] BuildGround(MapData map, bool[] isRiver)
        {
            var water = WaterDistance(isRiver);
            const int wc = WaterCell, wn = N / WaterCell;
            int s = map.NoiseSeed;
            Parallel.For(0, N, z =>
            {
                for (int x = 0; x < N; x++)
                {
                    int i = MapData.Index(x, z);
                    float slope = SlopeAt(map.Heights, x, z);
                    // Odległość od wody płynnie między środkami kratek.
                    float fx = (x + 0.5f) / wc - 0.5f, fz = (z + 0.5f) / wc - 0.5f;
                    int x0 = Math.Clamp((int)MathF.Floor(fx), 0, wn - 2), z0 = Math.Clamp((int)MathF.Floor(fz), 0, wn - 2);
                    float tx = Clamp01(fx - x0), tz = Clamp01(fz - z0);
                    float a = water[z0 * wn + x0] + (water[z0 * wn + x0 + 1] - water[z0 * wn + x0]) * tx;
                    float b = water[(z0 + 1) * wn + x0] + (water[(z0 + 1) * wn + x0 + 1] - water[(z0 + 1) * wn + x0]) * tx;
                    float distance = a + (b - a) * tz;
                    var g = Ground.Classify(s, x + 0.5f, z + 0.5f, map.Types[i], map.Heights[i], slope, distance, map.Recipe.RoundedMountains);
                    map.Ground[i] = g;
                    map.Forest[i] = Ground.LimitForest(g, map.Forest[i], s, x + 0.5f, z + 0.5f);
                }
            });
            return water;
        }

        const int WaterCell = 4; // m, kratka liczenia odległości od wody

        // Odległość od najbliższej wody (m) na kratkach 4×4 m, liczona dwoma przejściami (metoda „chamfer”),
        // najwyżej Ground.WaterReach.
        static float[] WaterDistance(bool[] isRiver)
        {
            const int wc = WaterCell, wn = N / WaterCell;
            var d = new float[wn * wn];
            Array.Fill(d, Ground.WaterReach);
            Parallel.For(0, wn, cz =>
            {
                for (int cx = 0; cx < wn; cx++)
                {
                    for (int z = 0; z < wc; z++)
                    for (int x = 0; x < wc; x++)
                        if (isRiver[MapData.Index(cx * wc + x, cz * wc + z)])
                        {
                            d[cz * wn + cx] = 0;
                            z = wc;
                            break;
                        }
                }
            });
            const float straight = wc, diagonal = wc * 1.4142f;
            for (int z = 0; z < wn; z++)
            for (int x = 0; x < wn; x++)
            {
                int i = z * wn + x;
                float v = d[i];
                if (x > 0) v = MathF.Min(v, d[i - 1] + straight);
                if (z > 0)
                {
                    v = MathF.Min(v, d[i - wn] + straight);
                    if (x > 0) v = MathF.Min(v, d[i - wn - 1] + diagonal);
                    if (x < wn - 1) v = MathF.Min(v, d[i - wn + 1] + diagonal);
                }
                d[i] = v;
            }
            for (int z = wn - 1; z >= 0; z--)
            for (int x = wn - 1; x >= 0; x--)
            {
                int i = z * wn + x;
                float v = d[i];
                if (x < wn - 1) v = MathF.Min(v, d[i + 1] + straight);
                if (z < wn - 1)
                {
                    v = MathF.Min(v, d[i + wn] + straight);
                    if (x < wn - 1) v = MathF.Min(v, d[i + wn + 1] + diagonal);
                    if (x > 0) v = MathF.Min(v, d[i + wn - 1] + diagonal);
                }
                d[i] = v;
            }
            return d;
        }

        // Nachylenie terenu (m na m) w komórce mapy.
        internal static float SlopeAt(float[] heights, int x, int z)
        {
            int x0 = Math.Max(0, x - 1), x1 = Math.Min(N - 1, x + 1);
            int z0 = Math.Max(0, z - 1), z1 = Math.Min(N - 1, z + 1);
            float dx = (heights[MapData.Index(x1, z)] - heights[MapData.Index(x0, z)]) / (x1 - x0);
            float dz = (heights[MapData.Index(x, z1)] - heights[MapData.Index(x, z0)]) / (z1 - z0);
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        // --- Wysokość w metrach ----------------------------------------------------------------

        static void ConvertToMeters(MapData map, float[] h, RiverCells rivers)
        {
            map.WaterLevel = WaterLevelN * HeightScale;
            float maxHeight = 0;
            for (int i = 0; i < h.Length; i++)
            {
                float meters;
                if (rivers.IsRiver[i])
                {
                    float depth = RiverDepthMeters(rivers.Depth[i]);
                    map.WaterDepth[i] = depth;
                    meters = rivers.Level[i] * HeightScale - depth;
                }
                else if (rivers.Feature[i] != 0)
                    meters = rivers.Level[i] * HeightScale + rivers.Dry[i];
                else
                {
                    float wsum = rivers.FloorDist[i];
                    float floor = wsum != float.MaxValue && wsum > 0 ? rivers.Floor[i] / wsum : LandMinN;
                    meters = MathF.Max(h[i], floor) * HeightScale;
                }
                map.Heights[i] = meters;
                if (meters > maxHeight)
                    maxHeight = meters;
            }
            map.MaxHeight = maxHeight;
        }

        // Głębokość wody w metrach ze względnej głębokości koryta (0..1). Przy brzegu ok. 0,2 m.
        internal static float RiverDepthMeters(float relativeDepth) => 0.2f + relativeDepth * 3.5f;

        static float Clamp01(float t) => t < 0 ? 0 : t > 1 ? 1 : t;
        static int ClampCell(float meters) => Math.Clamp((int)MathF.Floor(meters), 0, N - 1);
    }
}

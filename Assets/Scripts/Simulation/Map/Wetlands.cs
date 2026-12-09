// Mokradła (decyzja gracza): starorzecza i olsy. Na razie tylko wygląd: woda i drzewa.
// Da się po nich chodzić i budować jak wszędzie, nie zmieniają kosztów ruchu (rodzaj terenu zostaje łąką).
//
//   - Starorzecze: dawne zakole odcięte od rzeki. Oczko ciemnej, stojącej wody o losowym kształcie (półksiężyc,
//     S, prosty pas, łańcuch oczek, czasem wysepka; decyzja gracza: różne kształty), obok rzeki w płaskim, szerokim odcinku doliny. Po brzegach wierzby i olchy (jak łęg).
//     Gdy na mapie nie ma płaskiego odcinka rzeki, starorzecza nie ma.
//   - Ols: wydłużony, nieregularny płat od kilkudziesięciu do ponad stu metrów w wilgotnym, płaskim miejscu doliny (przy rzece albo na
//     skraju lasu). Gęste olchy, a między nimi nieregularne płaty płytkiej, ciemnej wody. Na skraju ols
//     przechodzi w zwykły las albo łęg.
// [propozycja Claude] W każdej grze 0–3 starorzeczy i 0–3 olsów, losowane niezależnie.
//
//
// Jeziora i stawy (decyzja gracza), też tylko wygląd: woda i drzewa, nie są przeszkodą.
//   - Jezioro w dolinie: od kilkuset metrów do ok. pół kilometra, w szerokiej, płaskiej dolinie, przytulone do rzeki
//     (rzeka do niego wpływa). Łagodne brzegi, wokół łąka i łęg (wierzby, olchy). Woda spokojna, bez nurtu.
//   - Jezioro osobne: w zagłębieniu terenu z dala od rzeki, ok. 120–340 m, wydłużone, czasem wygięte, z zatokami. Też łagodne brzegi i łęg albo las wokół.
//   - Mały staw: kilkadziesiąt metrów, w zagłębieniu na łące albo w lesie. Woda spokojna i ciemna, po brzegach drzewa.
// [propozycja Claude] W każdej grze 0–2 jeziora (losowo przy rzece albo osobno) i 0–4 stawy, niezależnie od mokradeł.
//
// Biom bagien (decyzja gracza): cały obszar, który jest bagnem, a nie pojedyncza plama.
//   [propozycja Claude] 0–1 na mapę (mniej więcej w co drugiej grze), 300–600 m, wydłużony, z poszarpaną granicą,
//   w niskim, płaskim miejscu (szeroka dolina przy rzece albo rozległe zagłębienie). W środku gęsta mozaika oczek
//   i rozlewisk ciemnej wody różnej wielkości, między nimi kępy olch i wierzb; podłoże jak mokra łąka. Na skraju
//   bagno łagodnie przechodzi w mokrą łąkę, łęg albo las. Tylko wygląd, jak reszta mokradeł.
//
// Woda stojąca jest osobną warstwą (MapData.StillWater): dno lekko obniżamy, a lustro jest płaskie.
using System;
using System.Collections.Generic;
using Osada.Simulation.Core;

namespace Osada.Simulation.Map
{
    public enum WetlandKind : byte
    {
        None,
        Oxbow,     // starorzecze
        AlderCarr, // ols
        Lake,      // jezioro w dolinie
        Pond,      // mały staw (oczko)
        Swamp      // biom bagien: duży obszar mozaiki wody i kęp drzew
    }

    public struct WetlandData
    {
        public WetlandKind Kind;
        public float X, Z, Radius;   // m
    }

    internal static class Wetlands
    {
        const int N = MapData.Resolution;
        const float EdgeMargin = 200f;        // m od brzegu mapy

        public static void Build(MapData map, float[] waterDistance, int waterCell, MapRandom r)
        {
            int oxbows = r.Next(4), carrs = r.Next(4);
            for (int k = 0; k < oxbows; k++)
                for (int attempt = 0; attempt < 60; attempt++)
                    if (TryOxbow(map, r))
                        break;
            // [decyzja gracza] Olsy nie tylko przy rzece: co drugi szukamy z dala od niej (w zagłębieniu
            // na łące albo na skraju lasu).
            for (int k = 0; k < carrs; k++)
                for (int attempt = 0; attempt < 200; attempt++)
                    if (TryCarr(map, waterDistance, waterCell, r, awayFromRiver: k % 2 == 1))
                        break;
        }

        // --- Biom bagien ----------------------------------------------------------------------------

        public static void BuildSwamp(MapData map, float[] waterDistance, int waterCell, MapRandom r)
        {
            if (r.NextFloat() >= SwampChance)
                return;
            for (int attempt = 0; attempt < 150; attempt++)
                if (TrySwamp(map, waterDistance, waterCell, r))
                    return;
        }

        const float SwampChance = 0.55f; // [propozycja Claude] ok. co druga gra (część prób nie znajdzie miejsca)

        sealed class SwampForm
        {
            public float X, Z, Cos, Sin, A, B, Bend, Ragged;
        }

        // 0 w środku bagna, 1 na granicy. Granica poszarpana szumem w dwóch skalach (duże zatoki i drobne wcięcia).
        static float SwampShape(SwampForm f, float x, float z, int s)
        {
            float dx = x - f.X, dz = z - f.Z;
            float u = dx * f.Cos + dz * f.Sin, v = -dx * f.Sin + dz * f.Cos;
            v -= f.Bend * u * u / f.A;
            float d = MathF.Sqrt(u * u / (f.A * f.A) + v * v / (f.B * f.B));
            float big = Noise.Fbm(x / 90f, z / 90f, s + 931, 2) - 0.5f;
            float fine = Noise.Fbm(x / 26f, z / 26f, s + 932, 2) - 0.5f;
            return d + (big * 0.8f + fine * 0.35f) * f.Ragged;
        }

        // O ile punkt leży niżej niż średnio teren w promieniu reach (m).
        static float Hollowness(MapData map, float x, float z, float reach)
        {
            float sum = 0;
            int count = 0;
            for (float dz = -reach; dz <= reach; dz += reach / 4)
            for (float dx = -reach; dx <= reach; dx += reach / 4)
            {
                sum += map.Heights[MapData.Index(Cell(x + dx), Cell(z + dz))];
                count++;
            }
            return sum / count - map.Heights[MapData.Index(Cell(x), Cell(z))];
        }


        // Rozrzut wysokości terenu (m) w promieniu reach: różnica między wyższymi a niższymi miejscami.
        static float Spread(MapData map, float x, float z, float reach)
        {
            var hs = new List<float>();
            for (float dz = -reach; dz <= reach; dz += reach / 4)
            for (float dx = -reach; dx <= reach; dx += reach / 4)
                hs.Add(map.Heights[MapData.Index(Cell(x + dx), Cell(z + dz))]);
            hs.Sort();
            return hs[hs.Count * 9 / 10] - hs[hs.Count / 10];
        }

        static bool TrySwamp(MapData map, float[] water, int wc, MapRandom r)
        {
            int wn = N / wc;
            float size = r.Range(300f, 600f);
            float aspect = r.Range(1.4f, 2.4f);
            var f = new SwampForm { A = size * 0.5f, B = size * 0.5f / aspect, Bend = r.Range(-0.5f, 0.5f), Ragged = r.Range(0.7f, 1f) };
            float angle;
            Vec2 center;
            bool byRiver = map.Rivers.Count > 0 && r.NextFloat() < 0.45f;
            if (byRiver)
            {
                // W szerokiej dolinie przy rzece, wydłużone wzdłuż rzeki.
                var river = map.Rivers[r.Next(map.Rivers.Count)];
                int n = river.Points.Count;
                int at = (int)(n * r.Range(0.1f, 0.9f));
                if (at < 6 || at > n - 7)
                    return false;
                var p = river.Points[at];
                if (MapGenerator.BankGentleness(map.NoiseSeed, p.X, p.Y) < 0.55f)
                    return false;
                var dir = river.Points[at + 6] - river.Points[at - 6];
                dir = dir * (1f / MathF.Max(dir.Length, 0.001f));
                float side = r.NextFloat() < 0.5f ? -1 : 1;
                center = p + new Vec2(-dir.Y, dir.X) * (side * (river.HalfWidths[at] + f.B * r.Range(0.4f, 0.9f)));
                angle = MathF.Atan2(dir.Y, dir.X);
            }
            else
            {
                // [decyzja gracza] Rozległe zagłębienie gdzieś na mapie, z dala od rzek: spośród kilku
                // losowych miejsc bierzemy najniżej położone względem okolicy (tam zbiera się woda).
                center = default;
                float bestHollow = float.MinValue;
                for (int k = 0; k < 10; k++)
                {
                    var c = new Vec2(r.Range(EdgeMargin + f.A * 0.7f, N - EdgeMargin - f.A * 0.7f),
                                     r.Range(EdgeMargin + f.A * 0.7f, N - EdgeMargin - f.A * 0.7f));
                    int ci = MapData.Index(Cell(c.X), Cell(c.Y));
                    float toWater = water[Math.Min(Cell(c.Y) / wc, wn - 1) * wn + Math.Min(Cell(c.X) / wc, wn - 1)];
                    if (map.Types[ci] != TerrainType.Meadow || toWater < f.A * 0.6f + 80f)
                        continue;
                    // Najlepiej nisko i płasko: zagłębienie liczy się na plus, pofałdowanie terenu na minus.
                    float hollow = Hollowness(map, c.X, c.Y, f.A) - Spread(map, c.X, c.Y, f.A * 0.8f);
                    if (hollow > bestHollow)
                    {
                        bestHollow = hollow;
                        center = c;
                    }
                }
                if (bestHollow == float.MinValue)
                return false;
                angle = r.Range(0f, MathF.PI);
            }
            if (!Inside(center, f.A * 0.7f + 40f))
                return false;
            // Z dala od wodospadów (bagno jest płaskie, próg skalny nie pasuje do jego środka).
            foreach (var fall in map.Waterfalls)
                if ((fall.X - center.X) * (fall.X - center.X) + (fall.Z - center.Y) * (fall.Z - center.Y) <
                    (f.A * 1.4f + 60f) * (f.A * 1.4f + 60f))
                    return false;
            f.X = center.X;
            f.Z = center.Y;
            f.Cos = MathF.Cos(angle);
            f.Sin = MathF.Sin(angle);
            int s = map.NoiseSeed;

            // Poszarpany zarys bagna sięga do ok. 1,9 jego półosi od środka. Przy dawnym 1,5 obszar był ucinany
            // prostokątem: na jego boku wyrównany grunt bagna kończył się prostą ścianą (do kilkunastu metrów).
            float reach = f.A * 2.1f;
            int x0 = Cell(f.X - reach), x1 = Cell(f.X + reach), z0 = Cell(f.Z - reach), z1 = Cell(f.Z + reach);
            // Szybkie sprawdzenie środka, zanim policzymy cały obszar.
            int c0 = MapData.Index(Cell(f.X), Cell(f.Z));
            if (map.Types[c0] != TerrainType.Meadow || map.Wetland[c0] != WetlandKind.None)
                return false;

            // Nisko i płasko: bez gór i innych mokradeł, większość środka najwyżej kilka metrów nad najniższym miejscem.
            var core = new List<float>();
            int hills = 0, cells = 0;
            for (int z = z0; z <= z1; z += 6)
            for (int x = x0; x <= x1; x += 6)
            {
                int i = MapData.Index(x, z);
                float q = SwampShape(f, x + 0.5f, z + 0.5f, s);
                if (q > 1.35f)
                    continue;
                var t = map.Types[i];
                if (t == TerrainType.Mountain || t == TerrainType.Peak || map.Wetland[i] != WetlandKind.None)
                    return false;
                if (map.WaterDepth[i] > 0 || q > 1f)
                    continue;
                cells++;
                if (t == TerrainType.Hill)
                    hills++;
                core.Add(map.Heights[i]);
            }
            // Z dala od rzeki teren jest zwykle bardziej pofałdowany: tam pozwalamy na trochę więcej
            // (grunt i tak schodzi do lustra bagna).
            if (cells < 40 || hills > cells * (byRiver ? 0.15f : 0.3f))
                return false;
            core.Sort();
            float baseHeight = core[core.Count / 10];
            int high = 0;
            foreach (float h in core)
                if (h - baseHeight > (byRiver ? 6f : 9f))
                    high++;
            if (high > core.Count * (byRiver ? 0.1f : 0.15f))
                return false;

            // Jedno płaskie lustro dla całego bagna. Woda tam, gdzie grunt (z kępami) jest niżej niż lustro.
            float surface = baseHeight + 0.25f;
            float depth = r.Range(0.4f, 0.9f);
            float poolScale = r.Range(35f, 70f), puddleScale = r.Range(9f, 16f);
            float threshold = r.Range(0.43f, 0.49f);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = MapData.Index(x, z);
                float px = x + 0.5f, pz = z + 0.5f;
                float q = SwampShape(f, px, pz, s);
                if (q > 1.3f || map.WaterDepth[i] > 0)
                    continue;
                float toRiver = WaterAt(water, wc, wn, px, pz);
                // 1 w środku, 0 na granicy. Tuż przy rzece grunt zostaje taki, jaki był (zwykły brzeg): wyrównane
                // bagno kończyło się przy korycie kilkumetrową ścianą, gdy jego lustro było wyżej niż rzeka.
                float c = Noise.SmoothStep(1.3f, 0.95f, q) * Noise.SmoothStep(6f, 24f, toRiver);
                if (map.Wetland[i] == WetlandKind.None)
                    map.Wetland[i] = WetlandKind.Swamp;
                map.Ground[i] = GroundKind.WetMeadow;

                float mosaic = 0.55f * Noise.Fbm(px / poolScale, pz / poolScale, s + 922, 3)
                             + 0.45f * Noise.Fbm(px / puddleScale, pz / puddleScale, s + 923, 2);
                float wet = Noise.SmoothStep(threshold, threshold + 0.06f, mosaic)
                            * Noise.SmoothStep(0.95f, 0.995f, c) * Noise.SmoothStep(10f, 22f, toRiver);
                float bumps = Noise.Fbm(px / 14f, pz / 14f, s + 921, 3);
                float land = surface + 0.1f + 1.2f * MathF.Max(0, bumps - 0.35f);
                float target = land + (surface - 0.08f - depth * wet - land) * Noise.SmoothStep(0f, 0.4f, wet);
                float ground = map.Heights[i] + (target - map.Heights[i]) * c;
                // Ląd przy oczkach trzyma wodę: tam, gdzie mogą być oczka (i pas tuż za nimi), suchy grunt
                // nie leży niżej niż lustro. Na zboczu daje to niski wał (najwyżej ok. pół metra) na skraju wody.
                bool pool = wet > 0 && surface - ground > 0.02f;
                if (!pool && c >= 0.9f)
                    ground = MathF.Max(ground, surface + 0.05f);
                map.Heights[i] = ground;
                if (map.Types[i] == TerrainType.Hill && ground < MapGenerator.HillMeters)
                    map.Types[i] = TerrainType.Meadow;
                if (pool)
                {
                    map.StillWater[i] = surface - ground;
                    map.Forest[i] = 0;
                }
                else if (c > 0.3f)
                {
                    // Kępy olch i wierzb wyspowo między wodą, nie zwarty las; tuż przy wodzie rzadziej.
                    float trees = Noise.Fbm(px / 16f, pz / 16f, s + 924, 2);
                    bool nearWater = mosaic > threshold - 0.02f;
                    map.Forest[i] = trees > 0.5f ? (trees > 0.56f && !nearWater ? (byte)2 : (byte)1) : (byte)0;
                }
                // Na skraju (c ≤ 0,3) zostaje to, co rosło: bagno przechodzi w łąkę, łęg albo las.
            }
            DrainSpills(map, x0, x1, z0, z1);
            map.Wetlands.Add(new WetlandData { Kind = WetlandKind.Swamp, X = f.X, Z = f.Z, Radius = f.A });
            return true;
        }

        // Odległość od wody (m) w punkcie (x, z) m, płynnie między węzłami kratki co wc m.
        static float WaterAt(float[] water, int wc, int wn, float x, float z)
        {
            float fx = Math.Clamp(x / wc - 0.5f, 0, wn - 1.001f), fz = Math.Clamp(z / wc - 0.5f, 0, wn - 1.001f);
            int x0 = (int)fx, z0 = (int)fz, x1 = Math.Min(x0 + 1, wn - 1), z1 = Math.Min(z0 + 1, wn - 1);
            float tx = fx - x0, tz = fz - z0;
            float a = water[z0 * wn + x0] + (water[z0 * wn + x1] - water[z0 * wn + x0]) * tx;
            float b = water[z1 * wn + x0] + (water[z1 * wn + x1] - water[z1 * wn + x0]) * tx;
            return a + (b - a) * tz;
        }

        // [decyzja gracza: naturalnie i realistycznie] Woda zostaje tylko w zagłębieniach, które ją trzymają.
        // Oczko, które styka się z lądem (albo rzeką) niżej niż jego lustro, spływa całe: woda nie stoi ścianą
        // nad niższym terenem. Zostaje po nim płytkie, suche zagłębienie. Spływanie idzie od brzegu w głąb:
        // po osuszeniu komórki sprawdzamy jeszcze raz jej sąsiadów z wodą.
        const float SpillSlack = 0.05f; // m, o ile lustro może być wyżej niż ląd obok (zaokrąglenia siatki)

        static void DrainSpills(MapData map, int x0, int x1, int z0, int z1)
        {
            x0 = Math.Max(1, x0); z0 = Math.Max(1, z0);
            x1 = Math.Min(N - 2, x1); z1 = Math.Min(N - 2, z1);
            var queue = new Queue<int>();
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = MapData.Index(x, z);
                if (map.StillWater[i] > 0)
                    queue.Enqueue(i);
            }
            Span<int> near = stackalloc int[4];
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                if (map.StillWater[i] <= 0)
                    continue;
                int x = i % N, z = i / N;
                if (x < 1 || z < 1 || x > N - 2 || z > N - 2)
                    continue;
                float surface = map.Heights[i] + map.StillWater[i];
                near[0] = i + 1; near[1] = i - 1; near[2] = i + N; near[3] = i - N;
                bool spills = false;
                foreach (int j in near)
                {
                    float other = map.StillWater[j] > 0 ? float.MaxValue
                                : map.Heights[j] + map.WaterDepth[j]; // ląd albo lustro rzeki
                    if (other < surface - SpillSlack)
                    {
                        spills = true;
                        break;
                    }
                }
                if (!spills)
                    continue;
                map.StillWater[i] = 0;
                foreach (int j in near)
                    if (map.StillWater[j] > 0)
                        queue.Enqueue(j);
            }
        }

        // --- Jezioro i stawy ------------------------------------------------------------------------

        // [decyzja gracza] Jeziora losowo: czasem przy rzece (rzeka do niego wpływa), czasem osobno,
        // w zagłębieniu terenu z dala od rzeki. [propozycja Claude] 0–2 jeziora na mapę, każde z szansą 3/5 przy rzece;
        // gdy przy rzece nie ma dobrego miejsca, szukamy miejsca na jezioro osobne.
        public static void BuildLakes(MapData map, MapRandom r)
        {
            int lakes = r.Next(3);
            for (int k = 0; k < lakes; k++)
            {
                bool placed = false;
                if (r.NextFloat() < 0.6f)
                    for (int attempt = 0; attempt < 200 && !placed; attempt++)
                        placed = TryLake(map, r);
                // Próby jeziora osobnego sprawdzamy po kilkanaście naraz (tylko czytają mapę). Każda zaczyna od
                // stanu losowania, jaki miałaby po kolei, więc wychodzi to samo jezioro co przy próbach jedna po drugiej.
                for (int attempt = 0; attempt < BasinAttempts && !placed;)
                {
                    int batch = Math.Min(BasinBatch, BasinAttempts - attempt);
                    uint start = r.State;
                    var fits = new bool[batch];
                    System.Threading.Tasks.Parallel.For(0, batch, j =>
                        fits[j] = TryBasinLake(map, new MapRandom(MapRandom.Advance(start, j * BasinDraws)), check: true));
                    int first = Array.IndexOf(fits, true);
                    if (first < 0)
                    {
                        r.State = MapRandom.Advance(start, batch * BasinDraws);
                        attempt += batch;
                        continue;
                    }
                    r.State = MapRandom.Advance(start, first * BasinDraws);
                    placed = TryBasinLake(map, r);
                    attempt += first + 1;
                }
            }
        }

        public static void BuildPonds(MapData map, MapRandom r)
        {
            int ponds = r.Next(5);
            for (int k = 0; k < ponds; k++)
                for (int attempt = 0; attempt < 80; attempt++)
                    if (TryPond(map, r))
                        break;
        }

        // Jezioro przytulone do rzeki: okrągławe, jego brzeg od strony rzeki zachodzi na koryto, więc woda jeziora
        // łączy się z rzeką na odcinku ok. 100 m. Lustro na wysokości rzeki w tym miejscu.
        const float LakeBlend = 40f; // m od brzegu koryta, na których lustro jeziora przechodzi w lustro rzeki
        // [propozycja Claude] Jezioro tylko przy rzece, która na jego długości opada najwyżej o tyle (m),
        // i tylko tam, gdzie brzeg nie leży niżej niż lustro o więcej niż ShoreSlack (m).
        const float MaxLakeRiverDrop = 1.5f;
        const float ShoreSlack = 0.3f;

        static float SurfaceNearRiver(RiverPath river, int at, float x, float z, float lake) =>
            SurfaceNearRiver(river, at, x, z, lake, out _, out _);

        static float SurfaceNearRiver(RiverPath river, int at, float x, float z, float lake, out int nearest, out float t)
        {
            int from = Math.Max(0, at - 120), to = Math.Min(river.Points.Count - 1, at + 120);
            float best = float.MaxValue;
            int bj = at;
            for (int j = from; j <= to; j++)
            {
                float dx = river.Points[j].X - x, dz = river.Points[j].Y - z;
                float d = dx * dx + dz * dz;
                if (d < best)
                {
                    best = d;
                    bj = j;
                }
            }
            float hw = river.HalfWidths[bj];
            nearest = bj;
            t = Noise.SmoothStep(hw, hw + LakeBlend, MathF.Sqrt(best));
            return river.Levels[bj] + (lake - river.Levels[bj]) * t;
        }

        // Dno nurtu rzeki w punkcie biegu (m): najniższe dno w poprzek koryta wokół tego punktu.
        static float RiverBed(MapData map, RiverPath river, int j)
        {
            var p = river.Points[j];
            int r = (int)MathF.Ceiling(river.HalfWidths[j] * 0.5f);
            float bed = float.MaxValue;
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                int x = Math.Clamp(Cell(p.X) + dx, 0, N - 1), z = Math.Clamp(Cell(p.Y) + dz, 0, N - 1);
                int i = MapData.Index(x, z);
                if (map.WaterDepth[i] > 0)
                    bed = MathF.Min(bed, map.Heights[i]);
            }
            return bed == float.MaxValue ? map.Heights[MapData.Index(Cell(p.X), Cell(p.Y))] : bed;
        }

        static bool OtherSide(RiverPath river, int j, Vec2 center, float x, float z)
        {
            int a = Math.Max(0, j - 3), b = Math.Min(river.Points.Count - 1, j + 3);
            var d = river.Points[b] - river.Points[a];
            var p = river.Points[j];
            // Tylko wąski pas tuż za korytem, dalej od środka jeziora niż sama rzeka. Szerzej, przy zakręcie
            // rzeki, odcięlibyśmy kawałek jeziora (zostawałby ląd z drzewami w środku wody).
            float dx = x - p.X, dz = z - p.Y;
            if (dx * dx + dz * dz > Sq(river.HalfWidths[j] + 15f))
                return false;
            if (Vec2.Distance(new Vec2(x, z), center) < Vec2.Distance(p, center))
                return false;
            float cell = d.X * dz - d.Y * dx;
            float lake = d.X * (center.Y - p.Y) - d.Y * (center.X - p.X);
            return cell * lake < 0;
        }

        static float Sq(float v) => v * v;

        // 1 z dala od brodów, 0 w brodzie (bród musi zostać płytki); między nimi płynnie, bez ostrej krawędzi dna.
        static float AwayFromFords(RiverPath river, int j)
        {
            float bt = j / (float)Math.Max(1, river.Points.Count - 1);
            float away = 1;
            foreach (float ford in river.FordPositions)
                away = MathF.Min(away, Noise.SmoothStep(0.03f, 0.08f, MathF.Abs(bt - ford)));
            return away;
        }

        static bool TryLake(MapData map, MapRandom r)
        {
            if (map.Rivers.Count == 0)
                return false;
            var river = map.Rivers[r.Next(map.Rivers.Count)];
            int n = river.Points.Count;
            int at = (int)(n * r.Range(0.15f, 0.85f));
            if (at < 6 || at > n - 7)
                return false;
            var p = river.Points[at];
            if (MapGenerator.BankGentleness(map.NoiseSeed, p.X, p.Y) < 0.4f)
                return false;
            var dir = river.Points[at + 6] - river.Points[at - 6];
            dir = dir * (1f / MathF.Max(dir.Length, 0.001f));
            float side = r.NextFloat() < 0.5f ? -1 : 1;
            var normal = new Vec2(-dir.Y, dir.X) * side;
            float radius = r.Range(100f, 220f);
            var center = p + normal * (river.HalfWidths[at] + radius * 0.85f);
            float bank = radius * 0.35f;
            if (!Inside(center, radius + 20f))
                return false;
            float surface = river.Levels[at];
            int s = map.NoiseSeed;

            float reach = (radius + bank) * 1.3f;
            // Rzeka wzdłuż jeziora musi płynąć prawie płasko: przy wodospadzie albo progu poniżej jezioro
            // (płaskie, na poziomie rzeki w punkcie „at”) stałoby jak ściana wody nad niższą rzeką i łąką.
            float lowLevel = surface, highLevel = surface;
            for (int j = Math.Max(0, at - 120); j <= Math.Min(n - 1, at + 120); j++)
                if (Vec2.Distance(river.Points[j], center) < reach + river.HalfWidths[j])
                {
                    lowLevel = MathF.Min(lowLevel, river.Levels[j]);
                    highLevel = MathF.Max(highLevel, river.Levels[j]);
                }
            if (highLevel - lowLevel > MaxLakeRiverDrop)
                return false;
            int x0 = Cell(center.X - reach), x1 = Cell(center.X + reach), z0 = Cell(center.Y - reach), z1 = Cell(center.Y + reach);
            for (int z = z0; z <= z1; z += 3)
            for (int x = x0; x <= x1; x += 3)
            {
                int i = MapData.Index(x, z);
                // Kształt (drogi szum) liczymy tylko tam, gdzie komórka mogłaby odrzucić jezioro; zwykła łąka
                // na wysokości bliskiej lustra przechodzi każde sprawdzenie niezależnie od kształtu.
                float dh = map.Heights[i] - surface;
                var tt = map.Types[i];
                if (map.Wetland[i] == WetlandKind.None && tt != TerrainType.Mountain && tt != TerrainType.Peak
                    && map.WaterDepth[i] <= 0 && dh <= 14f && dh >= -ShoreSlack)
                    continue;
                float q = LakeShape(center, radius, x + 0.5f, z + 0.5f, s);
                if (q > 1 + bank / radius)
                    continue;
                if (map.Wetland[i] != WetlandKind.None)
                    return false;
                var t = map.Types[i];
                if (t == TerrainType.Mountain || t == TerrainType.Peak)
                    return false;
                if (map.WaterDepth[i] > 0)
                {
                    if (q < 0.8f)
                        return false; // rzeka płynęłaby przez środek jeziora
                    continue;
                }
                // Za wysoko: jezioro leży w dolinie, nie na zboczu (brzeg ma zostać łagodny).
                if (map.Heights[i] - surface > 14f + 0.4f * MathF.Max(0, (q - 1) * radius))
                    return false;
                // Za nisko: brzeg wokół jeziora musi trzymać wodę (lustro nie może stać wyżej niż ląd obok).
                if (q > 1 && map.Heights[i] < surface - ShoreSlack
                    && map.Heights[i] < SurfaceNearRiver(river, at, x + 0.5f, z + 0.5f, surface) - ShoreSlack)
                    return false;
            }

            float maxDepth = r.Range(2f, 4f);
            // Dno nurtu zapamiętujemy przed zmianami: przy jeziorze dno rzeki i jeziora łączą się płynnie.
            var beds = new float[river.Points.Count];
            for (int j = Math.Max(0, at - 120); j <= Math.Min(n - 1, at + 120); j++)
                beds[j] = RiverBed(map, river, j);

            // Koryto rzeki od strony jeziora schodzi do głębokości nurtu, żeby między nurtem a jeziorem
            // nie zostawał płytki próg (poza brodami, które muszą zostać płytkie).
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = MapData.Index(x, z);
                if (map.WaterDepth[i] <= 0)
                    continue;
                float px = x + 0.5f, pz = z + 0.5f;
                float w = Noise.SmoothStep(1.15f, 0.95f, LakeShape(center, radius, px, pz, s));
                if (w <= 0)
                    continue;
                SurfaceNearRiver(river, at, px, pz, surface, out int j, out _);
                w *= AwayFromFords(river, j);
                float target = map.Heights[i] + (beds[j] - map.Heights[i]) * w;
                if (target >= map.Heights[i])
                    continue;
                map.WaterDepth[i] += map.Heights[i] - target;
                map.Heights[i] = target;
                if (map.WaterDepth[i] > MapGenerator.RiverDepthMeters(0.3f))
                    map.Types[i] = TerrainType.DeepWater;
            }

            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = MapData.Index(x, z);
                if (map.WaterDepth[i] > 0)
                    continue; // koryto rzeki zostaje rzeką
                float px = x + 0.5f, pz = z + 0.5f;
                float q = LakeShape(center, radius, px, pz, s);
                if (q <= 1)
                {
                    // Tam, gdzie jezioro styka się z rzeką, lustro przechodzi płynnie w lustro rzeki
                    // (rzeka opada wzdłuż biegu, jezioro jest płaskie; bez tego na styku byłby schodek).
                    float here = SurfaceNearRiver(river, at, px, pz, surface, out int j, out float t);
                    // Jezioro leży tylko po swojej stronie rzeki: za rzeką zostaje jej brzeg (bez klina wody jeziora).
                    if (t < 1 && OtherSide(river, j, center, px, pz))
                        continue;
                    float ground = here - 0.15f - maxDepth * (1 - q * q);
                    // Przy rzece dno jeziora schodzi do dna jej nurtu i dopiero dalej wraca do kształtu jeziora.
                    float deep = MathF.Min(ground, beds[j] + (ground - beds[j]) * t);
                    ground += (deep - ground) * AwayFromFords(river, j);
                    map.Heights[i] = MathF.Min(map.Heights[i], ground);
                    map.StillWater[i] = here - map.Heights[i];
                    map.Wetland[i] = WetlandKind.Lake;
                    map.Types[i] = TerrainType.Meadow;
                    map.Forest[i] = 0;
                    map.Ground[i] = GroundKind.WetMeadow;
                    continue;
                }
                float bankOut = (q - 1) * radius;
                if (bankOut > bank || map.Wetland[i] != WetlandKind.None)
                    continue;
                // Łagodny brzeg: teren schodzi do wody na szerokości ok. 1/3 promienia.
                float target = surface + 0.15f + (map.Heights[i] - surface - 0.15f) * Noise.SmoothStep(0, bank, bankOut);
                map.Heights[i] = MathF.Min(map.Heights[i], target);
                if (map.Types[i] == TerrainType.Hill && map.Heights[i] < MapGenerator.HillMeters)
                    map.Types[i] = TerrainType.Meadow;
                if (bankOut < 30f)
                    map.Ground[i] = GroundKind.WetMeadow;
                // Wokół łąka i kępy łęgu (wierzby, olchy); tuż przy wodzie bez drzew.
                if (bankOut < 45f)
                {
                    float trees = Noise.Fbm(px / 40f, pz / 40f, s + 821, 2);
                    map.Forest[i] = bankOut > 6f && trees > 0.5f ? (trees > 0.62f ? (byte)2 : (byte)1) : (byte)0;
                }
            }
            map.Wetlands.Add(new WetlandData { Kind = WetlandKind.Lake, X = center.X, Z = center.Y, Radius = radius });
            return true;
        }

        // Jezioro osobne, bez rzeki: woda wypełnia zagłębienie terenu. Środek szukamy, schodząc z losowego punktu
        // w dół zbocza do najniższego miejsca w okolicy. Lustro leży na wysokości najniższego miejsca tuż za brzegiem,
        // a cały brzeg wokół (do ok. 1/3 promienia) jest co najmniej tak wysoki, więc woda się nie przelewa
        // i nigdzie nie stoi ponad lądem. Wewnątrz teren najwyżej kilka metrów nad lustrem (płaska niecka, nie zbocze).
        const float BasinRiverGap = 60f;   // m: tyle co najmniej od rzeki (inaczej to jezioro przy rzece)
        const float BasinMaxCut = 7f;      // m: o tyle najwyżej teren w misie jeziora leży nad lustrem

        const int BasinAttempts = 150, BasinBatch = 16;
        const int BasinDraws = 8; // tyle losowań robi każda próba przed pierwszym sprawdzeniem (wszystkie na początku)

        // check: tylko sprawdza, czy jezioro by się zmieściło (nic nie zmienia na mapie).
        static bool TryBasinLake(MapData map, MapRandom r, bool check = false)
        {
            int s = map.NoiseSeed;
            float radius = r.Range(60f, 170f);
            // Kształt: wydłużony w losowym kierunku, czasem lekko wygięty (jak rynna polodowcowa albo nerka),
            // z zatokami i cyplami. Żadne dwa jeziora nie są tak samo okrągłe.
            float aspect = r.Range(1.1f, 2.2f), turn = r.Range(0f, MathF.PI), bend = r.Range(-0.6f, 0.6f);
            float cos = MathF.Cos(turn), sin = MathF.Sin(turn), ragged = r.Range(0.6f, 1.1f);
            int salt = r.Next(1000);
            float bank = radius * 0.35f;
            // 0 w środku, 1 na brzegu (półosie a, b: powierzchnia jak koła o promieniu radius).
            float a = radius * MathF.Sqrt(aspect), b = radius / MathF.Sqrt(aspect);
            float reach = (a + bank) * 1.4f;
            var center = new Vec2(r.Range(EdgeMargin, N - EdgeMargin), r.Range(EdgeMargin, N - EdgeMargin));
            // W dół zbocza do najniższego miejsca w okolicy (krok 25 m).
            for (int step = 0; step < 40; step++)
            {
                var best = center;
                float low = map.Heights[MapData.Index(Cell(center.X), Cell(center.Y))];
                for (int k = 0; k < 8; k++)
                {
                    float dir = k * MathF.PI / 4;
                    var c = center + new Vec2(MathF.Cos(dir), MathF.Sin(dir)) * 25f;
                    float hc = map.Heights[MapData.Index(Cell(c.X), Cell(c.Y))];
                    if (hc < low)
                    {
                        low = hc;
                        best = c;
                    }
                }
                if (best.X == center.X && best.Y == center.Y)
                    break;
                center = best;
            }
            if (!Inside(center, reach + 20f))
                return false;
            var c0 = center;
            float Shape(float x, float z)
            {
                float dx = x - c0.X, dz = z - c0.Y;
                float u = dx * cos + dz * sin, v = -dx * sin + dz * cos;
                v -= bend * u * u / a;
                float d = MathF.Sqrt(u * u / (a * a) + v * v / (b * b));
                float big = Noise.Fbm(x / 80f, z / 80f, s + 840 + salt, 2) - 0.5f;
                float fine = Noise.Fbm(x / 25f, z / 25f, s + 841 + salt, 2) - 0.5f;
                return d + (big * 0.7f + fine * 0.2f) * ragged;
            }

            int x0 = Cell(center.X - reach - BasinRiverGap), x1 = Cell(center.X + reach + BasinRiverGap);
            int z0 = Cell(center.Y - reach - BasinRiverGap), z1 = Cell(center.Y + reach + BasinRiverGap);
            // Najpierw szybkie odrzucenie (większość prób odpada): kształt liczymy tylko w komórkach, które by
            // przeszkadzały (rzeka, mokradło, góry, skała). Wynik jest taki sam jak przy liczeniu wszędzie.
            int cols = (x1 - x0) / 2 + 1, rows = (z1 - z0) / 2 + 1;
            for (int z = z0; z <= z1; z += 2)
            for (int x = x0; x <= x1; x += 2)
            {
                int i = MapData.Index(x, z);
                bool river = map.WaterDepth[i] > 0;
                var t = map.Types[i];
                var g = map.Ground[i];
                bool bad = map.Wetland[i] != WetlandKind.None || map.StillWater[i] > 0
                           || t == TerrainType.Mountain || t == TerrainType.Peak
                           || g == GroundKind.Rock || g == GroundKind.Scree || g == GroundKind.Snow;
                if (!river && !bad)
                    continue;
                float outside = (Shape(x + 0.5f, z + 0.5f) - 1) * b;
                if (river && outside < bank + BasinRiverGap)
                    return false; // za blisko rzeki
                if (bad && outside <= bank)
                    return false;
            }
            // Lustro: najniższy ląd tuż za brzegiem (pas ok. 8 m). Kształt zapamiętujemy do następnego sprawdzenia.
            var shape = new float[cols * rows];
            float surface = float.MaxValue;
            for (int z = z0; z <= z1; z += 2)
            for (int x = x0; x <= x1; x += 2)
            {
                int i = MapData.Index(x, z);
                float q = Shape(x + 0.5f, z + 0.5f);
                shape[(z - z0) / 2 * cols + (x - x0) / 2] = q;
                float outside = (q - 1) * b;
                if (outside > 0 && outside <= 8f)
                    surface = MathF.Min(surface, map.Heights[i]);
            }
            if (surface == float.MaxValue)
                return false;
            surface -= 0.1f;
            // Cały brzeg trzyma wodę, a wewnątrz nie ma wysokiego garbu.
            for (int z = z0; z <= z1; z += 2)
            for (int x = x0; x <= x1; x += 2)
            {
                int i = MapData.Index(x, z);
                float q = shape[(z - z0) / 2 * cols + (x - x0) / 2];
                float outside = (q - 1) * b;
                if (outside > bank)
                    continue;
                if (outside > 0 && map.Heights[i] < surface)
                    return false;
                if (outside <= 0 && map.Heights[i] - surface > BasinMaxCut)
                    return false;
            }
            if (check)
                return true;

            float maxDepth = r.Range(1.5f, 3.5f);
            bool inForest = NearForest(map, center.X, center.Y, radius);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = MapData.Index(x, z);
                float px = x + 0.5f, pz = z + 0.5f;
                float q = Shape(px, pz);
                if (q <= 1)
                {
                    float ground = surface - 0.15f - maxDepth * (1 - q * q);
                    map.Heights[i] = MathF.Min(map.Heights[i], ground);
                    map.StillWater[i] = surface - map.Heights[i];
                    map.Wetland[i] = WetlandKind.Lake;
                    map.Types[i] = TerrainType.Meadow;
                    map.Forest[i] = 0;
                    map.Ground[i] = GroundKind.WetMeadow;
                    continue;
                }
                float bankOut = (q - 1) * b;
                if (bankOut > bank || map.Wetland[i] != WetlandKind.None)
                    continue;
                // Łagodny brzeg: teren schodzi do wody na szerokości ok. 1/3 promienia (tylko obniżamy).
                float target = surface + 0.15f + (map.Heights[i] - surface - 0.15f) * Noise.SmoothStep(0, bank, bankOut);
                map.Heights[i] = MathF.Min(map.Heights[i], target);
                if (map.Types[i] == TerrainType.Hill && map.Heights[i] < MapGenerator.HillMeters)
                    map.Types[i] = TerrainType.Meadow;
                if (bankOut < 25f)
                    map.Ground[i] = GroundKind.WetMeadow;
                // Tuż przy wodzie pas bez drzew; dalej łęg (na łące kępy, w lesie las dochodzi do brzegu).
                if (bankOut < 6f)
                    map.Forest[i] = 0;
                else if (bankOut < 40f && !inForest)
                {
                    float trees = Noise.Fbm(px / 40f, pz / 40f, s + 821, 2);
                    map.Forest[i] = trees > 0.5f ? (trees > 0.62f ? (byte)2 : (byte)1) : (byte)0;
                }
            }
            DrainSpills(map, x0, x1, z0, z1);
            map.Wetlands.Add(new WetlandData { Kind = WetlandKind.Lake, X = center.X, Z = center.Y, Radius = radius });
            return true;
        }

        // Kształt jeziora: 0 w środku, 1 na brzegu. Brzeg faluje (zatoczki, cyple).
        static float LakeShape(Vec2 center, float radius, float x, float z, int s)
        {
            float dx = x - center.X, dz = z - center.Y;
            float d = MathF.Sqrt(dx * dx + dz * dz) / radius;
            return d + (Noise.Fbm(x / 70f, z / 70f, s + 820, 3) - 0.5f) * 0.5f;
        }

        // Mały staw w zagłębieniu na łące albo w lesie.
        static bool TryPond(MapData map, MapRandom r)
        {
            float cx = r.Range(EdgeMargin, N - EdgeMargin), cz = r.Range(EdgeMargin, N - EdgeMargin);
            float radius = r.Range(12f, 32f);
            int s = map.NoiseSeed;
            float reach = radius * 1.8f;
            int x0 = Cell(cx - reach), x1 = Cell(cx + reach), z0 = Cell(cz - reach), z1 = Cell(cz + reach);
            float low = float.MaxValue, high = float.MinValue;
            for (int z = z0; z <= z1; z += 2)
            for (int x = x0; x <= x1; x += 2)
            {
                int i = MapData.Index(x, z);
                float q = PondShape(cx, cz, radius, x + 0.5f, z + 0.5f, s);
                if (q > 1.6f)
                    continue;
                if (map.Types[i] != TerrainType.Meadow || map.WaterDepth[i] > 0 || map.Wetland[i] != WetlandKind.None)
                    return false;
                var g = map.Ground[i];
                if (g == GroundKind.Rock || g == GroundKind.Scree || g == GroundKind.Snow)
                    return false;
                if (q <= 1.2f)
                {
                    low = MathF.Min(low, map.Heights[i]);
                    high = MathF.Max(high, map.Heights[i]);
                }
            }
            if (high - low > 3f)
                return false;

            float surface = low + 0.1f;
            float depth = r.Range(0.8f, 1.6f);
            bool inForest = NearForest(map, cx, cz, radius);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = MapData.Index(x, z);
                float px = x + 0.5f, pz = z + 0.5f;
                float q = PondShape(cx, cz, radius, px, pz, s);
                if (q <= 1)
                {
                    float ground = surface - 0.1f - depth * (1 - q * q);
                    map.Heights[i] = MathF.Min(map.Heights[i], ground);
                    map.StillWater[i] = surface - map.Heights[i];
                    map.Wetland[i] = WetlandKind.Pond;
                    map.Forest[i] = 0;
                    map.Ground[i] = GroundKind.WetMeadow;
                    continue;
                }
                float bankOut = (q - 1) * radius;
                if (bankOut > 12f || map.Wetland[i] != WetlandKind.None)
                    continue;
                // Łagodny brzeg (ok. 8 m).
                float target = surface + 0.1f + (map.Heights[i] - surface - 0.1f) * Noise.SmoothStep(0, 8f, bankOut);
                map.Heights[i] = MathF.Min(map.Heights[i], target);
                map.Ground[i] = GroundKind.WetMeadow;
                // Po brzegach drzewa; tuż przy wodzie wolne miejsce, żeby korony nie zakryły wody.
                float trees = Noise.Fbm(px / 16f, pz / 16f, s + 831, 2);
                if (bankOut < 5f)
                    map.Forest[i] = 0;
                else if (!inForest)
                    map.Forest[i] = trees > 0.45f ? (byte)1 : (byte)0;
                else
                    map.Forest[i] = Math.Min(map.Forest[i], (byte)1);   // w lesie przy wodzie rzadziej
            }
            map.Wetlands.Add(new WetlandData { Kind = WetlandKind.Pond, X = cx, Z = cz, Radius = radius });
            return true;
        }

        static float PondShape(float cx, float cz, float radius, float x, float z, int s)
        {
            float dx = x - cx, dz = z - cz;
            float d = MathF.Sqrt(dx * dx + dz * dz) / radius;
            return d + (Noise.Fbm(x / 14f, z / 14f, s + 830, 2) - 0.5f) * 0.4f;
        }

        // --- Starorzecze -----------------------------------------------------------------------

        // Kształt starorzecza (decyzja gracza: różne kształty, żadne dwa nie wyglądają jak skopiowane).
        // Dawne koryto to krzywa, której kierunek jest sumą łuku i fali: z ziarna wychodzi płynnie wszystko od prawie
        // prostego pasa, przez półksiężyc, po wydłużone S. Szerokość zmienia się wzdłuż koryta. Czasem koryto jest
        // częściowo zarośnięte i rozpada się na łańcuch 2–4 oczek, czasem ma wysepkę. Brzeg jest poszarpany szumem.
        sealed class OxbowForm
        {
            public Vec2[] Points;
            public float[] HalfWidths;
            public float MaxHalfWidth;
            public bool HasIsland;
            public Vec2 Island;
            public float IslandRadius;
            public float WobbleAmp, WobbleScale;
        }

        static OxbowForm MakeOxbowForm(MapRandom r)
        {
            float length = r.Range(70f, 240f);
            float bend = r.Range(-1f, 1f);
            float arc = MathF.Sign(bend) * MathF.Pow(MathF.Abs(bend), 0.6f) * 3.8f; // całkowity skręt łuku (rad)
            float wave = r.NextFloat();
            wave = wave * wave * 1.3f;                                               // wychylenie fali S (rad)
            float phase = r.Range(-0.5f, 0.5f);
            float halfWidth = r.Range(4f, 9f);
            float widthVar = r.Range(0f, 0.55f);
            float taper = r.Range(0.3f, 0.6f);
            int pools = r.NextFloat() < 0.3f ? 2 + r.Next(3) : 1;
            bool island = pools == 1 && halfWidth > 5.5f && r.NextFloat() < 0.3f;
            float islandAt = r.Range(-0.3f, 0.3f);
            float islandSize = r.Range(0.35f, 0.5f);
            int widthSeed = r.Next(100000);
            var f = new OxbowForm { WobbleAmp = r.Range(0.4f, 3f), WobbleScale = r.Range(6f, 20f) };

            const float step = 1.5f;
            int count = (int)(length / step) + 1;
            f.Points = new Vec2[count];
            f.HalfWidths = new float[count];
            var pos = new Vec2(0, 0);
            for (int k = 0; k < count; k++)
            {
                float u = -1 + 2f * k / (count - 1);
                f.Points[k] = pos;
                float heading = arc * u * 0.5f + wave * MathF.Cos(MathF.PI * u + phase);
                pos = pos + new Vec2(MathF.Cos(heading), MathF.Sin(heading)) * step;

                float hw = halfWidth * MathF.Pow(MathF.Max(0, 1 - u * u), taper);
                hw *= 1 + widthVar * (Noise.Fbm(u * 2.5f + 3.1f, 0.7f, widthSeed, 2) - 0.5f) * 2;
                if (pools > 1)
                {
                    // Oczka różnej długości (położenie przerw przesunięte szumem), przerwy zarośnięte na kilka metrów.
                    float along = (u + 1) * 0.5f + (Noise.Fbm(u * 1.7f + 5.3f, 2.9f, widthSeed + 7, 2) - 0.5f) * 0.5f / pools;
                    hw *= Noise.SmoothStep(0.22f, 0.55f, MathF.Abs(MathF.Sin(MathF.PI * pools * along)));
                }
                if (island)
                {
                    float k2 = (u - islandAt) / 0.18f;
                    hw *= 1 + 0.8f * MathF.Exp(-k2 * k2); // przy wysepce koryto jest szersze
                }
                f.HalfWidths[k] = hw;
                f.MaxHalfWidth = MathF.Max(f.MaxHalfWidth, hw);
            }
            // Środek kształtu w (0, 0).
            var mean = new Vec2(0, 0);
            foreach (var q in f.Points)
                mean = mean + q;
            mean = mean * (1f / count);
            for (int k = 0; k < count; k++)
                f.Points[k] = f.Points[k] - mean;
            if (island)
            {
                int at = Math.Clamp((int)((islandAt + 1) * 0.5f * (count - 1)), 0, count - 1);
                f.HasIsland = true;
                f.Island = f.Points[at];
                f.IslandRadius = f.HalfWidths[at] * islandSize;
            }
            return f;
        }

        // Obraca kształt (oś od początku do końca wzdłuż kierunku dir) i przesuwa o offset.
        static void PlaceOxbow(OxbowForm f, Vec2 dir, Vec2 offset)
        {
            var chord = f.Points[f.Points.Length - 1] - f.Points[0];
            float angle = MathF.Atan2(dir.Y, dir.X) - MathF.Atan2(chord.Y, chord.X);
            float c = MathF.Cos(angle), sn = MathF.Sin(angle);
            Vec2 Turn(Vec2 q) => new Vec2(q.X * c - q.Y * sn, q.X * sn + q.Y * c) + offset;
            for (int k = 0; k < f.Points.Length; k++)
                f.Points[k] = Turn(f.Points[k]);
            if (f.HasIsland)
                f.Island = Turn(f.Island);
        }

        // Odległość od brzegu starorzecza w metrach: ujemna w wodzie, dodatnia na lądzie (też na wysepce).
        // hwNear: szerokość koryta w najbliższym miejscu (do głębokości).
        static float OxbowEdge(OxbowForm f, float x, float z, int s, out float hwNear)
        {
            float best = float.MaxValue;
            hwNear = 1;
            for (int k = 0; k < f.Points.Length; k++)
            {
                float hw = f.HalfWidths[k];
                if (hw < 0.3f)
                    continue;
                float dx = f.Points[k].X - x, dz = f.Points[k].Y - z;
                float e = MathF.Sqrt(dx * dx + dz * dz) - hw;
                if (e < best)
                {
                    best = e;
                    hwNear = hw;
                }
            }
            if (f.HasIsland)
            {
                float dx = f.Island.X - x, dz = f.Island.Y - z;
                float ri = f.IslandRadius * (1 + (Noise.Fbm(x / 5f, z / 5f, s + 805, 2) - 0.5f) * 0.6f);
                best = MathF.Max(best, ri - MathF.Sqrt(dx * dx + dz * dz));
            }
            return best + (Noise.Fbm(x / f.WobbleScale, z / f.WobbleScale, s + 801, 2) - 0.5f) * 2 * f.WobbleAmp;
        }

        static bool TryOxbow(MapData map, MapRandom r)
        {
            if (map.Rivers.Count == 0)
                return false;
            var river = map.Rivers[r.Next(map.Rivers.Count)];
            int n = river.Points.Count;
            int at = (int)(n * r.Range(0.1f, 0.9f));
            if (at < 6 || at > n - 7)
                return false;
            var p = river.Points[at];
            if (!Inside(p, EdgeMargin))
                return false;
            // Tylko w płaskim, szerokim odcinku doliny.
            if (MapGenerator.BankGentleness(map.NoiseSeed, p.X, p.Y) < 0.65f)
                return false;

            var dir = river.Points[at + 6] - river.Points[at - 6];
            dir = dir * (1f / MathF.Max(dir.Length, 0.001f));
            float side = r.NextFloat() < 0.5f ? -1 : 1;
            var normal = new Vec2(-dir.Y, dir.X) * side;
            var form = MakeOxbowForm(r);
            PlaceOxbow(form, dir, new Vec2(0, 0));
            // Najbliższa rzece część starorzecza ok. 22 m od brzegu rzeki.
            float nearest = float.MaxValue;
            foreach (var q in form.Points)
                nearest = MathF.Min(nearest, q.X * normal.X + q.Y * normal.Y);
            var offset = p + normal * (river.HalfWidths[at] + 22f + form.MaxHalfWidth - nearest);
            for (int k = 0; k < form.Points.Length; k++)
                form.Points[k] = form.Points[k] + offset;
            if (form.HasIsland)
                form.Island = form.Island + offset;

            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var q in form.Points)
            {
                minX = MathF.Min(minX, q.X); maxX = MathF.Max(maxX, q.X);
                minZ = MathF.Min(minZ, q.Y); maxZ = MathF.Max(maxZ, q.Y);
            }
            float margin = form.MaxHalfWidth + 26f;
            if (!Inside(new Vec2(minX - margin, minZ - margin), EdgeMargin * 0.5f) ||
                !Inside(new Vec2(maxX + margin, maxZ + margin), EdgeMargin * 0.5f))
                return false;
            // Szybkie sprawdzenie wzdłuż dawnego koryta, zanim policzymy cały kształt (to drogie).
            for (int k = 0; k < form.Points.Length; k += 3)
            {
                int i = MapData.Index(Cell(form.Points[k].X), Cell(form.Points[k].Y));
                if (map.Types[i] != TerrainType.Meadow || map.WaterDepth[i] > 0 || map.Wetland[i] != WetlandKind.None ||
                    map.Heights[i] - river.Levels[at] > 3.5f)
                    return false;
            }
            int x0 = Cell(minX - margin), x1 = Cell(maxX + margin), z0 = Cell(minZ - margin), z1 = Cell(maxZ + margin);
            int s = map.NoiseSeed;

            // Sprawdzamy miejsce: łąka, nisko nad rzeką, bez wody i innych mokradeł w pobliżu.
            float lowest = float.MaxValue;
            for (int z = z0; z <= z1; z += 2)
            for (int x = x0; x <= x1; x += 2)
            {
                int i = MapData.Index(x, z);
                if (map.Wetland[i] != WetlandKind.None)
                    return false;
                if (OxbowEdge(form, x + 0.5f, z + 0.5f, s, out _) < 8f)
                {
                    if (map.Types[i] != TerrainType.Meadow || map.WaterDepth[i] > 0)
                        return false;
                    if (map.Heights[i] - river.Levels[at] > 3.5f)
                        return false;
                    lowest = MathF.Min(lowest, map.Heights[i]);
                }
            }
            if (lowest == float.MaxValue)
                return false;

            // Lustro jest płaskie (jedna wysokość dla całego starorzecza, także dla każdego oczka z łańcucha).
            float surface = lowest - 0.2f;
            float maxDepth = r.Range(0.9f, 1.5f);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = MapData.Index(x, z);
                float px = x + 0.5f, pz = z + 0.5f;
                float e = OxbowEdge(form, px, pz, s, out float hwNear);
                if (e < 0)
                {
                    // Woda: najgłębiej w środku pasa, płyciej przy brzegu.
                    float ground = surface - 0.05f - maxDepth * Noise.SmoothStep(0, 0.8f * MathF.Max(hwNear, 1.5f), -e);
                    map.Heights[i] = MathF.Min(map.Heights[i], ground);
                    map.StillWater[i] = surface - map.Heights[i];
                    map.Wetland[i] = WetlandKind.Oxbow;
                    map.Forest[i] = 0;
                    map.Ground[i] = GroundKind.WetMeadow;
                }
                else
                {
                    // Łagodny brzeg (ok. 6 m), a dalej pas wierzb i olch.
                    float bankOut = e;
                    if (bankOut < 6f)
                        map.Heights[i] = MathF.Min(map.Heights[i],
                            surface + 0.1f + (map.Heights[i] - surface - 0.1f) * Noise.SmoothStep(0, 6f, bankOut));
                    // Oczko leży na polanie: tuż przy wodzie bez drzew, dalej rzadki pas wierzb i olch
                    // (zastępuje las, który rósł tu wcześniej, żeby nie zarósł wody).
                    if (bankOut < 24f && map.Wetland[i] == WetlandKind.None)
                    {
                        map.Ground[i] = GroundKind.WetMeadow;
                        float trees = Noise.Fbm(px / 30f, pz / 30f, s + 802, 2);
                        map.Forest[i] = bankOut > 5f && trees > 0.45f ? (byte)1 : (byte)0;
                    }
                }
            }
            float extent = MathF.Max(maxX - minX, maxZ - minZ) * 0.5f;
            map.Wetlands.Add(new WetlandData { Kind = WetlandKind.Oxbow, X = (minX + maxX) * 0.5f, Z = (minZ + maxZ) * 0.5f, Radius = extent });
            return true;
        }

        // --- Ols -------------------------------------------------------------------------------

        static bool TryCarr(MapData map, float[] water, int wc, MapRandom r, bool awayFromRiver)
        {
            int wn = N / wc;
            float cx = r.Range(EdgeMargin, N - EdgeMargin), cz = r.Range(EdgeMargin, N - EdgeMargin);
            int ci = MapData.Index(Cell(cx), Cell(cz));
            var g = map.Ground[ci];
            if (map.Types[ci] != TerrainType.Meadow || map.WaterDepth[ci] > 0 || map.Wetland[ci] != WetlandKind.None)
                return false;
            if (g != GroundKind.WetMeadow && g != GroundKind.FertileMeadow)
                return false;
            // Wilgotne miejsce: przy rzece albo na skraju lasu.
            float toWater = water[Math.Min(Cell(cz) / wc, wn - 1) * wn + Math.Min(Cell(cx) / wc, wn - 1)];
            bool nearForest = NearForest(map, cx, cz, 60f);
            if (awayFromRiver)
            {
                // Z dala od rzeki: wilgotne zagłębienie, czyli miejsce niższe niż teren wokół, albo skraj lasu.
                if (toWater < CarrAwayMeters || (!nearForest && !InHollow(map, cx, cz, 80f, 0.5f)))
                    return false;
            }
            else if (toWater > 160f && !nearForest)
                return false;

            float radius = r.Range(25f, 65f);
            var form = MakeCarrForm(r, cx, cz, radius);
            float reach = form.A * 1.5f;
            int x0 = Cell(cx - reach), x1 = Cell(cx + reach), z0 = Cell(cz - reach), z1 = Cell(cz + reach);
            int s = map.NoiseSeed;
            // Płasko i bez wody, gór ani innych mokradeł.
            float low = float.MaxValue, high = float.MinValue;
            for (int z = z0; z <= z1; z += 2)
            for (int x = x0; x <= x1; x += 2)
            {
                int i = MapData.Index(x, z);
                if (Shape(form, x + 0.5f, z + 0.5f, s) > 1.3f)
                    continue;
                var t = map.Types[i];
                if (t != TerrainType.Meadow || map.WaterDepth[i] > 0 || map.Wetland[i] != WetlandKind.None)
                    return false;
                if (Shape(form, x + 0.5f, z + 0.5f, s) <= 1f)
                {
                    low = MathF.Min(low, map.Heights[i]);
                    high = MathF.Max(high, map.Heights[i]);
                }
            }
            if (high - low > (awayFromRiver ? 4f : 2.5f))
                return false;

            float surface = low + 0.15f;
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = MapData.Index(x, z);
                float px = x + 0.5f, pz = z + 0.5f;
                float shape = Shape(form, px, pz, s);
                if (shape <= 1f)
                {
                    map.Wetland[i] = WetlandKind.AlderCarr;
                    map.Ground[i] = GroundKind.WetMeadow;
                    // Płaty płytkiej, ciemnej wody między olchami (nie przy samym skraju). Przy wodzie olchy rzadsze,
                    // żeby korony jej nie zakryły.
                    float wet = CarrWater(form, px, pz, s, out bool nearWater) * Noise.SmoothStep(1f, 0.75f, shape);
                    map.Forest[i] = nearWater ? (byte)1 : (byte)2;
                    if (wet > 0 && map.Heights[i] - surface < 0.8f)
                    {
                        float ground = surface - 0.05f - 0.3f * wet;
                        // Na skraju płatu dno łagodnie dochodzi do gruntu.
                        float h = map.Heights[i] + (ground - map.Heights[i]) * Noise.SmoothStep(0f, 0.35f, wet);
                        map.Heights[i] = MathF.Min(map.Heights[i], h);
                        if (surface - map.Heights[i] > 0.02f)
                            map.StillWater[i] = surface - map.Heights[i];
                    }
                }
                else if (shape <= 1.4f)
                {
                    // Skraj: ols przechodzi w zwykły las (rzadszy).
                    if (Noise.Fbm(px / 20f, pz / 20f, s + 812, 2) > 0.42f)
                        map.Forest[i] = Math.Max(map.Forest[i], (byte)1);
                }
            }
            DrainSpills(map, x0, x1, z0, z1); // płaty wody nie stoją ponad lądem obok
            map.Wetlands.Add(new WetlandData { Kind = WetlandKind.AlderCarr, X = cx, Z = cz, Radius = radius });
            return true;
        }

        // Kształt olsu (decyzja gracza: nieregularny i wydłużony, nie okrągły): wygięta elipsa w losowym kierunku
        // z poszarpanym skrajem. Woda między olchami w kilku skalach: od małych kałuż przez oczka różnej wielkości
        // po rozgałęzione rozlewiska; proporcje są losowe dla każdego olsu.
        sealed class CarrForm
        {
            public float X, Z, Cos, Sin, A, B, Bend, Ragged;
            public float PoolScale, PoolThreshold, Branch, BranchScale, Puddles;
        }

        static CarrForm MakeCarrForm(MapRandom r, float cx, float cz, float radius)
        {
            float angle = r.Range(0f, MathF.PI);
            float aspect = r.Range(1.4f, 3f);
            return new CarrForm
            {
                X = cx, Z = cz, Cos = MathF.Cos(angle), Sin = MathF.Sin(angle),
                A = radius * MathF.Sqrt(aspect), B = radius / MathF.Sqrt(aspect),
                Bend = r.Range(-0.6f, 0.6f), Ragged = r.Range(0.45f, 0.9f),
                PoolScale = r.Range(10f, 34f), PoolThreshold = r.Range(0.5f, 0.6f),
                Branch = r.NextFloat() < 0.5f ? r.Range(0.6f, 1f) : 0f, BranchScale = r.Range(25f, 50f),
                Puddles = r.Range(0f, 1f),
            };
        }

        // 0 w środku olsu, 1 na skraju.
        static float Shape(CarrForm f, float x, float z, int s)
        {
            float dx = x - f.X, dz = z - f.Z;
            float u = dx * f.Cos + dz * f.Sin, v = -dx * f.Sin + dz * f.Cos;
            v -= f.Bend * u * u / f.A;
            float d = MathF.Sqrt(u * u / (f.A * f.A) + v * v / (f.B * f.B));
            return d + (Noise.Fbm(x / 28f, z / 28f, s + 813, 3) - 0.5f) * f.Ragged;
        }

        // Ile wody (0..1) w danym miejscu olsu. nearWater: blisko wody (tam olchy rzadsze).
        static float CarrWater(CarrForm f, float x, float z, int s, out bool nearWater)
        {
            float blob = Noise.Fbm(x / f.PoolScale, z / f.PoolScale, s + 811, 3);
            float pools = Noise.SmoothStep(f.PoolThreshold, f.PoolThreshold + 0.1f, blob);
            // Rozgałęzione rozlewiska: wąskie odnogi (grzbiety szumu) wychodzące od większych płatów.
            float ridge = Noise.Ridged(x / f.BranchScale, z / f.BranchScale, s + 814, 3);
            float branches = f.Branch * Noise.SmoothStep(0.62f, 0.72f, ridge)
                             * Noise.SmoothStep(f.PoolThreshold - 0.14f, f.PoolThreshold - 0.04f, blob);
            // Drobne kałuże.
            float puddles = f.Puddles * Noise.SmoothStep(0.7f, 0.76f, Noise.Fbm(x / 6f, z / 6f, s + 815, 2));
            float wet = MathF.Max(pools, MathF.Max(branches, puddles));
            nearWater = wet > 0 || blob > f.PoolThreshold - 0.06f;
            return wet;
        }

        const float CarrAwayMeters = 300f; // ols "z dala od rzeki" leży co najmniej tyle od wody

        // Czy punkt leży w zagłębieniu: wyraźnie niżej niż średnio teren w promieniu reach.
        static bool InHollow(MapData map, float x, float z, float reach, float meters) =>
            Hollowness(map, x, z, reach) > meters;

        static bool NearForest(MapData map, float x, float z, float reach)
        {
            for (float dz = -reach; dz <= reach; dz += 10)
            for (float dx = -reach; dx <= reach; dx += 10)
                if (map.Forest[MapData.Index(Cell(x + dx), Cell(z + dz))] > 0)
                    return true;
            return false;
        }

        static bool Inside(Vec2 p, float margin) =>
            p.X > margin && p.Y > margin && p.X < N - margin && p.Y < N - margin;

        static int Cell(float meters) => Math.Clamp((int)MathF.Floor(meters), 0, N - 1);
    }
}

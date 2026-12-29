// Rysuje wodę: rzeki na mapie i w okolicy za brzegiem.
// To tylko obraz. Ile i gdzie jest wody, mówi symulacja (MapData.WaterDepth, rodzaje terenu okolicy).
//
// Woda to siatka (na mapie co 2 m, w okolicy co 8 i 32 m) pocięta na kawałki. Każdy wierzchołek zna:
//   - wysokość lustra wody (lustro rzeki łagodnie opada z biegiem),
//   - kierunek i prędkość nurtu (decyzja gracza: „żeby woda zachowywała się naturalnie”):
//       rzeki płyną wzdłuż koryta, szybciej w wąskich, stromych i w głębokim nurcie, wolniej przy brzegu,
//   - siłę nurtu do wyglądu (piana, smugi, zmarszczki), niezależną od tego, jak szybko płynie obraz wody,
//   - ile piany ma być przy brzegu i jasność (za granicą mapy woda jest przyciemniona jak teren).
// Siatka wychodzi o jedno pole za wodę, a resztę brzegu zakrywa teren. Brzeg zmiękcza shader (Osada/Water).
using System.Collections.Generic;
using Osada.Simulation.Core;
using Osada.Simulation.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Osada.View
{
    public sealed partial class WaterView
    {
        const float MapStep = 2f;          // m między wierzchołkami wody na mapie
        const int ChunkCells = 128;        // pól siatki na bok jednego kawałka
        // [decyzja gracza 2026-12-29] Nurt 1,75 raza szybszy niż wcześniej (było 0,9 m/s) i zależny od spadku rzeki.
        // [propozycja Claude] Prędkość rośnie z pierwiastkiem spadku, jak w prawdziwej rzece.
        const float RiverSpeed = 0.9f * 1.75f;    // m/s w nurcie rzeki średniej szerokości o typowym spadku
        const float TypicalSlope = 0.0033f;       // m na m: typowy spadek rzeki na mapie
        const float MinSlopeFactor = 0.7f, MaxSlopeFactor = 1.6f;
        // Piana, smugi i zmarszczki zostają takie, jak zatwierdził gracz: ich siłę liczymy z prędkości sprzed zmiany.
        const float LookSpeed = 0.9f;
        const float RiverFoam = 1f;        // ile piany przy brzegu (0..1)
        const int NormalMapSize = 256;

        readonly Transform root;
        readonly Material material;
        readonly List<Object> owned;

        public WaterView(Transform parent, Material waterMaterial, List<Object> ownedAssets)
        {
            root = new GameObject("Water").transform;
            root.SetParent(parent, false);
            owned = ownedAssets;
            material = Own(new Material(waterMaterial) { name = "Water (instance)" });
            material.SetTexture("_NormalMap", Own(BuildWaveNormals(NormalMapSize)));
        }

        T Own<T>(T asset) where T : Object
        {
            owned.Add(asset);
            return asset;
        }

        // --- Mapa ------------------------------------------------------------------------------

        public void AddMap(MapData map, Surroundings world)
        {
            int count = (int)(MapData.SizeMeters / MapStep) + 1;
            var grid = new WaterGrid(count, 0, MapStep, map.HeightAt);
            // [decyzja gracza] Rzeka płynąca przy bagnie nabiera trochę jego barwy (ciemniejsza, bardziej
            // zielonkawa woda), płynnie: najmocniej tuż przy bagnie, a ok. 80 m dalej już zwykła rzeka.
            var swampLook = SwampLook(map, count);
            var lakeLook = LakeLook(map, count, LakeStill, swampLook, out var lakeShare);
            var fords = FordField.Build(map);
            grid.Lips = Lips(map);
            grid.Ford = new float[count * count];
            int n = MapData.Resolution;
            for (int gz = 0; gz < count; gz++)
            for (int gx = 0; gx < count; gx++)
            {
                // Wierzchołek jest mokry, jeśli w pobliskich komórkach (3×3 m) jest woda. Dzięki temu
                // brzeg wody nie gubi się między wierzchołkami.
                int cx = Mathf.Min((int)(gx * MapStep), n - 1), cz = Mathf.Min((int)(gz * MapStep), n - 1);
                float surface = float.MinValue;
                int wettest = -1;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= n || z >= n)
                        continue;
                    int i = MapData.Index(x, z);
                    float depth = WaterHere(map, i);
                    if (depth <= 0)
                        continue;
                    float s = map.Heights[i] + depth;
                    if (s > surface)
                    {
                        surface = s;
                        wettest = i;
                    }
                }
                if (wettest < 0)
                    continue;
                // Wierzchołek nad wodą ma dokładnie lustro swojej komórki (płaska tafla). Wcześniej brał lustro
                // z sąsiedztwa, ale nie wyżej niż grunt plus głębokość płytkiej komórki przy brzegu, więc nad
                // głębokim nurtem zapadał się o 1–3 m: na wodzie były fałdy, rynny i pochyłe płaty.
                // Wierzchołek na brzegu (sucha komórka) zostaje tuż pod gruntem, żeby woda nie wisiała nad zboczem.
                int own = MapData.Index(cx, cz);
                float ownDepth = WaterHere(map, own);
                if (ownDepth > 0)
                    surface = map.Heights[own] + ownDepth;
                else
                    surface = Mathf.Min(surface, map.HeightAt(gx * MapStep, gz * MapStep) - 0.02f);
                // Przy krawędzi wodospadu lustro wynika z samej linii progu, żeby rzeka dała się równo przeciąć (Build).
                if (NearLip(grid.Lips, gx * MapStep, gz * MapStep, out var lip, out float overLip))
                {
                    surface = overLip < 0 ? lip.Top : lip.Bottom;
                    if (ownDepth <= 0)
                        surface = Mathf.Min(surface, map.HeightAt(gx * MapStep, gz * MapStep) - 0.02f);
                }

                // W nurcie szybciej, przy brzegu (płytko) wolniej.
                float depthFactor = 0.3f + 0.7f * Mathf.Clamp01(map.WaterDepth[wettest] / 2.5f);
                var river = RiverFlow(world, gx * MapStep, gz * MapStep, out float slopeFactor) * depthFactor;
                float ford = FordField.At(fords, gx * MapStep, gz * MapStep);
                grid.Ford[gz * count + gx] = ford;
                // [decyzja gracza] W przełomie rzeka żyje: nurt szybszy, a co kilkadziesiąt metrów bystrzyna z białą wodą.
                float gorge = map.GorgeAt(gx * MapStep, gz * MapStep);
                if (gorge > 0.05f)
                {
                    float rapids = Mathf.PerlinNoise(gx * MapStep / 23f + 31.7f, gz * MapStep / 23f + 12.3f);
                    river *= 1 + gorge * (0.5f + 1.6f * Mathf.SmoothStep(0.55f, 0.8f, rapids));
                }
                // Woda jeziora stoi: nurt rzeki zanika razem z jej kolorem.
                float moving = 1 - lakeShare[gz * count + gx];
                var flow = river * (RiverSpeed * slopeFactor);
                float look = river.magnitude * LookSpeed;
                FallRush(map, gx * MapStep, gz * MapStep, ref flow, ref look);
                flow *= moving;
                look *= moving;
                // Gdzie rzeka wpada do jeziora, nie ma piany przy brzegu: woda rzeki przechodzi w wodę jeziora.
                grid.SetWet(gx, gz, surface, flow, look, RiverFoam * (1 - NearLake(map, cx, cz)));
            }
            // Jeziora są w tej samej siatce co rzeki: dwie nakładające się przezroczyste siatki
            // dawały na styku rzeki z jeziorem widoczny pas podwójnej wody.
            grid.Still = lakeLook;
            Build("MapWater", grid);
            AddStillWater(map);
            AddFalls(map, grid);
        }

        // Głębokość wody rzeki albo jeziora w komórce (m); 0 poza nimi.
        static float WaterHere(MapData map, int i) =>
            map.WaterDepth[i] > 0 ? map.WaterDepth[i]
            : map.Wetland[i] == WetlandKind.Lake ? map.StillWater[i] : 0;

        // 1 tuż przy wodzie jeziora, 0 dalej niż ok. 10 m.
        static float NearLake(MapData map, int cx, int cz)
        {
            int n = MapData.Resolution;
            float best = float.MaxValue;
            for (int dz = -10; dz <= 10; dz += 2)
            for (int dx = -10; dx <= 10; dx += 2)
            {
                int x = cx + dx, z = cz + dz;
                if (x < 0 || z < 0 || x >= n || z >= n)
                    continue;
                int i = MapData.Index(x, z);
                if (map.StillWater[i] > 0 && map.Wetland[i] == WetlandKind.Lake)
                    best = Mathf.Min(best, dx * dx + dz * dz);
            }
            return best == float.MaxValue ? 0 : 1 - Mathf.SmoothStep(0, 1, Mathf.Sqrt(best) / 10f);
        }

        // Miękka, okrągła plamka (biała, przezroczystość maleje ku brzegom).
        static Texture2D SoftDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Soft dot" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2 - 1, dy = (y + 0.5f) / size * 2 - 1;
                float a = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        // Woda stojąca (starorzecza, oczka w olsach, stawy, jeziora): płaskie lustro, bez nurtu i piany.
        // [propozycja Claude] Jezioro jest spokojne, ale jaśniejsze i mniej mętne niż mokradła i stawy.
        const float LakeStill = 0.5f;

        void AddStillWater(MapData map)
        {
            AddStillWater(map, false, "StillWater", 1f); // jeziora są w siatce rzek (AddMap)
        }

        void AddStillWater(MapData map, bool lakes, string name, float still)
        {
            int count = (int)(MapData.SizeMeters / MapStep) + 1;
            var grid = new WaterGrid(count, 0, MapStep, map.HeightAt);
            int n = MapData.Resolution;
            bool any = false;
            for (int gz = 0; gz < count; gz++)
            for (int gx = 0; gx < count; gx++)
            {
                int cx = Mathf.Min((int)(gx * MapStep), n - 1), cz = Mathf.Min((int)(gz * MapStep), n - 1);
                float surface = float.MinValue;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= n || z >= n)
                        continue;
                    int i = MapData.Index(x, z);
                    if (map.StillWater[i] > 0 && (map.Wetland[i] == WetlandKind.Lake) == lakes)
                        surface = Mathf.Max(surface, map.Heights[i] + map.StillWater[i]);
                }
                if (surface == float.MinValue)
                    continue;
                grid.SetWet(gx, gz, surface, Vector2.zero, 0, 0);
                any = true;
            }
            if (!any)
                return;
            if (lakes)
                grid.Still = LakeLook(map, count, still, null, out _);
            Build(name, grid, still);
        }

        // [decyzja gracza] Woda rzeki i jeziora mieszają się naturalnie: przy ujściu woda jeziora ma barwę
        // tej rzeki, która do niego wpada (także zabarwionej przez bagno), a dalej od ujścia płynnie przechodzi
        // w spokojną wodę jeziora. [liczby: propozycja Claude] Mieszanie na ok. 90 m, a barwa rzeki rozmyta
        // na ok. 30 m, żeby między dwiema rzekami o różnej barwie (np. wpływ przy bagnie, wypływ bez) nie było
        // ostrej linii.
        const float LakeMixMeters = 90f;
        const int RiverTintBlurCells = 8;   // promień rozmycia barwy rzeki (w wierzchołkach po 2 m), dwa przejścia

        // riverLook: barwa wody rzeki w każdym wierzchołku (null = zwykła rzeka). lakeShare: ile w danym
        // miejscu jest już wody jeziora (0 = sama rzeka, 1 = samo jezioro); nurt rzeki zanika razem z nią.
        static float[] LakeLook(MapData map, int count, float lakeStill, float[] riverLook, out float[] lakeShare)
        {
            var carried = new float[count * count];
            var dist = DistanceFrom(map, count, i => map.WaterDepth[i] > 0, riverLook, carried);
            if (riverLook != null)
                Blur(carried, count, RiverTintBlurCells);
            var look = new float[count * count];
            lakeShare = new float[count * count];
            for (int i = 0; i < look.Length; i++)
            {
                float share = Mathf.SmoothStep(0, 1, Mathf.Clamp01(dist[i] / LakeMixMeters));
                lakeShare[i] = share;
                look[i] = Mathf.Lerp(carried[i], lakeStill, share);
            }
            return look;
        }

        // Rozmycie pudełkowe (dwa przejścia w każdym kierunku): wynik jest gładki i bez ostrych krawędzi.
        static void Blur(float[] v, int count, int radius)
        {
            var tmp = new float[v.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int z = 0; z < count; z++)
                    BlurLine(v, tmp, z * count, 1, count, radius);
                for (int x = 0; x < count; x++)
                    BlurLine(tmp, v, x, count, count, radius);
            }
        }

        static void BlurLine(float[] src, float[] dst, int start, int stride, int length, int radius)
        {
            float sum = 0;
            int lo = 0, hi = -1;
            for (int k = 0; k < length; k++)
            {
                int from = Mathf.Max(0, k - radius), to = Mathf.Min(length - 1, k + radius);
                while (hi < to) sum += src[start + ++hi * stride];
                while (lo < from) sum -= src[start + lo++ * stride];
                dst[start + k * stride] = sum / (to - from + 1);
            }
        }

        // [propozycja Claude] Ile barwy bagna ma woda rzeki: 0,4 (z 1 dla wody bagna) tuż przy bagnie,
        // zanika na ok. 80 m. Bagno to cały jego obszar (także mokra łąka między oczkami).
        const float SwampTint = 0.4f;
        const float SwampMixMeters = 80f;

        static float[] SwampLook(MapData map, int count)
        {
            var look = new float[count * count];
            bool any = false;
            foreach (var w in map.Wetlands)
                any |= w.Kind == WetlandKind.Swamp;
            if (!any)
                return look;
            var dist = DistanceFrom(map, count, i => map.Wetland[i] == WetlandKind.Swamp);
            for (int i = 0; i < look.Length; i++)
                look[i] = SwampTint * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(dist[i] / SwampMixMeters)));
            return look;
        }

        // Odległość (m) każdego wierzchołka siatki wody od najbliższej komórki, która spełnia warunek.
        // Jeśli podano value i carried, carried dostaje wartość value z najbliższego wierzchołka źródła.
        static float[] DistanceFrom(MapData map, int count, System.Func<int, bool> source,
                                    float[] value = null, float[] carried = null)
        {
            int n = MapData.Resolution;
            var dist = new float[count * count];
            for (int gz = 0; gz < count; gz++)
            for (int gx = 0; gx < count; gx++)
            {
                int cx = Mathf.Min((int)(gx * MapStep), n - 1), cz = Mathf.Min((int)(gz * MapStep), n - 1);
                bool hit = false;
                for (int dz = -1; dz <= 1 && !hit; dz++)
                for (int dx = -1; dx <= 1 && !hit; dx++)
                {
                    int x = cx + dx, z = cz + dz;
                    if (x >= 0 && z >= 0 && x < n && z < n && source(MapData.Index(x, z)))
                        hit = true;
                }
                int vi = gz * count + gx;
                dist[vi] = hit ? 0 : float.MaxValue;
                if (hit && value != null && carried != null)
                    carried[vi] = value[vi];
            }
            // Odległość (dwa przejścia po siatce, kroki proste i ukośne).
            float straight = MapStep, diagonal = MapStep * 1.4142f;
            void Try(int i, int j, float step)
            {
                float d = dist[j] + step;
                if (d < dist[i])
                {
                    dist[i] = d;
                    if (carried != null)
                        carried[i] = carried[j];
                }
            }
            for (int z = 0; z < count; z++)
            for (int x = 0; x < count; x++)
            {
                int i = z * count + x;
                if (x > 0) Try(i, i - 1, straight);
                if (z > 0)
                {
                    Try(i, i - count, straight);
                    if (x > 0) Try(i, i - count - 1, diagonal);
                    if (x < count - 1) Try(i, i - count + 1, diagonal);
                }
            }
            for (int z = count - 1; z >= 0; z--)
            for (int x = count - 1; x >= 0; x--)
            {
                int i = z * count + x;
                if (x < count - 1) Try(i, i + 1, straight);
                if (z < count - 1)
                {
                    Try(i, i + count, straight);
                    if (x < count - 1) Try(i, i + count + 1, diagonal);
                    if (x > 0) Try(i, i + count - 1, diagonal);
                }
            }
            return dist;
        }

        // --- Okolica ---------------------------------------------------------------------------

        public void AddBackdrop(string name, MapBackdrop backdrop, Surroundings world)
        {
            var grid = new WaterGrid(backdrop.Samples, backdrop.Origin, backdrop.Spacing, backdrop.HeightAt);
            for (int iz = 0; iz < backdrop.Samples; iz++)
            for (int ix = 0; ix < backdrop.Samples; ix++)
            {
                if (backdrop.IsHidden(ix, iz))
                {
                    grid.Block(ix, iz); // pod dokładniejszym terenem ma już swoją wodę
                    continue;
                }
                var t = backdrop.Types[iz * backdrop.Samples + ix];
                if (t != TerrainType.DeepWater && t != TerrainType.ShallowWater)
                    continue;
                float x = backdrop.Origin + ix * backdrop.Spacing, z = backdrop.Origin + iz * backdrop.Spacing;
                var river = RiverFlow(world, x, z, out float slopeFactor) * 0.8f;
                grid.SetWet(ix, iz, backdrop.WaterSurface[iz * backdrop.Samples + ix], river * (RiverSpeed * slopeFactor),
                    river.magnitude * LookSpeed, RiverFoam);
            }
            Build(name, grid);
        }

        // --- Nurt ------------------------------------------------------------------------------

        // Nurt rzeki: wzdłuż najbliższej rzeki. Wąska rzeka płynie szybciej niż szeroka (ta sama ilość wody).
        // Wynik bez jednostki (1 = rzeka średniej szerokości), slopeFactor: o ile szybciej płynie przez spadek.
        static Vector2 RiverFlow(Surroundings world, float x, float z, out float slopeFactor)
        {
            float best = float.MaxValue, halfWidth = 8f, slope = TypicalSlope;
            Vec2 dir = default;
            foreach (var river in world.Rivers)
            {
                float d = river.Sample(x, z, river.MaxHalfWidth + 40f, out _, out Vec2 direction, out float width, out _, out float fall);
                if (d < best)
                {
                    best = d;
                    dir = direction;
                    halfWidth = width;
                    slope = fall;
                }
            }
            float widthFactor = Mathf.Clamp(8f / halfWidth, 0.6f, 1.5f);
            slopeFactor = Mathf.Clamp(Mathf.Sqrt(slope / TypicalSlope), MinSlopeFactor, MaxSlopeFactor);
            return new Vector2(dir.X, dir.Y) * widthFactor;
        }

        // --- Siatka ----------------------------------------------------------------------------

        sealed class WaterGrid
        {
            public readonly int Count;      // wierzchołków na bok
            public readonly float Origin, Spacing;
            public readonly float[] Surface; // NaN: brak wody
            public readonly Vector2[] Flow;  // nurt (m/s): jak szybko płynie obraz wody
            public readonly float[] Look;    // siła nurtu do piany, smug i zmarszczek (m/s w skali sprzed 2026-12-29)
            public List<WaterfallStep> Lips; // krawędzie wodospadów, na których siatka jest przecięta; null: brak
            public float[] Ford;   // 0..1: bród (jaśniejsza, pomarszczona woda z pianą na kamieniach); null: bez brodów
            public readonly float[] Foam;    // ile piany przy brzegu 0..1
            public readonly bool[] Wet;      // prawdziwa woda (a nie brzeg dodany wokół niej)
            public readonly bool[] Blocked;  // pod dokładniejszym terenem
            public float[] Still;            // wygląd wody stojącej w wierzchołku (null: jeden dla całej siatki)
            readonly System.Func<float, float, float> ground;

            public WaterGrid(int count, float origin, float spacing, System.Func<float, float, float> groundAt)
            {
                ground = groundAt;
                Count = count;
                Origin = origin;
                Spacing = spacing;
                Surface = new float[count * count];
                Flow = new Vector2[count * count];
                Look = new float[count * count];
                Foam = new float[count * count];
                Wet = new bool[count * count];
                Blocked = new bool[count * count];
                for (int i = 0; i < Surface.Length; i++)
                    Surface[i] = float.NaN;
            }

            public void SetWet(int x, int z, float surface, Vector2 flow, float look, float foam)
            {
                int i = z * Count + x;
                Surface[i] = surface;
                Flow[i] = flow;
                Look[i] = look;
                Foam[i] = foam;
                Wet[i] = true;
            }

            // Nurt, siła nurtu do wyglądu i ilość piany w dowolnym miejscu (średnia z czterech wierzchołków, które mają wodę).
            public Vector4 WaterAt(float wx, float wz)
            {
                float gx = (wx - Origin) / Spacing, gz = (wz - Origin) / Spacing, total = 0;
                int x0 = Mathf.Clamp((int)gx, 0, Count - 2), z0 = Mathf.Clamp((int)gz, 0, Count - 2);
                var sum = Vector4.zero;
                for (int k = 0; k < 4; k++)
                {
                    int x = x0 + (k & 1), z = z0 + (k >> 1), i = z * Count + x;
                    if (float.IsNaN(Surface[i]))
                        continue;
                    float w = Mathf.Max(0, 1 - Mathf.Abs(gx - x)) * Mathf.Max(0, 1 - Mathf.Abs(gz - z)) + 0.0001f;
                    sum += new Vector4(Flow[i].x, Flow[i].y, Look[i], Foam[i]) * w;
                    total += w;
                }
                return total > 0 ? sum / total : Vector4.zero;
            }

            public void Block(int x, int z) => Blocked[z * Count + x] = true;

            // Dokłada jedno pole brzegu wokół wody: lustro z najwyższego mokrego sąsiada, ale nie wyżej
            // niż tuż pod gruntem, żeby na zboczu woda nie wisiała nad terenem.
            public void Grow()
            {
                for (int z = 0; z < Count; z++)
                for (int x = 0; x < Count; x++)
                {
                    int i = z * Count + x;
                    if (Wet[i] || Blocked[i])
                        continue;
                    float s = float.MinValue;
                    Vector2 flow = default;
                    float look = 0, foam = 0, still = 0;
                    for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, nz = z + dz;
                        if (nx < 0 || nz < 0 || nx >= Count || nz >= Count)
                            continue;
                        int j = nz * Count + nx;
                        if (Wet[j] && Surface[j] > s)
                        {
                            s = Surface[j];
                            flow = Flow[j];
                            look = Look[j];
                            foam = Foam[j];
                            still = Still != null ? Still[j] : 0;
                        }
                    }
                    if (s > float.MinValue)
                    {
                        if (Lips != null && NearLip(Lips, Origin + x * Spacing, Origin + z * Spacing, out var lip, out float overLip))
                            s = overLip < 0 ? lip.Top : lip.Bottom;
                        Surface[i] = Mathf.Min(s, ground(Origin + x * Spacing, Origin + z * Spacing) - 0.05f);
                        Flow[i] = flow;
                        Look[i] = look;
                        Foam[i] = foam;
                        if (Still != null)
                            Still[i] = still;
                    }
                }
            }
        }

        // still: 0 = rzeka, 1 = woda stojąca ciemna i mętna (mokradła, stawy), pośrodku spokojne jezioro.
        void Build(string name, WaterGrid grid, float still = 0)
        {
            grid.Grow();
            int cells = grid.Count - 1;
            var vertices = new List<Vector3>();
            var flows = new List<Vector2>();
            var extras = new List<Vector2>();
            var colors = new List<Color32>();
            var triangles = new List<int>();
            var index = new Dictionary<int, int>();

            for (int cz0 = 0; cz0 < cells; cz0 += ChunkCells)
            for (int cx0 = 0; cx0 < cells; cx0 += ChunkCells)
            {
                vertices.Clear();
                flows.Clear();
                extras.Clear();
                colors.Clear();
                triangles.Clear();
                index.Clear();

                int Vertex(int x, int z)
                {
                    int i = z * grid.Count + x;
                    if (index.TryGetValue(i, out int v))
                        return v;
                    v = vertices.Count;
                    float wx = grid.Origin + x * grid.Spacing, wz = grid.Origin + z * grid.Spacing;
                    vertices.Add(new Vector3(wx, grid.Surface[i], wz));
                    flows.Add(grid.Flow[i]);
                    extras.Add(new Vector2(grid.Ford != null ? grid.Ford[i] : 0f, grid.Look[i]));
                    byte shade = (byte)(MapView.OutsideShade(wx, wz) * 255);
                    byte foam = (byte)(grid.Foam[i] * 255);
                    float look = grid.Still != null ? grid.Still[i] : still;
                    colors.Add(new Color32(shade, foam, (byte)(look * 255), grid.Wet[i] ? (byte)255 : (byte)0));
                    index.Add(i, v);
                    return v;
                }

                // Czy oczko siatki leży tuż nad krawędzią wodospadu albo jest przez nią przecięte.
                bool AtLip(int x, int z, out WaterfallStep lip)
                {
                    float wx = grid.Origin + x * grid.Spacing, wz = grid.Origin + z * grid.Spacing;
                    if (!NearLip(grid.Lips, wx, wz, out lip, out _))
                        return false;
                    float low = float.MaxValue, high = float.MinValue;
                    for (int k = 0; k < 4; k++)
                    {
                        float over = (wx + (k & 1) * grid.Spacing - lip.X) * lip.DirX + (wz + (k >> 1) * grid.Spacing - lip.Z) * lip.DirZ;
                        low = Mathf.Min(low, over);
                        high = Mathf.Max(high, over);
                    }
                    return low < 0 && high >= -LipZone;
                }

                // Część wielokąta, w której wartość jest ujemna. level: nowe wierzchołki biorą lustro z tej strony cięcia (na progu są dwa poziomy).
                List<int> Cut(List<int> shape, System.Func<int, float> value, bool level)
                {
                    var kept = new List<int>(shape.Count + 1);
                    for (int k = 0; k < shape.Count; k++)
                    {
                        int p = shape[k], q = shape[(k + 1) % shape.Count];
                        float vp = value(p), vq = value(q);
                        if (vp < 0)
                            kept.Add(p);
                        if (vp < 0 == vq < 0)
                            continue;
                        int own = vp < 0 ? p : q;
                        var at = Vector3.Lerp(vertices[p], vertices[q], vp / (vp - vq));
                        if (level)
                            at.y = vertices[own].y;
                        kept.Add(vertices.Count);
                        vertices.Add(at);
                        flows.Add(flows[own]);
                        extras.Add(extras[own]);
                        colors.Add(colors[own]);
                    }
                    return kept;
                }

                // Trójkąt przecięty krawędzią: część nad progiem zostaje na górnym lustrze, część pod nim na dolnym. Każda kończy się
                // dokładnie na krawędzi, a między nimi wisi woda wodospadu (WaterView.Falls). Nad progiem rzeka kończy się też równo po bokach,
                // bo tuż przed krawędzią brzeg już opada i woda wisiałaby tam nad urwiskiem; dalej zagina się tafla wodospadu.
                void Split(WaterfallStep lip, int i0, int i1, int i2)
                {
                    var corner = new List<int> { Vertex(i0 % grid.Count, i0 / grid.Count), Vertex(i1 % grid.Count, i1 / grid.Count), Vertex(i2 % grid.Count, i2 / grid.Count) };
                    float Over(int v) => (vertices[v].x - lip.X) * lip.DirX + (vertices[v].z - lip.Z) * lip.DirZ;
                    float Across(int v) => -(vertices[v].x - lip.X) * lip.DirZ + (vertices[v].z - lip.Z) * lip.DirX;
                    var above = Cut(corner, Over, true);
                    // Wyżej siatka zwęża się skosem do krawędzi. Bez tego jej zapas, schowany pod brzegiem, prześwitywał przez teren tam,
                    // gdzie brzeg zaczyna opadać do kotła (zgłoszenie gracza 2026-12-29).
                    float Spare(int v) => ShoreSpare + (-Shoulder - Over(v)) * ShoreSlant;
                    var far = Cut(above, v => Over(v) + Shoulder, false);
                    Fill(Cut(Cut(far, v => Across(v) - lip.Right - Spare(v), false), v => -lip.Left - Across(v) - Spare(v), false));
                    Fill(Cut(Cut(Cut(above, v => -Shoulder - Over(v), false), v => Across(v) - lip.Right, false), v => -lip.Left - Across(v), false));
                    Fill(Cut(corner, v => -Over(v), true));
                }

                void Fill(List<int> shape)
                {
                    for (int k = 2; k < shape.Count; k++)
                    {
                        triangles.Add(shape[0]); triangles.Add(shape[k - 1]); triangles.Add(shape[k]);
                    }
                }

                int cz1 = Mathf.Min(cz0 + ChunkCells, cells), cx1 = Mathf.Min(cx0 + ChunkCells, cells);
                for (int z = cz0; z < cz1; z++)
                for (int x = cx0; x < cx1; x++)
                {
                    int a = z * grid.Count + x, b = a + 1, c = a + grid.Count, d = c + 1;
                    if (float.IsNaN(grid.Surface[a]) || float.IsNaN(grid.Surface[b])
                        || float.IsNaN(grid.Surface[c]) || float.IsNaN(grid.Surface[d]))
                        continue;
                    if (!grid.Wet[a] && !grid.Wet[b] && !grid.Wet[c] && !grid.Wet[d])
                        continue;
                    if (grid.Lips != null && AtLip(x, z, out var lip))
                    {
                        Split(lip, a, c, b);
                        Split(lip, b, c, d);
                        continue;
                    }
                    int va = Vertex(x, z), vb = Vertex(x + 1, z), vc = Vertex(x, z + 1), vd = Vertex(x + 1, z + 1);
                    triangles.Add(va); triangles.Add(vc); triangles.Add(vb);
                    triangles.Add(vb); triangles.Add(vc); triangles.Add(vd);
                }
                if (triangles.Count == 0)
                    continue;

                var mesh = Own(new Mesh { name = name });
                mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, flows);
                mesh.SetUVs(1, extras);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();

                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }
        }

        // --- Fale ------------------------------------------------------------------------------

        // Powtarzalna tekstura normalnych fal: suma kilkudziesięciu fal sinusoidalnych o całkowitych częstotliwościach,
        // dzięki czemu tekstura łączy się bez szwu na brzegach. Większe fale są silniejsze, a kierunki
        // skupiają się wokół jednego (jak od wiatru), więc nie powstaje regularna kratka.
        static Texture2D BuildWaveNormals(int size)
        {
            var random = new System.Random(1234);
            const int waveCount = 48;
            var k = new Vector2[waveCount];
            var amp = new float[waveCount];
            var phase = new float[waveCount];
            for (int w = 0; w < waveCount; w++)
            {
                int kx, kz;
                do
                {
                    kx = random.Next(-24, 25);
                    kz = random.Next(-10, 11);
                } while (kx * kx + kz * kz < 9 || kx * kx + kz * kz > 24 * 24);
                k[w] = new Vector2(kx, kz) * (2 * Mathf.PI);
                amp[w] = 1f / Mathf.Pow(k[w].magnitude, 1.6f);
                phase[w] = (float)random.NextDouble() * Mathf.PI * 2;
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "WaveNormals",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            var pixels = new Color32[size * size];
            const float slope = 6f;   // jak strome są fale w teksturze
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size, dx = 0, dy = 0;
                for (int w = 0; w < waveCount; w++)
                {
                    float c = Mathf.Cos(k[w].x * u + k[w].y * v + phase[w]) * amp[w];
                    dx += c * k[w].x;
                    dy += c * k[w].y;
                }
                var normal = new Vector3(-dx * slope / (2 * Mathf.PI), -dy * slope / (2 * Mathf.PI), 1).normalized;
                float foam = FoamNoise(u, v);
                pixels[y * size + x] = new Color32(
                    (byte)((normal.x * 0.5f + 0.5f) * 255), (byte)((normal.y * 0.5f + 0.5f) * 255),
                    (byte)((normal.z * 0.5f + 0.5f) * 255), (byte)(Mathf.Clamp01(foam) * 255));
            }
            tex.SetPixels32(pixels);
            tex.Apply(true);
            return tex;
        }

        // Szum piany (0..1) w punkcie (u, v) tekstury, powtarzalny na brzegach: kilka warstw szumu
        // o okresie dopasowanym do tekstury, z ostrzejszymi „żyłkami”, żeby piana tworzyła strzępy.
        static float FoamNoise(float u, float v)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            int period = 8;
            for (int o = 0; o < 4; o++)
            {
                float n = TileNoise.Value(u * period, v * period, period, 77 + o);
                sum += amp * (1 - Mathf.Abs(n * 2 - 1));
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }
            float f = sum / norm;
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.35f, 0.9f, f));
        }
    }
}

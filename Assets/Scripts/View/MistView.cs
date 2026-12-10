// Lekka mgła nad bagnami (pomysł gracza z 2026-12-09, decyzja gracza z 2026-12-10):
//   - niska, do kilku metrów, cienka i nierówna, gęstsza nad wodą, powoli płynąca; pnie i trzcina z niej wystają;
//   - słabsza nad starorzeczami, olsami, jeziorami i stawami;
//   - jest zawsze, ale lekka: nie zmienia się z porą dnia ani porą roku;
//   - zrobiona z półprzezroczystych płatów nisko nad ziemią (shader Osada/SwampMist), a nie z mgły przestrzennej.
// [propozycja Claude] Cztery cienkie warstwy: ok. 0,3, 0,8, 1,5 i 2,4 m nad ziemią albo lustrem wody, każda wyżej
// rzadsza. Gęstość liczona w oczkach 4 m i rozmyta na ok. 12 m, więc skraj mgły jest miękki.
// [decyzja gracza z 2026-12-10] Mgła leży w dolinie bagna, nad wodą, a nie na całym terenie bagna: nad zboczami
// i kępami wyżej nad wodą jej nie ma. Poprawka tego samego dnia: mgła pokrywa dno doliny (wodę i niski grunt do
// ok. 1,5 m nad lustrem między oczkami), a nie odrysowuje kształtu każdego oczka; im więcej wody w okolicy
// (ok. 40 m), tym gęstsza. Bagno 1, inne mokradła 0,4.
using System.Collections.Generic;
using Osada.Simulation.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Osada.View
{
    static class MistView
    {
        const float Cell = 4f;
        const int ChunkCells = 64;
        static readonly float[] LayerHeights = { 0.3f, 0.8f, 1.5f, 2.4f };
        static readonly float[] LayerDensity = { 1f, 0.75f, 0.45f, 0.2f };

        public static void Build(MapData map, Transform parent, Material template, List<Object> owned)
        {
            if (template == null)
                return;
            int n = (int)(MapData.SizeMeters / Cell) + 1;   // wierzchołki na bok
            var density = Density(map, n);
            bool any = false;
            foreach (float d in density)
                if (d > 0.01f) { any = true; break; }
            if (!any)
                return;

            var material = new Material(template) { name = "Swamp mist (instance)" };
            material.SetTexture("_NoiseTex", NoiseTexture(128, map.Seed));
            owned.Add(material);
            owned.Add(material.GetTexture("_NoiseTex"));

            var root = new GameObject("Swamp mist").transform;
            root.SetParent(parent, false);
            var baseHeight = new float[n * n];
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
                if (density[z * n + x] > 0.01f)
                    baseHeight[z * n + x] = Floor(map, x * Cell, z * Cell);

            int cellsPerSide = n - 1;
            for (int cz = 0; cz < cellsPerSide; cz += ChunkCells)
            for (int cx = 0; cx < cellsPerSide; cx += ChunkCells)
            {
                var mesh = Chunk(density, baseHeight, n, cx, cz, Mathf.Min(ChunkCells, cellsPerSide - cx), Mathf.Min(ChunkCells, cellsPerSide - cz));
                if (mesh == null)
                    continue;
                owned.Add(mesh);
                var go = new GameObject("Mist");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        // Gęstość mgły w wierzchołkach siatki (0..1), z miękkim skrajem.
        static float[] Density(MapData map, int n)
        {
            var d = new float[n * n];
            int res = MapData.Resolution;
            // Poziom wody w okolicy (ok. 40 m): średnia wysokość luster wody, ważona ich obecnością.
            var wet = new float[n * n];
            var level = new float[n * n];
            var ground = new float[n * n];
            var kind = new WetlandKind[n * n];
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int i = MapData.Index(Mathf.Min((int)(x * Cell), res - 1), Mathf.Min((int)(z * Cell), res - 1));
                int k = z * n + x;
                kind[k] = map.Wetland[i];
                ground[k] = map.Heights[i];
                if (map.StillWater[i] > 0 && map.Wetland[i] != WetlandKind.None)
                {
                    wet[k] = 1;
                    level[k] = map.Heights[i] + map.StillWater[i];
                }
            }
            var tmp = new float[n * n];
            for (int pass = 0; pass < 2; pass++)
            {
                BoxBlur(wet, tmp, n, 5, true);  BoxBlur(tmp, wet, n, 5, false);
                BoxBlur(level, tmp, n, 5, true); BoxBlur(tmp, level, n, 5, false);
            }
            for (int k = 0; k < n * n; k++)
            {
                if (kind[k] == WetlandKind.None || wet[k] < 0.02f)
                    continue;
                // [decyzja gracza z 2026-12-10, poprawka] Mgła leży na dnie doliny bagna: nad wodą i nad niskim
                // gruntem między oczkami wody (do ok. 1,5 m nad lustrem), a nie odrysowuje kształtu każdego oczka.
                // Zbocza i kępy wyżej nad wodą zostają bez mgły.
                float waterLevel = level[k] / wet[k];
                float above = ground[k] - waterLevel;
                float floor = Mathf.Clamp01((1.5f - above) / 1.0f);
                // Gęstość rośnie z udziałem wody w okolicy: w środku bagna pełna, przy samotnym oczku słabsza.
                float amount = floor * Mathf.Clamp01(wet[k] * 2.5f);
                d[k] = amount * (kind[k] == WetlandKind.Swamp ? 1f : 0.4f);
            }
            // Rozmycie (dwa razy ramka 7 oczek): ok. 12 m miękkiego skraju.
            for (int pass = 0; pass < 2; pass++)
            {
                BoxBlur(d, tmp, n, 3, true);
                BoxBlur(tmp, d, n, 3, false);
            }
            return d;
        }

        static void BoxBlur(float[] src, float[] dst, int n, int r, bool horizontal)
        {
            for (int a = 0; a < n; a++)
            {
                float sum = 0;
                int count = 0;
                for (int k = 0; k <= r && k < n; k++) { sum += At(src, n, a, k, horizontal); count++; }
                for (int b = 0; b < n; b++)
                {
                    Set(dst, n, a, b, horizontal, sum / count);
                    int add = b + r + 1, sub = b - r;
                    if (add < n) { sum += At(src, n, a, add, horizontal); count++; }
                    if (sub >= 0) { sum -= At(src, n, a, sub, horizontal); count--; }
                }
            }
        }

        static float At(float[] a, int n, int line, int k, bool horizontal) => horizontal ? a[line * n + k] : a[k * n + line];
        static void Set(float[] a, int n, int line, int k, bool horizontal, float v)
        {
            if (horizontal) a[line * n + k] = v; else a[k * n + line] = v;
        }

        // Poziom, nad którym leży mgła: najwyższa powierzchnia (ziemia albo lustro wody) w promieniu pół oczka,
        // żeby drobne garby nie przebijały najniższej warstwy.
        static float Floor(MapData map, float x, float z)
        {
            float h = Surface(map, x, z);
            const float r = Cell * 0.5f;
            h = Mathf.Max(h, Surface(map, x + r, z));
            h = Mathf.Max(h, Surface(map, x - r, z));
            h = Mathf.Max(h, Surface(map, x, z + r));
            return Mathf.Max(h, Surface(map, x, z - r));
        }

        static float Surface(MapData map, float x, float z)
        {
            int res = MapData.Resolution;
            int i = MapData.Index(Mathf.Clamp((int)x, 0, res - 1), Mathf.Clamp((int)z, 0, res - 1));
            float ground = map.HeightAt(Mathf.Clamp(x, 0, MapData.SizeMeters - 0.01f), Mathf.Clamp(z, 0, MapData.SizeMeters - 0.01f));
            return map.StillWater[i] > 0 ? Mathf.Max(ground, map.Heights[i] + map.StillWater[i]) : ground;
        }

        static Mesh Chunk(float[] density, float[] baseHeight, int n, int cx, int cz, int w, int h)
        {
            bool any = false;
            for (int z = cz; z <= cz + h && !any; z++)
                for (int x = cx; x <= cx + w; x++)
                    if (density[z * n + x] > 0.01f) { any = true; break; }
            if (!any)
                return null;

            var vertices = new List<Vector3>();
            var colors = new List<Color32>();
            var triangles = new List<int>();
            int side = w + 1;
            for (int layer = 0; layer < LayerHeights.Length; layer++)
            {
                int start = vertices.Count;
                for (int z = 0; z <= h; z++)
                for (int x = 0; x <= w; x++)
                {
                    int i = (cz + z) * n + cx + x;
                    vertices.Add(new Vector3((cx + x) * Cell, baseHeight[i] + LayerHeights[layer], (cz + z) * Cell));
                    // R: numer warstwy (shader przesuwa jej szum o stałą, niezależną od wysokości terenu).
                    colors.Add(new Color32((byte)(layer * 60), 255, 255, (byte)(Mathf.Clamp01(density[i] * LayerDensity[layer]) * 255)));
                }
                for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    int a = (cz + z) * n + cx + x;
                    if (density[a] <= 0.01f && density[a + 1] <= 0.01f && density[a + n] <= 0.01f && density[a + n + 1] <= 0.01f)
                        continue;
                    int v = start + z * side + x;
                    triangles.Add(v); triangles.Add(v + side); triangles.Add(v + 1);
                    triangles.Add(v + 1); triangles.Add(v + side); triangles.Add(v + side + 1);
                }
            }
            if (triangles.Count == 0)
                return null;
            var mesh = new Mesh { name = "Swamp mist", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // Miękki szum bez szwu: płaty mgły i prześwity.
        static Texture2D NoiseTexture(int size, int seed)
        {
            var tex = new Texture2D(size, size, TextureFormat.RFloat, false) { name = "Mist noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float v = TileNoise.Fbm((float)x / size, (float)y / size, 4, 3, seed + 515);
                px[y * size + x] = Mathf.Clamp01((v - 0.5f) * 2.2f + 0.5f);
            }
            tex.SetPixelData(px, 0);
            tex.Apply(false, true);
            return tex;
        }
    }
}

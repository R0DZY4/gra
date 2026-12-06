// Rysuje wodę: rzeki, potoki i oczka na bagnach na mapie oraz rzeki w okolicy za brzegiem.
// To tylko obraz. Ile i gdzie jest wody, mówi symulacja (MapData.WaterDepth, rodzaje terenu okolicy).
//
// Woda to siatka (na mapie co 2 m, w okolicy co 8 i 32 m) pocięta na kawałki. Każdy wierzchołek zna:
//   - wysokość lustra wody (rzeki: stały poziom; potoki i oczka: tuż pod gruntem),
//   - kierunek i prędkość nurtu (rzeki: wzdłuż koryta; potoki: w dół zbocza; oczka: stoją),
//   - jasność (za granicą mapy woda jest przyciemniona jak teren).
// Siatka wychodzi o jedno pole za wodę, a resztę brzegu zakrywa teren. Brzeg zmiękcza shader (Osada/Water).
using System.Collections.Generic;
using Osada.Simulation.Core;
using Osada.Simulation.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Osada.View
{
    public sealed class WaterView
    {
        const float MapStep = 2f;          // m między wierzchołkami wody na mapie
        const int ChunkCells = 128;        // pól siatki na bok jednego kawałka
        const float RiverSpeed = 0.6f;     // m/s
        const float StreamSpeed = 0.5f;    // m/s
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
            int n = MapData.Resolution;
            for (int gz = 0; gz < count; gz++)
            for (int gx = 0; gx < count; gx++)
            {
                // Wierzchołek jest mokry, jeśli w pobliskich komórkach (3×3 m) jest woda. Dzięki temu
                // wąskie, metrowe potoki nie giną między wierzchołkami.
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
                    if (map.WaterDepth[i] <= 0)
                        continue;
                    float s = map.Heights[i] + map.WaterDepth[i];
                    if (s > surface)
                    {
                        surface = s;
                        wettest = i;
                    }
                }
                if (wettest < 0)
                    continue;
                // Na zboczu najwyższe lustro z sąsiedztwa byłoby nad gruntem: nie wyżej niż grunt plus głębokość.
                surface = Mathf.Min(surface, map.HeightAt(gx * MapStep, gz * MapStep) + map.WaterDepth[wettest]);

                var type = map.Types[wettest];
                Vector2 flow;
                if (type == TerrainType.DeepWater || type == TerrainType.ShallowWater)
                    flow = RiverFlow(world, gx * MapStep, gz * MapStep);
                else if (type == TerrainType.Stream)
                    flow = Downhill(map, wettest % n, wettest / n) * StreamSpeed;
                else
                    flow = Vector2.zero; // oczko na bagnie
                grid.SetWet(gx, gz, surface, flow);
            }
            Build("MapWater", grid);
        }

        // --- Okolica ---------------------------------------------------------------------------

        public void AddBackdrop(string name, MapBackdrop backdrop, Surroundings world)
        {
            var grid = new WaterGrid(backdrop.Samples, backdrop.Origin, backdrop.Spacing, backdrop.HeightAt);
            float level = world.Map.WaterLevel;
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
                grid.SetWet(ix, iz, level, RiverFlow(world, x, z));
            }
            Build(name, grid);
        }

        // --- Nurt ------------------------------------------------------------------------------

        static Vector2 RiverFlow(Surroundings world, float x, float z)
        {
            float best = float.MaxValue;
            Vec2 dir = default;
            foreach (var river in world.Rivers)
            {
                float d = river.Distance(x, z, river.HalfWidth + 40f, out _, out Vec2 direction);
                if (d < best)
                {
                    best = d;
                    dir = direction;
                }
            }
            return new Vector2(dir.X, dir.Y) * RiverSpeed;
        }

        static Vector2 Downhill(MapData map, int x, int z)
        {
            int n = MapData.Resolution;
            float H(int px, int pz) => map.Heights[MapData.Index(Mathf.Clamp(px, 0, n - 1), Mathf.Clamp(pz, 0, n - 1))];
            var g = new Vector2(H(x - 2, z) - H(x + 2, z), H(x, z - 2) - H(x, z + 2));
            return g.sqrMagnitude > 1e-6f ? g.normalized : Vector2.zero;
        }

        // --- Siatka ----------------------------------------------------------------------------

        sealed class WaterGrid
        {
            public readonly int Count;      // wierzchołków na bok
            public readonly float Origin, Spacing;
            public readonly float[] Surface; // NaN: brak wody
            public readonly Vector2[] Flow;
            public readonly bool[] Wet;      // prawdziwa woda (a nie brzeg dodany wokół niej)
            public readonly bool[] Blocked;  // pod dokładniejszym terenem
            readonly System.Func<float, float, float> ground;

            public WaterGrid(int count, float origin, float spacing, System.Func<float, float, float> groundAt)
            {
                ground = groundAt;
                Count = count;
                Origin = origin;
                Spacing = spacing;
                Surface = new float[count * count];
                Flow = new Vector2[count * count];
                Wet = new bool[count * count];
                Blocked = new bool[count * count];
                for (int i = 0; i < Surface.Length; i++)
                    Surface[i] = float.NaN;
            }

            public void SetWet(int x, int z, float surface, Vector2 flow)
            {
                int i = z * Count + x;
                Surface[i] = surface;
                Flow[i] = flow;
                Wet[i] = true;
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
                        }
                    }
                    if (s > float.MinValue)
                    {
                        Surface[i] = Mathf.Min(s, ground(Origin + x * Spacing, Origin + z * Spacing) - 0.05f);
                        Flow[i] = flow;
                    }
                }
            }
        }

        void Build(string name, WaterGrid grid)
        {
            grid.Grow();
            int cells = grid.Count - 1;
            var vertices = new List<Vector3>();
            var flows = new List<Vector2>();
            var colors = new List<Color32>();
            var triangles = new List<int>();
            var index = new Dictionary<int, int>();

            for (int cz0 = 0; cz0 < cells; cz0 += ChunkCells)
            for (int cx0 = 0; cx0 < cells; cx0 += ChunkCells)
            {
                vertices.Clear();
                flows.Clear();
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
                    byte shade = (byte)(MapView.OutsideShade(wx, wz) * 255);
                    colors.Add(new Color32(shade, shade, shade, grid.Wet[i] ? (byte)255 : (byte)0));
                    index.Add(i, v);
                    return v;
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
                pixels[y * size + x] = new Color32(
                    (byte)((normal.x * 0.5f + 0.5f) * 255), (byte)((normal.y * 0.5f + 0.5f) * 255),
                    (byte)((normal.z * 0.5f + 0.5f) * 255), 255);
            }
            tex.SetPixels32(pixels);
            tex.Apply(true);
            return tex;
        }
    }
}

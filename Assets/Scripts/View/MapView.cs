// Wyświetla mapę z symulacji: teren Unity (Terrain), okolicę za brzegiem, lustro wody, drzewa i znacznik startu.
// To tylko obraz. Mapa „naprawdę” istnieje w MapData (symulacja), a ten kod ją odrysowuje.
//
// Teren na razie jest „greybox”: zamiast tekstur każda komórka ma kolor według rodzaju terenu
// (łąka, wzgórze, las, bagno...), jak w szkicu krajobraz-v6.html.
// Klawisz M przełącza na podgląd kosztów ruchu: zielony to szybko, czerwony wolno, czarny nie da się przejść.
//
// Okolica (decyzja gracza: teren ciągnie się dalej, granica delikatnie przyciemniona) ma dwie warstwy:
//   - bliską: pas 1 km wokół mapy, punkt co 8 m, z drzewami do 300 m od brzegu,
//   - daleką: do ok. 7 km od mapy, punkt co 32 m, bez drzew, ginie we mgle.
using System.Collections.Generic;
using Osada.Simulation.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Osada.View
{
    public sealed class MapView
    {
        const int TreesPerBatch = 1023;      // limit jednego wywołania rysowania wielu kopii
        const float NearBackdropSize = 4096f;
        const float FarBackdropSize = 16384f;
        const int BackdropSamples = 513;
        const float BackdropTreeBand = 300f; // m od brzegu mapy, do których rosną drzewa w okolicy
        const float OutsideDarkening = 0.62f;
        const float DarkeningWidth = 40f;    // m, na jakiej szerokości przyciemnienie narasta

        readonly MapData map;
        readonly GameObject root;
        readonly TerrainLayer terrainLayer;
        readonly Texture2D groundTexture;
        readonly Texture2D costTexture;
        readonly Mesh treeMesh;
        readonly List<Object> ownedAssets = new List<Object>();
        readonly TreeBatches mapTrees;
        readonly TreeBatches backdropTrees;

        public MapView(MapData map, Transform parent, Material treeMaterial, Material waterMaterial)
        {
            this.map = map;
            root = new GameObject("Map");
            root.transform.SetParent(parent, false);

            groundTexture = Own(BuildGroundTexture(map));
            costTexture = Own(BuildCostTexture(map));
            terrainLayer = Own(new TerrainLayer
            {
                diffuseTexture = groundTexture,
                tileSize = new Vector2(MapData.SizeMeters, MapData.SizeMeters)
            });
            float top = map.MaxHeight + 1f;
            BuildTerrain("Terrain", Vector3.zero, MapData.SizeMeters, MapData.Resolution + 1, top, terrainLayer,
                (x, z) => map.HeightAt(x, z), 3f);

            // Okolica: najpierw bliższa, potem dalsza, która chowa się pod bliższą.
            var near = MapBackdrop.Build(map, NearBackdropSize, BackdropSamples);
            var far = MapBackdrop.Build(map, FarBackdropSize, BackdropSamples, near);
            near.PlaceTrees(map, BackdropTreeBand);
            BuildBackdropTerrain("BackdropNear", near, 6f);
            BuildBackdropTerrain("BackdropFar", far, 12f);

            BuildWater(waterMaterial, FarBackdropSize);
            BuildStartMarker();

            treeMesh = Own(BuildTreeMesh());
            var mapTreeMaterial = treeMaterial;
            var backdropTreeMaterial = Own(new Material(treeMaterial) { name = "BackdropTree" });
            backdropTreeMaterial.SetColor("_BaseColor", treeMaterial.GetColor("_BaseColor") * OutsideDarkening);
            float boundsTop = Mathf.Max(map.MaxHeight, near.MaxHeight) + 40f;
            mapTrees = new TreeBatches(map.Trees, map.HeightAt, map.Seed, mapTreeMaterial, boundsTop);
            backdropTrees = new TreeBatches(near.Trees, near.HeightAt, map.Seed + 1, backdropTreeMaterial, boundsTop);
        }

        public bool ShowingCostOverlay { get; private set; }

        public void SetCostOverlay(bool show)
        {
            ShowingCostOverlay = show;
            terrainLayer.diffuseTexture = show ? costTexture : groundTexture;
        }

        // Wołane co klatkę: drzewa rysujemy hurtowo, bez osobnego obiektu na każde drzewo.
        public void DrawTrees()
        {
            mapTrees.Draw(treeMesh);
            backdropTrees.Draw(treeMesh);
        }

        public void Destroy()
        {
            Object.Destroy(root);
            foreach (var asset in ownedAssets)
                Object.Destroy(asset);
        }

        T Own<T>(T asset) where T : Object
        {
            ownedAssets.Add(asset);
            return asset;
        }

        // --- Teren -----------------------------------------------------------------------------

        void BuildTerrain(string name, Vector3 position, float size, int resolution, float top, TerrainLayer layer,
                          System.Func<float, float, float> heightAt, float pixelError)
        {
            var data = Own(new TerrainData { heightmapResolution = resolution });
            data.size = new Vector3(size, top, size);
            float step = size / (resolution - 1);
            var heights = new float[resolution, resolution];
            for (int z = 0; z < resolution; z++)
            for (int x = 0; x < resolution; x++)
                heights[z, x] = Mathf.Max(0, heightAt(position.x + x * step, position.z + z * step)) / top;
            data.SetHeights(0, 0, heights);
            data.terrainLayers = new[] { layer };

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = name;
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = position;
            var terrain = go.GetComponent<Terrain>();
            terrain.basemapDistance = 20000f; // kolory pełnej jakości także z daleka
            terrain.heightmapPixelError = pixelError;
            terrain.drawTreesAndFoliage = false;
            terrain.allowAutoConnect = false;
        }

        void BuildBackdropTerrain(string name, MapBackdrop backdrop, float pixelError)
        {
            var texture = Own(BuildBackdropTexture(backdrop));
            var layer = Own(new TerrainLayer
            {
                diffuseTexture = texture,
                tileSize = new Vector2(backdrop.Extent, backdrop.Extent),
                tileOffset = Vector2.zero
            });
            BuildTerrain(name, new Vector3(backdrop.Origin, 0, backdrop.Origin), backdrop.Extent, backdrop.Samples,
                backdrop.MaxHeight + 1f, layer, backdrop.HeightAt, pixelError);
        }

        void BuildWater(Material waterMaterial, float size)
        {
            // Płaszczyzna wody na poziomie rzek. Ląd jest zawsze wyżej, więc wodę widać tylko w korytach.
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Water";
            Object.Destroy(water.GetComponent<Collider>());
            water.transform.SetParent(root.transform, false);
            water.transform.localPosition = new Vector3(MapData.SizeMeters / 2, map.WaterLevel, MapData.SizeMeters / 2);
            water.transform.localScale = new Vector3(size / 10f, 1, size / 10f);
            var renderer = water.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = waterMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        void BuildStartMarker()
        {
            // Tymczasowy słup w miejscu startu osadników. Zniknie, gdy pojawią się osadnicy (etap 3).
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            marker.name = "StartMarker";
            Object.Destroy(marker.GetComponent<Collider>());
            marker.transform.SetParent(root.transform, false);
            float x = map.StartPosition.X, z = map.StartPosition.Y;
            marker.transform.localPosition = new Vector3(x, map.HeightAt(x, z) + 6f, z);
            marker.transform.localScale = new Vector3(1.5f, 6f, 1.5f);
        }

        // --- Kolory terenu ---------------------------------------------------------------------

        static Texture2D NewTexture(string name, int size)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
        }

        // Teren w URP traktuje kanał przezroczystości tekstury jako połysk. Ziemia ma być matowa.
        static Color32 Matte(Color32 c)
        {
            c.a = 10;
            return c;
        }

        static Texture2D BuildGroundTexture(MapData map)
        {
            var tex = NewTexture("Ground", MapData.Resolution);
            var pixels = new Color32[MapData.Resolution * MapData.Resolution];
            for (int z = 0; z < MapData.Resolution; z++)
            for (int x = 0; x < MapData.Resolution; x++)
            {
                int i = MapData.Index(x, z);
                pixels[i] = Matte(GroundColor(map.Types[i], map.Forest[i], map.Heights[i], x, z));
            }
            tex.SetPixels32(pixels);
            tex.Apply(true);
            return tex;
        }

        static Texture2D BuildBackdropTexture(MapBackdrop backdrop)
        {
            int size = backdrop.Samples - 1;
            var tex = NewTexture("Backdrop", size);
            var pixels = new Color32[size * size];
            for (int iz = 0; iz < size; iz++)
            for (int ix = 0; ix < size; ix++)
            {
                int i = iz * backdrop.Samples + ix;
                float x = backdrop.Origin + (ix + 0.5f) * backdrop.Spacing;
                float z = backdrop.Origin + (iz + 0.5f) * backdrop.Spacing;
                var c = GroundColor(backdrop.Types[i], backdrop.Forest[i], backdrop.Heights[i], (int)x, (int)z);
                pixels[iz * size + ix] = Matte(Darken(c, DistanceOutsideMap(x, z)));
            }
            tex.SetPixels32(pixels);
            tex.Apply(true);
            return tex;
        }

        static float DistanceOutsideMap(float x, float z)
        {
            float dx = Mathf.Max(0, Mathf.Max(-x, x - MapData.SizeMeters));
            float dz = Mathf.Max(0, Mathf.Max(-z, z - MapData.SizeMeters));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // Okolica za granicą jest ciemniejsza i trochę wyblakła, żeby było widać, gdzie kończy się mapa.
        static Color32 Darken(Color32 c, float distanceOutside)
        {
            float k = Mathf.SmoothStep(0, 1, distanceOutside / DarkeningWidth);
            Color color = c;
            float gray = color.grayscale;
            var faded = Color.Lerp(color, new Color(gray, gray, gray), 0.25f) * OutsideDarkening;
            return Color.Lerp(color, faded, k);
        }

        static Color32 GroundColor(TerrainType type, byte forestDensity, float h, int x, int z)
        {
            bool forest = forestDensity > 0;
            switch (type)
            {
                case TerrainType.Meadow:
                    return forest ? new Color32(104, 140, 76, 255) : new Color32(159, 196, 110, 255);
                case TerrainType.Hill:
                {
                    // Wyżej trawa jest ciemniejsza i bardziej oliwkowa.
                    float k = Mathf.InverseLerp(36f, 70f, h);
                    var c = Color32.Lerp(new Color32(150, 180, 100, 255), new Color32(140, 150, 88, 255), k);
                    return forest ? Color32.Lerp(c, new Color32(80, 112, 62, 255), 0.6f) : c;
                }
                case TerrainType.Mountain:
                {
                    float k = Mathf.InverseLerp(70f, 110f, h);
                    return Color32.Lerp(new Color32(125, 120, 108, 255), new Color32(155, 150, 142, 255), k);
                }
                case TerrainType.Peak:
                    return new Color32(238, 240, 242, 255);
                case TerrainType.DeepWater:
                    return new Color32(30, 62, 98, 255);
                case TerrainType.ShallowWater:
                    return new Color32(150, 160, 120, 255); // dno brodu: piasek i żwir
                case TerrainType.Stream:
                    return new Color32(79, 143, 191, 255);
                default: // bagno z oczkami wody
                    float w = Noise.Value(x * 0.15f, z * 0.15f, 9);
                    return w > 0.62f ? new Color32(70, 105, 110, 255) : new Color32(118, 122, 70, 255);
            }
        }

        static Texture2D BuildCostTexture(MapData map)
        {
            var tex = NewTexture("MovementCost", MapData.Resolution);
            var pixels = new Color32[MapData.Resolution * MapData.Resolution];
            var fast = new Color32(70, 190, 70, 255);
            var slow = new Color32(220, 40, 30, 255);
            for (int z = 0; z < MapData.Resolution; z++)
            for (int x = 0; x < MapData.Resolution; x++)
            {
                byte cost = map.Costs.CostAt(x, z);
                pixels[MapData.Index(x, z)] = Matte(cost == MovementCostGrid.Impassable
                    ? new Color32(25, 25, 25, 255)
                    : Color32.Lerp(fast, slow, Mathf.InverseLerp(10f, 50f, cost)));
            }
            tex.SetPixels32(pixels);
            tex.Apply(true);
            return tex;
        }

        // --- Drzewa ----------------------------------------------------------------------------

        // Zestaw drzew rysowany hurtowo, po 1023 naraz.
        sealed class TreeBatches
        {
            readonly List<Matrix4x4[]> batches = new List<Matrix4x4[]>();
            readonly List<int> counts = new List<int>();
            readonly RenderParams renderParams;

            public TreeBatches(List<TreeData> trees, System.Func<float, float, float> heightAt, int seed,
                               Material material, float boundsTop)
            {
                renderParams = new RenderParams(material)
                {
                    shadowCastingMode = ShadowCastingMode.On,
                    receiveShadows = true,
                    worldBounds = new Bounds(new Vector3(MapData.SizeMeters / 2, boundsTop / 2, MapData.SizeMeters / 2),
                                             new Vector3(FarBackdropSize, boundsTop, FarBackdropSize))
                };

                var random = new System.Random(seed);
                Matrix4x4[] batch = null;
                int count = 0;
                foreach (var tree in trees)
                {
                    if (batch == null || count == TreesPerBatch)
                    {
                        if (batch != null)
                            counts.Add(count);
                        batch = new Matrix4x4[TreesPerBatch];
                        batches.Add(batch);
                        count = 0;
                    }
                    var position = new Vector3(tree.X, heightAt(tree.X, tree.Z) - 0.3f, tree.Z);
                    var rotation = Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0);
                    var scale = new Vector3(4.5f, 11f, 4.5f) * tree.Size;
                    batch[count++] = Matrix4x4.TRS(position, rotation, scale);
                }
                if (batch != null)
                    counts.Add(count);
            }

            public void Draw(Mesh mesh)
            {
                for (int b = 0; b < batches.Count; b++)
                    Graphics.RenderMeshInstanced(renderParams, mesh, 0, batches[b], counts[b]);
            }
        }

        // Drzewo z prostych brył (greybox): stożek korony na krótkim pniu. Wysokość 1, podstawa w 0.
        static Mesh BuildTreeMesh()
        {
            const int sides = 7;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            void AddCone(float bottom, float top, float radius)
            {
                int start = vertices.Count;
                vertices.Add(new Vector3(0, top, 0));
                for (int s = 0; s < sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2;
                    vertices.Add(new Vector3(Mathf.Cos(a) * radius, bottom, Mathf.Sin(a) * radius));
                }
                for (int s = 0; s < sides; s++)
                {
                    int a = start + 1 + s, b = start + 1 + (s + 1) % sides;
                    triangles.Add(start);
                    triangles.Add(b);
                    triangles.Add(a);
                }
            }

            AddCone(0f, 0.35f, 0.08f);   // pień
            AddCone(0.2f, 1f, 0.5f);     // korona

            var mesh = new Mesh { name = "GreyboxTree" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

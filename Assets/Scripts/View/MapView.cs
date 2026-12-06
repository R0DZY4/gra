// Wyświetla mapę z symulacji: teren Unity (Terrain), lustro wody, drzewa i znacznik startu.
// To tylko obraz. Mapa „naprawdę” istnieje w MapData (symulacja), a ten kod ją odrysowuje.
//
// Teren na razie jest „greybox”: zamiast tekstur każda komórka ma kolor według rodzaju terenu
// (łąka, wzgórze, las, bagno...), jak w szkicu krajobraz-v6.html.
// Klawisz M przełącza na podgląd kosztów ruchu: zielony to szybko, czerwony wolno, czarny nie da się przejść.
using System.Collections.Generic;
using Osada.Simulation.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Osada.View
{
    public sealed class MapView
    {
        const int TreesPerBatch = 1023; // limit jednego wywołania rysowania wielu kopii

        readonly MapData map;
        readonly GameObject root;
        readonly TerrainLayer terrainLayer;
        readonly Texture2D groundTexture;
        readonly Texture2D costTexture;
        readonly Mesh treeMesh;
        readonly RenderParams treeRenderParams;
        readonly List<Matrix4x4[]> treeBatches = new List<Matrix4x4[]>();
        readonly List<int> treeBatchCounts = new List<int>();

        public MapView(MapData map, Transform parent, Material treeMaterial, Material waterMaterial)
        {
            this.map = map;
            root = new GameObject("Map");
            root.transform.SetParent(parent, false);

            groundTexture = BuildGroundTexture(map);
            costTexture = BuildCostTexture(map);
            terrainLayer = new TerrainLayer
            {
                diffuseTexture = groundTexture,
                tileSize = new Vector2(MapData.SizeMeters, MapData.SizeMeters)
            };
            BuildTerrain();
            BuildWater(waterMaterial);
            BuildStartMarker();

            treeMesh = BuildTreeMesh();
            treeRenderParams = new RenderParams(treeMaterial)
            {
                shadowCastingMode = ShadowCastingMode.On,
                receiveShadows = true,
                worldBounds = new Bounds(new Vector3(MapData.SizeMeters / 2, map.MaxHeight / 2, MapData.SizeMeters / 2),
                                         new Vector3(MapData.SizeMeters, map.MaxHeight + 40, MapData.SizeMeters))
            };
            BuildTreeBatches();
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
            for (int b = 0; b < treeBatches.Count; b++)
                Graphics.RenderMeshInstanced(treeRenderParams, treeMesh, 0, treeBatches[b], treeBatchCounts[b]);
        }

        public void Destroy()
        {
            Object.Destroy(root);
            Object.Destroy(groundTexture);
            Object.Destroy(costTexture);
            Object.Destroy(treeMesh);
            Object.Destroy(terrainLayer);
        }

        // --- Teren -----------------------------------------------------------------------------

        void BuildTerrain()
        {
            const int res = MapData.Resolution + 1; // Unity wymaga 2^n + 1 punktów wysokości
            var data = new TerrainData { heightmapResolution = res };
            float top = map.MaxHeight + 1f;
            data.size = new Vector3(MapData.SizeMeters, top, MapData.SizeMeters);

            var heights = new float[res, res];
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
                heights[z, x] = map.HeightAt(x * MapData.CellSize, z * MapData.CellSize) / top;
            data.SetHeights(0, 0, heights);
            data.terrainLayers = new[] { terrainLayer };

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain";
            go.transform.SetParent(root.transform, false);
            var terrain = go.GetComponent<Terrain>();
            terrain.basemapDistance = 3000f; // kolory pełnej jakości także z daleka
            terrain.heightmapPixelError = 3f;
            terrain.drawTreesAndFoliage = false;
        }

        void BuildWater(Material waterMaterial)
        {
            // Płaszczyzna wody na poziomie rzek. Ląd jest zawsze wyżej, więc woda widać tylko w korytach.
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Water";
            Object.Destroy(water.GetComponent<Collider>());
            water.transform.SetParent(root.transform, false);
            water.transform.localPosition = new Vector3(MapData.SizeMeters / 2, map.WaterLevel, MapData.SizeMeters / 2);
            water.transform.localScale = new Vector3(MapData.SizeMeters / 10f, 1, MapData.SizeMeters / 10f);
            water.GetComponent<MeshRenderer>().sharedMaterial = waterMaterial;
            water.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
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

        static Texture2D NewMapTexture(string name)
        {
            return new Texture2D(MapData.Resolution, MapData.Resolution, TextureFormat.RGBA32, true)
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
            var tex = NewMapTexture("Ground");
            var pixels = new Color32[MapData.Resolution * MapData.Resolution];
            for (int z = 0; z < MapData.Resolution; z++)
            for (int x = 0; x < MapData.Resolution; x++)
            {
                int i = MapData.Index(x, z);
                pixels[i] = Matte(GroundColor(map, i, x, z));
            }
            tex.SetPixels32(pixels);
            tex.Apply(true);
            return tex;
        }

        static Color32 GroundColor(MapData map, int i, int x, int z)
        {
            float h = map.Heights[i];
            bool forest = map.Forest[i] > 0;
            switch (map.Types[i])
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
            var tex = NewMapTexture("MovementCost");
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

        void BuildTreeBatches()
        {
            var random = new System.Random(map.Seed);
            Matrix4x4[] batch = null;
            int count = 0;
            foreach (var tree in map.Trees)
            {
                if (batch == null || count == TreesPerBatch)
                {
                    if (batch != null)
                        treeBatchCounts.Add(count);
                    batch = new Matrix4x4[TreesPerBatch];
                    treeBatches.Add(batch);
                    count = 0;
                }
                var position = new Vector3(tree.X, map.HeightAt(tree.X, tree.Z) - 0.3f, tree.Z);
                var rotation = Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0);
                var scale = new Vector3(4.5f, 11f, 4.5f) * tree.Size;
                batch[count++] = Matrix4x4.TRS(position, rotation, scale);
            }
            if (batch != null)
                treeBatchCounts.Add(count);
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

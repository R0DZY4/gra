// Wyświetla mapę z symulacji: teren Unity (Terrain), okolicę za brzegiem, wodę (WaterView), drzewa i znacznik startu.
// To tylko obraz. Mapa „naprawdę” istnieje w MapData (symulacja), a ten kod ją odrysowuje.
//
// Teren rysuje shader Osada/Ground: płaskie, trójkątne ściany (Facets.hlsl) w kolorach z mapy kolorów
// (łąka, las, skała, śnieg…). Do tego trawa (GrassView),
// drzewa i krzaki (VegetationView).
// Klawisz M przełącza na podgląd kosztów ruchu: zielony to szybko, czerwony wolno, czarny nie da się przejść.
//
// Okolica (decyzja gracza: teren ciągnie się dalej, granica delikatnie przyciemniona) ma dwie warstwy:
//   - bliską: pas 1 km wokół mapy, punkt co 8 m, z drzewami w całym pasie (do 1 km od brzegu),
//   - daleką: do ok. 7 km od mapy, punkt co 32 m, bez drzew, ginie we mgle.
using System.Collections.Generic;
using Osada.Simulation.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Osada.View
{
    public sealed class MapView
    {
        const float NearBackdropSize = 4096f;
        const float FarBackdropSize = 16384f;
        const int BackdropSamples = 513;
        const float BackdropTreeBand = 1000f; // m od brzegu mapy, do których rosną drzewa w okolicy (decyzja gracza)
        internal const float OutsideDarkening = 0.62f;
        const float DarkeningWidth = 40f;    // m, na jakiej szerokości przyciemnienie narasta

        readonly MapData map;
        readonly GameObject root;
        readonly Material groundTemplate;
        readonly Material mapGround;
        readonly Texture2D groundTexture;
        readonly Texture2D costTexture;
        readonly List<Object> ownedAssets = new List<Object>();
        readonly VegetationView vegetation;
        readonly GrassView grass;
        readonly FlowerView flowers;

        public MapView(MapData map, Transform parent, Material treeMaterial, Material waterMaterial, Material groundMaterial,
                       Material grassMaterial, Material flowerMaterial, Material mistMaterial = null)
        {
            this.map = map;
            groundTemplate = groundMaterial;
            root = new GameObject("Map");
            root.transform.SetParent(parent, false);

            BuildGroundMaps(map, out groundTexture, out var materialMap, out var grassMap);
            Own(groundTexture);
            Own(materialMap);
            Own(grassMap);
            SetGrassMaps(map, grassMap);
            costTexture = Own(BuildCostTexture(map));
            float top = map.MaxHeight + 1f;
            Shader.SetGlobalVector(FacetId, FacetShape);
            Shader.SetGlobalVector("_OsadaFacetTone", FacetTone);
            mapGround = BuildTerrain(0, "Terrain", Vector3.zero, MapData.SizeMeters, MapData.Resolution + 1, top,
                groundTexture, materialMap, (x, z) => map.HeightAt(x, z), 3f);

            // Okolica: najpierw bliższa, potem dalsza, która chowa się pod bliższą.
            var world = Surroundings.Create(map);
            var near = MapBackdrop.Build(world, NearBackdropSize, BackdropSamples);
            var far = MapBackdrop.Build(world, FarBackdropSize, BackdropSamples, near);
            Caves.LowerBackdrop(map, near);
            Caves.LowerBackdrop(map, far);
            near.PlaceTrees(map, BackdropTreeBand);
            BuildBackdropTerrain(1, "BackdropNear", near, 6f);
            BuildBackdropTerrain(2, "BackdropFar", far, 12f);
            BakeFacets(near);
            if (map.Springs.Count > 0)
                SpringMesh.Build(map, root.transform, root.transform.Find("Terrain").GetComponent<Terrain>().terrainData, mapGround, ownedAssets);
            if (map.Caves.Count > 0)
                CaveMesh.Build(map, root.transform, root.transform.Find("Terrain").GetComponent<Terrain>().terrainData, mapGround,
                               VegetationView.CaveGroundColor(map), ownedAssets);

            var water = new WaterView(root.transform, waterMaterial, ownedAssets);
            water.AddMap(map, world);
            water.AddSprings(map);
            water.AddCaves(map);
            water.AddBackdrop("BackdropNearWater", near, world);
            water.AddBackdrop("BackdropFarWater", far, world);
            BuildStartMarker();

            vegetation = new VegetationView(treeMaterial, ownedAssets);
            // Lustro wody stojącej (albo grunt): kłody w wodzie leżą tuż pod nim, a nie na dnie.
            vegetation.AddTrees(map.Trees, (x, z) => Caves.SurfaceAt(map, x, z), map.Seed, 1f, (x, z) =>
            {
                int i = MapData.Index(Mathf.Clamp((int)x, 0, MapData.Resolution - 1), Mathf.Clamp((int)z, 0, MapData.Resolution - 1));
                return map.StillWater[i] > 0 ? map.Heights[i] + map.StillWater[i] : map.HeightAt(x, z);
            }, (x, z) => BareSnowyMountain(map, x, z));
            vegetation.AddTrees(near.Trees, near.HeightAt, map.Seed + 1, OutsideDarkening);
            vegetation.AddBushes(map);
            vegetation.AddPlants(map);
            vegetation.AddRocks(map);
            vegetation.AddPebbles(map);
            vegetation.AddWaterside(map);
            vegetation.AddSprings(map);
            vegetation.AddCaves(map);
            vegetation.AddWetlandPlants(map);
            MistView.Build(map, root.transform, mistMaterial, ownedAssets);
            grass = new GrassView(grassMaterial, map.HeightAt, ownedAssets);
            flowers = new FlowerView(flowerMaterial, map.HeightAt, ownedAssets);
            SetWind(map);
        }

        // [decyzja gracza 2026-12-28] Kamienie ze śniegiem leżą tylko w okolicy śniegu, który naprawdę widać na ziemi.
        // Wynik: 1 na śniegu i tuż przy nim, dalej łagodnie do 0 w odległości SnowReach metrów. [propozycja Claude: odległości]
        internal static float SnowLevel(MapData map, float x, float z) => Mathf.Clamp01(1.2f - SnowDistance(x, z) / SnowReach);

        // [decyzja gracza 2026-12-29] Góry ze śniegiem: bez drzew, krzaków i roślin, same kamienie. [propozycja Claude]
        // Do BareReach metrów od śniegu, ale tylko w górach i na halach: las w dolinie pod ośnieżonym zboczem zostaje.
        internal static bool BareSnowyMountain(MapData map, float x, float z)
        {
            if (SnowDistance(x, z) > BareReach)
                return false;
            int i = MapData.Index(Mathf.Clamp((int)x, 0, MapData.Resolution - 1), Mathf.Clamp((int)z, 0, MapData.Resolution - 1));
            var type = map.Types[i];
            var ground = map.Ground[i];
            return type == TerrainType.Mountain || type == TerrainType.Peak || ground == GroundKind.Snow || ground == GroundKind.Rock
                || ground == GroundKind.Scree || ground == GroundKind.AlpineMeadow;
        }

        const float BareReach = 80f;

        static float SnowDistance(float x, float z)
        {
            int size = MapData.Resolution / SnowBlock;
            int cx = Mathf.Clamp((int)x / SnowBlock, 0, size - 1), cz = Mathf.Clamp((int)z / SnowBlock, 0, size - 1);
            return snowDistance != null ? snowDistance[cz * size + cx] : 1e6f;
        }

        const int SnowBlock = 8;         // m, bok kwadratu, w którym liczy się śnieg
        const float SnowReach = 40f;     // m od śniegu, do ilu trafiają się ośnieżone kamienie
        static float[] snowDistance;     // m do najbliższego śniegu, liczone razem z kolorami ziemi (BuildGroundMaps)

        static float[] DistanceToSnow(Color32[] materials, int n)
        {
            int size = n / SnowBlock;
            var distance = new float[size * size];
            for (int bz = 0; bz < size; bz++)
            for (int bx = 0; bx < size; bx++)
            {
                int white = 0;
                for (int z = 0; z < SnowBlock; z++)
                for (int x = 0; x < SnowBlock; x++)
                    if (materials[(bz * SnowBlock + z) * n + bx * SnowBlock + x].b > 110)
                        white++;
                distance[bz * size + bx] = white * 5 > SnowBlock * SnowBlock ? 0f : 1e6f;
            }
            // Odległość do najbliższego kwadratu ze śniegiem: przejście w przód i w tył.
            void Near(int i, int x, int z, float step)
            {
                if (x >= 0 && z >= 0 && x < size && z < size)
                    distance[i] = Mathf.Min(distance[i], distance[z * size + x] + step);
            }
            const float straight = SnowBlock, slanted = SnowBlock * 1.4142f;
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                int i = z * size + x;
                Near(i, x - 1, z, straight);
                Near(i, x, z - 1, straight);
                Near(i, x - 1, z - 1, slanted);
                Near(i, x + 1, z - 1, slanted);
            }
            for (int z = size - 1; z >= 0; z--)
            for (int x = size - 1; x >= 0; x--)
            {
                int i = z * size + x;
                Near(i, x + 1, z, straight);
                Near(i, x, z + 1, straight);
                Near(i, x + 1, z + 1, slanted);
                Near(i, x - 1, z + 1, slanted);
            }
            return distance;
        }

        // Wiatr dla trawy, kwiatów i roślin (Wind.hlsl): kierunek i to, od jakiej wysokości są hale
        // (najniżej położona hala na mapie), bo tam wieje mocniej (decyzja gracza).
        static void SetWind(MapData map)
        {
            float lowestHala = float.MaxValue;
            for (int i = 0; i < map.Ground.Length; i += 3)
                if (map.Ground[i] == GroundKind.AlpineMeadow && map.Heights[i] < lowestHala)
                    lowestHala = map.Heights[i];
            if (lowestHala == float.MaxValue)
                lowestHala = map.MaxHeight * 0.6f;
            Shader.SetGlobalVector("_OsadaWind", new Vector4(0.8f, 0.6f, lowestHala - 5f, 25f));
        }

        public bool ShowingCostOverlay { get; private set; }

        public void SetCostOverlay(bool show)
        {
            ShowingCostOverlay = show;
            // Podgląd kosztów: sam kolor z mapy kosztów, bez ścianek.
            mapGround.SetTexture(ColorMapId, show ? costTexture : groundTexture);
            Shader.SetGlobalVector(FacetId, show ? Vector4.zero : FacetShape);
        }

        // Wołane co klatkę: rośliny rysujemy hurtowo, bez osobnego obiektu na każdą roślinę.
        public void DrawVegetation(Camera camera)
        {
            vegetation.Draw(camera);
            grass.Draw(camera);
            flowers.Draw(camera);
        }

        // Trawa bierze z kart graficznej wysokość ziemi, gęstość trawy i kolor ziemi.
        void SetGrassMaps(MapData map, Texture2D grassMap)
        {
            int n = MapData.Resolution;
            var heights = Own(new Texture2D(n, n, TextureFormat.RFloat, false, true)
            {
                name = "GrassHeights", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            });
            heights.SetPixelData(GrassHeights(map), 0);
            heights.Apply(false, true);
            Shader.SetGlobalTexture("_GrassHeightMap", heights);
            Shader.SetGlobalTexture("_GrassMap", grassMap);
            Shader.SetGlobalTexture("_GrassColorMap", groundTexture);
            Shader.SetGlobalFloat("_GrassMapSize", MapData.SizeMeters);
        }

        // Trawa stoi na widocznej ziemi: przy źródłach jest nią gęsta siatka (SpringMesh), a nie teren mapy.
        static float[] GrassHeights(MapData map)
        {
            if (map.Springs.Count == 0 && map.Caves.Count == 0)
                return map.Heights;
            var heights = (float[])map.Heights.Clone();
            foreach (var s in map.Springs)
                for (int z = (int)s.MinZ; z < s.MaxZ; z++)
                for (int x = (int)s.MinX; x < s.MaxX; x++)
                    heights[MapData.Index(x, z)] = Springs.SurfaceAt(map, x + 0.5f, z + 0.5f);
            foreach (var c in map.Caves)
                for (int z = (int)c.MinZ; z < c.MaxZ; z++)
                for (int x = (int)c.MinX; x < c.MaxX; x++)
                {
                    var p = c.Local(x + 0.5f, z + 0.5f);
                    if (c.Inside(p.X, p.Y) > 0)
                        heights[MapData.Index(x, z)] = c.Height(map, p.X, p.Y);
                }
            return heights;
        }

        public void Destroy()
        {
            // Destroy działa dopiero pod koniec klatki: ukrywamy od razu, żeby nowa mapa nie nakładała się na starą.
            root.SetActive(false);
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

        static readonly int ColorMapId = Shader.PropertyToID("_ColorMap");
        static readonly int MaterialMapId = Shader.PropertyToID("_MaterialMap");

        // Ziemia low-poly (Shaders/Facets.hlsl) [decyzja gracza z 2026-12-28: wersja delikatna, małe ściany].
        // [wartości: propozycja Claude]
        //   FacetShape: x bok trójkąta (m), y wyrazistość nachyleń na łące, z na stromym, w dodatkowe cieniowanie boków skał,
        //   FacetTone: różnice jasności ścian, x na łące, y na stromym.
        static readonly int FacetId = Shader.PropertyToID("_OsadaFacet");
        static readonly Vector4 FacetShape = new Vector4(5f, 1f, 1.15f, 0.12f);
        static readonly Vector4 FacetTone = new Vector4(0.02f, 0.06f, 0, 0);
        static Vector4 heightResolutions;

        // Ściana ziemi może leżeć na granicy mapy, więc przy liczeniu ścian shader widzi dane mapy (0) i bliskiej okolicy (1).
        static void ShareForBaking(int layer, TerrainData data, Vector3 position, Texture2D colorMap, Texture2D materialMap)
        {
            // Unity trzyma wysokość w teksturze jako 0..32766 z 65535.
            float heightScale = data.size.y * 65535f / 32766f;
            Shader.SetGlobalVector("_OsadaGround" + layer, new Vector4(position.x, position.z, data.size.x, heightScale));
            Shader.SetGlobalTexture("_OsadaColor" + layer, colorMap);
            Shader.SetGlobalTexture("_OsadaMaterial" + layer, materialMap);
            Shader.SetGlobalTexture("_OsadaHeight" + layer, data.heightmapTexture);
            heightResolutions[layer] = data.heightmapResolution;
            Shader.SetGlobalVector("_OsadaHeightRes", heightResolutions);
        }

        // Kolor i nachylenie każdej ściany liczone raz, na karcie graficznej: piksel tekstury to jedna ściana (Facets.hlsl).
        // Tekstury obejmują mapę i bliską okolicę.
        void BakeFacets(MapBackdrop near)
        {
            // Siatka jest ukośna: oczko (a, b) leży w x = (a + b/2) * bok, z = b * 0,866 * bok.
            float s = FacetShape.x, min = near.Origin / s, max = (near.Origin + near.Extent) / s;
            int b0 = Mathf.FloorToInt(min / 0.8660254f) - 1, b1 = Mathf.CeilToInt(max / 0.8660254f) + 1;
            int a0 = Mathf.FloorToInt(min - 0.5f * b1) - 1, a1 = Mathf.CeilToInt(max - 0.5f * b0) + 1;
            int width = a1 - a0, height = b1 - b0;
            Shader.SetGlobalVector("_OsadaFaceGrid", new Vector4(a0, b0, width, height));
            Bake("_OsadaFaceColor", "BakeFaceColor", RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Bake("_OsadaFaceShape", "BakeFaceShape", RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);

            void Bake(string name, string pass, RenderTextureFormat format, RenderTextureReadWrite space)
            {
                var target = Own(new RenderTexture(width * 2, height, 0, format, space)
                {
                    name = name, filterMode = FilterMode.Point, useMipMap = false
                });
                Graphics.Blit(null, target, mapGround, mapGround.FindPass(pass));
                Shader.SetGlobalTexture(name, target);
            }
        }

        // Teren rysowany shaderem ziemi (Osada/Ground): mapa kolorów i mapa „z czego jest ziemia”.
        Material BuildTerrain(int layer, string name, Vector3 position, float size, int resolution, float top, Texture2D colorMap,
                              Texture2D materialMap, System.Func<float, float, float> heightAt, float pixelError)
        {
            var data = Own(new TerrainData { heightmapResolution = resolution });
            data.size = new Vector3(size, top, size);
            float step = size / (resolution - 1);
            var heights = new float[resolution, resolution];
            for (int z = 0; z < resolution; z++)
            for (int x = 0; x < resolution; x++)
                heights[z, x] = Mathf.Max(0, heightAt(position.x + x * step, position.z + z * step)) / top;
            data.SetHeights(0, 0, heights);
            if (layer < 2)
                ShareForBaking(layer, data, position, colorMap, materialMap);

            var material = Own(new Material(groundTemplate) { name = name + "Ground" });
            material.SetTexture(ColorMapId, colorMap);
            material.SetTexture(MaterialMapId, materialMap);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = name;
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = position;
            var terrain = go.GetComponent<Terrain>();
            terrain.materialTemplate = material;
            terrain.drawInstanced = false;     // shader ziemi bierze położenie na terenie z UV
            terrain.basemapDistance = 20000f;
            terrain.heightmapPixelError = pixelError;
            terrain.drawTreesAndFoliage = false;
            terrain.allowAutoConnect = false;
            return material;
        }

        void BuildBackdropTerrain(int layer, string name, MapBackdrop backdrop, float pixelError)
        {
            BuildBackdropMaps(backdrop, map.Recipe.RoundedMountains, out var color, out var material);
            BuildTerrain(layer, name, new Vector3(backdrop.Origin, 0, backdrop.Origin), backdrop.Extent, backdrop.Samples,
                backdrop.MaxHeight + 1f, Own(color), Own(material), backdrop.HeightAt, pixelError);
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

        static Texture2D NewTexture(string name, int size, bool linear = false)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, true, linear)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
        }


        // Mapa kolorów i mapa „z czego jest ziemia” dla terenu mapy (1 piksel = 1 m).
        // Do tego mapa trawy: R gęstość, G wysokość (shader Osada/Grass).
        static void BuildGroundMaps(MapData map, out Texture2D color, out Texture2D material, out Texture2D grass)
        {
            int n = MapData.Resolution;
            color = NewTexture("Ground", n);
            material = NewTexture("GroundMaterial", n, true);
            grass = NewTexture("Grass", n, true);
            bool rounded = map.Recipe.RoundedMountains;
            bedrock = map.Recipe.Bedrock;
            riverLevels = bedrock == Bedrock.Sandstone ? BuildRiverLevels(map) : null;
            var fords = FordField.Build(map);
            var colors = new Color32[n * n];
            var materials = new Color32[n * n];
            var grasses = new Color32[n * n];
            System.Threading.Tasks.Parallel.For(0, n, z =>
            {
                for (int x = 0; x < n; x++)
                {
                    int i = MapData.Index(x, z);
                    float slope = Slope(map.Heights, n, x, z, 1f);
                    colors[i] = GroundColor(map.Types[i], map.Ground[i], map.Forest[i], map.Heights[i], x, z, slope, rounded,
                        out materials[i]);
                    // Bród (decyzja gracza): kamieniste dno, otoczaki jasne i ciemniejsze, z ciemnymi szparami.
                    if (map.Ground[i] == GroundKind.RiverBed)
                    {
                        float ford = FordField.At(fords, x, z);
                        if (ford > 0.02f)
                        {
                            float cobble = Noise.Value(x / 1.2f, z / 1.2f, 41), tint = Noise.Value(x / 3.5f, z / 3.5f, 42);
                            Color stones = Color.Lerp(new Color32(112, 106, 94, 255), new Color32(168, 160, 140, 255), tint);
                            stones = Color.Lerp(new Color32(78, 74, 64, 255), stones, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.25f, 0.5f, cobble)));
                            colors[i] = Color.Lerp(colors[i], stones, ford);
                        }
                    }
                    grasses[i] = Grass(map.Types[i], map.Forest[i], materials[i], x, z);
                    grasses[i] = WithFlowers(grasses[i], map.Ground[i], map.Forest[i], map.Wetland[i], x, z);
                    if (map.StillWater[i] > 0)
                    {
                        // Dno wody stojącej: ciemny muł.
                        float fine = Noise.Value(x / 5f, z / 5f, 32);
                        colors[i] = Color.Lerp(new Color32(58, 56, 42, 255), new Color32(70, 66, 48, 255), fine);
                        materials[i] = Weights(1, 0, 0, 0);
                        grasses[i] = new Color32(0, 0, 0, 0);
                    }
                }
            });
            foreach (var s in map.Springs)
                WetGround(s, colors, grasses);
            foreach (var c in map.Caves)
                CaveMesh.ClearGrass(map, c, grasses);
            Soften(colors, n);
            color.SetPixels32(colors);
            color.Apply(true, true);
            snowDistance = DistanceToSnow(materials, n);
            material.SetPixels32(materials);
            material.Apply(true, true);
            grass.SetPixels32(grasses);
            grass.Apply(false, true);
        }

        // [decyzja gracza z 2026-12-29] Wokół źródła i wzdłuż strumyka ciemniejsza, mokra ziemia i bujniejsza trawa; w wodzie
        // trawa nie rośnie. [liczby: propozycja Claude] Pas mokrej trawy poszerza się tam, gdzie strumyk ginie.
        static void WetGround(SpringData s, Color32[] colors, Color32[] grasses)
        {
            for (int z = (int)s.MinZ; z < s.MaxZ; z++)
            for (int x = (int)s.MinX; x < s.MaxX; x++)
            {
                float px = x + 0.5f, pz = z + 0.5f, pool = s.PoolDistance(px, pz), stream = s.StreamDistance(px, pz, out _, out float t, out _);
                float d = Mathf.Min(pool, stream), reach = pool < stream ? 4f : Mathf.Lerp(2.4f, 4.2f, t);
                if (d > reach)
                    continue;
                int i = MapData.Index(x, z);
                float wet = 1 - Mathf.SmoothStep(0, 1, d / reach);
                colors[i] = Color.Lerp(colors[i], new Color32(56, 88, 42, 255), wet * 0.75f);
                if (d < (pool < stream ? 0.6f : 0.15f) && t < 0.93f)
                {
                    grasses[i] = new Color32(0, 0, 0, 0);
                    continue;
                }
                float lush = s.Kind == SpringKind.Rock && pool < stream ? 0.45f : 1f;   // skalne: mało zieleni
                grasses[i].r = (byte)Mathf.Lerp(grasses[i].r, 255 * lush, wet);
                grasses[i].g = (byte)Mathf.Lerp(grasses[i].g, 235 * lush, wet);
                if (d < 1f)
                    grasses[i].b = 0;
            }
        }

        // Ile trawy rośnie w punkcie i jak wysokiej: gęsto na łąkach, trochę rzadziej i niżej w lesie, rzadko na halach,
        // z gołymi plamami i kępami wyższej trawy; nic w wodzie, na skale, na ziemi i w śniegu.
        static Color32 Grass(TerrainType type, byte forestDensity, Color32 material, float x, float z)
        {
            if (type == TerrainType.DeepWater || type == TerrainType.ShallowWater)
                return new Color32(0, 0, 0, 0);
            // [decyzja gracza 2026-12-29] Trawa rośnie też na dnie lasu: ściółka (material.r) przeszkadza jej tylko trochę.
            float soil = forestDensity > 0 ? material.r * 0.12f : material.r;
            float cover = Mathf.Clamp01(1f - (soil + material.g + material.b + material.a) / 255f);
            cover = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.25f, 0.9f, cover));
            cover *= forestDensity == 2 ? 0.85f : forestDensity == 1 ? 0.95f : 1f;
            bool mountain = type == TerrainType.Mountain || type == TerrainType.Peak;
            if (mountain)
                cover *= 0.7f;
            cover *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.22f, 0.45f, Noise.Fbm(x / 14f, z / 14f, 36, 2)));
            float tall = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.35f, 0.75f, Noise.Fbm(x / 30f, z / 30f, 37, 2)));
            if (mountain)
                tall *= 0.4f;
            else if (forestDensity > 0)
                tall = 0.15f + tall * 0.6f;   // w lesie niższa niż na łące, ale widoczna
            return new Color32((byte)(cover * 255), (byte)(tall * 255), 0, 0);
        }

        // Rodzaje kwiatów w mapie trawy (kanał A = rodzaj * FlowerKindStep; shader Osada/Flowers).
        const int FlowerKindStep = 36;
        const byte Chamomile = 1, Dandelion = 2, Marigold = 3, Bellflower = 4, Alpine = 5, Heather = 6;

        // [decyzja gracza] Kwiaty: pojedyncze kwiaty między trawą, tylko blisko kamery (do ok. 140 m).
        // [propozycja Claude, przyjęta przez gracza] Drobne, w skupiskach, niezbyt gęsto: gdzieniegdzie większa
        // plama, gdzie indziej prawie żadnych. Rodzaj zależy od ziemi: żyzna łąka: rumianki i mniszki,
        // mokra łąka: kaczeńce, sucha murawa: dzwonki, hala: drobne kwiaty w różnych kolorach,
        // wrzosowisko: kępki wrzosu; w lesie, na piargu, w wodzie i na skale nic.
        // Gęstość (kanał B) to szansa na kwiat w oczku siatki kwiatów (ok. 0,6 m); rośnie tylko tam, gdzie trawa.
        static Color32 WithFlowers(Color32 grass, GroundKind ground, byte forest, WetlandKind wetland, int x, int z)
        {
            byte kind = ground switch
            {
                GroundKind.FertileMeadow => Chamomile,
                GroundKind.WetMeadow => Marigold,
                GroundKind.DryGrassland => Bellflower,
                GroundKind.AlpineMeadow => Alpine,
                GroundKind.Heath => Heather,
                _ => 0
            };
            if (kind == 0 || forest != 0 || grass.r < 40 || (wetland != WetlandKind.None && wetland != WetlandKind.Swamp))
                return grass;
            // Region: na części łąk prawie nie ma kwiatów (szum co ok. 150 m).
            float region = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.3f, 0.7f, Noise.Fbm(x / 150f, z / 150f, 41, 2)));
            if (region <= 0)
                return grass;
            // Plamy (ok. 30 m) i drobne skupiska (ok. 5 m) w nich; poza plamami pojedyncze skupiska.
            float patch = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.5f, 0.75f, Noise.Fbm(x / 30f, z / 30f, 42, 2)));
            float clump = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.4f, 0.65f, Noise.Fbm(x / 5f, z / 5f, 43, 2)));
            float density = region * clump * (0.2f + 0.8f * patch) * (grass.r / 255f);
            // Wrzos rośnie gęstymi kępkami, reszta to pojedyncze kwiaty.
            density *= kind == Heather ? 1f : 0.7f;
            if (density < 0.02f)
                return grass;
            // Na żyznej łące płaty rumianków i mniszków, na granicy przemieszane.
            if (kind == Chamomile)
            {
                float mix = Noise.Fbm(x / 45f, z / 45f, 44, 2) + (Noise.Hash(45, x, z) & 0xFF) / 255f * 0.16f - 0.08f;
                if (mix > 0.5f)
                    kind = Dandelion;
            }
            grass.b = (byte)(density * 255);
            grass.a = (byte)(kind * FlowerKindStep);
            return grass;
        }

        static void BuildBackdropMaps(MapBackdrop backdrop, bool rounded, out Texture2D color, out Texture2D material)
        {
            int size = backdrop.Samples - 1;
            color = NewTexture("Backdrop", size);
            material = NewTexture("BackdropMaterial", size, true);
            var colors = new Color32[size * size];
            var materials = new Color32[size * size];
            System.Threading.Tasks.Parallel.For(0, size, iz =>
            {
                for (int ix = 0; ix < size; ix++)
                {
                    int i = iz * backdrop.Samples + ix;
                    float x = backdrop.Origin + (ix + 0.5f) * backdrop.Spacing;
                    float z = backdrop.Origin + (iz + 0.5f) * backdrop.Spacing;
                    float slope = Slope(backdrop.Heights, backdrop.Samples, ix, iz, backdrop.Spacing);
                    var c = GroundColor(backdrop.Types[i], backdrop.Ground[i], backdrop.Forest[i], backdrop.Heights[i], x, z, slope, rounded,
                        out materials[iz * size + ix]);
                    colors[iz * size + ix] = Darken(c, DistanceOutsideMap(x, z));
                }
            });
            Soften(colors, size);
            color.SetPixels32(colors);
            color.Apply(true, true);
            material.SetPixels32(materials);
            material.Apply(true, true);
        }

        // Nachylenie terenu (m na m) w punkcie siatki wysokości o boku n i odstępie spacing.
        static float Slope(float[] heights, int n, int x, int z, float spacing)
        {
            int x0 = Mathf.Max(0, x - 1), x1 = Mathf.Min(n - 1, x + 1);
            int z0 = Mathf.Max(0, z - 1), z1 = Mathf.Min(n - 1, z + 1);
            float dx = (heights[z * n + x1] - heights[z * n + x0]) / ((x1 - x0) * spacing);
            float dz = (heights[z1 * n + x] - heights[z0 * n + x]) / ((z1 - z0) * spacing);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static float DistanceOutsideMap(float x, float z)
        {
            float dx = Mathf.Max(0, Mathf.Max(-x, x - MapData.SizeMeters));
            float dz = Mathf.Max(0, Mathf.Max(-z, z - MapData.SizeMeters));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // Jasność w punkcie: 1 na mapie, OutsideDarkening dalej za granicą (używa jej też woda).
        internal static float OutsideShade(float x, float z)
        {
            float k = Mathf.SmoothStep(0, 1, DistanceOutsideMap(x, z) / DarkeningWidth);
            return Mathf.Lerp(1, OutsideDarkening, k);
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

        // Kolor ziemi w punkcie i to, z czego jest ziemia (material: R ziemia, G skała, B śnieg, A żwir, reszta to trawa).
        // Rodzaje ziemi różnią się tylko delikatnym odcieniem zieleni o podobnej jasności (decyzja gracza):
        // z daleka mapa to spójna, naturalna zieleń, a rodzaje ziemi widać jako łagodne zmiany odcienia.
        // Bez kolorowych plamek. Cieplej i żółtawo na sucho, chłodniej przy wodzie:
        //   - żyzna łąka: zwykła zieleń (bazowa); mokra łąka: trochę chłodniejsza i ciemniejsza;
        //     sucha murawa: cieplejsza, lekko żółtawa; wrzosowisko: oliwkowa (nie zmienia się z porą roku);
        //     hala: odrobinę jaśniejsza, świeża; piarg: szarozielony (to kamienie),
        //   - skała w warstwach, śnieg, a pod wodą dno: żwir i piasek na płyciznach, muł w nurcie.
        // W lesie ziemię przykrywa ściółka, a na stromych zboczach poza górami prześwituje ziemia i skała.
        static Color32 GroundColor(TerrainType type, GroundKind ground, byte forestDensity, float h, float x, float z,
                                   float slope, bool rounded, out Color32 material)
        {
            float patches = Noise.Fbm(x / 70f, z / 70f, 31, 3);   // duże plamy
            float fine = Noise.Value(x / 5f, z / 5f, 32);           // drobne zróżnicowanie
            float shade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.3f, 0.7f, patches));
            float litter = forestDensity == 2 ? 0.75f : forestDensity == 1 ? 0.35f : 0f;
            Color grass;
            switch (ground)
            {
                case GroundKind.RiverBed:
                    if (type == TerrainType.DeepWater)
                    {
                        material = Weights(0.7f, 0, 0, 0.3f);
                        return Color.Lerp(new Color32(84, 84, 68, 255), new Color32(110, 104, 84, 255), fine);
                    }
                    material = Weights(0, 0, 0, 1);
                    return Color.Lerp(new Color32(170, 160, 126, 255), new Color32(146, 138, 112, 255), fine);
                case GroundKind.Gravel:
                    // Łacha: jasny żwir i piasek, jak dno na płyciźnie, tylko suchy (trochę jaśniejszy).
                    material = Weights(0, 0, 0, 1);
                    return Color.Lerp(new Color32(186, 176, 146, 255), new Color32(160, 152, 128, 255), fine);
                case GroundKind.Snow:
                case GroundKind.Rock:
                case GroundKind.Scree when type == TerrainType.Mountain || type == TerrainType.Peak:
                case GroundKind.AlpineMeadow when type == TerrainType.Mountain || type == TerrainType.Peak:
                    return MountainColor(type, ground, h, x, z, slope, patches, fine, litter, rounded, out material);
                case GroundKind.Scree:
                {
                    material = Weights(0.1f, 0.1f, 0, 0.5f);
                    return Color.Lerp(ScreeColor(fine, shade), new Color32(118, 110, 96, 255), litter * 0.5f);
                }
                case GroundKind.AlpineMeadow:
                    grass = AlpineColor(shade);
                    break;
                case GroundKind.WetMeadow:
                    grass = Color.Lerp(new Color32(80, 134, 70, 255), new Color32(75, 126, 66, 255), shade);
                    break;
                case GroundKind.DryGrassland:
                    grass = Color.Lerp(new Color32(106, 140, 60, 255), new Color32(100, 132, 56, 255), shade);
                    break;
                case GroundKind.Heath:
                    grass = Color.Lerp(new Color32(102, 130, 66, 255), new Color32(96, 124, 62, 255), shade);
                    break;
                default: // żyzna łąka
                    // [decyzja gracza 2026-12-13: styl wersji 3] Łąki oliwkowe: na ekranie, w ciepłym świetle dnia, zieleń ok. 1,15–1,2 raza
                    // mocniejsza od czerwieni (wzorzec ok. 1,12), więc kolory łąk są trochę chłodniejsze niż dawniej [propozycja Claude].
                    grass = Color.Lerp(new Color32(90, 140, 58, 255), new Color32(85, 132, 55, 255), shade);
                    break;
            }
            grass = Color.Lerp(grass, grass * 0.9f, fine);
            grass = Color.Lerp(grass, new Color32(74, 80, 50, 255), litter);    // ściółka i cień lasu
            // Góry zaokrąglone i wzgórza u ich stóp: zbocze porasta las, ziemia i skała prześwitują dopiero na urwiskach.
            // Pod lasem (także na zboczach przełomów, decyzja gracza: las schodzi po zboczu) zbocze zostaje zielone.
            float steepFrom = (rounded && h > 50f) || forestDensity != 0 ? 1.25f : 0.55f;
            return Steepness(grass, slope, h, x, z, litter, steepFrom, out material);
        }

        static Color ScreeColor(float fine, float shade) =>
            Color.Lerp(new Color32(116, 122, 96, 255), new Color32(110, 114, 92, 255), fine * 0.6f + shade * 0.4f);

        static Color AlpineColor(float shade) =>
            Color.Lerp(new Color32(100, 136, 70, 255), new Color32(94, 128, 66, 255), shade);

        // Góry: podłoże według rodzaju ziemi (hala, piarg), a skała i śnieg nakładane płynnie według nachylenia
        // i wysokości (te same progi co w Ground.cs), żeby w rzadszej siatce okolicy nie było kanciastych płatów.
        static Color MountainColor(TerrainType type, GroundKind ground, float h, float x, float z, float slope,
                                   float patches, float fine, float litter, bool rounded, out Color32 material)
        {
            float shade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.3f, 0.7f, patches));
            var rock = Rock(h, x, z, slope);
            Color under = ground == GroundKind.AlpineMeadow ? AlpineColor(shade) : ScreeColor(fine, shade);
            under = Color.Lerp(under, new Color32(74, 80, 50, 255), litter);
            // Góry zaokrąglone (jak Beskidy): skała dopiero na bardzo stromych zboczach, śnieg tylko na najwyższych
            // szczytach (te same progi co w Ground.cs) [propozycja Claude].
            // [decyzja gracza: skała wyraźna, nie rozmazana plama] W Beskidach przejście trawa–skała jest krótkie.
            float rockW = rounded ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.42f, 1.58f, slope))
                : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.85f, 1.25f, slope));
            if (ground == GroundKind.Rock)
                rockW = Mathf.Max(rockW, 0.7f);
            float snowLine = rounded ? (type == TerrainType.Peak ? 131f : 10000f) : type == TerrainType.Peak ? 80f : 92f;
            float snow = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(snowLine - 6f, snowLine + 6f, h + (patches - 0.5f) * 14f))
                         * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.5f, 0.9f, slope + (fine - 0.5f) * 0.3f));
            // Śnieg nie jest jednolity: w zagłębieniach lekko szarawy (od 2026-12-13 kremowy, nie niebieski), a skała miejscami prześwituje.
            snow *= Mathf.Lerp(1f, 0.75f, Mathf.Clamp01((Noise.Value(x / 9f, z / 9f, 35) - 0.7f) * 4f));
            var snowColor = Color.Lerp(new Color32(242, 241, 236, 255), new Color32(218, 220, 222, 255), fine * 0.7f + patches * 0.3f);

            float snowW = snow;
            float rest = (1 - rockW) * (1 - snow);
            float grassW = ground == GroundKind.AlpineMeadow ? rest * (1 - litter) : rest * 0.3f;   // piarg: kamienie przerośnięte trawą
            float soilW = ground == GroundKind.AlpineMeadow ? rest * litter : rest * 0.1f;
            float gravelW = ground == GroundKind.AlpineMeadow ? 0 : rest * 0.6f;
            float rockWeight = Mathf.Max(0, 1 - snowW - grassW - soilW - gravelW);
            material = Weights(soilW, rockWeight, snowW, gravelW);
            return Color.Lerp(Color.Lerp(under, rock, rockW), snowColor, snow);
        }

        // Zmiękcza granice między rodzajami ziemi (rozmycie na ok. 2 m), żeby nie było ostrych linii.
        static void Soften(Color32[] pixels, int n)
        {
            var tmp = new Color32[pixels.Length];
            System.Threading.Tasks.Parallel.For(0, n, z =>
            {
                for (int x = 0; x < n; x++)
                    tmp[z * n + x] = Average(pixels, z * n, n, x, 1);
            });
            System.Threading.Tasks.Parallel.For(0, n, x =>
            {
                for (int z = 0; z < n; z++)
                    pixels[z * n + x] = Average(tmp, x, n, z, n);
            });
        }

        // Średnia 5 pikseli wzdłuż jednej osi: start + k * step dla k w zasięgu ±2 od pos.
        static Color32 Average(Color32[] p, int start, int n, int pos, int step)
        {
            int r = 0, g = 0, b = 0, count = 0;
            for (int k = Mathf.Max(0, pos - 2); k <= Mathf.Min(n - 1, pos + 2); k++)
            {
                var c = p[start + k * step];
                r += c.r;
                g += c.g;
                b += c.b;
                count++;
            }
            return new Color32((byte)(r / count), (byte)(g / count), (byte)(b / count), 255);
        }

        static Color32 Weights(float soil, float rock, float snow, float gravel) =>
            new Color32((byte)(Mathf.Clamp01(soil) * 255), (byte)(Mathf.Clamp01(rock) * 255),
                        (byte)(Mathf.Clamp01(snow) * 255), (byte)(Mathf.Clamp01(gravel) * 255));

        static Color Steepness(Color grass, float slope, float h, float x, float z, float litter, float steepFrom,
                               out Color32 material)
        {
            // Na stromych zboczach trawa się przerzedza i prześwituje ziemia, a dalej skała.
            float earth = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(steepFrom, steepFrom + 0.4f, slope));
            float rock = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(steepFrom + 0.4f, steepFrom + 0.85f, slope));
            var c = Color.Lerp(grass, new Color32(112, 96, 72, 255), earth * 0.7f);
            float soil = Mathf.Max(litter, earth * 0.85f) * (1 - rock);
            material = Weights(soil, rock, 0, 0);
            return Color.Lerp(c, Rock(h, x, z, slope), rock);
        }

        // Skała gór tej mapy (MapRecipe.Bedrock) i poziom rzek w pobliżu: ustawiane przed liczeniem kolorów mapy i okolicy.
        static Bedrock bedrock;
        static float[] riverLevels;

        // Skała w poziomych warstwach o różnych odcieniach, ciemniejsza na urwiskach. Kolor zależy od skały gór mapy
        // [decyzja gracza; odcienie i progi: propozycja Claude]:
        //   - granit: chłodna szarość z drobnym ziarnem, słabo widoczne warstwy, ciemniejsze urwiska,
        //   - wapień: jasnoszary, prawie biały, „kredowy”, wyraźniejsze ławice,
        //   - granit i wapień: granit od ok. 95 m w górę, wapień poniżej ok. 80 m, między nimi płynne przejście
        //     (granica faluje z miejscem, więc boczne żebra są jaśniejsze od grani),
        //   - piaskowiec (Beskidy): ciepła, szarobrązowa, miejscami rudawa skała w grubych ławicach,
        //   - łupek (Beskidy): ciemnoszary, w cienkich warstwach, tylko nisko, w wąwozach wciętych przez rzeki
        //     (do ok. 12–24 m nad poziomem rzeki w promieniu ok. 60 m).
        static Color Rock(float h, float x, float z, float slope)
        {
            float warp = Noise.Fbm(x / 40f, z / 40f, 33, 2) * 6f;
            // Ławice co kilka metrów (jak półki terenu w przełomach, GorgeWalls): każda w swoim odcieniu,
            // z ciemną spoiną pod spodem. Piaskowiec i wapień wyraźnie, granit słabiej.
            float bandMeters = bedrock == Bedrock.Sandstone ? 5f : bedrock == Bedrock.Limestone ? 3.8f : bedrock == Bedrock.GraniteLimestone ? 4.5f : 7f;
            float hb = (h + warp * 0.25f + 1000f) / bandMeters, band = Mathf.Floor(hb), inBand = hb - band;
            float strata = Mathf.Lerp(0.5f + 0.5f * Mathf.Sin((h + warp) * 0.9f), Noise.Value(band * 0.61f, 3.7f, 36), bedrock == Bedrock.Granite ? 0.4f : 0.8f);
            float seamShade = Mathf.Lerp(0.72f, 1f, Mathf.SmoothStep(0, 1, Mathf.Clamp01(inBand / 0.12f)));
            float tone = Noise.Value(x / 25f, z / 25f, 34);
            float grain = Noise.Value(x / 1.5f, z / 1.5f, 38);
            Color c;
            switch (bedrock)
            {
                case Bedrock.Granite:
                    c = Granite(strata, tone, grain);
                    break;
                case Bedrock.Limestone:
                    c = Limestone(strata, tone, grain);
                    break;
                case Bedrock.GraniteLimestone:
                {
                    float line = 87f + (Noise.Fbm(x / 120f, z / 120f, 39, 2) - 0.5f) * 24f;
                    float high = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(line - 8f, line + 8f, h));
                    c = Color.Lerp(Limestone(strata, tone, grain), Granite(strata, tone, grain), high);
                    break;
                }
                default:
                {
                    var sandstone = Color.Lerp(new Color32(124, 110, 90, 255), new Color32(158, 140, 112, 255),
                                               strata * 0.6f + tone * 0.4f);
                    sandstone = Color.Lerp(sandstone, new Color32(150, 108, 76, 255), Mathf.Clamp01(tone - 0.55f) * 1.6f); // rudawe
                    float thin = 0.5f + 0.5f * Mathf.Sin((h + warp * 0.3f) * 3.2f);
                    var shale = Color.Lerp(new Color32(76, 72, 68, 255), new Color32(108, 102, 94, 255), thin * 0.7f + grain * 0.3f);
                    float river = RiverLevelNear(x, z);
                    float gorge = float.IsInfinity(river) ? 0f
                        : 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(river + 12f, river + 24f, h + (tone - 0.5f) * 6f));
                    c = Color.Lerp(sandstone, shale, gorge);
                    break;
                }
            }
            return c * seamShade * Mathf.Lerp(1f, 0.8f, Mathf.InverseLerp(1.2f, 2.2f, slope));
        }

        // Dla Beskidów: najniższy poziom rzeki (m) w promieniu ok. 60 m, na siatce co 8 m; +∞ z dala od rzek.
        static float[] BuildRiverLevels(MapData map)
        {
            int g = MapData.Resolution / 8;
            var levels = new float[g * g];
            for (int k = 0; k < levels.Length; k++)
                levels[k] = float.PositiveInfinity;
            foreach (var river in map.Rivers)
                for (int i = 0; i < river.Points.Count; i += 2)
                {
                    float px = river.Points[i].X, pz = river.Points[i].Y, reach = river.HalfWidths[i] + 60f;
                    int r = Mathf.CeilToInt(reach / 8f), cx = (int)(px / 8f), cz = (int)(pz / 8f);
                    for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int gx = cx + dx, gz = cz + dz;
                        if (gx < 0 || gz < 0 || gx >= g || gz >= g)
                            continue;
                        float ox = gx * 8f + 4f - px, oz = gz * 8f + 4f - pz;
                        if (ox * ox + oz * oz > reach * reach)
                            continue;
                        int c = gz * g + gx;
                        levels[c] = Mathf.Min(levels[c], river.Levels[i]);
                    }
                }
            return levels;
        }

        static float RiverLevelNear(float x, float z)
        {
            if (riverLevels == null)
                return float.PositiveInfinity;
            int g = MapData.Resolution / 8, gx = (int)(x / 8f), gz = (int)(z / 8f);
            return gx < 0 || gz < 0 || gx >= g || gz >= g ? float.PositiveInfinity : riverLevels[gz * g + gx];
        }

        static Color Granite(float strata, float tone, float grain)
        {
            var c = Color.Lerp(new Color32(98, 95, 94, 255), new Color32(134, 131, 130, 255), strata * 0.25f + tone * 0.45f + grain * 0.3f);
            return Color.Lerp(c, new Color32(156, 150, 146, 255), Mathf.Clamp01(grain - 0.8f) * 2f);   // jasne ziarna
        }

        // Wapień: jasny, ciepło-kremowy, ale wyraźnie ciemniejszy od śniegu; cienkie, ciemniejsze spoiny między ławicami.
        static Color Limestone(float strata, float tone, float grain)
        {
            var c = Color.Lerp(new Color32(156, 147, 130, 255), new Color32(198, 188, 168, 255), tone * 0.6f + grain * 0.4f);
            return Color.Lerp(c, new Color32(126, 117, 102, 255), Mathf.Pow(1f - strata, 6f) * 0.7f);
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
                pixels[MapData.Index(x, z)] = cost == MovementCostGrid.Impassable
                    ? new Color32(25, 25, 25, 255)
                    : Color32.Lerp(fast, slow, Mathf.InverseLerp(10f, 50f, cost));
            }
            tex.SetPixels32(pixels);
            tex.Apply(true);
            return tex;
        }
    }
}

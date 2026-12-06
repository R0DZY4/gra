// Wyświetla mapę z symulacji: teren Unity (Terrain), okolicę za brzegiem, wodę (WaterView), drzewa i znacznik startu.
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
        const float NearBackdropSize = 4096f;
        const float FarBackdropSize = 16384f;
        const int BackdropSamples = 513;
        const float BackdropTreeBand = 300f; // m od brzegu mapy, do których rosną drzewa w okolicy
        internal const float OutsideDarkening = 0.62f;
        const float DarkeningWidth = 40f;    // m, na jakiej szerokości przyciemnienie narasta

        readonly MapData map;
        readonly GameObject root;
        readonly TerrainLayer terrainLayer;
        readonly Texture2D groundTexture;
        readonly Texture2D costTexture;
        readonly List<Object> ownedAssets = new List<Object>();
        readonly VegetationView vegetation;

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
            var world = Surroundings.Create(map);
            var near = MapBackdrop.Build(world, NearBackdropSize, BackdropSamples);
            var far = MapBackdrop.Build(world, FarBackdropSize, BackdropSamples, near);
            near.PlaceTrees(map, BackdropTreeBand);
            BuildBackdropTerrain("BackdropNear", near, 6f);
            BuildBackdropTerrain("BackdropFar", far, 12f);

            var water = new WaterView(root.transform, waterMaterial, ownedAssets);
            water.AddMap(map, world);
            water.AddBackdrop("BackdropNearWater", near, world);
            water.AddBackdrop("BackdropFarWater", far, world);
            BuildStartMarker();

            float boundsTop = Mathf.Max(map.MaxHeight, near.MaxHeight) + 40f;
            var bounds = new Bounds(new Vector3(MapData.SizeMeters / 2, boundsTop / 2, MapData.SizeMeters / 2),
                                    new Vector3(FarBackdropSize, boundsTop, FarBackdropSize));
            vegetation = new VegetationView(treeMaterial, bounds, ownedAssets);
            vegetation.AddTrees(map.Trees, map.HeightAt, map.Seed, 1f);
            vegetation.AddTrees(near.Trees, near.HeightAt, map.Seed + 1, OutsideDarkening);
            vegetation.AddReeds(map);
        }

        public bool ShowingCostOverlay { get; private set; }

        public void SetCostOverlay(bool show)
        {
            ShowingCostOverlay = show;
            terrainLayer.diffuseTexture = show ? costTexture : groundTexture;
        }

        // Wołane co klatkę: drzewa i trzcinę rysujemy hurtowo, bez osobnego obiektu na każdą roślinę.
        public void DrawTrees() => vegetation.Draw();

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
            int n = MapData.Resolution;
            var tex = NewTexture("Ground", n);
            var pixels = new Color32[n * n];
            System.Threading.Tasks.Parallel.For(0, n, z =>
            {
                for (int x = 0; x < n; x++)
                {
                    int i = MapData.Index(x, z);
                    float slope = Slope(map.Heights, n, x, z, 1f);
                    pixels[i] = Matte(GroundColor(map.Types[i], map.Forest[i], map.Heights[i], x, z, slope,
                        map.WaterDepth[i] > 0));
                }
            });
            tex.SetPixels32(pixels);
            tex.Apply(true);
            return tex;
        }

        static Texture2D BuildBackdropTexture(MapBackdrop backdrop)
        {
            int size = backdrop.Samples - 1;
            var tex = NewTexture("Backdrop", size);
            var pixels = new Color32[size * size];
            System.Threading.Tasks.Parallel.For(0, size, iz =>
            {
                for (int ix = 0; ix < size; ix++)
                {
                    int i = iz * backdrop.Samples + ix;
                    float x = backdrop.Origin + (ix + 0.5f) * backdrop.Spacing;
                    float z = backdrop.Origin + (iz + 0.5f) * backdrop.Spacing;
                    float slope = Slope(backdrop.Heights, backdrop.Samples, ix, iz, backdrop.Spacing);
                    var c = GroundColor(backdrop.Types[i], backdrop.Forest[i], backdrop.Heights[i], x, z, slope, false);
                    pixels[iz * size + ix] = Matte(Darken(c, DistanceOutsideMap(x, z)));
                }
            });
            tex.SetPixels32(pixels);
            tex.Apply(true);
            return tex;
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

        // Kolor ziemi w punkcie (greybox, ale z naturalnymi przejściami):
        //   - łąki i wzgórza: plamy świeższej i suchszej trawy, na stromiznach prześwituje ziemia,
        //   - góry: skała w warstwach, ciemniejsza na urwiskach; na łagodnych zboczach hale (trawa),
        //     na umiarkowanych piargi; wysoko śnieg, który nie trzyma się stromych ścian,
        //   - bagna: mozaika mchu, trzciny i ciemnego torfu; w oczkach mulisty spód,
        //   - pod wodą dno: piasek i żwir na płyciznach, muł w nurcie.
        static Color32 GroundColor(TerrainType type, byte forestDensity, float h, float x, float z, float slope, bool underWater)
        {
            bool forest = forestDensity > 0;
            float patches = Noise.Fbm(x / 70f, z / 70f, 31, 3);   // duże plamy
            float fine = Noise.Value(x / 5f, z / 5f, 32);           // drobne zróżnicowanie
            switch (type)
            {
                case TerrainType.Meadow:
                {
                    var grass = Color.Lerp(new Color32(146, 192, 98, 255), new Color32(176, 192, 108, 255), patches);
                    grass = Color.Lerp(grass, grass * 0.92f, fine);
                    if (forest)
                        grass = Color.Lerp(grass, new Color32(92, 124, 66, 255), 0.65f);
                    return Steepness(grass, slope, h, x, z);
                }
                case TerrainType.Hill:
                {
                    // Wyżej trawa jest ciemniejsza i bardziej oliwkowa.
                    float k = Mathf.InverseLerp(36f, 70f, h);
                    var grass = Color.Lerp(new Color32(146, 182, 96, 255), new Color32(136, 150, 86, 255), k);
                    grass = Color.Lerp(grass, new Color32(168, 176, 100, 255), patches * 0.5f);
                    grass = Color.Lerp(grass, grass * 0.92f, fine);
                    if (forest)
                        grass = Color.Lerp(grass, new Color32(80, 112, 62, 255), 0.6f);
                    return Steepness(grass, slope, h, x, z);
                }
                case TerrainType.Mountain:
                case TerrainType.Peak:
                    return MountainColor(type, h, x, z, slope, patches, fine, forest);
                // Pod wodą widać dno; kolor wody dodaje shader.
                case TerrainType.DeepWater:
                    return Color.Lerp(new Color32(92, 96, 72, 255), new Color32(120, 116, 88, 255), fine);
                case TerrainType.ShallowWater:
                    return Color.Lerp(new Color32(196, 184, 138, 255), new Color32(168, 160, 124, 255), fine); // piasek i żwir
                case TerrainType.Stream:
                    return Color.Lerp(new Color32(150, 142, 112, 255), new Color32(120, 116, 96, 255), fine);  // żwir
                default:
                    return SwampColor(x, z, fine, underWater);
            }
        }

        static Color Steepness(Color grass, float slope, float h, float x, float z)
        {
            // Na stromych zboczach trawa się przerzedza i prześwituje ziemia, a dalej skała.
            float earth = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 0.95f, slope));
            float rock = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.95f, 1.4f, slope));
            var c = Color.Lerp(grass, new Color32(128, 112, 82, 255), earth * 0.7f);
            return Color.Lerp(c, Rock(h, x, z, slope), rock);
        }

        // Skała w poziomych warstwach o różnych odcieniach, ciemniejsza na urwiskach.
        static Color Rock(float h, float x, float z, float slope)
        {
            float warp = Noise.Fbm(x / 40f, z / 40f, 33, 2) * 6f;
            float strata = 0.5f + 0.5f * Mathf.Sin((h + warp) * 0.9f);
            float tone = Noise.Value(x / 25f, z / 25f, 34);
            var c = Color.Lerp(new Color32(108, 102, 94, 255), new Color32(146, 140, 128, 255), strata * 0.6f + tone * 0.4f);
            c = Color.Lerp(c, new Color32(126, 112, 92, 255), Mathf.Clamp01(tone - 0.6f) * 1.5f); // rdzawe plamy
            return c * Mathf.Lerp(1f, 0.78f, Mathf.InverseLerp(1.2f, 2.2f, slope));
        }

        static Color MountainColor(TerrainType type, float h, float x, float z, float slope, float patches, float fine, bool forest)
        {
            var rock = Rock(h, x, z, slope);
            // Hale: trawa na łagodnych zboczach niżej w górach.
            float alpine = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.8f, 0.45f, slope))
                           * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(100f, 75f, h + patches * 12f));
            var meadow = Color.Lerp(new Color32(128, 146, 84, 255), new Color32(150, 152, 96, 255), patches);
            if (forest)
                meadow = Color.Lerp(meadow, new Color32(80, 106, 62, 255), 0.6f);
            // Piargi: jasny, drobny gruz na umiarkowanych zboczach pod ścianami.
            float scree = Mathf.InverseLerp(0.6f, 0.9f, slope) * Mathf.InverseLerp(1.3f, 1.0f, slope) * Mathf.Clamp01(fine * 1.4f);
            var c = Color.Lerp(rock, new Color32(160, 154, 142, 255), scree * 0.6f);
            c = Color.Lerp(c, meadow, alpine);
            // Śnieg: od ok. 90 m, a na szczytach wszędzie poza stromymi ścianami.
            float snowLine = type == TerrainType.Peak ? 80f : 92f;
            float snow = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(snowLine - 6f, snowLine + 6f, h + (patches - 0.5f) * 14f))
                         * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.5f, 0.8f, slope + (fine - 0.5f) * 0.3f));
            // Śnieg nie jest jednolity: w zagłębieniach i na zawietrznej lekko niebieskawy, a skała miejscami prześwituje.
            var snowColor = Color.Lerp(new Color32(238, 241, 245, 255), new Color32(204, 212, 226, 255), fine * 0.7f + patches * 0.3f);
            snow *= Mathf.Lerp(1f, 0.75f, Mathf.Clamp01((Noise.Value(x / 9f, z / 9f, 35) - 0.7f) * 4f));
            return Color.Lerp(c, snowColor, snow);
        }

        static Color SwampColor(float x, float z, float fine, bool underWater)
        {
            if (underWater)
                return Color.Lerp(new Color32(70, 70, 50, 255), new Color32(88, 86, 60, 255), fine); // muł
            float m = Noise.Fbm(x / 14f, z / 14f, 41, 3);
            var peat = new Color32(82, 80, 56, 255);
            var moss = new Color32(96, 122, 66, 255);
            var reeds = new Color32(156, 150, 86, 255);
            var c = m < 0.5f ? Color.Lerp(peat, moss, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.38f, 0.5f, m)))
                             : Color.Lerp(moss, reeds, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.52f, 0.64f, m)));
            return Color.Lerp(c, c * 0.88f, fine);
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
    }
}

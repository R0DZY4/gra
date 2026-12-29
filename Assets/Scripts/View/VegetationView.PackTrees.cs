// Drzewa, krzaki i rośliny z darmowych paczek (CC0): Nature & Terrain (Avramania, av_), Ultimate Nature i Ultimate Crops
// (Quaternius, q_ i cr_), Low Poly Nature Group (Fábio, lg_), Simple Low Poly Trees (st_), KayKit Forest Nature (kk_).
//
// [decyzja gracza 2026-12-28] Które modele: z Quaterniusa drzewa, kłody, kamienie i rośliny (bez pomarańczowych),
// z Ultimate Crops krzaki i drzewa (bez palm), z Nature Group i Simple Trees tylko drzewa, z Avramanii i KayKit tylko
// modele zaznaczone na podglądzie. [decyzja gracza 2026-12-29] Ze śniegiem są tylko kamienie,
// w okolicy śniegu (MapView.SnowLevel); drzewa, krzaki i rośliny tam nie rosną (MapView.BareSnowyMountain).
// [propozycja Claude] Pliki .obj są przerobione z paczek: każda ściana ma materiał z nazwą części (Wood, Leaf, LeafDark,
// Fruit, Black, C_RRGGBB), najwyżej 2000 trójkątów. Kolory daje gra, więc paczki pasują do siebie i do drzew z Meshy.

using System.Collections.Generic;
using System.Linq;
using Osada.Simulation.Map;
using UnityEngine;

namespace Osada.View
{
    public sealed partial class VegetationView
    {
        static readonly Color AppleLeafColor = new Color32(90, 120, 56, 255);
        static readonly Color AppleColor = new Color32(172, 48, 40, 255);
        static readonly Color PearColor = new Color32(196, 172, 72, 255);     // pomarańcze z paczki jako gruszki
        static readonly Color BerryColor = new Color32(168, 36, 44, 255);
        static readonly Color SnowColor = new Color32(232, 236, 242, 255);
        static readonly Color PlantColor = new Color32(80, 116, 50, 255);
        static readonly Color PlantDarkColor = new Color32(60, 92, 46, 255);

        const float FruitAmongSolitary = 0.3f; // drzewa owocowe zamiast samotnych drzew na łąkach
        const float FruitInForest = 0.02f;     // i dzikie, pojedyncze w lesie

        Mesh[][] appleLods, pearLods;
        Mesh[][] deadLods, deadBirchLods;
        Mesh[][] berryBushLods;

        void LoadPackTrees()
        {
            appleLods = PackTrees("PaczkaJablon", 1f);
            pearLods = PackTrees("PaczkaGrusza", 1f);
            deadLods = PackTrees("Uschniete", 0.7f);
            deadBirchLods = PackTrees("UschnieteBrzoza", 0.7f);
            berryBushLods = PackBushes("Jagody", 2.2f / 1.6f);
        }

        // Część bryły z nazwy materiału: 0 drewno, 1 liście, 2 owoce albo czarne kreski brzozy.
        static int PartOf(string material) =>
            material.StartsWith("Leaf") ? 1 : material.StartsWith("Fruit") || material.StartsWith("Black") ? 2 : 0;

        // Drzewa z jednego folderu Resources/Trees. widthToHeight, conifer: jak w ModelTrees.
        Mesh[][] PackTrees(string folder, float widthToHeight, bool conifer = false)
        {
            var variants = new List<Mesh[]>();
            foreach (var model in Resources.LoadAll<GameObject>("Trees/" + folder).Where(m => m.transform.parent == null).OrderBy(m => m.name))
            {
                var source = new PropSource { Name = model.name };
                if (!ReadModel(model, source.Points, new List<Vector2>(), source.Triangles, source.Materials))
                    continue;
                var lods = ConvertPackTree(source, widthToHeight, conifer);
                foreach (var mesh in lods)
                    Own(mesh);
                variants.Add(lods);
            }
            return variants.Count > 0 ? variants.ToArray() : null;
        }

        static Mesh[] ConvertPackTree(PropSource source, float widthToHeight, bool conifer)
        {
            var points = source.Points;
            var bounds = BoundsOf(points);
            float height = bounds.size.y;
            var foot = points.Where(p => p.y < bounds.min.y + height * 0.04f).ToList();
            float cx = foot.Average(p => p.x), cz = foot.Average(p => p.z);
            // Te same zasady co w ConvertModel: wysokość 1, szerokość z proporcji modelu, najwyżej MaxModelWidth gatunku.
            float spread = points.Max(p => Mathf.Max(Mathf.Abs(p.x - cx), Mathf.Abs(p.z - cz))) * 2f;
            float across = 1f / Mathf.Max(height * widthToHeight, spread / MaxModelWidth);
            for (int i = 0; i < points.Count; i++)
                points[i] = new Vector3((points[i].x - cx) * across, (points[i].y - bounds.min.y) / height, (points[i].z - cz) * across);

            Vector3 low = Vector3.one * float.MaxValue, high = Vector3.one * float.MinValue;
            float footRadius = 0f;
            for (int c = 0; c < source.Triangles.Count; c++)
            {
                var p = points[source.Triangles[c]];
                if (PartOf(source.Materials[c / 3]) == 1)
                {
                    low = Vector3.Min(low, p);
                    high = Vector3.Max(high, p);
                }
                else if (p.y < 0.05f)
                    footRadius = Mathf.Max(footRadius, new Vector2(p.x, p.z).magnitude);
            }
            bool leaves = low.x < float.MaxValue;
            var near = BuildParts(source, points, low, high, source.Name + "_0");
            if (!leaves)
                return new[]
                {
                    near,
                    BuildParts(source, Simplify(points, 0.035f), low, high, source.Name + "_1"),
                    BuildParts(source, Simplify(points, 0.07f), low, high, source.Name + "_2")
                };
            return new[] { near, FarTree(source.Name, 1, conifer, low, high, footRadius), FarTree(source.Name, 2, conifer, low, high, footRadius) };
        }

        static Mesh BuildParts(PropSource source, List<Vector3> points, Vector3 low, Vector3 high, string name)
        {
            var b = new MeshBuilder();
            var seen = new HashSet<(Vector3, Vector3)>();
            for (int f = 0; f < source.Materials.Count; f++)
            {
                Vector3 p = points[source.Triangles[f * 3]], q = points[source.Triangles[f * 3 + 1]], r = points[source.Triangles[f * 3 + 2]];
                var normal = Vector3.Cross(q - p, r - p);
                if (normal.sqrMagnitude < 1e-14f || !seen.Add((p + q + r, normal.normalized)))
                    continue;
                int part = PartOf(source.Materials[f]);
                float tone = 0f;
                if (part == 1)
                {
                    // Wierzch korony jaśniejszy, spód ciemniejszy, jak na drzewach z Meshy.
                    tone = (Mathf.InverseLerp(low.y, high.y, (p.y + q.y + r.y) / 3f) - 0.5f) * 0.3f;
                    if (source.Materials[f].StartsWith("LeafDark"))
                        tone -= 0.12f;
                }
                var t = new Vector2(tone, 0f);
                b.Triangle(part, p, q, r, t, t, t);
            }
            return b.Build(name);
        }

        // Krzaki z Resources/Bushes: szerokość 1, spód w 0, wysokość z proporcji modelu.
        // ratio: szerokość / wysokość, w jakich gra skaluje ten rodzaj krzaka (AddBushes).
        Mesh[][] PackBushes(string folder, float ratio)
        {
            var variants = new List<Mesh[]>();
            foreach (var model in Resources.LoadAll<GameObject>("Bushes/" + folder).Where(m => m.transform.parent == null).OrderBy(m => m.name))
            {
                var source = new PropSource { Name = model.name };
                if (!ReadModel(model, source.Points, new List<Vector2>(), source.Triangles, source.Materials))
                    continue;
                var bounds = BoundsOf(source.Points);
                float width = Mathf.Max(bounds.size.x, bounds.size.z);
                float tall = Mathf.Clamp(bounds.size.y / width * ratio, 0.6f, 1.4f);
                var points = source.Points.Select(p => new Vector3((p.x - bounds.center.x) / width,
                    (p.y - bounds.min.y) / bounds.size.y * tall, (p.z - bounds.center.z) / width)).ToList();
                Vector3 low = Vector3.zero, high = Vector3.up * tall;
                variants.Add(new[]
                {
                    Own(BuildParts(source, points, low, high, source.Name + "_0")),
                    Own(BuildParts(source, Simplify(points, 0.22f), low, high, source.Name + "_1"))
                });
            }
            return variants.Count > 0 ? variants.ToArray() : null;
        }

        // --- Rośliny (Resources/Plants) ---

        static readonly float[] PlantLods = { 55f, 120f };

        // Wysokość rośliny w metrach (model ma własne proporcje).
        static readonly Dictionary<string, float> PlantHeights = new Dictionary<string, float>
        {
            { "q_plant_1", 0.55f }, { "q_plant_2", 1.1f }, { "q_plant_3", 0.65f }, { "q_plant_4", 0.65f }, { "q_plant_5", 0.75f },
            { "q_flowers", 0.6f }, { "q_grass", 0.85f }, { "q_grass_2", 0.95f }, { "q_grass_short", 0.5f },
            { "av_fern", 0.55f }, { "av_flowers", 0.5f }
        };

        // [propozycja Claude] Gdzie co rośnie.
        static readonly string[] ForestPlants = { "av_fern", "av_fern", "q_plant_1", "q_plant_3", "q_plant_4" };
        static readonly string[] MeadowPlants = { "av_flowers", "q_flowers", "q_grass_short", "q_plant_1" };
        static readonly string[] WetPlants = { "q_grass", "q_grass_2", "q_grass_short", "q_plant_4" };
        static readonly string[] DryPlants = { "q_plant_2", "q_plant_5", "q_grass_short" };
        static readonly string[] AlpinePlants = { "av_flowers", "q_flowers" };

        // Pojedyncze, większe rośliny między trawą i w podszyciu. Tylko wygląd, z własnym losem.
        public void AddPlants(MapData map)
        {
            var kinds = new Dictionary<string, Layer>();
            foreach (var model in Resources.LoadAll<GameObject>("Plants").Where(m => m.transform.parent == null).OrderBy(m => m.name))
            {
                if (!PlantHeights.ContainsKey(model.name))
                    continue;
                var source = new PropSource { Name = model.name };
                if (ReadModel(model, source.Points, new List<Vector2>(), source.Triangles, source.Materials))
                    kinds[model.name] = PlantLayer(source);
            }
            if (kinds.Count == 0)
                return;
            var random = new System.Random(map.Seed + 457);
            const float block = 2.5f;
            int n = MapData.Resolution;
            for (float bz = 0; bz < MapData.SizeMeters; bz += block)
            for (float bx = 0; bx < MapData.SizeMeters; bx += block)
            {
                float x = bx + (float)random.NextDouble() * block, z = bz + (float)random.NextDouble() * block;
                float chance = (float)random.NextDouble(), pick = (float)random.NextDouble();
                float size = 0.75f + (float)random.NextDouble() * 0.6f, angle = (float)random.NextDouble() * 360f;
                int cx = Mathf.Min((int)x, n - 1), cz = Mathf.Min((int)z, n - 1), i = MapData.Index(cx, cz);
                var t = map.Types[i];
                var g = map.Ground[i];
                if (t == TerrainType.Peak || t == TerrainType.DeepWater || t == TerrainType.ShallowWater || map.StillWater[i] > 0 || map.WaterDepth[i] > 0)
                    continue;
                string[] names;
                float probability;
                if (map.Forest[i] != 0)
                {
                    names = ForestPlants;
                    probability = 0.06f;
                }
                else if (g == GroundKind.WetMeadow)
                {
                    names = WetPlants;
                    probability = 0.03f;
                }
                else if (g == GroundKind.FertileMeadow)
                {
                    names = MeadowPlants;
                    probability = Noise.Fbm(x / 45f, z / 45f, 91, 3) > 0.55f ? 0.035f : 0.006f;
                }
                else if (g == GroundKind.DryGrassland || g == GroundKind.Heath)
                {
                    names = DryPlants;
                    probability = 0.012f;
                }
                else if (g == GroundKind.AlpineMeadow)
                {
                    names = AlpinePlants;
                    probability = 0.01f;
                }
                else
                    continue;
                if (chance > probability || Slope(map, cx, cz) > 0.7f || InSpring(map, x, z, 0.8f))
                    continue;
                string name = names[Mathf.Min((int)(pick * names.Length), names.Length - 1)];
                if (!kinds.TryGetValue(name, out var layer))
                    continue;
                float h = PlantHeights[name] * size;
                AddOnSlope(layer, map, new Vector3(x, map.HeightAt(x, z) - 0.03f, z), angle, Vector3.one * h, h * 1.5f);
            }
            foreach (var layer in kinds.Values)
                Finish(layer);
        }

        // [decyzja gracza 2026-12-29] Paprocie i inne niskie rośliny układają się na zboczu razem z terenem: rozeta leży wzdłuż
        // stoku, a nie stoi pionowo z jedną stroną w powietrzu. [propozycja Claude] Pochylenie w 85%, bo liście i tak ciągną
        // trochę do góry; na stromym roślina jest niższa, a na prawie pionowej ścianie nie rośnie wcale.
        const float SlopeFollow = 0.85f, TooSteep = 1.25f;

        static void AddOnSlope(Layer layer, MapData map, Vector3 at, float yaw, Vector3 scale, float height)
        {
            // Nachylenie na szerokości rośliny, nie w jednym punkcie: teren ma płaskie, trójkątne ściany.
            float r = Mathf.Max(Mathf.Max(scale.x, scale.z) * 0.45f, 0.3f);
            float gx = (map.HeightAt(at.x + r, at.z) - map.HeightAt(at.x - r, at.z)) / (2f * r);
            float gz = (map.HeightAt(at.x, at.z + r) - map.HeightAt(at.x, at.z - r)) / (2f * r);
            float steep = Mathf.Sqrt(gx * gx + gz * gz);
            if (steep > TooSteep || MapView.BareSnowyMountain(map, at.x, at.z) || map.Caves.Count > 0 && Caves.Covers(map, at.x, at.z, 0.5f))
                return;
            var normal = new Vector3(-gx, 1f, -gz).normalized;
            var tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), SlopeFollow);
            scale.y *= Mathf.Lerp(1f, 0.7f, steep);
            layer.Add(at, Matrix4x4.TRS(at, tilt * Quaternion.Euler(0, yaw, 0), scale), height);
        }

        // Jedna roślina: wysokość 1, każdy materiał modelu to osobna część z własnym kolorem.
        Layer PlantLayer(PropSource source)
        {
            var bounds = BoundsOf(source.Points);
            var points = source.Points.Select(p => new Vector3(p.x - bounds.center.x, p.y - bounds.min.y, p.z - bounds.center.z) / bounds.size.y).ToList();
            var names = source.Materials.Distinct().Take(MeshBuilder.Parts).ToList();
            Mesh Build(List<Vector3> corners, string name)
            {
                var b = new MeshBuilder();
                for (int f = 0; f < source.Materials.Count; f++)
                {
                    Vector3 p = corners[source.Triangles[f * 3]], q = corners[source.Triangles[f * 3 + 1]], r = corners[source.Triangles[f * 3 + 2]];
                    if (Vector3.Cross(q - p, r - p).sqrMagnitude < 1e-14f)
                        continue;
                    var t = new Vector2(((p.y + q.y + r.y) / 3f - 0.5f) * 0.3f, 0f);   // nasada ciemniejsza
                    b.Triangle(Mathf.Max(names.IndexOf(source.Materials[f]), 0), p, q, r, t, t, t);
                }
                return Own(b.Build(name));
            }
            var materials = names.Select(m => NewMaterial("Plant " + m, PlantPartColor(m), 1f, FernSway, StemFlutter, true, 0.8f)).ToArray();
            return new Layer(new[] { Build(points, source.Name + "_0"), Build(Simplify(points, 0.12f), source.Name + "_1") }, materials, PlantLods);
        }

        static Color PlantPartColor(string material)
        {
            if (material.StartsWith("C_") && material.Length >= 8 && ColorUtility.TryParseHtmlString("#" + material.Substring(2, 6), out var color))
                return color;
            return material.StartsWith("LeafDark") ? PlantDarkColor : material.StartsWith("Leaf") ? PlantColor : TrunkColor;
        }
    }
}

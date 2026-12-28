// Kłody, pniaki i lilie wodne z paczki „Ultimate Nature Pack” (Quaternius, licencja CC0: docs/licencje).
//
// [decyzja gracza 2026-12-28] Z paczki są w grze: 14 kamieni (Rocks/Skala i Rocks/SkalaMech, VegetationView.RockModels.cs),
// 2 kłody, 2 pniaki i lilia z różowym kwiatem (Assets/Resources/Props/<Rodzaj>).
// [propozycja Claude] Modele nie mają tekstur, tylko nazwane materiały: z nazwy wynika część bryły, a kolor daje gra.
// Rozmieszczenie bez zmian. Kłody z kodu zostają obok tych z paczki; bez modeli w folderze są same bryły z kodu.

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Osada.View
{
    public sealed partial class VegetationView
    {
        // [decyzja gracza 2026-12-28] Kłody z paczki mają różne długości i grubości. [propozycja Claude] Grubość od cienkiego pniaczka
        // po gruby pień (cienkie częściej), długość liczona z grubości: w tych granicach huby i sęki się nie rozciągają.
        const float ThinLog = 0.75f, ThickLog = 2f;         // razy zwykła grubość kłody (0,45–0,75 m)
        const float ShortLog = 3.2f, LongLog = 9f;          // długość / grubość
        static readonly Color LogWoodColor = new Color32(84, 67, 53, 255);   // drewno z korą, jak pnie drzew
        static readonly Color LilyPinkColor = new Color32(206, 120, 156, 255);

        bool stumpModels;   // czy pniaki są z modeli
        Texture2D woodPalette;

        static bool PackLogAt(float x, float z) => Hash01(x, z, 61) < 0.5f;

        // Rozmiar kłody z paczki, z położenia (kłody z kodu bez zmian).
        void FitLog(float x, float z, ref float length, ref float thick)
        {
            if (packLogLods == null || !PackLogAt(x, z))
                return;
            thick *= Mathf.Lerp(ThinLog, ThickLog, Mathf.Pow(Hash01(x, z, 62), 1.6f));
            length = thick * Mathf.Lerp(ShortLog, LongLog, Hash01(x, z, 63));
        }

        // [decyzja gracza 2026-12-28] Brąz kłód i pniaków z paczki różni się między sztukami. [kolory: propozycja Claude]
        // [decyzja gracza 2026-12-29] Ciemniejsze: jasne, piaskowe kłody nie pasowały do lasu. Od średniego po bardzo ciemny brąz.
        Material BrownWood(float brightness)
        {
            var m = NewMaterial("LogWood", LogWoodColor, brightness, DeadSway, 0, true, 0.3f);
            if (woodPalette == null)
                woodPalette = Own(BuildTonePalette("WoodTonePalette", new Color(1.25f, 1.2f, 1.1f), new Color(0.5f, 0.47f, 0.45f)));
            m.SetTexture("_BaseMap", woodPalette);
            m.SetFloat("_TreeTint", 1f);
            return m;
        }

        void LoadPackModels()
        {
            var stumps = PropModels("Pniak", ConvertStump);
            stumpModels = stumps != null;
            packLogLods = PropModels("Kloda", ConvertLog);
            logLods = TreeMeshes(BuildLog, 2);
            stumpLods = stumps ?? TreeMeshes(BuildStump, 2);
        }

        // Część modelu (punkty, trójkąty) z nazwą materiału każdej ściany.
        sealed class PropSource
        {
            public string Name;
            public List<Vector3> Points = new List<Vector3>();
            public List<int> Triangles = new List<int>();
            public List<string> Materials = new List<string>();
        }

        Mesh[][] PropModels(string folder, System.Func<PropSource, Mesh[]> convert)
        {
            var variants = new List<Mesh[]>();
            foreach (var model in Resources.LoadAll<GameObject>("Props/" + folder).Where(m => m.transform.parent == null).OrderBy(m => m.name))
            {
                var source = new PropSource { Name = model.name };
                if (!ReadModel(model, source.Points, new List<Vector2>(), source.Triangles, source.Materials))
                    continue;
                var lods = convert(source);
                foreach (var mesh in lods)
                    Own(mesh);
                variants.Add(lods);
            }
            return variants.Count > 0 ? variants.ToArray() : null;
        }

        static bool IsMoss(string material) => material.Contains("Green");

        static Bounds BoundsOf(List<Vector3> points)
        {
            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (var p in points)
                bounds.Encapsulate(p);
            return bounds;
        }

        // Bryła z przeliczonych punktów. Części: 0 drewno, 1 ciemne drewno, 2 mech.
        static Mesh BuildProp(PropSource source, List<Vector3> points, string name)
        {
            var b = new MeshBuilder();
            for (int f = 0; f < source.Materials.Count; f++)
            {
                Vector3 p = points[source.Triangles[f * 3]], q = points[source.Triangles[f * 3 + 1]], r = points[source.Triangles[f * 3 + 2]];
                if (Vector3.Cross(q - p, r - p).sqrMagnitude < 1e-12f)
                    continue;
                string material = source.Materials[f];
                // Jasny przekrój pniaka i jasny spód hub, ciemniejszy mech w cieniu.
                var tone = material.Contains("LightWood") || material.Contains("Mushroom_Bottom") ? new Vector2(0.35f, -0.3f)
                    : material.Contains("Mushroom_Top") ? new Vector2(0.15f, -0.2f)
                    : material.Contains("DarkGreen") ? new Vector2(-0.25f, 0f) : Vector2.zero;
                b.Triangle(IsMoss(material) ? 2 : 0, p, q, r, tone, tone, tone);
            }
            return b.Build(name);
        }

        // Kłoda: oś wzdłuż X, długość 1, średnica 1, środek w (0, 0, 0), jak BuildLog.
        static Mesh[] ConvertLog(PropSource source)
        {
            var bounds = BoundsOf(source.Points);
            // Średnica i oś z samych końców pnia: gałązki i huby są w środku.
            var ends = source.Points.Where(p => p.z < bounds.min.z + bounds.size.z * 0.03f || p.z > bounds.max.z - bounds.size.z * 0.03f).ToList();
            var trunk = BoundsOf(ends);
            float diameter = Mathf.Max(trunk.size.y, trunk.size.x);
            List<Vector3> Fit(List<Vector3> points) => points.Select(p => new Vector3((p.z - bounds.center.z) / bounds.size.z,
                (p.y - trunk.center.y) / diameter, (trunk.center.x - p.x) / diameter)).ToList();
            return new[]
            {
                BuildProp(source, Fit(source.Points), source.Name + "_0"),
                BuildProp(source, Fit(Simplify(source.Points, diameter * 0.4f)), source.Name + "_1")
            };
        }

        // Pniak: podstawa w 0, pień o średnicy ok. 1 (korzenie i gałązka wystają), wysokość 1,1 (nie ginie w trawie).
        static Mesh[] ConvertStump(PropSource source)
        {
            var bounds = BoundsOf(source.Points);
            float width = Mathf.Max(bounds.size.x, bounds.size.z) / 1.7f;
            float cx = source.Points.Average(p => p.x), cz = source.Points.Average(p => p.z);
            List<Vector3> Fit(List<Vector3> points) => points.Select(p => new Vector3((p.x - cx) / width,
                (p.y - bounds.min.y) / bounds.size.y * 1.1f, (p.z - cz) / width)).ToList();
            return new[]
            {
                BuildProp(source, Fit(source.Points), source.Name + "_0"),
                BuildProp(source, Fit(Simplify(source.Points, width * 0.3f)), source.Name + "_1")
            };
        }

        // Kępa lilii: kilka liści z modelu na tafli, dwa z kwiatem (część 1). null: nie ma modelu.
        Mesh LilyCluster(bool flowers, string prefix, float larger = 1f)
        {
            var model = Resources.LoadAll<GameObject>("Props/Lilia").FirstOrDefault(m => m.transform.parent == null && m.name.StartsWith(prefix));
            var source = new PropSource();
            if (model == null || !ReadModel(model, source.Points, new List<Vector2>(), source.Triangles, source.Materials))
                return null;
            var bounds = BoundsOf(source.Points);
            var b = new MeshBuilder();
            var random = new System.Random(57);
            const int pads = 6;
            // AddWetlandPlants skaluje kępę 3,6 × 1,4 × 3,6: wysokość wyrównana, żeby kwiat nie był spłaszczony.
            const float lift = 3.6f / 1.4f;
            for (int k = 0; k < pads; k++)
            {
                float a = k * 2.4f + Rnd(random, 0f, 0.6f), d = 0.1f + 0.33f * Mathf.Sqrt((k + 0.5f) / pads);
                float size = Rnd(random, 0.2f, 0.3f) * larger / Mathf.Max(bounds.size.x, bounds.size.z);
                var turn = Quaternion.Euler(0, Rnd(random, 0f, 360f), 0);
                var center = new Vector3(Mathf.Cos(a) * d, 0.004f * k, Mathf.Sin(a) * d);
                b.Tone = new Vector2(Rnd(random, -0.12f, 0.12f), Rnd(random, -0.15f, 0.1f));
                Vector3 At(int corner)
                {
                    var p = source.Points[source.Triangles[corner]];
                    p = turn * new Vector3(p.x - bounds.center.x, p.y - bounds.min.y, p.z - bounds.center.z) * size;
                    return center + new Vector3(p.x, p.y * lift, p.z);
                }
                for (int f = 0; f < source.Materials.Count; f++)
                {
                    bool leaf = IsMoss(source.Materials[f]) || source.Materials[f].StartsWith("Leaf");
                    if (leaf || flowers && k % 4 == 0)
                        b.Triangle(leaf ? 0 : 1, At(f * 3), At(f * 3 + 1), At(f * 3 + 2));
                }
            }
            return b.Build("LilyCluster" + (flowers ? "F" : ""));
        }
    }
}

// Drzewa z gotowych modeli (Meshy) zamiast brył budowanych w kodzie.
//
// [decyzja gracza 2026-12-13] Modele drzew wygenerowane w Meshy są w grze. Leżą w Assets/Resources/Trees/<Gatunek>,
// jeden plik .fbx i tekstura .png o tej samej nazwie na model. Gdy gatunek ma kilka modeli, każde drzewo dostaje
// jeden z nich losowo (los z położenia drzewa, więc ten sam las przy każdym uruchomieniu).
// [propozycja Claude] Model jest przerabiany przy starcie na bryłę taką jak drzewa z kodu:
//   - stoi pionowo, podstawa pnia w (0, 0, 0), wysokość 1; szerokość z jego własnych proporcji,
//   - trójkąty dzielone po kolorze tekstury na pień (część 0) i koronę (część 1), na brzozie czarne kreski (część 2),
//   - kolory z materiałów gatunku (paleta gry, śnieg, cętkowanie lasu), a jasność tekstury zostaje jako odcień w UV,
//   - ściany płaskie (każdy trójkąt ma własne wierzchołki), jak w reszcie gry,
//   - z daleka prosty pień i bryły korony w obrysie modelu (CrownFar), świerk: ostrosłupy.
// Model cięższy niż MaxModelTriangles jest pomijany; gatunek bez żadnego modelu zostaje przy bryłach z kodu.

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Osada.View
{
    public sealed partial class VegetationView
    {
        const int MaxModelTriangles = 3000;   // [propozycja Claude] cięższy model trzeba najpierw uprościć (Remesh)
        const float ModelToneContrast = 0.8f; // ile różnic jasności z tekstury zostaje w odcieniu (paleta 0,7–1,3)
        const float ModelToneLimit = 0.4f;
        const float MaxModelWidth = 1.25f;    // [propozycja Claude] model najwyżej o 1/4 szerszy niż gatunek w grze
        const float GroundPatch = 0.05f;      // zielone kępki trawy pod pniem (do tej wysokości) usuwamy

        // Kształt modelu w kodzie: która część bryły.
        enum ModelPart { Trunk = 0, Crown = 1 }   // część 2: kreski brzozy (VegetationView.BirchMarks.cs)

        // Wersje drzewa z modeli w Resources/Trees/<folder>: [wersja][poziom szczegółów].
        //   widthToHeight: proporcje, w jakich gra skaluje ten gatunek (szerokość / wysokość w AddTrees);
        //                  bryła jest o to zwężana, żeby po skalowaniu model miał swoje własne proporcje,
        //   fallback: bryły z kodu, gdy w folderze nie ma żadnego modelu,
        //   conifer: z daleka ostrosłupy zamiast brył, marks: czarne kreski na korze, dorabiane w kodzie (brzoza),
        //   leafSaturation: od jakiego nasycenia zielonkawy kolor to liście (wierzba: srebrzyste, prawie szare liście;
        //                   niżej się nie da, bo kora brzozy i jesionu ma ten sam szarozielony odcień),
        //   leafHue: od jakiej barwy (0-1, HSV) kolor to liście (jesion: kora ma żółtawy odcień 0,10-0,20, liście od 0,35),
        //   strands: zwisające gałązki to osobne kawałki modelu; brązowe końcówki na nich też są liśćmi (wierzba).
        Mesh[][] ModelTrees(string folder, float widthToHeight, System.Func<int, int, Mesh> fallback,
                            bool conifer = false, bool marks = false, float leafSaturation = 0.12f, float leafHue = 0.11f,
                            bool strands = false)
        {
            var variants = new List<Mesh[]>();
            var models = Resources.LoadAll<GameObject>("Trees/" + folder)
                                  .Where(m => m.transform.parent == null)
                                  .OrderBy(m => m.name);
            foreach (var model in models)
            {
                var texture = Resources.Load<Texture2D>("Trees/" + folder + "/" + model.name);
                var lods = ConvertModel(model, texture, widthToHeight, conifer, marks, leafSaturation, leafHue, strands);
                if (lods == null)
                    continue;
                foreach (var mesh in lods)
                    Own(mesh);
                variants.Add(lods);
            }
            return variants.Count > 0 ? variants.ToArray() : TreeMeshes(fallback);
        }

        static float Brightness(Color c) => 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;

        // Jasność białej kory brzozy na ścianie, bez czarnych kresek z tekstury (kreski dorabia AddBirchMarks, tak samo
        // na każdym modelu). -1: ściana cała czarna, czyli sama kreska; dostaje zwykły kolor kory.
        static float BarkLight(Texture2D texture, Vector2 a, Vector2 b, Vector2 c)
        {
            const int steps = 8;
            int bright = 0;
            float sum = 0f;
            for (int i = 0; i < steps; i++)
            for (int j = 0; j < steps - i; j++)
            {
                float u = (i + 1f / 3f) / steps, v = (j + 1f / 3f) / steps;
                var uv = a + (b - a) * u + (c - a) * v;
                var color = texture.GetPixelBilinear(uv.x, uv.y);
                if (Mathf.Max(color.r, Mathf.Max(color.g, color.b)) < 0.35f)
                    continue;
                bright++;
                sum += Brightness(color);
            }
            return bright > 0 ? sum / bright : -1f;
        }

        const float GreyBark = 0.3f;        // próg nasycenia liści (leafSaturation) gatunków z korą bez koloru
        const float LeafHueSpread = 0.1f;   // o ile barwa liści może być bliższa brązu niż typowa barwa liści modelu

        // Żółtobrązowa kora trafia czasem w zakres barw liści. Próg stały by nie pomógł (klony mają i żółte, i zielone
        // liście), więc liczy się typowa barwa liści tego modelu: ściana dużo bliższa brązu to kora. Nie dla brzozy
        // i buka: ich biała i szara kora różni się od liści samym nasyceniem, a w koronie bywają żółte i brunatne kępy.
        static void BarkByHue(float[] hues, ModelPart[] part, int[] pieces)
        {
            var leaves = Enumerable.Range(0, part.Length).Where(f => part[f] == ModelPart.Crown).Select(f => hues[f]).OrderBy(h => h).ToList();
            if (leaves.Count == 0)
                return;
            float lowest = leaves[leaves.Count / 2] - LeafHueSpread;
            // Osobny kawałek z samych liści (kępa korony) zostaje listowiem, choćby miał cieplejszy odcień.
            var (all, green) = CountPieces(pieces, part);
            for (int f = 0; f < part.Length; f++)
                if (part[f] == ModelPart.Crown && hues[f] < lowest && green[pieces[f]] < all[pieces[f]] * 0.98f)
                    part[f] = ModelPart.Trunk;
        }

        // Numer kawałka każdej ściany; kawałek to ściany połączone wspólnymi punktami (te same położenia).
        static int[] Pieces(List<Vector3> points, List<int> triangles)
        {
            var ids = new Dictionary<Vector3Int, int>();
            var parent = new List<int>();
            var corner = new int[triangles.Count];
            for (int i = 0; i < corner.Length; i++)
            {
                var key = Vector3Int.RoundToInt(points[triangles[i]] * 5000f);
                if (!ids.TryGetValue(key, out corner[i]))
                {
                    corner[i] = parent.Count;
                    ids.Add(key, corner[i]);
                    parent.Add(corner[i]);
                }
            }
            var pieces = new int[corner.Length / 3];
            for (int f = 0; f < pieces.Length; f++)
            {
                parent[Root(corner[f * 3])] = Root(corner[f * 3 + 1]);
                parent[Root(corner[f * 3 + 1])] = Root(corner[f * 3 + 2]);
            }
            for (int f = 0; f < pieces.Length; f++)
                pieces[f] = Root(corner[f * 3]);
            return pieces;

            int Root(int i)
            {
                while (parent[i] != i)
                    i = parent[i] = parent[parent[i]];
                return i;
            }
        }

        // Ile ścian ma każdy kawałek i ile z nich to liście.
        static (int[] all, int[] green) CountPieces(int[] pieces, ModelPart[] part)
        {
            var all = new int[pieces.Max() + 1];
            var green = new int[all.Length];
            for (int f = 0; f < pieces.Length; f++)
            {
                all[pieces[f]]++;
                if (part[f] == ModelPart.Crown)
                    green[pieces[f]]++;
            }
            return (all, green);
        }

        const float StrandShare = 0.15f;   // największy kawałek uznawany za gałązkę (część ścian modelu); pień jest większy
        const float StrandLeaves = 0.6f;   // od jakiej części zielonych ścian cały kawałek jest listowiem

        // Mały, osobny kawałek modelu w większości zielony staje się cały koroną: Meshy zostawia na końcach gałązek
        // brązowe i szare plamy.
        static void WholeStrands(int[] pieces, ModelPart[] part, float[] light)
        {
            var (all, green) = CountPieces(pieces, part);
            for (int f = 0; f < part.Length; f++)
            {
                int piece = pieces[f];
                if (part[f] == ModelPart.Crown || all[piece] > part.Length * StrandShare || green[piece] < all[piece] * StrandLeaves)
                    continue;
                part[f] = ModelPart.Crown;
                light[f] = -1f;   // bez odcienia z tekstury: plama miała inną jasność niż liście
            }
        }

        // Punkty, UV i trójkąty całego modelu; false, gdy siatki nie da się odczytać albo jest pusta.
        // materials: nazwa materiału każdej ściany (modele bez tekstury).
        static bool ReadModel(GameObject model, List<Vector3> points, List<Vector2> uvs, List<int> triangles, List<string> materials = null)
        {
            // Wszystkie siatki modelu razem z obrotem jego korzenia (Meshy zapisuje obrót -90° i skalę 100
            // na samym korzeniu); położenie i skala nie mają znaczenia, bo bryłę i tak sprowadzamy do wysokości 1.
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || !mesh.isReadable)
                {
                    Debug.LogWarning($"Model {model.name}: siatka nieczytelna (Read/Write w imporcie), pomijam.");
                    return false;
                }
                var toRoot = filter.transform.localToWorldMatrix;
                bool flip = toRoot.determinant < 0;
                int start = points.Count;
                var vertices = mesh.vertices;
                var meshUvs = mesh.uv;
                for (int i = 0; i < vertices.Length; i++)
                {
                    points.Add(toRoot.MultiplyPoint3x4(vertices[i]));
                    uvs.Add(i < meshUvs.Length ? meshUvs[i] : Vector2.zero);
                }
                var meshTriangles = mesh.triangles;
                if (materials != null)
                {
                    var used = filter.GetComponent<MeshRenderer>().sharedMaterials;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    for (int f = 0; f < mesh.GetIndexCount(s) / 3; f++)
                        materials.Add(s < used.Length && used[s] != null ? used[s].name : "");
                }
                for (int i = 0; i < meshTriangles.Length; i += 3)
                {
                    triangles.Add(start + meshTriangles[i]);
                    triangles.Add(start + meshTriangles[i + (flip ? 2 : 1)]);
                    triangles.Add(start + meshTriangles[i + (flip ? 1 : 2)]);
                }
            }
            return triangles.Count > 0;
        }

        static Mesh[] ConvertModel(GameObject model, Texture2D texture, float widthToHeight, bool conifer, bool marks,
                                   float leafSaturation, float leafHue, bool strands)
        {
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            if (!ReadModel(model, points, uvs, triangles))
                return null;
            int count = triangles.Count / 3;
            if (count == 0)
                return null;
            if (count > MaxModelTriangles)
            {
                Debug.LogWarning($"Model drzewa {model.name} ma {count} trójkątów (najwyżej {MaxModelTriangles}), pomijam go.");
                return null;
            }

            // Podstawa: najniższy punkt; środek: stopa pnia (punkty w najniższych 4% wysokości).
            float minY = points.Min(p => p.y), maxY = points.Max(p => p.y), height = maxY - minY;
            var foot = points.Where(p => p.y < minY + height * 0.04f).ToList();
            float cx = foot.Average(p => p.x), cz = foot.Average(p => p.z);
            // Szerokość z proporcji modelu, ale najwyżej MaxModelWidth szerokości gatunku w grze (szersze są
            // ściskane w poziomie): odstępy między drzewami w lesie są liczone pod tę szerokość.
            float spread = points.Max(p => Mathf.Max(Mathf.Abs(p.x - cx), Mathf.Abs(p.z - cz))) * 2f;
            float across = 1f / Mathf.Max(height * widthToHeight, spread / MaxModelWidth);
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                points[i] = new Vector3((p.x - cx) * across, (p.y - minY) / height, (p.z - cz) * across);
            }

            // Część i jasność każdego trójkąta z koloru tekstury w jego środku.
            var part = new ModelPart[count];
            var light = new float[count];
            var grass = new bool[count];
            var hues = new float[count];
            for (int f = 0; f < count; f++)
            {
                var uv = (uvs[triangles[f * 3]] + uvs[triangles[f * 3 + 1]] + uvs[triangles[f * 3 + 2]]) / 3f;
                var color = texture != null && texture.isReadable ? texture.GetPixelBilinear(uv.x, uv.y) : Color.green;
                Color.RGBToHSV(color, out float hue, out float saturation, out float value);
                // Liście: od żółtej przez zieloną do sinozielonej, wyraźnie nasycone. Pień: brąz, szarość, biel.
                // Czarne kreski brzozy mają przypadkową barwę (bywa zielona), więc ciemne ściany brzozy to zawsze kora.
                bool leaf = saturation > leafSaturation && hue > leafHue && hue < 0.5f && !(marks && value < 0.35f);
                // Trawa pod pniem (tylko tuż przy gruncie, niżej w pętli): zielonkawa także wtedy, gdy próg liści jest wyższy.
                grass[f] = leaf || saturation > 0.2f && hue > 0.11f && hue < 0.5f;
                part[f] = leaf ? ModelPart.Crown : ModelPart.Trunk;
                light[f] = Brightness(color);
                hues[f] = hue;
                if (marks && !leaf && texture != null && texture.isReadable)
                    light[f] = BarkLight(texture, uvs[triangles[f * 3]], uvs[triangles[f * 3 + 1]], uvs[triangles[f * 3 + 2]]);
            }
            var pieces = Pieces(points, triangles);
            if (leafSaturation < GreyBark)
                BarkByHue(hues, part, pieces);
            if (strands)
                WholeStrands(pieces, part, light);
            var loose = LooseModels.Contains(model.name) ? ListPieces(points, triangles, part, pieces) : null;
            if (loose != null)
                AttachLoose(points, triangles, loose);
            var mean = new float[2];
            var weight = new int[2];
            for (int f = 0; f < count; f++)
            {
                if (light[f] < 0)
                    continue;
                mean[(int)part[f]] += light[f];
                weight[(int)part[f]]++;
            }
            for (int k = 0; k < 2; k++)
                mean[k] = weight[k] > 0 ? mean[k] / weight[k] : 1f;

            var near = new MeshBuilder();
            var stem = new List<StemFace>();   // brzoza: ściany pnia do pocięcia i na kreski
            Vector3 crownLow = Vector3.one * float.MaxValue, crownHigh = Vector3.one * float.MinValue;
            float trunkTop = 0f, footRadius = 0f;
            for (int f = 0; f < count; f++)
            {
                Vector3 a = points[triangles[f * 3]], b = points[triangles[f * 3 + 1]], c = points[triangles[f * 3 + 2]];
                int k = (int)part[f];
                float y = (a.y + b.y + c.y) / 3f;
                // Kępka trawy pod drzewem: grunt w grze ma własną trawę.
                if (grass[f] && Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < GroundPatch)
                    continue;
                float tone = light[f] < 0 ? 0f : Mathf.Clamp((light[f] / Mathf.Max(mean[k], 0.01f) - 1f) * ModelToneContrast, -ModelToneLimit, ModelToneLimit);
                if (part[f] == ModelPart.Crown)
                {
                    crownLow = Vector3.Min(crownLow, Vector3.Min(a, Vector3.Min(b, c)));
                    crownHigh = Vector3.Max(crownHigh, Vector3.Max(a, Vector3.Max(b, c)));
                }
                else
                {
                    trunkTop = Mathf.Max(trunkTop, y);
                    if (y < 0.05f)
                        footRadius = Mathf.Max(footRadius, new Vector2(a.x, a.z).magnitude, new Vector2(b.x, b.z).magnitude);
                }
                var t = new Vector2(tone, 0);
                if (marks && part[f] == ModelPart.Trunk)
                    stem.Add(new StemFace { A = a, B = b, C = c, Tone = t });
                else
                    near.Triangle(k, a, b, c, t, t, t);
            }
            if (crownLow.x == float.MaxValue)
            {
                Debug.LogWarning($"Model drzewa {model.name}: nie rozpoznano korony po kolorze tekstury, pomijam.");
                return null;
            }

            if (marks)
            {
                AddStem(near, stem);
                AddBirchMarks(near, stem, model.name, (crownLow.y + crownHigh.y) * 0.5f, widthToHeight);
            }

            if (BareModels.Contains(model.name))
                GrowBranches(near, points, triangles, loose);

            var lods = new Mesh[3];
            lods[0] = near.Build(model.name + "_0");
            for (int lod = 1; lod < 3; lod++)
                lods[lod] = FarTree(model.name, lod, conifer, crownLow, crownHigh, footRadius);
            return lods;
        }

        // Drzewo z daleka: prosty pień i bryły korony w obrysie modelu (świerk: ostrosłupy).
        static Mesh FarTree(string name, int lod, bool conifer, Vector3 crownLow, Vector3 crownHigh, float footRadius)
        {
            footRadius = Mathf.Clamp(footRadius, 0.02f, 0.12f);
            var center = (crownLow + crownHigh) * 0.5f;
            var extent = (crownHigh - crownLow) * 0.5f;
            var far = new MeshBuilder();
            if (lod == 1 || crownLow.y > 0.4f)
                Trunk(far, lod == 1 ? 4 : 3, Mathf.Max(crownLow.y + extent.y * 0.3f, 0.1f), footRadius * 0.8f, footRadius * 0.5f, false);
            if (conifer)
            {
                float radius = Mathf.Max(extent.x, extent.z);
                far.Tone = new Vector2(-InnerShade * 0.6f, 0);
                if (lod == 1)
                {
                    far.Cone(1, 5, crownLow.y, Mathf.Lerp(crownLow.y, 1f, 0.65f), radius, 0, 0, false, CrownGradient);
                    far.Tone = new Vector2(0.02f, 0);
                    far.Cone(1, 5, Mathf.Lerp(crownLow.y, 1f, 0.4f), 1f, radius * 0.68f, 0, 0.1f, false, CrownGradient);
                }
                else
                    far.Cone(1, 5, crownLow.y, 1f, radius, 0, 0, false, CrownGradient);
            }
            else
                CrownFar(far, lod, name.GetHashCode(), center, extent, new Vector2(-InnerShade * 0.5f, 0), true);
            return far.Build(name + "_" + lod);
        }
    }
}

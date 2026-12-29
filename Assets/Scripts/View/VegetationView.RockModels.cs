// Kamienie, głazy i skałki z gotowych modeli (Meshy) zamiast jednej bryły budowanej w kodzie.
//
// [decyzja gracza 2026-12-28] Modele kamieni z Meshy są w grze. Leżą w Assets/Resources/Rocks/<Rodzaj>,
// jeden plik .fbx i tekstura .png o tej samej nazwie na model. Każdy kamień dostaje jedną z wersji swojego rodzaju
// (los z położenia, więc ta sama mapa wygląda zawsze tak samo, a rozmiary i obroty się nie przesuwają).
// [propozycja Claude] Model jest przerabiany przy starcie:
//   - spód w (0, 0, 0), szerokość 1, wysokość z proporcji modelu (w granicach MinRockHeight–MaxRockHeight),
//   - kolor skały daje gra (skałki: rodzaj skały gór mapy), a jasność tekstury zostaje jako odcień w UV,
//   - żółtozielone ściany głazów to mech i porosty (część 2, osobny kolor),
//   - z daleka ta sama bryła z mniejszą liczbą ścian (Simplify).
// Rodzaj bez własnych modeli bierze modele pokrewnego rodzaju, a gdy nie ma żadnych, bryłę z kodu.

using System.Collections.Generic;
using System.Linq;
using Osada.Simulation.Map;
using UnityEngine;

namespace Osada.View
{
    public sealed partial class VegetationView
    {
        const float MinRockHeight = 0.8f, MaxRockHeight = 1.4f;   // niższe bryły ginęłyby w trawie
        // Płaska płyta i grupki kamyków: pogrubione jak zwykły kamień wyglądałyby jak słupki.
        const float MinFlatHeight = 0.4f;
        static readonly HashSet<string> FlatRocks = new HashSet<string> { "av_slab", "av_pebbles", "av_steppingstones" };
        const float StoneFlatness = 0.7f;     // średnia wysokość / szerokość kamienia w AddRocks
        const float OutcropFlatness = 1.4f;   // to samo dla skałek
        const float MossSaturation = 0.35f;   // od jakiego nasycenia żółtozielona ściana to mech

        static readonly Color ForestRockColor = new Color32(100, 101, 97, 255);  // głaz w lesie pod mchem
        static readonly Color LichenColor = new Color32(122, 126, 78, 255);      // porosty na dużych głazach

        // [rodzaj][wersja][poziom szczegółów 0–2]
        Mesh[][] stoneModels, forestModels, erraticModels, pebbleModels, wetModels, wetMossyModels, snowRockModels;

        void LoadRockModels()
        {
            // [decyzja gracza 2026-12-28] Kamienie z paczki Quaternius (Skala: szare, SkalaMech: z mchem) razem z tymi z Meshy.
            var grey = RockModels("Skala", StoneFlatness);
            var mossy = RockModels("SkalaMech", StoneFlatness);
            var small = Together(RockModels("Kamien", StoneFlatness), grey);
            stoneModels = Together(small, RockModels("KamienPaczki", StoneFlatness));
            snowRockModels = RockModels("SkalaSnieg", StoneFlatness);
            forestModels = Together(RockModels("GlazLesny", StoneFlatness), mossy) ?? stoneModels;
            erraticModels = Together(RockModels("GlazDuzy", StoneFlatness), grey) ?? stoneModels;
            pebbleModels = Together(small, RockModels("Kamyk", StoneFlatness)) ?? stoneModels;
            // W wodzie pełna wysokość: od niej zależy, czy kamień wystaje nad lustro (AddWaterside).
            wetModels = Together(Together(RockModels("Kamien", 0), RockModels("Skala", 0)), RockModels("KamienWodny", 0));
            wetMossyModels = RockModels("SkalaMech", 0) ?? wetModels;
        }

        static Mesh[][] Together(Mesh[][] a, Mesh[][] b) => a == null ? b : b == null ? a : a.Concat(b).ToArray();

        // Skałki z tej samej skały co góry mapy; dopóki jakiś rodzaj skały nie ma modeli, stoją tam wszystkie skałki
        // (kolor i tak daje gra).
        Mesh[][] OutcropModels(Bedrock rock)
        {
            var folders = rock switch
            {
                Bedrock.Granite => new[] { "SkalkaGranit" },
                Bedrock.Limestone => new[] { "SkalkaWapien" },
                Bedrock.GraniteLimestone => new[] { "SkalkaGranit", "SkalkaWapien" },
                // Piaskowiec ma na razie jeden własny model, więc pożycza okrągłe bryły wapienia (kolor i tak daje gra).
                _ => new[] { "SkalkaPiaskowiec", "SkalkaWapien" }
            };
            return Join(folders) ?? Join("SkalkaGranit", "SkalkaWapien", "SkalkaPiaskowiec") ?? new[] { outcropLods };

            Mesh[][] Join(params string[] names)
            {
                var all = names.SelectMany(f => RockModels(f, OutcropFlatness) ?? new Mesh[0][]).ToArray();
                return all.Length > 0 ? all : null;
            }
        }

        // [decyzja gracza 2026-12-29] Obok siebie nie leżą takie same kamienie. [propozycja Claude: odległości]
        const float StoneApart = 14f, PebbleApart = 4f;

        // Jakie modele kamieni leżą w okolicy (kwadraty po AroundCell metrów).
        const float AroundCell = 16f;
        readonly Dictionary<long, List<(float x, float z, string name)>> rocksAround = new Dictionary<long, List<(float, float, string)>>();
        readonly Dictionary<long, List<(float x, float z, string name)>> pebblesAround = new Dictionary<long, List<(float, float, string)>>();

        static long AroundKey(int x, int z) => ((long)x << 32) ^ (uint)z;

        // Kamień z wersją inną niż wszystkie w promieniu apart. Zaczyna od losu z położenia i bierze pierwszą wolną wersję;
        // gdy wszystkie są już w pobliżu, tę, której najbliższa kopia jest najdalej.
        static void AddApart(Species species, Dictionary<long, List<(float x, float z, string name)>> around, Vector3 at, Matrix4x4 m,
                             float height, float apart) => PickApart(species, around, at, apart).Add(at, m, height * 1.3f);

        // Sam wybór wersji (i zapisanie, że leży w tym miejscu): gdy skala zależy od wymiarów wybranej bryły.
        static Layer PickApart(Species species, Dictionary<long, List<(float x, float z, string name)>> around, Vector3 at, float apart)
        {
            int count = species.Names.Length, first = VariantAt(at.x, at.z) % count, chosen = first;
            float farthest = -1f;
            int cx = Mathf.FloorToInt(at.x / AroundCell), cz = Mathf.FloorToInt(at.z / AroundCell), reach = Mathf.CeilToInt(apart / AroundCell);
            for (int k = 0; k < count; k++)
            {
                int v = (first + k) % count;
                float nearest = apart * apart;
                for (int z = cz - reach; z <= cz + reach; z++)
                for (int x = cx - reach; x <= cx + reach; x++)
                {
                    if (!around.TryGetValue(AroundKey(x, z), out var list))
                        continue;
                    foreach (var other in list)
                        if (other.name == species.Names[v])
                            nearest = Mathf.Min(nearest, (other.x - at.x) * (other.x - at.x) + (other.z - at.z) * (other.z - at.z));
                }
                if (nearest > farthest)
                {
                    farthest = nearest;
                    chosen = v;
                }
                if (nearest >= apart * apart)
                    break;
            }
            long key = AroundKey(cx, cz);
            if (!around.TryGetValue(key, out var here))
                around.Add(key, here = new List<(float, float, string)>());
            here.Add((at.x, at.z, species.Names[chosen]));
            return species.Variants[chosen];
        }

        // Warstwy jednego rodzaju kamieni. first: od którego poziomu szczegółów zacząć (drobne kamyki: od prostszego).
        Species RockSpecies(Mesh[][] models, Mesh[] fallback, string name, Color rock, Color moss, float[] distances, int first = 0)
        {
            var lods = models == null ? new[] { fallback }
                : models.Select(m => m.Skip(first).Take(distances.Length).ToArray()).ToArray();
            return new Species(lods, new[]
            {
                null, GreyRock(name, rock), NewMaterial(name + "Moss", moss, 1f, toned: true, tint: RockTint)
            }, distances);
        }

        // [decyzja gracza 2026-12-29] Kamienie mają różne wielkości i odcienie szarego, ale bez przesady. [liczby: propozycja Claude]
        // Zwykłe kamienie 0,65–1,5 raza, głazy w lesie 0,8–1,25, wielkie głazy i skałki 0,88–1,15 (i tak są duże).
        // Tylko wygląd: rozmiar w symulacji (Rocks.cs) bez zmian.
        static float SizeChange(RockData rock)
        {
            float t = Hash01(rock.X, rock.Z, 81);
            return rock.Kind == RockKind.Stone ? Mathf.Lerp(0.65f, 1.5f, t) : rock.Kind == RockKind.Boulder ? Mathf.Lerp(0.8f, 1.25f, t)
                : Mathf.Lerp(0.88f, 1.15f, t);
        }

        Texture2D greyPalette;

        // Od jaśniejszej, ciepłej szarości po ciemniejszą, chłodną; każdy kamień losowo, z położenia.
        Material GreyRock(string name, Color color)
        {
            var m = NewMaterial(name, color, 1f, toned: true, tint: 0.3f);
            if (greyPalette == null)
                greyPalette = Own(BuildTonePalette("GreyTonePalette", new Color(1.6f, 1.57f, 1.48f), new Color(0.46f, 0.49f, 0.55f)));
            m.SetTexture("_BaseMap", greyPalette);
            m.SetFloat("_TreeTint", 0.9f);
            return m;
        }

        const float RockTint = 0.6f;   // jak bardzo kamienie różnią się między sobą odcieniem (drzewa: CrownMaterial)

        // flatness: jak bardzo gra spłaszcza ten rodzaj; 0 = bryła zawsze o wysokości 1.
        // null: w folderze nie ma modeli.
        Mesh[][] RockModels(string folder, float flatness)
        {
            var variants = new List<Mesh[]>();
            var models = Resources.LoadAll<GameObject>("Rocks/" + folder).Where(m => m.transform.parent == null).OrderBy(m => m.name);
            foreach (var model in models)
            {
                var points = new List<Vector3>();
                var uvs = new List<Vector2>();
                var triangles = new List<int>();
                var materials = new List<string>();
                if (!ReadModel(model, points, uvs, triangles, materials))
                    continue;
                var texture = Resources.Load<Texture2D>("Rocks/" + folder + "/" + model.name);
                var lods = ConvertRock(model.name, texture, points, uvs, triangles, materials, flatness);
                foreach (var mesh in lods)
                    Own(mesh);
                variants.Add(lods);
            }
            return variants.Count > 0 ? variants.ToArray() : null;
        }

        static Mesh[] ConvertRock(string name, Texture2D texture, List<Vector3> points, List<Vector2> uvs, List<int> triangles,
                                  List<string> materials, float flatness)
        {
            Vector3 low = points[0], high = points[0];
            foreach (var p in points)
            {
                low = Vector3.Min(low, p);
                high = Vector3.Max(high, p);
            }
            var size = high - low;
            float width = Mathf.Max(size.x, size.z);
            float height = flatness > 0 ? Mathf.Clamp(size.y / width / flatness, FlatRocks.Contains(name) ? MinFlatHeight : MinRockHeight, MaxRockHeight) : 1f;
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                points[i] = new Vector3((p.x - (low.x + high.x) * 0.5f) / width, (p.y - low.y) / size.y * height, (p.z - (low.z + high.z) * 0.5f) / width);
            }

            int count = triangles.Count / 3;
            var moss = new bool[count];
            var light = new float[count];
            for (int f = 0; f < count; f++)
            {
                if (texture == null)
                {
                    // Model bez tekstury: mech z nazwy materiału.
                    moss[f] = IsMoss(materials[f]) || materials[f].StartsWith("Snow");
                    light[f] = 1f;
                    continue;
                }
                var uv = (uvs[triangles[f * 3]] + uvs[triangles[f * 3 + 1]] + uvs[triangles[f * 3 + 2]]) / 3f;
                var color = texture.isReadable ? texture.GetPixelBilinear(uv.x, uv.y) : Color.grey;
                Color.RGBToHSV(color, out float hue, out float saturation, out _);
                moss[f] = saturation > MossSaturation && hue > 0.12f && hue < 0.45f;
                light[f] = Brightness(color);
            }
            float Mean(bool m)
            {
                var part = Enumerable.Range(0, count).Where(f => moss[f] == m).Select(f => light[f]).ToList();
                return part.Count > 0 ? Mathf.Max(part.Average(), 0.01f) : 1f;
            }
            float rockMean = Mean(false), mossMean = Mean(true);
            var tone = new Vector2[count];
            for (int f = 0; f < count; f++)
                tone[f] = new Vector2(Mathf.Clamp((light[f] / (moss[f] ? mossMean : rockMean) - 1f) * ModelToneContrast, -ModelToneLimit, ModelToneLimit), 0);

            var lods = new Mesh[3];
            for (int lod = 0; lod < 3; lod++)
            {
                var b = new MeshBuilder();
                var corners = lod == 0 ? points : Simplify(points, lod == 1 ? 0.2f : 0.34f);
                var seen = new HashSet<(Vector3, Vector3)>();
                for (int f = 0; f < count; f++)
                {
                    Vector3 p = corners[triangles[f * 3]], q = corners[triangles[f * 3 + 1]], r = corners[triangles[f * 3 + 2]];
                    var normal = Vector3.Cross(q - p, r - p);
                    if (normal.sqrMagnitude < 1e-12f)
                        continue;
                    // Po uproszczeniu kilka ścian trafia w to samo miejsce: zostaje jedna.
                    if (lod > 0 && !seen.Add((p + q + r, normal.normalized)))
                        continue;
                    b.Triangle(moss[f] ? 2 : 1, p, q, r, tone[f], tone[f], tone[f]);
                }
                lods[lod] = b.Build(name + "_" + lod);
            }
            return lods;
        }

        // Prostsza bryła: punkty z jednej kostki o boku cell schodzą się w jeden (ich środek).
        static List<Vector3> Simplify(List<Vector3> points, float cell)
        {
            var sums = new Dictionary<Vector3Int, (Vector3 sum, int count)>();
            Vector3Int Key(Vector3 p) => Vector3Int.FloorToInt(p / cell + Vector3.one * 0.5f);
            foreach (var p in points)
            {
                sums.TryGetValue(Key(p), out var s);
                sums[Key(p)] = (s.sum + p, s.count + 1);
            }
            return points.Select(p => { var s = sums[Key(p)]; return s.sum / s.count; }).ToList();
        }
    }
}

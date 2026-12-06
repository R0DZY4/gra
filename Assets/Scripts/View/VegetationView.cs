// Rysuje drzewa iglaste i liściaste (decyzja gracza).
// Na razie to „greybox” z prostych, kanciastych brył (decyzja gracza: proste bryły):
//   - iglaste (świerk): krótki pień i trzy stożki jeden nad drugim, ciemna zieleń,
//   - liściaste (dąb, buk, olcha): wyższy pień i nieregularna, kulista korona, jaśniejsza zieleń,
// Gdzie rośnie jaki rodzaj drzewa, decyduje symulacja (TreeData.Kind).
// Wszystko rysujemy hurtowo (po 1023 kopie naraz), bez osobnego obiektu na każde drzewo.
using System.Collections.Generic;
using Osada.Simulation.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Osada.View
{
    public sealed class VegetationView
    {
        const int PerBatch = 1023; // limit jednego wywołania rysowania wielu kopii

        static readonly Color TrunkColor = new Color32(92, 70, 52, 255);
        static readonly Color ConiferColor = new Color32(46, 86, 58, 255);
        static readonly Color DeciduousColor = new Color32(92, 134, 56, 255);

        readonly Material template;
        readonly Bounds bounds;
        readonly List<Object> owned;
        readonly Mesh coniferMesh, deciduousMesh;
        readonly List<Batches> all = new List<Batches>();

        public VegetationView(Material treeMaterial, Bounds worldBounds, List<Object> ownedAssets)
        {
            template = treeMaterial;
            bounds = worldBounds;
            owned = ownedAssets;
            coniferMesh = Own(BuildConifer());
            deciduousMesh = Own(BuildDeciduous());
        }

        T Own<T>(T asset) where T : Object
        {
            owned.Add(asset);
            return asset;
        }

        Material NewMaterial(string name, Color color, float brightness)
        {
            var m = Own(new Material(template) { name = name });
            m.SetColor("_BaseColor", color * brightness);
            m.enableInstancing = true;
            return m;
        }

        // Dodaje drzewa. brightness < 1 przyciemnia je (okolica za granicą mapy).
        public void AddTrees(List<TreeData> trees, System.Func<float, float, float> heightAt, int seed, float brightness)
        {
            var trunk = NewMaterial("Trunk", TrunkColor, brightness);
            var conifers = new Batches(coniferMesh,
                new[] { trunk, NewMaterial("Conifer", ConiferColor, brightness) }, bounds, true);
            var deciduous = new Batches(deciduousMesh,
                new[] { trunk, NewMaterial("Deciduous", DeciduousColor, brightness) }, bounds, true);

            var random = new System.Random(seed);
            foreach (var tree in trees)
            {
                var rotation = Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0);
                // Lekko różne proporcje, żeby las nie wyglądał jak z jednej foremki.
                float stretch = 0.9f + (float)random.NextDouble() * 0.2f;
                var position = new Vector3(tree.X, heightAt(tree.X, tree.Z) - 0.3f, tree.Z);
                if (tree.Kind == TreeKind.Conifer)
                    conifers.Add(Matrix4x4.TRS(position, rotation, new Vector3(4.5f, 12f * stretch, 4.5f) * tree.Size));
                else
                    deciduous.Add(Matrix4x4.TRS(position, rotation, new Vector3(7f * stretch, 10f, 7f) * tree.Size));
            }
            all.Add(conifers);
            all.Add(deciduous);
        }

        public void Draw()
        {
            foreach (var b in all)
                b.Draw();
        }

        // Zestaw kopii jednej bryły; każda część bryły (pień, korona) ma swój materiał.
        sealed class Batches
        {
            readonly Mesh mesh;
            readonly RenderParams[] parts;
            readonly List<Matrix4x4[]> batches = new List<Matrix4x4[]>();
            int lastCount;

            public Batches(Mesh mesh, Material[] materials, Bounds bounds, bool castShadows)
            {
                this.mesh = mesh;
                parts = new RenderParams[materials.Length];
                for (int k = 0; k < materials.Length; k++)
                {
                    parts[k] = new RenderParams(materials[k])
                    {
                        shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                        receiveShadows = true,
                        worldBounds = bounds
                    };
                }
            }

            public void Add(Matrix4x4 m)
            {
                if (batches.Count == 0 || lastCount == PerBatch)
                {
                    batches.Add(new Matrix4x4[PerBatch]);
                    lastCount = 0;
                }
                batches[batches.Count - 1][lastCount++] = m;
            }

            public void Draw()
            {
                for (int b = 0; b < batches.Count; b++)
                {
                    int count = b == batches.Count - 1 ? lastCount : PerBatch;
                    for (int k = 0; k < parts.Length; k++)
                        Graphics.RenderMeshInstanced(parts[k], mesh, k, batches[b], count);
                }
            }
        }

        // --- Bryły (wysokość 1, podstawa w 0) ---------------------------------------------------

        // Kanciaste bryły: każdy trójkąt ma własne wierzchołki, więc ściany są płaskie (low-poly).
        sealed class MeshBuilder
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<List<int>> submeshes = new List<List<int>>();

            public void Triangle(int submesh, Vector3 a, Vector3 b, Vector3 c)
            {
                while (submeshes.Count <= submesh)
                    submeshes.Add(new List<int>());
                var t = submeshes[submesh];
                t.Add(vertices.Count); vertices.Add(a);
                t.Add(vertices.Count); vertices.Add(b);
                t.Add(vertices.Count); vertices.Add(c);
            }

            // Stożek (albo ścięty stożek, gdy topRadius > 0) o osi pionowej.
            public void Cone(int submesh, int sides, float bottom, float top, float radius, float topRadius = 0, float twist = 0)
            {
                for (int s = 0; s < sides; s++)
                {
                    float a0 = (s / (float)sides + twist) * Mathf.PI * 2, a1 = ((s + 1) / (float)sides + twist) * Mathf.PI * 2;
                    var b0 = new Vector3(Mathf.Cos(a0) * radius, bottom, Mathf.Sin(a0) * radius);
                    var b1 = new Vector3(Mathf.Cos(a1) * radius, bottom, Mathf.Sin(a1) * radius);
                    if (topRadius <= 0)
                    {
                        Triangle(submesh, new Vector3(0, top, 0), b1, b0);
                    }
                    else
                    {
                        var t0 = new Vector3(Mathf.Cos(a0) * topRadius, top, Mathf.Sin(a0) * topRadius);
                        var t1 = new Vector3(Mathf.Cos(a1) * topRadius, top, Mathf.Sin(a1) * topRadius);
                        Triangle(submesh, b0, t1, b1);
                        Triangle(submesh, b0, t0, t1);
                    }
                    Triangle(submesh, new Vector3(0, bottom, 0), b0, b1); // spód
                }
            }

            // Nieregularna, kanciasta kula (dwudziestościan podzielony raz, z lekko przesuniętymi wierzchołkami).
            public void Blob(int submesh, Vector3 center, Vector3 radius, int seed)
            {
                float p = (1 + Mathf.Sqrt(5)) / 2;
                var v = new List<Vector3>
                {
                    new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
                    new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
                    new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1)
                };
                int[] f =
                {
                    0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                    3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
                };
                var mid = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mid.TryGetValue(key, out int m))
                        return m;
                    v.Add((v[a] + v[b]) * 0.5f);
                    mid[key] = v.Count - 1;
                    return v.Count - 1;
                }
                var faces = new List<int>();
                for (int k = 0; k < f.Length; k += 3)
                {
                    int a = f[k], b = f[k + 1], c = f[k + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    faces.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                var random = new System.Random(seed);
                var pts = new Vector3[v.Count];
                for (int k = 0; k < v.Count; k++)
                {
                    float jitter = 0.85f + (float)random.NextDouble() * 0.3f;
                    var d = v[k].normalized * jitter;
                    pts[k] = center + Vector3.Scale(d, radius);
                }
                for (int k = 0; k < faces.Count; k += 3)
                    Triangle(submesh, pts[faces[k]], pts[faces[k + 2]], pts[faces[k + 1]]);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.subMeshCount = submeshes.Count;
                for (int k = 0; k < submeshes.Count; k++)
                    mesh.SetTriangles(submeshes[k], k);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // Świerk: pień i trzy coraz mniejsze stożki igliwia.
        static Mesh BuildConifer()
        {
            var b = new MeshBuilder();
            b.Cone(0, 5, 0f, 0.3f, 0.05f, 0.03f);
            b.Cone(1, 7, 0.12f, 0.56f, 0.5f, 0, 0.00f);
            b.Cone(1, 7, 0.36f, 0.8f, 0.38f, 0, 0.07f);
            b.Cone(1, 7, 0.6f, 1.0f, 0.25f, 0, 0.03f);
            return b.Build("Conifer");
        }

        // Drzewo liściaste: pień z dwiema grubszymi gałęziami i korona z kilku nieregularnych brył.
        static Mesh BuildDeciduous()
        {
            var b = new MeshBuilder();
            b.Cone(0, 6, 0f, 0.55f, 0.06f, 0.035f);
            b.Blob(1, new Vector3(0, 0.66f, 0), new Vector3(0.36f, 0.3f, 0.36f), 11);
            b.Blob(1, new Vector3(0.16f, 0.78f, 0.06f), new Vector3(0.22f, 0.2f, 0.22f), 12);
            b.Blob(1, new Vector3(-0.14f, 0.74f, -0.1f), new Vector3(0.22f, 0.21f, 0.22f), 13);
            return b.Build("Deciduous");
        }

    }
}

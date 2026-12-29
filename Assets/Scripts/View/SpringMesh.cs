// Ziemia przy źródle: gęsta siatka (co 0,25 m) tam, gdzie teren mapy (co 1 m) jest za rzadki na oczko i strumyk.
// Brzegi rysuje ten sam materiał co teren, więc szwu nie widać. Dno (bed) rysuje osobno VegetationView.Springs jako żwir.
// Rysowany teren pod siatką jest obniżony (SpringData.TerrainAt); wysokości mapy się nie zmieniają.
using System.Collections.Generic;
using Osada.Simulation.Map;
using UnityEngine;

namespace Osada.View
{
    static class SpringMesh
    {
        const float Step = 0.25f;
        const float Reach = Springs.CarveReach + 0.5f;   // m od wody, do ilu sięga siatka
        const float BedReach = 0.1f;                     // m od wody, do ilu sięga żwir

        // Obniża teren pod źródłami i rysuje nad nim gęstą siatkę. Wołane po policzeniu ścian ziemi (MapView.BakeFacets),
        // żeby kolory i cieniowanie terenu zostały takie jak bez źródła.
        public static void Build(MapData map, Transform parent, TerrainData terrain, Material ground, List<Object> owned)
        {
            foreach (var s in map.Springs)
            {
                int x0 = Mathf.FloorToInt(s.MinX), z0 = Mathf.FloorToInt(s.MinZ);
                int w = Mathf.CeilToInt(s.MaxX) - x0 + 1, h = Mathf.CeilToInt(s.MaxZ) - z0 + 1;
                var heights = new float[h, w];
                for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                    heights[z, x] = s.TerrainAt(map, x0 + x, z0 + z) / terrain.size.y;
                terrain.SetHeights(x0, z0, heights);

                var vertices = new List<Vector3>();
                var uvs = new List<Vector2>();
                var triangles = new List<int>();
                var index = new Dictionary<Vector3, int>();
                int Vertex(Vector3 p)
                {
                    if (index.TryGetValue(p, out int v))
                        return v;
                    index.Add(p, v = vertices.Count);
                    vertices.Add(p);
                    uvs.Add(new Vector2(p.x, p.z) / MapData.SizeMeters);
                    return v;
                }
                Triangles(map, s, false, (a, b, c, _) =>
                {
                    triangles.Add(Vertex(a));
                    triangles.Add(Vertex(b));
                    triangles.Add(Vertex(c));
                });
                var mesh = new Mesh { name = "SpringGround", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                owned.Add(mesh);
                var go = new GameObject("SpringGround");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = ground;
            }
        }

        // Trójkąty ziemi (bed = false) albo żwirowego dna (bed = true); ostatni argument: ile m pod lustrem albo od wody.
        public static void Triangles(MapData map, SpringData s, bool bed, System.Action<Vector3, Vector3, Vector3, float> add)
        {
            int nx = Mathf.CeilToInt((s.MaxX - s.MinX) / Step), nz = Mathf.CeilToInt((s.MaxZ - s.MinZ) / Step);
            var points = new Vector3[(nx + 1) * (nz + 1)];
            var distance = new float[points.Length];
            var part = new List<Vector3>();
            for (int z = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++)
            {
                // Lekko nieregularna siatka: brzeg nie układa się w kratkę.
                uint hash = Noise.Hash(x, z, 911);
                float px = s.MinX + (x + ((hash & 0xFF) / 255f - 0.5f) * 0.5f) * Step;
                float pz = s.MinZ + (z + ((hash >> 8 & 0xFF) / 255f - 0.5f) * 0.5f) * Step;
                float d = s.WaterDistance(px, pz);
                int i = z * (nx + 1) + x;
                distance[i] = d;
                if (d > Reach + 1f)
                    continue;
                float y = s.SurfaceAt(map, px, pz) + 0.015f;
                y -= 0.3f * Mathf.SmoothStep(0, 1, (d - Reach + 0.5f) / 0.5f);   // skraj chowa się pod terenem
                points[i] = new Vector3(px, y, pz);
            }
            for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int a = z * (nx + 1) + x, b = a + 1, c = a + nx + 1, d = c + 1;
                Add(a, c, b);
                Add(b, c, d);
            }

            void Add(int a, int b, int c)
            {
                if (Mathf.Max(distance[a], Mathf.Max(distance[b], distance[c])) > Reach + 0.4f)
                    return;
                // Trójkąt przecięty równo na granicy żwiru: brzeg jest gładki, a nie ząbkowany.
                part.Clear();
                Edge(a, b);
                Edge(b, c);
                Edge(c, a);
                float middle = (distance[a] + distance[b] + distance[c]) / 3f;
                for (int k = 2; k < part.Count; k++)
                    add(part[0], part[k - 1], part[k], middle);
            }

            void Edge(int from, int to)
            {
                bool inside = distance[from] < BedReach == bed, next = distance[to] < BedReach == bed;
                if (inside)
                    part.Add(points[from]);
                if (inside != next)
                    part.Add(from < to ? Cut(from, to) : Cut(to, from));   // z obu stron ten sam punkt
            }

            Vector3 Cut(int a, int b) => Vector3.Lerp(points[a], points[b], (BedReach - distance[a]) / (distance[b] - distance[a]));
        }
    }
}

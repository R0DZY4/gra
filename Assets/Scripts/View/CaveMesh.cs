// Ziemia przy jaskini: gęsta siatka o kształcie z makiety (Caves.cs), z widocznymi, płaskimi ścianami, i ciemny tunel w otworze.
// Rysuje ją ten sam shader co teren (Osada/Ground, odmiana _OSADA_CAVE): trawa bierze kolor z mapy, więc skraju nie widać,
// a skała, wydeptana ziemia i tunel mają kolor w wierzchołkach. Rysowany teren pod siatką jest obniżony (CaveData.TerrainAt).
using System.Collections.Generic;
using Osada.Simulation.Map;
using UnityEngine;

namespace Osada.View
{
    static class CaveMesh
    {
        static readonly Color FloorColor = new Color32(118, 106, 84, 255);    // wydeptana ziemia przed otworem
        static readonly Color DampColor = new Color32(66, 92, 44, 255);       // mokra trawa nad strumykiem
        static readonly Color ScreeColor = new Color32(124, 118, 100, 255);   // rumosz u stóp ściany (E)
        static readonly Color TunnelColor = new Color32(84, 79, 70, 255);

        public static void Build(MapData map, Transform parent, TerrainData terrain, Material ground, Color rock, List<Object> owned)
        {
            if (map.Caves.Count == 0)
                return;
            var material = new Material(ground) { name = "CaveGround" };
            material.EnableKeyword("_OSADA_CAVE");
            owned.Add(material);
            foreach (var c in map.Caves)
            {
                int x0 = Mathf.FloorToInt(c.MinX), z0 = Mathf.FloorToInt(c.MinZ);
                int w = Mathf.CeilToInt(c.MaxX) - x0 + 1, h = Mathf.CeilToInt(c.MaxZ) - z0 + 1;
                // Tylko w obrębie jaskini: obok może leżeć źródło, pod którym teren jest już obniżony (SpringMesh).
                var heights = terrain.GetHeights(x0, z0, w, h);
                for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    var p = c.Local(x0 + x, z0 + z);
                    if (c.Inside(p.X, p.Y) > 0.6f)
                        heights[z, x] = c.TerrainAt(map, x0 + x, z0 + z) / terrain.size.y;
                }
                terrain.SetHeights(x0, z0, heights);

                var mesh = new Builder(map, c, rock).Build();
                owned.Add(mesh);
                var go = new GameObject("Cave" + c.Kind);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(c.X, c.Level, c.Z);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
        }

        sealed class Builder
        {
            readonly MapData map;
            readonly CaveData c;
            readonly CaveShape o;
            readonly Color rock;
            readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>(), extras = new List<Vector2>();
            readonly List<Color> colors = new List<Color>();

            public Builder(MapData map, CaveData c, Color rock)
            {
                this.map = map;
                this.c = c;
                o = c.Shape;
                this.rock = rock;
            }

            public Mesh Build()
            {
                Ground();
                if (c.Kind != CaveKind.Sinkhole)
                    Tunnel();
                var mesh = new Mesh { name = "Cave" + c.Kind, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                var triangles = new int[points.Count];
                for (int k = 0; k < triangles.Length; k++)
                    triangles[k] = k;
                mesh.SetVertices(points);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetUVs(1, extras);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }

            // Punkt jaskini (across, wysokość nad Level, along) w układzie obiektu.
            Vector3 World(Vector3 p)
            {
                var at = c.At(p.x, p.z);
                return new Vector3(at.X - c.X, p.y, at.Y - c.Z);
            }

            // Trójkąt zwrócony w stronę facing. color.a: ile własnego koloru (reszta z mapy), flat: ile płaskiego nachylenia, tone: jasność.
            void Triangle(Vector3 a, Vector3 b, Vector3 d, Vector3 facing, Color color, float flat, float tone)
            {
                a = World(a); b = World(b); d = World(d);
                facing = World(facing);
                var n = Vector3.Cross(b - a, d - a);
                if (n.sqrMagnitude < 1e-12f)
                    return;
                if (Vector3.Dot(n, facing) < 0)
                {
                    (b, d) = (d, b);
                    n = -n;
                }
                n.Normalize();
                float alpha = color.a;
                color = color.linear;
                color.a = alpha;
                foreach (var p in new[] { a, b, d })
                {
                    points.Add(p);
                    normals.Add(n);
                    uvs.Add(new Vector2(p.x + c.X, p.z + c.Z) / MapData.SizeMeters);
                    extras.Add(new Vector2(flat, tone));
                    colors.Add(color);
                }
            }

            void Ground()
            {
                // Siatka jak na makiecie: wiersze co ok. 0,31 m, przesunięte co drugi o pół oczka.
                float sx = o.Radius / 27f, sz = o.Radius / 42f;
                float x0 = -o.Radius, x1 = o.Radius, z0 = o.CenterZ - o.Radius, z1 = o.CenterZ + o.Radius;
                foreach (var s in c.Stream)
                {
                    x0 = Mathf.Min(x0, s.X - 4); x1 = Mathf.Max(x1, s.X + 4);
                    z0 = Mathf.Min(z0, s.Y - 4); z1 = Mathf.Max(z1, s.Y + 4);
                }
                int nx = Mathf.CeilToInt((x1 - x0) / sx) + 1, nz = Mathf.CeilToInt((z1 - z0) / sz);
                var p = new Vector3[(nx + 1) * (nz + 1)];
                var roof = new Vector3[p.Length];
                var inside = new float[p.Length];
                for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    int k = j * (nx + 1) + i;
                    float x = x0 + (i + (j % 2 == 1 ? 0.5f : 0)) * sx, z = z0 + j * sz;
                    inside[k] = c.Inside(x, z);
                    if (inside[k] < -1f)
                        continue;
                    float hide = 0.35f * Mathf.SmoothStep(0, 1, (0.5f - inside[k]) / 0.5f) - 0.015f;   // skraj chowa się pod terenem
                    p[k] = new Vector3(x, c.Height(map, x, z) - c.Level - hide, z);
                    roof[k] = p[k];
                    if (Mathf.Abs(x) < o.Rx + 2 && z < o.MouthZ && z > o.MouthZ - o.Depth - 2.5f)
                        roof[k].y = c.Height(map, x, z, false) - c.Level;
                }
                for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, b = a + 1, d = a + nx + 1, e = d + 1;
                    if (j % 2 == 1)
                    {
                        Face(a, e, b);
                        Face(a, d, e);
                    }
                    else
                    {
                        Face(a, d, b);
                        Face(b, d, e);
                    }
                }

                void Face(int a, int b, int d)
                {
                    if (Mathf.Min(inside[a], Mathf.Min(inside[b], inside[d])) < -0.3f)
                        return;
                    Face2(p[a], p[b], p[d], false);
                    // Skała nad tunelem: w miejscu wykopu druga warstwa, tylko nad otworem.
                    if (c.Kind == CaveKind.Sinkhole || roof[a] == p[a] && roof[b] == p[b] && roof[d] == p[d])
                        return;
                    float low = Mathf.Min(roof[a].y, Mathf.Min(roof[b].y, roof[d].y));
                    if (low > o.MouthY + o.Ry + 0.3f)
                        Face2(roof[a], roof[b], roof[d], true);
                }
            }

            void Face2(Vector3 a, Vector3 b, Vector3 d, bool roof)
            {
                var m = (a + b + d) / 3f;
                var n = Vector3.Cross(b - a, d - a).normalized;
                float up = Mathf.Abs(n.y), w = c.Weight(m.x, m.z), random = Hash(m.x, m.z, 5), side = Mathf.Abs(m.x);
                var color = new Color(0, 0, 0, 0);
                if (up < 0.8f && w > 0.3f)
                {
                    // Na skraju skała płynnie przechodzi w ziemię mapy.
                    color = Rocky(m.y);
                    color.a = Mathf.SmoothStep(0, 1, (w - 0.3f) / 0.45f);
                }
                float dark = 1f;
                if (c.Kind == CaveKind.Sinkhole)
                {
                    float r = CaveShape.PitDistance(m.x, m.z);
                    if (r < 3.7f)
                    {
                        color = r > 3.1f ? Color.Lerp(DampColor, Rocky(m.y), 0.35f) : Rocky(m.y);
                        dark = Mathf.Max(0.06f, 1 - Mathf.Max(0, -m.y) / 5f);
                    }
                }
                else if (!roof)
                {
                    float floor = m.y - o.MouthY, z = m.z - o.MouthZ;
                    bool shelf = c.Kind == CaveKind.Mountain ? side < 4 && floor > -0.5f && floor < 0.6f && m.z < 0.6f
                                                             : side < o.Rx + 0.7f && z < 2.4f && z > -0.4f && floor < 1;
                    if (shelf)
                        color = FloorColor;
                    if (c.Kind == CaveKind.Mountain && m.y < 2.4f && m.y > 0.75f && m.z > 0 && w > 0.75f && random > 0.35f)
                        color = ScreeColor;
                    if (c.Stream.Count > 0)
                    {
                        float axis = c.StreamDistance(m.x, m.z, out _, out float half, out float t), at = axis / Mathf.Max(half, 0.05f);
                        if (axis < half - 0.2f)
                            color = new Color(FloorColor.r, FloorColor.g, FloorColor.b, 1 - Mathf.SmoothStep(0, 1, (t - 0.75f) * 6));
                        else if (at < 2.1f && m.z > 1.5f)
                            color = new Color(DampColor.r, DampColor.g, DampColor.b, 0.55f * (1 - t));
                    }
                    if (side < o.Rx + 0.2f && z < 0.4f && z > -o.Depth - 0.5f && floor < 2)
                    {
                        dark = Mathf.Max(0.06f, 1 - (0.4f - z) / 1.9f);
                        if (color.a < 1)
                            color = FloorColor;
                    }
                }
                color = new Color(color.r * dark, color.g * dark, color.b * dark, color.a);
                float flat = Mathf.SmoothStep(0, 1, w * 3f);
                if (c.Stream.Count > 0 && w < 0.4f)
                    flat = Mathf.Max(flat, Mathf.SmoothStep(0, 1, c.Inside(m.x, m.z) - 1f));
                Triangle(a, b, d, Vector3.up, color, flat, 1 + (random - 0.5f) * 0.12f * flat);
            }

            // Ławice skały: co drugi pas odrobinę ciemniejszy, jak na makiecie.
            Color Rocky(float y) => Opaque(rock * (Mathf.Repeat(y, 2.6f) < 1.2f ? 0.94f : 1f));
            static Color Opaque(Color color) => new Color(color.r, color.g, color.b, 1);

            // Wnętrze: łukowaty tunel, coraz ciemniejszy, i skalna skorupa wokół niego (szczeliny między głazami nie prześwitują).
            void Tunnel()
            {
                float[] along = { 0.7f, 0.1f, -0.8f, -2f, -o.Depth }, light = { 0.6f, 0.3f, 0.1f, 0.035f, 0.015f };
                const int sides = 12;
                Vector3 At(int ring, int k, float size)
                {
                    float a = Mathf.PI * k / sides, e = size * (0.93f + 0.14f * Hash(k, ring * 0f, 9)) * (1 - ring * 0.03f);
                    return new Vector3(Mathf.Cos(a) * o.Rx * e, o.MouthY + Mathf.Sin(a) * o.Ry * e - 0.25f, o.MouthZ + along[ring]);
                }
                Color Dark(float f) => new Color(TunnelColor.r * f, TunnelColor.g * f, TunnelColor.b * f, 1);
                for (int r = 0; r + 1 < along.Length; r++)
                for (int k = 0; k < sides; k++)
                {
                    float f = (light[r] + light[r + 1]) * 0.5f;
                    float a = Mathf.PI * (k + 0.5f) / sides;
                    var outward = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    Vector3 p = At(r, k, 1), q = At(r, k + 1, 1), s = At(r + 1, k, 1), t = At(r + 1, k + 1, 1);
                    Triangle(p, q, t, -outward, Dark(f), 1, 1);
                    Triangle(p, t, s, -outward, Dark(f), 1, 1);
                    p = At(r, k, 1.07f); q = At(r, k + 1, 1.07f); s = At(r + 1, k, 1.07f); t = At(r + 1, k + 1, 1.07f);
                    Triangle(p, q, t, outward, Rocky(0), 1, 0.9f);
                    Triangle(p, t, s, outward, Rocky(0), 1, 0.9f);
                }
                int last = along.Length - 1;
                for (int k = 0; k < sides; k++)
                    Triangle(new Vector3(0, o.MouthY - 0.3f, o.MouthZ - o.Depth), At(last, k, 1), At(last, k + 1, 1), Vector3.forward, Dark(0.012f), 1, 1);
            }

            static float Hash(float x, float z, int salt) =>
                (Noise.Hash(Mathf.RoundToInt(x * 50), Mathf.RoundToInt(z * 50), salt) & 0xFFFF) / 65535f;
        }

        // Trawa i kwiaty: tylko na łagodnej, trawiastej części, nie na skale, w otworze ani w wodzie.
        public static void ClearGrass(MapData map, CaveData c, Color32[] grasses)
        {
            var o = c.Shape;
            for (int z = (int)c.MinZ; z < c.MaxZ; z++)
            for (int x = (int)c.MinX; x < c.MaxX; x++)
            {
                var p = c.Local(x + 0.5f, z + 0.5f);
                if (c.Inside(p.X, p.Y) < 0.3f)
                    continue;
                float h = c.Height(map, p.X, p.Y);
                float slope = Mathf.Max(Mathf.Abs(c.Height(map, p.X + 0.8f, p.Y) - h), Mathf.Abs(c.Height(map, p.X, p.Y + 0.8f) - h),
                                        Mathf.Abs(c.Height(map, p.X - 0.8f, p.Y) - h), Mathf.Abs(c.Height(map, p.X, p.Y - 0.8f) - h)) / 0.8f;
                bool bare = slope > 0.6f && c.Weight(p.X, p.Y) > 0.1f;
                if (c.Kind == CaveKind.Sinkhole)
                    bare |= CaveShape.PitDistance(p.X, p.Y) < 4.3f;
                else if (c.Kind == CaveKind.Mountain)
                    bare |= p.Y < 5f && Mathf.Abs(p.X) < 14;
                else
                    bare |= Mathf.Abs(p.X) < o.Rx + 2.4f && p.Y < 3f && p.Y > -5f;
                if (c.Stream.Count > 0 && c.StreamDistance(p.X, p.Y, out _, out float half, out float t) < half + 0.6f && t < 0.95f)
                    bare = true;
                if (bare)
                    grasses[MapData.Index(x, z)] = new Color32(0, 0, 0, 0);
            }
        }
    }
}

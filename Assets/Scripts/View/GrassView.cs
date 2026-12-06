// Trawa wokół kamery (decyzja gracza: teren ma wyglądać jak z prawdziwego świata, z trawą).
// Całą robotę robi shader Osada/Grass: tu jest tylko siatka jednej kępki i dwa wywołania rysowania na klatkę
// (bliski i dalszy pierścień). Żadnych obiektów ani list kępek w pamięci, więc trawa prawie nic nie kosztuje procesora.
// Gdy kamera jest wysoko (dalej od ziemi niż sięga trawa), nic nie rysujemy: z góry i tak widać ją w kolorze terenu.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Osada.View
{
    sealed class GrassView
    {
        // Pierścień: rozmiar oczka siatki (m), zasięg (m), gdzie kępki rosną i maleją (m), rozmiar kępek.
        sealed class Ring
        {
            public float Spacing, Reach;
            public Vector4 Fade;
            public Vector2 Scale;
            public int Side;
            public MaterialPropertyBlock Block;
        }

        static readonly int GridId = Shader.PropertyToID("_GrassGrid");
        static readonly int FadeId = Shader.PropertyToID("_GrassFade");
        static readonly int ScaleId = Shader.PropertyToID("_GrassScale");

        readonly Material material;
        readonly Mesh clump;
        readonly Ring[] rings;
        readonly System.Func<float, float, float> groundAt;

        public GrassView(Material material, System.Func<float, float, float> groundAt, List<Object> ownedAssets)
        {
            this.material = material;
            this.groundAt = groundAt;
            clump = BuildClump();
            ownedAssets.Add(clump);
            rings = new[]
            {
                NewRing(0.45f, 50f, new Vector4(-2f, -1f, 38f, 48f), new Vector2(1f, 1f)),
                NewRing(1.1f, 140f, new Vector4(36f, 46f, 105f, 138f), new Vector2(2.4f, 1.15f)),
            };
        }

        static Ring NewRing(float spacing, float reach, Vector4 fade, Vector2 scale) => new Ring
        {
            Spacing = spacing, Reach = reach, Fade = fade, Scale = scale,
            Side = Mathf.CeilToInt(2 * reach / spacing) + 1,
            Block = new MaterialPropertyBlock()
        };

        public void Draw(Camera camera)
        {
            if (material == null || camera == null)
                return;
            var cam = camera.transform.position;
            float above = cam.y - groundAt(cam.x, cam.z);
            foreach (var ring in rings)
            {
                if (above > ring.Reach)
                    continue;
                float x0 = Mathf.Floor((cam.x - ring.Reach) / ring.Spacing);
                float z0 = Mathf.Floor((cam.z - ring.Reach) / ring.Spacing);
                ring.Block.SetVector(GridId, new Vector4(x0, z0, ring.Spacing, ring.Side));
                ring.Block.SetVector(FadeId, ring.Fade);
                ring.Block.SetVector(ScaleId, ring.Scale);
                var rp = new RenderParams(material)
                {
                    matProps = ring.Block,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                    worldBounds = new Bounds(new Vector3(cam.x, cam.y, cam.z),
                        new Vector3(2 * ring.Reach, 2 * ring.Reach + 400f, 2 * ring.Reach)),
                    camera = camera
                };
                Graphics.RenderMeshPrimitives(rp, clump, 0, ring.Side * ring.Side);
            }
        }

        // Kępka: kilka wygiętych, zwężających się źdźbeł wokół środka. Wysokość 1 (shader skaluje), szerokość w metrach.
        static Mesh BuildClump()
        {
            const int blades = 9;
            float[] heights = { 0f, 0.35f, 0.7f, 1f };
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var rnd = new System.Random(7);
            float R() => (float)rnd.NextDouble();
            for (int b = 0; b < blades; b++)
            {
                float a = b * 2.39996f + R() * 0.5f;                      // złoty kąt: źdźbła równo dookoła
                float r = 0.04f + 0.16f * Mathf.Sqrt((b + 0.5f) / blades);
                var root = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                float facing = R() * Mathf.PI;
                var side = new Vector3(Mathf.Cos(facing), 0, Mathf.Sin(facing));
                var normal = Vector3.Cross(side, Vector3.up).normalized;
                var lean = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (0.12f + R() * 0.18f);
                float height = 0.7f + R() * 0.3f;
                float width = 0.03f + R() * 0.015f;
                int first = verts.Count;
                for (int s = 0; s < heights.Length; s++)
                {
                    float t = heights[s];
                    var center = root + lean * (t * t) + Vector3.up * (t * height);
                    if (s == heights.Length - 1)
                    {
                        verts.Add(center);
                        normals.Add(normal);
                        uvs.Add(new Vector2(0.5f, t));
                        break;
                    }
                    float w = width * (1 - t * 0.85f);
                    verts.Add(center - side * w);
                    verts.Add(center + side * w);
                    normals.Add(normal);
                    normals.Add(normal);
                    uvs.Add(new Vector2(0, t));
                    uvs.Add(new Vector2(1, t));
                }
                for (int s = 0; s < heights.Length - 2; s++)
                {
                    int i = first + s * 2;
                    tris.AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
                }
                int last = first + (heights.Length - 2) * 2;
                tris.AddRange(new[] { last, last + 2, last + 1 });
            }
            var mesh = new Mesh { name = "GrassClump" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.up * 0.5f, Vector3.one * 2f);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}

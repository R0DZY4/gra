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
                NewRing(0.3f, 50f, new Vector4(-2f, -1f, 38f, 48f), new Vector2(1f, 1f)),
                NewRing(0.68f, 140f, new Vector4(36f, 46f, 105f, 138f), new Vector2(1.8f, 1.1f)),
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

        // Kępka low-poly [decyzja gracza z 2026-12-28: wersja delikatna, węższe listki; liczby: propozycja Claude]: sześć
        // listków zgiętych w połowie, każdy z trzech płaskich trójkątów. Wysokość 1 (shader skaluje), szerokość w metrach.
        // uv.x to numer listka: shader daje każdemu inną długość, a w niektórych kępkach część listków chowa.
        static Mesh BuildClump()
        {
            const int blades = 6;
            const float halfWidth = 0.024f, splay = 0.1f;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var rnd = new System.Random(7);
            float R() => (float)rnd.NextDouble();
            // Ściana z jedną normalną (osobne wierzchołki), jak w drzewach.
            void Face(int blade, params Vector3[] corners)
            {
                var n = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]).normalized;
                if (n.y < 0)
                    n = -n;
                int first = verts.Count;
                foreach (var corner in corners)
                {
                    verts.Add(corner);
                    normals.Add(n);
                    uvs.Add(new Vector2(blade, Mathf.Clamp01(corner.y)));
                }
                for (int k = 2; k < corners.Length; k++)
                    tris.AddRange(new[] { first, first + k - 1, first + k });
            }

            for (int b = 0; b < blades; b++)
            {
                float a = b * Mathf.PI * 2 / blades + R() * 0.5f;
                var outward = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var side = new Vector3(-outward.z, 0, outward.x);
                float height = 0.7f + R() * 0.3f, width = halfWidth * (0.85f + R() * 0.3f);
                var root = outward * 0.04f;
                var bend = outward * (splay * 0.55f) + Vector3.up * (height * 0.5f);
                var tip = outward * (splay * (1.1f + R() * 0.5f)) + Vector3.up * height;
                Face(b, root - side * (width * 0.6f), root + side * (width * 0.6f), bend + side * width, bend - side * width);
                Face(b, bend - side * width, bend + side * width, tip);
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

// Kwiaty między trawą (decyzja gracza: pojedyncze kwiaty, tylko wokół kamery, do ok. 140 m; z daleka łąka
// jest zielona). Jak trawa (GrassView): całą robotę robi shader Osada/Flowers, tu jest tylko siatka jednego
// kwiatu i dwa wywołania rysowania na klatkę (bliski i dalszy pierścień). Gdzie rosną i jakie, zapisuje
// MapView w mapie trawy (WithFlowers).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Osada.View
{
    sealed class FlowerView
    {
        sealed class Ring
        {
            public float Spacing, Reach;
            public Vector4 Fade;
            public Vector2 Scale;
            public int Side;
            public MaterialPropertyBlock Block;
        }

        static readonly int GridId = Shader.PropertyToID("_FlowerGrid");
        static readonly int FadeId = Shader.PropertyToID("_FlowerFade");
        static readonly int ScaleId = Shader.PropertyToID("_FlowerScale");

        readonly Material material;
        readonly Mesh flower;
        readonly Ring[] rings;
        readonly System.Func<float, float, float> groundAt;

        public FlowerView(Material material, System.Func<float, float, float> groundAt, List<Object> ownedAssets)
        {
            this.material = material;
            this.groundAt = groundAt;
            flower = BuildFlower();
            ownedAssets.Add(flower);
            // [propozycja Claude] Blisko oczko 0,6 m; dalej oczko 1,2 m (4 razy większe, więc 4 razy większa
            // szansa na kwiat w oczku) i trochę większe główki, żeby kwiaty nie znikały w pikselach.
            rings = new[]
            {
                NewRing(0.6f, 60f, new Vector4(-2f, -1f, 48f, 58f), new Vector2(1f, 1f)),
                NewRing(1.2f, 140f, new Vector4(46f, 56f, 110f, 138f), new Vector2(4f, 1.6f)),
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
                    worldBounds = new Bounds(cam, new Vector3(2 * ring.Reach, 2 * ring.Reach + 400f, 2 * ring.Reach)),
                    camera = camera
                };
                Graphics.RenderMeshPrimitives(rp, flower, 0, ring.Side * ring.Side);
            }
        }

        // Kwiat: dwie skrzyżowane, cienkie łodyżki (wysokość 1, shader ją skaluje) i główka na czubku:
        // pięć płatków lekko uniesionych ku górze (kielich) i środek. Główka w metrach: ok. 15 cm średnicy, większa niż
        // w naturze, bo z wysokości kamery prawdziwy kwiat byłby niewidoczną kropką [propozycja Claude].
        static Mesh BuildFlower()
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            int Add(Vector3 p, float part, float t, Vector3 n)
            {
                verts.Add(p);
                uvs.Add(new Vector2(part, t));
                normals.Add(n);
                return verts.Count - 1;
            }

            const float stemWidth = 0.007f;
            for (int k = 0; k < 2; k++)
            {
                var side = k == 0 ? Vector3.right : Vector3.forward;
                var n = k == 0 ? Vector3.forward : Vector3.right;
                int a = Add(-side * stemWidth, 0, 0, n), b = Add(side * stemWidth, 0, 0, n);
                int c = Add(-side * stemWidth * 0.6f + Vector3.up, 0, 1, n), d = Add(side * stemWidth * 0.6f + Vector3.up, 0, 1, n);
                tris.AddRange(new[] { a, c, b, b, c, d });
            }

            var top = Vector3.up;
            const int petals = 5;
            const float radius = 0.075f, petalWidth = 0.028f, lift = 0.022f;
            for (int k = 0; k < petals; k++)
            {
                float angle = k * Mathf.PI * 2 / petals;
                var dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var across = new Vector3(-dir.z, 0, dir.x);
                int c = Add(top + Vector3.up * 0.008f, 1, 1, Vector3.up);
                int l = Add(top + dir * radius * 0.45f + across * petalWidth + Vector3.up * lift * 0.5f, 1, 1, Vector3.up);
                int tip = Add(top + dir * radius + Vector3.up * lift, 1, 1, Vector3.up);
                int r = Add(top + dir * radius * 0.45f - across * petalWidth + Vector3.up * lift * 0.5f, 1, 1, Vector3.up);
                tris.AddRange(new[] { c, l, tip, c, tip, r });
            }
            const int centerSides = 6;
            const float centerRadius = 0.022f;
            int mid = Add(top + Vector3.up * 0.018f, 2, 1, Vector3.up);
            for (int k = 0; k < centerSides; k++)
            {
                float a0 = k * Mathf.PI * 2 / centerSides, a1 = (k + 1) * Mathf.PI * 2 / centerSides;
                int p0 = Add(top + new Vector3(Mathf.Cos(a0), 0.6f, Mathf.Sin(a0)) * centerRadius, 2, 1, Vector3.up);
                int p1 = Add(top + new Vector3(Mathf.Cos(a1), 0.6f, Mathf.Sin(a1)) * centerRadius, 2, 1, Vector3.up);
                tris.AddRange(new[] { mid, p1, p0 });
            }

            var mesh = new Mesh { name = "Flower" };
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

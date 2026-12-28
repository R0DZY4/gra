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
            // [propozycja Claude] Blisko oczko 0,8 m; dalej oczko 1,6 m (4 razy większe, więc 4 razy większa
            // szansa na kwiat w oczku) i trochę większe główki, żeby kwiaty nie znikały w pikselach.
            rings = new[]
            {
                NewRing(0.8f, 60f, new Vector4(-2f, -1f, 48f, 58f), new Vector2(0.9f, 1f)),
                NewRing(1.6f, 140f, new Vector4(46f, 56f, 110f, 138f), new Vector2(3.6f, 1.4f)),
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

        // Kwiat low-poly [decyzja gracza z 2026-12-28: wersja delikatna, pojedyncze, prostsze kwiaty]: dwie skrzyżowane łodyżki
        // (wysokość 1, shader ją skaluje) i główka na czubku: pięć szerokich płatków po dwa trójkąty i graniasty środek.
        // Główka ma ok. 19 cm średnicy, bo z wysokości kamery prawdziwy kwiat byłby niewidoczną kropką [propozycja Claude].
        static Mesh BuildFlower()
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            // Ściana z jedną normalną. part: 0 łodyżka, 1 płatek, 2 środek; ab i c: wysokość na łodyżce (do wiatru).
            void Face(Vector3 a, Vector3 b, Vector3 c, float part, float ab, float cTop)
            {
                var n = Vector3.Cross(b - a, c - a).normalized;
                if (n.y < 0)
                    n = -n;
                int first = verts.Count;
                verts.AddRange(new[] { a, b, c });
                normals.AddRange(new[] { n, n, n });
                uvs.AddRange(new[] { new Vector2(part, ab), new Vector2(part, ab), new Vector2(part, cTop) });
                tris.AddRange(new[] { first, first + 1, first + 2 });
            }

            const float stemWidth = 0.012f;
            var top = Vector3.up;
            Face(Vector3.left * stemWidth, Vector3.right * stemWidth, top, 0, 0, 1);
            Face(Vector3.back * stemWidth, Vector3.forward * stemWidth, top, 0, 0, 1);

            const int petals = 5;
            const float radius = 0.095f, petalWidth = 0.042f;
            for (int k = 0; k < petals; k++)
            {
                float angle = k * Mathf.PI * 2 / petals;
                var dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var across = new Vector3(-dir.z, 0, dir.x);
                var root = top + Vector3.up * 0.008f;
                var middle = top + dir * (radius * 0.6f) + Vector3.up * (radius * 0.22f);
                var tip = top + dir * radius + Vector3.up * (radius * 0.28f);
                Face(root, middle + across * petalWidth, middle - across * petalWidth, 1, 1, 1);
                Face(middle + across * petalWidth, middle - across * petalWidth, tip, 1, 1, 1);
            }

            const int centerSides = 4;
            const float centerRadius = radius * 0.36f;
            var peak = top + Vector3.up * (radius * 0.45f);
            Vector3 Rim(int k)
            {
                float angle = k * Mathf.PI * 2 / centerSides;
                return top + new Vector3(Mathf.Cos(angle), 0.4f, Mathf.Sin(angle)) * centerRadius;
            }
            for (int k = 0; k < centerSides; k++)
                Face(peak, Rim(k), Rim(k + 1), 2, 1, 1);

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

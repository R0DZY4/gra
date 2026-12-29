// Woda źródeł: osobne, małe siatki (co 0,2 m) w tym samym shaderze co rzeka, tylko z drobniejszymi falami i czystszą wodą.
using System.Collections.Generic;
using Osada.Simulation.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Osada.View
{
    public sealed partial class WaterView
    {
        // Struga skalnego źródła: ze szczeliny przez dwa stopnie do niecki. x: w dół zbocza, y: nad lustrem niecki (m).
        // [liczby: propozycja Claude] Stopnie stawia VegetationView.Springs w tych samych miejscach.
        internal static readonly Vector2[] RockFall =
        {
            new Vector2(-0.1f, 1.5f), new Vector2(0.5f, 1.45f), new Vector2(1.5f, 1.38f), new Vector2(1.66f, 1.2f), new Vector2(1.72f, 0.72f),
            new Vector2(2.2f, 0.67f), new Vector2(2.32f, 0.5f), new Vector2(2.38f, 0.02f), new Vector2(2.52f, 0.012f)
        };

        // Struga nie leci prosto: o ile m przesuwa się w bok w kolejnych punktach.
        static readonly float[] RockFallSide = { 0.05f, 0.02f, 0.1f, 0.12f, 0.12f, -0.02f, -0.12f, -0.14f, -0.14f };

        public void AddSprings(MapData map)
        {
            if (map.Springs.Count == 0)
                return;
            // [propozycja Claude] Czysta woda: przejrzysta, mniej turkusu niż w rzece, drobne fale i cienki brzeg.
            var clear = Own(new Material(material) { name = "SpringWater" });
            clear.SetFloat("_WaveScale", 2.4f);
            clear.SetFloat("_WaveStrength", 0.45f);
            clear.SetFloat("_FlowCycle", 1.6f);
            clear.SetFloat("_FoamScale", 1.1f);
            clear.SetFloat("_FoamDepth", 0.05f);
            clear.SetFloat("_EdgeSoftness", 0.04f);
            clear.SetFloat("_ShoreWaveReach", 0.006f);
            clear.SetFloat("_StreakScale", 7f);
            clear.SetFloat("_ShallowAlpha", 0.36f);
            clear.SetFloat("_Absorption", 0.75f);
            clear.SetColor("_ShallowColor", new Color(0.32f, 0.62f, 0.58f));
            clear.SetColor("_DeepColor", new Color(0.07f, 0.33f, 0.40f));
            var fall = Own(new Material(clear) { name = "SpringFall" });
            fall.SetFloat("_EdgeSoftness", 0.0005f);
            fall.SetFloat("_ShoreWaveReach", 0f);
            fall.SetFloat("_ShallowAlpha", 0.55f);
            fall.SetFloat("_FoamScale", 0.7f);

            foreach (var s in map.Springs)
            {
                AddSpringWater(map, s, clear);
                if (s.Kind == SpringKind.Rock)
                    AddSpringFall(s, fall);
            }
        }

        void AddSpringWater(MapData map, SpringData s, Material look)
        {
            const float step = 0.2f, over = 0.35f;   // over: o ile m siatka wchodzi pod brzeg
            int nx = Mathf.CeilToInt((s.MaxX - s.MinX) / step), nz = Mathf.CeilToInt((s.MaxZ - s.MinZ) / step);
            var data = new SpringSheet();
            var index = new int[(nx + 1) * (nz + 1)];
            for (int z = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++)
            {
                float px = s.MinX + x * step, pz = s.MinZ + z * step;
                float pool = s.PoolDistance(px, pz), stream = s.StreamDistance(px, pz, out float level, out float t, out var dir);
                float d = Mathf.Min(pool, stream);
                index[z * (nx + 1) + x] = -1;
                if (d > over)
                    continue;
                bool inPool = pool <= stream && pool < 0.2f || stream > over;
                float y = inPool ? s.Level : level;
                if (d > 0)
                    y = Mathf.Min(y, s.SurfaceAt(map, px, pz) - 0.01f);   // za brzegiem woda chowa się pod ziemię
                // W oczku woda prawie stoi, w strumyku widocznie płynie; w wąskim końcu wolniej.
                float speed = inPool ? 0.12f : Mathf.Lerp(0.85f, 0.4f, t);
                float strength = inPool ? 0.12f : 0.42f;
                index[z * (nx + 1) + x] = data.Vertex(new Vector3(px, y, pz), new Vector2(dir.X, dir.Y) * speed, strength, inPool ? 0.15f : 0.22f);
            }
            for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int a = index[z * (nx + 1) + x], b = index[z * (nx + 1) + x + 1], c = index[(z + 1) * (nx + 1) + x], d = index[(z + 1) * (nx + 1) + x + 1];
                if (a >= 0 && b >= 0 && c >= 0)
                    data.Triangles.AddRange(new[] { a, c, b });
                if (b >= 0 && c >= 0 && d >= 0)
                    data.Triangles.AddRange(new[] { b, c, d });
            }
            AddSheet("SpringWater", data, look);
        }

        void AddSpringFall(SpringData s, Material look)
        {
            var data = new SpringSheet();
            const int across = 4;
            for (int k = 0; k < RockFall.Length; k++)
            {
                float along = RockFall[k].x * s.Size, y = s.Level + RockFall[k].y * s.Size;
                bool drop = k > 0 && RockFall[k - 1].y - RockFall[k].y > 0.15f;
                float half = (k < 2 ? 0.17f : k < 5 ? 0.21f : 0.27f) * s.Size;
                for (int a = 0; a <= across; a++)
                {
                    float side = (a / (float)across * 2 - 1) * half;
                    var p = s.At(side + RockFallSide[k] * s.Size, along);
                    data.Vertex(new Vector3(p.X, y + (drop ? 0 : 0.015f * (1 - Mathf.Abs(side) / half)), p.Y),
                                new Vector2(s.DirX, s.DirZ) * 1.3f, drop ? 3.1f : k == RockFall.Length - 1 ? 1.2f : 1.7f, 0.5f);
                }
            }
            for (int k = 0; k + 1 < RockFall.Length; k++)
            for (int a = 0; a < across; a++)
            {
                int i = k * (across + 1) + a, j = i + across + 1;
                data.Triangles.AddRange(new[] { i, i + 1, j, i + 1, j + 1, j });
            }
            AddSheet("SpringFall", data, look);
        }

        sealed class SpringSheet
        {
            public readonly List<Vector3> Points = new List<Vector3>();
            public readonly List<Vector2> Flows = new List<Vector2>(), Extras = new List<Vector2>();
            public readonly List<Color32> Colors = new List<Color32>();
            public readonly List<int> Triangles = new List<int>();

            // flow: ruch obrazu wody (m/s), strength: siła nurtu do wyglądu, foam: ile piany przy brzegu.
            public int Vertex(Vector3 p, Vector2 flow, float strength, float foam)
            {
                Points.Add(p);
                Flows.Add(flow);
                Extras.Add(new Vector2(0, strength));
                Colors.Add(new Color32(255, (byte)(foam * 255), 0, 255));
                return Points.Count - 1;
            }
        }

        void AddSheet(string name, SpringSheet data, Material look)
        {
            var mesh = Own(new Mesh { name = name });
            mesh.SetVertices(data.Points);
            mesh.SetUVs(0, data.Flows);
            mesh.SetUVs(1, data.Extras);
            mesh.SetColors(data.Colors);
            mesh.SetTriangles(data.Triangles, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = look;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
        }
    }
}

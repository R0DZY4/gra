// Strumyk wypływający z jaskini (rodzaj Water): wstęga wody wzdłuż jego biegu, w tym samym shaderze co rzeka i źródła.
using Osada.Simulation.Map;
using UnityEngine;

namespace Osada.View
{
    public sealed partial class WaterView
    {
        public void AddCaves(MapData map)
        {
            Material look = null;
            foreach (var c in map.Caves)
            {
                if (c.Stream.Count < 2)
                    continue;
                if (look == null)
                {
                    // [propozycja Claude] Jak źródła, ale mocniejszy turkus i więcej białych smug, jak na makiecie.
                    look = Own(new Material(material) { name = "CaveWater" });
                    look.SetFloat("_WaveScale", 2f);
                    look.SetFloat("_WaveStrength", 0.55f);
                    look.SetFloat("_FlowCycle", 1.6f);
                    look.SetFloat("_FoamScale", 1f);
                    look.SetFloat("_FoamDepth", 0.06f);
                    look.SetFloat("_EdgeSoftness", 0.05f);
                    look.SetFloat("_ShoreWaveReach", 0.006f);
                    look.SetFloat("_StreakScale", 5f);
                    look.SetFloat("_ShallowAlpha", 0.72f);
                    look.SetFloat("_Absorption", 1.4f);
                    look.SetColor("_ShallowColor", new Color(0.26f, 0.60f, 0.60f));
                    look.SetColor("_DeepColor", new Color(0.09f, 0.40f, 0.46f));
                }
                var data = new SpringSheet();
                const int across = 6;
                int count = c.Stream.Count;
                for (int k = 0; k < count; k++)
                {
                    Vector2 a = Point(k - 1), b = Point(k + 1), at = Point(k);
                    var ahead = (b - a).normalized;
                    var side = new Vector2(-ahead.y, ahead.x);
                    float half = c.StreamHalfWidths[k] * 1.25f, t = k / (count - 1f);
                    var from = c.At(at.x, at.y);
                    var to = c.At(at.x + ahead.x, at.y + ahead.y);
                    var flow = new Vector2(to.X - from.X, to.Y - from.Y) * Mathf.Lerp(0.95f, 0.45f, t);
                    for (int q = 0; q <= across; q++)
                    {
                        var local = at + side * ((q / (float)across * 2 - 1) * half);
                        var p = c.At(local.x, local.y);
                        // Koniec strumyka chowa się pod ziemią.
                        float y = c.StreamLevels[k] - 0.25f * Mathf.SmoothStep(0, 1, (t - 0.95f) * 20f);
                        // W głębi tunelu woda ginie w ciemności.
                        byte light = (byte)(255 * Mathf.Clamp(1 - (0.3f - local.y) / 2.2f, 0.03f, 1f));
                        data.Vertex(new Vector3(p.X, y, p.Y), flow, 0.55f, light > 200 ? 0.35f : 0f);
                        var color = data.Colors[data.Colors.Count - 1];
                        color.r = light;
                        data.Colors[data.Colors.Count - 1] = color;
                    }
                }
                for (int k = 0; k + 1 < count; k++)
                for (int q = 0; q < across; q++)
                {
                    int i = k * (across + 1) + q, j = i + across + 1;
                    data.Triangles.AddRange(new[] { i, j, i + 1, i + 1, j, j + 1 });
                    data.Triangles.AddRange(new[] { i, i + 1, j, i + 1, j + 1, j });
                }
                AddSheet("CaveStream", data, look);

                Vector2 Point(int k)
                {
                    var s = c.Stream[Mathf.Clamp(k, 0, count - 1)];
                    return new Vector2(s.X, s.Y);
                }
            }
        }
    }
}

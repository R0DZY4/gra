// Gdzie na mapie są brody (0..1), na siatce co 2 m. Wspólne dla wody (jaśniejsza, pomarszczona, z pianą),
// koloru dna (kamieniste) i kamieni wystających z wody (decyzja gracza: brody jak prawdziwe).
using Osada.Simulation.Map;
using UnityEngine;

namespace Osada.View
{
    public static class FordField
    {
        const float Cell = 2f;
        static readonly int Count = (int)(MapData.SizeMeters / Cell) + 1;

        public static float[] Build(MapData map)
        {
            var field = new float[Count * Count];
            foreach (var river in map.Rivers)
            {
                int n = river.Points.Count;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)(n - 1), w = 0;
                    foreach (float ford in river.FordPositions)
                    {
                        float k = (t - ford) / 0.02f;
                        w = Mathf.Max(w, Mathf.Exp(-k * k));
                    }
                    if (w < 0.05f)
                        continue;
                    var p = river.Points[i];
                    float reach = river.HalfWidths[i] + 3f;
                    int r = Mathf.CeilToInt(reach / Cell), cx = Mathf.RoundToInt(p.X / Cell), cz = Mathf.RoundToInt(p.Y / Cell);
                    for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int gx = cx + dx, gz = cz + dz;
                        if (gx < 0 || gz < 0 || gx >= Count || gz >= Count)
                            continue;
                        float ox = gx * Cell - p.X, oz = gz * Cell - p.Y;
                        float d = Mathf.Sqrt(ox * ox + oz * oz);
                        float v = w * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(reach - 4f, reach, d)));
                        int c = gz * Count + gx;
                        if (v > field[c])
                            field[c] = v;
                    }
                }
            }
            return field;
        }

        public static float At(float[] field, float x, float z)
        {
            float fx = Mathf.Clamp(x / Cell, 0, Count - 1.001f), fz = Mathf.Clamp(z / Cell, 0, Count - 1.001f);
            int x0 = (int)fx, z0 = (int)fz;
            float tx = fx - x0, tz = fz - z0;
            int i = z0 * Count + x0;
            float a = Mathf.Lerp(field[i], field[i + 1], tx), b = Mathf.Lerp(field[i + Count], field[i + Count + 1], tx);
            return Mathf.Lerp(a, b, tz);
        }
    }
}

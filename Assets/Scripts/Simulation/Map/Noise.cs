// Szum, z którego powstaje kształt terenu (przeniesiony ze szkicu krajobraz-v6.html).
// - Value: gładki szum, losowe wartości w węzłach siatki, płynnie przechodzące między nimi.
// - Fbm: kilka warstw szumu o rosnącej szczegółowości. Daje pofałdowane wzgórza.
// - WarpedFbm: Fbm z „wykrzywionymi” współrzędnymi. Kształty są mniej regularne, bardziej naturalne.
// - Ridged: szum z ostrymi grzbietami. Daje grzbiety gór.
// Haszowanie jest na liczbach całkowitych, więc wynik jest powtarzalny dla tego samego ziarna.
using System;

namespace Osada.Simulation.Map
{
    public static class Noise
    {
        public static uint Hash(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)a * 0x9E3779B1u;
                h ^= (uint)b * 0x85EBCA77u + (h << 6) + (h >> 2);
                h ^= (uint)c * 0xC2B2AE3Du + (h << 6) + (h >> 2);
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                h *= 0x297A2D39u;
                h ^= h >> 15;
                return h;
            }
        }

        static float Hash01(int x, int y, int s) => (Hash(x, y, s) & 0xFFFFFF) / 16777216f;

        public static float Value(float x, float y, int s)
        {
            int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
            float fx = x - ix, fy = y - iy;
            float u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
            float a = Hash01(ix, iy, s), b = Hash01(ix + 1, iy, s);
            float c = Hash01(ix, iy + 1, s), d = Hash01(ix + 1, iy + 1, s);
            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }

        public static float Fbm(float x, float y, int s, int octaves = 5)
        {
            // Lekki obrót, żeby nie było widać osi siatki szumu.
            float rx = 0.877f * x - 0.479f * y, ry = 0.479f * x + 0.877f * y;
            x = rx;
            y = ry;
            float sum = 0, amp = 0.5f, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * Value(x + o * 5.3f, y + o * 9.1f, s + o * 13);
                norm += amp;
                amp *= 0.5f;
                float nx = (0.8f * x - 0.6f * y) * 2.03f, ny = (0.6f * x + 0.8f * y) * 2.03f;
                x = nx;
                y = ny;
            }
            return sum / norm;
        }

        public static float WarpedFbm(float x, float y, int s)
        {
            float qx = Fbm(x + 1.7f, y + 9.2f, s + 300, 3);
            float qy = Fbm(x + 8.3f, y + 2.8f, s + 400, 3);
            return Fbm(x + 1.2f * qx, y + 1.2f * qy, s);
        }

        public static float Ridged(float x, float y, int s, int octaves = 4)
        {
            float sum = 0, amp = 0.5f, f = 1, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                float n = 1 - MathF.Abs(Value(x * f, y * f, s + o * 7) * 2 - 1);
                sum += amp * n * n;
                norm += amp;
                amp *= 0.5f;
                f *= 2;
            }
            return sum / norm;
        }

        // Szum „wieloskalowych grzbietów”: każda kolejna warstwa jest silniejsza tam, gdzie poprzednia dała grzbiet.
        // Szczegóły skupiają się na graniach, a doliny między nimi są gładsze, jak w terenie rzeźbionym przez erozję.
        public static float RidgedMulti(float x, float y, int s, int octaves = 5)
        {
            float sum = 0, amp = 0.5f, f = 1, weight = 1, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                float n = 1 - MathF.Abs(Value(x * f + o * 3.1f, y * f + o * 7.7f, s + o * 11) * 2 - 1);
                n *= n * weight;
                weight = n * 2 > 1 ? 1 : n * 2;
                sum += amp * n;
                norm += amp;
                amp *= 0.5f;
                f *= 2.1f;
            }
            return sum / norm;
        }

        // Płynne przejście od 0 (dla x = edge0) do 1 (dla x = edge1). Działa też, gdy edge0 > edge1.
        public static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = (x - edge0) / (edge1 - edge0);
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            return t * t * (3 - 2 * t);
        }
    }
}

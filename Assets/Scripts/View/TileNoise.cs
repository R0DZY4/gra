// Szumy „bez szwu”: powtarzają się co period jednostek, więc tekstury z nich łączą się na brzegach.
// Używane do tekstur fal i drobnych tekstur ziemi (trawa, ziemia, skała, śnieg, żwir).
using Osada.Simulation.Map;
using UnityEngine;

namespace Osada.View
{
    static class TileNoise
    {
        static float Hash01(int x, int y, int period, int seed) =>
            (Noise.Hash(((x % period) + period) % period, ((y % period) + period) % period, seed) & 0xFFFF) / 65535f;

        // Szum wartości (0..1) o okresie period.
        public static float Value(float x, float y, int period, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            float a00 = Hash01(ix, iy, period, seed), a10 = Hash01(ix + 1, iy, period, seed);
            float a01 = Hash01(ix, iy + 1, period, seed), a11 = Hash01(ix + 1, iy + 1, period, seed);
            return Mathf.Lerp(Mathf.Lerp(a00, a10, fx), Mathf.Lerp(a01, a11, fx), fy);
        }

        // Suma warstw szumu (0..1). (u, v) w zakresie 0..1 tekstury, period to liczba „plam” na bok w pierwszej warstwie.
        public static float Fbm(float u, float v, int period, int octaves, int seed, float gain = 0.5f)
        {
            float sum = 0, amp = 1, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * Value(u * period, v * period, period, seed + o * 31);
                norm += amp;
                amp *= gain;
                period *= 2;
            }
            return sum / norm;
        }

        // Komórki (szum Worleya): f1 i f2 to odległości do najbliższego i drugiego punktu (w rozmiarach komórki),
        // id to losowa liczba 0..1 najbliższej komórki. (u, v) w zakresie 0..1, period komórek na bok.
        public static void Cells(float u, float v, int period, int seed, out float f1, out float f2, out float id)
        {
            float x = u * period, y = v * period;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            f1 = f2 = 10f;
            id = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = ix + dx, cy = iy + dy;
                float px = cx + Hash01(cx, cy, period, seed), py = cy + Hash01(cx, cy, period, seed + 1);
                float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                if (d < f1)
                {
                    f2 = f1;
                    f1 = d;
                    id = Hash01(cx, cy, period, seed + 2);
                }
                else if (d < f2)
                    f2 = d;
            }
        }
    }
}

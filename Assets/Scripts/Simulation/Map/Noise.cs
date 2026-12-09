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
            int ix = FloorToInt(x), iy = FloorToInt(y);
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

        // Szum gradientowy (jak Perlina), ok. -1..1. W przeciwieństwie do Value jego poziomice nie układają się wzdłuż
        // osi siatki, więc grzbiety z niego nie są prostymi liniami ani prostokątami.
        // Tablice wypełniane inicjatorem pól, a nie jawnym konstruktorem statycznym: przy jawnym konstruktorze
        // Mono (Unity) przed każdym wywołaniem funkcji szumu sprawdza, czy klasa jest już zainicjowana,
        // a szum liczymy dziesiątki milionów razy na mapę.
        static readonly float[] GradX = Directions(cos: true), GradY = Directions(cos: false);

        static float[] Directions(bool cos)
        {
            var d = new float[64];
            for (int k = 0; k < 64; k++)
            {
                float a = (k + 0.5f) / 64 * MathF.PI * 2;
                d[k] = cos ? MathF.Cos(a) : MathF.Sin(a);
            }
            return d;
        }

        // To samo co (int)MathF.Floor(v) dla zwykłych liczb, bez wywołania funkcji (w Mono to dużo szybsze).
        static int FloorToInt(float v)
        {
            int i = (int)v;
            return v < i ? i - 1 : i;
        }

        public static float Gradient(float x, float y, int s)
        {
            int ix = FloorToInt(x), iy = FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            float fx1 = fx - 1, fy1 = fy - 1;
            var gx = GradX;
            var gy = GradY;
            uint h00 = Hash(ix, iy, s) & 63, h10 = Hash(ix + 1, iy, s) & 63;
            uint h01 = Hash(ix, iy + 1, s) & 63, h11 = Hash(ix + 1, iy + 1, s) & 63;
            float u = fx * fx * fx * (fx * (fx * 6 - 15) + 10), v = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            float a = gx[h00] * fx + gy[h00] * fy, b = gx[h10] * fx1 + gy[h10] * fy;
            float c = gx[h01] * fx + gy[h01] * fy1, d = gx[h11] * fx1 + gy[h11] * fy1;
            float g = a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
            g *= GradientGain;
            return g < -1f ? -1f : g > 1f ? 1f : g;
        }

        // Wzmocnienie, przy którym grzbiety z szumu gradientowego są mniej więcej tak samo częste jak dawniej
        // z szumu Value (szum gradientowy ma wartości skupione bliżej zera). [propozycja Claude]
        const float GradientGain = 2.1f;

        // Ridged i RidgedMulti: każda warstwa jest obrócona o inny kąt (jak w Fbm), więc grzbiety nie biegną
        // wzdłuż osi mapy. [decyzja gracza: bez prostych gór] Dawniej, na szumie Value bez obrotu, dawały proste
        // grzbiety ze schodkami wzdłuż osi X i Z.
        public static float Ridged(float x, float y, int s, int octaves = 4)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            float rx = 0.877f * x - 0.479f * y, ry = 0.479f * x + 0.877f * y;
            for (int o = 0; o < octaves; o++)
            {
                float n = 1 - MathF.Abs(Gradient(rx, ry, s + o * 7));
                sum += amp * n * n;
                norm += amp;
                amp *= 0.5f;
                float nx = (0.8f * rx - 0.6f * ry) * 2f, ny = (0.6f * rx + 0.8f * ry) * 2f;
                rx = nx + 3.7f;
                ry = ny + 1.3f;
            }
            return sum / norm;
        }

        // Szum „wieloskalowych grzbietów”: każda kolejna warstwa jest silniejsza tam, gdzie poprzednia dała grzbiet.
        // Szczegóły skupiają się na graniach, a doliny między nimi są gładsze, jak w terenie rzeźbionym przez erozję.
        public static float RidgedMulti(float x, float y, int s, int octaves = 5)
        {
            float sum = 0, amp = 0.5f, weight = 1, norm = 0;
            float rx = 0.766f * x - 0.643f * y, ry = 0.643f * x + 0.766f * y;
            for (int o = 0; o < octaves; o++)
            {
                float n = 1 - MathF.Abs(Gradient(rx + o * 3.1f, ry + o * 7.7f, s + o * 11));
                n *= n * weight;
                weight = n * 2 > 1 ? 1 : n * 2;
                sum += amp * n;
                norm += amp;
                amp *= 0.5f;
                float nx = (0.8f * rx - 0.6f * ry) * 2.1f, ny = (0.6f * rx + 0.8f * ry) * 2.1f;
                rx = nx;
                ry = ny;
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

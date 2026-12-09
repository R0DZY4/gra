// Erozja wodna (decyzja gracza: realistyczne góry).
//
// Prawdziwe góry rzeźbi woda: deszcz spływa po zboczach, wyżłabia żleby, a niesiony materiał odkłada
// niżej w stożkach i łagodnych podnóżach. Symulujemy to kroplami:
//   - kropla zaczyna w losowym miejscu i spływa w dół (z odrobiną bezwładności),
//   - im szybciej płynie i im więcej ma wody, tym więcej materiału może nieść; zabiera go ze stoku,
//   - gdy zwalnia albo niesie za dużo, odkłada nadmiar; po drodze paruje.
// Tysiące kropli tworzą sieć żlebów i grzbietów, które wyglądają jak w prawdziwych górach.
//
// Erozję liczymy na rzadszej siatce (co 4 m), bo żleby mają kilkanaście metrów szerokości, a to też dużo szybsze.
// Zmianę wysokości rozkładamy potem płynnie na pełną mapę. Przy brzegu mapy erozja zanika,
// żeby teren zgadzał się z okolicą za brzegiem (której nie erodujemy).
using System;

namespace Osada.Simulation.Map
{
    internal static class Erosion
    {
        const int Cell = 4;                      // m, rozmiar komórki siatki erozji
        const float EdgeFadeMeters = 120f;       // na tej szerokości przy brzegu erozja zanika
        const float StartHeightN = 0.42f;        // krople puszczamy tylko w górach (wzgórza porasta trawa i las)
        const float MinErodeSlope = 0.25f;       // na łagodniejszym terenie kropla już nie żłobi, tylko odkłada
        // [propozycja Claude] Erozja żłobi najwyżej tyle metrów. Bez limitu ścinała granie o ok. 60 m
        // i pasma spadały do wysokości wzgórz (część map zostawała bez gór).
        internal const float MaxCutMeters = 18f;
        // [propozycja Claude] Góry zaokrąglone (jak Beskidy) trzyma las: erozja żłobi tylko płytkie doliny.
        internal const float RoundedMaxCutMeters = 7f;

        const float Inertia = 0.05f;
        const float Capacity = 4f;
        const float MinSlope = 0.01f;
        const float ErodeSpeed = 0.45f;
        const float DepositSpeed = 0.3f;
        const float Evaporate = 0.02f;
        const float Gravity = 4f;
        const int Lifetime = 70;
        const int Radius = 3;

        // h: wysokości względne mapy (N×N). Zmienia je w miejscu.
        public static void Apply(float[] h, MapRandom r, float maxCutMeters)
        {
            const int N = MapData.Resolution;
            int n = N / Cell;
            // Wysokość w „komórkach” (metry / rozmiar komórki), żeby spadek był bezwymiarowy.
            float toCells = MapGenerator.HeightScale / Cell;
            var g = new float[n * n];
            for (int cz = 0; cz < n; cz++)
            for (int cx = 0; cx < n; cx++)
            {
                float sum = 0;
                for (int z = 0; z < Cell; z++)
                for (int x = 0; x < Cell; x++)
                    sum += h[MapData.Index(cx * Cell + x, cz * Cell + z)];
                g[cz * n + cx] = sum / (Cell * Cell) * toCells;
            }
            var before = (float[])g.Clone();

            BuildBrush(out var brushX, out var brushZ, out var brushW);
            int tries = n * n * 3;
            float startHeight = StartHeightN * toCells;
            for (int k = 0; k < tries; k++)
            {
                float px = r.NextFloat() * (n - 1), pz = r.NextFloat() * (n - 1);
                if (g[(int)pz * n + (int)px] < startHeight)
                    continue;
                Droplet(g, n, px, pz, startHeight, brushX, brushZ, brushW);
            }

            // Zmiana wysokości z rzadszej siatki na pełną mapę (płynnie), z zanikaniem przy brzegu.
            for (int i = 0; i < g.Length; i++)
                g[i] = MathF.Max(g[i] - before[i], -maxCutMeters / Cell) / toCells;
            System.Threading.Tasks.Parallel.For(0, N, z =>
            {
                for (int x = 0; x < N; x++)
                {
                    float fx = (x + 0.5f) / Cell - 0.5f, fz = (z + 0.5f) / Cell - 0.5f;
                    int x0 = Math.Clamp((int)MathF.Floor(fx), 0, n - 2), z0 = Math.Clamp((int)MathF.Floor(fz), 0, n - 2);
                    float tx = Math.Clamp(fx - x0, 0, 1), tz = Math.Clamp(fz - z0, 0, 1);
                    float a = g[z0 * n + x0] + (g[z0 * n + x0 + 1] - g[z0 * n + x0]) * tx;
                    float b = g[(z0 + 1) * n + x0] + (g[(z0 + 1) * n + x0 + 1] - g[(z0 + 1) * n + x0]) * tx;
                    float delta = a + (b - a) * tz;
                    float edge = MathF.Min(MathF.Min(x, N - 1 - x), MathF.Min(z, N - 1 - z));
                    h[MapData.Index(x, z)] += delta * Noise.SmoothStep(0, EdgeFadeMeters, edge);
                }
            });
        }

        static void Droplet(float[] g, int n, float px, float pz, float startHeight, int[] brushX, int[] brushZ, float[] brushW)
        {
            float dirX = 0, dirZ = 0, speed = 1, water = 1, sediment = 0;
            for (int life = 0; life < Lifetime; life++)
            {
                int cx = (int)px, cz = (int)pz;
                float ox = px - cx, oz = pz - cz;
                // Jak HeightAndGradient, wpisane w miejscu (w Mono wywołanie z „out” w tej pętli było drogie).
                int ci = cz * n + cx;
                float nw = g[ci], ne = g[ci + 1], sw = g[ci + n], se = g[ci + n + 1];
                float gx = (ne - nw) * (1 - oz) + (se - sw) * oz;
                float gz = (sw - nw) * (1 - ox) + (se - ne) * ox;
                float height = nw * (1 - ox) * (1 - oz) + ne * ox * (1 - oz) + sw * (1 - ox) * oz + se * ox * oz;

                dirX = dirX * Inertia - gx * (1 - Inertia);
                dirZ = dirZ * Inertia - gz * (1 - Inertia);
                float len = MathF.Sqrt(dirX * dirX + dirZ * dirZ);
                if (len < 1e-6f)
                    break;
                dirX /= len;
                dirZ /= len;
                px += dirX;
                pz += dirZ;
                if (px < 0 || pz < 0 || px >= n - 1 || pz >= n - 1)
                    break;

                float newHeight;
                {
                    int qx = (int)px, qz = (int)pz;
                    float x = px - qx, z = pz - qz;
                    int qi = qz * n + qx;
                    newHeight = g[qi] * (1 - x) * (1 - z) + g[qi + 1] * x * (1 - z) + g[qi + n] * (1 - x) * z + g[qi + n + 1] * x * z;
                }
                float dh = newHeight - height;
                float capacity = MathF.Max(-dh, MinSlope) * speed * water * Capacity;

                if (sediment > capacity || dh > 0 || -dh < MinErodeSlope)
                {
                    // Odkładamy: pod górę tylko tyle, żeby wypełnić dołek; inaczej część nadmiaru.
                    float amount = dh > 0 ? MathF.Min(dh, sediment) : MathF.Max(0, sediment - capacity) * DepositSpeed;
                    sediment -= amount;
                    int i = cz * n + cx;
                    g[i] += amount * (1 - ox) * (1 - oz);
                    g[i + 1] += amount * ox * (1 - oz);
                    g[i + n] += amount * (1 - ox) * oz;
                    g[i + n + 1] += amount * ox * oz;
                }
                else
                {
                    // Zabieramy ze stoku, rozkładając na kilka pól wokół (żleby nie są wąskie na jedno pole).
                    // Niżej (u podnóży, na łąkach) kropla żłobi coraz słabiej: tam teren trzyma trawa i las.
                    float hold = Noise.SmoothStep(startHeight * 0.75f, startHeight * 1.15f, height);
                    float amount = MathF.Min((capacity - sediment) * ErodeSpeed, -dh) * hold;
                    if (cx >= Radius && cz >= Radius && cx < n - Radius && cz < n - Radius)
                    {
                        // Cały pędzel w siatce: bez sprawdzania brzegów (ta sama kolejność, ten sam wynik).
                        int i0 = cz * n + cx;
                        for (int b = 0; b < brushW.Length; b++)
                        {
                            int j = i0 + brushZ[b] * n + brushX[b];
                            float take = amount * brushW[b];
                            g[j] -= take;
                            sediment += take;
                        }
                    }
                    else
                        for (int b = 0; b < brushW.Length; b++)
                        {
                            int x = cx + brushX[b], z = cz + brushZ[b];
                            if (x < 0 || z < 0 || x >= n || z >= n)
                                continue;
                            int j = z * n + x;
                            float take = amount * brushW[b];
                            g[j] -= take;
                            sediment += take;
                        }
                }
                speed = MathF.Sqrt(MathF.Max(0, speed * speed - dh * Gravity));
                water *= 1 - Evaporate;
            }
        }

        static float HeightAndGradient(float[] g, int n, float px, float pz, out float gx, out float gz)
        {
            int cx = (int)px, cz = (int)pz;
            float x = px - cx, z = pz - cz;
            int i = cz * n + cx;
            float nw = g[i], ne = g[i + 1], sw = g[i + n], se = g[i + n + 1];
            gx = (ne - nw) * (1 - z) + (se - sw) * z;
            gz = (sw - nw) * (1 - x) + (se - ne) * x;
            return nw * (1 - x) * (1 - z) + ne * x * (1 - z) + sw * (1 - x) * z + se * x * z;
        }

        static void BuildBrush(out int[] bx, out int[] bz, out float[] bw)
        {
            var xs = new System.Collections.Generic.List<int>();
            var zs = new System.Collections.Generic.List<int>();
            var ws = new System.Collections.Generic.List<float>();
            float sum = 0;
            for (int z = -Radius; z <= Radius; z++)
            for (int x = -Radius; x <= Radius; x++)
            {
                float d = MathF.Sqrt(x * x + z * z);
                if (d > Radius)
                    continue;
                float w = 1 - d / Radius;
                xs.Add(x);
                zs.Add(z);
                ws.Add(w);
                sum += w;
            }
            bx = xs.ToArray();
            bz = zs.ToArray();
            bw = ws.ToArray();
            for (int i = 0; i < bw.Length; i++)
                bw[i] /= sum;
        }
    }
}

// Kształt rzek (decyzja gracza: realistyczne rzeki). Wspólny dla mapy i okolicy za brzegiem.
//
// Rzeka ma dwa poziomy krętości, jak w naturze:
//   - dolina wije się dużymi łukami (kilkaset metrów),
//   - samo koryto meandruje w dolinie. Meandry to „krzywa sinusowa kierunku”: kąt koryta względem doliny
//     waha się jak sinus wzdłuż biegu. Tak wyglądają prawdziwe meandry (pętle o zaokrąglonych łukach),
//     a nie zwykła fala. Długość jednego meandra to ok. 11 szerokości rzeki, więc szersza rzeka ma większe zakola.
//     Długość i siła meandrów zmieniają się powoli wzdłuż biegu, żeby nie były jak od linijki.
// Do tego krzywizna koryta: na zewnątrz zakola nurt jest głęboki, a od wewnątrz płycizna (łacha).
using System;
using System.Collections.Generic;
using Osada.Simulation.Core;

namespace Osada.Simulation.Map
{
    internal static class RiverShape
    {
        public const float Step = 4f;               // m między punktami koryta
        const float WavelengthPerWidth = 11f;       // długość meandra w szerokościach rzeki (prosto, wzdłuż doliny)

        // Koryto wijące się w dolinie. valley: łamana doliny (gęsta), halfWidth: połowa szerokości rzeki,
        // sinuosity: największy kąt koryta względem doliny (rad). Na początku i końcu (straightStart/End metrów)
        // meandry łagodnie zanikają, żeby koryto mogło się połączyć z dalszym biegiem.
        public static List<Vec2> Meanders(List<Vec2> valley, float halfWidth, float sinuosity, int s,
                                          float straightStart, float straightEnd)
        {
            var cum = new float[valley.Count];
            for (int i = 1; i < valley.Count; i++)
                cum[i] = cum[i - 1] + Vec2.Distance(valley[i - 1], valley[i]);
            float length = cum[cum.Length - 1];

            // Średni postęp wzdłuż doliny na metr koryta (funkcja Bessela J0 kąta), żeby długość meandra
            // liczona wzdłuż doliny wychodziła ok. 11 szerokości.
            float j0 = 0;
            for (int k = 0; k < 64; k++)
                j0 += MathF.Cos(sinuosity * MathF.Sin(k / 64f * MathF.PI * 2));
            j0 /= 64;
            float channelWavelength = WavelengthPerWidth * 2 * halfWidth / MathF.Max(j0, 0.3f);

            var points = new List<Vec2>();
            float a = 0, c = 0, sigma = 0;
            float phase = Noise.Value(s * 0.37f, 1.3f, s) * MathF.PI * 2;
            while (a < length)
            {
                float env = 1;
                if (straightStart > 0)
                    env *= Noise.SmoothStep(0, straightStart, a);
                if (straightEnd > 0)
                    env *= Noise.SmoothStep(length, length - straightEnd, a);

                PointOnLine(valley, cum, a, out Vec2 p, out Vec2 dir);
                points.Add(p + new Vec2(-dir.Y, dir.X) * c);

                float wavelength = channelWavelength * (0.55f + 0.9f * Noise.Fbm(sigma / (channelWavelength * 2.5f), 0.37f, s + 3, 2));
                phase += MathF.PI * 2 * Step / wavelength;
                // Siła meandrów zmienia się wzdłuż biegu: są prawie proste odcinki i odcinki z dużymi pętlami.
                float strength = Noise.SmoothStep(0.3f, 0.7f, Noise.Fbm(sigma / (channelWavelength * 3.5f), 5.1f, s + 5, 3));
                float omega = sinuosity * (0.25f + 1.05f * strength) * env;
                // Pętle prawdziwych rzek są skośne i spłaszczone (krzywa Kinoshity): dokładamy trzecią harmoniczną,
                // a jej skos powoli zmienia się wzdłuż biegu.
                float skew = (Noise.Fbm(sigma / (channelWavelength * 5), 8.3f, s + 9, 2) - 0.5f) * 0.25f;
                float o3 = omega * omega * omega;
                // Lekkie ściąganie do osi doliny, żeby koryto nie odpłynęło na bok.
                float pull = Math.Clamp(c / (0.8f * channelWavelength), -0.5f, 0.5f);
                float angle = omega * MathF.Sin(phase) + o3 * (skew * MathF.Cos(3 * phase) - 0.04f * MathF.Sin(3 * phase));
                angle = Math.Clamp(angle - pull, -1.5f, 1.5f);
                a += MathF.Cos(angle) * Step;
                c += MathF.Sin(angle) * Step;
                sigma += Step;
            }
            PointOnLine(valley, cum, length, out Vec2 end, out Vec2 endDir);
            points.Add(end + new Vec2(-endDir.Y, endDir.X) * c);
            return points;
        }

        // Czy koryto (szerokość do halfWidth) dotyka samo siebie: dwa punkty daleko od siebie wzdłuż biegu,
        // a blisko na mapie (bliżej niż dwie szerokości koryta i kilkanaście metrów brzegu między nimi).
        // Zwykłe ostre zakole tego nie spełnia: tam punkty blisko na mapie są też blisko wzdłuż biegu.
        public static bool TouchesItself(List<Vec2> points, float halfWidth)
        {
            float touch = 2 * halfWidth + 15f;
            int skip = (int)MathF.Ceiling(2.2f * touch / Step);
            for (int i = 0; i < points.Count; i += 2)
                for (int j = i + skip; j < points.Count; j += 2)
                {
                    float dx = points[j].X - points[i].X, dz = points[j].Y - points[i].Y;
                    if (dx * dx + dz * dz < touch * touch)
                        return true;
                }
            return false;
        }

        // Punkt i kierunek łamanej w odległości a od jej początku.
        static void PointOnLine(List<Vec2> line, float[] cum, float a, out Vec2 point, out Vec2 dir)
        {
            int lo = 0, hi = cum.Length - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (cum[mid] <= a) lo = mid;
                else hi = mid;
            }
            float seg = cum[hi] - cum[lo];
            float t = seg > 0 ? Math.Clamp((a - cum[lo]) / seg, 0, 1) : 0;
            point = line[lo] + (line[hi] - line[lo]) * t;
            var d = line[hi] - line[lo];
            float len = d.Length;
            dir = len > 0 ? d * (1f / len) : new Vec2(1, 0);
        }

        // Krzywizna koryta w każdym punkcie (1/m, dodatnia: skręt w lewo), wygładzona na kilka punktów.
        public static float[] Curvature(List<Vec2> points)
        {
            int n = points.Count;
            var raw = new float[n];
            for (int i = 1; i < n - 1; i++)
            {
                var d0 = points[i] - points[i - 1];
                var d1 = points[i + 1] - points[i];
                float cross = d0.X * d1.Y - d0.Y * d1.X, dot = d0.X * d1.X + d0.Y * d1.Y;
                float len = (d0.Length + d1.Length) * 0.5f;
                raw[i] = len > 0 ? MathF.Atan2(cross, dot) / len : 0;
            }
            var smooth = new float[n];
            const int w = 4;
            for (int i = 0; i < n; i++)
            {
                float sum = 0;
                int count = 0;
                for (int k = Math.Max(0, i - w); k <= Math.Min(n - 1, i + w); k++)
                {
                    sum += raw[k];
                    count++;
                }
                smooth[i] = sum / count;
            }
            return smooth;
        }

        // Jak głęboko jest w danym miejscu koryta (0 przy brzegu, 1 w nurcie).
        // side: położenie w poprzek koryta (-1 prawy brzeg … 1 lewy), bend: zakole (-1..1, dodatnie: skręt w lewo).
        // W zakolu nurt przesuwa się do zewnętrznego brzegu (tam stromo i głęboko), a od wewnątrz jest łacha.
        public static float CrossProfile(float gentle, float side, float bend)
        {
            float thalweg = -bend * 0.55f;
            bool inner = (side - thalweg) * bend > 0;
            float q = side >= thalweg ? (side - thalweg) / (1 - thalweg) : (thalweg - side) / (1 + thalweg);
            q = Math.Clamp(q, 0, 1);
            float power = 1 + 1.5f * gentle + (inner ? 1.8f * MathF.Abs(bend) : -0.4f * MathF.Abs(bend));
            return MathF.Pow(1 - q, MathF.Max(power, 0.5f));
        }
    }
}

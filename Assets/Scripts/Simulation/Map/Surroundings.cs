// Losowy świat wokół mapy (decyzja gracza: „żeby za granicą też było losowo i jakoś wyglądało”).
// Za brzegiem mapy losujemy osobny układ: kilka pasm górskich i masywów, dodatkowe rzeki,
// które przepływają obok mapy, oraz dalszy, wijący się bieg rzek wypływających z mapy.
//
// Losujemy to z osobnego ziarna (pochodnego od ziarna mapy), więc sama mapa się nie zmienia.
// Wszystko, co dodaje okolica, łagodnie zanika przy granicy mapy, żeby teren na granicy się zgadzał.
using System;
using System.Collections.Generic;
using Osada.Simulation.Core;

namespace Osada.Simulation.Map
{
    // Rzeka jako łamana z szerokością i wysokością lustra w każdym punkcie,
    // pocięta na kawałki z prostokątami granicznymi (szybkie sprawdzanie odległości).
    public sealed class RiverLine
    {
        const int ChunkSize = 12;
        const float SlopeReach = 40f; // m w górę i w dół rzeki, na których uśredniamy spadek

        public readonly List<Vec2> Points;
        public readonly float[] HalfWidths;  // m
        public readonly float[] Levels;      // m, lustro wody
        public readonly float[] Slopes;      // m na m, uśredniony spadek lustra z biegiem rzeki (nigdy ujemny)
        public readonly float MaxHalfWidth;
        readonly List<(float minX, float minZ, float maxX, float maxZ, int from, int to)> chunks =
            new List<(float, float, float, float, int, int)>();

        public RiverLine(List<Vec2> points, float[] halfWidths, float[] levels)
        {
            Points = points;
            HalfWidths = halfWidths;
            Levels = levels;
            Slopes = AverageSlopes(points, levels);
            foreach (float w in halfWidths)
                MaxHalfWidth = MathF.Max(MaxHalfWidth, w);
            for (int start = 0; start < points.Count - 1; start += ChunkSize)
            {
                int end = Math.Min(start + ChunkSize, points.Count - 1);
                float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
                for (int i = start; i <= end; i++)
                {
                    minX = MathF.Min(minX, points[i].X);
                    maxX = MathF.Max(maxX, points[i].X);
                    minZ = MathF.Min(minZ, points[i].Y);
                    maxZ = MathF.Max(maxZ, points[i].Y);
                }
                chunks.Add((minX, minZ, maxX, maxZ, start, end));
            }
        }

        // Spadek w każdym punkcie: różnica lustra SlopeReach metrów wyżej i niżej, podzielona przez drogę wzdłuż rzeki.
        static float[] AverageSlopes(List<Vec2> points, float[] levels)
        {
            int n = points.Count;
            var along = new float[n];
            for (int i = 1; i < n; i++)
            {
                float dx = points[i].X - points[i - 1].X, dy = points[i].Y - points[i - 1].Y;
                along[i] = along[i - 1] + MathF.Sqrt(dx * dx + dy * dy);
            }
            var slopes = new float[n];
            int from = 0, to = 0;
            for (int i = 0; i < n; i++)
            {
                while (along[i] - along[from] > SlopeReach) from++;
                while (to < n - 1 && along[to] - along[i] < SlopeReach) to++;
                float length = along[to] - along[from];
                slopes[i] = length > 0 ? MathF.Max(0, (levels[from] - levels[to]) / length) : 0;
            }
            return slopes;
        }

        public float Sample(float x, float z, float maxDistance, out Vec2 nearest, out Vec2 direction,
                            out float halfWidth, out float level) =>
            Sample(x, z, maxDistance, out nearest, out direction, out halfWidth, out level, out _);

        // Odległość od rzeki (m), najbliższy punkt, kierunek biegu (wektor jednostkowy), szerokość, lustro i spadek w tym miejscu.
        // Dalej niż maxDistance: float.MaxValue.
        public float Sample(float x, float z, float maxDistance, out Vec2 nearest, out Vec2 direction,
                            out float halfWidth, out float level, out float slope)
        {
            float best = maxDistance * maxDistance;
            int bestSeg = -1;
            float bestT = 0;
            nearest = default;
            direction = default;
            foreach (var c in chunks)
            {
                if (x < c.minX - maxDistance || x > c.maxX + maxDistance || z < c.minZ - maxDistance || z > c.maxZ + maxDistance)
                    continue;
                for (int i = c.from; i < c.to; i++)
                {
                    Vec2 a = Points[i], b = Points[i + 1];
                    float vx = b.X - a.X, vy = b.Y - a.Y;
                    float vv = vx * vx + vy * vy;
                    float t = vv > 0 ? ((x - a.X) * vx + (z - a.Y) * vy) / vv : 0;
                    t = t < 0 ? 0 : t > 1 ? 1 : t;
                    float cx = a.X + vx * t, cz = a.Y + vy * t;
                    float d2 = (x - cx) * (x - cx) + (z - cz) * (z - cz);
                    if (d2 < best)
                    {
                        best = d2;
                        bestSeg = i;
                        bestT = t;
                        nearest = new Vec2(cx, cz);
                        direction = vv > 0 ? new Vec2(vx, vy) * (1f / MathF.Sqrt(vv)) : default;
                    }
                }
            }
            if (bestSeg < 0)
            {
                halfWidth = level = slope = 0;
                return float.MaxValue;
            }
            halfWidth = HalfWidths[bestSeg] + (HalfWidths[bestSeg + 1] - HalfWidths[bestSeg]) * bestT;
            level = Levels[bestSeg] + (Levels[bestSeg + 1] - Levels[bestSeg]) * bestT;
            slope = Slopes[bestSeg] + (Slopes[bestSeg + 1] - Slopes[bestSeg]) * bestT;
            return MathF.Sqrt(best);
        }
    }

    public sealed class Surroundings
    {
        // [propozycja Claude] Jak daleko od środka mapy losujemy góry okolicy (w szerokościach mapy).
        const float OuterReach = 2.1f;
        const float RiverExtension = 7000f;   // m, jak daleko za mapę płyną rzeki
        const float RiverStep = 40f;          // m między punktami przedłużenia rzeki
        const float FadeWidth = 0.06f;        // jaka część szerokości mapy służy do łagodnego przejścia na granicy

        Surroundings(MapData map)
        {
            Map = map;
        }

        public MapData Map { get; }
        public readonly List<MountainRange> Ranges = new List<MountainRange>();
        public readonly List<Massif> Massifs = new List<Massif>();
        public readonly List<RiverLine> Rivers = new List<RiverLine>();

        public static Surroundings Create(MapData map)
        {
            var w = new Surroundings(map);
            var r = new MapRandom(Noise.Hash(map.Seed, map.Attempt, 777));
            int s = map.NoiseSeed;

            // Góry okolicy: 6–10 pasm i 4–7 masywów, z dala od mapy.
            int rangeCount = 6 + r.Next(5);
            for (int k = 0; k < rangeCount; k++)
            {
                Vec2 c = RandomOutsidePoint(r);
                float angle = r.NextFloat() * MathF.PI, length = r.Range(0.3f, 0.9f);
                var half = new Vec2(MathF.Cos(angle) * length / 2, MathF.Sin(angle) * length / 2);
                w.Ranges.Add(new MountainRange
                {
                    A = c - half,
                    B = c + half,
                    Width = r.Range(0.08f, 0.16f),
                    Strength = r.Range(0.55f, 1.0f)
                });
            }
            int massifCount = 4 + r.Next(4);
            for (int k = 0; k < massifCount; k++)
            {
                w.Massifs.Add(new Massif
                {
                    Center = RandomOutsidePoint(r),
                    Radius = r.Range(0.07f, 0.15f),
                    Strength = r.Range(0.5f, 0.9f)
                });
            }

            // Każda rzeka okolicy to długa łamana (kilka tysięcy punktów) liczona niezależnie od pozostałych:
            // liczymy je naraz (losowania robimy wcześniej, po kolei, więc wynik jest ten sam co po jednej).
            var jobs = new List<Func<RiverLine>>();

            // Rzeki z mapy płyną dalej, wijąc się (dopływy tylko od strony źródła). Wyżej w biegu lustro jest wyżej,
            // niżej spada dalej, ale łagodniej (rzeka wypływa na równiny).
            float baseLevel = map.WaterLevel;
            for (int k = 0; k < map.Rivers.Count; k++)
            {
                var src = map.Rivers[k];
                var rr = map.Recipe.Rivers[k];
                int kk = k;
                jobs.Add(() =>
                {
                    var pts = new List<Vec2>();
                    var widths = new List<float>();
                    var levels = new List<float>();
                    var before = Continue(src.Points[0], src.Points[0] - src.Points[Math.Min(DirPoints, src.Points.Count - 1)], src.HalfWidths[0], rr.Sinuosity,
                        s + 300 + kk * 11);
                    for (int i = before.Count - 1; i > 0; i--)
                    {
                        float dist = i * RiverShape.Step;
                        pts.Add(before[i]);
                        widths.Add(src.HalfWidths[0] * MathF.Max(0.6f, 1 - dist / 8000f));
                        levels.Add(src.Levels[0] + MathF.Min(UpstreamRise, dist * ContinuationSlope));
                    }
                    pts.AddRange(src.Points);
                    widths.AddRange(src.HalfWidths);
                    levels.AddRange(src.Levels);
                    if (!src.JoinsMainRiver)
                    {
                        int last = src.Points.Count - 1;
                        var after = Continue(src.Points[last], src.Points[last] - src.Points[Math.Max(last - DirPoints, 0)], src.HalfWidths[last],
                            rr.Sinuosity, s + 400 + kk * 11);
                        for (int i = 1; i < after.Count; i++)
                        {
                            float dist = i * RiverShape.Step;
                            pts.Add(after[i]);
                            widths.Add(src.HalfWidths[last] * MathF.Min(1.3f, 1 + dist / 10000f));
                            levels.Add(MathF.Max(baseLevel - DownstreamDrop, src.Levels[last] - dist * ContinuationSlope));
                        }
                    }
                    return new RiverLine(pts, widths.ToArray(), levels.ToArray());
                });
            }

            // 1–3 dodatkowe rzeki, które płyną obok mapy.
            int extra = 1 + r.Next(3);
            for (int k = 0; k < extra; k++)
            {
                float angle = r.NextFloat() * MathF.PI * 2;
                float offset = r.Range(1.15f, 1.8f) * MapData.SizeMeters; // od środka mapy, z dala od jej narożników
                var center = new Vec2(MapData.SizeMeters / 2, MapData.SizeMeters / 2);
                var normal = new Vec2(MathF.Cos(angle), MathF.Sin(angle));
                var dir = new Vec2(-normal.Y, normal.X);
                var mid = center + normal * offset;
                var start = mid - dir * RiverExtension;
                float half = r.Range(6f, 11f);
                float sinuosity = r.Range(0.7f, 1.3f);
                int kk = k;
                jobs.Add(() =>
                {
                    var valley = Meander(start, dir, s + 500 + kk * 13, RiverExtension * 2, startStraight: false);
                    var line = RiverShape.Meanders(valley, half, sinuosity, s + 600 + kk * 13, 0, 0);
                    var widths = new float[line.Count];
                    var levels = new float[line.Count];
                    Array.Fill(widths, half);
                    Array.Fill(levels, baseLevel);
                    return new RiverLine(line, widths, levels);
                });
            }
            var lines = new RiverLine[jobs.Count];
            System.Threading.Tasks.Parallel.For(0, jobs.Count, j => lines[j] = jobs[j]());
            w.Rivers.AddRange(lines);
            return w;
        }

        // Kierunek dalszego biegu liczymy z kilku ostatnich punktów koryta: ostatni odcinek bywa bardzo krótki
        // i ma przypadkowy kierunek, a wtedy rzeka za mapą potrafiła zawrócić na mapę.
        const int DirPoints = 6;
        const float ContinuationSlope = 0.003f; // spadek rzeki za mapą (m na m)
        const float UpstreamRise = 14f;         // o ile najwyżej rośnie lustro w górę rzeki za mapą
        const float DownstreamDrop = 4f;        // o ile najwyżej opada lustro w dół rzeki za mapą

        // Dalszy bieg rzeki od brzegu mapy: dolina z dużymi łukami, a w niej meandrujące koryto.
        static List<Vec2> Continue(Vec2 start, Vec2 dir, float halfWidth, float sinuosity, int s)
        {
            var valley = Meander(start, dir, s);
            return RiverShape.Meanders(valley, halfWidth, sinuosity, s + 7, 300f, 0f);
        }

        // Punkt okolicy (we współrzędnych względnych mapy) w pierścieniu wokół mapy, z dala od jej brzegu.
        static Vec2 RandomOutsidePoint(MapRandom r)
        {
            while (true)
            {
                float u = r.Range(0.5f - OuterReach, 0.5f + OuterReach);
                float v = r.Range(0.5f - OuterReach, 0.5f + OuterReach);
                if (u < -0.3f || u > 1.3f || v < -0.3f || v > 1.3f)
                    return new Vec2(u, v);
            }
        }

        // Wijąca się linia rzeki od punktu start w kierunku dir. Przy starcie (na brzegu mapy) biegnie prosto,
        // żeby zgadzała się z rzeką na mapie, a dalej coraz mocniej meandruje.
        // Rzeka wychodząca z mapy pod ostrym kątem do brzegu łagodnie skręca od mapy, żeby za granicą
        // nie zawróciła na mapę (tam nie ma jej koryta i rzeka urywałaby się przy brzegu).
        static List<Vec2> Meander(Vec2 start, Vec2 dir, int s, float length = RiverExtension, bool startStraight = true)
        {
            var unit = dir * (1f / dir.Length);
            var pts = new List<Vec2>();
            if (!startStraight)
            {
                var normal = new Vec2(-unit.Y, unit.X);
                for (float t = 0; t <= length; t += RiverStep)
                {
                    float off = 220f * (Noise.Fbm(t / 900f, 2.7f, s) * 2 - 1) * 1.6f;
                    pts.Add(start + unit * t + normal * off);
                }
                return pts;
            }

            var outward = OutwardFrom(start);
            var center = start;
            for (float t = 0; t <= length; t += RiverStep)
            {
                // Kierunek doliny: najpierw zgodny z rzeką na mapie, po kilkuset metrach prosto od mapy.
                float turn = Noise.SmoothStep(0, TurnOutMeters, t);
                var heading = unit * (1 - turn) + outward * turn;
                heading = heading * (1f / MathF.Max(heading.Length, 0.0001f));
                var side = new Vec2(-heading.Y, heading.X);
                float amplitude = 220f * Noise.SmoothStep(0, 600, t);
                float off = amplitude * (Noise.Fbm(t / 900f, 2.7f, s) * 2 - 1) * 1.6f;
                pts.Add(center + side * off);
                center += heading * RiverStep;
            }
            return pts;
        }

        const float TurnOutMeters = 500f; // na jakim odcinku dolina rzeki za mapą skręca prosto od mapy

        // Kierunek od mapy w punkcie na jej brzegu (w narożniku po skosie).
        static Vec2 OutwardFrom(Vec2 p)
        {
            float size = MapData.SizeMeters;
            float dx = p.X < size / 2 ? -1 : 1, dz = p.Y < size / 2 ? -1 : 1;
            float toX = MathF.Min(p.X, size - p.X), toZ = MathF.Min(p.Y, size - p.Y);
            // Bliższy brzeg decyduje; przy narożniku (podobne odległości) wychodzimy po skosie.
            float wx = Noise.SmoothStep(60f, -60f, toX - toZ), wz = 1 - wx;
            var o = new Vec2(dx * wx, dz * wz);
            return o * (1f / o.Length);
        }

        // Ile z okolicy wpływa na dany punkt: 0 na mapie i na samej granicy, 1 dalej od niej.
        public static float OutsideFade(float u, float v)
        {
            float du = MathF.Max(0, MathF.Max(-u, u - 1)), dv = MathF.Max(0, MathF.Max(-v, v - 1));
            return Noise.SmoothStep(0, FadeWidth, MathF.Sqrt(du * du + dv * dv));
        }

        // Teren w punkcie poza mapą: wysokość (m), rodzaj, las, lustro wody (m, gdy to rzeka)
        // i odległość od brzegu wody (m, najwyżej Ground.WaterReach). Liczony jak mapa, plus góry i rzeki okolicy.
        public float Describe(float x, float z, out TerrainType type, out byte forest, out float waterSurface,
                              out float waterDistance)
        {
            var map = Map;
            var p = map.Recipe;
            int s = map.NoiseSeed;
            float u = x / MapData.SizeMeters, v = z / MapData.SizeMeters;
            float h = MapGenerator.BaseHeight(p, s, u, v);
            float fade = OutsideFade(u, v);
            if (fade > 0)
                h += fade * MapGenerator.MountainsHeight(Ranges, Massifs, s, u, v, p.RoundedMountains);

            float waterDepth = 0;
            float landFloor = MapGenerator.LandMinN, floorDist = float.MaxValue;
            bool inRiver = false;
            waterSurface = 0;
            waterDistance = Ground.WaterReach;
            foreach (var river in Rivers)
            {
                float reach = river.MaxHalfWidth + MathF.Max(MapGenerator.MaxValleyReachMeters, Ground.WaterReach);
                float d = river.Sample(x, z, reach, out Vec2 nearest, out _, out float halfWidth, out float level);
                if (d == float.MaxValue)
                    continue;
                waterDistance = MathF.Min(waterDistance, MathF.Max(0, d - halfWidth));
                float gentle = MapGenerator.BankGentleness(s, x, z);
                float floor = MapGenerator.ShapeValley(gentle, d, halfWidth, level / MapGenerator.HeightScale, ref h,
                                                       MapGenerator.ValleyRelief(s, x, z));
                if (d < floorDist)
                {
                    floorDist = d;
                    landFloor = floor;
                }
                if (d < halfWidth)
                {
                    float depth = 0.8f * MapGenerator.BankProfile(gentle, d, halfWidth);
                    if (!inRiver || depth > waterDepth)
                    {
                        waterDepth = depth;
                        waterSurface = level;
                    }
                    inRiver = true;
                }
            }

            if (inRiver)
            {
                type = waterDepth > 0.3f ? TerrainType.DeepWater : TerrainType.ShallowWater;
                forest = 0;
                return waterSurface - MapGenerator.RiverDepthMeters(waterDepth);
            }

            type = MapGenerator.ClassifyLand(h, s, u, v, p.RoundedMountains);
            forest = MapGenerator.ForestDensity(p, s, u, v, type, h);
            return MathF.Max(h, landFloor) * MapGenerator.HeightScale;
        }
    }
}

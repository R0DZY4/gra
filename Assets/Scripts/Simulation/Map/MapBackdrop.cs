// Okolica za brzegiem mapy (decyzja gracza: „teren ciągnie się dalej”).
// To niedostępny krajobraz tylko do oglądania: dalsze wzgórza, lasy i góry, a rzeki płyną dalej.
// Nie jest częścią stanu gry i nie trafia do zapisu, bo zawsze da się ją odtworzyć z mapy (z tego samego ziarna).
//
// Okolica to rzadsza siatka wysokości (np. co 8 m), liczona tą samą funkcją co mapa (MapGenerator.BaseHeight),
// więc góry i rzeki przechodzą płynnie przez granicę. Pod samą mapą okolica jest lekko obniżona,
// żeby jej nie przebijała. Na granicy obie wysokości są równe.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Osada.Simulation.Core;

namespace Osada.Simulation.Map
{
    public sealed class MapBackdrop
    {
        const float RiverExtension = 20000f;  // m, o ile rzeki płyną dalej poza mapę
        const float HiddenDrop = 0.5f;        // m, obniżenie okolicy pod dokładniejszym terenem

        MapBackdrop(int samples, float spacing, float origin)
        {
            Samples = samples;
            Spacing = spacing;
            Origin = origin;
            Heights = new float[samples * samples];
            Types = new TerrainType[samples * samples];
            Forest = new byte[samples * samples];
        }

        public int Samples { get; }      // punktów na bok (2^n + 1, jak wymaga teren Unity)
        public float Spacing { get; }    // m między punktami
        public float Origin { get; }     // pozycja X i Z pierwszego punktu (w metrach, mapa zaczyna się w 0)
        public float Extent => Spacing * (Samples - 1);
        public float MaxHeight { get; private set; }

        public readonly float[] Heights;
        public readonly TerrainType[] Types;
        public readonly byte[] Forest;
        public readonly List<TreeData> Trees = new List<TreeData>();

        // Buduje okolicę o boku extent metrów, wyśrodkowaną na mapie.
        // inner to dokładniejsza okolica, którą ta przykrywa od spodu (albo null, gdy pod spodem jest tylko mapa).
        public static MapBackdrop Build(MapData map, float extent, int samples, MapBackdrop inner = null)
        {
            float spacing = extent / (samples - 1);
            var b = new MapBackdrop(samples, spacing, MapData.SizeMeters / 2 - extent / 2);
            var rivers = ExtendedRivers(map);

            // Obszar zakryty przez dokładniejszy teren: sama mapa albo bliższa okolica.
            float innerMin = inner?.Origin ?? 0, innerMax = inner != null ? inner.Origin + inner.Extent : MapData.SizeMeters;

            Parallel.For(0, samples, iz =>
            {
                for (int ix = 0; ix < samples; ix++)
                {
                    float x = b.Origin + ix * spacing, z = b.Origin + iz * spacing;
                    int i = iz * samples + ix;
                    bool onBorder = OnSquareBorder(x, z, innerMin, innerMax);
                    bool inside = !onBorder && x > innerMin && x < innerMax && z > innerMin && z < innerMax;

                    if (inside)
                    {
                        // Ukryte pod dokładniejszym terenem: bierzemy najniższy punkt w pobliżu i jeszcze obniżamy.
                        b.Heights[i] = LowestNearby(map, inner, x, z, spacing) - HiddenDrop;
                    }
                    else if (onBorder)
                    {
                        b.Heights[i] = inner != null ? inner.HeightAt(x, z) : map.HeightAt(x, z);
                        Describe(map, rivers, x, z, out b.Types[i], out b.Forest[i]);
                    }
                    else
                    {
                        b.Heights[i] = Describe(map, rivers, x, z, out b.Types[i], out b.Forest[i]);
                    }
                }
            });

            float max = 0;
            foreach (float h in b.Heights)
                max = MathF.Max(max, h);
            b.MaxHeight = max;
            return b;
        }

        // Dodaje drzewa w pasie okolicy o szerokości band metrów wokół mapy.
        public void PlaceTrees(MapData map, float band)
        {
            var r = new MapRandom(Noise.Hash(map.Seed, map.Attempt, 5151));
            const int block = 4;
            float min = Math.Max(Origin, -band), max = Math.Min(Origin + Extent, MapData.SizeMeters + band);
            for (float bz = min; bz < max; bz += block)
            for (float bx = min; bx < max; bx += block)
            {
                float x = bx + r.NextFloat() * block, z = bz + r.NextFloat() * block;
                float chance = r.NextFloat(), size = r.Range(0.8f, 1.3f);
                if (x >= 0 && z >= 0 && x < MapData.SizeMeters && z < MapData.SizeMeters)
                    continue; // na mapie drzewa ma już sama mapa

                int i = NearestIndex(x, z);
                byte f = Forest[i];
                if (f == 0 || chance > (f == 2 ? 0.7f : 0.25f))
                    continue;
                var t = Types[i];
                if (t == TerrainType.Peak || t == TerrainType.DeepWater || t == TerrainType.ShallowWater)
                    continue;
                Trees.Add(new TreeData { X = x, Z = z, Size = size });
            }
        }

        public float HeightAt(float x, float z)
        {
            float fx = (x - Origin) / Spacing, fz = (z - Origin) / Spacing;
            int x0 = Math.Clamp((int)MathF.Floor(fx), 0, Samples - 2), z0 = Math.Clamp((int)MathF.Floor(fz), 0, Samples - 2);
            float tx = Math.Clamp(fx - x0, 0, 1), tz = Math.Clamp(fz - z0, 0, 1);
            float h00 = Heights[z0 * Samples + x0], h10 = Heights[z0 * Samples + x0 + 1];
            float h01 = Heights[(z0 + 1) * Samples + x0], h11 = Heights[(z0 + 1) * Samples + x0 + 1];
            float a = h00 + (h10 - h00) * tx, c = h01 + (h11 - h01) * tx;
            return a + (c - a) * tz;
        }

        int NearestIndex(float x, float z)
        {
            int ix = Math.Clamp((int)MathF.Round((x - Origin) / Spacing), 0, Samples - 1);
            int iz = Math.Clamp((int)MathF.Round((z - Origin) / Spacing), 0, Samples - 1);
            return iz * Samples + ix;
        }

        // Wysokość (m), rodzaj terenu i las w punkcie poza mapą, liczone jak na mapie (bez potoków i bagien).
        static float Describe(MapData map, List<(List<Vec2> points, float halfWidth)> rivers, float x, float z,
                              out TerrainType type, out byte forest)
        {
            float u = x / MapData.SizeMeters, v = z / MapData.SizeMeters;
            float h = MapGenerator.BaseHeight(map.Recipe, map.NoiseSeed, u, v);

            float waterDepth = 0;
            float landFloor = MapGenerator.LandMinN;
            bool inRiver = false;
            foreach (var (points, halfWidth) in rivers)
            {
                float d = DistanceToPolyline(points, x, z, out Vec2 nearest);
                if (d > halfWidth + MapGenerator.MaxValleyReachMeters)
                    continue;
                float gentle = MapGenerator.BankGentleness(map.NoiseSeed, nearest.X, nearest.Y);
                MapGenerator.ShapeValley(gentle, d, halfWidth, ref h, ref landFloor);
                if (d < halfWidth)
                {
                    inRiver = true;
                    waterDepth = MathF.Max(waterDepth, 0.8f * MapGenerator.BankProfile(gentle, d, halfWidth));
                }
            }

            if (inRiver)
            {
                type = waterDepth > 0.3f ? TerrainType.DeepWater : TerrainType.ShallowWater;
                forest = 0;
                return map.WaterLevel - MapGenerator.RiverDepthMeters(waterDepth);
            }

            type = MapGenerator.ClassifyLand(h);
            forest = MapGenerator.ForestDensity(map.Recipe, map.NoiseSeed, u, v, type, h);
            return MathF.Max(h, landFloor) * MapGenerator.HeightScale;
        }

        // Rzeki z mapy, przedłużone prosto poza brzegi (dopływy tylko od strony źródła).
        static List<(List<Vec2>, float)> ExtendedRivers(MapData map)
        {
            var result = new List<(List<Vec2>, float)>();
            for (int k = 0; k < map.Rivers.Count; k++)
            {
                var src = map.Rivers[k].Points;
                var pts = new List<Vec2>(src.Count + 2);
                var startDir = src[0] - src[1];
                pts.Add(src[0] + startDir * (RiverExtension / startDir.Length));
                pts.AddRange(src);
                if (!map.Rivers[k].JoinsMainRiver)
                {
                    var endDir = src[src.Count - 1] - src[src.Count - 2];
                    pts.Add(src[src.Count - 1] + endDir * (RiverExtension / endDir.Length));
                }
                result.Add((pts, map.Recipe.Rivers[k].HalfWidthMeters));
            }
            return result;
        }

        static float DistanceToPolyline(List<Vec2> pts, float x, float z, out Vec2 nearest)
        {
            float best = float.MaxValue;
            nearest = pts[0];
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                Vec2 a = pts[i], b = pts[i + 1];
                float vx = b.X - a.X, vy = b.Y - a.Y;
                float t = ((x - a.X) * vx + (z - a.Y) * vy) / (vx * vx + vy * vy);
                t = t < 0 ? 0 : t > 1 ? 1 : t;
                float cx = a.X + vx * t, cz = a.Y + vy * t;
                float dx = x - cx, dz = z - cz;
                float d2 = dx * dx + dz * dz;
                if (d2 < best)
                {
                    best = d2;
                    nearest = new Vec2(cx, cz);
                }
            }
            return MathF.Sqrt(best);
        }

        static bool OnSquareBorder(float x, float z, float min, float max)
        {
            const float eps = 0.01f;
            bool withinX = x >= min - eps && x <= max + eps, withinZ = z >= min - eps && z <= max + eps;
            return (withinZ && (MathF.Abs(x - min) < eps || MathF.Abs(x - max) < eps))
                || (withinX && (MathF.Abs(z - min) < eps || MathF.Abs(z - max) < eps));
        }

        static float LowestNearby(MapData map, MapBackdrop inner, float x, float z, float radius)
        {
            float lowest = float.MaxValue;
            if (inner != null)
            {
                for (float dz = -radius; dz <= radius; dz += inner.Spacing)
                for (float dx = -radius; dx <= radius; dx += inner.Spacing)
                    lowest = MathF.Min(lowest, inner.HeightAt(x + dx, z + dz));
            }
            else
            {
                int x0 = Math.Max(0, (int)(x - radius)), x1 = Math.Min(MapData.Resolution - 1, (int)(x + radius));
                int z0 = Math.Max(0, (int)(z - radius)), z1 = Math.Min(MapData.Resolution - 1, (int)(z + radius));
                for (int cz = z0; cz <= z1; cz++)
                for (int cx = x0; cx <= x1; cx++)
                    lowest = MathF.Min(lowest, map.Heights[MapData.Index(cx, cz)]);
            }
            return lowest;
        }
    }
}

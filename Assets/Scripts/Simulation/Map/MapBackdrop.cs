// Okolica za brzegiem mapy jako siatka wysokości do narysowania (decyzja gracza: „teren ciągnie się dalej”).
// To niedostępny krajobraz tylko do oglądania. Nie jest częścią stanu gry i nie trafia do zapisu,
// bo zawsze da się ją odtworzyć z mapy (z tego samego ziarna).
//
// Okolica to rzadsza siatka wysokości (np. co 8 m). Teren w każdym punkcie opisuje Surroundings
// (ta sama funkcja co mapa plus losowe góry i rzeki okolicy). Pod samą mapą okolica jest lekko obniżona,
// żeby jej nie przebijała. Na granicy obie wysokości są równe.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Osada.Simulation.Map
{
    public sealed class MapBackdrop
    {
        const float HiddenDrop = 0.5f; // m, obniżenie okolicy pod dokładniejszym terenem

        MapBackdrop(int samples, float spacing, float origin)
        {
            Samples = samples;
            Spacing = spacing;
            Origin = origin;
            Heights = new float[samples * samples];
            Types = new TerrainType[samples * samples];
            Forest = new byte[samples * samples];
            Ground = new GroundKind[samples * samples];
            WaterSurface = new float[samples * samples];
        }

        public int Samples { get; }      // punktów na bok (2^n + 1, jak wymaga teren Unity)
        public float Spacing { get; }    // m między punktami
        public float Origin { get; }     // pozycja X i Z pierwszego punktu (w metrach, mapa zaczyna się w 0)
        public float Extent => Spacing * (Samples - 1);
        public float MaxHeight { get; private set; }

        public readonly float[] Heights;
        public readonly TerrainType[] Types;
        public readonly byte[] Forest;
        public readonly GroundKind[] Ground;
        public readonly float[] WaterSurface;   // m, lustro wody tam, gdzie jest rzeka
        public readonly List<TreeData> Trees = new List<TreeData>();

        // Czy punkt siatki leży pod dokładniejszym terenem (mapą albo bliższą okolicą) i jest niewidoczny.
        public bool IsHidden(int ix, int iz) => hidden[iz * Samples + ix];
        bool[] hidden;

        // Buduje okolicę o boku extent metrów, wyśrodkowaną na mapie.
        // inner to dokładniejsza okolica, którą ta przykrywa od spodu (albo null, gdy pod spodem jest tylko mapa).
        public static MapBackdrop Build(Surroundings world, float extent, int samples, MapBackdrop inner = null)
        {
            var map = world.Map;
            float spacing = extent / (samples - 1);
            var b = new MapBackdrop(samples, spacing, MapData.SizeMeters / 2 - extent / 2);
            b.hidden = new bool[samples * samples];

            // Obszar zakryty przez dokładniejszy teren: sama mapa albo bliższa okolica.
            float innerMin = inner?.Origin ?? 0, innerMax = inner != null ? inner.Origin + inner.Extent : MapData.SizeMeters;
            var water = new float[samples * samples];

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
                        b.hidden[i] = true;
                    }
                    else if (onBorder)
                    {
                        b.Heights[i] = inner != null ? inner.HeightAt(x, z) : map.HeightAt(x, z);
                        world.Describe(x, z, out b.Types[i], out b.Forest[i], out b.WaterSurface[i], out water[i]);
                    }
                    else
                    {
                        b.Heights[i] = world.Describe(x, z, out b.Types[i], out b.Forest[i], out b.WaterSurface[i],
                            out water[i]);
                    }
                }
            });

            // Rodzaj ziemi (jak na mapie) i las przycięty do ziemi, na której rośnie.
            int s = map.NoiseSeed;
            Parallel.For(0, samples, iz =>
            {
                for (int ix = 0; ix < samples; ix++)
                {
                    int i = iz * samples + ix;
                    if (b.hidden[i])
                        continue;
                    float x = b.Origin + ix * spacing, z = b.Origin + iz * spacing;
                    float slope = b.Slope(ix, iz);
                    var g = Osada.Simulation.Map.Ground.Classify(s, x, z, b.Types[i], b.Heights[i], slope, water[i],
                                                                    map.Recipe.RoundedMountains);
                    b.Ground[i] = g;
                    b.Forest[i] = Osada.Simulation.Map.Ground.LimitForest(g, b.Forest[i], s, x, z);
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
                if (f == 0 || chance > (f == 2 ? 0.45f : 0.17f))   // [decyzja gracza 2026-12-13] rzadziej, jak las na mapie
                    continue;
                var t = Types[i];
                if (t == TerrainType.Peak || t == TerrainType.DeepWater || t == TerrainType.ShallowWater)
                    continue;
                var kind = MapGenerator.ChooseTreeKind(map.NoiseSeed, x, z, HeightAt(x, z), t, Ground[i]);
                Trees.Add(new TreeData { X = x, Z = z, Size = size, Kind = kind });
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

        // Nachylenie terenu (m na m) w punkcie siatki.
        public float Slope(int ix, int iz)
        {
            int x0 = Math.Max(0, ix - 1), x1 = Math.Min(Samples - 1, ix + 1);
            int z0 = Math.Max(0, iz - 1), z1 = Math.Min(Samples - 1, iz + 1);
            float dx = (Heights[iz * Samples + x1] - Heights[iz * Samples + x0]) / ((x1 - x0) * Spacing);
            float dz = (Heights[z1 * Samples + ix] - Heights[z0 * Samples + ix]) / ((z1 - z0) * Spacing);
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        int NearestIndex(float x, float z)
        {
            int ix = Math.Clamp((int)MathF.Round((x - Origin) / Spacing), 0, Samples - 1);
            int iz = Math.Clamp((int)MathF.Round((z - Origin) / Spacing), 0, Samples - 1);
            return iz * Samples + ix;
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

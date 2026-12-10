// Głazy i skałki (decyzja gracza): pojedyncze kamienie na łąkach, większe głazy w lesie, skałki wystające ze wzgórz.
// Na razie to tylko wygląd: nie zmieniają kosztów ruchu. Później mogą przeszkadzać w budowie i dawać kamień.
//
// [propozycja Claude] Ile i gdzie:
//   - kamień: 0,6–1,5 m, na otwartej łące i wzgórzu, rzadko, a w „kamienistych” płatach w małych grupkach,
//   - głaz: 1,2–2,6 m, w lesie, częściej na zboczach,
//   - skałka: grupa 3–7 dużych, kanciastych brył (2–6 m) na wzgórzu, na stromszym zboczu albo przy szczycie.
//   - głaz narzutowy: 2,5–5 m, rzadki, w zwykłym terenie (łąka, wzgórze, las), czasem z 1–2 mniejszymi obok.
// Nie leżą w wodzie, na mokradłach, łachach ani tuż przy brzegu.
using System;

namespace Osada.Simulation.Map
{
    public enum RockKind : byte
    {
        Stone,   // kamień na łące
        Boulder, // głaz w lesie
        Outcrop, // bryła skałki na wzgórzu
        Erratic  // duży głaz narzutowy w zwykłym terenie
    }

    // Jeden kamień. Pozycja w metrach, Size to średnica (m).
    public struct RockData
    {
        public float X, Z, Size;
        public RockKind Kind;
    }

    internal static class Rocks
    {
        const int N = MapData.Resolution;

        public static void Place(MapData map, MapRandom r)
        {
            int s = map.NoiseSeed;
            PlaceStones(map, r, s);
            PlaceBoulders(map, r, s);
            PlaceOutcrops(map, r, s);
            PlaceErratics(map, new MapRandom(Noise.Hash(s, 811, 813)), s);
            PlaceGullyStones(map, new MapRandom(Noise.Hash(s, 821, 823)));
            PlaceTalus(map, new MapRandom(Noise.Hash(s, 831, 833)), s);
        }

        static void PlaceStones(MapData map, MapRandom r, int s)
        {
            const int block = 12;
            for (int bz = 0; bz < N / block; bz++)
            for (int bx = 0; bx < N / block; bx++)
            {
                float x = bx * block + r.NextFloat() * block, z = bz * block + r.NextFloat() * block;
                float chance = r.NextFloat(), size = r.Range(0.6f, 1.5f);
                int i = Cell(x, z);
                var t = map.Types[i];
                if (map.Forest[i] != 0 || (t != TerrainType.Meadow && t != TerrainType.Hill) || !DryLand(map, x, z))
                    continue;
                // Kamieniste płaty (ok. 1/4 łąk) i pojedyncze kamienie gdzie indziej.
                float stony = Noise.Fbm(x / 140f, z / 140f, s + 801, 3);
                float probability = stony > 0.6f ? 0.45f : 0.06f;
                if (t == TerrainType.Hill)
                    probability *= 1.6f;
                if (chance > probability)
                    continue;
                map.Rocks.Add(new RockData { X = x, Z = z, Size = size, Kind = RockKind.Stone });
                // W kamienistym płacie obok leży często jeszcze 1–2 mniejszych.
                if (stony > 0.6f)
                {
                    int more = r.Next(3);
                    for (int k = 0; k < more; k++)
                    {
                        float a = r.NextFloat() * MathF.PI * 2, d = r.Range(0.8f, 2.5f);
                        float sx = x + MathF.Cos(a) * d, sz = z + MathF.Sin(a) * d;
                        if (Inside(sx, sz) && map.Forest[Cell(sx, sz)] == 0 && DryLand(map, sx, sz))
                            map.Rocks.Add(new RockData { X = sx, Z = sz, Size = size * r.Range(0.4f, 0.8f), Kind = RockKind.Stone });
                    }
                }
            }
        }

        static void PlaceBoulders(MapData map, MapRandom r, int s)
        {
            const int block = 14;
            for (int bz = 0; bz < N / block; bz++)
            for (int bx = 0; bx < N / block; bx++)
            {
                float x = bx * block + r.NextFloat() * block, z = bz * block + r.NextFloat() * block;
                float chance = r.NextFloat(), size = r.Range(1.2f, 2.6f);
                int i = Cell(x, z);
                var t = map.Types[i];
                if (map.Forest[i] == 0 || (t != TerrainType.Meadow && t != TerrainType.Hill) || !DryLand(map, x, z))
                    continue;
                float slope = MapGenerator.SlopeAt(map.Heights, Cell1(x), Cell1(z));
                float probability = 0.05f + 0.25f * Math.Clamp(slope / 0.5f, 0f, 1f);
                if (chance > probability)
                    continue;
                map.Rocks.Add(new RockData { X = x, Z = z, Size = size, Kind = RockKind.Boulder });
            }
        }

        static void PlaceOutcrops(MapData map, MapRandom r, int s)
        {
            const int block = 48;
            for (int bz = 0; bz < N / block; bz++)
            for (int bx = 0; bx < N / block; bx++)
            {
                float x = bx * block + r.NextFloat() * block, z = bz * block + r.NextFloat() * block;
                float chance = r.NextFloat();
                int count = 3 + r.Next(5);
                float spread = r.Range(3f, 7f);
                int i = Cell(x, z);
                if (map.Types[i] != TerrainType.Hill || !DryLand(map, x, z))
                    continue;
                // Skałka wystaje tam, gdzie zbocze jest stromsze albo teren wyżej niż okolica (grzbiet, szczyt wzgórza).
                float slope = MapGenerator.SlopeAt(map.Heights, Cell1(x), Cell1(z));
                float above = map.Heights[i] - AverageAround(map, x, z, 30f);
                float rocky = Math.Clamp((slope - 0.12f) / 0.25f, 0f, 1f) + Math.Clamp((above - 0.5f) / 2.5f, 0f, 1f);
                float mask = Noise.Fbm(x / 300f, z / 300f, s + 803, 2);
                if (chance > 0.45f * Math.Min(rocky, 1f) * Noise.SmoothStep(0.4f, 0.6f, mask))
                    continue;
                for (int k = 0; k < count; k++)
                {
                    float a = r.NextFloat() * MathF.PI * 2, d = k == 0 ? 0 : r.Range(0.4f, 1f) * spread;
                    float px = x + MathF.Cos(a) * d, pz = z + MathF.Sin(a) * d;
                    float size = (k == 0 ? r.Range(4f, 6f) : r.Range(2f, 4.5f));
                    if (Inside(px, pz) && DryLand(map, px, pz))
                        map.Rocks.Add(new RockData { X = px, Z = pz, Size = size, Kind = RockKind.Outcrop });
                }
            }
        }

        // [decyzja gracza] Głazy nie tylko w górach: duże głazy narzutowe leżą też w zwykłym terenie.
        // [propozycja Claude] 2,5–5 m, rzadko (średnio jeden na ok. 4 ha lądu), na łąkach, wzgórzach i w lesie,
        // w co trzecim miejscu z 1–2 mniejszymi obok. Osobny los, więc reszta kamieni zostaje bez zmian.
        static void PlaceErratics(MapData map, MapRandom r, int s)
        {
            const int block = 60;
            for (int bz = 0; bz < N / block; bz++)
            for (int bx = 0; bx < N / block; bx++)
            {
                float x = bx * block + r.NextFloat() * block, z = bz * block + r.NextFloat() * block;
                float chance = r.NextFloat(), size = r.Range(2.5f, 5f);
                int companions = r.NextFloat() < 0.35f ? 1 + r.Next(2) : 0;
                int i = Cell(x, z);
                var t = map.Types[i];
                if ((t != TerrainType.Meadow && t != TerrainType.Hill) || !DryLand(map, x, z))
                    continue;
                // Gdzieniegdzie więcej (pola głazów), gdzie indziej prawie wcale.
                float field = Noise.Fbm(x / 400f, z / 400f, s + 805, 2);
                if (chance > 0.06f + 0.3f * Noise.SmoothStep(0.5f, 0.7f, field))
                    continue;
                map.Rocks.Add(new RockData { X = x, Z = z, Size = size, Kind = RockKind.Erratic });
                for (int k = 0; k < companions; k++)
                {
                    float a = r.NextFloat() * MathF.PI * 2, d = size * r.Range(0.9f, 1.6f);
                    float px = x + MathF.Cos(a) * d, pz = z + MathF.Sin(a) * d;
                    if (Inside(px, pz) && DryLand(map, px, pz))
                        map.Rocks.Add(new RockData { X = px, Z = pz, Size = size * r.Range(0.4f, 0.7f), Kind = RockKind.Erratic });
                }
            }
        }

        // [decyzja gracza] Kamienie na dnie jarów. [propozycja Claude] Co ok. 3 m kamień albo głaz (0,5–1,8 m)
        // w suchym korycie albo tuż przy nim; w lesie omszały głaz, poza nim zwykły kamień.
        static void PlaceGullyStones(MapData map, MapRandom r)
        {
            foreach (var g in map.Gullies)
                for (int k = 2; k < g.Bed.Count - 2; k += 3)
                {
                    float chance = r.NextFloat(), size = r.Range(0.5f, 1.8f) * (g.Branch ? 0.7f : 1f);
                    float a = r.NextFloat() * MathF.PI * 2, d = r.Range(0f, 1.6f);
                    float x = g.Bed[k].X + MathF.Cos(a) * d, z = g.Bed[k].Y + MathF.Sin(a) * d;
                    if (chance > 0.4f || !Inside(x, z))
                        continue;
                    int i = Cell(x, z);
                    var t = map.Types[i];
                    if ((t != TerrainType.Meadow && t != TerrainType.Hill) || map.WaterDepth[i] > 0 || map.StillWater[i] > 0)
                        continue;
                    map.Rocks.Add(new RockData { X = x, Z = z, Size = size, Kind = map.Forest[i] != 0 ? RockKind.Boulder : RockKind.Stone });
                }
        }

        // [decyzja gracza] Rumowisko u stóp skalnych ścian, kamienie na halach i wyraźne bloki skały zamiast rozmazanych
        // plam. [propozycja Claude]
        //   - Na piargu (rumowisku) co ok. 3 m z szansą ok. 1/4 kamień albo głaz 0,4–2,4 m (większe rzadziej).
        //   - Na hali z rzadka kamienie i głazy wystające z trawy, w skupiskach (średnio jeden na ok. 1000 m²).
        //   - Na gołej skale (urwiska, ściany przełomów) kanciaste bloki 2,5–6 m, które dają ścianie ostre krawędzie i cień.
        static void PlaceTalus(MapData map, MapRandom r, int s)
        {
            const int block = 3;
            for (int bz = 0; bz < N / block; bz++)
            for (int bx = 0; bx < N / block; bx++)
            {
                float x = bx * block + r.NextFloat() * block, z = bz * block + r.NextFloat() * block;
                float chance = r.NextFloat(), size = 0.4f + 2f * MathF.Pow(r.NextFloat(), 2.2f);
                int i = Cell(x, z);
                var g = map.Ground[i];
                bool talus = g == GroundKind.Scree && map.GorgeAt(x, z) > 0.05f;
                bool alpine = g == GroundKind.AlpineMeadow
                              && Noise.Fbm(x / 70f, z / 70f, s + 831, 2) > 0.55f;
                if (!(talus ? chance < 0.25f : alpine && chance < 0.03f) || !Wet0(map, i))
                    continue;
                map.Rocks.Add(new RockData { X = x, Z = z, Size = alpine ? size * 0.8f : size,
                                             Kind = map.Forest[i] != 0 ? RockKind.Boulder : RockKind.Stone });
            }
            const int big = 10;
            for (int bz = 0; bz < N / big; bz++)
            for (int bx = 0; bx < N / big; bx++)
            {
                float x = bx * big + r.NextFloat() * big, z = bz * big + r.NextFloat() * big;
                float chance = r.NextFloat(), size = r.Range(2.5f, 6f);
                int i = Cell(x, z);
                if (map.Ground[i] != GroundKind.Rock || chance > 0.3f || !Wet0(map, i) || map.Types[i] == TerrainType.Peak)
                    continue;
                // Tylko na niższych skałach (przełomy, skały w Beskidach); wysokie Tatry mają swoje urwiska z terenu.
                if (!map.Recipe.RoundedMountains && map.GorgeAt(x, z) < 0.05f)
                    continue;
                map.Rocks.Add(new RockData { X = x, Z = z, Size = size, Kind = RockKind.Outcrop });
            }
        }

        static bool Wet0(MapData map, int i) =>
            map.WaterDepth[i] <= 0 && map.StillWater[i] <= 0 && !MapGenerator.IsWater(map.Types[i]) && map.Types[i] != TerrainType.Peak;

        static float AverageAround(MapData map, float x, float z, float radius)
        {
            float sum = 0;
            int count = 0;
            for (int k = 0; k < 8; k++)
            {
                float a = k * MathF.PI / 4;
                float px = x + MathF.Cos(a) * radius, pz = z + MathF.Sin(a) * radius;
                if (!Inside(px, pz))
                    continue;
                sum += map.Heights[Cell(px, pz)];
                count++;
            }
            return count > 0 ? sum / count : map.Heights[Cell(x, z)];
        }

        // Sucho w promieniu ok. 3 m: bez rzeki, wody stojącej, mokradeł, łach i dna; i nie w górach (tam jest skała).
        static bool DryLand(MapData map, float x, float z)
        {
            int cx = Cell1(x), cz = Cell1(z);
            for (int dz = -3; dz <= 3; dz += 3)
            for (int dx = -3; dx <= 3; dx += 3)
            {
                int px = Math.Clamp(cx + dx, 0, N - 1), pz = Math.Clamp(cz + dz, 0, N - 1);
                int i = MapData.Index(px, pz);
                var t = map.Types[i];
                if (t == TerrainType.DeepWater || t == TerrainType.ShallowWater || t == TerrainType.Peak || t == TerrainType.Mountain
                    || map.WaterDepth[i] > 0 || map.StillWater[i] > 0 || map.Wetland[i] != WetlandKind.None
                    || map.Ground[i] == GroundKind.Gravel || map.Ground[i] == GroundKind.RiverBed)
                    return false;
            }
            return true;
        }

        static bool Inside(float x, float z) => x >= 0 && z >= 0 && x < N && z < N;
        static int Cell1(float v) => Math.Clamp((int)v, 0, N - 1);
        static int Cell(float x, float z) => MapData.Index(Cell1(x), Cell1(z));
    }
}

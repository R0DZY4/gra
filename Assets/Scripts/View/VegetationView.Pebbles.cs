// Drobne kamyki (decyzja gracza: kamienie mniejsze i większe także w zwykłym terenie, nie tylko w górach).
// Tylko wygląd, jak trawa i krzaki: nie ma ich w symulacji (większe kamienie i głazy są w Rocks.cs).
// [decyzja gracza: rzadko] [liczby: propozycja Claude] 0,25–0,8 m (na żwirze 0,15–0,45 m), w grupkach po 1–3:
//   - na zwykłej łące bardzo rzadko, w lesie jeszcze rzadziej,
//   - częściej w kamienistych płatach łąk (te same co dla kamieni w Rocks.cs), na suchych łachach żwiru nad rzeką
//     i na piargach, ale też bez gęstego dywanu,
//   - trochę więcej na stromych zboczach (ziemia się osypuje),
//   - nic w wodzie, na mokradłach, na skale i w śniegu.
// Widać je tylko z bliska (do ok. 110 m).
using Osada.Simulation.Map;
using UnityEngine;

namespace Osada.View
{
    public sealed partial class VegetationView
    {
        public void AddPebbles(MapData map)
        {
            var light = RockSpecies(pebbleModels, rockLods, "Pebble", PebbleColor, MossColor, PebbleLods, 1);
            var dark = RockSpecies(pebbleModels, rockLods, "PebbleDark", PebbleDarkColor, MossColor, PebbleLods, 1);
            var random = new System.Random(map.Seed + 331);
            int n = MapData.Resolution, s = map.NoiseSeed;
            const float block = 2f;
            for (float bz = 0; bz < MapData.SizeMeters; bz += block)
            for (float bx = 0; bx < MapData.SizeMeters; bx += block)
            {
                float x = bx + (float)random.NextDouble() * block, z = bz + (float)random.NextDouble() * block;
                float chance = (float)random.NextDouble();
                int cx = Mathf.Min((int)x, n - 1), cz = Mathf.Min((int)z, n - 1);
                int i = MapData.Index(cx, cz);
                var t = map.Types[i];
                var g = map.Ground[i];
                if (t == TerrainType.DeepWater || (t == TerrainType.ShallowWater && g != GroundKind.Gravel) || map.WaterDepth[i] > 0
                    || map.StillWater[i] > 0 || map.Wetland[i] != WetlandKind.None
                    || g == GroundKind.Rock || g == GroundKind.Snow || g == GroundKind.RiverBed || g == GroundKind.WetMeadow)
                    continue;
                float probability;
                if (g == GroundKind.Gravel)
                    probability = 0.15f;            // łacha żwiru
                else if (g == GroundKind.Scree)
                    probability = 0.12f;            // piarg
                else
                {
                    // Kamieniste płaty łąk: ten sam szum co w Rocks.cs.
                    float stony = Noise.Fbm(x / 140f, z / 140f, s + 801, 3);
                    probability = stony > 0.6f ? 0.1f : stony > 0.52f ? 0.025f : 0.004f;
                    if (map.Forest[i] != 0)
                        probability *= 0.5f;
                    if (t == TerrainType.Hill || t == TerrainType.Mountain)
                        probability *= 1.5f;
                    probability *= 1f + 1f * Mathf.Clamp01((Slope(map, cx, cz) - 0.3f) / 0.5f);
                }
                if (chance > probability)
                    continue;
                int group = 1 + random.Next(3);
                bool gravel = g == GroundKind.Gravel || g == GroundKind.Scree;
                for (int k = 0; k < group; k++)
                {
                    float a = (float)random.NextDouble() * Mathf.PI * 2, d = k == 0 ? 0 : 0.2f + (float)random.NextDouble() * 0.6f;
                    float px = x + Mathf.Cos(a) * d, pz = z + Mathf.Sin(a) * d;
                    // Najczęściej drobne, czasem większy kamień; na żwirze i piargu drobniejsze.
                    float size = Mathf.Lerp(gravel ? 0.15f : 0.25f, gravel ? 0.45f : 0.8f, Mathf.Pow((float)random.NextDouble(), 2f));
                    var scale = new Vector3(size, size * (0.45f + (float)random.NextDouble() * 0.35f), size * (0.7f + (float)random.NextDouble() * 0.4f));
                    var rotation = Quaternion.Euler((float)random.NextDouble() * 16f - 8f, (float)random.NextDouble() * 360f, (float)random.NextDouble() * 16f - 8f);
                    var position = new Vector3(px, map.HeightAt(px, pz) - scale.y * 0.15f, pz);
                    bool bright = random.NextDouble() < 0.6;
                    if (!InSpring(map, px, pz, size))
                        AddApart(bright ? light : dark, pebblesAround, position, Matrix4x4.TRS(position, rotation, scale), size, PebbleApart);
                }
            }
            Finish(light);
            Finish(dark);
        }
    }
}

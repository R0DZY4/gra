// Dekoracje przy wodzie (decyzja gracza: wodospad naturalniej, z kamyczkami i dekoracjami; brody jak prawdziwe).
// Tylko wygląd. Wodospady: VegetationView.Falls.cs.
// W brodzie: kamienie i otoczaki wystające z płytkiej wody (0,3–1 m), gęściej w środku brodu.
using Osada.Simulation.Map;
using UnityEngine;

namespace Osada.View
{
    public sealed partial class VegetationView
    {
        static readonly Color WetStoneColor = new Color32(84, 82, 76, 255);     // mokry kamień w wodzie
        static readonly Color MossyStoneColor = new Color32(86, 98, 70, 255);   // omszały kamień w wilgoci wodospadu

        public void AddWaterside(MapData map)
        {
            fernLods ??= new[] { Own(BuildFern(0)), Own(BuildFern(1)) };
            var wet = RockSpecies(wetModels, rockLods, "WetStone", WetStoneColor, MossyStoneColor, BoulderLods);
            var pebbles = RockSpecies(wetModels, rockLods, "WetPebble", PebbleDarkColor, MossyStoneColor, PebbleLods, 1);
            var ferns = new Layer(fernLods, new[] { NewMaterial("FallFern", FernColor, 1f, FernSway, StemFlutter) }, LowPlantLods);
            var random = new System.Random(map.Seed + 337);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Quaternion Spin(float tilt) => Quaternion.Euler(R(-tilt, tilt), R(0f, 360f), R(-tilt, tilt));
            // [decyzja gracza: bez kamieni w powietrzu] Kamień stoi na najniższym punkcie gruntu pod sobą
            // (środek i cztery punkty na obwodzie), więc na zboczu, progu czy dnie nigdy nie wisi.
            float Floor(float x, float z, float r) => Mathf.Min(map.HeightAt(x, z), Mathf.Min(
                Mathf.Min(map.HeightAt(x + r, z), map.HeightAt(x - r, z)), Mathf.Min(map.HeightAt(x, z + r), map.HeightAt(x, z - r))));

            AddFalls(map, wet, pebbles, ferns);

            // Brody: kamienie i otoczaki wystające z płytkiej wody.
            var fords = FordField.Build(map);
            const float block = 1.6f;
            int n = MapData.Resolution;
            for (float bz = 0; bz < MapData.SizeMeters; bz += block)
            for (float bx = 0; bx < MapData.SizeMeters; bx += block)
            {
                float ford = FordField.At(fords, bx, bz);
                if (ford < 0.2f)
                    continue;
                float x = bx + R(0f, block), z = bz + R(0f, block), chance = R(0f, 1f);
                int i = MapData.Index(Mathf.Min((int)x, n - 1), Mathf.Min((int)z, n - 1));
                float depth = map.WaterDepth[i];
                if (depth > 0 && depth <= 0.45f && chance < 0.7f * ford)
                {
                    // Drobne otoczaki na dnie brodu (decyzja gracza: więcej kamyków), widać je przez jasną, płytką wodę.
                    float ps = R(0.2f, 0.5f);   // na płyciźnie: wierzch kamyka tuż nad wodą albo tuż pod nią
                    var pp = new Vector3(x + R(-0.6f, 0.6f), 0, z + R(-0.6f, 0.6f));
                    pp.y = Floor(pp.x, pp.z, ps * 0.4f) - ps * 0.1f;
                    AddApart(pebbles, pebblesAround, pp, Matrix4x4.TRS(pp, Spin(10f), new Vector3(ps, ps * R(0.45f, 0.7f), ps * R(0.75f, 1.1f))), ps, PebbleApart);
                }
                if (depth <= 0 || depth > 1.1f || chance > 0.6f * ford)
                    continue;
                float size = Mathf.Lerp(0.3f, 1f, Mathf.Pow(R(0f, 1f), 1.5f));
                var scale = new Vector3(size, size * R(0.45f, 0.75f), size * R(0.75f, 1.1f));
                float surface = map.Heights[i] + depth;
                // Wierzch kamienia 2–15 cm nad wodą (o niego rozbija się nurt), ale nie wyżej, niż sięga dno.
                // Leży na dnie (najniżej pod sobą); za głęboko, żeby wystawał, to go nie ma.
                float bed = Floor(x, z, size * 0.4f);
                if (bed + scale.y * 0.8f < surface)
                    continue;
                var p = new Vector3(x, bed - scale.y * 0.15f, z);
                AddApart(wet, rocksAround, p, Matrix4x4.TRS(p, Spin(8f), scale), size, StoneApart);
            }

            // [decyzja gracza] Przełom: w korycie leżą głazy (1–2,6 m), wierzchem 0,2–0,6 m nad wodą; woda opływa je
            // z pianą (piana przy brzegu w shaderze), a nurt jest tu szybszy (WaterView). Na rumowisku paprocie.
            const float gorgeBlock = 5f;
            for (float bz = 0; bz < MapData.SizeMeters; bz += gorgeBlock)
            for (float bx = 0; bx < MapData.SizeMeters; bx += gorgeBlock)
            {
                float gorge = map.GorgeAt(bx, bz);
                if (gorge < 0.2f)
                    continue;
                float x = bx + R(0f, gorgeBlock), z = bz + R(0f, gorgeBlock), chance = R(0f, 1f);
                int i = MapData.Index(Mathf.Min((int)x, n - 1), Mathf.Min((int)z, n - 1));
                float depth = map.WaterDepth[i];
                if (depth > 0.15f && depth < 1.6f && chance < 0.14f * gorge)
                {
                    float size = R(1f, 2.6f);
                    var scale = new Vector3(size, size * R(0.55f, 0.8f), size * R(0.75f, 1.1f));
                    float top = map.Heights[i] + depth + R(0.2f, 0.6f);
                    float bed = Floor(x, z, size * 0.4f);
                    if (bed + scale.y * 0.8f < top - 0.4f)
                        continue;
                    var p = new Vector3(x, bed - scale.y * 0.15f, z);
                    AddApart(wet, rocksAround, p, Matrix4x4.TRS(p, Spin(10f), scale), size, StoneApart);
                }
                else if (depth <= 0 && map.Ground[i] == GroundKind.Scree && chance < 0.35f)
                {
                    var p = new Vector3(x, map.HeightAt(x, z) - 0.05f, z);
                    float size = R(0.8f, 1.3f);
                    AddOnSlope(ferns, map, p, R(0f, 360f), new Vector3(1.9f, 1.3f, 1.9f) * size, 1.9f);
                }
            }

            Finish(wet);
            Finish(pebbles);
            Finish(ferns);
        }
    }
}

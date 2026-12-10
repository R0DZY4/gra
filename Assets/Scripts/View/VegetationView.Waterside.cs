// Dekoracje przy wodzie (decyzja gracza: wodospad naturalniej, z kamyczkami i dekoracjami; brody jak prawdziwe).
// Tylko wygląd. [propozycja Claude] Przy wodospadzie:
//   - po obu stronach progu kilka dużych, kanciastych bloków skały (2–4,5 m), z tej samej skały co góry mapy,
//   - na samej krawędzi progu 2–4 kamienie, o które rozbija się woda,
//   - w kotle i niżej w nurcie mokre głazy wystające z wody (0,8–2,2 m),
//   - na brzegach kotła drobne kamienie i paprocie w wilgoci od mgiełki.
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
            var blocks = new Layer(outcropLods, new[] { null, NewMaterial("FallBlock", OutcropColorOf(map.Recipe.Bedrock) * 0.85f, 1f) }, OutcropLods);
            var wet = new Layer(rockLods, new[] { null, NewMaterial("WetStone", WetStoneColor, 1f) }, BoulderLods);
            var mossy = new Layer(rockLods, new[] { null, NewMaterial("MossyStone", MossyStoneColor, 1f) }, BoulderLods);
            var pebbles = new Layer(rockLods, new[] { null, NewMaterial("WetPebble", PebbleDarkColor, 1f) }, PebbleLods);
            var ferns = new Layer(fernLods, new[] { NewMaterial("FallFern", FernColor, 1f) }, LowPlantLods);
            var random = new System.Random(map.Seed + 337);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Quaternion Spin(float tilt) => Quaternion.Euler(R(-tilt, tilt), R(0f, 360f), R(-tilt, tilt));

            foreach (var f in map.Waterfalls)
            {
                var dir = new Vector2(f.DirX, f.DirZ);
                var side = new Vector2(-f.DirZ, f.DirX);
                Vector3 At(float along, float across) =>
                    new Vector3(f.X + dir.x * along + side.x * across, 0, f.Z + dir.y * along + side.y * across);
                bool Dry(Vector3 p)
                {
                    int i = MapData.Index(Mathf.Clamp((int)p.x, 0, MapData.Resolution - 1), Mathf.Clamp((int)p.z, 0, MapData.Resolution - 1));
                    return map.WaterDepth[i] <= 0;
                }

                // Bloki skały po bokach progu.
                for (int s = -1; s <= 1; s += 2)
                {
                    int count = 3 + random.Next(3);
                    for (int k = 0; k < count; k++)
                    {
                        float size = R(2f, 4.5f);
                        var p = At(R(-7f, 8f), s * (f.HalfWidth + R(0.5f, 5f)));
                        p.y = map.HeightAt(p.x, p.z);
                        var scale = new Vector3(size * R(0.8f, 1.1f), size * R(0.6f, 1.1f), size * R(0.7f, 1f));
                        p.y -= scale.y * 0.3f;
                        blocks.Add(p, Matrix4x4.TRS(p, Spin(15f), scale), size);
                    }
                }
                // Kamienie na krawędzi progu, o które rozbija się woda.
                int onLip = 2 + random.Next(3);
                for (int k = 0; k < onLip; k++)
                {
                    float size = R(0.7f, 1.5f);
                    var p = At(R(-3f, -0.5f), R(-0.8f, 0.8f) * f.HalfWidth);
                    var scale = new Vector3(size, size * R(0.5f, 0.8f), size * R(0.8f, 1.1f));
                    p.y = f.Top - scale.y * 0.35f;
                    wet.Add(p, Matrix4x4.TRS(p, Spin(10f), scale), size);
                }
                // Głazy w kotle i niżej w nurcie, częściej przy brzegach.
                int inPool = 8 + random.Next(7);
                for (int k = 0; k < inPool; k++)
                {
                    float size = R(0.8f, 2.2f);
                    float across = (random.NextDouble() < 0.5 ? -1 : 1) * f.HalfWidth * Mathf.Lerp(0.35f, 1.1f, Mathf.Sqrt((float)random.NextDouble()));
                    var p = At(R(7f, 38f), across);
                    float ground = map.HeightAt(p.x, p.z);
                    var scale = new Vector3(size, size * R(0.5f, 0.8f), size * R(0.75f, 1.1f));
                    // Wystaje z wody o ok. 1/3 wysokości; na brzegu leży na ziemi.
                    p.y = Dry(p) ? ground - scale.y * 0.2f : Mathf.Max(ground, f.Bottom - scale.y * 0.6f);
                    (random.NextDouble() < 0.35 && Dry(p) ? mossy : wet).Add(p, Matrix4x4.TRS(p, Spin(12f), scale), size);
                }
                // Drobne kamienie i paprocie na brzegach kotła.
                int small = 40 + random.Next(30);
                for (int k = 0; k < small; k++)
                {
                    var p = At(R(-6f, 36f), (random.NextDouble() < 0.5 ? -1 : 1) * (f.HalfWidth + R(-0.5f, 7f)));
                    if (!Dry(p))
                        continue;
                    float size = R(0.15f, 0.5f);
                    p.y = map.HeightAt(p.x, p.z);
                    var scale = new Vector3(size, size * R(0.45f, 0.8f), size * R(0.7f, 1.1f));
                    p.y -= scale.y * 0.2f;
                    pebbles.Add(p, Matrix4x4.TRS(p, Spin(10f), scale), size);
                }
                int fernCount = 10 + random.Next(12);
                for (int k = 0; k < fernCount; k++)
                {
                    var p = At(R(-14f, 34f), (random.NextDouble() < 0.5 ? -1 : 1) * (f.HalfWidth + R(2f, 11f)));
                    if (!Dry(p))
                        continue;
                    p.y = map.HeightAt(p.x, p.z) - 0.05f;
                    float size = R(0.8f, 1.3f);
                    ferns.Add(p, Matrix4x4.TRS(p, Quaternion.Euler(0, R(0f, 360f), 0), new Vector3(1.9f, 1.3f, 1.9f) * size), 1.9f);
                }
            }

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
                if (depth <= 0 || depth > 1.1f || chance > 0.26f * ford)
                    continue;
                float size = Mathf.Lerp(0.3f, 1f, Mathf.Pow(R(0f, 1f), 1.5f));
                var scale = new Vector3(size, size * R(0.45f, 0.75f), size * R(0.75f, 1.1f));
                float surface = map.Heights[i] + depth;
                // Wierzch kamienia 2–15 cm nad wodą (o niego rozbija się nurt), ale nie wyżej, niż sięga dno.
                var p = new Vector3(x, Mathf.Max(map.Heights[i] - scale.y * 0.3f, surface + R(0.02f, 0.15f) - scale.y), z);
                wet.Add(p, Matrix4x4.TRS(p, Spin(8f), scale), size);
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
                    var p = new Vector3(x, Mathf.Max(map.Heights[i] - scale.y * 0.3f, top - scale.y), z);
                    wet.Add(p, Matrix4x4.TRS(p, Spin(10f), scale), size);
                }
                else if (depth <= 0 && map.Ground[i] == GroundKind.Scree && chance < 0.35f)
                {
                    var p = new Vector3(x, map.HeightAt(x, z) - 0.05f, z);
                    float size = R(0.8f, 1.3f);
                    ferns.Add(p, Matrix4x4.TRS(p, Quaternion.Euler(0, R(0f, 360f), 0), new Vector3(1.9f, 1.3f, 1.9f) * size), 1.9f);
                }
            }

            Finish(blocks);
            Finish(wet);
            Finish(mossy);
            Finish(pebbles);
            Finish(ferns);
        }
    }
}

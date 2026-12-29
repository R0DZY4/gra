// Kamienie, paprocie i żwirowe dno źródeł (decyzja gracza z 2026-12-29). Tylko wygląd. [liczby: propozycja Claude]
//   - leśne: półkole omszałych kamieni od strony zbocza, mniejsze po bokach, paprocie między nimi,
//   - skalne: dwa duże głazy i trzeci za nimi (woda sączy się spod kamieni między nimi), dwa stopnie, dalsze skałki na zboczu,
//     mokre kamienie wokół niecki i kilka paproci,
//   - strumyk: drobne kamyki w korycie i pojedyncze większe kamienie przy brzegu.
using System.Collections.Generic;
using System.Linq;
using Osada.Simulation.Map;
using UnityEngine;

namespace Osada.View
{
    public sealed partial class VegetationView
    {
        static readonly Color SpringBedColor = new Color32(98, 97, 82, 255);   // żwir na dnie, jak płycizny rzeki, tylko mokry
        static readonly float[] SpringBedLods = { 500f };

        // Skałki, z których powstaje szczelina: zwarte, bez luźnych odłamków u podstawy. Pierwsza lewa, druga prawa, trzecia tylna.
        static readonly string[][] CleftRocks =
        {
            new[] { "kk_rock_1_m", "kk_rock_1_l", "kk_rock_1_o" },
            new[] { "q_skala_03", "q_skala_02", "kk_rock_3_n" }
        };

        // Czy tu nie może rosnąć ani leżeć nic z reszty mapy (woda źródła i jej brzeg, jaskinia).
        static bool InSpring(MapData map, float x, float z, float margin) =>
            map.Springs.Count > 0 && Springs.WaterDistance(map, x, z) < margin || map.Caves.Count > 0 && Caves.Covers(map, x, z, margin * 0.5f);

        public void AddSprings(MapData map)
        {
            if (map.Springs.Count == 0)
                return;
            fernLods ??= new[] { Own(BuildFern(0)), Own(BuildFern(1)) };
            var rockColor = OutcropColorOf(map.Recipe.Bedrock);
            var blocks = RockSpecies(Together(OutcropModels(map.Recipe.Bedrock), RockModels("Skala", 0)), outcropLods, "SpringBlock", rockColor * 0.92f, MossColor, OutcropLods);
            var mossy = RockSpecies(Together(RockModels("SkalaMech", 0), RockModels("GlazLesny", 0)), rockLods, "SpringMossy", ForestRockColor, MossColor, BoulderLods);
            var wet = RockSpecies(wetModels, rockLods, "SpringWet", Color.Lerp(rockColor, WetStoneColor, 0.6f), MossyStoneColor, BoulderLods);
            var steps = RockSpecies(Together(RockModels("KamienPaczki", 0), wetModels), rockLods, "SpringStep", Color.Lerp(rockColor, WetStoneColor, 0.45f), MossyStoneColor, OutcropLods);
            var pebbles = RockSpecies(pebbleModels, rockLods, "SpringPebble", PebbleColor * 0.85f, MossyStoneColor, PebbleLods, 1);
            var ferns = new Layer(fernLods, new[] { NewMaterial("SpringFern", FernColor, 1f, FernSway, StemFlutter) }, LowPlantLods);
            var bed = NewMaterial("SpringBed", SpringBedColor, 1f, toned: true);

            foreach (var s in map.Springs)
            {
                AddSpringBed(map, s, bed);
                var random = new System.Random(s.Variant);
                float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
                Quaternion Spin(float tilt) => Quaternion.Euler(R(-tilt, tilt), R(0f, 360f), R(-tilt, tilt));
                // Najniższy punkt widocznej ziemi pod kamieniem: kamień nie wisi w powietrzu.
                float Foot(float x, float z, float r)
                {
                    float low = Springs.SurfaceAt(map, x, z);
                    for (int k = 0; k < 8; k++)
                        low = Mathf.Min(low, Springs.SurfaceAt(map, x + Mathf.Cos(k * Mathf.PI / 4) * r, z + Mathf.Sin(k * Mathf.PI / 4) * r));
                    return low;
                }
                // Kamień o danej szerokości i wysokości nad ziemią, wkopany o sink wysokości.
                void Stone(Species species, float x, float z, float width, float height, float sink, float apart, Dictionary<long, List<(float, float, string)>> around, float tilt = 8f)
                {
                    var scale = new Vector3(width, height / (1 - sink), width * R(0.85f, 1.1f));
                    var at = new Vector3(x, Foot(x, z, width * 0.4f) - scale.y * sink, z);
                    AddApart(species, around, at, Matrix4x4.TRS(at, Spin(tilt), scale), Mathf.Max(width, height), apart);
                }
                void Fern(float x, float z, float size)
                {
                    var at = new Vector3(x, Springs.SurfaceAt(map, x, z) - 0.05f, z);
                    AddOnSlope(ferns, map, at, R(0f, 360f), new Vector3(1.9f, 1.3f, 1.9f) * size, 1.9f);
                }

                if (s.Kind == SpringKind.Forest)
                {
                    int count = 5 + random.Next(2);
                    for (int k = 0; k < count; k++)
                    {
                        // Kąt -90°: środek od strony zbocza. Kamienie od -170° do -10°, w środku największe.
                        float t = (k + R(0.35f, 0.65f)) / count, angle = Mathf.Lerp(-172f, -8f, t) * Mathf.Deg2Rad;
                        float width = 2f * Mathf.Lerp(0.5f, 0.85f, Mathf.Sin(t * Mathf.PI)) * R(0.9f, 1.08f) * s.Size;
                        var p = s.PoolEdge(angle, width * 0.3f);
                        Stone(mossy, p.X, p.Y, width, width * R(0.7f, 0.9f), 0.12f, StoneApart, rocksAround);
                        if (k < count - 1)
                        {
                            var f = s.PoolEdge(Mathf.Lerp(-172f, -8f, (k + 1f) / count) * Mathf.Deg2Rad, R(0.75f, 1.15f));
                            Fern(f.X, f.Y, R(0.5f, 0.72f));
                        }
                    }
                    foreach (float angle in new[] { 8f, 27f, 153f, 172f, 41f })
                    {
                        float width = R(0.35f, 0.65f) * s.Size;
                        var p = s.PoolEdge((angle + R(-6f, 6f)) * Mathf.Deg2Rad, R(0.05f, 0.3f));
                        Stone(mossy, p.X, p.Y, width, width * R(0.5f, 0.7f), 0.2f, StoneApart, rocksAround);
                    }
                    foreach (float angle in new[] { 18f, 48f, 135f, 163f, -5f })
                    {
                        var p = s.PoolEdge((angle + R(-6f, 6f)) * Mathf.Deg2Rad, R(0.6f, 1.2f));
                        Fern(p.X, p.Y, R(0.42f, 0.62f));
                    }
                }
                else
                    AddRockSpring(s, blocks, steps, wet, mossy, random, Fern, Stone);

                // Dno oczka: kilka większych kamyków w wodzie.
                for (int k = 0; k < 16; k++)
                {
                    float a = R(0, Mathf.PI * 2), inside = R(-1.2f, -0.1f), width = R(0.14f, 0.34f);
                    var p = s.PoolEdge(a, inside);
                    Stone(pebbles, p.X, p.Y, width, width * R(0.35f, 0.5f), 0.25f, 1f, pebblesAround);
                }
                // Strumyk: kamyki w korycie i na brzegu, co kilka metrów większy kamień.
                for (int k = 1; k < s.Stream.Count; k++)
                {
                    float t = k / (s.Stream.Count - 1f), half = s.StreamHalfWidths[k];
                    Vector2 a = new Vector2(s.Stream[k - 1].X, s.Stream[k - 1].Y), b = new Vector2(s.Stream[k].X, s.Stream[k].Y);
                    var side = new Vector2(-(b - a).y, (b - a).x).normalized;
                    int small = 2 + random.Next(4);
                    for (int q = 0; q < small; q++)
                    {
                        float width = R(0.1f, 0.3f);
                        var p = Vector2.Lerp(a, b, R(0f, 1f)) + side * ((random.Next(2) * 2 - 1) * (half + R(-0.22f, 0.22f)));
                        Stone(pebbles, p.x, p.y, width, width * R(0.4f, 0.6f), 0.25f, 1f, pebblesAround);
                    }
                    if (t < 0.8f && random.NextDouble() < 0.4)
                    {
                        float width = R(0.32f, 0.62f);
                        var p = b + side * ((random.Next(2) * 2 - 1) * (half + width * 0.4f));
                        Stone(s.Kind == SpringKind.Forest ? mossy : wet, p.x, p.y, width, width * R(0.5f, 0.7f), 0.22f, StoneApart, rocksAround);
                    }
                    if (s.Kind == SpringKind.Forest && t < 0.7f && random.NextDouble() < 0.16)
                    {
                        var p = b + side * ((random.Next(2) * 2 - 1) * (half + R(0.7f, 1.1f)));
                        Fern(p.x, p.y, R(0.4f, 0.6f));
                    }
                }
            }
            foreach (var species in new[] { blocks, mossy, wet, steps, pebbles })
                Finish(species);
            Finish(ferns);
        }

        delegate void PutStone(Species species, float x, float z, float width, float height, float sink, float apart,
                               Dictionary<long, List<(float, float, string)>> around, float tilt = 8f);

        void AddRockSpring(SpringData s, Species blocks, Species steps, Species wet, Species mossy, System.Random random,
                           System.Action<float, float, float> fern, PutStone stone)
        {
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            float yaw = Mathf.Atan2(s.DirX, s.DirZ) * Mathf.Rad2Deg;
            // Wybrany model o podanych wymiarach (m); y liczone od lustra niecki, bottom i top to spód i wierzch.
            void Named(Species species, string name, float across, float along, float width, float depth, float bottom, float top, float turn)
            {
                int v = System.Array.FindIndex(species.Names, n => n == name);
                if (v < 0)
                    v = Mathf.Abs(name.GetHashCode()) % species.Names.Length;
                var size = species.Variants[v].Size;
                var p = s.At(across * s.Size, along * s.Size);
                var at = new Vector3(p.X, s.Level + bottom * s.Size, p.Y);
                var scale = new Vector3(width / size.x, (top - bottom) / size.y, depth / size.z) * s.Size;
                species.Variants[v].Add(at, Matrix4x4.TRS(at, Quaternion.Euler(0, yaw + turn, 0), scale), (top - bottom) * s.Size);
                long key = AroundKey(Mathf.FloorToInt(at.x / AroundCell), Mathf.FloorToInt(at.z / AroundCell));
                if (!rocksAround.TryGetValue(key, out var here))
                    rocksAround.Add(key, here = new List<(float, float, string)>());
                here.Add((at.x, at.z, species.Names[v]));
            }

            var set = CleftRocks.FirstOrDefault(c => blocks.Names.Contains(c[0])) ?? blocks.Names;
            bool swap = (s.Variant & 1) == 1;   // lewy i prawy głaz zamienione
            Named(blocks, set[swap ? 1 : 0], -1.9f, 0f, 3f, 2.7f, -0.6f, 3.1f, R(-20f, 20f));
            Named(blocks, set[swap ? 0 : 1], 1.9f, 0f, 3f, 2.7f, -0.6f, 3.6f, R(-20f, 20f) + 180f);
            Named(blocks, set[2 % set.Length], -0.3f, -1.5f, 3.8f, 3f, -0.6f, 4.3f, R(-25f, 25f));

            // [decyzja gracza z 2026-12-29: bez ciemnej dziury, naturalnie] Woda sączy się spod kamieni zaklinowanych między głazami.
            Named(blocks, "q_skala_05", 0.1f, -0.1f, 1.7f, 1.3f, 1.5f, 2.75f, R(-25f, 25f));
            Named(steps, "q_skala_04", -0.72f, 0.3f, 0.9f, 1.1f, 0f, 2.05f, R(-30f, 30f));
            Named(mossy, "q_skala_mech_07", 0.78f, 0.35f, 1f, 1.1f, 0f, 1.85f, R(-30f, 30f));
            // Stopnie pod strugą (WaterView.RockFall), obstawione mniejszymi kamieniami, żeby nie były równymi schodkami.
            Named(steps, "q_skala_06", 0.08f, 0.8f, 1.5f, 1.7f, -0.4f, 1.36f, 90f + R(-8f, 8f));
            Named(steps, "av_streamrock", -0.1f, 1.8f, 1.5f, 1.2f, -0.45f, 0.64f, R(-15f, 15f));
            Named(mossy, "q_skala_mech_04", -0.95f, 1.35f, 0.9f, 1f, -0.4f, 0.95f, R(0f, 360f));
            Named(steps, "kamien_01_klasyczny", 0.98f, 1.45f, 1f, 0.9f, -0.4f, 0.75f, R(0f, 360f));
            Named(steps, "q_skala_07", -0.95f, 2.2f, 0.7f, 0.65f, -0.4f, 0.42f, R(0f, 360f));
            Named(mossy, "av_rock_mossy", 0.85f, 2.25f, 0.8f, 0.7f, -0.35f, 0.36f, R(0f, 360f));

            // Dalsze skałki: wyżej na zboczu i po bokach, coraz luźniej i niżej.
            (float x, float z, float w, float h)[] far = { (-3.7f, -1f, 2.4f, 2.1f), (3.6f, -0.8f, 2.2f, 1.8f), (1.9f, -3.2f, 2.8f, 3.2f), (-2.8f, -3.6f, 2.4f, 2.4f), (5.2f, -2.4f, 1.6f, 1.1f) };
            int count = 3 + random.Next(3);
            for (int k = 0; k < count; k++)
            {
                var p = s.At((far[k].x + R(-0.4f, 0.4f)) * s.Size, (far[k].z + R(-0.4f, 0.4f)) * s.Size);
                stone(blocks, p.X, p.Y, far[k].w * s.Size, far[k].h * s.Size, 0.15f, 5f, rocksAround, 5f);
            }
            // Mokre kamienie wokół niecki, wylot strumyka (90°) wolny.
            int ring = 8 + random.Next(3);
            for (int k = 0; k < ring; k++)
            {
                float angle = Mathf.Lerp(118f, 422f, (k + R(0.3f, 0.7f)) / ring);
                float width = 2f * R(0.3f, 0.55f) * 0.8f * s.Size;
                var p = s.PoolEdge(angle * Mathf.Deg2Rad, width * R(0.1f, 0.35f));
                float along = ((p.X - s.X) * s.DirX + (p.Y - s.Z) * s.DirZ) / s.Size, across = ((p.Y - s.Z) * s.DirX - (p.X - s.X) * s.DirZ) / s.Size;
                if (along < 2.6f && Mathf.Abs(across) < 0.75f)
                    continue;   // tu wpada struga
                stone(wet, p.X, p.Y, width, width * R(0.5f, 0.75f), 0.2f, StoneApart, rocksAround);
            }
            // Zieleń przy samych głazach, żeby skała wyrastała z trawy.
            foreach (var spot in new[] { new Vector2(-1.75f, 1.65f), new Vector2(1.9f, 1.75f) })
            {
                var p = s.At(spot.x * s.Size, spot.y * s.Size);
                fern(p.X, p.Y, R(0.38f, 0.5f));
            }
            int fernCount = 2 + random.Next(3);
            float[] angles = { 10f, 165f, 140f, 35f };
            for (int k = 0; k < fernCount; k++)
            {
                var p = s.PoolEdge((angles[k] + R(-8f, 8f)) * Mathf.Deg2Rad, R(0.8f, 1.2f));
                fern(p.X, p.Y, R(0.42f, 0.6f));
            }
        }

        // Żwirowe dno: ściany w różnych odcieniach, głębiej ciemniejsze.
        void AddSpringBed(MapData map, SpringData s, Material material)
        {
            var b = new MeshBuilder();
            var origin = new Vector3(s.PoolX, s.Level, s.PoolZ);
            SpringMesh.Triangles(map, s, true, (p, q, r, d) =>
            {
                var at = (p + q + r) / 3f;
                float shade = Hash01(at.x, at.z, 71) - 0.5f;
                b.Tone = new Vector2(shade * 0.5f + Mathf.Clamp(d, -1f, 0f) * 0.12f - (d > 0 ? 0.25f : 0f), (Hash01(at.x, at.z, 72) - 0.5f) * 0.5f);
                b.Triangle(0, p - origin, q - origin, r - origin);
            });
            var layer = new Layer(new[] { Own(b.Build("SpringBed")) }, new[] { material }, SpringBedLods);
            // Zapas na cały strumyk (także niżej niż oczko), żeby dno nie znikało, gdy oczko jest poza kadrem.
            layer.Add(origin + Vector3.down * 20f, Matrix4x4.Translate(origin), 2f * Springs.MaxStream + 20f);
            Finish(layer);
        }
    }
}

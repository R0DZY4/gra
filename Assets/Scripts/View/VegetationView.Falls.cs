// Kamienie i rośliny przy wodospadzie (decyzja gracza 2026-12-29: jak na makietach). Tylko wygląd. [liczby: propozycja Claude]
//   - ciemna, mokra ściana skalna za spadającą wodą,
//   - po bokach progu bloki ułożone schodkami: najwyższy przy krawędzi, najniższe przy wodzie; zasłaniają boki tafli,
//   - na krawędzi głazy, na których woda się rozdziela (WaterView.LipStones), w kotle mokre głazy, więcej przy brzegach,
//   - na brzegach kotła kamyki i paprocie.
// Kaskada ma to samo przy każdym z trzech progów, tylko mniejsze i rzadsze.
using System.Collections.Generic;
using Osada.Simulation.Map;
using UnityEngine;

namespace Osada.View
{
    public sealed partial class VegetationView
    {
        void AddFalls(MapData map, Species wet, Species pebbles, Layer ferns)
        {
            if (map.Waterfalls.Count == 0)
                return;
            var rock = OutcropColorOf(map.Recipe.Bedrock) * 0.85f;
            var blocks = RockSpecies(OutcropModels(map.Recipe.Bedrock), outcropLods, "FallBlock", rock, MossColor, OutcropLods);
            var mossBlocks = wetMossyModels != wetModels ? RockSpecies(wetMossyModels, rockLods, "FallMossBlock", rock, MossColor, OutcropLods) : blocks;
            var wall = NewMaterial("FallWall", rock * 0.42f, 1f);
            foreach (var f in map.Waterfalls)
            {
                var random = new System.Random(map.Seed * 13 + (int)f.X * 5 + (int)f.Z);
                float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
                bool cascade = f.Kind == WaterfallKind.Cascade;
                float unit = cascade ? Mathf.Clamp(Mathf.Max((f.Top - f.Bottom) * 0.62f, f.HalfWidth * 0.5f), 3.2f, 5.2f) : Mathf.Clamp((f.Top - f.Bottom) * 0.52f, 4.4f, 7.4f);

                for (int k = 0; k < f.Steps.Length; k++)
                {
                    var s = f.Steps[k];
                    float height = s.Top - s.Bottom, reach = WaterView.FallReach(height);
                    Vector3 At(float along, float across) =>
                        new Vector3(s.X + s.DirX * along - s.DirZ * across, 0, s.Z + s.DirZ * along + s.DirX * across);

                    var back = Own(BuildFallWall(s, reach, map.Seed + k));
                    var layer = new Layer(new[] { back }, new[] { wall }, new[] { 3000f });
                    var middle = new Vector3(s.X, s.Bottom, s.Z);
                    layer.Add(middle, Matrix4x4.Translate(middle), Mathf.Max(height + 2f, s.Left + s.Right));
                    Finish(layer);

                    // Blok: szerokość width, wierzch na wysokości top, spód w ziemi albo na dnie (nigdy nie wisi).
                    void Block(bool mossy, float along, float across, float width, float top)
                    {
                        var p = At(along, across);
                        float foot = FootHeight(map.HeightAt, p.x, p.z, width * 0.4f) - 0.3f;
                        float tall = Mathf.Max(top - foot, width * 0.7f);
                        // Za wysoki słup: szerszy, żeby skała nie wyglądała na rozciągniętą.
                        width = Mathf.Max(width, tall / 2.4f);
                        var species = mossy ? mossBlocks : blocks;
                        var chosen = PickApart(species, rocksAround, p, StoneApart * 2f);
                        p.y = foot;
                        var scale = new Vector3(width * R(0.9f, 1.1f), tall / Mathf.Max(chosen.Size.y, 0.2f), width * R(0.85f, 1.05f));
                        chosen.Add(p, Matrix4x4.TRS(p, Quaternion.Euler(R(-5f, 5f), R(0f, 360f), R(-5f, 5f)), scale), tall * 1.3f);
                    }

                    for (int side = -1; side <= 1; side += 2)
                    {
                        float edge = side > 0 ? s.Right : s.Left;
                        if (cascade)
                        {
                            Block(false, R(0f, 0.6f), side * (edge + unit * 0.32f), unit * R(0.95f, 1.15f), s.Top + R(1.2f, 2f));
                            Block(true, unit * 0.72f, side * (edge * 1.08f + unit * 0.42f), unit * R(0.75f, 0.95f), s.Bottom + height * 0.5f + 0.7f);
                            Block(random.NextDouble() < 0.5, -unit * 0.6f, side * (edge + unit * R(0.5f, 0.7f)), unit * R(0.65f, 0.85f), s.Top + R(0.8f, 1.5f));
                            continue;
                        }
                        Block(false, R(0.4f, 1f), side * (edge + unit * 0.3f), unit * R(1f, 1.15f), s.Top + R(1.2f, 2.2f));
                        Block(true, 1f + unit * 0.55f, side * (edge * 1.1f + unit * 0.4f), unit * R(0.95f, 1.1f), s.Bottom + height * R(0.5f, 0.6f));
                        Block(false, 1.5f + unit, side * (edge * 1.22f + unit * 0.38f), unit * R(0.8f, 0.95f), s.Bottom + height * R(0.28f, 0.36f));
                        Block(true, 2.2f + unit * 1.5f, side * (edge * 1.36f + unit * 0.25f), unit * R(0.6f, 0.75f), s.Bottom + Mathf.Max(1.2f, height * 0.16f));
                        if (random.NextDouble() < 0.6)
                            Block(true, -unit * 0.55f, side * (edge + unit * 0.75f), unit * R(0.6f, 0.75f), s.Top + R(0.6f, 1.3f));
                        // Dalej w bok jeden, dwa mniejsze, już na ziemi.
                        int far = 1 + random.Next(2);
                        for (int n = 0; n < far; n++)
                        {
                            float along = unit * R(0.2f, 1.3f), across = side * (edge * 1.25f + unit * R(1.4f, 2.2f)), width = unit * R(0.35f, 0.5f);
                            var p = At(along, across);
                            Block(n == 0, along, across, width, map.HeightAt(p.x, p.z) + width * 0.6f);
                        }
                    }

                    // Głazy na krawędzi: stoją na skalnej półce i wystają nad wodę.
                    foreach (var stone in WaterView.LipStones(map, f, k))
                    {
                        var p = At(-0.42f * stone.size, stone.across);
                        p.y = s.Top - 0.9f;
                        var scale = new Vector3(stone.size, 0.9f + stone.size * 0.5f, stone.size * 0.95f);
                        AddApart(wet, rocksAround, p, Matrix4x4.TRS(p, Quaternion.Euler(R(-6f, 6f), R(0f, 360f), R(-6f, 6f)), scale), scale.y, StoneApart);
                    }

                    // Mokre głazy w kotle: stoją na dnie, wierzchem 0,2–0,8 m nad wodą.
                    int wanted = cascade ? 3 + random.Next(2) : 8 + random.Next(3), placed = 0;
                    float length = k + 1 < f.Steps.Length ? Vector2.Distance(new Vector2(s.X, s.Z), new Vector2(f.Steps[k + 1].X, f.Steps[k + 1].Z)) - 1.5f
                        : cascade ? 12f : 2.6f * f.HalfWidth;
                    for (int tries = 0; tries < 300 && placed < wanted; tries++)
                    {
                        float size = cascade ? R(0.8f, 1.9f) : R(1.1f, 3.4f), side = random.NextDouble() < 0.5 ? -1 : 1;
                        float share = Mathf.Lerp(0.4f, cascade ? 1.15f : 1.45f, Mathf.Sqrt((float)random.NextDouble()));
                        var p = At(R(reach + 1.2f + size * 0.5f, length), side * (side > 0 ? s.Right : s.Left) * share);
                        int i = MapData.Index(Mathf.Clamp((int)p.x, 0, MapData.Resolution - 1), Mathf.Clamp((int)p.z, 0, MapData.Resolution - 1));
                        if (map.WaterDepth[i] <= 0)
                            continue;
                        float bed = FootHeight(map.HeightAt, p.x, p.z, size * 0.35f) - 0.1f;
                        float tall = map.Heights[i] + map.WaterDepth[i] + R(0.2f, 0.35f + size * 0.2f) - bed;
                        if (tall > size * 1.7f)
                            continue;   // za głęboko na ten kamień
                        p.y = bed;
                        var scale = new Vector3(size, tall, size * R(0.8f, 1.1f));
                        AddApart(wet, rocksAround, p, Matrix4x4.TRS(p, Quaternion.Euler(R(-8f, 8f), R(0f, 360f), R(-8f, 8f)), scale), tall, StoneApart);
                        placed++;
                    }

                    // Brzegi kotła: kamyki przy wodzie, dalej paprocie.
                    int small = cascade ? 26 : 70, green = cascade ? 9 : 22;
                    float down = cascade ? length + 2f : 2.8f * f.HalfWidth;
                    for (int n = 0; n < small + green; n++)
                    {
                        bool fern = n >= small;
                        float side = random.NextDouble() < 0.5 ? -1 : 1, edge = side > 0 ? s.Right : s.Left;
                        var p = At(R(fern ? -10f : -3f, down), side * (edge + (fern ? R(1.5f, edge * 0.5f + 8f) : R(-0.5f, edge * 0.5f + 3f))));
                        int i = MapData.Index(Mathf.Clamp((int)p.x, 0, MapData.Resolution - 1), Mathf.Clamp((int)p.z, 0, MapData.Resolution - 1));
                        float size = fern ? R(0.8f, 1.3f) : R(0.2f, 0.7f), turn = R(0f, 360f), flat = R(0.5f, 0.8f);
                        if (map.WaterDepth[i] > 0)
                            continue;
                        if (fern)
                        {
                            p.y = map.HeightAt(p.x, p.z) - 0.05f;
                            AddOnSlope(ferns, map, p, turn, new Vector3(1.9f, 1.3f, 1.9f) * size, 1.9f);
                            continue;
                        }
                        p.y = FootHeight(map.HeightAt, p.x, p.z, size * 0.4f) - size * 0.12f;
                        AddApart(pebbles, pebblesAround, p, Matrix4x4.TRS(p, Quaternion.Euler(0, turn, 0), new Vector3(size, size * flat, size * 0.9f)), size, PebbleApart);
                    }
                }
            }
            Finish(blocks);
            if (mossBlocks != blocks)
                Finish(mossBlocks);
        }

        // Skała za wodą: poszarpana, kanciasta ściana od półki pod krawędzią do dna kotła, cofnięta względem tafli.
        // Środek układu: środek progu na wysokości dolnego lustra.
        static Mesh BuildFallWall(WaterfallStep s, float reach, int seed)
        {
            var b = new MeshBuilder();
            var random = new System.Random(seed * 7 + 3);
            float R(float x, float y) => x + (float)random.NextDouble() * (y - x);
            float height = s.Top - s.Bottom, left = -s.Left - 1.5f, right = s.Right + 1.5f;
            int columns = Mathf.Max(3, Mathf.RoundToInt((right - left) / 1.8f)), rows = Mathf.Max(2, Mathf.RoundToInt(height / 1.8f)) + 1;
            var points = new Vector3[columns + 1, rows + 2];
            var down = new Vector3(s.DirX, 0, s.DirZ);
            var side = new Vector3(-s.DirZ, 0, s.DirX);
            for (int c = 0; c <= columns; c++)
            {
                float across = Mathf.Lerp(left, right, c / (float)columns) + (c > 0 && c < columns ? R(-0.5f, 0.5f) : 0);
                // Półka, z której spada woda.
                points[c, 0] = side * across + down * -1f + Vector3.up * (height - 0.55f);
                for (int r = 0; r <= rows; r++)
                {
                    float y = Mathf.Lerp(height - 0.3f, -1.6f, r / (float)rows), t = Mathf.Sqrt(Mathf.Clamp01(1 - y / height));
                    float forward = r == 0 ? -0.05f : reach * t * 0.5f + R(-0.2f, 0.1f);
                    points[c, r + 1] = side * across + down * forward + Vector3.up * y;
                }
            }
            for (int c = 0; c < columns; c++)
            for (int r = 0; r <= rows; r++)
            {
                b.Triangle(0, points[c, r], points[c, r + 1], points[c + 1, r]);
                b.Triangle(0, points[c + 1, r], points[c, r + 1], points[c + 1, r + 1]);
                // Od spodu i z tyłu też, bo materiał rysuje jedną stronę.
                b.Triangle(0, points[c, r], points[c + 1, r], points[c, r + 1]);
                b.Triangle(0, points[c + 1, r], points[c + 1, r + 1], points[c, r + 1]);
            }
            return b.Build("FallWall_0");
        }
    }
}

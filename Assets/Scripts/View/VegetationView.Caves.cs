// Kamienie, paprocie i pnącza jaskiń (decyzja gracza z 2026-12-29: jak na makiecie, ale z modeli kamieni z plików gry).
// Miejsca i wielkości głazów są z makiety (Caves.cs, także te losowane, tym samym losem i w tej samej kolejności);
// bryły to modele z Assets/Resources/Rocks, w kolorze skały gór mapy, część omszała.
using System.Collections.Generic;
using Osada.Simulation.Map;
using UnityEngine;

namespace Osada.View
{
    public sealed partial class VegetationView
    {
        static readonly Color VineColor = new Color32(84, 116, 48, 255);
        static readonly float[] CaveVineLods = { 260f };

        // Ten sam los co na makiecie (generator Lehmera).
        sealed class MockRandom
        {
            long seed;
            public MockRandom(int seed) => this.seed = seed;
            public float Next() => (seed = seed * 16807 % 2147483647) / 2147483647f;
            public void Skip(int count)
            {
                for (int k = 0; k < count; k++)
                    Next();
            }
        }

        static Color CaveRockColor(MapData map) => OutcropColorOf(map.Recipe.Bedrock);
        internal static Color CaveGroundColor(MapData map) => CaveRockColor(map) * 0.95f;

        public void AddCaves(MapData map)
        {
            if (map.Caves.Count == 0)
                return;
            fernLods ??= new[] { Own(BuildFern(0)), Own(BuildFern(1)) };
            var color = CaveRockColor(map);
            var big = RockSpecies(Together(OutcropModels(map.Recipe.Bedrock), RockModels("Skala", 0)), outcropLods, "CaveBlock", color, MossColor, OutcropLods);
            var bigMossy = RockSpecies(Together(RockModels("SkalaMech", 0), RockModels("GlazLesny", 0)), outcropLods, "CaveMossy", color * 0.95f, MossColor, OutcropLods);
            var small = RockSpecies(Together(RockModels("KamienPaczki", 0), RockModels("Skala", 0)), rockLods, "CaveStone", color * 0.97f, MossColor, BoulderLods);
            var ferns = new Layer(fernLods, new[] { NewMaterial("CaveFern", FernColor, 1f, FernSway, StemFlutter) }, LowPlantLods);
            var vines = NewMaterial("CaveVine", VineColor, 1f, toned: true);

            foreach (var c in map.Caves)
            {
                var o = c.Shape;
                bool mountain = c.Kind == CaveKind.Mountain, pit = c.Kind == CaveKind.Sinkhole;
                var r = new MockRandom(mountain ? 2008678405 : o.Seed);
                if (!mountain)
                    r.Skip(9 + 110 * 87);   // rozgrzewka i kolory ziemi
                float yaw = Mathf.Atan2(c.DirX, c.DirZ) * Mathf.Rad2Deg;
                float Ground(float x, float z) => c.Height(map, x, z);

                // Głaz: środek (x, y, z), promień size, wysokość size * flat. y względem Level; null: leży na ziemi.
                void Rock(float x, float z, float size, float flat, bool moss, float? y = null)
                {
                    if (!y.HasValue)
                    {
                        var beside = c.BesideStream(x, z, size * 0.8f);
                        (x, z) = (beside.X, beside.Y);
                    }
                    float turn = r.Next() * 360f, tilt = r.Next(), deep = 0.85f + r.Next() * 0.3f;
                    float middle = y.HasValue ? c.Level + y.Value : Ground(x, z) + size * flat * 0.3f;
                    // Głaz nad tunelem nie wchodzi do środka: zostaje jego wierzch, a spód kończy się nad otworem.
                    float bottom = middle - size * flat, ceiling = c.Level + o.MouthY + o.Ry + 0.2f;
                    if (!pit && !y.HasValue && Mathf.Abs(x) < o.Rx + size && z < o.MouthZ && z + size > o.MouthZ - o.Depth && bottom < ceiling)
                    {
                        float over = middle + size * flat;
                        flat = Mathf.Max((over - ceiling) / (2f * size), 0.3f);
                        middle = over - size * flat;
                    }
                    var p = c.At(x, z);
                    var species = size < 0.6f ? moss ? bigMossy : small : moss ? bigMossy : big;
                    var turned = Quaternion.Euler((tilt - 0.5f) * 24f, yaw + turn, (deep - 1f) * 60f);
                    var scale = new Vector3(2f * size, 2f * size * flat, 2f * size * deep);
                    // Bryła ma podstawę w zerze, a na makiecie liczy się środek.
                    var foot = new Vector3(p.X, middle, p.Y) - turned * Vector3.up * (scale.y * 0.5f);
                    var layer = PickApart(species, rocksAround, foot, size > 1f ? 9f : 5f);
                    // Modele mają różne proporcje (szerokość 1 to dłuższy bok): każdy głaz wypełnia tyle miejsca co na makiecie.
                    scale = new Vector3(scale.x / layer.Size.x, scale.y / layer.Size.y, scale.z / layer.Size.z);
                    layer.Add(foot, Matrix4x4.TRS(foot, turned, scale), 2.8f * size);
                }
                void Fern(float x, float z, float size, float? y = null)
                {
                    r.Skip(mountain ? 1 : 8);
                    if (!y.HasValue)
                    {
                        var beside = c.BesideStream(x, z, size * 0.5f);
                        (x, z) = (beside.X, beside.Y);
                    }
                    var p = c.At(x, z);
                    var at = new Vector3(p.X, (y.HasValue ? c.Level + y.Value : Ground(x, z)) - 0.04f, p.Y);
                    var scale = new Vector3(1.9f, 1.35f, 1.9f) * size;
                    ferns.Add(at, Matrix4x4.TRS(at, Quaternion.Euler(0, yaw + x * 97f, 0), scale), 1.9f);
                }

                bool Blocks(float x, float y, float size)
                {
                    for (int k = 0; k <= 12; k++)
                    {
                        float a = Mathf.PI * k / 12, dx = Mathf.Cos(a) * o.Rx * 0.92f - x, dy = Mathf.Sin(a) * o.Ry * 0.92f - 0.25f - y;
                        // Szczelina (B) jest wąska: tu liczy się cały prostokąt głazu, z rogami.
                        if (o.Mossy ? Mathf.Abs(dx) < size * 0.88f && Mathf.Abs(dy) < size * 1.05f : dx * dx + dy * dy < size * size * 1.2f)
                            return true;
                    }
                    return false;
                }

                if (!pit)
                {
                    r.Skip(13);
                    // Łuk nad otworem: dwa rzędy głazów.
                    for (int row = 0; row < 2; row++)
                    for (int i = 0; i <= o.Arch; i++)
                    {
                        float a = Mathf.PI * i / o.Arch, top = Mathf.Sin(a);
                        float size = o.ArchSize * (0.88f + r.Next() * 0.26f) * (row == 1 ? mountain ? 1.2f : 1.15f : 1f);
                        float z = o.MouthZ + (row == 1 ? -1.9f : 0.05f + top * (mountain ? 0.5f : 0.45f)) + r.Next() * 0.3f;
                        float flat = 1 + r.Next() * 0.15f;
                        r.Next();
                        bool moss = o.Mossy ? r.Next() > 0.25f : top > (mountain ? 0.7f : 0.6f) && r.Next() > 0.5f;
                        float x = Mathf.Cos(a) * (o.Rx + size * 0.86f), y = top * (o.Ry + size * 0.82f) - 0.1f;
                        if (row == 0)
                            z -= top * size * (o.Mossy ? 0.75f : 0.5f);   // górne głazy cofnięte: nawis nie zasłania otworu z góry
                        // Modele są pełniejsze niż bryły makiety: głaz odsuwa się od otworu, aż go nie zasłania.
                        for (int k = 0; k < 60 && Blocks(x, y, size); k++)
                        {
                            x += Mathf.Cos(a) * 0.08f;
                            y += top * 0.08f;
                        }
                        Rock(x, z, size, flat, moss, o.MouthY + y);
                    }
                    if (o.Vines)
                        AddCaveVines(c, r, vines);
                }

                if (mountain)
                {
                    r.Skip(54);
                    foreach (var s in new[] { new CaveSpot(-1.9f, -0.9f, 0.4f), new CaveSpot(2.1f, -0.8f, 0.5f), new CaveSpot(2.9f, -1.4f, 0.6f), new CaveSpot(-2.9f, -1.3f, 0.6f), new CaveSpot(0.7f, 0, 0.22f) })
                        Rock(s.X, s.Z, s.Size, 0.75f, false, o.MouthY + s.Size * 0.2f);
                    // Rumowisko u stóp ściany.
                    for (int i = 0; i < 34; i++)
                    {
                        float x = (r.Next() * 2 - 1) * 11, z = 2 + r.Next() * r.Next() * 7, size = 0.3f + r.Next() * (z < 4.5f ? 1 : 0.4f), z1 = z;
                        while (CaveShape.Height(c.Kind, x, z, true) > 1.1f && z < 9)
                            z += 0.2f;
                        if (z > z1)
                            z += Mathf.Repeat(size * 97.3f, 1) * 3.4f - 0.5f;
                        r.Next();
                        Rock(x, z, size, 0.75f, r.Next() > 0.75f);
                    }
                    Rock(-7.5f, 0.6f, 1.8f, 1.15f, true);
                    Rock(7.4f, 0.8f, 2, 1.15f, false);
                    Rock(-11, 1.6f, 1.6f, 1.15f, false);
                    Rock(11.4f, 1.4f, 1.7f, 1.15f, true);
                    r.Skip(6 + 12 * 4);
                    Fern(-2.4f, -0.3f, 0.7f, o.MouthY);
                    Fern(1.5f, -0.6f, 0.6f, o.MouthY);
                    for (int i = 0; i < 10; i++)
                        Fern((r.Next() * 2 - 1) * 12, 5 + r.Next() * 6, 0.8f);
                    continue;
                }

                for (int i = 0; i < o.Rocks.Length; i++)
                    Rock(o.Rocks[i].X, o.Rocks[i].Z, o.Rocks[i].Size, o.Rocks[i].Flat > 0 ? o.Rocks[i].Flat : 0.8f, o.Mossy || i % 4 == 0);
                foreach (var s in o.Ferns)
                    Fern(s.X, s.Z, s.Size);
                r.Skip(o.Spruces.Length * 3 + o.Leafy.Length * 6);
                if (pit)
                {
                    for (int i = 0; i < 15; i++)
                    {
                        float a = i / 15f * 6.283f + r.Next() * 0.2f, f = CaveShape.PitEdge(a), size = 0.55f + r.Next() * 0.6f, d = (3.55f + r.Next() * 0.25f) * f;
                        float y = Ground(Mathf.Cos(a) * 4.2f * f, Mathf.Sin(a) * 4.2f * f) - c.Level - 0.05f;
                        Rock(Mathf.Cos(a) * d, Mathf.Sin(a) * d, size, 0.75f, r.Next() > 0.45f, y);
                    }
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i / 9f * 6.283f + 0.3f, f = CaveShape.PitEdge(a), size = 0.9f + r.Next() * 0.4f;
                        Rock(Mathf.Cos(a) * 3 * f, Mathf.Sin(a) * 3 * f, size, 0.8f, false, -1.6f - r.Next() * 1.2f);
                    }
                    for (int i = 0; i < 13; i++)
                    {
                        float a = r.Next() * 6.283f, d = 4.3f + r.Next();
                        Fern(Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0.7f + r.Next() * 0.4f);
                    }
                    for (int i = 0; i < 5; i++)
                        Fern(Mathf.Cos(i * 1.3f + 0.5f) * 2.75f, Mathf.Sin(i * 1.3f + 0.5f) * 2.75f, 0.7f, -1);
                }
                // Kępki trawy z makiety pomijamy (gra ma własną trawę), ale zużywają los przed tylnymi głazami.
                for (int i = 0; i < 150; i++)
                {
                    float a = r.Next() * 6.283f, d = Mathf.Sqrt(r.Next()) * 12.3f, x = Mathf.Cos(a) * d, z = o.CenterZ + Mathf.Sin(a) * d;
                    if (!(z < 1.2f || Mathf.Abs(x) < o.Rx + 1 && z < 3))
                        r.Skip(5);
                }
                foreach (var s in o.BackRocks)
                    Rock(s.X, s.Z, s.Size, s.Flat, r.Next() > 0.3f);
                foreach (var s in o.BackFerns)
                    Fern(s.X, s.Z, s.Size);
            }
            foreach (var species in new[] { big, bigMossy, small })
                Finish(species);
            Finish(ferns);
        }

        // Pnącza zwisające z górnej krawędzi otworu.
        void AddCaveVines(CaveData c, MockRandom r, Material material)
        {
            var o = c.Shape;
            var b = new MeshBuilder();
            for (int i = 0; i < 13; i++)
            {
                float t = (i + 0.5f) / 13 * 2 - 1, x = t * o.Rx * 0.86f, y = o.MouthY + Mathf.Sqrt(1 - Mathf.Min(0.95f, t * t * 0.8f)) * o.Ry + 0.35f;
                float length = 0.5f + r.Next() * 0.95f, radius = 0.07f + r.Next() * 0.06f;
                b.Tone = new Vector2(r.Next() > 0.5f ? -0.2f : 0.15f, 0);
                float z = o.MouthZ + 0.95f + r.Next() * 0.2f, lean = (r.Next() * 0.16f - 0.08f) * length;
                Vector3 tip = At(x + lean, y - length, z);
                Vector3 Corner(int k) => At(x + Mathf.Cos(k * Mathf.PI / 2) * radius, y, z + Mathf.Sin(k * Mathf.PI / 2) * radius);
                for (int k = 0; k < 4; k++)
                {
                    b.Triangle(0, Corner(k), Corner(k + 1), tip);
                    b.Triangle(0, Corner(k + 1), Corner(k), tip);
                }
            }
            var origin = new Vector3(c.X, c.Level, c.Z);
            var layer = new Layer(new[] { Own(b.Build("CaveVines")) }, new[] { material }, CaveVineLods);
            layer.Add(origin, Matrix4x4.Translate(origin), 12f);
            Finish(layer);

            Vector3 At(float x, float y, float z)
            {
                var p = c.At(x, z);
                return new Vector3(p.X - c.X, y, p.Y - c.Z);
            }
        }
    }
}

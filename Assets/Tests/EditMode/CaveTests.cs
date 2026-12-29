// Testy jaskiń (Caves.cs): liczba, miejsce, powtarzalność z ziarna i to, że nie zmieniają mapy poza drzewami i kamieniami.
using NUnit.Framework;
using Osada.Simulation.Map;

namespace Osada.Simulation.Tests
{
    public class CaveTests
    {
        [Test]
        public void CavesLieInGoodPlaces([Values(1, 777, 1629, 814164)] int seed)
        {
            var map = MapGenerator.Generate(seed);
            var again = MapGenerator.Generate(seed);
            Assert.That(map.Caves.Count, Is.InRange(0, 3));
            Assert.AreEqual(map.Caves.Count, again.Caves.Count);
            for (int k = 0; k < map.Caves.Count; k++)
            {
                var c = map.Caves[k];
                Assert.AreEqual(c.Kind, again.Caves[k].Kind);
                Assert.AreEqual(c.X, again.Caves[k].X);
                Assert.AreEqual(c.Z, again.Caves[k].Z);
                Assert.AreEqual(c.StreamLevels, again.Caves[k].StreamLevels);
                for (int other = 0; other < k; other++)
                {
                    var o = map.Caves[other];
                    Assert.AreNotEqual(o.Kind, c.Kind, "dwie jaskinie tego samego rodzaju");
                    Assert.GreaterOrEqual((c.X - o.X) * (c.X - o.X) + (c.Z - o.Z) * (c.Z - o.Z), 250f * 250f, "jaskinie za blisko siebie");
                }
                // Cała jaskinia na suchym lądzie.
                float radius = c.Shape.Radius;
                for (float along = -radius; along <= radius; along += 1f)
                for (float across = -radius; across <= radius; across += 1f)
                {
                    var p = c.At(across, along + c.Shape.CenterZ);
                    int i = MapData.Index((int)p.X, (int)p.Y);
                    if (across * across + along * along < radius * radius)
                        Assert.IsTrue(map.WaterDepth[i] <= 0 && map.StillWater[i] <= 0, "jaskinia w wodzie");
                }
                Assert.AreEqual(map.HeightAt(c.MinX, c.MinZ), Caves.SurfaceAt(map, c.MinX, c.MinZ), 0.001f, "skraj nie pasuje do terenu");
                Assert.AreEqual(c.Kind == CaveKind.Water, c.Stream.Count > 0, "strumyk tylko w jaskini z wodą");
            }
        }

        // [decyzja gracza z 2026-12-29] Strumyk zawsze w dół i w korycie, na każdej mapie inny.
        [Test]
        public void CaveStreamsFlowDownAndDiffer()
        {
            var map = MapGenerator.Generate(1629);
            map.Caves.Clear();
            var shapes = new System.Collections.Generic.HashSet<string>();
            int made = 0;
            var sites = Caves.Sites(map, CaveKind.Water, 1.5f);
            for (int t = 0; t < sites.Count && made < 6; t += 400)
            {
                var c = Caves.Create(map, CaveKind.Water, sites[t].x, sites[t].z, sites[t].dirX, sites[t].dirZ);
                if (c == null)
                    continue;
                made++;
                for (int p = 1; p < c.Stream.Count; p++)
                    Assert.Less(c.StreamLevels[p], c.StreamLevels[p - 1], "strumyk płynie pod górę");
                for (int p = 0; p < c.Stream.Count * 9 / 10; p++)
                    Assert.Less(c.Height(map, c.Stream[p].X, c.Stream[p].Y), c.StreamLevels[p], "suche koryto");
                shapes.Add(c.Stream.Count + " " + c.Stream[c.Stream.Count / 2]);
            }
            Assert.GreaterOrEqual(made, 4);
            Assert.AreEqual(made, shapes.Count, "dwa takie same strumyki");
        }

        [Test]
        public void MouthsAreOpen([Values(CaveKind.Cliff, CaveKind.Crevice, CaveKind.Water, CaveKind.Mountain)] CaveKind kind)
        {
            var o = CaveShape.Of(kind);
            for (float z = o.MouthZ - o.Depth + 0.3f; z < o.MouthZ + 1.5f; z += 0.2f)
                Assert.Less(CaveShape.Height(kind, 0, z, true), o.MouthY + 0.4f, "coś zasłania otwór");
            // Szczelina leży w niskim zboczu: nad nią są głazy, a nie skała.
            if (kind != CaveKind.Crevice)
                Assert.Greater(CaveShape.Height(kind, 0, o.MouthZ - o.Depth, false), o.MouthY + 2f, "nad otworem nie ma skały");
        }
    }
}

// Testy generatora mapy: powtarzalność z ziarna i zasady grywalności z sekcji 5.2 dokumentu.
using NUnit.Framework;
using Osada.Simulation.Map;

namespace Osada.Simulation.Tests
{
    public class MapGeneratorTests
    {
        static readonly int[] Seeds = { 1, 777, 99999 };

        [Test]
        public void BackdropMeetsMapAtBorder()
        {
            var map = MapGenerator.Generate(42);
            var near = MapBackdrop.Build(Surroundings.Create(map), 4096f, 513);
            for (float t = 0; t <= MapData.SizeMeters; t += near.Spacing)
            {
                Assert.AreEqual(map.HeightAt(t, 0), near.HeightAt(t, 0), 0.01f);
                Assert.AreEqual(map.HeightAt(0, t), near.HeightAt(0, t), 0.01f);
                Assert.AreEqual(map.HeightAt(MapData.SizeMeters, t), near.HeightAt(MapData.SizeMeters, t), 0.01f);
            }
            // Pod mapą okolica jest schowana niżej niż teren mapy.
            Assert.Less(near.HeightAt(1000, 1000), map.HeightAt(1000, 1000));
        }

        // Bagna i oczka wody leżą nisko i na płaskim, a nie na zboczach gór.
        [Test]
        public void SwampsLieLowAndFlat([ValueSource(nameof(Seeds))] int seed)
        {
            var map = MapGenerator.Generate(seed);
            int swamps = 0;
            for (int i = 0; i < map.Types.Length; i++)
            {
                if (map.Types[i] != TerrainType.Swamp)
                    continue;
                swamps++;
                Assert.Less(map.Heights[i], map.WaterLevel + 27f, "bagno za wysoko");
            }
            Assert.Greater(swamps, 0, "na mapie nie ma żadnego bagna");
        }

        [Test]
        public void SameSeedGivesSameMap()
        {
            var a = MapGenerator.Generate(4321);
            var b = MapGenerator.Generate(4321);
            Assert.AreEqual(a.Attempt, b.Attempt);
            Assert.AreEqual(a.Heights, b.Heights);
            Assert.AreEqual(a.Types, b.Types);
            Assert.AreEqual(a.Trees.Count, b.Trees.Count);
            Assert.AreEqual(a.StartPosition.X, b.StartPosition.X);
            Assert.AreEqual(a.StartPosition.Y, b.StartPosition.Y);
        }

        [Test]
        public void DifferentSeedsGiveDifferentMaps()
        {
            var a = MapGenerator.Generate(1);
            var b = MapGenerator.Generate(2);
            Assert.AreNotEqual(a.Heights, b.Heights);
        }

        [Test]
        public void MapsFollowPlayabilityRules([ValueSource(nameof(Seeds))] int seed)
        {
            var map = MapGenerator.Generate(seed);
            Assert.IsTrue(map.Validation.Passed, map.Validation.FailReason);
            Assert.LessOrEqual(map.Validation.MountainShare, 0.25f);
            Assert.GreaterOrEqual(map.Validation.ReachableShare, 0.85f);
            Assert.That(map.Rivers.Count, Is.InRange(1, 3));
            Assert.Greater(map.Trees.Count, 1000);

            var start = map.StartPosition;
            Assert.AreEqual(TerrainType.Meadow, map.TypeAt(start.X, start.Y));
            Assert.IsTrue(map.Costs.IsPassable((int)start.X, (int)start.Y));
        }

        [Test]
        public void ImpassableTerrainHasZeroCost()
        {
            Assert.AreEqual(MovementCostGrid.Impassable, MovementCostGrid.CostFor(TerrainType.Mountain, 0));
            Assert.AreEqual(MovementCostGrid.Impassable, MovementCostGrid.CostFor(TerrainType.DeepWater, 0));
            Assert.Greater(MovementCostGrid.CostFor(TerrainType.ShallowWater, 0), MovementCostGrid.Normal);
            Assert.Greater(MovementCostGrid.CostFor(TerrainType.Swamp, 0), MovementCostGrid.CostFor(TerrainType.ShallowWater, 0));
        }
    }
}

// Testy generatora mapy: powtarzalność z ziarna i zasady grywalności z sekcji 5.2 dokumentu.
using NUnit.Framework;
using Osada.Simulation.Map;

namespace Osada.Simulation.Tests
{
    public class MapGeneratorTests
    {
        static readonly int[] Seeds = { 1, 42, 777, 2024, 99999 };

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

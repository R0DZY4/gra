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

        // Na lądzie nie ma pionowych ścian (decyzja gracza). Na mapie 475646 dolina rzeki robiła kiedyś
        // ścianę wysoką na 37 m, bo przy meandrach zmieniała nagle szerokość.
        [Test]
        public void NoVerticalWallsOnLand([Values(475646, 777)] int seed)
        {
            var map = MapGenerator.Generate(seed);
            const int n = MapData.Resolution;
            for (int z = 0; z < n - 1; z++)
            for (int x = 0; x < n - 1; x++)
            {
                int i = MapData.Index(x, z);
                var t = map.Types[i];
                if (t != TerrainType.Meadow && t != TerrainType.Hill)
                    continue;
                float step = System.Math.Max(System.Math.Abs(map.Heights[i + 1] - map.Heights[i]),
                                             System.Math.Abs(map.Heights[i + n] - map.Heights[i]));
                Assert.Less(step, 5f, $"uskok w ({x}, {z})");
            }
        }

        // Łęg nadrzeczny (wierzby, olchy) rośnie tylko blisko rzeki.
        [Test]
        public void RiparianTreesGrowNearRivers()
        {
            var map = MapGenerator.Generate(777);
            int riparian = 0;
            foreach (var tree in map.Trees)
            {
                if (tree.Kind != TreeKind.Riparian)
                    continue;
                riparian++;
                bool nearWater = false;
                for (float dz = -64; dz <= 64 && !nearWater; dz += 2)
                for (float dx = -64; dx <= 64 && !nearWater; dx += 2)
                    nearWater = map.TypeAt(tree.X + dx, tree.Z + dz) is TerrainType.DeepWater or TerrainType.ShallowWater;
                Assert.IsTrue(nearWater, $"łęg daleko od wody: ({tree.X}, {tree.Z})");
            }
            Assert.Greater(riparian, 100);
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
        }
    }
}

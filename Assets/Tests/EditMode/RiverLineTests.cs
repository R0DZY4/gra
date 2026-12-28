// Testy spadku rzeki: od niego zależy prędkość nurtu (WaterView).
using System.Collections.Generic;
using NUnit.Framework;
using Osada.Simulation.Core;
using Osada.Simulation.Map;

namespace Osada.Simulation.Tests
{
    public class RiverLineTests
    {
        // Prosta rzeka wzdłuż osi X, punkty co 4 m, lustro z podanego przepisu.
        static RiverLine River(int count, System.Func<float, float> level)
        {
            var points = new List<Vec2>();
            var widths = new float[count];
            var levels = new float[count];
            for (int i = 0; i < count; i++)
            {
                points.Add(new Vec2(i * 4f, 0));
                widths[i] = 8f;
                levels[i] = level(i * 4f);
            }
            return new RiverLine(points, widths, levels);
        }

        [Test]
        public void EvenRiverHasTheSameSlopeEverywhere()
        {
            var river = River(101, x => 20f - x * 0.005f);
            foreach (float slope in river.Slopes)
                Assert.AreEqual(0.005f, slope, 0.0001f);
            river.Sample(202f, 5f, 40f, out _, out _, out _, out _, out float sampled);
            Assert.AreEqual(0.005f, sampled, 0.0001f);
        }

        [Test]
        public void SlopeGrowsSmoothlyBeforeAStep()
        {
            var river = River(101, x => x < 200f ? 20f : 10f); // próg 10 m na 200. metrze
            Assert.AreEqual(0f, river.Slopes[35], 0.0001f);    // 60 m przed progiem: płasko
            Assert.AreEqual(0.125f, river.Slopes[50], 0.001f); // na progu: 10 m na 80 m
            Assert.AreEqual(0f, river.Slopes[65], 0.0001f);
        }

        [Test]
        public void RisingOrSinglePointRiverHasNoSlope()
        {
            foreach (float slope in River(20, x => x * 0.01f).Slopes)
                Assert.AreEqual(0f, slope);
            Assert.AreEqual(0f, River(1, x => 5f).Slopes[0]);
        }
    }
}

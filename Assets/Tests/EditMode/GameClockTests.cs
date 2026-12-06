// Testy zegara gry i prędkości symulacji.
using NUnit.Framework;
using Osada.Simulation.Core;
using Osada.Simulation.Map;

namespace Osada.Simulation.Tests
{
    public class GameClockTests
    {
        static GameSimulation NewSimulation() => new GameSimulation(new MapData(1, 0, new MapRecipe()));

        [Test]
        public void OneSecondAtNormalSpeedIsTenSteps()
        {
            var sim = NewSimulation();
            for (int i = 0; i < 10; i++)
                sim.Advance(0.1001);
            Assert.AreEqual(10, sim.Clock.Tick);
        }

        [Test]
        public void FastSpeedRunsTwiceAsManySteps()
        {
            var sim = NewSimulation();
            sim.SetSpeed(GameSpeed.Fast);
            for (int i = 0; i < 10; i++)
                sim.Advance(0.1001);
            Assert.AreEqual(20, sim.Clock.Tick);
        }

        [Test]
        public void PausedSimulationDoesNotAdvance()
        {
            var sim = NewSimulation();
            sim.SetSpeed(GameSpeed.Paused);
            sim.Advance(5);
            Assert.AreEqual(0, sim.Clock.Tick);
        }

        [Test]
        public void SeasonsFollowEachOther()
        {
            var clock = new GameClock();
            Assert.AreEqual(Season.Spring, clock.Season);
            for (int i = 0; i < GameClock.TicksPerDay * GameClock.DaysPerSeason; i++)
                clock.Step();
            Assert.AreEqual(Season.Summer, clock.Season);
            Assert.AreEqual(0, clock.DayOfSeason);
        }
    }
}

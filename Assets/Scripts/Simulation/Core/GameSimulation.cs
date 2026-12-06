// Cała symulacja gry w jednym miejscu: zegar, mapa i (w kolejnych etapach) osadnicy, budynki, towary.
// Widok (Unity) woła Advance() co klatkę, a symulacja sama decyduje, ile stałych kroków wykonać.
using Osada.Simulation.Map;

namespace Osada.Simulation.Core
{
    // Wartość to mnożnik czasu.
    public enum GameSpeed
    {
        Paused = 0,
        Normal = 1,
        Fast = 2,
        Fastest = 4
    }

    public sealed class GameSimulation
    {
        // Ile kroków najwyżej na jedną klatkę. Chroni przed „zamrożeniem”, gdy komputer nie nadąża.
        const int MaxStepsPerAdvance = 40;

        double accumulatedSeconds;

        public GameSimulation(MapData map)
        {
            Map = map;
        }

        public GameClock Clock { get; } = new GameClock();
        public MapData Map { get; }
        public GameSpeed Speed { get; private set; } = GameSpeed.Normal;

        // Jak daleko jesteśmy między ostatnim a następnym krokiem (0..1). Widok użyje tego do płynnego ruchu.
        public float StepProgress => (float)(accumulatedSeconds / GameClock.TickSeconds);

        // Polecenie: zmień prędkość gry.
        public void SetSpeed(GameSpeed speed) => Speed = speed;

        // Przesuwa symulację o tyle czasu, ile minęło naprawdę, z uwzględnieniem prędkości.
        // Zwraca liczbę wykonanych kroków.
        public int Advance(double realSeconds)
        {
            if (Speed == GameSpeed.Paused)
                return 0;

            accumulatedSeconds += realSeconds * (int)Speed;
            int steps = 0;
            while (accumulatedSeconds >= GameClock.TickSeconds && steps < MaxStepsPerAdvance)
            {
                accumulatedSeconds -= GameClock.TickSeconds;
                Step();
                steps++;
            }

            // Komputer nie nadążył: porzucamy zaległość, zamiast ją nadrabiać w nieskończoność.
            if (steps == MaxStepsPerAdvance && accumulatedSeconds >= GameClock.TickSeconds)
                accumulatedSeconds = 0;

            return steps;
        }

        void Step()
        {
            Clock.Step();
            // Tu w kolejnych etapach: osadnicy, produkcja, pogoda, wzrost drzew.
        }
    }
}

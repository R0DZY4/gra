// Zegar i kalendarz gry. Liczy kroki symulacji i zamienia je na dni, pory roku i lata.
// Jeden krok to 1/10 sekundy czasu gry (sekcja 5.1 dokumentu projektu).
namespace Osada.Simulation.Core
{
    public enum Season
    {
        Spring,
        Summer,
        Autumn,
        Winter
    }

    public sealed class GameClock
    {
        public const int TicksPerSecond = 10;
        public const float TickSeconds = 1f / TicksPerSecond;

        // [propozycja Claude] Długość doby i pory roku. Do strojenia w etapie 4 i 7.
        // [decyzja gracza 2026-12-10] Doba trwa 6 minut przy prędkości ×1 (była 2 minuty), pora roku nadal 6 dni.
        public const int SecondsPerDay = 360;
        public const int DaysPerSeason = 6;

        public const int TicksPerDay = SecondsPerDay * TicksPerSecond;
        public const int DaysPerYear = DaysPerSeason * 4;

        // [propozycja Claude] Gra zaczyna się o 7:00 rano pierwszego dnia (słońce już wzeszło), a nie o północy.
        public const int StartHour = 7;
        const long StartTicks = (long)TicksPerDay * StartHour / 24;

        // Liczba kroków od początku gry. To jedyny stan zegara, resztę się z niego wylicza.
        public long Tick { get; private set; }

        // Kroki od północy pierwszego dnia.
        long Time => Tick + StartTicks;

        // Dzień od początku gry, liczony od 0.
        public int Day => (int)(Time / TicksPerDay);
        public int Year => Day / DaysPerYear;
        public Season Season => (Season)(Day / DaysPerSeason % 4);
        public int DayOfSeason => Day % DaysPerSeason;

        // Która część doby minęła: 0 to północ, 0.5 to południe.
        public float DayFraction => Time % TicksPerDay / (float)TicksPerDay;

        public void Step() => Tick++;
    }
}

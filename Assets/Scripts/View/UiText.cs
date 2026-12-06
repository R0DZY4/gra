// Tabela tekstów interfejsu (sekcja 3 dokumentu: gra po angielsku, wszystkie teksty w jednym miejscu).
// Dodanie polskiego później to przetłumaczenie tej tabeli.
using Osada.Simulation.Core;

namespace Osada.View
{
    public static class UiText
    {
        public const string Paused = "Paused";
        public const string Year = "Year";
        public const string Day = "day";
        public const string Seed = "Map seed";
        public const string GeneratedIn = "generated in";
        public const string MapCheckFailed = "Warning: map failed playability check";
        public const string CostOverlay = "Movement cost overlay (M)";

        public const string Controls =
            "WASD / arrows: move   Q/E or middle mouse: rotate   wheel: zoom   Shift: faster\n" +
            "Space: pause   1/2/3: speed x1/x2/x4   M: movement cost overlay   N: new random map";

        public static string SeasonName(Season season)
        {
            switch (season)
            {
                case Season.Spring: return "Spring";
                case Season.Summer: return "Summer";
                case Season.Autumn: return "Autumn";
                default: return "Winter";
            }
        }
    }
}

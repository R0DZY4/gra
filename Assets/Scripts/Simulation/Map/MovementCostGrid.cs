// Niewidoczna siatka kosztów ruchu (sekcja 5.2 dokumentu). Gracz jej nie widzi i nie wpływa ona
// na stawianie budynków. Służy osadnikom do szukania drogi (etap 3).
// Koszt 10 to zwykły marsz po łące. 20 oznacza dwa razy wolniej. 0 oznacza „nie da się przejść”.
namespace Osada.Simulation.Map
{
    public sealed class MovementCostGrid
    {
        public const byte Impassable = 0;
        public const byte Normal = 10;

        readonly byte[] costs;

        public MovementCostGrid(MapData map)
        {
            costs = new byte[MapData.Resolution * MapData.Resolution];
            for (int i = 0; i < costs.Length; i++)
                costs[i] = CostFor(map.Types[i], map.Forest[i]);
        }

        public int Resolution => MapData.Resolution;

        public byte CostAt(int x, int z) => costs[MapData.Index(x, z)];
        public bool IsPassable(int x, int z) => costs[MapData.Index(x, z)] != Impassable;

        // [propozycja Claude] Liczby do strojenia w etapie 7.
        public static byte CostFor(TerrainType type, byte forest)
        {
            switch (type)
            {
                case TerrainType.Meadow: return forest == 2 ? (byte)13 : Normal;
                case TerrainType.Hill: return forest == 2 ? (byte)15 : (byte)12;
                case TerrainType.Stream: return 15;         // lekkie spowolnienie
                case TerrainType.ShallowWater: return 30;   // bród: trzy razy wolniej
                case TerrainType.Swamp: return 50;          // bardzo wolno
                default: return Impassable;                 // góry, szczyty, głęboka woda
            }
        }
    }
}

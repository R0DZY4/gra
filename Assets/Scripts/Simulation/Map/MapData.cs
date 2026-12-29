// Gotowa mapa: wszystko, co generator ustalił o terenie.
// Mapa to siatka 2048×2048 komórek po 1 m (razem około 2×2 km, decyzja gracza). Komórka (x, z) leży na pozycji
// od x do x+1 metra na osi X i od z do z+1 metra na osi Z (w Unity: X to wschód, Z to północ).
// Ta siatka służy tylko do opisu terenu i szukania ścieżek. Budynki i drogi nie będą do niej przyciągane.
using System;
using System.Collections.Generic;
using Osada.Simulation.Core;

namespace Osada.Simulation.Map
{
    public enum TerrainType : byte
    {
        Meadow,        // łąka
        Hill,          // wzgórze
        Mountain,      // góry, nie do przejścia
        Peak,          // śnieżny szczyt, nie do przejścia
        DeepWater,     // głęboka woda w rzece, potrzebny most
        ShallowWater   // płycizna lub bród, przejście ze spowolnieniem
    }

    public enum TreeKind : byte
    {
        Deciduous, // liściaste: dąb (las liściasty niżej, w dolinach; tam też Beech, Ash, Maple)
        Conifer,   // iglaste (świerk, sosna): wyżej, na zboczach
        Riparian,  // łęg nadrzeczny (wierzba, olcha): wąski pas wzdłuż rzek, na mokrej łące
        Alder,     // ols: gęste olchy na mokradle
        Solitary,  // samotne, rozłożyste drzewo liściaste na łące (Woodland.cs)
        Birch,     // brzoza: białe pnie, na skraju lasu i na wrzosowiskach
        // [decyzja gracza 2026-12-13] Gatunki lasu liściastego (MapGenerator.ChooseBroadleaf); Deciduous to dąb.
        Beech,     // buk: płatami (buczyny) na zboczach wzgórz i nisko w górach
        Ash,       // jesion: w wilgotnych dolinach, przy rzekach i na skraju łęgu
        Maple,     // klon: pojedynczo i w małych grupkach, wymieszany z dębami, także na skraju lasu
        // Uschnięte drzewa (Woodland.PlaceDeadTrees): najwięcej na bagnach, trochę w olsach, pojedyncze przy starorzeczach.
        DeadSnag,     // stojący, nagi pień złamany na różnej wysokości
        DeadBranched, // martwe drzewo z kilkoma gołymi gałęziami
        DeadLog,      // przewrócona kłoda (często w wodzie)
        DeadStump,    // niski pniak
        // Powalone drzewa w lasach i na polanach (Woodland.PlaceFallenTrees): z koroną albo sama kłoda.
        FallenConifer,
        FallenDeciduous,
        FallenLog
    }

    // Jedno drzewo. Pozycja w metrach, Size to mnożnik wielkości (ok. 0.8–1.3).
    public struct TreeData
    {
        public float X, Z, Size;
        public TreeKind Kind;
        // Wysokość względem zwykłej sylwetki (1; mniej: przysadziste, karłowate drzewo w górach). 0 = nie ustalono (1).
        public float Height;
        // Pochylenie pnia w stopniach, jako wektor w poziomie (w którą stronę i jak mocno chyli się korona).
        public float LeanX, LeanZ;
    }

    // Przebieg rzeki jako łamana, w metrach. Przyda się później do stawiania mostów.
    public sealed class RiverPath
    {
        public readonly List<Vec2> Points = new List<Vec2>();
        public readonly List<float> FordPositions = new List<float>(); // 0..1 wzdłuż rzeki
        public readonly List<float> HalfWidths = new List<float>();    // m, połowa szerokości w każdym punkcie
        public readonly List<float> Levels = new List<float>();        // m, wysokość lustra wody w każdym punkcie
        public readonly List<int> FallIndices = new List<int>();        // punkty, w których rzeka spada z progu (wodospad)
        public readonly List<float> FallHeights = new List<float>();    // m, wysokość każdego progu
        public bool JoinsMainRiver;
    }

    // Wodospad (decyzja gracza): tylko wygląd. Rzeka spada z progu skalnego do kotła poniżej.
    // X, Z: środek progu (m), Dir: kierunek nurtu, Top / Bottom: lustro nad i pod progiem (m).
    public struct WaterfallData
    {
        public float X, Z, DirX, DirZ, HalfWidth, Top, Bottom;
        public WaterfallKind Kind;
        public int River, Index;        // rzeka (MapData.Rivers) i punkt jej biegu, w którym jest wodospad
        public WaterfallStep[] Steps;   // progi w dół rzeki: jeden (wysoki próg) albo trzy (kaskada)
    }

    // [decyzja gracza 2026-12-29] Wysoki próg: woda spada naraz. Kaskada: ten sam spadek na trzech progach, jeden za drugim.
    public enum WaterfallKind : byte
    {
        Plunge,
        Cascade
    }

    // Jeden próg: prosta krawędź w poprzek rzeki. X, Z: środek krawędzi (m), Dir: w dół rzeki, Top / Bottom: lustro nad i pod nią.
    // Left / Right: ile metrów wody jest od środka do brzegu (Right w stronę (-DirZ, DirX)).
    public struct WaterfallStep
    {
        public float X, Z, DirX, DirZ, Left, Right, Top, Bottom;
    }

    public sealed class MapData
    {
        public const int Resolution = 2048;
        public const float CellSize = 1f;
        public const float SizeMeters = Resolution * CellSize;

        public MapData(int seed, int attempt, MapRecipe recipe)
        {
            Seed = seed;
            Attempt = attempt;
            Recipe = recipe;
        }

        // Ziarno podane przy nowej grze i numer próby, w której mapa przeszła sprawdzenie grywalności.
        public int Seed { get; }
        public int Attempt { get; }
        public MapRecipe Recipe { get; }

        // Ziarno szumu, z którego powstał kształt terenu. Potrzebne do odtworzenia okolicy za brzegiem mapy.
        public int NoiseSeed { get; internal set; }

        public readonly float[] Heights = new float[Resolution * Resolution];      // wysokość w metrach
        public readonly TerrainType[] Types = new TerrainType[Resolution * Resolution];
        // Głębokość wody w rzekach w metrach. Lustro wody = Heights + WaterDepth.
        public readonly float[] WaterDepth = new float[Resolution * Resolution];
        public readonly byte[] Forest = new byte[Resolution * Resolution];         // 0 brak, 1 skraj lasu, 2 gęsty las
        public readonly GroundKind[] Ground = new GroundKind[Resolution * Resolution]; // rodzaj ziemi (Ground.cs)
        // Mokradła (Wetlands.cs): tylko wygląd, bez wpływu na ruch i budowanie.
        public readonly WetlandKind[] Wetland = new WetlandKind[Resolution * Resolution];
        public readonly float[] StillWater = new float[Resolution * Resolution];  // m wody stojącej; lustro = Heights + StillWater
        public readonly List<WetlandData> Wetlands = new List<WetlandData>();
        public readonly List<TreeData> Trees = new List<TreeData>();
        public readonly List<RockData> Rocks = new List<RockData>(); // kamienie, głazy i skałki (Rocks.cs)
        public readonly List<RiverPath> Rivers = new List<RiverPath>();
        public readonly List<WaterfallData> Waterfalls = new List<WaterfallData>();
        public readonly List<GullyData> Gullies = new List<GullyData>();     // jary na zboczach wzgórz (Gullies.cs)
        public readonly List<SpringData> Springs = new List<SpringData>();   // źródła z czystą wodą (Springs.cs)
        public readonly List<CaveData> Caves = new List<CaveData>();         // jaskinie (Caves.cs)

        // Przełomy rzek na siatce co GorgeCell m (czytać przez GorgeAt / CliffAt): Gorge = jak bardzo to przełom (0..1),
        // Cliff = jak stroma i skalista jest tu ściana (0: łagodny, zalesiony stok; 1: urwisko). Tylko wygląd terenu.
        public const int GorgeCell = 8;
        public static readonly int GorgeCount = Resolution / GorgeCell + 1;
        public readonly float[] Gorge = new float[GorgeCount * GorgeCount];
        public readonly float[] Cliff = new float[GorgeCount * GorgeCount];
        public float GorgeAt(float x, float z) => SampleGorgeGrid(Gorge, x, z);
        public float CliffAt(float x, float z) => SampleGorgeGrid(Cliff, x, z);

        public static float SampleGorgeGrid(float[] field, float x, float z)
        {
            int g = GorgeCount;
            float fx = Math.Clamp(x / GorgeCell, 0, g - 1.001f), fz = Math.Clamp(z / GorgeCell, 0, g - 1.001f);
            int x0 = (int)fx, z0 = (int)fz;
            float tx = fx - x0, tz = fz - z0;
            float a = field[z0 * g + x0] + (field[z0 * g + x0 + 1] - field[z0 * g + x0]) * tx;
            float b = field[(z0 + 1) * g + x0] + (field[(z0 + 1) * g + x0 + 1] - field[(z0 + 1) * g + x0]) * tx;
            return a + (b - a) * tz;
        }

        // Poziom wody w miejscu, gdzie główna rzeka opuszcza mapę (m). Wyżej w biegu lustro rzek jest wyżej
        // (RiverPath.Levels, a w komórkach: Heights + WaterDepth).
        public float WaterLevel { get; internal set; }
        public float MaxHeight { get; internal set; }

        // Miejsce startu osadników (środek łąki przy lesie i wodzie).
        public Vec2 StartPosition { get; internal set; }

        public MovementCostGrid Costs { get; internal set; }
        public MapValidation Validation { get; internal set; }

        public static int Index(int x, int z) => z * Resolution + x;
        public static bool InBounds(int x, int z) => x >= 0 && z >= 0 && x < Resolution && z < Resolution;

        public TerrainType TypeAt(float x, float z) => Types[Index(ClampCell(x), ClampCell(z))];
        public GroundKind GroundAt(float x, float z) => Ground[Index(ClampCell(x), ClampCell(z))];

        // Wysokość terenu w dowolnym punkcie (w metrach), płynnie między środkami komórek.
        public float HeightAt(float x, float z)
        {
            float fx = x / CellSize - 0.5f, fz = z / CellSize - 0.5f;
            int x0 = (int)MathF.Floor(fx), z0 = (int)MathF.Floor(fz);
            float tx = fx - x0, tz = fz - z0;
            float h00 = Heights[Index(Clamp(x0), Clamp(z0))];
            float h10 = Heights[Index(Clamp(x0 + 1), Clamp(z0))];
            float h01 = Heights[Index(Clamp(x0), Clamp(z0 + 1))];
            float h11 = Heights[Index(Clamp(x0 + 1), Clamp(z0 + 1))];
            float a = h00 + (h10 - h00) * tx, b = h01 + (h11 - h01) * tx;
            return a + (b - a) * tz;
        }

        static int Clamp(int c) => c < 0 ? 0 : c >= Resolution ? Resolution - 1 : c;
        static int ClampCell(float meters) => Clamp((int)MathF.Floor(meters / CellSize));
    }
}

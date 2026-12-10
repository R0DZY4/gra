// Rodzaje ziemi (decyzja gracza: zamiast jednej „łąki” sześć rodzajów otwartego terenu, rozpoznawalnych po kolorze).
//
// Rodzaj ziemi wynika z miejsca: wysokości, nachylenia i odległości od wody, plus łagodna losowa plama,
// żeby granice nie były sztywne. Kolejność sprawdzania (jak w szkicu zatwierdzonym przez gracza):
//   piarg (wysoko i stromo) → hala (wysoko i łagodnie) → mokra łąka (blisko rzeki i nisko)
//   → wrzosowisko (bardzo daleko od wody, wyżej, plamami) → sucha murawa (daleko od wody, plamami)
//   → reszta to żyzna łąka.
// W górach dochodzą jeszcze skała (urwiska) i śnieg, a w rzece dno.
// Rodzaj ziemi jest zapisany w symulacji; później posłuży do żyzności, pól, pastwisk i pasiek (na razie bez mechaniki).
using System;

namespace Osada.Simulation.Map
{
    public enum GroundKind : byte
    {
        FertileMeadow, // żyzna łąka
        WetMeadow,     // mokra łąka (pas wzdłuż rzek)
        DryGrassland,  // sucha murawa
        Heath,         // wrzosowisko
        AlpineMeadow,  // hala górska
        Scree,         // piarg
        Rock,          // skała (urwiska w górach)
        Snow,          // śnieg na szczytach
        RiverBed,      // dno rzeki
        Gravel         // żwirowa łacha na zakolu rzeki (sucha)
    }

    public static class Ground
    {
        // [propozycja Claude] Progi dopasowane do wysokości mapy (rzeki ok. 10–18 m, wzgórza od 36 m, góry od 70 m).
        internal const float HighN = 0.47f;            // od tej względnej wysokości teren jest „wysoko” (hala, piarg)
        const float ScreeSlope = 0.55f;       // od tego nachylenia (m na m) wysoko leży piarg
        const float RockSlope = 1.05f;        // od tego w górach goła skała
        const float WetReach = 26f;           // m od wody: pas mokrej łąki (plus do WetExtra)
        const float WetExtra = 34f;
        const float WetMaxN = 0.3f;           // mokra łąka tylko nisko (poniżej wzgórz)
        const float DryFromWater = 210f;      // m od wody: od tej odległości może być sucha murawa
        const float HeathFromWater = 360f;    // m od wody: od tej odległości może być wrzosowisko
        const float HeathMinN = 0.22f;        // wrzosowisko tylko na wyższym terenie

        // Najdalsza odległość od wody, jaka ma jeszcze znaczenie (dalej wszystko jest „bardzo daleko”).
        public const float WaterReach = HeathFromWater + 160f;

        // Rodzaj ziemi w punkcie (x, z w metrach). heightM: wysokość w metrach, slope: nachylenie (m na m),
        // waterDistance: odległość od brzegu wody w metrach (najwyżej WaterReach).
        public static GroundKind Classify(int s, float x, float z, TerrainType type, float heightM, float slope,
                                          float waterDistance, bool rounded)
        {
            if (type == TerrainType.DeepWater || type == TerrainType.ShallowWater)
                return GroundKind.RiverBed;

            float hN = heightM / MapGenerator.HeightScale;
            float wobble = Noise.Fbm(x / 90f, z / 90f, s + 700, 3) - 0.5f;   // łagodna plama na granicach

            // [decyzja gracza] Góry zaokrąglone (jak Beskidy): zbocza porasta las (ziemia jak żyzna łąka, pod lasem),
            // na wierzchołkach hale, mało skał i prawie bez śniegu. Także wysokie wzgórza u ich stóp nie są halą.
            // [progi: propozycja Claude] skała dopiero od nachylenia ok. 1,55; piargów nie ma (strome zbocza też porasta las);
            // śnieg tylko na rzadkich, najwyższych szczytach.
            if (rounded && (type == TerrainType.Mountain || type == TerrainType.Peak || hN + wobble * 0.08f > HighN))
            {
                if (type == TerrainType.Peak && slope < 1.2f && heightM + wobble * 14f > 131f)
                    return GroundKind.Snow;
                if (slope > 1.55f + wobble * 0.3f)
                    return GroundKind.Rock;
                if (hN + wobble * 0.1f > MapGenerator.RoundedMeadowN)
                    return GroundKind.AlpineMeadow;
                return GroundKind.FertileMeadow;
            }

            if (type == TerrainType.Mountain || type == TerrainType.Peak)
            {
                float snowLine = type == TerrainType.Peak ? 80f : 92f;
                if (heightM + wobble * 14f > snowLine && slope < 1.2f)
                    return GroundKind.Snow;
                if (slope > RockSlope + wobble * 0.3f)
                    return GroundKind.Rock;
            }

            // Ściany przełomu (decyzja gracza: skalne): bardzo strome zbocze to goła skała także poniżej gór.
            // Zwykły ląd tak stromy nie bywa (doliny do ok. 0,55, jary do ok. 0,75 m na m).
            if (slope > 1.3f + wobble * 0.3f)
                return GroundKind.Rock;

            if (hN + wobble * 0.08f > HighN || type == TerrainType.Mountain || type == TerrainType.Peak)
                return slope > ScreeSlope + wobble * 0.2f ? GroundKind.Scree : GroundKind.AlpineMeadow;

            float wet = WetReach + WetExtra * Noise.Fbm(x / 50f, z / 50f, s + 710, 2);
            if (waterDistance < wet && hN < WetMaxN)
                return GroundKind.WetMeadow;

            if (waterDistance > HeathFromWater + 120f * wobble && hN > HeathMinN
                && Noise.Fbm(x / 160f, z / 160f, s + 720, 3) > 0.5f)
                return GroundKind.Heath;

            if (waterDistance > DryFromWater + 80f * wobble && Noise.Fbm(x / 130f, z / 130f, s + 730, 3) > 0.53f)
                return GroundKind.DryGrassland;

            return GroundKind.FertileMeadow;
        }

        // Las rośnie na żyznej łące, mokrej łące i suchej murawie (decyzja gracza), a nie na piargu, skale,
        // w śniegu ani na wrzosowisku. Na hali zostają rzadkie drzewa u stóp gór.
        // Na mokrej łące dochodzi łęg nadrzeczny: pasy wierzb i olch wzdłuż rzeki.
        public static byte LimitForest(GroundKind ground, byte forest, int s, float x, float z)
        {
            switch (ground)
            {
                case GroundKind.FertileMeadow:
                case GroundKind.DryGrassland:
                    return forest;
                case GroundKind.WetMeadow:
                {
                    float strip = Noise.Fbm(x / 110f, z / 110f, s + 740, 3);
                    byte riparian = strip > 0.62f ? (byte)2 : strip > 0.54f ? (byte)1 : (byte)0;
                    return Math.Max(forest, riparian);
                }
                case GroundKind.AlpineMeadow:
                    return Math.Min(forest, (byte)1);
                default:
                    return 0;
            }
        }
    }
}

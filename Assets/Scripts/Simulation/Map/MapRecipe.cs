// Przepis na jedną mapę: wylosowany układ gór, rzek i lasów.
// Najpierw losujemy przepis (gdzie co ma być), a potem MapGenerator buduje z niego teren.
// Pozycje gór i rzek są względne: 0..1 to od jednego brzegu mapy do drugiego.
using System;
using System.Collections.Generic;
using Osada.Simulation.Core;

namespace Osada.Simulation.Map
{
    // Pasmo górskie w środku mapy: odcinek od A do B z pogórzem dookoła.
    public sealed class MountainRange
    {
        public Vec2 A, B;
        public float Width;     // względna szerokość rdzenia pasma
        public float Strength;  // jak wysokie są góry
        internal object Shape;  // kształt grani liczony raz przy pierwszym użyciu (MapGenerator.RangeShape)
    }

    // Pojedynczy masyw górski: okrągła grupa gór.
    public sealed class Massif
    {
        public Vec2 Center;
        public float Radius;
        public float Strength;
    }

    public sealed class RiverRecipe
    {
        public Vec2 From;
        public Vec2 To;
        public bool JoinsMainRiver;  // dopływ: kończy się w pierwszej (głównej) rzece
        public float HalfWidthMeters;
        public float Meander;        // jak bardzo wije się dolina rzeki (duże łuki)
        public float Sinuosity;      // jak mocno wije się samo koryto w dolinie (meandry), kąt w radianach
        public int Fords;            // liczba brodów
    }

    // Skała, z której zbudowane są góry mapy (MapRecipe.Bedrock).
    public enum Bedrock : byte
    {
        Granite,          // granit: szary, chłodny, drobnoziarnisty, ciemniejsze urwiska
        Limestone,        // wapień: jasnoszary, prawie biały, „kredowy”
        GraniteLimestone, // granit wysoko, wapień niżej, z płynnym przejściem
        Sandstone         // piaskowiec (Beskidy), w wąwozach rzek łupek
    }

    public sealed class MapRecipe
    {
        public readonly List<MountainRange> Ranges = new List<MountainRange>();
        public readonly List<Massif> Massifs = new List<Massif>();
        public readonly List<RiverRecipe> Rivers = new List<RiverRecipe>();

        public float InnerRidges;     // pojedyncze grzbiety wśród wzgórz
        public float HillAmplitude;   // jak bardzo pofałdowany jest teren
        public float HillFrequency;   // jak gęsto są wzgórza
        public float ForestThreshold; // im niżej, tym więcej lasu
        public float ForestFrequency; // jak duże są skupiska lasu
        // [decyzja gracza] Rodzaj gór na mapie: false: wysokie, skaliste (jak Tatry), true: zaokrąglone,
        // zalesione (jak Beskidy). Wszystkie góry mapy i jej okolicy są tego samego rodzaju [propozycja Claude].
        public bool RoundedMountains;
        // [decyzja gracza] Skała gór idzie za ich rodzajem, jak w prawdziwych górach. Tatry: granit, wapień albo oba
        // (granit na graniach i szczytach, wapień niżej i na bocznych żebrach). Beskidy: piaskowiec, a w wąwozach
        // rzek łupek. [propozycja Claude] Trzy możliwości Tatr równie częste. Na razie tylko wygląd.
        public Bedrock Bedrock;

        public static MapRecipe CreateRandom(MapRandom r)
        {
            var p = new MapRecipe();

            // [decyzja gracza] Bez gór wzdłuż brzegu mapy (tworzyły długi grzbiet na granicy).
            // Losowania zostają, żeby reszta mapy dla danego ziarna się nie zmieniła.
            int edgeCount = r.NextFloat() < 0.35f ? 0 : r.NextFloat() < 0.8f ? 1 : 2;
            for (int k = 0; k < edgeCount; k++)
                r.Next(4);

            // Rzeki: 1 (30%), 2 (56%) albo 3 (14%). Pierwsza płynie przez całą mapę.
            int riverCount = r.NextFloat() < 0.3f ? 1 : r.NextFloat() < 0.8f ? 2 : 3;
            int side0 = r.Next(4);
            int side1 = r.NextFloat() < 0.7f ? (side0 + 2) % 4 : (side0 + 1 + 2 * r.Next(2)) % 4;
            p.Rivers.Add(new RiverRecipe
            {
                From = SidePoint(side0, r),
                To = SidePoint(side1, r),
                // [decyzja gracza: większy rozrzut szerokości] Główna rzeka od wąskiej (ok. 10 m) do szerokiej
                // (ok. 34 m), z przewagą średnich. [liczby: propozycja Claude]
                HalfWidthMeters = WidthBetween(r, 5f, 17f),
                Meander = r.Range(0.05f, 0.13f),
                Sinuosity = r.Range(0.75f, 1.15f),
                Fords = 2 + r.Next(3)
            });
            for (int k = 1; k < riverCount; k++)
            {
                int side = r.Next(4);
                bool joins = r.NextFloat() < 0.7f;
                p.Rivers.Add(new RiverRecipe
                {
                    From = SidePoint(side, r),
                    To = joins ? default : SidePoint((side + 2) % 4, r),
                    JoinsMainRiver = joins,
                    HalfWidthMeters = WidthBetween(r, 3.5f, 10f),
                    Meander = r.Range(0.04f, 0.12f),
                    Sinuosity = r.Range(0.8f, 1.25f),
                    Fords = 1 + r.Next(3)
                });
            }

            // Pasma górskie w środku: 1 (2 na 3 gry) albo 2, losowe miejsce, kierunek i długość.
            // [propozycja Claude] Siła 0,8–1: każde pasmo ma grań wyraźnie ponad progiem gór
            // (słabsze dawały same wysokie wzgórza i część map zostawała bez gór).
            int rangeCount = 1 + r.Next(3) / 2;
            for (int k = 0; k < rangeCount; k++)
            {
                float cx = r.Range(0.2f, 0.8f), cy = r.Range(0.2f, 0.8f);
                float angle = r.NextFloat() * MathF.PI, length = r.Range(0.15f, 0.45f);
                var half = new Vec2(MathF.Cos(angle) * length / 2, MathF.Sin(angle) * length / 2);
                p.Ranges.Add(new MountainRange
                {
                    A = new Vec2(cx, cy) - half,
                    B = new Vec2(cx, cy) + half,
                    Width = r.Range(0.08f, 0.13f),
                    Strength = r.Range(0.8f, 1f)
                });
            }

            // Pojedyncze masywy: 0–2.
            int massifCount = r.Next(3);
            for (int k = 0; k < massifCount; k++)
            {
                p.Massifs.Add(new Massif
                {
                    Center = new Vec2(r.Range(0.15f, 0.85f), r.Range(0.15f, 0.85f)),
                    Radius = r.Range(0.06f, 0.13f),
                    Strength = r.Range(0.75f, 0.95f)
                });
            }

            r.Range(0.12f, 0.2f);   // dawniej szerokość gór na brzegu
            r.Range(0.6f, 0.85f);   // dawniej ich wysokość
            // [decyzja gracza: teren trochę równiejszy] Niższe i szersze wzgórza, mniej grzbietów wśród nich.
            p.InnerRidges = r.Range(0.08f, 0.22f);
            p.HillAmplitude = r.Range(0.4f, 0.58f);
            p.HillFrequency = r.Range(3.2f, 4.5f);
            p.ForestThreshold = r.Range(0.5f, 0.57f);
            p.ForestFrequency = r.Range(5f, 7f);
            return p;
        }

        // Szerokość z przedziału, częściej ze środka niż z krańców (średnia z dwóch losowań).
        static float WidthBetween(MapRandom r, float min, float max) =>
            (r.Range(min, max) + r.Range(min, max)) * 0.5f;

        // Losowy punkt na danym brzegu mapy, z dala od narożników.
        static Vec2 SidePoint(int side, MapRandom r)
        {
            float a = r.Range(0.2f, 0.8f);
            switch (side)
            {
                case 0: return new Vec2(a, 1);  // północ
                case 1: return new Vec2(1, a);  // wschód
                case 2: return new Vec2(a, 0);  // południe
                default: return new Vec2(0, a); // zachód
            }
        }
    }
}

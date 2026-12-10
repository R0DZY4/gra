// Wygląd ścian przełomów rzek (decyzja gracza: zbocza jak w prawdziwych górach, a nie gładka, goła ściana).
// Tylko kształt terenu i to, co na nim rośnie lub leży; rodzaj terenu, a więc koszty ruchu, się nie zmienia.
//
// [propozycja Claude]
//   - Ławice: strome ściany układają się w poziome warstwy co ok. 3,5–7 m (piaskowiec i wapień wyraźnie,
//     granit słabiej). Każda warstwa to stroma skalna ściana i nad nią łagodniejsza półka, na której rośnie
//     trawa, krzaki i pojedyncze drzewa.
//   - Las schodzi po zboczu: gdzie zbocze nie jest naprawdę strome (nie skała), rośnie las, z polanami i rzadszym
//     skrajem. Na skale pojedyncze drzewa (Woodland pochyla je od ściany).
//   - Rumowisko: u stóp skał, gdzie zbocze łagodnieje, leży piarg z kamieniami i głazami (Rocks), częściowo
//     zarośnięty krzakami.
//   - Przy wodzie kamieniste łachy, a na dnie doliny wąski pas łęgu (wierzby, olchy) i kępy krzaków.
using System;

namespace Osada.Simulation.Map
{
    internal static class GorgeWalls
    {
        const int N = MapData.Resolution;

        // Przed rodzajem ziemi: nachylenie z ławic decyduje, gdzie jest skała, a gdzie półka.
        public static void Terrace(MapData map)
        {
            float band, strength;
            switch (map.Recipe.Bedrock)
            {
                case Bedrock.Sandstone: band = 5f; strength = 0.75f; break;
                case Bedrock.Limestone: band = 3.8f; strength = 0.7f; break;
                case Bedrock.GraniteLimestone: band = 4.5f; strength = 0.6f; break;
                default: band = 7f; strength = 0.4f; break;
            }
            var src = (float[])map.Heights.Clone();
            int s = map.NoiseSeed;
            System.Threading.Tasks.Parallel.For(1, N - 1, z =>
            {
                for (int x = 1; x < N - 1; x++)
                {
                    float gorge = map.GorgeAt(x + 0.5f, z + 0.5f);
                    if (gorge < 0.05f)
                        continue;
                    int i = MapData.Index(x, z);
                    if (MapGenerator.IsWater(map.Types[i]))
                        continue;
                    float gx = (src[i + 1] - src[i - 1]) * 0.5f, gz = (src[i + N] - src[i - N]) * 0.5f;
                    float slope = MathF.Sqrt(gx * gx + gz * gz);
                    float cliff = map.CliffAt(x + 0.5f, z + 0.5f);
                    float k = strength * Noise.SmoothStep(0.45f, 1.2f, slope) * Noise.SmoothStep(0.05f, 0.35f, gorge)
                              * (0.45f + 0.55f * cliff);
                    if (k <= 0)
                        continue;
                    // Warstwy lekko falują (ok. ±0,8 m na kilkudziesięciu metrach), jak prawdziwe ławice.
                    float h = src[i] + (Noise.Fbm(x / 60f, z / 60f, s + 980, 2) - 0.5f) * 1.6f;
                    float f = h / band - MathF.Floor(h / band);
                    // Półka (do 55% warstwy, łagodnie) i nad nią stroma ściana.
                    float g = f < 0.55f ? 0.2f * f / 0.55f : 0.2f + 0.8f * Noise.SmoothStep(0.55f, 1f, f);
                    map.Heights[i] = src[i] + (g - f) * band * k;
                }
            });
        }

        // Po rodzaju ziemi. water: odległość od wody (m) na kratkach co waterCell m.
        public static void Dress(MapData map, float[] water, int waterCell)
        {
            int s = map.NoiseSeed, wn = N / waterCell;
            var ground = (GroundKind[])map.Ground.Clone();
            System.Threading.Tasks.Parallel.For(0, N, z =>
            {
                for (int x = 0; x < N; x++)
                {
                    float px = x + 0.5f, pz = z + 0.5f;
                    float gorge = map.GorgeAt(px, pz);
                    int i = MapData.Index(x, z);
                    if (gorge < 0.05f)
                    {
                        // W Beskidach (decyzja gracza: las schodzi po zboczu prawie do rzeki) także poza przełomami
                        // strome zbocza wzgórz porasta las, z polanami. Płaskie łąki zostają otwarte.
                        if (!map.Recipe.RoundedMountains || map.Types[i] != TerrainType.Hill)
                            continue;
                        var kind = map.Ground[i];
                        if (kind != GroundKind.FertileMeadow && kind != GroundKind.DryGrassland && kind != GroundKind.Heath)
                            continue;
                        float hillSlope = MapGenerator.SlopeAt(map.Heights, x, z);
                        float want = Noise.SmoothStep(0.3f, 0.45f, hillSlope + (Noise.Fbm(px / 60f, pz / 60f, s + 998, 2) - 0.5f) * 0.25f);
                        if (want <= 0.5f)
                            continue;
                        float glade = Noise.Fbm(px / 55f, pz / 55f, s + 997, 3);
                        map.Forest[i] = Math.Max(map.Forest[i], glade > 0.36f ? (byte)2 : glade > 0.3f ? (byte)1 : (byte)0);
                        continue;
                    }
                    var g = ground[i];
                    if (MapGenerator.IsWater(map.Types[i]) || g == GroundKind.RiverBed || g == GroundKind.Gravel
                        || g == GroundKind.Snow || map.Types[i] == TerrainType.Peak)
                        continue;
                    float slope = MapGenerator.SlopeAt(map.Heights, x, z);
                    float waterDist = water[Math.Min(z / waterCell, wn - 1) * wn + Math.Min(x / waterCell, wn - 1)];
                    uint hash = Noise.Hash(s + 991, x, z);
                    float roll = (hash & 0xFFFF) / 65536f;
                    // Przejście od zwykłego terenu do przełomu jest łagodne, także w lesie.
                    float inGorge = Noise.SmoothStep(0.05f, 0.3f, gorge);

                    if (g == GroundKind.Rock)
                    {
                        // Pojedyncze drzewa i krzaki na skale (szczeliny, małe półki).
                        if (roll < 0.06f * inGorge)
                            map.Forest[i] = 1;
                        continue;
                    }

                    // Rumowisko u stóp skał: skała kilka metrów wyżej w pobliżu.
                    if (slope < 0.8f && RockAbove(map, ground, x, z))
                    {
                        if (Noise.Fbm(px / 14f, pz / 14f, s + 993, 2) > 0.38f)
                        {
                            map.Ground[i] = GroundKind.Scree;
                            map.Forest[i] = Noise.Fbm(px / 20f, pz / 20f, s + 994, 2) > 0.55f ? (byte)1 : (byte)0;
                            continue;
                        }
                    }

                    // Kamieniste łachy przy samej wodzie.
                    if (waterDist < 5f && slope < 0.35f && Noise.Fbm(px / 25f, pz / 25f, s + 995, 2) > 0.45f && inGorge > 0.5f)
                    {
                        map.Ground[i] = GroundKind.Gravel;
                        map.Forest[i] = 0;
                        continue;
                    }

                    // Dno doliny: wąski pas łęgu wzdłuż wody.
                    if (waterDist < 22f && slope < 0.3f && g != GroundKind.AlpineMeadow && inGorge > 0.5f)
                    {
                        map.Ground[i] = GroundKind.WetMeadow;
                        float strip = Noise.Fbm(px / 45f, pz / 45f, s + 996, 3);
                        byte riparian = strip > 0.56f ? (byte)2 : strip > 0.44f ? (byte)1 : (byte)0;
                        map.Forest[i] = Math.Max(map.Forest[i], riparian);
                        continue;
                    }

                    // Las na zboczu, z polanami i rzadszym skrajem. Wysoko na hali tylko rzadkie drzewa.
                    if (slope > 0.2f)
                    {
                        float clearing = Noise.Fbm(px / 55f, pz / 55f, s + 997, 3);
                        float want = clearing > 0.36f ? 2 : clearing > 0.3f ? 1 : 0;
                        if (g == GroundKind.AlpineMeadow || g == GroundKind.Scree)
                            want = Math.Min(want, 1);
                        if (want > 0 && roll < inGorge * 1.2f)
                            map.Forest[i] = Math.Max(map.Forest[i], (byte)want);
                        if (g == GroundKind.Heath)
                            map.Ground[i] = GroundKind.FertileMeadow;
                    }
                }
            });
        }

        // Czy w promieniu ok. 10 m jest skała położona co najmniej 2,5 m wyżej.
        static bool RockAbove(MapData map, GroundKind[] ground, int x, int z)
        {
            float h = map.Heights[MapData.Index(x, z)];
            for (int r = 3; r <= 10; r += 3)
            for (int a = 0; a < 8; a++)
            {
                float ang = a * MathF.PI / 4;
                int px = Math.Clamp(x + (int)MathF.Round(MathF.Cos(ang) * r), 0, N - 1);
                int pz = Math.Clamp(z + (int)MathF.Round(MathF.Sin(ang) * r), 0, N - 1);
                int j = MapData.Index(px, pz);
                if (ground[j] == GroundKind.Rock && map.Heights[j] > h + 2.5f)
                    return true;
            }
            return false;
        }
    }
}

// Mokradła (decyzja gracza): starorzecza i olsy. Na razie tylko wygląd: woda i drzewa.
// Da się po nich chodzić i budować jak wszędzie, nie zmieniają kosztów ruchu (rodzaj terenu zostaje łąką).
//
//   - Starorzecze: dawne zakole odcięte od rzeki. Wygięte oczko ciemnej, stojącej wody w kształcie półksiężyca,
//     obok rzeki w płaskim, szerokim odcinku doliny. Po brzegach wierzby i olchy (jak łęg).
//     Gdy na mapie nie ma płaskiego odcinka rzeki, starorzecza nie ma.
//   - Ols: płat od kilkudziesięciu do ponad stu metrów w wilgotnym, płaskim miejscu doliny (przy rzece albo na
//     skraju lasu). Gęste olchy, a między nimi nieregularne płaty płytkiej, ciemnej wody. Na skraju ols
//     przechodzi w zwykły las albo łęg.
// [propozycja Claude] W każdej grze 0–3 starorzeczy i 0–3 olsów, losowane niezależnie.
//
//
// Jeziora i stawy (decyzja gracza), też tylko wygląd: woda i drzewa, nie są przeszkodą.
//   - Jezioro w dolinie: od kilkuset metrów do ok. pół kilometra, w szerokiej, płaskiej dolinie, przytulone do rzeki
//     (rzeka do niego wpływa). Łagodne brzegi, wokół łąka i łęg (wierzby, olchy). Woda spokojna, bez nurtu.
//   - Mały staw: kilkadziesiąt metrów, w zagłębieniu na łące albo w lesie. Woda spokojna i ciemna, po brzegach drzewa.
// [propozycja Claude] W każdej grze 0–1 jezioro i 0–4 stawy, losowane niezależnie od mokradeł.
//
// Woda stojąca jest osobną warstwą (MapData.StillWater): dno lekko obniżamy, a lustro jest płaskie.
using System;
using System.Collections.Generic;
using Osada.Simulation.Core;

namespace Osada.Simulation.Map
{
    public enum WetlandKind : byte
    {
        None,
        Oxbow,     // starorzecze
        AlderCarr, // ols
        Lake,      // jezioro w dolinie
        Pond       // mały staw (oczko)
    }

    public struct WetlandData
    {
        public WetlandKind Kind;
        public float X, Z, Radius;   // m
    }

    internal static class Wetlands
    {
        const int N = MapData.Resolution;
        const float EdgeMargin = 200f;        // m od brzegu mapy

        public static void Build(MapData map, float[] waterDistance, int waterCell, MapRandom r)
        {
            int oxbows = r.Next(4), carrs = r.Next(4);
            for (int k = 0; k < oxbows; k++)
                for (int attempt = 0; attempt < 60; attempt++)
                    if (TryOxbow(map, r))
                        break;
            for (int k = 0; k < carrs; k++)
                for (int attempt = 0; attempt < 80; attempt++)
                    if (TryCarr(map, waterDistance, waterCell, r))
                        break;
        }

        // --- Jezioro i stawy ------------------------------------------------------------------------

        public static void BuildLakes(MapData map, MapRandom r)
        {
            int lakes = r.Next(2);
            for (int k = 0; k < lakes; k++)
                for (int attempt = 0; attempt < 200; attempt++)
                    if (TryLake(map, r))
                        break;
        }

        public static void BuildPonds(MapData map, MapRandom r)
        {
            int ponds = r.Next(5);
            for (int k = 0; k < ponds; k++)
                for (int attempt = 0; attempt < 80; attempt++)
                    if (TryPond(map, r))
                        break;
        }

        // Jezioro przytulone do rzeki: okrągławe, jego brzeg od strony rzeki zachodzi na koryto, więc woda jeziora
        // łączy się z rzeką na odcinku ok. 100 m. Lustro na wysokości rzeki w tym miejscu.
        const float LakeBlend = 40f; // m od brzegu koryta, na których lustro jeziora przechodzi w lustro rzeki

        static float SurfaceNearRiver(RiverPath river, int at, float x, float z, float lake)
        {
            int from = Math.Max(0, at - 120), to = Math.Min(river.Points.Count - 1, at + 120);
            float best = float.MaxValue;
            int bj = at;
            for (int j = from; j <= to; j++)
            {
                float dx = river.Points[j].X - x, dz = river.Points[j].Y - z;
                float d = dx * dx + dz * dz;
                if (d < best)
                {
                    best = d;
                    bj = j;
                }
            }
            float hw = river.HalfWidths[bj];
            float t = Noise.SmoothStep(hw, hw + LakeBlend, MathF.Sqrt(best));
            return river.Levels[bj] + (lake - river.Levels[bj]) * t;
        }

        static bool TryLake(MapData map, MapRandom r)
        {
            if (map.Rivers.Count == 0)
                return false;
            var river = map.Rivers[r.Next(map.Rivers.Count)];
            int n = river.Points.Count;
            int at = (int)(n * r.Range(0.15f, 0.85f));
            if (at < 6 || at > n - 7)
                return false;
            var p = river.Points[at];
            if (MapGenerator.BankGentleness(map.NoiseSeed, p.X, p.Y) < 0.4f)
                return false;
            var dir = river.Points[at + 6] - river.Points[at - 6];
            dir = dir * (1f / MathF.Max(dir.Length, 0.001f));
            float side = r.NextFloat() < 0.5f ? -1 : 1;
            var normal = new Vec2(-dir.Y, dir.X) * side;
            float radius = r.Range(100f, 220f);
            var center = p + normal * (river.HalfWidths[at] + radius * 0.85f);
            float bank = radius * 0.35f;
            if (!Inside(center, radius + 20f))
                return false;
            float surface = river.Levels[at];
            int s = map.NoiseSeed;

            float reach = (radius + bank) * 1.3f;
            int x0 = Cell(center.X - reach), x1 = Cell(center.X + reach), z0 = Cell(center.Y - reach), z1 = Cell(center.Y + reach);
            for (int z = z0; z <= z1; z += 3)
            for (int x = x0; x <= x1; x += 3)
            {
                int i = MapData.Index(x, z);
                float q = LakeShape(center, radius, x + 0.5f, z + 0.5f, s);
                if (q > 1 + bank / radius)
                    continue;
                if (map.Wetland[i] != WetlandKind.None)
                    return false;
                var t = map.Types[i];
                if (t == TerrainType.Mountain || t == TerrainType.Peak)
                    return false;
                if (map.WaterDepth[i] > 0)
                {
                    if (q < 0.8f)
                        return false; // rzeka płynęłaby przez środek jeziora
                    continue;
                }
                // Za wysoko: jezioro leży w dolinie, nie na zboczu (brzeg ma zostać łagodny).
                if (map.Heights[i] - surface > 14f + 0.4f * MathF.Max(0, (q - 1) * radius))
                    return false;
            }

            float maxDepth = r.Range(2f, 4f);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = MapData.Index(x, z);
                if (map.WaterDepth[i] > 0)
                    continue; // koryto rzeki zostaje rzeką
                float px = x + 0.5f, pz = z + 0.5f;
                float q = LakeShape(center, radius, px, pz, s);
                if (q <= 1)
                {
                    // Tam, gdzie jezioro styka się z rzeką, lustro przechodzi płynnie w lustro rzeki
                    // (rzeka opada wzdłuż biegu, jezioro jest płaskie; bez tego na styku byłby schodek).
                    float here = SurfaceNearRiver(river, at, px, pz, surface);
                    float ground = here - 0.15f - maxDepth * (1 - q * q);
                    map.Heights[i] = MathF.Min(map.Heights[i], ground);
                    map.StillWater[i] = here - map.Heights[i];
                    map.Wetland[i] = WetlandKind.Lake;
                    map.Types[i] = TerrainType.Meadow;
                    map.Forest[i] = 0;
                    map.Ground[i] = GroundKind.WetMeadow;
                    continue;
                }
                float bankOut = (q - 1) * radius;
                if (bankOut > bank || map.Wetland[i] != WetlandKind.None)
                    continue;
                // Łagodny brzeg: teren schodzi do wody na szerokości ok. 1/3 promienia.
                float target = surface + 0.15f + (map.Heights[i] - surface - 0.15f) * Noise.SmoothStep(0, bank, bankOut);
                map.Heights[i] = MathF.Min(map.Heights[i], target);
                if (map.Types[i] == TerrainType.Hill && map.Heights[i] < MapGenerator.HillMeters)
                    map.Types[i] = TerrainType.Meadow;
                if (bankOut < 30f)
                    map.Ground[i] = GroundKind.WetMeadow;
                // Wokół łąka i kępy łęgu (wierzby, olchy); tuż przy wodzie bez drzew.
                if (bankOut < 45f)
                {
                    float trees = Noise.Fbm(px / 40f, pz / 40f, s + 821, 2);
                    map.Forest[i] = bankOut > 6f && trees > 0.5f ? (trees > 0.62f ? (byte)2 : (byte)1) : (byte)0;
                }
            }
            map.Wetlands.Add(new WetlandData { Kind = WetlandKind.Lake, X = center.X, Z = center.Y, Radius = radius });
            return true;
        }

        // Kształt jeziora: 0 w środku, 1 na brzegu. Brzeg faluje (zatoczki, cyple).
        static float LakeShape(Vec2 center, float radius, float x, float z, int s)
        {
            float dx = x - center.X, dz = z - center.Y;
            float d = MathF.Sqrt(dx * dx + dz * dz) / radius;
            return d + (Noise.Fbm(x / 70f, z / 70f, s + 820, 3) - 0.5f) * 0.5f;
        }

        // Mały staw w zagłębieniu na łące albo w lesie.
        static bool TryPond(MapData map, MapRandom r)
        {
            float cx = r.Range(EdgeMargin, N - EdgeMargin), cz = r.Range(EdgeMargin, N - EdgeMargin);
            float radius = r.Range(12f, 32f);
            int s = map.NoiseSeed;
            float reach = radius * 1.8f;
            int x0 = Cell(cx - reach), x1 = Cell(cx + reach), z0 = Cell(cz - reach), z1 = Cell(cz + reach);
            float low = float.MaxValue, high = float.MinValue;
            for (int z = z0; z <= z1; z += 2)
            for (int x = x0; x <= x1; x += 2)
            {
                int i = MapData.Index(x, z);
                float q = PondShape(cx, cz, radius, x + 0.5f, z + 0.5f, s);
                if (q > 1.6f)
                    continue;
                if (map.Types[i] != TerrainType.Meadow || map.WaterDepth[i] > 0 || map.Wetland[i] != WetlandKind.None)
                    return false;
                var g = map.Ground[i];
                if (g == GroundKind.Rock || g == GroundKind.Scree || g == GroundKind.Snow)
                    return false;
                if (q <= 1.2f)
                {
                    low = MathF.Min(low, map.Heights[i]);
                    high = MathF.Max(high, map.Heights[i]);
                }
            }
            if (high - low > 3f)
                return false;

            float surface = low + 0.1f;
            float depth = r.Range(0.8f, 1.6f);
            bool inForest = NearForest(map, cx, cz, radius);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = MapData.Index(x, z);
                float px = x + 0.5f, pz = z + 0.5f;
                float q = PondShape(cx, cz, radius, px, pz, s);
                if (q <= 1)
                {
                    float ground = surface - 0.1f - depth * (1 - q * q);
                    map.Heights[i] = MathF.Min(map.Heights[i], ground);
                    map.StillWater[i] = surface - map.Heights[i];
                    map.Wetland[i] = WetlandKind.Pond;
                    map.Forest[i] = 0;
                    map.Ground[i] = GroundKind.WetMeadow;
                    continue;
                }
                float bankOut = (q - 1) * radius;
                if (bankOut > 12f || map.Wetland[i] != WetlandKind.None)
                    continue;
                // Łagodny brzeg (ok. 8 m).
                float target = surface + 0.1f + (map.Heights[i] - surface - 0.1f) * Noise.SmoothStep(0, 8f, bankOut);
                map.Heights[i] = MathF.Min(map.Heights[i], target);
                map.Ground[i] = GroundKind.WetMeadow;
                // Po brzegach drzewa; tuż przy wodzie wolne miejsce, żeby korony nie zakryły wody.
                float trees = Noise.Fbm(px / 16f, pz / 16f, s + 831, 2);
                if (bankOut < 5f)
                    map.Forest[i] = 0;
                else if (!inForest)
                    map.Forest[i] = trees > 0.45f ? (byte)1 : (byte)0;
                else
                    map.Forest[i] = Math.Min(map.Forest[i], (byte)1);   // w lesie przy wodzie rzadziej
            }
            map.Wetlands.Add(new WetlandData { Kind = WetlandKind.Pond, X = cx, Z = cz, Radius = radius });
            return true;
        }

        static float PondShape(float cx, float cz, float radius, float x, float z, int s)
        {
            float dx = x - cx, dz = z - cz;
            float d = MathF.Sqrt(dx * dx + dz * dz) / radius;
            return d + (Noise.Fbm(x / 14f, z / 14f, s + 830, 2) - 0.5f) * 0.4f;
        }

        // --- Starorzecze -----------------------------------------------------------------------

        static bool TryOxbow(MapData map, MapRandom r)
        {
            if (map.Rivers.Count == 0)
                return false;
            var river = map.Rivers[r.Next(map.Rivers.Count)];
            int n = river.Points.Count;
            int at = (int)(n * r.Range(0.1f, 0.9f));
            if (at < 6 || at > n - 7)
                return false;
            var p = river.Points[at];
            if (!Inside(p, EdgeMargin))
                return false;
            // Tylko w płaskim, szerokim odcinku doliny.
            if (MapGenerator.BankGentleness(map.NoiseSeed, p.X, p.Y) < 0.65f)
                return false;

            var dir = river.Points[at + 6] - river.Points[at - 6];
            dir = dir * (1f / MathF.Max(dir.Length, 0.001f));
            float side = r.NextFloat() < 0.5f ? -1 : 1;
            var normal = new Vec2(-dir.Y, dir.X) * side;
            float radius = r.Range(35f, 60f);
            float halfWidth = r.Range(5f, 8f);
            float span = r.Range(1.7f, 2.2f);                     // pół kąta łuku (rad)
            var center = p + normal * (river.HalfWidths[at] + 22f + radius);
            if (!Inside(center, EdgeMargin - radius))
                return false;
            float facing = MathF.Atan2(normal.Y, normal.X);

            // Sprawdzamy miejsce: łąka, nisko nad rzeką, bez wody i innych mokradeł w pobliżu.
            float reach = radius + halfWidth + 12f;
            int x0 = Cell(center.X - reach), x1 = Cell(center.X + reach), z0 = Cell(center.Y - reach), z1 = Cell(center.Y + reach);
            float lowest = float.MaxValue;
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = MapData.Index(x, z);
                if (map.Wetland[i] != WetlandKind.None)
                    return false;
                if (Crescent(center, radius, halfWidth + 8f, span, facing, x + 0.5f, z + 0.5f, out _) < 1)
                {
                    if (map.Types[i] != TerrainType.Meadow || map.WaterDepth[i] > 0)
                        return false;
                    if (map.Heights[i] - river.Levels[at] > 3.5f)
                        return false;
                    lowest = MathF.Min(lowest, map.Heights[i]);
                }
            }
            if (lowest == float.MaxValue)
                return false;

            float surface = lowest - 0.2f;
            float maxDepth = r.Range(0.9f, 1.5f);
            int s = map.NoiseSeed;
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = MapData.Index(x, z);
                float px = x + 0.5f, pz = z + 0.5f;
                // Brzeg lekko faluje, żeby oczko nie było jak z cyrkla.
                float wobble = 1 + (Noise.Fbm(px / 18f, pz / 18f, s + 801, 2) - 0.5f) * 0.5f;
                float q = Crescent(center, radius, halfWidth * wobble, span, facing, px, pz, out float across);
                if (q < 1)
                {
                    // Woda: najgłębiej w środku pasa, płyciej przy brzegu.
                    float ground = surface - maxDepth * (1 - q * q) - 0.05f;
                    map.Heights[i] = MathF.Min(map.Heights[i], ground);
                    map.StillWater[i] = surface - map.Heights[i];
                    map.Wetland[i] = WetlandKind.Oxbow;
                    map.Forest[i] = 0;
                    map.Ground[i] = GroundKind.WetMeadow;
                }
                else
                {
                    // Łagodny brzeg (ok. 6 m), a dalej pas wierzb i olch.
                    float bankOut = (q - 1) * halfWidth * wobble;
                    if (bankOut < 6f)
                        map.Heights[i] = MathF.Min(map.Heights[i],
                            surface + 0.1f + (map.Heights[i] - surface - 0.1f) * Noise.SmoothStep(0, 6f, bankOut));
                    // Oczko leży na polanie: tuż przy wodzie bez drzew, dalej rzadki pas wierzb i olch
                    // (zastępuje las, który rósł tu wcześniej, żeby nie zarósł wody).
                    if (bankOut < 24f && map.Wetland[i] == WetlandKind.None)
                    {
                        map.Ground[i] = GroundKind.WetMeadow;
                        float trees = Noise.Fbm(px / 30f, pz / 30f, s + 802, 2);
                        map.Forest[i] = bankOut > 5f && trees > 0.45f ? (byte)1 : (byte)0;
                    }
                }
            }
            map.Wetlands.Add(new WetlandData { Kind = WetlandKind.Oxbow, X = center.X, Z = center.Y, Radius = radius });
            return true;
        }

        // Położenie punktu względem półksiężyca: 0 w środku pasa wody, 1 na brzegu, więcej dalej.
        // Pas biegnie po okręgu (środek, promień) w kącie ±span wokół kierunku facing i zwęża się ku końcom.
        static float Crescent(Vec2 center, float radius, float halfWidth, float span, float facing,
                              float x, float z, out float across)
        {
            float dx = x - center.X, dz = z - center.Y;
            float dist = MathF.Sqrt(dx * dx + dz * dz);
            across = dist - radius;
            float angle = MathF.Abs(WrapAngle(MathF.Atan2(dz, dx) - facing));
            float t = angle / span;
            float width = t >= 1 ? 0 : halfWidth * MathF.Sqrt(1 - t * t);
            // Za końcami łuku: odległość od zaokrąglonego końca.
            if (width < 1f)
            {
                float endAngle = facing + span * MathF.Sign(WrapAngle(MathF.Atan2(dz, dx) - facing));
                float ex = center.X + MathF.Cos(endAngle) * radius, ez = center.Y + MathF.Sin(endAngle) * radius;
                float toEnd = MathF.Sqrt((x - ex) * (x - ex) + (z - ez) * (z - ez));
                return 1 + toEnd / MathF.Max(halfWidth, 1f);
            }
            return MathF.Abs(across) / width;
        }

        static float WrapAngle(float a)
        {
            while (a > MathF.PI) a -= 2 * MathF.PI;
            while (a < -MathF.PI) a += 2 * MathF.PI;
            return a;
        }

        // --- Ols -------------------------------------------------------------------------------

        static bool TryCarr(MapData map, float[] water, int wc, MapRandom r)
        {
            int wn = N / wc;
            float cx = r.Range(EdgeMargin, N - EdgeMargin), cz = r.Range(EdgeMargin, N - EdgeMargin);
            int ci = MapData.Index(Cell(cx), Cell(cz));
            var g = map.Ground[ci];
            if (map.Types[ci] != TerrainType.Meadow || map.WaterDepth[ci] > 0 || map.Wetland[ci] != WetlandKind.None)
                return false;
            if (g != GroundKind.WetMeadow && g != GroundKind.FertileMeadow)
                return false;
            // Wilgotne miejsce: przy rzece albo na skraju lasu.
            float toWater = water[Math.Min(Cell(cz) / wc, wn - 1) * wn + Math.Min(Cell(cx) / wc, wn - 1)];
            bool nearForest = NearForest(map, cx, cz, 60f);
            if (toWater > 160f && !nearForest)
                return false;

            float radius = r.Range(25f, 65f);
            float reach = radius * 1.5f;
            int x0 = Cell(cx - reach), x1 = Cell(cx + reach), z0 = Cell(cz - reach), z1 = Cell(cz + reach);
            int s = map.NoiseSeed;
            // Płasko i bez wody, gór ani innych mokradeł.
            float low = float.MaxValue, high = float.MinValue;
            for (int z = z0; z <= z1; z += 2)
            for (int x = x0; x <= x1; x += 2)
            {
                int i = MapData.Index(x, z);
                if (Shape(cx, cz, radius, x + 0.5f, z + 0.5f, s) > 1.3f)
                    continue;
                var t = map.Types[i];
                if (t != TerrainType.Meadow || map.WaterDepth[i] > 0 || map.Wetland[i] != WetlandKind.None)
                    return false;
                if (Shape(cx, cz, radius, x + 0.5f, z + 0.5f, s) <= 1f)
                {
                    low = MathF.Min(low, map.Heights[i]);
                    high = MathF.Max(high, map.Heights[i]);
                }
            }
            if (high - low > 2.5f)
                return false;

            float surface = low + 0.15f;
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = MapData.Index(x, z);
                float px = x + 0.5f, pz = z + 0.5f;
                float shape = Shape(cx, cz, radius, px, pz, s);
                if (shape <= 1f)
                {
                    map.Wetland[i] = WetlandKind.AlderCarr;
                    map.Ground[i] = GroundKind.WetMeadow;
                    // Płaty płytkiej, ciemnej wody między olchami (nie przy samym skraju). Przy wodzie olchy rzadsze,
                    // żeby korony jej nie zakryły.
                    float pools = Noise.Fbm(px / 22f, pz / 22f, s + 811, 3);
                    float wet = Noise.SmoothStep(0.48f, 0.6f, pools) * Noise.SmoothStep(1f, 0.75f, shape);
                    map.Forest[i] = pools > 0.43f ? (byte)1 : (byte)2;
                    if (wet > 0 && map.Heights[i] - surface < 0.8f)
                    {
                        float ground = surface - 0.05f - 0.3f * wet;
                        // Na skraju płatu dno łagodnie dochodzi do gruntu.
                        float h = map.Heights[i] + (ground - map.Heights[i]) * Noise.SmoothStep(0f, 0.35f, wet);
                        map.Heights[i] = MathF.Min(map.Heights[i], h);
                        if (surface - map.Heights[i] > 0.02f)
                            map.StillWater[i] = surface - map.Heights[i];
                    }
                }
                else if (shape <= 1.4f)
                {
                    // Skraj: ols przechodzi w zwykły las (rzadszy).
                    if (Noise.Fbm(px / 20f, pz / 20f, s + 812, 2) > 0.42f)
                        map.Forest[i] = Math.Max(map.Forest[i], (byte)1);
                }
            }
            map.Wetlands.Add(new WetlandData { Kind = WetlandKind.AlderCarr, X = cx, Z = cz, Radius = radius });
            return true;
        }

        // Kształt olsu: 0 w środku, 1 na skraju. Nieregularny brzeg z szumu.
        static float Shape(float cx, float cz, float radius, float x, float z, int s)
        {
            float dx = x - cx, dz = z - cz;
            float d = MathF.Sqrt(dx * dx + dz * dz) / radius;
            return d + (Noise.Fbm(x / 28f, z / 28f, s + 813, 3) - 0.5f) * 0.7f;
        }

        static bool NearForest(MapData map, float x, float z, float reach)
        {
            for (float dz = -reach; dz <= reach; dz += 10)
            for (float dx = -reach; dx <= reach; dx += 10)
                if (map.Forest[MapData.Index(Cell(x + dx), Cell(z + dz))] > 0)
                    return true;
            return false;
        }

        static bool Inside(Vec2 p, float margin) =>
            p.X > margin && p.Y > margin && p.X < N - margin && p.Y < N - margin;

        static int Cell(float meters) => Math.Clamp((int)MathF.Floor(meters), 0, N - 1);
    }
}

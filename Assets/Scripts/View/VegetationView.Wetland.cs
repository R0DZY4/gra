// Rośliny mokradeł (decyzja gracza: rodzaje, głębokość i miejsca; liczby i wygląd: propozycja Claude).
//   - grzybienie i grążele: liście i kwiaty na tafli spokojnej, trochę głębszej wody, nie przy samym brzegu:
//     starorzecza, stawy, większe oczka bagna. Nie na rzekach (prąd by je zniósł),
//   - rzęsa wodna: kożuch drobnych listków na tafli małych, osłoniętych oczek: oczka w olsach, małe oczka bagna,
//     czasem zakątki stawów,
//   - pałka wodna: kępy w płytkiej wodzie tuż przy brzegu starorzeczy, stawów i oczek bagna,
//   - trzcina: zwarty pas 3–15 m od płytkiej wody przy brzegu po mokry grunt nad wodą: starorzecza,
//     jeziora (najszerzej w płytkich zatokach), oczka bagna; pas ma przerwy,
//   - kępy turzyc: mokry grunt tuż nad wodą, między oczkami; głównie bagno, trochę skraj starorzeczy,
//   - paprocie: wilgotny, zacieniony grunt pod olchami w olsach, nie w wodzie,
//   - trzcina także nad rzekami: wzdłuż spokojnych odcinków, po wewnętrznej stronie zakoli (AddRiverReeds).
// Tylko wygląd (jak krzaki): rozmieszczenie liczy widok z mapy, z własnym losem.
using System.Collections.Generic;
using Osada.Simulation.Map;
using UnityEngine;

namespace Osada.View
{
    public sealed partial class VegetationView
    {
        static readonly Color PadColor = new Color32(58, 98, 46, 255);         // liście grzybieni
        static readonly Color LilyWhiteColor = new Color32(236, 234, 222, 255);
        static readonly Color LilyYellowColor = new Color32(230, 196, 40, 255);
        static readonly Color DuckweedColor = new Color32(98, 136, 46, 255);    // żółtawa zieleń kożucha
        static readonly Color DuckweedLightColor = new Color32(140, 172, 60, 255); // młode, jasne listki
        static readonly Color DuckweedDarkColor = new Color32(66, 94, 38, 255);    // starsze, ciemne listki
        static readonly Color CattailLeafColor = new Color32(84, 112, 56, 255);
        static readonly Color CattailHeadColor = new Color32(92, 62, 40, 255);  // brązowa kolba
        static readonly Color ReedColor = new Color32(128, 136, 74, 255);       // zielonożółte źdźbła
        static readonly Color ReedPlumeColor = new Color32(150, 122, 96, 255);  // brunatne wiechy
        static readonly Color SedgeColor = new Color32(88, 108, 54, 255);
        static readonly Color SedgeBaseColor = new Color32(84, 74, 50, 255);    // stare, suche liście u nasady
        static readonly Color FernColor = new Color32(70, 118, 48, 255);

        static readonly float[] ReedLods = { 120f, 500f, 900f };
        static readonly float[] LowPlantLods = { 70f, 260f };

        Mesh[] lilyLods, lilyFlowerLods, duckweedLods, duckweedLods2, cattailLods, reedLods, sedgeLods, fernLods;

        // Odległość (m) każdej komórki od najbliższej komórki spełniającej warunek, z rodzajem mokradła tej komórki.
        static float[] Distance(MapData map, System.Func<int, bool> source, out WetlandKind[] nearest)
        {
            int n = MapData.Resolution;
            var dist = new float[n * n];
            var kind = new WetlandKind[n * n];
            for (int i = 0; i < dist.Length; i++)
            {
                bool hit = source(i);
                dist[i] = hit ? 0 : float.MaxValue;
                kind[i] = hit ? map.Wetland[i] : WetlandKind.None;
            }
            const float d1 = 1f, d2 = 1.4142f;
            void Try(int i, int j, float step)
            {
                float d = dist[j] + step;
                if (d < dist[i])
                {
                    dist[i] = d;
                    kind[i] = kind[j];
                }
            }
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int i = z * n + x;
                if (x > 0) Try(i, i - 1, d1);
                if (z > 0)
                {
                    Try(i, i - n, d1);
                    if (x > 0) Try(i, i - n - 1, d2);
                    if (x < n - 1) Try(i, i - n + 1, d2);
                }
            }
            for (int z = n - 1; z >= 0; z--)
            for (int x = n - 1; x >= 0; x--)
            {
                int i = z * n + x;
                if (x < n - 1) Try(i, i + 1, d1);
                if (z < n - 1)
                {
                    Try(i, i + n, d1);
                    if (x < n - 1) Try(i, i + n + 1, d2);
                    if (x > 0) Try(i, i + n - 1, d2);
                }
            }
            nearest = kind;
            return dist;
        }

        static bool StillWaterOf(MapData map, int i) =>
            map.StillWater[i] > 0 && map.WaterDepth[i] <= 0 && map.Wetland[i] != WetlandKind.None;

        public void AddWetlandPlants(MapData map)
        {

            var cluster = LilyCluster(false, "q_");
            var flowering = LilyCluster(true, "q_");
            // Białe grzybienie z paczki Avramania (kępka trzech liści, więc większa).
            var whiteCluster = LilyCluster(true, "av_", 1.7f);
            var whiteLods = whiteCluster != null ? new[] { Own(whiteCluster), Own(BuildLilyPads(1, true)) } : null;
            lilyLods ??= new[] { Own(cluster != null ? cluster : BuildLilyPads(0, false)), Own(BuildLilyPads(1, false)) };
            lilyFlowerLods ??= new[] { Own(flowering != null ? flowering : BuildLilyPads(0, true)), Own(BuildLilyPads(1, true)) };
            duckweedLods ??= new[] { Own(BuildDuckweed(0, 0)), Own(BuildDuckweed(1, 0)) };
            duckweedLods2 ??= new[] { Own(BuildDuckweed(0, 1)), Own(BuildDuckweed(1, 1)) };
            cattailLods ??= new[] { Own(BuildCattail(0)), Own(BuildCattail(1)) };
            reedLods ??= new[] { Own(BuildReed(0)), Own(BuildReed(1)), Own(BuildReed(2)) };
            sedgeLods ??= new[] { Own(BuildSedge(0)), Own(BuildSedge(1)) };
            fernLods ??= new[] { Own(BuildFern(0)), Own(BuildFern(1)) };

            var pad = NewMaterial("LilyPad", PadColor, 1f, toned: true);
            var lilies = new Layer(lilyLods, new[] { pad }, LowPlantLods);
            var whiteLilies = new Layer(whiteLods ?? lilyFlowerLods, new[] { pad, NewMaterial("LilyWhite", LilyWhiteColor, 1f) }, LowPlantLods);
            // [decyzja gracza 2026-12-28] Różowe kwiaty jak na modelu; [propozycja Claude] co druga kępa zamiast białej.
            var pinkLilies = new Layer(lilyFlowerLods, new[] { pad, NewMaterial("LilyPink", LilyPinkColor, 1f) }, LowPlantLods);
            var yellowLilies = new Layer(lilyFlowerLods, new[] { pad, NewMaterial("LilyYellow", LilyYellowColor, 1f) }, LowPlantLods);
            var duckweedMaterials = new[] { NewMaterial("Duckweed", DuckweedColor, 1f),
                NewMaterial("DuckweedLight", DuckweedLightColor, 1f), NewMaterial("DuckweedDark", DuckweedDarkColor, 1f) };
            var duckweed = new Layer(duckweedLods, duckweedMaterials, LowPlantLods);
            var duckweed2 = new Layer(duckweedLods2, duckweedMaterials, LowPlantLods);
            var cattails = new Layer(cattailLods, new[] { NewMaterial("CattailLeaf", CattailLeafColor, 1f, ReedSway, StemFlutter),
                NewMaterial("CattailHead", CattailHeadColor, 1f, ReedSway, StemFlutter) }, ReedLods);
            var reeds = new Layer(reedLods, new[] { NewMaterial("Reed", ReedColor, 1f, ReedSway, StemFlutter), NewMaterial("ReedPlume", ReedPlumeColor, 1f, ReedSway, StemFlutter) }, ReedLods);
            var sedges = new Layer(sedgeLods, new[] { NewMaterial("Sedge", SedgeColor, 1f, SedgeSway, StemFlutter), NewMaterial("SedgeBase", SedgeBaseColor, 1f, SedgeSway, StemFlutter) }, LowPlantLods);
            var ferns = new Layer(fernLods, new[] { NewMaterial("Fern", FernColor, 1f, FernSway, StemFlutter) }, LowPlantLods);

            int n = MapData.Resolution;
            // Dla lądu: jak daleko do wody stojącej (i jakiego mokradła). Dla wody: jak daleko do brzegu.
            var toWater = Distance(map, i => StillWaterOf(map, i), out var waterKind);
            var toShore = Distance(map, i => map.StillWater[i] <= 0, out _);

            var random = new System.Random(map.Seed + 313);
            const float block = 2f;
            // Bez mokradeł zostaje tylko trzcina nad rzekami.
            float wetlandsTo = map.Wetlands.Count > 0 ? MapData.SizeMeters : 0;
            for (float bz = 0; bz < wetlandsTo; bz += block)
            for (float bx = 0; bx < MapData.SizeMeters; bx += block)
            {
                float x = bx + (float)random.NextDouble() * block, z = bz + (float)random.NextDouble() * block;
                float chance = (float)random.NextDouble(), pick = (float)random.NextDouble();
                float size = 0.8f + (float)random.NextDouble() * 0.4f;
                float angle = (float)random.NextDouble() * 360f;
                int cx = Mathf.Min((int)x, n - 1), cz = Mathf.Min((int)z, n - 1);
                int i = MapData.Index(cx, cz);
                if (map.WaterDepth[i] > 0 || toWater[i] > 16f && map.Wetland[i] != WetlandKind.AlderCarr)
                    continue;
                var rotation = Quaternion.Euler(0, angle, 0);
                float ground = map.HeightAt(x, z);

                if (StillWaterOf(map, i))
                {
                    // --- W wodzie.
                    var kind = map.Wetland[i];
                    float depth = map.StillWater[i], shore = toShore[i];
                    float surface = map.Heights[i] + depth;
                    var onSurface = new Vector3(x, surface + 0.03f, z);
                    // Trzcina wchodzi do płytkiej wody przy brzegu (pas z przerwami; szerszy w płytkich zatokach jezior).
                    if (ReedHere(kind, x, z, depth, out float reach) && shore <= reach && depth < 0.9f && chance < 0.75f)
                    {
                        var at = new Vector3(x, ground - 0.1f, z);
                        reeds.Add(at, Matrix4x4.TRS(at, rotation, new Vector3(1.4f, 2.6f, 1.4f) * size), 2.6f * size + depth);
                        continue;
                    }
                    bool openPond = kind == WetlandKind.Oxbow || kind == WetlandKind.Pond || kind == WetlandKind.Swamp;
                    // Pałka: kępy w płytkiej wodzie tuż przy brzegu.
                    if (openPond && depth < 0.5f && shore < 3f && chance < 0.6f
                        && Noise.Fbm(x / 12f, z / 12f, 321, 2) > 0.5f)
                    {
                        var at = new Vector3(x, ground - 0.1f, z);
                        cattails.Add(at, Matrix4x4.TRS(at, rotation, new Vector3(1.2f, 1.9f, 1.2f) * size), 1.9f * size);
                        continue;
                    }
                    // Grzybienie i grążele: spokojna, trochę głębsza woda, nie przy samym brzegu.
                    if (openPond && depth > 0.45f && shore > 3f && chance < 0.4f
                        && Noise.Fbm(x / 20f, z / 20f, 322, 2) > 0.52f)
                    {
                        var scale = new Vector3(3.6f, 1.4f, 3.6f) * size;
                        if (pick < 0.25f)
                            (cluster != null && VariantAt(x, z) % 2 == 0 ? pinkLilies : whiteLilies).Add(onSurface, Matrix4x4.TRS(onSurface, rotation, scale), 3.6f);
                        else if (pick < 0.4f)
                            yellowLilies.Add(onSurface, Matrix4x4.TRS(onSurface, rotation, scale), 3.6f);
                        else
                            lilies.Add(onSurface, Matrix4x4.TRS(onSurface, rotation, scale), 3.6f);
                        continue;
                    }
                    // Rzęsa: małe, osłonięte oczka (olsy, małe oczka bagna), czasem zakątki stawów.
                    // Kożuch nie zakrywa całego oczka: wiatr spycha go w płaty, a między nimi zostają pasy wolnej wody
                    // (szum co ok. 15 m); najgęściej przy brzegu, gdzie jest osłonięty.
                    float drift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.36f, 0.56f, Noise.Fbm(x / 15f, z / 15f, 325, 2)));
                    float sheltered = shore < 3f ? 1f : 0.55f;
                    float duck = kind == WetlandKind.AlderCarr ? 0.75f * drift * sheltered
                        : kind == WetlandKind.Swamp && shore < 2.5f ? 0.35f * drift
                        : kind == WetlandKind.Pond && shore < 2f && Noise.Fbm(x / 25f, z / 25f, 323, 2) > 0.6f ? 0.3f : 0f;
                    if (chance < duck)
                    {
                        // Płaty różnej wielkości, trochę wydłużone (los z hasha miejsca, żeby nie ruszać reszty roślin).
                        uint hash = Noise.Hash(map.Seed + 326, (int)(x * 16), (int)(z * 16));
                        float stretch = 0.75f + (hash & 0xFF) / 255f * 0.6f;
                        var scale = new Vector3(4.2f * stretch, 1f, 4.2f / Mathf.Sqrt(stretch)) * size;
                        var at = onSurface + Vector3.down * 0.02f;
                        (((hash >> 8) & 1) == 0 ? duckweed : duckweed2).Add(at, Matrix4x4.TRS(at, rotation, scale), 4.6f);
                    }
                    continue;
                }

                // --- Na lądzie.
                if (map.Types[i] == TerrainType.Mountain || map.Types[i] == TerrainType.Peak)
                    continue;
                var near = waterKind[i];
                float dry = toWater[i];
                // Trzcina na mokrym gruncie tuż nad wodą (dalsza część pasa).
                if (ReedHere(near, x, z, 0.3f, out float landReach) && dry <= landReach * 0.35f && chance < 0.7f)
                {
                    var at = new Vector3(x, ground - 0.1f, z);
                    reeds.Add(at, Matrix4x4.TRS(at, rotation, new Vector3(1.4f, 2.4f, 1.4f) * size), 2.4f * size);
                    continue;
                }
                // Turzyce: mokry grunt tuż nad wodą, między oczkami (bagno), trochę na skraju starorzeczy.
                float sedge = map.Wetland[i] == WetlandKind.Swamp ? (dry < 6f ? 0.35f : 0.1f)
                    : near == WetlandKind.Oxbow && dry < 4f ? 0.08f : 0f;
                if (chance < sedge)
                {
                    var at = new Vector3(x, ground - 0.05f, z);
                    AddOnSlope(sedges, map, at, rotation.eulerAngles.y, new Vector3(1.4f, 1.1f, 1.4f) * size, 1.4f);
                    continue;
                }
                // Paprocie: pod olchami w olsach.
                if (map.Wetland[i] == WetlandKind.AlderCarr && chance < 0.3f)
                {
                    var at = new Vector3(x, ground - 0.05f, z);
                    AddOnSlope(ferns, map, at, rotation.eulerAngles.y, new Vector3(1.9f, 1.3f, 1.9f) * size, 1.9f);
                }
            }
            AddRiverReeds(map, reeds);
            Finish(lilies);
            Finish(whiteLilies);
            Finish(pinkLilies);
            Finish(yellowLilies);
            Finish(duckweed);
            Finish(duckweed2);
            Finish(cattails);
            Finish(reeds);
            Finish(sedges);
            Finish(ferns);
        }

        // [decyzja gracza] Trzcina nad rzekami: wzdłuż spokojnych odcinków, po wewnętrznej stronie zakoli, gdzie nurt
        // jest słaby. Nad rwącymi odcinkami jej nie ma. [sposób i liczby: propozycja Claude]
        //   - rwący odcinek: lustro opada stromo (od ok. 4 m na km trzciny ubywa, od ok. 9 m na km nie ma jej wcale)
        //     albo do wodospadu jest mniej niż ok. 80 m,
        //   - wewnętrzny brzeg zakola (tam, gdzie odkłada się żwir i muł) porasta gęsto, im ciaśniejsze zakole, tym
        //     szerszy pas; na prostych, spokojnych odcinkach rzadkie kępy po obu brzegach; zewnętrzny brzeg zakola
        //     (podmywany, z szybkim nurtem) jest goły,
        //   - kępa stoi w płytkiej wodzie przy brzegu (do ok. 0,8 m) albo na niskim brzegu (do ok. 2 m nad wodą),
        //   - pas ma przerwy (szum co ok. 50 m).
        void AddRiverReeds(MapData map, Layer reeds)
        {
            var random = new System.Random(map.Seed + 317);
            int n = MapData.Resolution;
            const float step = 4f;   // m między punktami koryta (RiverShape.Step)
            foreach (var river in map.Rivers)
            {
                var p = river.Points;
                int count = p.Count;
                for (int i = 1; i < count - 1; i++)
                {
                    float hw = river.HalfWidths[i];
                    int k = Mathf.Clamp(Mathf.RoundToInt(hw * 1.5f / step), 2, 8);
                    if (i - k < 0 || i + k >= count)
                        continue;
                    // Spadek lustra na ok. ±40 m.
                    int s = Mathf.Min(10, Mathf.Min(i, count - 1 - i));
                    float drop = Mathf.Abs(river.Levels[i - s] - river.Levels[i + s]) / (2 * s * step);
                    float calm = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.004f, 0.009f, drop));
                    foreach (int fall in river.FallIndices)
                        if (Mathf.Abs(fall - i) * step < 80f)
                            calm = 0;

                    if (calm <= 0)
                        continue;

                    var a = p[i - k];
                    var b = p[i];
                    var c = p[i + k];
                    var d0 = new Vector2(b.X - a.X, b.Y - a.Y);
                    var d1 = new Vector2(c.X - b.X, c.Y - b.Y);
                    float turn = Mathf.Atan2(d0.x * d1.y - d0.y * d1.x, Vector2.Dot(d0, d1));   // > 0: skręt w lewo
                    float bend = Mathf.Abs(turn) / (2 * k * step) * hw;                         // szerokość / promień zakola
                    float inner = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.02f, 0.08f, bend));
                    var dir = (d0.normalized + d1.normalized).normalized;
                    var left = new Vector2(-dir.y, dir.x);

                    for (int sideIndex = 0; sideIndex < 2; sideIndex++)
                    {
                        float side = sideIndex == 0 ? 1f : -1f;
                        bool innerSide = turn * side > 0;
                        float density = innerSide ? 0.1f + 0.9f * inner : 0.1f * (1 - inner);
                        float reach = 3f + 5f * (innerSide ? inner : 0f);   // m od brzegu na ląd
                        for (int t = 0; t < 5; t++)
                        {
                            float chance = (float)random.NextDouble();
                            float along = ((float)random.NextDouble() - 0.5f) * step;
                            float across = hw - Mathf.Min(2.5f, hw * 0.5f) + (float)random.NextDouble() * (Mathf.Min(2.5f, hw * 0.5f) + reach);
                            float size = 0.8f + (float)random.NextDouble() * 0.4f;
                            float angle = (float)random.NextDouble() * 360f;
                            float x = b.X + dir.x * along + left.x * side * across;
                            float z = b.Y + dir.y * along + left.y * side * across;
                            float belt = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.33f, 0.5f, Noise.Fbm(x / 50f, z / 50f, 327, 2)));
                            if (chance > density * calm * belt)
                                continue;
                            if (x < 0 || z < 0 || x >= n || z >= n)
                                continue;
                            int cell = MapData.Index((int)x, (int)z);
                            var type = map.Types[cell];
                            if (type == TerrainType.Mountain || type == TerrainType.Peak || map.StillWater[cell] > 0
                                || map.Ground[cell] == GroundKind.Rock)
                                continue;
                            float ground = map.HeightAt(x, z);
                            if (map.WaterDepth[cell] > 0.8f)
                                continue;                       // za głęboko
                            if (map.WaterDepth[cell] <= 0 && ground - river.Levels[i] > 2.2f)
                                continue;                       // wysoki, suchy brzeg
                            var at = new Vector3(x, ground - 0.1f, z);
                            float height = 2.5f * size;
                            reeds.Add(at, Matrix4x4.TRS(at, Quaternion.Euler(0, angle, 0), new Vector3(1.4f, height, 1.4f)), height);
                        }
                    }
                }
            }
        }

        // Czy przy tej wodzie rośnie trzcina i jak szeroki jest pas (m od brzegu w głąb wody; na lądzie jego część).
        // Pas ma przerwy (szum co ok. 60 m); przy jeziorze tylko w płytkiej wodzie i szerszy w płytkich zatokach.
        static bool ReedHere(WetlandKind kind, float x, float z, float depth, out float reach)
        {
            reach = 0;
            if (kind != WetlandKind.Oxbow && kind != WetlandKind.Lake && kind != WetlandKind.Swamp)
                return false;
            float belt = Noise.Fbm(x / 60f, z / 60f, 324, 2);
            if (belt < 0.35f)
                return false;
            reach = 3f + 12f * Mathf.InverseLerp(0.35f, 0.7f, belt);
            if (kind == WetlandKind.Lake)
                reach *= Mathf.Clamp01(1.2f - depth);   // głębiej trzciny nie ma
            else if (kind == WetlandKind.Swamp)
                reach *= 0.8f;                          // oczka bagna są mniejsze
            return reach > 1f;
        }

        // --- Bryły ---------------------------------------------------------------------------------

        // Liść lub źdźbło: wąski, wygięty pasek od nasady do czubka (obie strony widoczne).
        static void Blade(MeshBuilder b, int submesh, Vector3 root, Vector3 tip, Vector3 bend, float width, int segments)
        {
            var axis = tip - root;
            var side = Vector3.Cross(axis, Vector3.up);
            if (side.sqrMagnitude < 1e-6f)
                side = Vector3.right;
            side = side.normalized;
            Vector3 Point(float t) => root + axis * t + bend * (t * t);
            for (int s = 0; s < segments; s++)
            {
                float t0 = s / (float)segments, t1 = (s + 1) / (float)segments;
                float w0 = width * (1 - t0), w1 = width * (1 - t1);
                Vector3 a = Point(t0) - side * w0, c = Point(t0) + side * w0;
                Vector3 p = Point(t1) - side * w1, q = Point(t1) + side * w1;
                b.Triangle(submesh, a, p, c);
                b.Triangle(submesh, c, p, q);
                b.Triangle(submesh, a, c, p);
                b.Triangle(submesh, c, q, p);
            }
        }

        // Liście grzybieni: kilka płaskich, okrągłych liści z wcięciem na tafli; z kwiatem (submesh 1) albo bez.
        static Mesh BuildLilyPads(int lod, bool flower)
        {
            var b = new MeshBuilder();
            var random = new System.Random(51);
            int pads = lod == 0 ? 6 : 4, sides = lod == 0 ? 9 : 6;
            for (int k = 0; k < pads; k++)
            {
                float a = k * 2.4f + (float)random.NextDouble() * 0.6f;
                float d = 0.1f + 0.33f * Mathf.Sqrt((k + 0.5f) / pads);
                var center = new Vector3(Mathf.Cos(a) * d, 0.004f * k, Mathf.Sin(a) * d);
                float r = 0.09f + (float)random.NextDouble() * 0.07f;
                float notch = (float)random.NextDouble() * Mathf.PI * 2;
                for (int s = 0; s < sides; s++)
                {
                    // Wcięcie: jeden wycinek koła pominięty.
                    if (s == 0)
                        continue;
                    float a0 = notch + s / (float)sides * Mathf.PI * 2, a1 = notch + (s + 1) / (float)sides * Mathf.PI * 2;
                    var p0 = center + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * r;
                    var p1 = center + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * r;
                    b.Triangle(0, center, p1, p0);
                }
            }
            if (flower)
            {
                // Kwiat: kielich z płatków uniesionych ku górze.
                var c = new Vector3(0.05f, 0.02f, -0.04f);
                int petals = lod == 0 ? 8 : 5;
                for (int k = 0; k < petals; k++)
                {
                    float a = k * Mathf.PI * 2 / petals;
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var across = new Vector3(-dir.z, 0, dir.x);
                    var tip = c + dir * 0.07f + Vector3.up * 0.06f;
                    b.Triangle(1, c, c + dir * 0.03f + across * 0.025f, tip);
                    b.Triangle(1, c, tip, c + dir * 0.03f - across * 0.025f);
                    b.Triangle(1, c, tip, c + dir * 0.03f + across * 0.025f);
                    b.Triangle(1, c, c + dir * 0.03f - across * 0.025f, tip);
                }
            }
            return b.Build("LilyPads" + lod + (flower ? "F" : ""));
        }

        // Rzęsa: kożuch z tysięcy drobnych listków na tafli (decyzja gracza: dokładniej). [wygląd: propozycja Claude]
        //   - kilka zachodzących na siebie płatów o postrzępionym, falistym brzegu, między nimi pasy wolnej wody,
        //   - na kożuchu plamki jaśniejszych (młodych) i ciemniejszych listków, żeby nie był jednolitą płachtą,
        //   - wokół brzegu kożucha rozsypane pojedyncze listki w grupkach po 2–4, jak u prawdziwej rzęsy,
        //   - każdy listek to mały owal lekko uniesiony nad taflą.
        // Część 0: zieleń kożucha, 1: jaśniejsze listki, 2: ciemniejsze. Z daleka (lod 1) tylko zarys i mniej listków.
        static Mesh BuildDuckweed(int lod, int variant)
        {
            var b = new MeshBuilder();
            var random = new System.Random(52 + variant * 31);
            float Rand(float min, float max) => min + (float)random.NextDouble() * (max - min);

            // Płaty kożucha: jeden duży i kilka mniejszych, przesuniętych na boki.
            int blobs = 3 + variant + (lod == 0 ? 1 : 0);
            var centers = new Vector2[blobs];
            var radii = new float[blobs];
            var phase = new float[blobs * 3];
            for (int k = 0; k < blobs; k++)
            {
                float a = Rand(0, Mathf.PI * 2), d = k == 0 ? 0 : Rand(0.2f, 0.36f);
                centers[k] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                radii[k] = k == 0 ? Rand(0.22f, 0.27f) : Rand(0.09f, 0.17f);
                for (int j = 0; j < 3; j++)
                    phase[k * 3 + j] = Rand(0, Mathf.PI * 2);
            }
            // Promień płatu w kierunku a: falisty (zatoki i wypustki) i postrzępiony (drobne ząbki z listków).
            float Edge(int k, float a, int s) => radii[k]
                * (1 + 0.22f * Mathf.Sin(2 * a + phase[k * 3]) + 0.13f * Mathf.Sin(3 * a + phase[k * 3 + 1])
                     + 0.07f * Mathf.Sin(7 * a + phase[k * 3 + 2]))
                * (lod == 0 ? 1 + ((s * 7919 + k * 104729) % 11 - 5) * 0.012f : 1);

            int sides = lod == 0 ? 36 : 12;
            for (int k = 0; k < blobs; k++)
            {
                var c = new Vector3(centers[k].x, 0.001f * k, centers[k].y);
                for (int s = 0; s < sides; s++)
                {
                    float a0 = s / (float)sides * Mathf.PI * 2, a1 = (s + 1) / (float)sides * Mathf.PI * 2;
                    var p0 = c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * Edge(k, a0, s);
                    var p1 = c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * Edge(k, a1, s + 1);
                    b.Triangle(0, c, p1, p0);
                }
            }

            // Pojedynczy listek: mały owal (sześciokąt) lekko nad taflą.
            void Frond(int submesh, Vector3 at, float size, float angle)
            {
                var along = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * size;
                var across = new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle)) * size * 0.7f;
                var ring = new Vector3[6];
                for (int s = 0; s < 6; s++)
                {
                    float a = s / 6f * Mathf.PI * 2;
                    ring[s] = at + along * Mathf.Cos(a) + across * Mathf.Sin(a);
                }
                for (int s = 0; s < 6; s++)
                    b.Triangle(submesh, at, ring[(s + 1) % 6], ring[s]);
            }

            // Plamki na kożuchu: jaśniejsze i ciemniejsze grupki listków.
            int spots = lod == 0 ? 170 : 0;
            for (int q = 0; q < spots; q++)
            {
                int k = random.Next(blobs);
                float a = Rand(0, Mathf.PI * 2), r = Mathf.Sqrt(Rand(0, 1)) * Edge(k, a, 0) * 0.92f;
                var at = new Vector3(centers[k].x + Mathf.Cos(a) * r, 0.006f, centers[k].y + Mathf.Sin(a) * r);
                int sub = random.NextDouble() < 0.6 ? 1 : 2;
                int group = 1 + random.Next(3);
                for (int g = 0; g < group; g++)
                    Frond(sub, at + new Vector3(Rand(-0.012f, 0.012f), 0.0005f * g, Rand(-0.012f, 0.012f)), Rand(0.006f, 0.011f), Rand(0, Mathf.PI));
            }

            // Listki rozsypane wokół brzegu kożucha i w przerwach między płatami.
            int loose = lod == 0 ? 140 : 30;
            for (int q = 0; q < loose; q++)
            {
                int k = random.Next(blobs);
                float a = Rand(0, Mathf.PI * 2);
                // Gęściej tuż przy brzegu, rzadziej dalej.
                float r = Edge(k, a, 0) * (1.02f + 0.55f * Mathf.Pow(Rand(0, 1), 2));
                var at = new Vector3(centers[k].x + Mathf.Cos(a) * r, 0.003f, centers[k].y + Mathf.Sin(a) * r);
                int group = 2 + random.Next(3);
                int sub = random.NextDouble() < 0.3 ? 1 : 0;
                float size = lod == 0 ? Rand(0.007f, 0.012f) : Rand(0.012f, 0.02f);
                for (int g = 0; g < group; g++)
                {
                    float ga = Rand(0, Mathf.PI * 2);
                    Frond(sub, at + new Vector3(Mathf.Cos(ga), 0, Mathf.Sin(ga)) * size * 1.3f * g, size, ga);
                }
            }
            return b.Build("Duckweed" + lod + "_" + variant);
        }

        // Pałka: kępa długich, wąskich liści i kilka łodyg z brązową kolbą.
        static Mesh BuildCattail(int lod)
        {
            var b = new MeshBuilder();
            var random = new System.Random(53);
            int leaves = lod == 0 ? 9 : 5;
            for (int k = 0; k < leaves; k++)
            {
                float a = k * 2.4f, r = 0.05f + (float)random.NextDouble() * 0.1f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float h = 0.75f + (float)random.NextDouble() * 0.25f;
                Blade(b, 0, dir * r, dir * (r + 0.08f) + Vector3.up * h, dir * (0.12f + (float)random.NextDouble() * 0.1f),
                      0.03f, lod == 0 ? 3 : 2);
            }
            int stems = lod == 0 ? 3 : 2;
            for (int k = 0; k < stems; k++)
            {
                float a = k * 2.1f + 0.5f;
                var foot = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.06f;
                float top = 0.88f + k * 0.06f;
                b.Limb(0, 3, foot, foot + Vector3.up * top, 0.008f, 0.006f);
                b.Limb(1, lod == 0 ? 6 : 4, foot + Vector3.up * (top - 0.16f), foot + Vector3.up * (top - 0.02f), 0.028f, 0.026f);
            }
            return b.Build("Cattail" + lod);
        }

        // Trzcina: gęsta kępa wysokich, cienkich źdźbeł z brunatnymi wiechami na czubkach.
        static Mesh BuildReed(int lod)
        {
            var b = new MeshBuilder();
            var random = new System.Random(54);
            int stems = lod == 0 ? 14 : lod == 1 ? 8 : 4;
            for (int k = 0; k < stems; k++)
            {
                float a = k * 2.39996f, r = 0.4f * Mathf.Sqrt((k + 0.5f) / stems);
                var foot = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                float h = 0.8f + (float)random.NextDouble() * 0.2f;
                var lean = new Vector3((float)random.NextDouble() - 0.5f, 0, (float)random.NextDouble() - 0.5f) * 0.12f
                           + new Vector3(0.06f, 0, 0.04f);
                Blade(b, 0, foot, foot + Vector3.up * h, lean, 0.012f, lod == 0 ? 3 : 2);
                if (lod < 2)
                {
                    // Wiecha: miotełka zwisająca lekko z wiatrem.
                    var tip = foot + Vector3.up * h + lean;
                    Blade(b, 1, tip + Vector3.down * 0.02f, tip + Vector3.up * 0.1f + new Vector3(0.05f, 0, 0.03f),
                          new Vector3(0.03f, -0.02f, 0.02f), 0.035f, 1);
                }
                if (lod == 0 && k % 3 == 0)
                {
                    // Liść odchodzący od źdźbła w bok.
                    var at = foot + Vector3.up * h * 0.45f + lean * 0.2f;
                    var dir = new Vector3(Mathf.Cos(a + 1.3f), 0, Mathf.Sin(a + 1.3f));
                    Blade(b, 0, at, at + dir * 0.22f + Vector3.up * 0.12f, Vector3.down * 0.06f, 0.02f, 2);
                }
            }
            return b.Build("Reed" + lod);
        }

        // Kępa turzyc: niski kopczyk starych liści i pęk łukowato opadających źdźbeł.
        static Mesh BuildSedge(int lod)
        {
            var b = new MeshBuilder();
            var random = new System.Random(55);
            b.Blob(1, new Vector3(0, 0.05f, 0), new Vector3(0.32f, 0.18f, 0.32f), 56, false, 0.4f);
            int blades = lod == 0 ? 18 : 8;
            for (int k = 0; k < blades; k++)
            {
                float a = k * 2.39996f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float h = 0.7f + (float)random.NextDouble() * 0.3f;
                var root = dir * 0.12f + Vector3.up * 0.15f;
                Blade(b, 0, root, root + dir * 0.25f + Vector3.up * h, dir * 0.35f + Vector3.down * 0.35f, 0.025f, lod == 0 ? 3 : 2);
            }
            return b.Build("Sedge" + lod);
        }

        // Paproć: rozeta łukowato wygiętych liści, każdy z listkami po obu stronach osi.
        static Mesh BuildFern(int lod)
        {
            var b = new MeshBuilder();
            int fronds = lod == 0 ? 8 : 5;
            for (int k = 0; k < fronds; k++)
            {
                float a = k * Mathf.PI * 2 / fronds + (k % 2) * 0.2f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var across = new Vector3(-dir.z, 0, dir.x);
                Vector3 Point(float t) => dir * (0.45f * t) + Vector3.up * (0.9f * t - 0.55f * t * t);
                int leaflets = lod == 0 ? 7 : 4;
                for (int s = 0; s < leaflets; s++)
                {
                    float t0 = s / (float)leaflets, t1 = (s + 1) / (float)leaflets;
                    float w = 0.12f * Mathf.Sin(Mathf.PI * (t0 * 0.85f + 0.12f));
                    var p0 = Point(t0);
                    var p1 = Point(t1);
                    var mid = (p0 + p1) * 0.5f;
                    foreach (float sideSign in new[] { 1f, -1f })
                    {
                        var leaf = mid + across * (w * sideSign) + Vector3.down * 0.03f;
                        b.Triangle(0, p0, leaf, p1);
                        b.Triangle(0, p0, p1, leaf);
                    }
                }
            }
            return b.Build("Fern" + lod);
        }
    }
}

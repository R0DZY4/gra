// Rośliny mokradeł (decyzja gracza: rodzaje, głębokość i miejsca; liczby i wygląd: propozycja Claude).
//   - grzybienie i grążele: liście i kwiaty na tafli spokojnej, trochę głębszej wody, nie przy samym brzegu:
//     starorzecza, stawy, większe oczka bagna. Nie na rzekach (prąd by je zniósł),
//   - rzęsa wodna: jasnozielony kożuch na tafli małych, osłoniętych oczek: oczka w olsach, małe oczka bagna,
//     czasem zakątki stawów,
//   - pałka wodna: kępy w płytkiej wodzie tuż przy brzegu starorzeczy, stawów i oczek bagna,
//   - trzcina: zwarty pas 3–15 m od płytkiej wody przy brzegu po mokry grunt nad wodą: starorzecza,
//     jeziora (najszerzej w płytkich zatokach), oczka bagna; pas ma przerwy,
//   - kępy turzyc: mokry grunt tuż nad wodą, między oczkami; głównie bagno, trochę skraj starorzeczy,
//   - paprocie: wilgotny, zacieniony grunt pod olchami w olsach, nie w wodzie.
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
        static readonly Color DuckweedColor = new Color32(118, 160, 58, 255);   // jasna, żółtawa zieleń
        static readonly Color CattailLeafColor = new Color32(84, 112, 56, 255);
        static readonly Color CattailHeadColor = new Color32(92, 62, 40, 255);  // brązowa kolba
        static readonly Color ReedColor = new Color32(128, 136, 74, 255);       // zielonożółte źdźbła
        static readonly Color ReedPlumeColor = new Color32(150, 122, 96, 255);  // brunatne wiechy
        static readonly Color SedgeColor = new Color32(88, 108, 54, 255);
        static readonly Color SedgeBaseColor = new Color32(84, 74, 50, 255);    // stare, suche liście u nasady
        static readonly Color FernColor = new Color32(70, 118, 48, 255);

        static readonly float[] ReedLods = { 120f, 500f, 900f };
        static readonly float[] LowPlantLods = { 70f, 260f };

        Mesh[] lilyLods, lilyFlowerLods, duckweedLods, cattailLods, reedLods, sedgeLods, fernLods;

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
            if (map.Wetlands.Count == 0)
                return;

            lilyLods ??= new[] { Own(BuildLilyPads(0, false)), Own(BuildLilyPads(1, false)) };
            lilyFlowerLods ??= new[] { Own(BuildLilyPads(0, true)), Own(BuildLilyPads(1, true)) };
            duckweedLods ??= new[] { Own(BuildDuckweed(0)), Own(BuildDuckweed(1)) };
            cattailLods ??= new[] { Own(BuildCattail(0)), Own(BuildCattail(1)) };
            reedLods ??= new[] { Own(BuildReed(0)), Own(BuildReed(1)), Own(BuildReed(2)) };
            sedgeLods ??= new[] { Own(BuildSedge(0)), Own(BuildSedge(1)) };
            fernLods ??= new[] { Own(BuildFern(0)), Own(BuildFern(1)) };

            var pad = NewMaterial("LilyPad", PadColor, 1f);
            var lilies = new Layer(lilyLods, new[] { pad }, LowPlantLods);
            var whiteLilies = new Layer(lilyFlowerLods, new[] { pad, NewMaterial("LilyWhite", LilyWhiteColor, 1f) }, LowPlantLods);
            var yellowLilies = new Layer(lilyFlowerLods, new[] { pad, NewMaterial("LilyYellow", LilyYellowColor, 1f) }, LowPlantLods);
            var duckweed = new Layer(duckweedLods, new[] { NewMaterial("Duckweed", DuckweedColor, 1f) }, LowPlantLods);
            var cattails = new Layer(cattailLods, new[] { NewMaterial("CattailLeaf", CattailLeafColor, 1f),
                NewMaterial("CattailHead", CattailHeadColor, 1f) }, ReedLods);
            var reeds = new Layer(reedLods, new[] { NewMaterial("Reed", ReedColor, 1f), NewMaterial("ReedPlume", ReedPlumeColor, 1f) }, ReedLods);
            var sedges = new Layer(sedgeLods, new[] { NewMaterial("Sedge", SedgeColor, 1f), NewMaterial("SedgeBase", SedgeBaseColor, 1f) }, LowPlantLods);
            var ferns = new Layer(fernLods, new[] { NewMaterial("Fern", FernColor, 1f) }, LowPlantLods);

            int n = MapData.Resolution;
            // Dla lądu: jak daleko do wody stojącej (i jakiego mokradła). Dla wody: jak daleko do brzegu.
            var toWater = Distance(map, i => StillWaterOf(map, i), out var waterKind);
            var toShore = Distance(map, i => map.StillWater[i] <= 0, out _);

            var random = new System.Random(map.Seed + 313);
            const float block = 2f;
            for (float bz = 0; bz < MapData.SizeMeters; bz += block)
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
                            whiteLilies.Add(onSurface, Matrix4x4.TRS(onSurface, rotation, scale), 3.6f);
                        else if (pick < 0.4f)
                            yellowLilies.Add(onSurface, Matrix4x4.TRS(onSurface, rotation, scale), 3.6f);
                        else
                            lilies.Add(onSurface, Matrix4x4.TRS(onSurface, rotation, scale), 3.6f);
                        continue;
                    }
                    // Rzęsa: małe, osłonięte oczka (olsy, małe oczka bagna), czasem zakątki stawów.
                    float duck = kind == WetlandKind.AlderCarr ? 0.7f
                        : kind == WetlandKind.Swamp && shore < 2.5f ? 0.3f
                        : kind == WetlandKind.Pond && shore < 2f && Noise.Fbm(x / 25f, z / 25f, 323, 2) > 0.6f ? 0.3f : 0f;
                    if (chance < duck)
                    {
                        var scale = new Vector3(4.2f, 1f, 4.2f) * size;
                        duckweed.Add(onSurface + Vector3.down * 0.02f, Matrix4x4.TRS(onSurface + Vector3.down * 0.02f, rotation, scale), 4.2f);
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
                    sedges.Add(at, Matrix4x4.TRS(at, rotation, new Vector3(1.4f, 1.1f, 1.4f) * size), 1.4f);
                    continue;
                }
                // Paprocie: pod olchami w olsach.
                if (map.Wetland[i] == WetlandKind.AlderCarr && chance < 0.3f)
                {
                    var at = new Vector3(x, ground - 0.05f, z);
                    ferns.Add(at, Matrix4x4.TRS(at, rotation, new Vector3(1.9f, 1.3f, 1.9f) * size), 1.9f);
                }
            }
            Finish(lilies);
            Finish(whiteLilies);
            Finish(yellowLilies);
            Finish(duckweed);
            Finish(cattails);
            Finish(reeds);
            Finish(sedges);
            Finish(ferns);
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

        // Rzęsa: płaski, nieregularny płat (kożuch) na tafli.
        static Mesh BuildDuckweed(int lod)
        {
            var b = new MeshBuilder();
            var random = new System.Random(52);
            int sides = lod == 0 ? 14 : 8;
            var pts = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2;
                float r = 0.32f + (float)random.NextDouble() * 0.18f;
                pts[s] = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            }
            for (int s = 0; s < sides; s++)
                b.Triangle(0, Vector3.zero, pts[(s + 1) % sides], pts[s]);
            return b.Build("Duckweed" + lod);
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

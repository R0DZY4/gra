// Testy generatora mapy: powtarzalność z ziarna i zasady grywalności z sekcji 5.2 dokumentu.
using NUnit.Framework;
using Osada.Simulation.Map;

namespace Osada.Simulation.Tests
{
    public class MapGeneratorTests
    {
        static readonly int[] Seeds = { 1, 777, 99999 };

        [Test]
        public void BackdropMeetsMapAtBorder()
        {
            var map = MapGenerator.Generate(42);
            var near = MapBackdrop.Build(Surroundings.Create(map), 4096f, 513);
            for (float t = 0; t <= MapData.SizeMeters; t += near.Spacing)
            {
                Assert.AreEqual(map.HeightAt(t, 0), near.HeightAt(t, 0), 0.01f);
                Assert.AreEqual(map.HeightAt(0, t), near.HeightAt(0, t), 0.01f);
                Assert.AreEqual(map.HeightAt(MapData.SizeMeters, t), near.HeightAt(MapData.SizeMeters, t), 0.01f);
            }
            // Pod mapą okolica jest schowana niżej niż teren mapy.
            Assert.Less(near.HeightAt(1000, 1000), map.HeightAt(1000, 1000));
        }

        // Wodospady i kaskady też są zawsze takie same z tego samego ziarna.
        [Test]
        public void SameSeedGivesSameWaterfalls([Values(28, 22)] int seed)
        {
            var a = MapGenerator.Generate(seed);
            var b = MapGenerator.Generate(seed);
            Assert.AreEqual(a.Waterfalls.Count, b.Waterfalls.Count);
            for (int k = 0; k < a.Waterfalls.Count; k++)
            {
                Assert.AreEqual(a.Waterfalls[k].Kind, b.Waterfalls[k].Kind);
                Assert.AreEqual(a.Waterfalls[k].Steps, b.Waterfalls[k].Steps);
            }
            Assert.AreEqual(a.Heights, b.Heights);
            Assert.AreEqual(a.WaterDepth, b.WaterDepth);
        }

        [Test]
        public void SameSeedGivesSameMap()
        {
            var a = MapGenerator.Generate(4321);
            var b = MapGenerator.Generate(4321);
            Assert.AreEqual(a.Attempt, b.Attempt);
            Assert.AreEqual(a.Heights, b.Heights);
            Assert.AreEqual(a.Types, b.Types);
            Assert.AreEqual(a.Trees.Count, b.Trees.Count);
            Assert.AreEqual(a.Waterfalls.Count, b.Waterfalls.Count);
            Assert.AreEqual(a.StartPosition.X, b.StartPosition.X);
            Assert.AreEqual(a.StartPosition.Y, b.StartPosition.Y);
        }

        // Rodzaje ziemi (decyzja gracza): żyzna łąka jest najczęstsza z otwartych, mokra łąka leży przy rzece,
        // las nie rośnie na piargu ani wrzosowisku, a łęg (wierzby, olchy) tylko na mokrej łące.
        [Test]
        public void GroundKindsFollowTheLand()
        {
            var map = MapGenerator.Generate(777);
            var counts = new int[System.Enum.GetValues(typeof(GroundKind)).Length];
            for (int i = 0; i < map.Ground.Length; i++)
            {
                var g = map.Ground[i];
                counts[(int)g]++;
                if (g == GroundKind.Scree || g == GroundKind.Heath || g == GroundKind.Rock || g == GroundKind.Snow)
                    Assert.AreEqual(0, map.Forest[i], $"las na {g}");
                if (g == GroundKind.RiverBed)
                    Assert.IsTrue(map.Types[i] == TerrainType.DeepWater || map.Types[i] == TerrainType.ShallowWater);
            }
            int fertile = counts[(int)GroundKind.FertileMeadow];
            foreach (var open in new[] { GroundKind.WetMeadow, GroundKind.DryGrassland, GroundKind.Heath })
            {
                Assert.Greater(counts[(int)open], 0, $"brak: {open}");
                Assert.Greater(fertile, counts[(int)open], $"więcej {open} niż żyznej łąki");
            }
            foreach (var tree in map.Trees)
                if (tree.Kind != TreeKind.Alder && tree.Kind < TreeKind.DeadSnag)   // olchy w olsach i uschnięte drzewa to osobny wygląd
                    Assert.AreEqual(tree.Kind == TreeKind.Riparian, map.GroundAt(tree.X, tree.Z) == GroundKind.WetMeadow);
        }

        // Na lądzie nie ma pionowych ścian (decyzja gracza). Na mapie 475646 dolina rzeki robiła kiedyś
        // ścianę wysoką na 37 m, bo przy meandrach zmieniała nagle szerokość.
        [Test]
        public void NoVerticalWallsOnLand([Values(475646, 777)] int seed)
        {
            var map = MapGenerator.Generate(seed);
            const int n = MapData.Resolution;
            for (int z = 0; z < n - 1; z++)
            for (int x = 0; x < n - 1; x++)
            {
                int i = MapData.Index(x, z);
                var t = map.Types[i];
                if (t != TerrainType.Meadow && t != TerrainType.Hill)
                    continue;
                if (NearWaterfall(map, x, z, 50f))
                    continue; // próg skalny wodospadu jest stromy z założenia
                float step = System.Math.Max(System.Math.Abs(map.Heights[i + 1] - map.Heights[i]),
                                             System.Math.Abs(map.Heights[i + n] - map.Heights[i]));
                Assert.Less(step, 5f, $"uskok w ({x}, {z})");
            }
        }

        static bool NearWaterfall(MapData map, int x, int z, float reach)
        {
            foreach (var f in map.Waterfalls)
                if ((f.X - x) * (f.X - x) + (f.Z - z) * (f.Z - z) < reach * reach)
                    return true;
            return false;
        }

        // Wodospad (decyzja gracza): losowo, tylko wygląd, tylko tam, gdzie teren wzdłuż rzeki naturalnie opada.
        // [propozycja Claude] 0–2 na mapę, próg 4–14 m. Na niektórych mapach go nie ma.
        [Test]
        public void WaterfallsAreRandomAndNatural()
        {
            int withFall = 0, without = 0;
            foreach (int seed in new[] { 475646, 777, 23770, 158393, 229664, 1, 2, 3 })
            {
                var map = MapGenerator.Generate(seed);
                Assert.That(map.Waterfalls.Count, Is.InRange(0, 2));
                if (map.Waterfalls.Count > 0) withFall++; else without++;
                foreach (var f in map.Waterfalls)
                {
                    Assert.That(f.Top - f.Bottom, Is.InRange(3.9f, 14.1f), "wysokość całego spadku");
                    // Woda tuż pod progiem płynie dalej rzeką, a teren przy progu jest skałą.
                    int i = MapData.Index((int)(f.X + f.DirX * 6), (int)(f.Z + f.DirZ * 6));
                    Assert.Greater(map.WaterDepth[i], 0, "pod progiem jest rzeka");
                }
            }
            Assert.Greater(withFall, 0, "żadna mapa nie ma wodospadu");
            Assert.Greater(without, 0, "wodospad nie może być wszędzie (jest losowy)");
        }

        // Wodospad ma dwa rodzaje (decyzja gracza 2026-12-29): wysoki próg albo kaskada z trzech progów. Suma progów to cały spadek.
        [Test]
        public void WaterfallStepsGoDownTheRiver([Values(28, 22, 3, 23, 483738)] int seed)
        {
            var map = MapGenerator.Generate(seed);
            Assert.Greater(map.Waterfalls.Count, 0);
            foreach (var f in map.Waterfalls)
            {
                float height = f.Top - f.Bottom;
                Assert.AreEqual(f.Kind == WaterfallKind.Cascade ? 3 : 1, f.Steps.Length);
                if (height > 10f)
                    Assert.AreEqual(WaterfallKind.Plunge, f.Kind, "wysoki spadek to zawsze jeden próg");
                Assert.AreEqual(f.Top, f.Steps[0].Top, 0.001f);
                Assert.AreEqual(f.Bottom, f.Steps[f.Steps.Length - 1].Bottom, 0.001f);
                float sum = 0;
                for (int k = 0; k < f.Steps.Length; k++)
                {
                    var s = f.Steps[k];
                    Assert.Greater(s.Top - s.Bottom, 0.9f, "próg opada");
                    sum += s.Top - s.Bottom;
                    if (k > 0)
                    {
                        var before = f.Steps[k - 1];
                        Assert.AreEqual(before.Bottom, s.Top, 0.001f, "następny próg zaczyna się na lustrze poprzedniego kotła");
                        float along = (s.X - before.X) * before.DirX + (s.Z - before.Z) * before.DirZ;
                        Assert.That(along, Is.InRange(7f, 15f), "następny próg leży niżej w biegu");
                    }
                    // Lustro tuż nad krawędzią i tuż pod nią zgadza się z progiem, w obu miejscach jest woda.
                    foreach (float share in new[] { -0.6f, 0f, 0.6f })
                    {
                        float across = share * (share < 0 ? s.Left : s.Right);
                        AssertWater(map, s.X - s.DirX * 2f - s.DirZ * across, s.Z - s.DirZ * 2f + s.DirX * across, s.Top);
                        AssertWater(map, s.X + s.DirX * 2f - s.DirZ * across, s.Z + s.DirZ * 2f + s.DirX * across, s.Bottom);
                    }
                }
                Assert.AreEqual(height, sum, 0.001f);
            }
        }

        // Rzeka rozszerza się do szerokości progu stopniowo (decyzja gracza 2026-12-29): na ostatnich 16 m żaden brzeg nie odskakuje nagle.
        [Test]
        public void RiverWidensGraduallyBeforeTheWaterfall([Values(28, 22, 3, 23, 11, 483738)] int seed)
        {
            var map = MapGenerator.Generate(seed);
            Assert.Greater(map.Waterfalls.Count, 0);
            foreach (var f in map.Waterfalls)
            {
                var s = f.Steps[0];
                foreach (int side in new[] { -1, 1 })
                {
                    float before = -1;
                    for (float along = -16f; along <= -2f; along += 2f)
                    {
                        float width = 0;
                        for (float c = 0; c < 40f; c += 0.5f)
                        {
                            float x = s.X + s.DirX * along - s.DirZ * side * c, z = s.Z + s.DirZ * along + s.DirX * side * c;
                            if (map.WaterDepth[MapData.Index((int)x, (int)z)] <= 0)
                                break;
                            width = c;
                        }
                        if (before >= 0)
                            Assert.LessOrEqual(width - before, 2f, $"brzeg {side} odskakuje {-along} m przed progiem");
                        before = width;
                    }
                }
            }
        }

        static void AssertWater(MapData map, float x, float z, float level)
        {
            int i = MapData.Index((int)x, (int)z);
            Assert.Greater(map.WaterDepth[i], 0, $"woda w ({x}, {z})");
            Assert.AreEqual(level, map.Heights[i] + map.WaterDepth[i], 0.1f, $"lustro w ({x}, {z})");
        }

        // Woda przy wodospadzie nie wisi nad brzegiem: sucha ziemia tuż obok sięga ponad lustro.
        [Test]
        public void WaterfallBanksHoldTheWater([Values(28, 22, 3, 23, 483738)] int seed)
        {
            var map = MapGenerator.Generate(seed);
            int n = MapData.Resolution, low = 0, checkedCells = 0;
            foreach (var f in map.Waterfalls)
            foreach (var s in f.Steps)
            for (int z = (int)s.Z - 30; z <= (int)s.Z + 30; z++)
            for (int x = (int)s.X - 30; x <= (int)s.X + 30; x++)
            {
                if (x < 1 || z < 1 || x >= n - 1 || z >= n - 1 || map.WaterDepth[MapData.Index(x, z)] <= 0)
                    continue;
                float level = map.Heights[MapData.Index(x, z)] + map.WaterDepth[MapData.Index(x, z)];
                foreach (int j in new[] { MapData.Index(x + 1, z), MapData.Index(x - 1, z), MapData.Index(x, z + 1), MapData.Index(x, z - 1) })
                {
                    if (map.WaterDepth[j] > 0 || map.StillWater[j] > 0)
                        continue;
                    checkedCells++;
                    if (map.Heights[j] < level - 0.05f)
                        low++;
                }
            }
            // Przy samej krawędzi progu ziemia obok leży już po dolnej stronie: kilka komórek na próg.
            Assert.Less(low, checkedCells * 0.05f, $"{low} z {checkedCells} komórek brzegu leży pod lustrem");
        }

        // Mokradła, jeziora i stawy (decyzja gracza): 0–3 starorzeczy, 0–3 olsów, 0–2 jeziora, 0–4 stawy i 0–1 biom bagien, tylko wygląd. Woda stojąca leży tylko na mokradłach,
        // a teren pod nią zostaje łąką, więc ruch i budowanie działają jak wszędzie.
        [Test]
        public void WetlandsAreOnlyLooks()
        {
            int total = 0;
            foreach (int seed in new[] { 1, 777, 99999, 475646 })
            {
                var map = MapGenerator.Generate(seed);
                int oxbows = 0, carrs = 0, lakes = 0, ponds = 0, swamps = 0;
                foreach (var w in map.Wetlands)
                {
                    if (w.Kind == WetlandKind.Oxbow) oxbows++;
                    if (w.Kind == WetlandKind.AlderCarr) carrs++;
                    if (w.Kind == WetlandKind.Lake) lakes++;
                    if (w.Kind == WetlandKind.Pond) ponds++;
                    if (w.Kind == WetlandKind.Swamp) swamps++;
                }
                Assert.That(oxbows, Is.InRange(0, 3));
                Assert.That(carrs, Is.InRange(0, 3));
                Assert.That(lakes, Is.InRange(0, 2));
                Assert.That(ponds, Is.InRange(0, 4));
                Assert.That(swamps, Is.InRange(0, 1));
                total += oxbows + carrs + lakes + ponds + swamps;
                for (int i = 0; i < map.StillWater.Length; i++)
                {
                    if (map.StillWater[i] <= 0)
                        continue;
                    Assert.AreNotEqual(WetlandKind.None, map.Wetland[i]);
                    Assert.AreEqual(TerrainType.Meadow, map.Types[i]);
                }
            }
            Assert.Greater(total, 0, "na żadnej z map nie ma mokradeł");
        }

        // Głazy i skałki (decyzja gracza): kamienie na łąkach, głazy w lesie, skałki na wzgórzach, duże głazy
        // narzutowe w całym zwykłym terenie. Nigdy w wodzie.
        [Test]
        public void RocksLieOnDryLand([Values(1, 777, 475646)] int seed)
        {
            var map = MapGenerator.Generate(seed);
            int stones = 0, boulders = 0, outcrops = 0, erratics = 0;
            foreach (var rock in map.Rocks)
            {
                int i = MapData.Index(System.Math.Min((int)rock.X, MapData.Resolution - 1),
                                      System.Math.Min((int)rock.Z, MapData.Resolution - 1));
                Assert.AreEqual(0f, map.WaterDepth[i], $"kamień w rzece ({rock.X}, {rock.Z})");
                Assert.AreEqual(0f, map.StillWater[i], $"kamień w wodzie stojącej ({rock.X}, {rock.Z})");
                // Także w górach (decyzja gracza): rumowisko u stóp ścian, kamienie na halach, bloki na urwiskach.
                Assert.That(map.Types[i], Is.EqualTo(TerrainType.Meadow).Or.EqualTo(TerrainType.Hill).Or.EqualTo(TerrainType.Mountain));
                if (rock.Kind == RockKind.Stone) { stones++; Assert.AreEqual(0, map.Forest[i]); }
                if (rock.Kind == RockKind.Boulder) { boulders++; Assert.AreNotEqual(0, map.Forest[i]); }
                if (rock.Kind == RockKind.Outcrop) outcrops++;
                if (rock.Kind == RockKind.Erratic) erratics++;
            }
            Assert.Greater(stones, 0);
            Assert.Greater(boulders, 0);
            Assert.Greater(outcrops, 0);
            Assert.Greater(erratics, 0);
        }

        // Lustro jeziora nie stoi wyżej niż ląd obok (bez ściany wody nad łąką albo nad rzeką za wodospadem).
        // Mapy 6, 48 i 231425 miały wcześniej taką ścianę (do ok. 11 m).
        [Test]
        public void LakeNeverStandsAboveShore([Values(6, 48, 231425)] int seed) =>
            AssertWaterHeldByShore(MapGenerator.Generate(seed), WetlandKind.Lake);

        // To samo dla bagien: oczka nie stoją ścianą nad niższym lądem na skraju bagna (mapy 217900, 4 i 7
        // miały wcześniej taką ścianę, do ok. 5 m).
        [Test]
        public void SwampWaterNeverStandsAboveShore([Values(217900, 4, 7)] int seed) =>
            AssertWaterHeldByShore(MapGenerator.Generate(seed), WetlandKind.Swamp);

        // Dno rzeki bez wąskich rowów i progów: komórka nie różni się od obu sąsiadów w jednej osi o więcej niż 1,2 m.
        // Wcześniej nurt przeskakiwał na drugi brzeg na kilku metrach (rów w poprzek dna), a komórki przy punktach
        // załamania biegu trafiały na drugi brzeg koryta (pasy głębokiej wody w poprzek łach).
        [Test]
        public void RiverBedHasNoThinGrooves([Values(234225, 277362, 23758)] int seed)
        {
            var map = MapGenerator.Generate(seed);
            int n = MapData.Resolution, grooves = 0;
            for (int z = 1; z < n - 1; z++)
            for (int x = 1; x < n - 1; x++)
            {
                int i = MapData.Index(x, z);
                if (map.WaterDepth[i] <= 0 || NearWaterfall(map, x, z, 60f))
                    continue;
                float h = map.Heights[i];
                foreach (int o in new[] { 1, n })
                {
                    float l = map.Heights[i - o], r = map.Heights[i + o];
                    if ((h < l - 1.2f && h < r - 1.2f) || (h > l + 1.2f && h > r + 1.2f))
                    {
                        grooves++;
                        break;
                    }
                }
            }
            Assert.LessOrEqual(grooves, 5, "wąskie rowy albo progi na dnie rzeki");
        }

        // Przy rzece nie ma wąskich wałów (garb wyższy o 0,6 m od terenu 2 m po obu stronach). Robiła je dawna
        // skarpa na zewnątrz zakola: garb nad wodą, który dalej od rzeki opadał z powrotem.
        [Test]
        public void NoNarrowRidgesAlongRivers([Values(234225, 277362)] int seed)
        {
            var map = MapGenerator.Generate(seed);
            int n = MapData.Resolution, ridges = 0;
            for (int z = 12; z < n - 12; z++)
            for (int x = 12; x < n - 12; x++)
            {
                int i = MapData.Index(x, z);
                if (map.WaterDepth[i] > 0 || map.StillWater[i] > 0 || !NearRiver(map, x, z, 10))
                    continue;
                float h = map.Heights[i];
                foreach (int o in new[] { 2, 2 * n })
                    if (h > map.Heights[i - o] + 0.6f && h > map.Heights[i + o] + 0.6f)
                    {
                        ridges++;
                        break;
                    }
            }
            Assert.LessOrEqual(ridges, 20, "wąskie wały przy rzece");
        }

        // Rzeka nie skręca ostro: najciaśniejszy łuk ma promień co najmniej ok. 1,5 szerokości koryta (bez zawrotek
        // z wąskim cyplem, kanciastych zakrętów i „baniek” przy ujściach). Na tych mapach takie miejsca były.
        [Test]
        public void RiversHaveNoSharpTurns([Values(977, 436738, 713655, 312087, 238612)] int seed)
        {
            var map = MapGenerator.Generate(seed);
            foreach (var river in map.Rivers)
            {
                var p = river.Points;
                for (int i = 0; i < p.Count; i++)
                {
                    float hw = river.HalfWidths[i];
                    int k = System.Math.Max(2, (int)System.MathF.Round(hw / 4f));
                    if (i - k < 0 || i + k >= p.Count)
                        continue;
                    var d0 = p[i] - p[i - k];
                    var d1 = p[i + k] - p[i];
                    float turn = System.MathF.Abs(System.MathF.Atan2(d0.X * d1.Y - d0.Y * d1.X, d0.X * d1.X + d0.Y * d1.Y));
                    float radius = turn > 1e-4f ? 0.5f * (d0.Length + d1.Length) / turn : float.MaxValue;
                    Assert.GreaterOrEqual(radius, 3f * hw, $"ostry skręt rzeki przy ({p[i].X:F0}, {p[i].Y:F0})");
                }
            }
        }

        // [decyzja gracza] Jeziora losowo: czasem przy rzece, czasem osobno. Woda jeziora osobnego nie stoi
        // ponad lądem obok.
        [Test]
        public void LakesLieByRiverOrAlone()
        {
            int byRiver = 0, alone = 0;
            foreach (int seed in new[] { 554811, 640180, 854027, 617881 })
            {
                var map = MapGenerator.Generate(seed);
                AssertWaterHeldByShore(map, WetlandKind.Lake);
                foreach (var w in map.Wetlands)
                {
                    if (w.Kind != WetlandKind.Lake)
                        continue;
                    int reach = (int)(w.Radius * 1.6f);
                    bool near = false;
                    for (int z = System.Math.Max(0, (int)w.Z - reach); z < System.Math.Min(MapData.Resolution, (int)w.Z + reach) && !near; z += 2)
                    for (int x = System.Math.Max(0, (int)w.X - reach); x < System.Math.Min(MapData.Resolution, (int)w.X + reach) && !near; x += 2)
                        near = map.WaterDepth[MapData.Index(x, z)] > 0;
                    if (near) byRiver++;
                    else alone++;
                }
            }
            Assert.Greater(byRiver, 0, "żadne jezioro nie leży przy rzece");
            Assert.Greater(alone, 0, "żadne jezioro nie leży osobno");
        }

        static bool NearRiver(MapData map, int x, int z, int reach)
        {
            for (int dz = -reach; dz <= reach; dz += 2)
            for (int dx = -reach; dx <= reach; dx += 2)
                if (map.WaterDepth[MapData.Index(x + dx, z + dz)] > 0)
                    return true;
            return false;
        }

        static void AssertWaterHeldByShore(MapData map, WetlandKind kind)
        {
            int n = MapData.Resolution;
            for (int z = 1; z < n - 1; z++)
            for (int x = 1; x < n - 1; x++)
            {
                int i = MapData.Index(x, z);
                if (map.Wetland[i] != kind || map.StillWater[i] <= 0)
                    continue;
                float surface = map.Heights[i] + map.StillWater[i];
                foreach (int j in new[] { i + 1, i - 1, i + n, i - n })
                {
                    if (map.WaterDepth[j] > 0 || map.StillWater[j] > 0)
                        continue;
                    Assert.LessOrEqual(surface - (map.Heights[j] + map.WaterDepth[j]), 0.6f, $"ściana wody ({kind}) przy ({x}, {z})");
                }
            }
        }

        // Woda stojąca na mokradłach i w stawach ma płaską taflę (bez schodków), także gdy starorzecze
        // rozpada się na łańcuch oczek albo ols ma wiele płatów wody.
        [Test]
        public void StillWaterIsFlat([Values(1, 777, 475646, 252717)] int seed)
        {
            var map = MapGenerator.Generate(seed);
            const int n = MapData.Resolution;
            for (int z = 0; z < n - 1; z++)
            for (int x = 0; x < n - 1; x++)
            {
                int i = MapData.Index(x, z);
                var kind = map.Wetland[i];
                if (map.StillWater[i] <= 0 || kind == WetlandKind.Lake)
                    continue; // jezioro przy rzece łagodnie przechodzi w jej lustro
                foreach (int j in new[] { i + 1, i + n })
                    if (map.StillWater[j] > 0 && map.Wetland[j] == kind)
                        Assert.AreEqual(map.Heights[i] + map.StillWater[i], map.Heights[j] + map.StillWater[j], 0.01f,
                            $"schodek wody w ({x}, {z})");
            }
        }

        // Biom bagien (decyzja gracza): cały obszar bagna, ale nie na każdej mapie. Starorzecza i olsy nie lądują w jego środku.
        [Test]
        public void SwampBiomeAppearsSometimes()
        {
            int with = 0, without = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                var map = MapGenerator.Generate(seed);
                var swamp = map.Wetlands.Find(w => w.Kind == WetlandKind.Swamp);
                if (swamp.Kind != WetlandKind.Swamp) { without++; continue; }
                with++;
                Assert.That(swamp.Radius, Is.InRange(150f, 300f), "wielkość bagna");
                int water = 0, cells = 0;
                for (int z = -100; z <= 100; z += 4)
                for (int x = -100; x <= 100; x += 4)
                {
                    int i = MapData.Index((int)swamp.X + x, (int)swamp.Z + z);
                    if (map.Wetland[i] != WetlandKind.Swamp) continue;
                    cells++;
                    if (map.StillWater[i] > 0) water++;
                }
                Assert.Greater(cells, 0, "środek bagna należy do bagna");
                Assert.That(water / (float)cells, Is.InRange(0.15f, 0.8f), "mozaika wody i lądu");
            }
            Assert.Greater(with, 0, "żadna mapa nie ma bagna");
            Assert.Greater(without, 0, "bagno nie może być wszędzie");
        }

        // Każda mapa ma góry (pasma po erozji nie spadają do wysokości wzgórz), ale nie za dużo,
        // i nie ma gór ciągnących się wzdłuż brzegu mapy.
        [Test]
        public void MountainsInSensibleAmount([Values(1, 777, 461266, 55446, 102960)] int seed)
        {
            var map = MapGenerator.Generate(seed);
            const int N = MapData.Resolution;
            int mountains = 0, border = 0, borderCells = 0;
            const int strip = 25; // ok. 100 m przy brzegu
            for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                var t = map.Types[MapData.Index(x, z)];
                bool m = t == TerrainType.Mountain || t == TerrainType.Peak;
                if (m)
                    mountains++;
                if (x < strip || z < strip || x >= N - strip || z >= N - strip)
                {
                    borderCells++;
                    if (m)
                        border++;
                }
            }
            float share = mountains / (float)(N * N);
            // Do 16%: przełom (decyzja gracza) zwęża dolinę rzeki w paśmie, więc zostaje trochę więcej gór (mapa 1: ok. 15,4%).
            Assert.That(share, Is.InRange(0.003f, 0.16f), "udział gór");
            Assert.Less(border / (float)borderCells, 0.03f, "góry wzdłuż brzegu mapy");
        }

        [Test]
        public void DifferentSeedsGiveDifferentMaps()
        {
            var a = MapGenerator.Generate(1);
            var b = MapGenerator.Generate(2);
            Assert.AreNotEqual(a.Heights, b.Heights);
        }

        [Test]
        public void MapsFollowPlayabilityRules([ValueSource(nameof(Seeds))] int seed)
        {
            var map = MapGenerator.Generate(seed);
            Assert.IsTrue(map.Validation.Passed, map.Validation.FailReason);
            Assert.LessOrEqual(map.Validation.MountainShare, 0.25f);
            Assert.GreaterOrEqual(map.Validation.ReachableShare, 0.85f);
            Assert.That(map.Rivers.Count, Is.InRange(1, 3));
            Assert.Greater(map.Trees.Count, 1000);

            var start = map.StartPosition;
            Assert.AreEqual(TerrainType.Meadow, map.TypeAt(start.X, start.Y));
            Assert.IsTrue(map.Costs.IsPassable((int)start.X, (int)start.Y));
        }

        [Test]
        public void ImpassableTerrainHasZeroCost()
        {
            Assert.AreEqual(MovementCostGrid.Impassable, MovementCostGrid.CostFor(TerrainType.Mountain, 0));
            Assert.AreEqual(MovementCostGrid.Impassable, MovementCostGrid.CostFor(TerrainType.DeepWater, 0));
            Assert.Greater(MovementCostGrid.CostFor(TerrainType.ShallowWater, 0), MovementCostGrid.Normal);
        }

        // [decyzja gracza] Dwa rodzaje gór: zaokrąglone (jak Beskidy) porasta las prawie po wierzchołki, mają mało skał
        // i prawie nie mają śniegu; wysokie, skaliste (jak Tatry) są nagie, ze skałą i śniegiem. Oba są duże.
        [Test]
        public void MountainKindsLookDifferent([Values(1, 777, 461266, 55446, 102960, 977, 340964)] int seed)
        {
            var map = MapGenerator.Generate(seed);
            int mountains = 0, forested = 0, bare = 0, snow = 0;
            float highest = 0;
            for (int i = 0; i < map.Types.Length; i++)
            {
                if (map.Ground[i] == GroundKind.Snow)
                    snow++;
                var t = map.Types[i];
                if (t != TerrainType.Mountain && t != TerrainType.Peak)
                    continue;
                mountains++;
                highest = System.Math.Max(highest, map.Heights[i]);
                if (map.Forest[i] > 0)
                    forested++;
                if (map.Ground[i] == GroundKind.Rock || map.Ground[i] == GroundKind.Scree)
                    bare++;
            }
            if (mountains < 2000)
                return; // za mało gór, żeby ocenić ich wygląd
            float forest = forested / (float)mountains, rock = bare / (float)mountains;
            if (map.Recipe.RoundedMountains)
            {
                Assert.Greater(forest, 0.5f, "góry zaokrąglone porasta las");
                Assert.Less(rock, 0.15f, "mało skał w górach zaokrąglonych");
                Assert.Less(snow / (float)map.Types.Length, 0.002f, "prawie bez śniegu");
                Assert.Greater(highest, 95f, "góry zaokrąglone wciąż są duże");
            }
            else
            {
                Assert.Less(forest, 0.3f, "góry skaliste są nagie");
                Assert.Greater(rock, 0.1f, "góry skaliste mają skały i piargi");
            }
        }

        // [decyzja gracza] Uschnięte drzewa: najwięcej na bagnach, wszystkie cztery rodzaje, nigdy w rzece
        // ani w głębokiej wodzie.
        [Test]
        public void DeadTreesGrowMostlyOnSwamps()
        {
            var map = MapGenerator.Generate(254);
            int dead = 0, onSwamp = 0;
            var kinds = new System.Collections.Generic.HashSet<TreeKind>();
            foreach (var tree in map.Trees)
            {
                if (tree.Kind < TreeKind.DeadSnag || tree.Kind > TreeKind.DeadStump)   // powalone drzewa w lesie to co innego
                    continue;
                dead++;
                kinds.Add(tree.Kind);
                int i = MapData.Index((int)tree.X, (int)tree.Z);
                if (map.Wetland[i] == WetlandKind.Swamp)
                    onSwamp++;
                Assert.AreEqual(0f, map.WaterDepth[i], "uschnięte drzewo w rzece");
                Assert.LessOrEqual(map.StillWater[i], 1.0f, "uschnięte drzewo w głębokiej wodzie");
            }
            Assert.Greater(dead, 30);
            Assert.Greater(onSwamp, dead / 2);
            Assert.AreEqual(4, kinds.Count);
        }

        // [decyzja gracza z 2026-12-29] Źródła z czystą wodą: 0–3 na mapę, z dala od wody i od siebie, strumyk zawsze w dół,
        // zawsze takie same z tego samego ziarna i bez wpływu na wysokości ani wodę mapy.
        [Test]
        public void SpringsLieInGoodPlaces([Values(1, 777, 475646, 814164)] int seed)
        {
            var map = MapGenerator.Generate(seed);
            var again = MapGenerator.Generate(seed);
            Assert.LessOrEqual(map.Springs.Count, 3);
            Assert.AreEqual(map.Springs.Count, again.Springs.Count);
            for (int k = 0; k < map.Springs.Count; k++)
            {
                var s = map.Springs[k];
                Assert.AreEqual(s.X, again.Springs[k].X);
                Assert.AreEqual(s.Z, again.Springs[k].Z);
                Assert.AreEqual(s.Kind, again.Springs[k].Kind);
                Assert.AreEqual(s.StreamLevels, again.Springs[k].StreamLevels);
                for (int other = 0; other < k; other++)
                {
                    float ox = s.X - map.Springs[other].X, oz = s.Z - map.Springs[other].Z;
                    Assert.GreaterOrEqual(ox * ox + oz * oz, 300f * 300f, "źródła za blisko siebie");
                }
                for (int z = (int)s.PoolZ - 80; z <= s.PoolZ + 80; z++)
                for (int x = (int)s.PoolX - 80; x <= s.PoolX + 80; x++)
                {
                    float dx = x - s.PoolX, dz = z - s.PoolZ;
                    if (dx * dx + dz * dz > 80f * 80f)
                        continue;
                    int i = MapData.Index(x, z);
                    Assert.IsTrue(map.WaterDepth[i] <= 0 && map.StillWater[i] <= 0 && map.Wetland[i] == WetlandKind.None, "źródło za blisko wody");
                }

                Assert.That(s.Stream.Count - 1, Is.InRange(15, 110), "długość strumyka");
                foreach (var p in s.Stream)
                    for (int a = 0; a < 16; a++)
                    {
                        int i = MapData.Index((int)(p.X + 10 * System.MathF.Cos(a * System.MathF.PI / 8)), (int)(p.Y + 10 * System.MathF.Sin(a * System.MathF.PI / 8)));
                        Assert.IsTrue(map.WaterDepth[i] <= 0 && map.StillWater[i] <= 0, "strumyk dochodzi do wody");
                    }
                for (int p = 1; p < s.Stream.Count; p++)
                    Assert.Less(s.StreamLevels[p], s.StreamLevels[p - 1], "strumyk płynie pod górę");
                // Brzeg wyżej niż lustro (poza wypływem strumyka), dno niżej.
                Assert.Less(s.SurfaceAt(map, s.PoolX, s.PoolZ), s.Level - 0.4f, "oczko za płytkie");
                for (int a = 0; a < 64; a++)
                {
                    var edge = s.PoolEdge(a * System.MathF.PI / 32, 0.5f);
                    if (s.StreamDistance(edge.X, edge.Y, out _, out _, out _) > 0.5f)
                        Assert.Greater(s.SurfaceAt(map, edge.X, edge.Y), s.Level, "woda wystaje nad brzeg");
                }
                foreach (var tree in map.Trees)
                    if (s.Near(tree.X, tree.Z))
                        Assert.Greater(s.WaterDistance(tree.X, tree.Z), 1f, "drzewo w wodzie źródła");
                foreach (var rock in map.Rocks)
                    if (s.Near(rock.X, rock.Z))
                        Assert.Greater(s.WaterDistance(rock.X, rock.Z), 1f, "kamień mapy w wodzie źródła");
            }
        }
    }
}

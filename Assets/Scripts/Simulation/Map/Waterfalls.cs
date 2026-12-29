// Wodospady: rodzaj (wysoki próg albo kaskada), ustawienie progów i teren wokół nich. Tylko wygląd.
//
// [decyzja gracza 2026-12-29] Dwa rodzaje: wysoki próg (cała woda spada naraz do szerokiego, głębokiego kotła) i kaskada
// (ten sam spadek podzielony na 3 progi z małymi, płytkimi kotłami między nimi). [liczby: propozycja Claude]
//
// Miejsce i wysokość spadku wybiera MapGenerator.TryWaterfall. Tu, na gotowej mapie w metrach, układamy progi:
//   - próg to prosta linia w poprzek rzeki; po jednej stronie lustro górne, po drugiej dolne, bez pochyłej wody,
//   - koryto pod progiem jest szersze i głębsze (kocioł), a brzegi kotła schodzą do wody bez pionowych ścian,
//   - brzegi nad progiem sięgają ponad wodę,
//   - [decyzja gracza 2026-12-29] rzeka rozszerza się do szerokości progu stopniowo, a nie nagle tuż przed nim.
// Losy są osobne (hash z ziarna i miejsca), więc reszta mapy zostaje taka sama.
using System;
using System.Collections.Generic;
using Osada.Simulation.Core;

namespace Osada.Simulation.Map
{
    internal static class Waterfalls
    {
        const int N = MapData.Resolution;
        const float Step = RiverShape.Step;
        const float LipAt = -7f;             // m wzdłuż rzeki: krawędź pierwszego progu względem punktu wodospadu (tam brzegi są jeszcze wysokie)
        // Teren urywa się trochę przed krawędzią wody: woda zawisa nad skalną półką i spada przed ścianą, a nie po niej.
        const float BedBack = 0.7f;
        const float Flare = 16f;             // m przed krawędzią, na których rzeka dochodzi do szerokości progu
        const float FlareExtra = 1.6f, CascadeFlareExtra = 0.5f;   // m: o tyle szerzej z każdej strony tuż przed progiem
        const float CascadeMaxHeight = 7f;   // m: do tej wysokości zawsze kaskada (jeśli się mieści)
        const float PlungeMinHeight = 10f;   // m: od tej wysokości zawsze wysoki próg
        static readonly float[] CascadeShares = { 0.40f, 0.33f, 0.27f };
        const float MinGap = 9f, MaxGap = 13f;   // m między progami kaskady

        static float Roll(MapData map, in WaterfallData f, int salt) =>
            (Noise.Hash(map.NoiseSeed + 6100 + salt, (int)f.X, (int)f.Z) & 0xFFFFFF) / 16777216f;

        public static bool Shape(MapData map)
        {
            for (int k = 0; k < map.Waterfalls.Count; k++)
            {
                var f = map.Waterfalls[k];
                var path = map.Rivers[f.River];
                // Drugi wodospad niżej na tej samej rzece podniósł lustro wyżej w biegu, więc bierzemy je z gotowej rzeki.
                f.Top = path.Levels[Math.Max(0, f.Index - 2)];
                f.Bottom = path.Levels[f.Index];
                float height = f.Top - f.Bottom;
                float gap1 = MinGap + (MaxGap - MinGap) * Roll(map, f, 1), gap2 = MinGap + (MaxGap - MinGap) * Roll(map, f, 2);
                bool wantsCascade = height <= CascadeMaxHeight || height < PlungeMinHeight && Roll(map, f, 0) < 0.5f;
                f.Kind = wantsCascade && CascadeFits(map, f, path, gap1 + gap2) ? WaterfallKind.Cascade : WaterfallKind.Plunge;
                var at = f.Kind == WaterfallKind.Cascade ? new[] { LipAt, LipAt + gap1, LipAt + gap1 + gap2 } : new[] { LipAt };
                f.Steps = PlaceSteps(map, f, path, at);
                Carve(map, f, path, at);
                MeasureSteps(map, f, path);
                map.Waterfalls[k] = f;
            }
            // Kamień, który znalazł się w poszerzonym kotle, znika (mokre głazy w kotle stawia widok).
            if (map.Waterfalls.Count > 0)
                map.Rocks.RemoveAll(r =>
                {
                    foreach (var f in map.Waterfalls)
                        if (Near(r.X, r.Z, f, 130f) && map.WaterDepth[MapData.Index(Cell(r.X), Cell(r.Z))] > 0)
                            return true;
                    return false;
                });
            return map.Waterfalls.Count > 0;
        }

        // Kaskada potrzebuje ok. 25 m prostej rzeki pod wodospadem, bez brodu i bez styku z inną rzeką.
        static bool CascadeFits(MapData map, in WaterfallData f, RiverPath path, float length)
        {
            int n = path.Points.Count;
            float end = LipAt + length;
            if (f.Index * Step + end + 40f > (n - 1) * Step)
                return false;
            foreach (float ford in path.FordPositions)
            {
                float along = (ford * (n - 1) - f.Index) * Step;
                float reach = 0.045f * (n - 1) * Step;   // zasięg płytkiego dna brodu (MapGenerator.CarveCell)
                if (along + reach > LipAt - 10f && along - reach < end + 15f)
                    return false;
            }
            foreach (int other in path.FallIndices)
                if (other != f.Index && Math.Abs(other - f.Index) * Step < length + 60f)
                    return false;
            var a = Tangent(path, f.Index, LipAt);
            for (float s = LipAt; s <= end + 4f; s += 4f)
            {
                var b = Tangent(path, f.Index, s);
                if (a.X * b.X + a.Y * b.Y < 0.8f)   // zakręt ostrzejszy niż ok. 37°
                    return false;
            }
            foreach (var other in map.Rivers)
            {
                if (other == path)
                    continue;
                for (int i = 0; i < other.Points.Count; i++)
                for (float s = LipAt; s <= end + 12f; s += 6f)
                    if (Vec2.Distance(other.Points[i], PointAt(path, f.Index, s)) < other.HalfWidths[i] + f.HalfWidth * 1.3f + 10f)
                        return false;
            }
            return true;
        }

        static WaterfallStep[] PlaceSteps(MapData map, in WaterfallData f, RiverPath path, float[] at)
        {
            var steps = new WaterfallStep[at.Length];
            float top = f.Top, height = f.Top - f.Bottom;
            for (int k = 0; k < at.Length; k++)
            {
                var p = PointAt(path, f.Index, at[k]);
                var dir = at.Length == 1 ? new Vec2(f.DirX, f.DirZ) : Tangent(path, f.Index, at[k]);
                if (at.Length > 1)
                {
                    // Progi kaskady nie są równoległe: każdy skręcony o kilka stopni w swoją stronę.
                    float turn = (0.03f + 0.07f * Roll(map, f, 10 + k)) * ((k & 1) == 0 ? 1 : -1) * (Roll(map, f, 3) < 0.5f ? 1 : -1);
                    float c = MathF.Cos(turn), sn = MathF.Sin(turn);
                    dir = new Vec2(dir.X * c - dir.Y * sn, dir.X * sn + dir.Y * c);
                }
                float bottom = k == at.Length - 1 ? f.Bottom : top - height * CascadeShares[k];
                steps[k] = new WaterfallStep
                {
                    X = p.X, Z = p.Y, DirX = dir.X, DirZ = dir.Y, Left = f.HalfWidth, Right = f.HalfWidth, Top = top, Bottom = bottom
                };
                top = bottom;
            }
            return steps;
        }

        static void Carve(MapData map, in WaterfallData f, RiverPath path, float[] at)
        {
            var f0 = f;   // funkcja lokalna nie może użyć parametru in
            bool cascade = f.Kind == WaterfallKind.Cascade;
            float hw = f.HalfWidth, height = f.Top - f.Bottom, lastLip = at[at.Length - 1];
            float poolEnd = cascade ? 2.4f * hw : 3.2f * hw;
            float from = LipAt - Flare - 4f, to = lastLip + poolEnd + hw;
            int i0 = Math.Max(0, f.Index + (int)(from / Step) - 6), i1 = Math.Min(path.Points.Count - 1, f.Index + (int)(to / Step) + 6);
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = 0, z1 = 0;
            for (int i = i0; i <= i1; i++)
            {
                x0 = MathF.Min(x0, path.Points[i].X); x1 = MathF.Max(x1, path.Points[i].X);
                z0 = MathF.Min(z0, path.Points[i].Y); z1 = MathF.Max(z1, path.Points[i].Y);
            }
            float reach = hw * 1.6f + 16f;
            int cx0 = Cell(x0 - reach), cx1 = Cell(x1 + reach), cz0 = Cell(z0 - reach), cz1 = Cell(z1 + reach);
            float deepWater = MapGenerator.DeepWaterMeters;
            var steps = f.Steps;

            // Prawdziwa szerokość rzeki przed wodospadem, osobno z każdej strony (woda bywa węższa niż zapisana szerokość rzeki).
            float Natural(int side)
            {
                float sum = 0;
                const int places = 5;
                for (int k = 0; k < places; k++)
                {
                    float back = LipAt - Flare + 2f - 2f * k;
                    Vec2 p = PointAt(path, f0.Index, back), dir = Tangent(path, f0.Index, back);
                    float w = 0;
                    for (float c = 0; c < hw * 1.7f; c += 0.5f)
                    {
                        if (map.WaterDepth[MapData.Index(Cell(p.X - dir.Y * side * c), Cell(p.Y + dir.X * side * c))] <= 0)
                            break;
                        w = c + 0.5f;
                    }
                    sum += w;
                }
                return sum / places;
            }
            float naturalRight = Natural(1), naturalLeft = Natural(-1);

            for (int z = cz0; z <= cz1; z++)
            for (int x = cx0; x <= cx1; x++)
            {
                float px = x + 0.5f, pz = z + 0.5f;
                float d = float.MaxValue, s = 0, side = 0;
                for (int i = i0; i < i1; i++)
                {
                    Vec2 a = path.Points[i], b = path.Points[i + 1];
                    float vx = b.X - a.X, vz = b.Y - a.Y, vv = MathF.Max(vx * vx + vz * vz, 1e-6f);
                    float t = Math.Clamp(((px - a.X) * vx + (pz - a.Y) * vz) / vv, 0f, 1f);
                    float dx = px - a.X - vx * t, dz = pz - a.Y - vz * t, dd = dx * dx + dz * dz;
                    if (dd < d)
                    {
                        d = dd;
                        s = (i + t - f.Index) * Step;
                        side = vx * dz - vz * dx;   // dodatnie: prawy brzeg (jak WaterfallStep.Right)
                    }
                }
                d = MathF.Sqrt(d);
                if (s < from || s > to || d > reach)
                    continue;

                // Ile progów jest już za tym miejscem. Blisko progu decyduje jego linia, dalej droga wzdłuż rzeki.
                // shift: o ile m przesunąć linię w górę rzeki (dno urywa się przed krawędzią, brzeg dopiero za nią).
                int Passed(float shift, out float below)
                {
                    int count = 0;
                    below = s - at[0];         // m od ostatniego miniętego progu
                    for (int k = 0; k < at.Length; k++)
                    {
                        float along = (px - steps[k].X) * steps[k].DirX + (pz - steps[k].Z) * steps[k].DirZ + shift;
                        if (MathF.Abs(s - at[k]) > 0.4f * hw + 5f)
                            along = s - at[k];
                        if (along <= 0)
                            break;
                        count = k + 1;
                        below = along;
                    }
                    return count;
                }
                int passed = Passed(BedBack, out float below);
                float ahead = float.MaxValue;    // m do następnego progu
                if (passed < at.Length)
                {
                    var next = steps[passed];
                    ahead = -((px - next.X) * next.DirX + (pz - next.Z) * next.DirZ) - BedBack;
                    if (MathF.Abs(s - at[passed]) > 0.4f * hw + 5f)
                        ahead = at[passed] - s;
                }
                bool lastPool = passed == at.Length;
                float level = passed == 0 ? LevelAt(path, f.Index, MathF.Min(s, -8f))
                    : lastPool ? LevelAt(path, f.Index, MathF.Max(s, 0f)) : steps[passed - 1].Bottom;

                // Szerokość wody: kocioł jest szerszy od rzeki i zwęża się łagodnie w dół biegu.
                float half = WidthAt(path, f.Index, s), widen = 0;
                if (lastPool)
                    widen = (cascade ? 0.25f : 0.5f) * Noise.SmoothStep(-2f, 4f, below) * (1 - Noise.SmoothStep(0.45f * poolEnd, poolEnd, below));
                else if (passed > 0)
                    widen = 0.22f * MathF.Min(Noise.SmoothStep(-1f, 4f, below), Noise.SmoothStep(0f, 4f, ahead));
                float wide = half * (1 + widen);
                float ragged = (Noise.Fbm(px / 7f, pz / 7f, map.NoiseSeed + 6190, 2) - 0.5f) * 1.6f * Math.Clamp(widen * 6f, 0f, 1f);
                wide += ragged;
                if (passed == 0)
                {
                    wide += (MathF.Min(wide, side > 0 ? naturalRight : naturalLeft) - wide) * Noise.SmoothStep(0f, Flare, ahead);
                    // Woda na progu zagina się na boki trochę szerzej niż linia brzegu, więc brzeg rozchyla się do niej wcześniej.
                    wide += (cascade ? CascadeFlareExtra : FlareExtra) * Noise.SmoothStep(Flare, 3f, ahead) * Noise.SmoothStep(1.6f, 2.6f, ahead);
                }

                int idx = MapData.Index(x, z);
                if (map.StillWater[idx] > 0 && map.WaterDepth[idx] <= 0)
                    continue;   // jezioro albo mokradło obok zostaje, jak jest
                bool wasWet = map.WaterDepth[idx] > 0;
                bool wet = wasWet || d < wide && (passed > 0 || ahead < Flare);
                if (wet)
                {
                    float u = Math.Clamp(d / MathF.Max(wide, 1f), 0f, 1f);
                    float profile = MathF.Pow(MathF.Max(0, 1 - u * u), 0.6f);
                    float depth = wasWet ? map.WaterDepth[idx] : 0.2f + 0.4f * profile;
                    if (lastPool)
                    {
                        float fade = 1 - Noise.SmoothStep(0.4f * poolEnd, 0.95f * poolEnd, below);
                        depth = MathF.Max(depth, 0.25f + (cascade ? 1.7f : 2.8f + 0.12f * height) * profile * fade);
                    }
                    else if (passed > 0)
                        depth = 0.25f + 0.9f * profile;
                    if (!lastPool)   // próg skalny tuż przed krawędzią: płytko
                        depth += (MathF.Min(depth, 0.2f + 0.35f * profile) - depth) * Noise.SmoothStep(passed > 0 ? 4f : 9f, 1f, ahead);
                    map.WaterDepth[idx] = depth;
                    map.Heights[idx] = level - depth;
                    if (!wasWet)
                    {
                        map.Types[idx] = depth > deepWater ? TerrainType.DeepWater : TerrainType.ShallowWater;
                        map.Forest[idx] = 0;
                        map.Ground[idx] = GroundKind.RiverBed;
                    }
                    continue;
                }

                float bank = d - wide;
                float ground = map.Heights[idx];
                // Ziemia obok krawędzi trzyma górne lustro jeszcze kawałek za nią, inaczej woda wystawałaby na brzeg jak język.
                int land = Passed(-1.2f, out float landBelow);
                if (land < passed)
                {
                    passed = land;
                    below = landBelow;
                    lastPool = false;
                    ahead = 0;
                    level = steps[land].Top;
                }
                // Brzeg nad progiem i przy kotłach pośrednich sięga ponad wodę.
                if (!lastPool && ahead < 16f)
                    ground = MathF.Max(ground, level + 0.4f - 0.12f * MathF.Max(0, bank - 3f));
                // Brzegi kotła: tuż przy progu skalna ściana, dalej coraz łagodniejsze zejście do wody.
                if (passed > 0)
                {
                    float steep = 7f + (1.3f - 7f) * Noise.SmoothStep(0f, 9f, below);
                    float limit = level + 0.35f + MathF.Max(0, bank) * steep + bank * bank * 0.15f;
                    if (lastPool)
                        limit += 30f * Noise.SmoothStep(0.7f * poolEnd, 1.1f * poolEnd, below);
                    ground = MathF.Min(ground, limit);
                }
                map.Heights[idx] = ground;
            }

            // Lustro w punktach rzeki idzie za progami kaskady.
            if (cascade)
                for (int i = i0; i <= i1; i++)
                {
                    float s = (i - f.Index) * Step;
                    if (s <= at[0] || s > at[2])
                        continue;
                    path.Levels[i] = s > at[1] ? steps[1].Bottom : steps[0].Bottom;
                }
        }

        // Prawdziwa szerokość wody na krawędzi progu (brzeg jest nierówny).
        static void MeasureSteps(MapData map, in WaterfallData f, RiverPath path)
        {
            for (int k = 0; k < f.Steps.Length; k++)
            {
                var s = f.Steps[k];
                float halfWidth = f.HalfWidth;
                float Measure(int side)
                {
                    float w = 0;
                    for (float c = 0; c < halfWidth * 1.7f; c += 0.5f)
                    {
                        float x = s.X - s.DirX * 1.6f - s.DirZ * side * c, z = s.Z - s.DirZ * 1.6f + s.DirX * side * c;
                        if (map.WaterDepth[MapData.Index(Cell(x), Cell(z))] <= 0)
                            break;
                        w = c;
                    }
                    return MathF.Max(w + 0.5f, 2f);
                }
                s.Right = Measure(1);    // w stronę (-DirZ, DirX)
                s.Left = Measure(-1);
                f.Steps[k] = s;
            }
        }

        // [decyzja gracza] Świerki i drzewa po obu stronach, głównie wyżej i za wodospadem; od strony kotła nic nie zasłania wody.
        public static void PlaceTrees(MapData map)
        {
            foreach (var f in map.Waterfalls)
            {
                var first = f.Steps[0];
                var last = f.Steps[f.Steps.Length - 1];
                bool cascade = f.Kind == WaterfallKind.Cascade;
                float clear = cascade ? 26f : 42f;
                map.Trees.RemoveAll(t =>
                {
                    foreach (var s in f.Steps)
                    {
                        float dx = t.X - s.X, dz = t.Z - s.Z;
                        float along = dx * s.DirX + dz * s.DirZ, across = MathF.Abs(-dx * s.DirZ + dz * s.DirX);
                        if (along > -3f && along < clear && across < f.HalfWidth * 1.35f + 6f)
                            return true;
                    }
                    return map.WaterDepth[MapData.Index(Cell(t.X), Cell(t.Z))] > 0 && Near(t.X, t.Z, f, 60f);
                });

                var r = new MapRandom(Noise.Hash(map.NoiseSeed + 6200, (int)f.X, (int)f.Z));
                int wanted = cascade ? 12 : 16, placed = 0;
                float length = (last.X - first.X) * first.DirX + (last.Z - first.Z) * first.DirZ;
                for (int tries = 0; tries < 160 && placed < wanted; tries++)
                {
                    float along = r.Range(-34f, cascade ? length : 2f), side = r.NextFloat() < 0.5f ? -1 : 1;
                    float across = side * (f.HalfWidth + r.Range(cascade ? 7f : 8f, 24f)), size = r.Range(0.75f, 1.25f), kind = r.NextFloat();
                    float x = first.X + first.DirX * along - first.DirZ * across, z = first.Z + first.DirZ * along + first.DirX * across;
                    if (x < 5 || z < 5 || x > N - 5 || z > N - 5)
                        continue;
                    int cx = Cell(x), cz = Cell(z), i = MapData.Index(cx, cz);
                    if (map.WaterDepth[i] > 0 || map.StillWater[i] > 0 || map.Types[i] == TerrainType.Peak || map.Ground[i] == GroundKind.Rock
                        || map.Ground[i] == GroundKind.Snow || MapGenerator.SlopeAt(map.Heights, cx, cz) > 0.8f)
                        continue;
                    bool free = true;
                    foreach (var t in map.Trees)
                        free &= (t.X - x) * (t.X - x) + (t.Z - z) * (t.Z - z) > 16f;
                    foreach (var rock in map.Rocks)
                        free &= (rock.X - x) * (rock.X - x) + (rock.Z - z) * (rock.Z - z) > 6f;
                    if (!free)
                        continue;
                    map.Trees.Add(new TreeData { X = x, Z = z, Size = size, Kind = kind < 0.72f ? TreeKind.Conifer : TreeKind.Deciduous });
                    placed++;
                }
            }
        }

        static bool Near(float x, float z, in WaterfallData f, float reach) =>
            (x - f.X) * (x - f.X) + (z - f.Z) * (z - f.Z) < reach * reach;

        // --- Rzeka przy wodospadzie: s to droga wzdłuż biegu (m) od punktu wodospadu, ujemna w górę rzeki ---

        static float At(RiverPath path, int index, float s, out int i)
        {
            float fi = Math.Clamp(index + s / Step, 0f, path.Points.Count - 1.001f);
            i = (int)fi;
            return fi - i;
        }

        static Vec2 PointAt(RiverPath path, int index, float s)
        {
            float t = At(path, index, s, out int i);
            return path.Points[i] + (path.Points[i + 1] - path.Points[i]) * t;
        }

        static Vec2 Tangent(RiverPath path, int index, float s)
        {
            var v = PointAt(path, index, s + 8f) - PointAt(path, index, s - 8f);
            return v * (1f / MathF.Max(v.Length, 0.001f));
        }

        static float LevelAt(RiverPath path, int index, float s)
        {
            float t = At(path, index, s, out int i);
            return path.Levels[i] + (path.Levels[i + 1] - path.Levels[i]) * t;
        }

        static float WidthAt(RiverPath path, int index, float s)
        {
            float t = At(path, index, s, out int i);
            return path.HalfWidths[i] + (path.HalfWidths[i + 1] - path.HalfWidths[i]) * t;
        }

        static int Cell(float meters) => Math.Clamp((int)MathF.Floor(meters), 0, N - 1);
    }
}

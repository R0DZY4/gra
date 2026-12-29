// Źródła z czystą wodą (decyzja gracza z 2026-12-29): leśne (spokojne oczko w zieleni) i skalne (woda spod kamieni
// między głazami, dwa kamienne stopnie, niecka). Z obu wypływa krótki strumyk, który ginie w mokrej trawie.
// Tylko wygląd: bez wpływu na ruch, budowanie i sprawdzanie grywalności.
// [liczby: propozycja Claude]
//
// Siatka terenu ma 1 m, za mało na oczko 4 m i strumyk 0,5–1 m. Dlatego widoczną ziemię i dno rysuje przy źródle osobna,
// gęsta siatka (SpringMesh) o wysokości SurfaceAt, a rysowany teren jest pod nią obniżony (TerrainAt).
// Wysokości w MapData się nie zmieniają.
using System;
using System.Collections.Generic;
using Osada.Simulation.Core;

namespace Osada.Simulation.Map
{
    public enum SpringKind : byte { Forest, Rock }

    public sealed class SpringData
    {
        public SpringKind Kind;
        public float X, Z;             // leśne: środek oczka, skalne: wylot wody spod kamieni (m)
        public float DirX, DirZ;       // w dół zbocza
        public float Size;             // 0,85–1,2
        public int Variant;            // los wyglądu
        public float PoolX, PoolZ;     // środek oczka
        public float Level;            // lustro wody w oczku (m)
        public readonly List<Vec2> Stream = new List<Vec2>();             // oś strumyka co ok. 1 m, od oczka
        public readonly List<float> StreamLevels = new List<float>();     // lustro, zawsze w dół
        public readonly List<float> StreamHalfWidths = new List<float>();

        public float HalfAcross => 2f * Size;
        public float HalfAlong => 1.5f * Size;
        public float Depth => 0.6f;

        // Prostokąt, w którym źródło cokolwiek zmienia (m).
        public float MinX, MinZ, MaxX, MaxZ;
        public bool Near(float x, float z) => x > MinX && z > MinZ && x < MaxX && z < MaxZ;

        // Punkt w układzie źródła: across w bok, along w dół zbocza, od punktu (X, Z).
        public Vec2 At(float across, float along) =>
            new Vec2(X - DirZ * across + DirX * along, Z + DirX * across + DirZ * along);

        // Odległość od brzegu oczka (m), ujemna w wodzie. Brzeg jest lekko nieregularny.
        public float PoolDistance(float x, float z)
        {
            float dx = x - PoolX, dz = z - PoolZ;
            float along = (dx * DirX + dz * DirZ) / HalfAlong, across = (-dx * DirZ + dz * DirX) / HalfAcross;
            float angle = MathF.Atan2(along, across);
            return (MathF.Sqrt(along * along + across * across) / Wobble(angle) - 1) * HalfAlong * 1.1f;
        }

        public Vec2 PoolEdge(float angle, float outside = 0)
        {
            float w = Wobble(angle), across = MathF.Cos(angle) * (HalfAcross * w + outside), along = MathF.Sin(angle) * (HalfAlong * w + outside);
            return new Vec2(PoolX - DirZ * across + DirX * along, PoolZ + DirX * across + DirZ * along);
        }

        internal float Wobble(float angle)
        {
            float p = Variant % 628 / 100f;
            return 1 + 0.09f * MathF.Sin(2 * angle + p) + 0.07f * MathF.Sin(3 * angle + p * 2.3f) + 0.035f * MathF.Sin(5 * angle + p * 3.1f);
        }

        // Odległość od brzegu strumyka (m), ujemna w wodzie. level: lustro w najbliższym miejscu, t: 0 przy oczku … 1 na końcu.
        public float StreamDistance(float x, float z, out float level, out float t, out Vec2 flow)
        {
            float best = float.MaxValue;
            level = Level;
            t = 0;
            flow = new Vec2(DirX, DirZ);
            // Odcinki w grupach: daleką grupę pomijamy w całości (długi strumyk ma ponad sto odcinków).
            const int group = 8;
            for (int k = 0; k + 1 < Stream.Count; k++)
            {
                if (k % group == 0)
                {
                    // Odcinki mają ok. 1 m, więc cała grupa leży najwyżej 5 m od swojego środka; 0,6 m to największa połowa szerokości.
                    var m = Stream[Math.Min(k + group / 2, Stream.Count - 1)];
                    float gx = x - m.X, gz = z - m.Y, near = best + 5.6f;
                    if (best < float.MaxValue && gx * gx + gz * gz > near * near && near > 0)
                    {
                        k += group - 1;
                        continue;
                    }
                }
                Vec2 a = Stream[k], b = Stream[k + 1];
                float ex = b.X - a.X, ez = b.Y - a.Y, len2 = ex * ex + ez * ez;
                float s = Math.Clamp(((x - a.X) * ex + (z - a.Y) * ez) / len2, 0, 1);
                float ox = x - a.X - ex * s, oz = z - a.Y - ez * s;
                float d = MathF.Sqrt(ox * ox + oz * oz) - (StreamHalfWidths[k] + (StreamHalfWidths[k + 1] - StreamHalfWidths[k]) * s);
                if (d >= best)
                    continue;
                best = d;
                level = StreamLevels[k] + (StreamLevels[k + 1] - StreamLevels[k]) * s;
                t = (k + s) / (Stream.Count - 1);
                float len = MathF.Sqrt(len2);
                flow = new Vec2(ex / len, ez / len);
            }
            return best;
        }

        // Odległość od wody (oczko albo strumyk).
        public float WaterDistance(float x, float z) => Math.Min(PoolDistance(x, z), StreamDistance(x, z, out _, out _, out _));

        // Widoczna ziemia: dno oczka i strumyka, łagodne brzegi, dalej zwykły teren.
        public float SurfaceAt(MapData map, float x, float z)
        {
            float h = map.HeightAt(x, z);
            float pool = PoolDistance(x, z), stream = StreamDistance(x, z, out float level, out float t, out _);
            float result = Bank(h, Level, pool);
            if (pool < 0)
                result = Level - Depth * Noise.SmoothStep(0, 1.15f * Size, -pool) - 0.02f;
            float bed = stream < 0 ? level - 0.03f - 0.12f * Noise.SmoothStep(0, 0.35f, -stream) : Bank(h, level, stream);
            bed += (h - bed) * Noise.SmoothStep(0.9f, 1f, t);   // koniec strumyka wsiąka w ziemię
            result = stream < 1.6f ? (pool < 1.6f ? Math.Min(result, bed) : bed) : result;
            // Skalne: pod strugą wąski żleb, żeby zbocze nie zasypywało stopni.
            float gully = GullyDistance(x, z, out float along);
            if (gully < 1.3f)
            {
                float floor = Level + 0.08f + Math.Clamp(2.4f - along, 0, 2.4f) * 0.13f;
                result = Math.Min(result, floor + (h - floor) * Noise.SmoothStep(0, 1.3f, gully));
            }
            return result;
        }

        // Odległość od żlebu pod strugą skalnego źródła (m); duża liczba przy leśnym.
        float GullyDistance(float x, float z, out float along)
        {
            along = 0;
            if (Kind != SpringKind.Rock)
                return 1000f;
            float dx = (x - X) / Size, dz = (z - Z) / Size, across = -dx * DirZ + dz * DirX;
            along = dx * DirX + dz * DirZ;
            float a = along - Math.Clamp(along, 0.2f, 2.4f);
            return MathF.Sqrt(a * a + across * across) - 1f;
        }

        static float Bank(float h, float level, float d)
        {
            if (d >= 1.6f)
                return h;
            float bank = Math.Max(h, level + 0.06f);
            bank += (h - bank) * Noise.SmoothStep(0.7f, 1.6f, d);
            float low = level - 0.02f;
            return low + (bank - low) * Noise.SmoothStep(0, 0.75f, d);
        }

        // Wysokość rysowanego terenu: pod gęstą siatką niżej niż ona, na jej skraju znowu zwykła.
        public float TerrainAt(MapData map, float x, float z)
        {
            float h = map.HeightAt(x, z), d = Math.Min(WaterDistance(x, z), GullyDistance(x, z, out _) + 1.2f);
            if (d >= Springs.CarveReach)
                return h;
            float low = Math.Min(SurfaceAt(map, x, z), h) - 0.25f;
            if (d < 1.6f)
                low = Math.Min(low, (PoolDistance(x, z) < 1.6f ? Level - Depth : low) - 0.3f);
            return low + (h - low) * Noise.SmoothStep(1.7f, Springs.CarveReach, d);
        }
    }

    public static class Springs
    {
        const int N = MapData.Resolution;
        public const float CarveReach = 2.8f;   // m od wody, do ilu teren jest obniżony (zakrywa go gęsta siatka)
        // [decyzja gracza z 2026-12-29] Strumyki mają bardzo różną długość. [liczby: propozycja Claude]
        public const float MinStream = 15f, MaxStream = 110f;
        const float StreamWaterGap = 20f, StreamStartGap = 25f;   // m: tyle przed wodą albo miejscem startu strumyk się kończy

        // Odległość od wody najbliższego źródła (m); duża liczba, gdy żadnego nie ma w pobliżu.
        public static float WaterDistance(MapData map, float x, float z)
        {
            float best = 1000f;
            foreach (var s in map.Springs)
                if (s.Near(x, z))
                    best = Math.Min(best, s.WaterDistance(x, z));
            return best;
        }

        // Wysokość widocznej ziemi: przy źródle z gęstej siatki, wszędzie indziej z mapy.
        public static float SurfaceAt(MapData map, float x, float z)
        {
            foreach (var s in map.Springs)
                if (s.Near(x, z) && s.WaterDistance(x, z) < CarveReach + 1.5f)
                    return s.SurfaceAt(map, x, z);
            return map.HeightAt(x, z);
        }

        // Stawia źródło w podanym miejscu: wytycza strumyk, usuwa drzewa i kamienie z wody.
        // null: nie da się tu poprowadzić strumyka w dół.
        public static SpringData Create(MapData map, SpringKind kind, float x, float z, float dirX, float dirZ, float size, int variant)
        {
            var s = new SpringData { Kind = kind, X = x, Z = z, DirX = dirX, DirZ = dirZ, Size = size, Variant = variant };
            // Skalne: górny brzeg niecki zawsze tuż pod końcem strugi (WaterView.RockFall).
            float toPool = kind == SpringKind.Rock ? 2.15f * size + s.HalfAlong * s.Wobble(-MathF.PI / 2) : 0;
            s.PoolX = x + dirX * toPool;
            s.PoolZ = z + dirZ * toPool;
            float level = float.MaxValue;
            for (int k = 0; k < 16; k++)
            {
                var p = s.PoolEdge(k * MathF.PI / 8, 0.2f);
                level = Math.Min(level, map.HeightAt(p.X, p.Y));
            }
            s.Level = level - 0.1f;
            if (!TraceStream(map, s) || !Free(map, s))
                return null;

            float x0 = s.PoolX - 14, x1 = s.PoolX + 14, z0 = s.PoolZ - 14, z1 = s.PoolZ + 14;
            foreach (var p in s.Stream)
            {
                x0 = Math.Min(x0, p.X - 14);
                x1 = Math.Max(x1, p.X + 14);
                z0 = Math.Min(z0, p.Y - 14);
                z1 = Math.Max(z1, p.Y + 14);
            }
            if (x0 < 4 || z0 < 4 || x1 > N - 4 || z1 > N - 4)
                return null;
            (s.MinX, s.MinZ, s.MaxX, s.MaxZ) = (x0, z0, x1, z1);

            map.Trees.RemoveAll(tree =>
            {
                if (!s.Near(tree.X, tree.Z))
                    return false;
                float d = s.WaterDistance(tree.X, tree.Z);
                float dx = tree.X - s.PoolX, dz = tree.Z - s.PoolZ;
                float along = dx * dirX + dz * dirZ, across = Math.Abs(-dx * dirZ + dz * dirX);
                // Przed źródłem i nad nim (w skale) wolne miejsce, żeby było je widać.
                bool front = along > 0 && along < 11 && across < 5.5f;
                bool rocks = kind == SpringKind.Rock && along > -9 && along < 3 && across < 4.5f;
                // Powalone drzewo i kłoda leżą na długość kilkunastu metrów, w dowolną stronę.
                bool lying = d < 13f && (tree.Kind >= TreeKind.FallenConifer || tree.Kind == TreeKind.DeadLog);
                return d < 2.2f || front || rocks || lying;
            });
            map.Rocks.RemoveAll(rock => s.Near(rock.X, rock.Z) && s.WaterDistance(rock.X, rock.Z) < 2f + rock.Size
                                        || kind == SpringKind.Rock && (rock.X - x) * (rock.X - x) + (rock.Z - z) * (rock.Z - z) < 64);
            map.Springs.Add(s);
            return s;
        }

        // [decyzja gracza z 2026-12-29] Losowo 1–3 źródła na mapę; gdy brakuje dobrych miejsc, mniej (nawet 0).
        // Wołane na samym końcu, po sprawdzeniu grywalności, z własnym losem: reszta mapy się nie zmienia.
        public static void Place(MapData map, MapRandom r)
        {
            int wanted = 1 + r.Next(3);
            var sites = new[] { Sites(map, SpringKind.Forest), Sites(map, SpringKind.Rock) };
            for (int k = 0; k < wanted; k++)
            {
                int kind = r.Next(2);
                // Brak miejsca na wylosowany rodzaj: próbujemy drugiego.
                if (!PlaceOne(map, r, (SpringKind)kind, sites[kind]))
                    PlaceOne(map, r, (SpringKind)(1 - kind), sites[1 - kind]);
            }
        }

        const int Tries = 60;
        const float SpringsApart = 300f, StartClearance = 40f, GullyClearance = 35f, SnowClearance = 85f;
        public const float WaterClearance = 80f;

        // Miejsca nadające się na źródło danego rodzaju, od najlepszego.
        static List<(float rate, float x, float z, float dirX, float dirZ)> Sites(MapData map, SpringKind kind)
        {
            var sites = new List<(float rate, float x, float z, float dirX, float dirZ)>();
            for (int z = 90; z < N - 90; z += 6)
            for (int x = 90; x < N - 90; x += 6)
            {
                float rate = Rate(map, kind, x, z, out float dirX, out float dirZ);
                if (rate > 0)
                    sites.Add((rate, x, z, dirX, dirZ));
            }
            sites.Sort((a, b) => a.rate != b.rate ? b.rate.CompareTo(a.rate) : a.z != b.z ? a.z.CompareTo(b.z) : a.x.CompareTo(b.x));
            return sites;
        }

        static bool PlaceOne(MapData map, MapRandom r, SpringKind kind, List<(float rate, float x, float z, float dirX, float dirZ)> sites)
        {
            // Los z lepszej połowy miejsc, żeby źródła nie stały zawsze w tym jednym najlepszym.
            int good = (sites.Count + 1) / 2;
            for (int t = 0; t < Tries && good > 0; t++)
            {
                var site = sites[r.Next(good)];
                float size = r.Range(0.85f, 1.2f);
                int variant = r.Next(1000000);
                bool close = Distance(site.x, site.z, map.StartPosition.X, map.StartPosition.Y) < StartClearance;
                foreach (var other in map.Springs)
                    close |= Distance(site.x, site.z, other.X, other.Z) < SpringsApart;
                if (!close && Create(map, kind, site.x, site.z, site.dirX, site.dirZ, size, variant) != null)
                    return true;
            }
            return false;
        }

        static float Distance(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

        // Czy źródło i jego strumyk leżą dość daleko od rzek, jezior, stawów, mokradeł, śniegu i jarów.
        static bool Free(MapData map, SpringData s)
        {
            const int step = 3;
            for (float z = -SnowClearance; z <= SnowClearance; z += step)
            for (float x = -SnowClearance; x <= SnowClearance; x += step)
            {
                float d = MathF.Sqrt(x * x + z * z);
                int cx = (int)(s.PoolX + x), cz = (int)(s.PoolZ + z);
                if (d > SnowClearance || !MapData.InBounds(cx, cz))
                    continue;
                if (map.Ground[MapData.Index(cx, cz)] == GroundKind.Snow || IsWet(map, cx, cz) && d < WaterClearance + step)
                    return false;
            }
            foreach (var gully in map.Gullies)
                foreach (var bed in gully.Bed)
                {
                    if (Distance(bed.X, bed.Y, s.PoolX, s.PoolZ) < GullyClearance)
                        return false;
                    foreach (var p in s.Stream)
                        if (Distance(bed.X, bed.Y, p.X, p.Y) < 15f)
                            return false;
                }
            return true;
        }

        // Jak dobre jest miejsce na źródło (0 = złe): u stóp zbocza, gdzie teren przechodzi w łagodny spadek, z dala od wody.
        public static float Rate(MapData map, SpringKind kind, float x, float z, out float dirX, out float dirZ)
        {
            dirX = dirZ = 0;
            const float r = 7f;
            if (x < 90 || z < 90 || x > N - 90 || z > N - 90)
                return 0;
            var type = map.TypeAt(x, z);
            var ground = map.GroundAt(x, z);
            if (IsWet(map, x, z) || type == TerrainType.Peak || ground == GroundKind.Snow || ground == GroundKind.Rock)
                return 0;
            float gx = map.HeightAt(x - r, z) - map.HeightAt(x + r, z), gz = map.HeightAt(x, z - r) - map.HeightAt(x, z + r);
            float len = MathF.Sqrt(gx * gx + gz * gz);
            if (len < 0.6f)
                return 0;
            (dirX, dirZ) = (gx / len, gz / len);
            float dx = dirX, dz = dirZ, h = map.HeightAt(x, z);
            float H(float along, float across) => map.HeightAt(x + dx * along - dz * across, z + dz * along + dx * across);
            float above = (H(-14, 0) - H(-2, 0)) / 12, near = (h - H(8, 0)) / 8, far = (h - H(26, 0)) / 26;
            float tilt = MathF.Abs(H(1, 5) - H(1, -5)) / 10;   // teren w poprzek ma być równy
            float minAbove = kind == SpringKind.Rock ? 0.35f : 0.22f;
            if (above < minAbove || near < 0.03f || near > 0.2f || far < 0.025f || far > 0.2f || tilt > 0.08f)
                return 0;
            for (int k = 0; k < 24; k++)
            for (int ring = 20; ring <= 80; ring += 20)
            {
                float a = k * MathF.PI / 12;
                if (IsWet(map, x + MathF.Cos(a) * ring, z + MathF.Sin(a) * ring))
                    return 0;
            }
            int trees = 0;
            for (int k = 0; k < 16; k++)
            {
                float a = k * MathF.PI / 8, d = k % 2 == 0 ? 8 : 16;
                int cx = (int)(x + MathF.Cos(a) * d), cz = (int)(z + MathF.Sin(a) * d);
                if (map.Forest[MapData.Index(cx, cz)] != 0)
                    trees++;
            }
            bool high = type == TerrainType.Mountain || map.TypeAt(x - dirX * 40, z - dirZ * 40) == TerrainType.Mountain;
            if (kind == SpringKind.Forest ? trees < 7 : !high)
                return 0;
            return 1 - MathF.Abs(above - (kind == SpringKind.Rock ? 0.6f : 0.33f)) - 2 * tilt - MathF.Abs(near - 0.08f);
        }

        static bool IsWet(MapData map, float x, float z)
        {
            int i = MapData.Index((int)x, (int)z);
            return map.WaterDepth[i] > 0 || map.StillWater[i] > 0 || map.Wetland[i] != WetlandKind.None;
        }

        static bool NearWet(MapData map, float x, float z)
        {
            for (int k = 0; k < 24; k++)
            {
                float a = k * MathF.PI / 6, d = k < 12 ? StreamWaterGap : StreamWaterGap / 2;
                if (IsWet(map, x + MathF.Cos(a) * d, z + MathF.Sin(a) * d))
                    return true;
            }
            return IsWet(map, x, z);
        }

        // Strumyk idzie w dół, lekko kręty, i zwęża się pod koniec.
        static bool TraceStream(MapData map, SpringData s)
        {
            uint hash = Noise.Hash(s.Variant, 17, 3);
            float wanted = MinStream + 1 + (hash & 0xFF) / 255f * (MaxStream - MinStream - 1), phase = (hash >> 8 & 0xFF) / 40f;
            var start = s.PoolEdge(MathF.PI / 2, -0.35f);
            float x = start.X, z = start.Y, hx = s.DirX, hz = s.DirZ, level = s.Level;
            for (int k = 0; k <= (int)wanted; k++)
            {
                float h = map.HeightAt(x, z);
                level = k == 0 ? level : Math.Min(level - 0.012f, h - 0.1f);
                if (h - level > 0.75f)
                    break;   // dalej teren się podnosi: strumyk tu się kończy
                if (x < 22 || z < 22 || x > N - 22 || z > N - 22 || NearWet(map, x, z)
                    || Distance(x, z, map.StartPosition.X, map.StartPosition.Y) < StreamStartGap)
                    break;
                s.Stream.Add(new Vec2(x, z));
                s.StreamLevels.Add(level);
                const float r = 3f;
                float gx = map.HeightAt(x - r, z) - map.HeightAt(x + r, z), gz = map.HeightAt(x, z - r) - map.HeightAt(x, z + r);
                float g = MathF.Sqrt(gx * gx + gz * gz) + 1e-4f, bend = k < 2 ? 0 : (0.6f * MathF.Sin(k / 2.7f + phase) + 0.3f * MathF.Sin(k / 1.3f + 2 * phase)) * MathF.Min(1, k / 4f);
                float pull = Math.Min(1, g / 0.3f) * 0.3f;
                float nx = hx + gx / g * pull, nz = hz + gz / g * pull, len = MathF.Sqrt(nx * nx + nz * nz);
                hx = nx / len;
                hz = nz / len;
                float sx = hx - hz * bend, sz = hz + hx * bend, sl = MathF.Sqrt(sx * sx + sz * sz);
                x += sx / sl;
                z += sz / sl;
            }
            int count = s.Stream.Count;
            if (count < MinStream + 1)
                return false;
            for (int k = 0; k < count; k++)
            {
                float t = k / (count - 1f);
                float taper = MathF.Max(0.65f, 1 - 14f / count);   // zwęża się dopiero na ostatnich kilkunastu metrach
                float width = 0.31f + 0.09f * MathF.Sin(k * 0.8f + phase) + 0.05f * MathF.Sin(k * 1.9f) - 0.06f * t;
                s.StreamHalfWidths.Add(width * (1 - 0.85f * Noise.SmoothStep(taper, 1f, t)));
            }
            return true;
        }
    }
}

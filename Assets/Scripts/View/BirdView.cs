// Ptaki nad mapą (decyzja gracza z 2026-12-11).
//
// Gdzie i jakie:
// - nad całą mapą: klucze gęsi albo żurawi lecą wysoko w kształcie litery V, raz na jakiś czas, z jednej krawędzi
//   mapy na drugą;
// - góry: orzeł i kruk krążą powoli nad szczytami i urwiskami;
// - łąki: skowronki zrywają się z trawy, jaskółki latają nisko, szybko i zygzakiem;
// - las: od czasu do czasu z koron zrywa się stadko drobnych ptaków i przelatuje do innych drzew; dzięcioł
//   przelatuje falistym lotem między drzewami;
// - rzeki i stawy: kaczki i łabędzie pływają po spokojnej wodzie, zimorodek przemyka nisko nad rzeką;
// - bagna: czaple i bociany stoją na płyciźnie, czasem robią parę kroków albo odlatują.
//
// Zasady (decyzje gracza):
// - A. Ptaki reagują na kamerę: gdy podlecisz blisko do kaczek, łabędzi, czapli, bociana albo skowronka,
//   zrywają się i odlatują.
// - B. Ptaki widać tylko z bliska (pojawiają się wokół kamery, jak kwiaty i kamyki). Wyjątek: klucze i krążące
//   ptaki drapieżne są zawsze, więc widać je też z daleka.
// - C. Najwięcej ptaków rano i wieczorem, w południe mniej, w nocy (prawie) wcale.
//
// Rysowanie: każdy gatunek ma prostą, kanciastą bryłę (jak drzewa) w kilku ułożeniach skrzydeł: 6 faz machnięcia,
// szybowanie i spoczynek (stoi albo pływa). Co klatkę zbieramy macierze ptaków i rysujemy je hurtowo
// (RenderMeshInstanced), materiałem drzew (Osada/Vegetation, bez kołysania). Ptaki żyją w czasie rzeczywistym,
// a nie w czasie gry: przy x4 nie latają 4 razy szybciej.
using System.Collections.Generic;
using Osada.Simulation.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Osada.View
{
    public sealed class BirdView
    {
        const int FlapPoses = 6;
        const int GlidePose = FlapPoses;
        const int RestPose = FlapPoses + 1;
        const int PoseCount = FlapPoses + 2;
        // [propozycja Claude] Drobne ptaki rysujemy trochę większe niż w naturze, żeby z kilkudziesięciu metrów
        // były czymś więcej niż kropką.
        const float SmallBirdBoost = 1.3f;

        enum Kind { Goose, Crane, Eagle, Raven, Lark, Swallow, Finch, Woodpecker, Duck, Swan, Kingfisher, Heron, Stork }
        enum Mode { Rest, Zigzag, Flee, Leave, Fly, Circle, Flock, River }
        enum Habitat { None, Meadow, CalmWater, BigWater, Shallow }

        // Wygląd i zachowanie gatunku.
        sealed class Species
        {
            public Kind Kind;
            public Mesh[] Poses;
            public RenderParams[] Parts;
            public readonly List<Matrix4x4>[] Items = new List<Matrix4x4>[PoseCount];
            public float Speed;        // m/s w locie
            public float FlapHz;       // machnięć na sekundę
            public float GlideShare;   // jaką część lotu szybuje (0..1)
            public float Radius;       // m: do tej odległości od kamery ptaki się pojawiają i są widoczne (B)
            public float Flee;         // m: kamera bliżej, to ptak się zrywa (A); 0 = nie reaguje
            public int Count;          // ile ptaków tego gatunku chcemy wokół kamery w najlepszej porze
            public Habitat Habitat;
            public float RestFloor;    // ptaki na wodzie i płyciźnie są też w nocy (śpią), w tej części
        }

        sealed class Bird
        {
            public Species S;
            public Mode Mode;
            public Vector3 Pos, Vel;
            public float Yaw, Bank, Flap, Timer, Timer2, Turn, Alt;
            public bool Gliding;
            public Vector3 Home, Target;
            public Flock Flock;
            public Vector3 Offset;
            public RiverPath River;
            public int RiverPoint, RiverStep;
            public Vector3 CircleCenter;
            public float CircleAngle, CircleRadius, CircleHeight, CircleSpeed;
            public bool Global, Dead;
        }

        sealed class Flock
        {
            public Vector3 Pos, Vel, Target;
            public float StartY, TargetY, Travel, Done;
            public bool V;
            public readonly List<Bird> Members = new List<Bird>();
            public bool Dead;
        }

        readonly MapData map;
        readonly List<Object> owned = new List<Object>();
        readonly Dictionary<Kind, Species> species = new Dictionary<Kind, Species>();
        readonly List<Bird> birds = new List<Bird>();
        readonly List<Flock> flocks = new List<Flock>();
        readonly System.Random random;
        readonly List<Vector3> raptorSpots = new List<Vector3>();
        readonly Plane[] planes = new Plane[6];
        Matrix4x4[] batch = new Matrix4x4[256];
        Vector3 eye;
        float activity, spawnTimer, vTimer, finchTimer, woodpeckerTimer, kingfisherTimer, clock;
        bool raptorsOut;

        public BirdView(MapData map, Material template)
        {
            this.map = map;
            random = new System.Random(map.Seed * 31 + 7);
            BuildSpecies(template);
            FindRaptorSpots();
            vTimer = Range(20f, 60f);
        }

        public void Destroy()
        {
            foreach (var asset in owned)
                if (asset != null)
                    Object.Destroy(asset);
            owned.Clear();
            birds.Clear();
            flocks.Clear();
        }

        // Do sprawdzania (testy, podgląd w edytorze): ile ptaków jakiego gatunku i w jakim stanie.
        public string Describe()
        {
            var counts = new SortedDictionary<string, int>();
            foreach (var b in birds)
            {
                string key = b.S.Kind + "/" + b.Mode;
                counts.TryGetValue(key, out int n);
                counts[key] = n + 1;
            }
            var text = new System.Text.StringBuilder();
            foreach (var pair in counts)
                text.Append(pair.Key).Append('=').Append(pair.Value).Append(' ');
            return text.ToString();
        }

        // Położenie pierwszego ptaka danego gatunku (nazwa jak w Kind), do ustawienia kamery przy nim.
        public bool Find(string kind, out Vector3 position, out Vector3 velocity)
        {
            foreach (var b in birds)
                if (b.S.Kind.ToString() == kind && !b.Dead)
                {
                    position = b.Pos;
                    velocity = b.Vel;
                    return true;
                }
            position = velocity = default;
            return false;
        }

        // --- Co klatkę -------------------------------------------------------------------------------------

        public void Update(float dt, float dayFraction, Camera camera)
        {
            if (camera == null)
                return;
            dt = Mathf.Min(dt, 0.1f);
            clock += dt;
            eye = camera.transform.position;
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            float hour = dayFraction * 24f;
            activity = Activity(hour);

            UpdateRaptors(hour);
            UpdateVFlocks(dt);
            spawnTimer -= dt;
            if (spawnTimer <= 0)
            {
                spawnTimer = 0.4f;
                SpawnAround();
            }
            SpawnEvents(dt);

            foreach (var flock in flocks)
                StepFlock(flock, dt);
            foreach (var bird in birds)
                Step(bird, dt);
            birds.RemoveAll(b => b.Dead);
            flocks.RemoveAll(f => f.Dead);

            Draw();
        }

        // C: ile ptaków w danej porze (0 w nocy, ok. 0,4 w południe, 1 rano i wieczorem).
        static float Activity(float hour)
        {
            if (hour < 4.5f || hour > 21.5f)
                return 0f;
            float ramp = Mathf.Clamp01(hour - 4.5f) * Mathf.Clamp01(21.5f - hour);
            float peaks = Mathf.Exp(-Sq((hour - 7f) / 1.8f)) + Mathf.Exp(-Sq((hour - 19f) / 1.8f));
            return ramp * (0.4f + 0.6f * Mathf.Min(1f, peaks));
        }

        static float Sq(float x) => x * x;
        float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
        bool Chance(float p) => random.NextDouble() < p;

        // --- Mapa -------------------------------------------------------------------------------------------

        static bool InMap(float x, float z) => x >= 0 && z >= 0 && x < MapData.SizeMeters && z < MapData.SizeMeters;
        static int Cell(float x, float z) =>
            MapData.Index(Mathf.Clamp((int)x, 0, MapData.Resolution - 1), Mathf.Clamp((int)z, 0, MapData.Resolution - 1));

        float Ground(float x, float z) => map.HeightAt(x, z);

        // Lustro wody stojącej albo grunt.
        float Surface(float x, float z)
        {
            int i = Cell(x, z);
            return map.StillWater[i] > 0 ? map.Heights[i] + map.StillWater[i] : map.HeightAt(x, z);
        }

        bool Is(Habitat habitat, float x, float z)
        {
            if (!InMap(x, z))
                return false;
            int i = Cell(x, z);
            var type = map.Types[i];
            switch (habitat)
            {
                case Habitat.Meadow:
                {
                    if (type != TerrainType.Meadow && type != TerrainType.Hill)
                        return false;
                    if (map.Forest[i] != 0 || map.StillWater[i] > 0 || map.WaterDepth[i] > 0)
                        return false;
                    var g = map.Ground[i];
                    return g == GroundKind.FertileMeadow || g == GroundKind.WetMeadow || g == GroundKind.DryGrassland
                           || g == GroundKind.Heath || g == GroundKind.AlpineMeadow;
                }
                case Habitat.CalmWater:
                    return map.StillWater[i] > 0.45f;
                case Habitat.BigWater:
                    return map.StillWater[i] > 0.8f && map.Wetland[i] != WetlandKind.Swamp && map.Wetland[i] != WetlandKind.AlderCarr;
                case Habitat.Shallow:
                    return map.StillWater[i] > 0.04f && map.StillWater[i] < 0.35f && map.Wetland[i] != WetlandKind.None
                           && map.Forest[i] == 0;
            }
            return false;
        }

        bool Forested(float x, float z) => InMap(x, z) && map.Forest[Cell(x, z)] >= 2;

        // Miejsca, nad którymi krążą orły i kruki: najwyższe punkty gór (albo wzgórz, gdy gór nie ma), daleko od siebie.
        void FindRaptorSpots()
        {
            var candidates = new List<Vector3>();
            for (int z = 64; z < MapData.Resolution - 64; z += 48)
            for (int x = 64; x < MapData.Resolution - 64; x += 48)
            {
                int i = MapData.Index(x, z);
                var t = map.Types[i];
                if (t == TerrainType.Mountain || t == TerrainType.Peak || (t == TerrainType.Hill && map.Heights[i] > map.MaxHeight * 0.4f))
                    candidates.Add(new Vector3(x, map.Heights[i] + map.CliffAt(x, z) * 20f, z));
            }
            candidates.Sort((a, b) => b.y.CompareTo(a.y));
            foreach (var c in candidates)
            {
                bool far = true;
                foreach (var s in raptorSpots)
                    if ((new Vector2(c.x - s.x, c.z - s.z)).magnitude < 550f)
                        far = false;
                if (far)
                    raptorSpots.Add(new Vector3(c.x, map.HeightAt(c.x, c.z), c.z));
                if (raptorSpots.Count == 3)
                    break;
            }
        }

        // --- Ptaki zawsze widoczne (B: wyjątek) ----------------------------------------------------------

        // Orły i kruki krążą od rana do wieczora (8–19), w nocy siedzą (nie rysujemy ich).
        void UpdateRaptors(float hour)
        {
            bool day = hour > 8f && hour < 19f;
            if (day == raptorsOut)
                return;
            raptorsOut = day;
            if (!day)
            {
                foreach (var b in birds)
                    if (b.Mode == Mode.Circle)
                        b.Dead = true;
                return;
            }
            for (int k = 0; k < raptorSpots.Count; k++)
            {
                var spot = raptorSpots[k];
                var s = species[k == 1 ? Kind.Raven : Kind.Eagle];
                var b = new Bird { S = s, Mode = Mode.Circle, Global = true, CircleCenter = spot };
                b.CircleRadius = s.Kind == Kind.Raven ? Range(45f, 80f) : Range(80f, 150f);
                b.CircleHeight = spot.y + Range(60f, 130f);
                b.CircleAngle = Range(0f, Mathf.PI * 2f);
                b.CircleSpeed = (Chance(0.5f) ? 1f : -1f) * s.Speed / b.CircleRadius;
                b.Gliding = true;
                birds.Add(b);
            }
        }

        // Klucz gęsi albo żurawi: raz na kilka minut, za dnia, przez całą mapę.
        void UpdateVFlocks(float dt)
        {
            if (activity <= 0f)
                return;
            vTimer -= dt * Mathf.Max(activity, 0.3f);
            if (vTimer > 0f)
                return;
            vTimer = Range(120f, 300f);
            var kind = Chance(0.6f) ? Kind.Goose : Kind.Crane;
            var s = species[kind];
            // Start za jedną krawędzią mapy, cel za przeciwną.
            float size = MapData.SizeMeters, margin = 400f;
            float a = Range(0f, Mathf.PI * 2f);
            var center = new Vector3(size / 2, 0, size / 2);
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var side = new Vector3(-dir.z, 0, dir.x) * Range(-500f, 500f);
            float reach = size * 0.75f + margin;
            var flock = new Flock { V = true, Pos = center - dir * reach + side, Vel = dir * s.Speed };
            flock.Pos.y = map.MaxHeight + Range(90f, 170f);
            flock.Target = center + dir * reach + side;
            int count = 7 + random.Next(13);
            float spacing = kind == Kind.Goose ? 3.2f : 4f;
            for (int k = 0; k < count; k++)
            {
                int rank = (k + 1) / 2;
                float sideSign = k % 2 == 0 ? 1f : -1f;
                var b = new Bird
                {
                    S = s, Mode = Mode.Flock, Flock = flock, Global = true,
                    Offset = new Vector3(sideSign * rank * spacing * 0.8f, Range(-0.4f, 0.4f), -rank * spacing),
                    Flap = Range(0f, 1f)
                };
                flock.Members.Add(b);
                birds.Add(b);
            }
            flocks.Add(flock);
        }

        // --- Ptaki wokół kamery (B) -----------------------------------------------------------------------

        int Alive(Species s)
        {
            int n = 0;
            foreach (var b in birds)
                if (b.S == s && !b.Dead && b.Mode != Mode.Leave && b.Mode != Mode.Flee)
                    n++;
            return n;
        }

        // Losowy punkt wokół kamery, w zasięgu widoczności gatunku. Blisko i na widoku ptak nie może się pojawić
        // znikąd, więc tam szukamy tylko poza kadrem.
        bool PickSpot(Species s, Habitat habitat, out Vector3 spot)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float a = Range(0f, Mathf.PI * 2f);
                float r = s.Radius * Mathf.Sqrt(Range(0.02f, 1f));
                float x = eye.x + Mathf.Cos(a) * r, z = eye.z + Mathf.Sin(a) * r;
                if (!Is(habitat, x, z))
                    continue;
                var p = new Vector3(x, Surface(x, z), z);
                float d = Vector3.Distance(p, eye);
                if (d > s.Radius * 0.95f)
                    continue;
                if (d < s.Radius * 0.6f && GeometryUtility.TestPlanesAABB(planes, new Bounds(p + Vector3.up, Vector3.one * 3f)))
                    continue;
                spot = p;
                return true;
            }
            spot = default;
            return false;
        }

        void SpawnAround()
        {
            foreach (var s in species.Values)
            {
                if (s.Count == 0 || s.Habitat == Habitat.None)
                    continue;
                float wanted = s.Count * Mathf.Max(activity, s.RestFloor);
                int alive = Alive(s);
                if (alive >= Mathf.RoundToInt(wanted))
                {
                    // Za dużo (np. przyszło południe): od czasu do czasu któryś odlatuje.
                    if (alive > Mathf.RoundToInt(wanted) + 1 && Chance(0.05f))
                        foreach (var b in birds)
                            if (b.S == s && b.Mode == Mode.Rest)
                            {
                                TakeOff(b, Random2D());
                                break;
                            }
                    continue;
                }
                var habitat = s.Habitat;
                if (s.Kind == Kind.Swallow && Chance(0.3f))
                    habitat = Habitat.CalmWater;     // jaskółki łowią też nad wodą
                if (s.Kind == Kind.Stork && Chance(0.4f))
                    habitat = Habitat.Meadow;        // bocian chodzi też po łące
                if (!PickSpot(s, habitat, out var spot))
                    continue;
                int group = s.Kind == Kind.Duck ? 1 + random.Next(4) : s.Kind == Kind.Swan ? 2 : 1;
                for (int k = 0; k < group; k++)
                {
                    var p = spot + new Vector3(Range(-5f, 5f), 0, Range(-5f, 5f)) * (k == 0 ? 0 : 1);
                    if (k > 0 && !Is(habitat, p.x, p.z))
                        continue;
                    p.y = Surface(p.x, p.z);
                    SpawnLocal(s, p);
                }
            }
        }

        void SpawnLocal(Species s, Vector3 p)
        {
            var b = new Bird { S = s, Pos = p, Home = p, Yaw = Range(0f, 360f), Flap = Range(0f, 1f) };
            if (s.Kind == Kind.Swallow)
            {
                b.Mode = Mode.Zigzag;
                b.Alt = Range(1.5f, 6f);
                b.Pos.y += b.Alt;
                b.Timer2 = Range(25f, 60f);
            }
            else
            {
                b.Mode = Mode.Rest;
                b.Timer = Range(2f, 8f);
            }
            birds.Add(b);
        }

        Vector3 Random2D()
        {
            float a = Range(0f, Mathf.PI * 2f);
            return new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
        }

        // Stadka w lesie, dzięcioł i zimorodek: pojawiają się od czasu do czasu, gdy kamera jest blisko ich miejsc.
        void SpawnEvents(float dt)
        {
            if (activity <= 0f)
                return;
            finchTimer -= dt * activity;
            woodpeckerTimer -= dt * activity;
            kingfisherTimer -= dt * activity;

            if (finchTimer <= 0f)
            {
                finchTimer = Range(5f, 12f);
                int alive = 0;
                foreach (var f in flocks)
                    if (!f.V)
                        alive++;
                var s = species[Kind.Finch];
                if (alive < 2 && PickForest(s.Radius, out var from) && PickForestNear(from, 60f, 160f, out var to))
                    StartForestFlock(s, from, to);
            }
            if (woodpeckerTimer <= 0f)
            {
                woodpeckerTimer = Range(15f, 35f);
                var s = species[Kind.Woodpecker];
                if (Alive(s) == 0 && PickForest(s.Radius, out var from) && PickForestNear(from, 35f, 100f, out var to))
                {
                    var b = new Bird { S = s, Mode = Mode.Fly, Pos = from, Home = from, Target = to };
                    birds.Add(b);
                }
            }
            if (kingfisherTimer <= 0f)
            {
                kingfisherTimer = Range(12f, 30f);
                var s = species[Kind.Kingfisher];
                if (Alive(s) == 0)
                    StartKingfisher(s);
            }
        }

        bool PickForest(float radius, out Vector3 spot)
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                float a = Range(0f, Mathf.PI * 2f), r = radius * Mathf.Sqrt(Range(0.05f, 0.9f));
                float x = eye.x + Mathf.Cos(a) * r, z = eye.z + Mathf.Sin(a) * r;
                if (!Forested(x, z))
                    continue;
                spot = new Vector3(x, Ground(x, z) + Range(9f, 13f), z);   // w koronach drzew
                if (Vector3.Distance(spot, eye) < radius)
                    return true;
            }
            spot = default;
            return false;
        }

        bool PickForestNear(Vector3 from, float min, float max, out Vector3 spot)
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                float a = Range(0f, Mathf.PI * 2f), r = Range(min, max);
                float x = from.x + Mathf.Cos(a) * r, z = from.z + Mathf.Sin(a) * r;
                if (!Forested(x, z))
                    continue;
                spot = new Vector3(x, Ground(x, z) + Range(9f, 13f), z);
                return true;
            }
            spot = default;
            return false;
        }

        void StartForestFlock(Species s, Vector3 from, Vector3 to)
        {
            var flock = new Flock { Pos = from, Target = to, StartY = from.y, TargetY = to.y };
            flock.Travel = Vector3.Distance(new Vector3(from.x, 0, from.z), new Vector3(to.x, 0, to.z));
            int count = 5 + random.Next(7);
            for (int k = 0; k < count; k++)
            {
                var b = new Bird
                {
                    S = s, Mode = Mode.Flock, Flock = flock, Pos = from, Flap = Range(0f, 1f),
                    Offset = new Vector3(Range(-3f, 3f), Range(-1.5f, 1.5f), Range(-3f, 3f)),
                    Timer = Range(0f, 10f)
                };
                flock.Members.Add(b);
                birds.Add(b);
            }
            flocks.Add(flock);
        }

        void StartKingfisher(Species s)
        {
            RiverPath best = null;
            int bestPoint = 0;
            float bestDist = s.Radius * 0.8f;
            foreach (var river in map.Rivers)
                for (int k = 0; k < river.Points.Count; k += 2)
                {
                    var p = river.Points[k];
                    float d = Vector3.Distance(eye, new Vector3(p.X, river.Levels[k], p.Y));
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = river;
                        bestPoint = k;
                    }
                }
            if (best == null)
                return;
            int step = Chance(0.5f) ? 1 : -1;
            // Wlatuje z dala od kamery: start kilkanaście punktów rzeki wcześniej.
            int start = Mathf.Clamp(bestPoint - step * 12, 0, best.Points.Count - 1);
            var sp = best.Points[start];
            var b = new Bird
            {
                S = s, Mode = Mode.River, River = best, RiverPoint = start, RiverStep = step,
                Pos = new Vector3(sp.X, best.Levels[start] + 1f, sp.Y), Flap = Range(0f, 1f)
            };
            birds.Add(b);
        }

        // --- Ruch -------------------------------------------------------------------------------------------

        static Vector3 Forward(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0, Mathf.Cos(yaw * Mathf.Deg2Rad));

        void TakeOff(Bird b, Vector3 away)
        {
            away.y = 0;
            if (away.sqrMagnitude < 0.01f)
                away = Random2D();
            away.Normalize();
            if (b.S.Kind == Kind.Lark)
            {
                // Skowronek zrywa się i leci zygzakiem nisko nad łąką, potem siada gdzie indziej.
                b.Mode = Mode.Zigzag;
                b.Yaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
                b.Alt = Range(1.5f, 5f);
                b.Timer2 = Range(5f, 14f);
                b.Home = b.Pos + away * 25f;
                return;
            }
            b.Mode = Mode.Flee;
            b.Vel = away * b.S.Speed * 0.5f + Vector3.up * b.S.Speed * 0.35f;
            b.Timer = Range(2f, 3.5f);
            b.Target = b.Pos + away * Range(300f, 500f);
            b.Target.y = Ground(b.Target.x, b.Target.z) + Range(20f, 45f);
            b.Gliding = false;
        }

        void Step(Bird b, float dt)
        {
            if (b.Dead)
                return;
            var s = b.S;
            float distEye = Vector3.Distance(b.Pos, eye);
            if (!b.Global && b.Mode != Mode.Flock && distEye > s.Radius * (b.Mode == Mode.River ? 1.6f : 1.25f))
            {
                b.Dead = true;   // za daleko od kamery: znika (B)
                return;
            }
            float prevYaw = b.Yaw;
            switch (b.Mode)
            {
                case Mode.Rest: StepRest(b, dt, distEye); break;
                case Mode.Zigzag: StepZigzag(b, dt); break;
                case Mode.Flee:
                    b.Vel = Vector3.MoveTowards(b.Vel, (b.Target - b.Pos).normalized * s.Speed, s.Speed * 0.6f * dt);
                    b.Vel.y = Mathf.Max(b.Vel.y, 0.5f);
                    b.Pos += b.Vel * dt;
                    b.Timer -= dt;
                    if (b.Timer <= 0)
                        b.Mode = Mode.Leave;
                    break;
                case Mode.Leave:
                    FlyTowards(b, b.Target, dt);
                    if (Vector3.Distance(b.Pos, b.Target) < 10f)
                        b.Dead = true;
                    break;
                case Mode.Fly: StepWoodpecker(b, dt); break;
                case Mode.Circle: StepCircle(b, dt); break;
                case Mode.Flock: StepMember(b, dt); break;
                case Mode.River: StepRiver(b, dt); break;
            }

            if (b.Mode != Mode.Rest && b.Mode != Mode.Circle && b.Vel.sqrMagnitude > 0.01f)
                b.Yaw = Mathf.Atan2(b.Vel.x, b.Vel.z) * Mathf.Rad2Deg;
            float turn = Mathf.DeltaAngle(prevYaw, b.Yaw) / Mathf.Max(dt, 0.001f);
            if (b.Mode != Mode.Circle)
                b.Bank = Mathf.Lerp(b.Bank, Mathf.Clamp(-turn * 0.25f, -45f, 45f), 1f - Mathf.Exp(-dt * 6f));

            // Skrzydła: szybowanie od czasu do czasu (duże ptaki), inaczej machanie.
            if (b.Mode != Mode.Rest)
            {
                if (s.GlideShare > 0 && b.Mode != Mode.Flee && b.Mode != Mode.Fly)
                {
                    b.Timer2 -= dt;
                    if (b.Mode == Mode.Circle || b.Mode == Mode.Flock || b.Mode == Mode.Leave)
                    {
                        b.Timer -= dt;
                        if (b.Timer <= 0)
                        {
                            b.Gliding = Chance(s.GlideShare);
                            b.Timer = b.Gliding ? Range(3f, 9f) : Range(1.2f, 3f);
                        }
                    }
                }
                if (!b.Gliding)
                    b.Flap += dt * s.FlapHz * (b.Mode == Mode.Flee ? 1.4f : 1f);
            }
        }

        void StepRest(Bird b, float dt, float distEye)
        {
            var s = b.S;
            // A: kamera za blisko, ptak się zrywa i odlatuje od niej.
            if (s.Flee > 0 && distEye < s.Flee)
            {
                TakeOff(b, b.Pos - eye);
                return;
            }
            bool swimmer = s.Kind == Kind.Duck || s.Kind == Kind.Swan;
            if (swimmer)
            {
                // Kaczki i łabędzie powoli pływają; przy brzegu zawracają.
                b.Yaw += b.Turn * dt;
                var next = b.Pos + Forward(b.Yaw) * (s.Kind == Kind.Swan ? 0.3f : 0.4f) * dt;
                if (Is(s.Habitat, next.x + Forward(b.Yaw).x * 2f, next.z + Forward(b.Yaw).z * 2f))
                    b.Pos = next;
                else
                    b.Turn = 60f;
            }
            else if (b.Timer2 > 0)
            {
                // Czapla i bocian: parę kroków.
                b.Timer2 -= dt;
                var next = b.Pos + Forward(b.Yaw) * 0.35f * dt;
                if (Is(Habitat.Shallow, next.x, next.z) || Is(Habitat.Meadow, next.x, next.z))
                    b.Pos = next;
                else
                    b.Timer2 = 0;
            }
            b.Pos.y = Surface(b.Pos.x, b.Pos.z);

            b.Timer -= dt;
            if (b.Timer > 0)
                return;
            b.Timer = Range(2f, 8f);
            b.Turn = swimmer ? Range(-25f, 25f) : 0f;
            if (Chance(s.Kind == Kind.Lark ? 0.25f : 0.03f))
            {
                TakeOff(b, Random2D());    // od czasu do czasu odlatuje sam
                return;
            }
            if (!swimmer)
            {
                b.Yaw += Range(-50f, 50f);
                if ((s.Kind == Kind.Heron || s.Kind == Kind.Stork) && Chance(0.4f))
                    b.Timer2 = Range(1.5f, 4f);
            }
        }

        // Skowronek i jaskółka: nisko, szybko, ostre skręty co chwilę; nie odlatują daleko od swojego miejsca.
        void StepZigzag(Bird b, float dt)
        {
            var s = b.S;
            b.Timer -= dt;
            if (b.Timer <= 0)
            {
                b.Timer = Range(0.3f, 0.9f);
                b.Turn = (Chance(0.5f) ? 1f : -1f) * Range(60f, 220f);
                b.Alt = s.Kind == Kind.Swallow ? Range(1f, 7f) : Range(1.2f, 5f);
            }
            var toHome = b.Home - b.Pos;
            toHome.y = 0;
            if (toHome.magnitude > 45f)
            {
                float want = Mathf.Atan2(toHome.x, toHome.z) * Mathf.Rad2Deg;
                b.Turn = Mathf.Sign(Mathf.DeltaAngle(b.Yaw, want)) * 200f;
            }
            b.Yaw += b.Turn * dt;
            var f = Forward(b.Yaw) * s.Speed;
            float ground = Surface(b.Pos.x, b.Pos.z);
            float y = Mathf.Lerp(b.Pos.y, ground + b.Alt, 1f - Mathf.Exp(-dt * 2.5f));
            b.Vel = new Vector3(f.x, (y - b.Pos.y) / Mathf.Max(dt, 0.001f), f.z);
            b.Pos = new Vector3(b.Pos.x + f.x * dt, y, b.Pos.z + f.z * dt);

            b.Timer2 -= dt;
            if (b.Timer2 > 0)
                return;
            if (s.Kind == Kind.Lark && Is(Habitat.Meadow, b.Pos.x, b.Pos.z))
            {
                b.Mode = Mode.Rest;          // siada w trawie
                b.Pos.y = Ground(b.Pos.x, b.Pos.z);
                b.Timer = Range(4f, 15f);
                b.Bank = 0;
            }
            else if (s.Kind == Kind.Swallow)
            {
                b.Mode = Mode.Leave;         // jaskółka odlatuje dalej
                b.Target = b.Pos + Forward(b.Yaw) * 300f;
                b.Target.y = Ground(b.Target.x, b.Target.z) + 15f;
            }
            else
                b.Timer2 = 2f;
        }

        void FlyTowards(Bird b, Vector3 target, float dt)
        {
            var want = (target - b.Pos).normalized * b.S.Speed;
            b.Vel = Vector3.MoveTowards(b.Vel, want, b.S.Speed * 0.8f * dt);
            b.Pos += b.Vel * dt;
            float floor = Ground(b.Pos.x, b.Pos.z) + 4f;
            if (b.Pos.y < floor)
                b.Pos.y = floor;
        }

        // Dzięcioł: falisty lot (kilka machnięć w górę, potem ze złożonymi skrzydłami w dół) do innego drzewa.
        void StepWoodpecker(Bird b, float dt)
        {
            var flat = b.Target - b.Pos;
            flat.y = 0;
            float dist = flat.magnitude;
            if (dist < 2f)
            {
                b.Dead = true;    // usiadł na drzewie, chowa się w koronie
                return;
            }
            var dir = flat / dist;
            float wave = Mathf.Sin(clock * 5.5f);
            b.Gliding = wave < 0;
            float total = Vector3.Distance(new Vector3(b.Home.x, 0, b.Home.z), new Vector3(b.Target.x, 0, b.Target.z));
            float t = 1f - dist / Mathf.Max(total, 1f);
            float y = Mathf.Lerp(b.Home.y, b.Target.y, t) + Mathf.Sin(t * Mathf.PI) * 3f + wave * 0.8f;
            b.Vel = dir * b.S.Speed + Vector3.up * (y - b.Pos.y) / Mathf.Max(dt, 0.001f) * 0.2f;
            b.Pos = new Vector3(b.Pos.x + dir.x * b.S.Speed * dt, y, b.Pos.z + dir.z * b.S.Speed * dt);
        }

        // Orzeł i kruk: powolne koła, środek koła wędruje po okolicy szczytu.
        void StepCircle(Bird b, float dt)
        {
            b.CircleAngle += b.CircleSpeed * dt;
            var c = b.CircleCenter + new Vector3(Mathf.Sin(clock * 0.011f + b.CircleRadius) * 150f, 0,
                                                 Mathf.Cos(clock * 0.008f + b.CircleRadius) * 150f);
            var p = c + new Vector3(Mathf.Cos(b.CircleAngle), 0, Mathf.Sin(b.CircleAngle)) * b.CircleRadius;
            p.y = b.CircleHeight + Mathf.Sin(clock * 0.07f + b.CircleRadius) * 15f;
            p.y = Mathf.Max(p.y, Ground(p.x, p.z) + 35f);
            b.Vel = (p - b.Pos) / Mathf.Max(dt, 0.001f);
            if (b.Pos == Vector3.zero)
                b.Vel = Vector3.zero;
            b.Pos = p;
            if (b.Vel.sqrMagnitude > 0.01f)
                b.Yaw = Mathf.Atan2(b.Vel.x, b.Vel.z) * Mathf.Rad2Deg;
            b.Bank = -Mathf.Sign(b.CircleSpeed) * 20f;
        }

        void StepFlock(Flock f, float dt)
        {
            if (f.V)
            {
                f.Pos += f.Vel * dt;
                if (Vector3.Dot(f.Target - f.Pos, f.Vel) < 0)
                {
                    f.Dead = true;
                    foreach (var m in f.Members)
                        m.Dead = true;
                }
                return;
            }
            // Stadko w lesie: lot od korony do korony, falisty, na końcu chowa się w drzewach.
            var flat = f.Target - f.Pos;
            flat.y = 0;
            float dist = flat.magnitude;
            var speed = species[Kind.Finch].Speed;
            if (dist < 3f)
            {
                f.Dead = true;
                foreach (var m in f.Members)
                    m.Dead = true;
                return;
            }
            var dir = flat / dist;
            float t = 1f - dist / Mathf.Max(f.Travel, 1f);
            float y = Mathf.Lerp(f.StartY, f.TargetY, t) + Mathf.Sin(t * Mathf.PI) * 6f;
            f.Vel = new Vector3(dir.x * speed, (y - f.Pos.y) / Mathf.Max(dt, 0.001f), dir.z * speed);
            f.Pos = new Vector3(f.Pos.x + dir.x * speed * dt, y, f.Pos.z + dir.z * speed * dt);
            if (Vector3.Distance(f.Pos, eye) > species[Kind.Finch].Radius * 1.3f)
            {
                f.Dead = true;
                foreach (var m in f.Members)
                    m.Dead = true;
            }
        }

        void StepMember(Bird b, float dt)
        {
            var f = b.Flock;
            if (f == null || f.Dead)
            {
                b.Dead = true;
                return;
            }
            Vector3 offset = b.Offset;
            if (f.V)
            {
                var yawRot = Quaternion.LookRotation(new Vector3(f.Vel.x, 0, f.Vel.z));
                offset = yawRot * b.Offset + Vector3.up * Mathf.Sin(clock * 0.9f + b.Offset.x) * 0.4f;
            }
            else
            {
                b.Timer += dt;
                offset += new Vector3(Mathf.Sin(b.Timer * 2.1f), Mathf.Sin(b.Timer * 3.3f) * 0.6f, Mathf.Cos(b.Timer * 1.7f)) * 0.8f;
            }
            var p = f.Pos + offset;
            b.Vel = f.Vel;
            b.Pos = p;
        }

        // Zimorodek: szybko, nisko nad rzeką, wzdłuż jej biegu.
        void StepRiver(Bird b, float dt)
        {
            var river = b.River;
            int next = b.RiverPoint + b.RiverStep;
            if (next < 0 || next >= river.Points.Count)
            {
                b.Dead = true;
                return;
            }
            var np = river.Points[next];
            var target = new Vector3(np.X, river.Levels[next] + 0.9f, np.Y);
            var to = target - b.Pos;
            float move = b.S.Speed * dt;
            while (to.magnitude < move)
            {
                b.RiverPoint = next;
                next += b.RiverStep;
                if (next < 0 || next >= river.Points.Count)
                {
                    b.Dead = true;
                    return;
                }
                np = river.Points[next];
                target = new Vector3(np.X, river.Levels[next] + 0.9f, np.Y);
                to = target - b.Pos;
            }
            b.Vel = to.normalized * b.S.Speed;
            b.Pos += b.Vel * dt;
        }

        // --- Rysowanie --------------------------------------------------------------------------------------

        void Draw()
        {
            foreach (var s in species.Values)
                foreach (var list in s.Items)
                    list.Clear();

            foreach (var b in birds)
            {
                if (b.Dead)
                    continue;
                var s = b.S;
                int pose;
                if (b.Mode == Mode.Rest)
                    pose = RestPose;
                else if (b.Gliding)
                    pose = GlidePose;
                else
                    pose = (int)((b.Flap - Mathf.Floor(b.Flap)) * FlapPoses) % FlapPoses;
                if (s.Poses[pose] == null)
                    pose = GlidePose;
                float pitch = 0f;
                if (b.Mode != Mode.Rest)
                {
                    float horizontal = new Vector2(b.Vel.x, b.Vel.z).magnitude;
                    pitch = -Mathf.Atan2(b.Vel.y, Mathf.Max(horizontal, 0.1f)) * Mathf.Rad2Deg * 0.6f;
                    pitch = Mathf.Clamp(pitch, -35f, 35f);
                }
                var rotation = Quaternion.Euler(0, b.Yaw, 0) * Quaternion.Euler(pitch, 0, b.Bank);
                s.Items[pose].Add(Matrix4x4.TRS(b.Pos, rotation, Vector3.one));
            }

            foreach (var s in species.Values)
                for (int pose = 0; pose < PoseCount; pose++)
                {
                    var list = s.Items[pose];
                    if (list.Count == 0 || s.Poses[pose] == null)
                        continue;
                    if (batch.Length < list.Count)
                        batch = new Matrix4x4[Mathf.NextPowerOfTwo(list.Count)];
                    list.CopyTo(batch);
                    var mesh = s.Poses[pose];
                    for (int k = 0; k < mesh.subMeshCount && k < s.Parts.Length; k++)
                        if (mesh.GetIndexCount(k) > 0)
                            Graphics.RenderMeshInstanced(s.Parts[k], mesh, k, batch, list.Count);
                }
        }

        // --- Gatunki i bryły ---------------------------------------------------------------------------------

        // Kształt ptaka (m). Bryła patrzy w +z, góra to +y.
        struct Shape
        {
            public float BodyLen, BodyW, BodyH, Neck, Head, Beak, Span, Chord, Tail, TailW, Legs, LegTrail;
            public bool LongNeckUp, ForkTail, NeckTuckedInFlight, Swims;
        }

        void BuildSpecies(Material template)
        {
            Color c(float r, float g, float b) => new Color(r, g, b);
            // Kolory: [0] tułów, [1] skrzydła i ogon, [2] głowa i szyja, [3] dziób i nogi.
            Add(Kind.Goose, template, new Shape { BodyLen = 0.75f, BodyW = 0.24f, BodyH = 0.21f, Neck = 0.32f, Head = 0.1f, Beak = 0.055f,
                    Span = 1.6f, Chord = 0.28f, Tail = 0.14f, TailW = 0.16f },
                new[] { c(0.48f, 0.45f, 0.4f), c(0.33f, 0.31f, 0.29f), c(0.12f, 0.11f, 0.1f), c(0.85f, 0.55f, 0.25f) },
                speed: 16f, flapHz: 3f, glide: 0.1f);
            Add(Kind.Crane, template, new Shape { BodyLen = 0.8f, BodyW = 0.22f, BodyH = 0.22f, Neck = 0.5f, Head = 0.1f, Beak = 0.1f,
                    Span = 2.1f, Chord = 0.36f, Tail = 0.15f, TailW = 0.2f, LegTrail = 0.5f },
                new[] { c(0.56f, 0.57f, 0.6f), c(0.2f, 0.2f, 0.22f), c(0.12f, 0.12f, 0.12f), c(0.25f, 0.25f, 0.25f) },
                speed: 14f, flapHz: 2.2f, glide: 0.2f);
            Add(Kind.Eagle, template, new Shape { BodyLen = 0.78f, BodyW = 0.24f, BodyH = 0.22f, Neck = 0.1f, Head = 0.11f, Beak = 0.06f,
                    Span = 2.1f, Chord = 0.48f, Tail = 0.3f, TailW = 0.32f },
                new[] { c(0.33f, 0.23f, 0.14f), c(0.26f, 0.18f, 0.11f), c(0.62f, 0.5f, 0.32f), c(0.85f, 0.7f, 0.2f) },
                speed: 9f, flapHz: 2f, glide: 0.92f);
            Add(Kind.Raven, template, new Shape { BodyLen = 0.55f, BodyW = 0.16f, BodyH = 0.15f, Neck = 0.08f, Head = 0.08f, Beak = 0.07f,
                    Span = 1.2f, Chord = 0.26f, Tail = 0.22f, TailW = 0.18f },
                new[] { c(0.06f, 0.06f, 0.07f), c(0.05f, 0.05f, 0.06f), c(0.07f, 0.07f, 0.08f), c(0.04f, 0.04f, 0.04f) },
                speed: 10f, flapHz: 3f, glide: 0.7f);
            Add(Kind.Lark, template, Small(new Shape { BodyLen = 0.17f, BodyW = 0.05f, BodyH = 0.05f, Neck = 0.01f, Head = 0.035f, Beak = 0.015f,
                    Span = 0.33f, Chord = 0.07f, Tail = 0.07f, TailW = 0.05f, Legs = 0.03f }),
                new[] { c(0.55f, 0.45f, 0.32f), c(0.42f, 0.33f, 0.23f), c(0.5f, 0.4f, 0.28f), c(0.45f, 0.38f, 0.3f) },
                speed: 9f, flapHz: 11f, glide: 0f, radius: 130f, flee: 16f, count: 6, habitat: Habitat.Meadow);
            Add(Kind.Swallow, template, Small(new Shape { BodyLen = 0.15f, BodyW = 0.045f, BodyH = 0.045f, Neck = 0.01f, Head = 0.032f, Beak = 0.008f,
                    Span = 0.34f, Chord = 0.055f, Tail = 0.09f, TailW = 0.06f, ForkTail = true }),
                new[] { c(0.08f, 0.1f, 0.26f), c(0.06f, 0.07f, 0.18f), c(0.6f, 0.22f, 0.12f), c(0.05f, 0.05f, 0.05f) },
                speed: 13f, flapHz: 8f, glide: 0f, radius: 140f, flee: 0f, count: 6, habitat: Habitat.Meadow);
            Add(Kind.Finch, template, Small(new Shape { BodyLen = 0.14f, BodyW = 0.05f, BodyH = 0.05f, Neck = 0.01f, Head = 0.035f, Beak = 0.012f,
                    Span = 0.25f, Chord = 0.06f, Tail = 0.06f, TailW = 0.045f }),
                new[] { c(0.55f, 0.4f, 0.32f), c(0.3f, 0.3f, 0.26f), c(0.4f, 0.45f, 0.5f), c(0.5f, 0.45f, 0.4f) },
                speed: 10f, flapHz: 13f, glide: 0f, radius: 170f);
            Add(Kind.Woodpecker, template, Small(new Shape { BodyLen = 0.23f, BodyW = 0.065f, BodyH = 0.065f, Neck = 0.02f, Head = 0.045f, Beak = 0.035f,
                    Span = 0.4f, Chord = 0.09f, Tail = 0.09f, TailW = 0.06f }),
                new[] { c(0.85f, 0.83f, 0.78f), c(0.08f, 0.08f, 0.09f), c(0.7f, 0.1f, 0.1f), c(0.2f, 0.2f, 0.2f) },
                speed: 8f, flapHz: 10f, glide: 0f, radius: 150f);
            Add(Kind.Duck, template, new Shape { BodyLen = 0.5f, BodyW = 0.21f, BodyH = 0.16f, Neck = 0.13f, Head = 0.08f, Beak = 0.06f,
                    Span = 0.9f, Chord = 0.17f, Tail = 0.07f, TailW = 0.12f, Swims = true },
                new[] { c(0.52f, 0.47f, 0.4f), c(0.38f, 0.33f, 0.28f), c(0.08f, 0.32f, 0.16f), c(0.85f, 0.75f, 0.2f) },
                speed: 14f, flapHz: 6f, glide: 0.05f, radius: 220f, flee: 32f, count: 6, habitat: Habitat.CalmWater, restFloor: 0.35f);
            Add(Kind.Swan, template, new Shape { BodyLen = 1.0f, BodyW = 0.38f, BodyH = 0.3f, Neck = 0.75f, Head = 0.13f, Beak = 0.1f,
                    Span = 2.2f, Chord = 0.4f, Tail = 0.12f, TailW = 0.2f, LongNeckUp = true, Swims = true },
                new[] { c(0.93f, 0.93f, 0.9f), c(0.88f, 0.88f, 0.86f), c(0.93f, 0.93f, 0.9f), c(0.9f, 0.45f, 0.12f) },
                speed: 15f, flapHz: 3f, glide: 0.1f, radius: 260f, flee: 42f, count: 2, habitat: Habitat.BigWater, restFloor: 0.5f);
            Add(Kind.Kingfisher, template, Small(new Shape { BodyLen = 0.14f, BodyW = 0.05f, BodyH = 0.05f, Neck = 0.01f, Head = 0.045f, Beak = 0.05f,
                    Span = 0.25f, Chord = 0.06f, Tail = 0.035f, TailW = 0.04f }),
                new[] { c(0.85f, 0.45f, 0.15f), c(0.05f, 0.38f, 0.65f), c(0.1f, 0.48f, 0.8f), c(0.05f, 0.05f, 0.05f) },
                speed: 15f, flapHz: 13f, glide: 0f, radius: 130f);
            Add(Kind.Heron, template, new Shape { BodyLen = 0.5f, BodyW = 0.15f, BodyH = 0.17f, Neck = 0.5f, Head = 0.08f, Beak = 0.13f,
                    Span = 1.8f, Chord = 0.36f, Tail = 0.12f, TailW = 0.14f, Legs = 0.5f, LegTrail = 0.45f, LongNeckUp = true, NeckTuckedInFlight = true },
                new[] { c(0.6f, 0.62f, 0.66f), c(0.36f, 0.37f, 0.42f), c(0.9f, 0.9f, 0.88f), c(0.85f, 0.72f, 0.3f) },
                speed: 8f, flapHz: 2.3f, glide: 0.25f, radius: 240f, flee: 55f, count: 3, habitat: Habitat.Shallow, restFloor: 0.4f);
            Add(Kind.Stork, template, new Shape { BodyLen = 0.6f, BodyW = 0.2f, BodyH = 0.2f, Neck = 0.32f, Head = 0.08f, Beak = 0.18f,
                    Span = 2.0f, Chord = 0.38f, Tail = 0.13f, TailW = 0.16f, Legs = 0.55f, LegTrail = 0.5f, LongNeckUp = true },
                new[] { c(0.93f, 0.92f, 0.88f), c(0.07f, 0.07f, 0.08f), c(0.93f, 0.92f, 0.88f), c(0.82f, 0.22f, 0.1f) },
                speed: 9f, flapHz: 2.2f, glide: 0.45f, radius: 240f, flee: 45f, count: 1, habitat: Habitat.Shallow, restFloor: 0.2f);
        }

        static Shape Small(Shape s)
        {
            float k = SmallBirdBoost;
            s.BodyLen *= k; s.BodyW *= k; s.BodyH *= k; s.Neck *= k; s.Head *= k; s.Beak *= k;
            s.Span *= k; s.Chord *= k; s.Tail *= k; s.TailW *= k; s.Legs *= k;
            return s;
        }

        void Add(Kind kind, Material template, Shape shape, Color[] colors, float speed, float flapHz, float glide,
                 float radius = 0f, float flee = 0f, int count = 0, Habitat habitat = Habitat.None, float restFloor = 0f)
        {
            var s = new Species
            {
                Kind = kind, Speed = speed, FlapHz = flapHz, GlideShare = glide, Radius = radius, Flee = flee,
                Count = count, Habitat = habitat, RestFloor = restFloor, Poses = new Mesh[PoseCount],
                Parts = new RenderParams[colors.Length]
            };
            for (int k = 0; k < PoseCount; k++)
                s.Items[k] = new List<Matrix4x4>();
            for (int pose = 0; pose < FlapPoses; pose++)
            {
                // Faza machnięcia: 0 skrzydła w górze, połowa w dole.
                float angle = Mathf.Cos(pose / (float)FlapPoses * Mathf.PI * 2f) * 48f + 4f;
                s.Poses[pose] = Own(BuildBird(shape, angle, false, kind + "_flap" + pose));
            }
            s.Poses[GlidePose] = Own(BuildBird(shape, kind == Kind.Eagle || kind == Kind.Raven ? 8f : 3f, false, kind + "_glide"));
            bool rests = habitat != Habitat.None;
            if (rests)
                s.Poses[RestPose] = Own(BuildBird(shape, 0f, true, kind + "_rest"));
            for (int k = 0; k < colors.Length; k++)
            {
                var m = Own(new Material(template) { name = "Bird_" + kind + k });
                m.SetColor("_BaseColor", colors[k]);
                m.SetFloat("_Sway", 0f);
                m.SetFloat("_Flutter", 0f);
                m.SetFloat("_Smoothness", 0.15f);
                m.enableInstancing = true;
                s.Parts[k] = new RenderParams(m)
                {
                    shadowCastingMode = ShadowCastingMode.On,
                    receiveShadows = true,
                    worldBounds = new Bounds(Vector3.zero, Vector3.one * 100000f)
                };
            }
            species[kind] = s;
        }

        T Own<T>(T asset) where T : Object
        {
            owned.Add(asset);
            return asset;
        }

        // Kanciasta bryła ptaka. wing: kąt skrzydeł (stopnie, + w górę); rest: siedzi albo pływa (skrzydła złożone,
        // ptak brodzący stoi na nogach, pływający ma lustro wody w y = 0); w locie środek tułowia jest w zerze.
        static Mesh BuildBird(Shape s, float wing, bool rest, string name)
        {
            var b = new Builder(4);
            float y0 = 0f;
            if (rest)
                y0 = s.Swims ? s.BodyH * 0.2f : s.Legs + s.BodyH * 0.5f;
            var center = new Vector3(0, y0, 0);
            var front = center + new Vector3(0, 0, s.BodyLen * 0.5f);
            var back = center + new Vector3(0, 0, -s.BodyLen * 0.5f);
            if (rest && s.Legs > 0.2f)
            {
                // Brodzący: tułów lekko pochylony (ogon niżej).
                front.y += s.BodyLen * 0.12f;
                back.y -= s.BodyLen * 0.12f;
            }
            b.Spindle(0, back, front, s.BodyW * 0.5f, s.BodyH * 0.5f, 0.55f);

            // Szyja i głowa.
            var neckBase = Vector3.Lerp(back, front, 0.88f) + Vector3.up * s.BodyH * 0.15f;
            Vector3 head;
            bool up = rest && (s.LongNeckUp || s.Swims);
            if (up)
                head = neckBase + new Vector3(0, s.Neck * 0.92f, s.Neck * (s.LongNeckUp ? 0.15f : 0.45f));
            else if (!rest && s.NeckTuckedInFlight)
                head = neckBase + new Vector3(0, s.Neck * 0.15f, s.Neck * 0.3f);
            else
                head = neckBase + new Vector3(0, s.Neck * 0.2f, s.Neck);
            if (s.Neck > 0.03f)
                b.Spindle(2, neckBase, head, s.Head * 0.32f, s.Head * 0.32f, 0.5f);
            var fwd = Vector3.forward;
            b.Spindle(2, head - fwd * s.Head * 0.55f, head + fwd * s.Head * 0.55f, s.Head * 0.45f, s.Head * 0.5f, 0.45f);
            b.Spindle(3, head + fwd * s.Head * 0.4f, head + fwd * (s.Head * 0.45f + s.Beak) - Vector3.up * s.Beak * 0.08f,
                Mathf.Max(s.Head * 0.18f, 0.006f), Mathf.Max(s.Head * 0.14f, 0.005f), 0.05f);

            // Ogon.
            var tailRoot = back + new Vector3(0, s.BodyH * 0.1f, s.BodyLen * 0.08f);
            var tailEnd = tailRoot + new Vector3(0, rest && s.Swims ? s.Tail * 0.3f : -s.Tail * 0.05f, -s.Tail);
            if (s.ForkTail)
            {
                b.TwoSided(1, tailRoot + Vector3.right * s.TailW * 0.3f, tailRoot - Vector3.right * s.TailW * 0.3f, tailEnd + Vector3.right * s.TailW * 0.5f);
                b.TwoSided(1, tailRoot + Vector3.right * s.TailW * 0.3f, tailRoot - Vector3.right * s.TailW * 0.3f, tailEnd - Vector3.right * s.TailW * 0.5f);
            }
            else
                b.Quad(1, tailRoot + Vector3.right * s.TailW * 0.3f, tailEnd + Vector3.right * s.TailW * 0.5f,
                       tailEnd - Vector3.right * s.TailW * 0.5f, tailRoot - Vector3.right * s.TailW * 0.3f);

            if (rest)
            {
                // Złożone skrzydła przylegające do boków.
                for (int side = -1; side <= 1; side += 2)
                {
                    var shoulder = center + new Vector3(side * s.BodyW * 0.5f, s.BodyH * 0.25f, s.BodyLen * 0.25f);
                    var tip = back + new Vector3(side * s.BodyW * 0.3f, s.BodyH * 0.25f, -s.Tail * 0.5f);
                    var low = center + new Vector3(side * s.BodyW * 0.52f, -s.BodyH * 0.1f, s.BodyLen * 0.05f);
                    b.TwoSided(1, shoulder, tip, low);
                    if (s.Legs > 0)
                    {
                        // Nogi.
                        var hip = center + new Vector3(side * s.BodyW * 0.22f, -s.BodyH * 0.3f, 0);
                        var foot = new Vector3(side * s.BodyW * 0.22f, 0, s.BodyLen * 0.05f);
                        b.Spindle(3, foot, hip, Mathf.Max(s.Legs * 0.025f, 0.004f), Mathf.Max(s.Legs * 0.025f, 0.004f), 0.5f);
                    }
                }
                return b.Build(name);
            }

            // Skrzydła w locie: część wewnętrzna i zewnętrzna (bardziej wygięta), zwężona ku końcowi.
            float half = s.Span * 0.5f - s.BodyW * 0.4f;
            float inner = half * 0.45f, outer = half * 0.55f;
            float a1 = wing * Mathf.Deg2Rad, a2 = wing * 1.35f * Mathf.Deg2Rad;
            for (int side = -1; side <= 1; side += 2)
            {
                var root = center + new Vector3(side * s.BodyW * 0.4f, s.BodyH * 0.25f, s.BodyLen * 0.08f);
                var elbow = root + new Vector3(side * Mathf.Cos(a1) * inner, Mathf.Sin(a1) * inner, -s.Chord * 0.05f);
                var tip = elbow + new Vector3(side * Mathf.Cos(a2) * outer, Mathf.Sin(a2) * outer, -s.Chord * 0.3f);
                var rf = root + Vector3.forward * s.Chord * 0.45f;
                var rb = root - Vector3.forward * s.Chord * 0.55f;
                var ef = elbow + Vector3.forward * s.Chord * 0.42f;
                var eb = elbow - Vector3.forward * s.Chord * 0.55f;
                b.Quad(1, rf, ef, eb, rb);
                var tf = tip + Vector3.forward * s.Chord * 0.08f;
                var tb = tip - Vector3.forward * s.Chord * 0.2f;
                b.Quad(1, ef, tf, tb, eb);
            }
            if (s.LegTrail > 0)
            {
                var hip = back + new Vector3(0, -s.BodyH * 0.1f, s.BodyLen * 0.15f);
                b.Spindle(3, hip - Vector3.forward * s.LegTrail, hip, 0.012f, 0.012f, 0.5f);
            }
            return b.Build(name);
        }

        // Kanciaste bryły: każdy trójkąt ma własne wierzchołki (płaskie ściany, jak drzewa).
        sealed class Builder
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<int>[] triangles;

            public Builder(int submeshes)
            {
                triangles = new List<int>[submeshes];
                for (int k = 0; k < submeshes; k++)
                    triangles[k] = new List<int>();
            }

            // Trójkąt zwrócony na zewnątrz od punktu inside.
            void Outward(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
            {
                var n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0)
                    (b, c) = (c, b);
                Add(sub, a, b, c);
            }

            void Add(int sub, Vector3 a, Vector3 b, Vector3 c)
            {
                var t = triangles[sub];
                t.Add(vertices.Count); vertices.Add(a);
                t.Add(vertices.Count); vertices.Add(b);
                t.Add(vertices.Count); vertices.Add(c);
            }

            public void TwoSided(int sub, Vector3 a, Vector3 b, Vector3 c)
            {
                Add(sub, a, b, c);
                Add(sub, a, c, b);
            }

            public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                TwoSided(sub, a, b, c);
                TwoSided(sub, a, c, d);
            }

            // Wrzeciono z sześciokątnym przekrojem od from do to, najszersze w części mid długości.
            public void Spindle(int sub, Vector3 from, Vector3 to, float rx, float ry, float mid)
            {
                var axis = to - from;
                var dir = axis.normalized;
                var right = Vector3.Cross(Vector3.up, dir);
                if (right.sqrMagnitude < 0.001f)
                    right = Vector3.right;
                right.Normalize();
                var upv = Vector3.Cross(dir, right).normalized;
                var c = from + axis * mid;
                var ring = new Vector3[6];
                for (int k = 0; k < 6; k++)
                {
                    float a = k / 6f * Mathf.PI * 2f;
                    ring[k] = c + right * Mathf.Cos(a) * rx + upv * Mathf.Sin(a) * ry;
                }
                for (int k = 0; k < 6; k++)
                {
                    var p = ring[k];
                    var q = ring[(k + 1) % 6];
                    Outward(sub, to, p, q, c);
                    Outward(sub, from, q, p, c);
                }
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name, subMeshCount = triangles.Length };
                mesh.SetVertices(vertices);
                for (int k = 0; k < triangles.Length; k++)
                    mesh.SetTriangles(triangles[k], k);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}

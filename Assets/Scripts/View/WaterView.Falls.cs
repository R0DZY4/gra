// Wodospady (decyzja gracza 2026-12-29: wysoki próg i kaskada, jak na makietach). Tylko obraz. [liczby: propozycja Claude]
//
// Siatka rzeki ma oczka 2 m, więc nie narysuje pionowej wody. Rzeka jest dlatego przecięta równo na krawędzi progu: górna część
// kończy się na krawędzi, dolna zaczyna pod nią. Między nimi wisi osobna, mała siatka (jedna na próg):
//   - tafla: przejrzysta, turkusowa, spada prawie pionowo. [decyzja gracza 2026-12-29] Przejście z rzeki jest płynne: tafla zaczyna się
//     już na rzece, niewidoczna, stopniowo ją zastępuje i przegina się przez krawędź szerokim łukiem,
//   - pasma tuż przed nią: białe i bladoniebieskie, różnej szerokości, rozszerzają się ku dołowi,
//   - cząsteczki jak na makiecie gracza (2026-12-29): białe płatki spadające z wodą, sześciokątne płaty piany odpływające od stóp
//     progu i krople wyskakujące łukiem. Rusza nimi shader (Osada/Waterfall), więc nic nie liczymy co klatkę.
// Skałę za wodą, bloki po bokach i głazy stawia VegetationView.Falls.
using System.Collections.Generic;
using Osada.Simulation.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Osada.View
{
    public sealed partial class WaterView
    {
        // Jak daleko od ściany spada woda (m w poziomie): 0,8 przy niskim progu, do 1,9 przy najwyższym.
        internal static float FallReach(float height) => Mathf.Lerp(0.8f, 1.9f, Mathf.InverseLerp(1.5f, 14f, height));

        // Głazy na krawędzi, na których woda się rozdziela (położenie w poprzek progu i wielkość, m).
        // Te same dla pasm wody i dla kamieni w VegetationView.Falls.
        internal static (float across, float size)[] LipStones(MapData map, WaterfallData f, int step)
        {
            var s = f.Steps[step];
            var random = new System.Random(map.Seed * 31 + (int)f.X * 7 + step);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            float At(float share) => Mathf.Lerp(-s.Left, s.Right, share);
            if (f.Kind == WaterfallKind.Cascade)
                return new[] { (At(R(0.3f, 0.7f)), R(1.4f, 2f)) };
            float big = Mathf.Clamp(f.HalfWidth * 0.24f, 1.8f, 3.2f);
            return new[] { (At(0.33f + R(-0.04f, 0.04f)), big * R(0.9f, 1.15f)), (At(0.75f + R(-0.04f, 0.04f)), big * R(0.75f, 1f)) };
        }

        static List<WaterfallStep> Lips(MapData map)
        {
            var all = new List<WaterfallStep>();
            foreach (var f in map.Waterfalls)
                foreach (var s in f.Steps)
                    all.Add(Inside(s));
            return all;
        }

        // Boki tafli zaginają się w dół (BuildFall, bends), więc jej płaska część kończy się trochę przed brzegiem. Dzięki temu woda na progu
        // ma szerokość rzeki, a nie jest od niej nagle szersza (decyzja gracza 2026-12-29).
        const float LipInset = 0.4f;

        static WaterfallStep Inside(WaterfallStep s)
        {
            s.Left -= LipInset;
            s.Right -= LipInset;
            return s;
        }

        const float Shoulder = 1.8f;  // m przed krawędzią, na których brzeg już opada i rzeka kończy się równo po bokach (WaterView.Split)
        const float ShoreSpare = 0.8f, ShoreSlant = 1.1f;   // o ile m siatka rzeki wystaje tam za bok tafli i o ile więcej na każdy metr wyżej
        const float LipZone = 5f;   // m od krawędzi, w których lustro wynika z samej linii progu

        // Czy punkt leży przy krawędzi progu; along: m za krawędzią (ujemne: nad progiem).
        static bool NearLip(List<WaterfallStep> lips, float x, float z, out WaterfallStep lip, out float along)
        {
            foreach (var s in lips)
            {
                float dx = x - s.X, dz = z - s.Z, across = -dx * s.DirZ + dz * s.DirX;
                along = dx * s.DirX + dz * s.DirZ;
                if (Mathf.Abs(along) > LipZone || across < -s.Left - 7f || across > s.Right + 7f)
                    continue;
                lip = s;
                return true;
            }
            lip = default;
            along = 0;
            return false;
        }

        // Dodatkowy nurt przy progu. flow: ruch (m/s), look: siła do wyglądu (powyżej ok. 2,5 shader robi z wody białą pianę).
        // Nad krawędzią woda tylko przyspiesza. Pod wysokim progiem gęsta piana zanika po ok. dwóch połowach szerokości rzeki,
        // pod progiem kaskady już po kilku metrach.
        static void FallRush(MapData map, float x, float z, ref Vector2 flow, ref float look)
        {
            foreach (var f in map.Waterfalls)
            {
                bool cascade = f.Kind == WaterfallKind.Cascade;
                if (cascade)
                {
                    // Kaskada jest spokojna także w przełomie: między progami i tuż za nimi mniej białej wody.
                    var a = f.Steps[0];
                    var b = f.Steps[f.Steps.Length - 1];
                    float first = (x - a.X) * a.DirX + (z - a.Z) * a.DirZ, last = (x - b.X) * b.DirX + (z - b.Z) * b.DirZ;
                    if (Mathf.Abs(-(x - a.X) * a.DirZ + (z - a.Z) * a.DirX) < f.HalfWidth * 2f + 6f)
                        look *= 1 - 0.55f * Mathf.SmoothStep(0, 1, (first + 6f) / 6f) * (1 - Mathf.SmoothStep(0, 1, (last - 4f) / 14f));
                }
                else
                {
                    // W kotle wysokiego progu też (nawet w przełomie), ale dopiero za krawędzią, bo piana z rzeki przelewa się przez próg: pianę robią tu płaty z makiety, a nie szum na rzece.
                    var a = f.Steps[0];
                    float past = (x - a.X) * a.DirX + (z - a.Z) * a.DirZ;
                    if (Mathf.Abs(-(x - a.X) * a.DirZ + (z - a.Z) * a.DirX) < f.HalfWidth * 2f + 6f)
                        look *= past < 0 ? 1 : 1 - 0.75f * (1 - Mathf.SmoothStep(0, 1, (past - f.HalfWidth) / (2f * f.HalfWidth)));
                }
                foreach (var s in f.Steps)
                {
                    float dx = x - s.X, dz = z - s.Z;
                    float along = dx * s.DirX + dz * s.DirZ, across = -dx * s.DirZ + dz * s.DirX;
                    float reach = cascade ? 4.5f : 2f * f.HalfWidth + 3f;
                    if (along < -8f || along > reach || across < -s.Left * 1.6f || across > s.Right * 1.6f)
                        continue;
                    if (along < 0)
                    {
                        flow += new Vector2(s.DirX, s.DirZ) * Mathf.SmoothStep(0, 1, (along + 8f) / 8f);
                        continue;
                    }
                    float edge = Mathf.Abs(across) / (across < 0 ? s.Left : s.Right);
                    // Najgęściej przy samych stopach, dalej szybko coraz rzadziej: płaty, potem pojedyncze strzępy.
                    float left = 1 - along / reach;
                    float power = left * left * (1 - 0.7f * Mathf.SmoothStep(0, 1, (edge - 0.8f) / 0.7f));
                    float patches = Mathf.PerlinNoise(across / 3.5f + s.X * 0.13f, along / 7f + s.Z * 0.07f);
                    power *= 0.4f + 1.05f * patches;
                    flow += new Vector2(s.DirX, s.DirZ) * (power * (cascade ? 0.8f : 1.8f));
                    look += power * (cascade ? 1f : 1.6f);   // samą pianę robią płaty (BuildFall)
                }
            }
        }

        // --- Siatka spadającej wody ---------------------------------------------------------------

        sealed class FallMesh
        {
            readonly List<Vector3> points = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>(), strands = new List<Vector2>();
            readonly List<Color32> colors = new List<Color32>();
            readonly List<Vector4> motions = new List<Vector4>(), falls = new List<Vector4>(), rivers = new List<Vector4>();
            readonly List<int> triangles = new List<int>();

            // Kierunek w dół rzeki (x, z), zasięg spadania i wysokość progu: takie same dla całej siatki.
            public Vector4 Fall;

            public int Add(Vector3 p, Vector2 uv, float strand, int kind, float shade, float white, float alpha = 1f, Vector4 motion = default, Vector4 river = default)
            {
                motions.Add(motion);
                falls.Add(Fall);
                rivers.Add(river);
                points.Add(p);
                uvs.Add(uv);
                strands.Add(new Vector2(strand, kind));
                colors.Add(new Color(shade, white, 0, alpha));
                return points.Count - 1;
            }

            public void Triangle(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }

            public void Quad(int a, int b, int c, int d)
            {
                Triangle(a, b, c);
                Triangle(b, d, c);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                if (points.Count > 65000)
                    mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(points);
                mesh.SetUVs(0, uvs);
                mesh.SetUVs(1, strands);
                mesh.SetUVs(2, motions);
                mesh.SetUVs(3, falls);
                mesh.SetUVs(4, rivers);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var bounds = mesh.bounds;
                bounds.Expand(Fall.w * 2f + 12f);   // cząsteczki wylatują poza miejsca, w których są zapisane
                mesh.bounds = bounds;
                return mesh;
            }
        }

        void AddFalls(MapData map, WaterGrid grid)
        {
            if (map.Waterfalls.Count == 0)
                return;
            var look = Own(new Material(Resources.Load<Shader>("Shaders/Waterfall")) { name = "Waterfall" });
            foreach (string color in new[] { "_ShallowColor", "_DeepColor", "_FoamColor" })
                look.SetColor(color, material.GetColor(color));
            look.SetColor("_RiverFoamColor", material.GetColor("_FoamColor"));
            // Ciepła korekcja barw (GameBootstrap) robi z białego krem, więc pasma i cząsteczki są tu trochę chłodniejsze: wychodzą białe.
            look.SetColor("_FoamColor", new Color(0.98f, 1.03f, 1.12f));
            look.SetColor("_PaleColor", new Color(0.72f, 0.89f, 0.93f));
            look.SetTexture("_NormalMap", material.GetTexture("_NormalMap"));
            var spray = Own(new Material(Resources.Load<Shader>("Shaders/WaterSpray")) { name = "Waterfall spray" });
            spray.SetTexture("_BaseMap", Own(SoftDot(64)));

            foreach (var f in map.Waterfalls)
                for (int k = 0; k < f.Steps.Length; k++)
                {
                    var mesh = Own(BuildFall(map, grid, f, k));
                    var go = new GameObject("Waterfall");
                    go.transform.SetParent(root, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = look;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    AddSpray(f, f.Steps[k], spray);
                }
        }

        static Mesh BuildFall(MapData map, WaterGrid grid, WaterfallData f, int step)
        {
            var s = Inside(f.Steps[step]);
            bool cascade = f.Kind == WaterfallKind.Cascade;
            var b = new FallMesh();
            var random = new System.Random(map.Seed * 17 + (int)f.Z * 3 + step);
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            float height = s.Top - s.Bottom, reach = FallReach(height);
            var down = new Vector3(s.DirX, 0, s.DirZ);
            var side = new Vector3(-s.DirZ, 0, s.DirX);
            // Punkt tafli: t 0 na krawędzi, 1 u stóp; ujemne: jeszcze na rzece (-1 = apron metrów przed krawędzią).
            // W dół woda leci coraz szybciej, a w poziomie najpierw szybko, potem prawie wcale: na krawędzi robi się obły garb zamiast
            // ostrego zagięcia. Ten sam łuk liczy shader (Osada/Waterfall, Over) dla płatków.
            float apron = cascade ? 3f : 6f;
            float Out(float t) => t < 0 ? apron * t : reach * (0.85f * (1 - (1 - t) * (1 - t) * (1 - t)) + 0.15f * t);
            Vector3 At(float across, float t, float front)
            {
                float over = Mathf.Clamp01(t * 6f), drop = t < 0 ? 0 : height * t * t;
                return new Vector3(s.X, s.Top - drop + 0.03f + front * (1 - over), s.Z) + side * across + down * (Out(t) + front * over);
            }
            b.Fall = new Vector4(s.DirX, s.DirZ, reach, height);
            // Makieta ma próg 6 m. Wyższy i szerszy próg ma większe pasma i cząsteczki, żeby z daleka wyglądał tak samo.
            float scale = Mathf.Lerp(0.8f, 1.6f, Mathf.InverseLerp(2f, 14f, height));
            float Down(float t) => (t < 0 ? 0 : height * t * t) + Out(t);   // m drogi wody, na rzece ujemne
            // Krycie: nad progiem rośnie od zera, więc rzeka zmienia się w taflę bez widocznej linii.
            // Przy samym brzegu (inside: m od niego) tafla pojawia się dopiero tuż przed krawędzią, żeby nie kładła się na plaży.
            float Cover(float inside, float t) => t >= 0 ? 1 : Mathf.SmoothStep(0, 1, 1 + t) * Mathf.Lerp(Mathf.Clamp01(inside / 1.5f), 1, Mathf.InverseLerp(-2.5f, -1f, Out(t)));

            // Tafla, z lekkimi fałdami, żeby nie była równą płytą.
            const int rows = 26, before0 = 6;   // before0 rzędów leży jeszcze na rzece
            int columns = Mathf.Max(4, Mathf.RoundToInt((s.Left + s.Right) / 1.3f));
            // Boki: nad krawędzią tafla zagina się w dół jak woda na rogu, a w spadku rozchyla się i chowa w ziemi i za blokami, więc nie ma szpar.
            var bends = new (float outside, float drop)[] { (0, 0), (0.4f, 0.12f), (0.8f, 0.55f), (1.1f, 1.6f) };
            int edges = bends.Length - 1, last = columns + 2 * edges;
            var sheet = new int[(last + 1) * (rows + 1)];
            for (int c = 0; c <= last; c++)
            {
                var bend = bends[Mathf.Max(0, Mathf.Max(edges - c, c - columns - edges))];
                float bank = Mathf.Lerp(-s.Left, s.Right, (c - edges) / (float)columns), fold = R(-0.12f, 0.12f);
                for (int r = 0; r <= rows; r++)
                {
                    float t = r < before0 ? r / (float)before0 - 1 : (r - before0) / (float)(rows - before0);
                    float spread = Mathf.SmoothStep(0, 1, t / 0.35f);
                    float across = bank + bend.outside * (1 + 0.4f * spread) * (c < edges ? -1 : 1);
                    var at = At(across, t, t < 0 ? 0 : fold) + Vector3.down * (Mathf.Min(bend.drop, height * 0.4f) * (1 - spread));
                    // Piana rzeki płynie dalej po tafli: ten sam nurt i siła piany co w siatce rzeki. Za krawędzią zostają wartości sprzed niej
                    // (3 m wcześniej, żeby nie wziąć ich z kotła).
                    var line = new Vector3(s.X, 0, s.Z) + side * across;
                    var from = new Vector3(s.X, 0, s.Z) + side * bank + down * Mathf.Min(Out(t), -3f);
                    // Przed samą krawędzią woda jest płytka i pasma piany z nurtu by zanikły, więc ich siłę bierzemy też z dalszej wody.
                    var water = grid.WaterAt(from.x, from.z);
                    for (int back = 6; back <= 9; back += 3)
                        water.z = Mathf.Max(water.z, grid.WaterAt(s.X + side.x * bank - down.x * back, s.Z + side.z * bank - down.z * back).z);
                    float inside = Mathf.Min(bank + s.Left, s.Right - bank);
                    sheet[c * (rows + 1) + r] = b.Add(at, new Vector2(across, Down(t)), 0, 0, 1, 0, Cover(inside, t),
                        water, new Vector4(line.x, line.z, inside, 0));
                }
            }
            for (int c = 0; c < last; c++)
            for (int r = 0; r < rows; r++)
            {
                int a = c * (rows + 1) + r;
                b.Quad(sheet[a], sheet[a + rows + 1], sheet[a + 1], sheet[a + rows + 2]);
            }

            // Pasma o czystych krawędziach: białe i (co trzecie) bladoniebieskie, między nimi prześwituje tafla. Za głazem na krawędzi pasma nie ma.
            var stones = LipStones(map, f, step);
            for (float across = -s.Left + 0.2f * scale; across < s.Right; across += R(0.55f, 1.05f) * scale)
            {
                float half = R(0.13f, 0.37f) * scale, start = R(0f, 1f) < 0.6f ? R(cascade ? -0.9f : -0.6f, -0.2f) : R(-0.1f, 0.12f), bend = R(0f, 6f);
                bool white = R(0f, 1f) < 0.65f, behind = false;
                foreach (var stone in stones)
                    behind |= Mathf.Abs(across - stone.across) < stone.size * 0.4f + half * 0.5f;
                if (behind)
                    continue;
                if (Mathf.Min(across + s.Left, s.Right - across) < 1.5f)
                    start = Mathf.Max(start, -0.1f);   // przy brzegu nie zaczyna się na plaży
                int before = 0;
                const int cuts = 22;
                for (int r = 0; r <= cuts; r++)
                {
                    float t = Mathf.Lerp(start, 1f, r / (float)cuts);
                    // Pasmo wyrasta z rzeki: zaczyna się węższe i przezroczyste i dopiero za krawędzią ma pełną szerokość.
                    float grown = Mathf.SmoothStep(0, 1, (t - start) / (0.3f - start * 0.5f)), clear = Mathf.SmoothStep(0, 1, (t - start) / (cascade ? 0.6f : 0.4f));
                    float wide = half * (0.6f + 0.65f * Mathf.Max(0, t)) * (0.45f + 0.55f * grown), middle = across + Mathf.Sin(r + bend) * 0.05f * scale;
                    float cover = (white ? 0.86f : 0.72f) * clear;
                    int l = b.Add(At(middle - wide, t, 0.07f), new Vector2(across - wide, Down(t)), -1, 1, 1, white ? 1 : 0, cover);
                    b.Add(At(middle + wide, t, 0.07f), new Vector2(across + wide, Down(t)), 1, 1, 1, white ? 1 : 0, cover);
                    if (r > 0)
                        b.Quad(before, before + 1, l, l + 1);
                    before = l;
                }
            }

            // Cząsteczki (liczby na metr z makiety). motion: x faza 0..1, y obiegów na sekundę, z zasięg ruchu (m), w w poprzek progu (m).
            float width = s.Left + s.Right;
            Vector3 Lip(float across) => new Vector3(s.X, s.Top, s.Z) + side * across;
            Vector3 Foot(float across) => new Vector3(s.X, s.Bottom, s.Z) + side * across + down * reach;

            // Płatki: podłużne, spadają po łuku razem z wodą.
            int flecks = Mathf.Min(Mathf.RoundToInt(width * height * 1.4f / (scale * scale)), 320);
            for (int n = 0; n < flecks; n++)
            {
                float across = R(-s.Left + 0.2f, s.Right - 0.2f), w = R(0.045f, 0.095f) * scale, h = R(0.22f, 0.48f) * scale;
                var motion = new Vector4(R(0f, 1f), R(0.65f, 0.95f) / (0.5f + 0.12f * height), 0, 0);
                int v = b.Add(Lip(across), new Vector2(-w, -h), 0, 3, 1, 1, 0.9f, motion);
                b.Add(Lip(across), new Vector2(w, -h), 0, 3, 1, 1, 0.9f, motion);
                b.Add(Lip(across), new Vector2(-w, h), 0, 3, 1, 1, 0.9f, motion);
                b.Add(Lip(across), new Vector2(w, h), 0, 3, 1, 1, 0.9f, motion);
                b.Quad(v, v + 1, v + 2, v + 3);
            }

            // Płaty piany: sześciokąty na wodzie, odpływają od stóp progu, rozchodzą się na boki i maleją.
            float drift = cascade ? 2.2f : Mathf.Max(3.6f, 1.5f * f.HalfWidth);
            int patches = Mathf.Min(Mathf.RoundToInt(width * drift * 1.9f / (scale * scale)), 300);
            for (int n = 0; n < patches; n++)
            {
                float across = R(-s.Left, s.Right), size = R(0.2f, 0.58f) * scale, turn = R(0f, 6f);
                var motion = new Vector4(R(0f, 1f), R(0.8f, 1.35f) / Mathf.Max(drift, 3.6f), drift, across);
                const int corners = 6;
                int middle = b.Add(Foot(across), Vector2.zero, 0, 4, 1, 1, 0.9f, motion);
                for (int k = 0; k < corners; k++)
                {
                    float angle = turn + k * Mathf.PI * 2 / corners;
                    b.Add(Foot(across), new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * size, 0, 4, 1, 1, 0.9f, motion);
                    b.Triangle(middle, middle + 1 + k, middle + 1 + (k + 1) % corners);
                }
            }

            // Krople: małe ośmiościany, wyskakują łukiem do przodu i wpadają z powrotem.
            int drops = Mathf.Min(Mathf.RoundToInt(width * (cascade ? 2.4f : 7.4f)), 220);
            for (int n = 0; n < drops; n++)
            {
                float across = R(-s.Left, s.Right), size = R(0.05f, 0.1f) * scale, leap = R(0.5f, 1.7f) * (cascade ? 0.7f : scale);
                var motion = new Vector4(R(0f, 1f), R(0.8f, 1.3f) / Mathf.Sqrt(Mathf.Max(leap, 0.6f)), leap, 0);
                int v = b.Add(Foot(across), new Vector2(size, 0), 0, 5, 1.05f, 1, 0.95f, motion);
                b.Add(Foot(across), new Vector2(-size, 0), 0, 5, 0.95f, 1, 0.95f, motion);
                b.Add(Foot(across), new Vector2(0, size), 0, 5, 1.05f, 1, 0.95f, motion);
                b.Add(Foot(across), new Vector2(0, -size), 0, 5, 0.9f, 1, 0.95f, motion);
                b.Quad(v, v + 2, v + 3, v + 1);
            }
            return b.Build("Waterfall");
        }

        // --- Mgiełka -----------------------------------------------------------------------

        void AddSpray(WaterfallData f, WaterfallStep s, Material look)
        {
            bool cascade = f.Kind == WaterfallKind.Cascade;
            float width = s.Left + s.Right, reach = FallReach(s.Top - s.Bottom);
            var middle = new Vector3(s.X, s.Bottom, s.Z) + new Vector3(-s.DirZ, 0, s.DirX) * ((s.Right - s.Left) * 0.5f);
            var down = new Vector3(s.DirX, 0, s.DirZ);
            var facing = Quaternion.LookRotation(down);

            // Mgiełka: duże, prawie przezroczyste kłęby, które powoli się unoszą.
            var mist = Particles("Waterfall mist", middle + down * (reach + (cascade ? 1.5f : 4f)) + Vector3.up * 0.6f, facing, look,
                new Vector3(width * 0.9f, 0.6f, cascade ? 2f : 7f), cascade ? 1.5f : 14f);
            var main = mist.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = 0;
            main.startSize = cascade ? new ParticleSystem.MinMaxCurve(2f, 4f) : new ParticleSystem.MinMaxCurve(4f, 8f);
            main.startColor = new Color(1, 1, 1, cascade ? 0.05f : 0.08f);
            Push(mist, 0.2f, 0.2f, 0.7f);
            var fade = mist.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                             new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
            mist.Simulate(6f, true, true);   // od razu widać mgiełkę, bez czekania na pierwsze kłęby
            mist.Play();
        }

        ParticleSystem Particles(string name, Vector3 position, Quaternion rotation, Material look, Vector3 box, float rate)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.maxParticles = 200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = look;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        // Prędkość cząsteczek: na boki do sideways, w górę od low do high (m/s).
        static void Push(ParticleSystem ps, float sideways, float low, float high)
        {
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-sideways, sideways);   // wszystkie osie w tym samym trybie
            velocity.y = new ParticleSystem.MinMaxCurve(low, high);
            velocity.z = new ParticleSystem.MinMaxCurve(-sideways, sideways);
        }
    }
}

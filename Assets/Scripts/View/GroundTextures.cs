// Drobne, powtarzalne tekstury ziemi (decyzja gracza: teren ma wyglądać jak z prawdziwego świata).
// Kolor dużych płatów terenu (łąka, las, skała w warstwach, śnieg…) daje mapa kolorów z MapView.
// Te tekstury dokładają z bliska to, czego mapa kolorów (1 piksel = 1 m) nie pokaże:
//   0 trawa:  kępki, jaśniejsze i ciemniejsze źdźbła, suche kłosy,
//   1 ziemia: grudki, kamyczki, opadłe liście (też ściółka w lesie i błotniste dno rzeki),
//   2 skała:  duże bloki z cienkimi szczelinami, warstwy, porosty,
//   3 śnieg:  łagodne zaspy, niebieskawe zagłębienia,
//   4 żwir:   otoczaki i piasek między nimi (piargi, płycizny rzek).
// Każda warstwa ma: mnożnik koloru (RGB, 0,5 = bez zmiany), wysokość (A, do mieszania warstw na granicach)
// i osobną teksturę nierówności (normalne), dzięki której światło wydobywa fakturę.
// Wszystko liczone z szumów „bez szwu”, raz na uruchomienie gry.
using System.Threading.Tasks;
using UnityEngine;

namespace Osada.View
{
    static class GroundTextures
    {
        public const int Layers = 5;
        const int Size = 512;

        // Ile metrów zajmuje jedna kopia tekstury każdej warstwy.
        public static readonly float[] TileMeters = { 3f, 4f, 16f, 7f, 3f };
        // Jak mocne są nierówności każdej warstwy.
        static readonly float[] Bumpiness = { 3f, 4f, 7f, 2f, 6f };

        static Texture2DArray albedo, normals;

        public static Texture2DArray Albedo { get { Build(); return albedo; } }
        public static Texture2DArray Normals { get { Build(); return normals; } }

        static void Build()
        {
            if (albedo != null)
                return;
            albedo = new Texture2DArray(Size, Size, Layers, TextureFormat.RGBA32, true, true)
            {
                name = "GroundDetail", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            normals = new Texture2DArray(Size, Size, Layers, TextureFormat.RGBA32, true, true)
            {
                name = "GroundNormals", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            var color = new Color32[Size * Size];
            var height = new float[Size * Size];
            var normal = new Color32[Size * Size];
            for (int layer = 0; layer < Layers; layer++)
            {
                int l = layer;
                Parallel.For(0, Size, y =>
                {
                    for (int x = 0; x < Size; x++)
                    {
                        float u = (x + 0.5f) / Size, v = (y + 0.5f) / Size;
                        Sample(l, u, v, out var c, out float h);
                        int i = y * Size + x;
                        height[i] = h;
                        color[i] = new Color32(Byte(c.r * 0.5f), Byte(c.g * 0.5f), Byte(c.b * 0.5f), Byte(h));
                    }
                });
                float bump = Bumpiness[l];
                Parallel.For(0, Size, y =>
                {
                    for (int x = 0; x < Size; x++)
                    {
                        float H(int px, int py) => height[((py + Size) % Size) * Size + (px + Size) % Size];
                        float dx = (H(x + 1, y) - H(x - 1, y)) * bump, dy = (H(x, y + 1) - H(x, y - 1)) * bump;
                        var n = new Vector3(-dx, -dy, 1).normalized;
                        normal[y * Size + x] = new Color32(Byte(n.x * 0.5f + 0.5f), Byte(n.y * 0.5f + 0.5f), Byte(n.z * 0.5f + 0.5f), 255);
                    }
                });
                albedo.SetPixels32(color, layer);
                normals.SetPixels32(normal, layer);
            }
            albedo.Apply(true, true);
            normals.Apply(true, true);
        }

        static byte Byte(float f) => (byte)Mathf.Clamp(Mathf.RoundToInt(f * 255f), 0, 255);

        // Kolor (mnożnik, 1 = bez zmiany) i wysokość (0..1) warstwy w punkcie (u, v) tekstury.
        static void Sample(int layer, float u, float v, out Color c, out float h)
        {
            switch (layer)
            {
                case 0: Grass(u, v, out c, out h); break;
                case 1: Soil(u, v, out c, out h); break;
                case 2: Rock(u, v, out c, out h); break;
                case 3: Snow(u, v, out c, out h); break;
                default: Gravel(u, v, out c, out h); break;
            }
        }

        // [decyzja gracza 2026-12-13: styl wersji 3; faktura zostaje] Drobna faktura spokojniejsza: różnice jasności
        // i barwy w teksturach ok. 40% mniejsze niż dawniej, żeby ziemia nie była ziarnista obok kanciastych modeli.
        static void Grass(float u, float v, out Color c, out float h)
        {
            float clumps = TileNoise.Fbm(u, v, 6, 4, 101);
            float blades = TileNoise.Fbm(u, v, 96, 2, 102);
            h = Mathf.Clamp01(clumps * 0.55f + blades * 0.45f);
            c = Color.Lerp(new Color(0.81f, 0.83f, 0.75f), new Color(1.13f, 1.12f, 1.01f), h);
            float straw = TileNoise.Value(u * 160, v * 160, 160, 103);
            if (straw > 0.78f)
                c = Color.Lerp(c, new Color(1.27f, 1.19f, 0.97f), (straw - 0.78f) * 4f); // suche źdźbła
        }

        static void Soil(float u, float v, out Color c, out float h)
        {
            float clods = TileNoise.Fbm(u, v, 8, 5, 201);
            h = clods * 0.6f;
            c = Color.Lerp(new Color(0.83f, 0.82f, 0.8f), new Color(1.09f, 1.06f, 1.01f), clods);
            TileNoise.Cells(u, v, 28, 202, out float f1, out _, out float id);
            if (f1 < 0.32f)
            {
                float pebble = 1 - f1 / 0.32f;
                h = Mathf.Max(h, 0.45f + pebble * 0.5f);
                c = Color.Lerp(c, new Color(1.12f, 1.11f, 1.08f) * (0.88f + id * 0.24f), Mathf.Clamp01(pebble * 3f));
            }
            TileNoise.Cells(u, v, 18, 203, out float l1, out _, out float leaf);
            if (leaf > 0.55f && l1 < 0.4f)
                c = Color.Lerp(c, new Color(1.15f, 0.97f, 0.76f), 0.5f); // opadłe liście
        }

        static void Rock(float u, float v, out Color c, out float h)
        {
            // Duże, nieregularne bloki z cienkimi szczelinami (a nie drobne płyty jak bruk), w nich ziarno i warstwy.
            float wu = u + (TileNoise.Fbm(u, v, 4, 3, 304) - 0.5f) * 0.12f;
            float wv = v + (TileNoise.Fbm(u, v, 4, 3, 305) - 0.5f) * 0.12f;
            TileNoise.Cells(wu, wv, 3, 301, out float f1, out float f2, out float id);
            float crack = Mathf.SmoothStep(0, 1, Mathf.Clamp01((f2 - f1) / 0.04f));
            float grain = TileNoise.Fbm(u, v, 12, 5, 302);
            // [decyzja gracza: skała, a nie spękana glina] Poziome ławice z ciemnymi spoinami (na ścianach oś v to wysokość),
            // każda ławica w trochę innym odcieniu; szczeliny między blokami słabsze niż dawniej.
            float bedding = v * 7f + (grain - 0.5f) * 0.12f;
            float bed = Mathf.Floor(bedding), inBed = bedding - bed;
            float layers = 0.5f + 0.5f * Mathf.Sin(((bed % 7f) + 7f) % 7f * 2.4f);
            float seam = Mathf.SmoothStep(0, 1, Mathf.Clamp01(inBed / 0.07f)) * Mathf.SmoothStep(0, 1, Mathf.Clamp01((1 - inBed) / 0.03f));
            h = Mathf.Clamp01(0.3f + grain * 0.4f + layers * 0.15f + id * 0.05f) * (0.75f + 0.25f * crack) * (0.55f + 0.45f * seam);
            c = Color.Lerp(new Color(0.89f, 0.89f, 0.88f), new Color(1.1f, 1.08f, 1.06f), grain * 0.7f + layers * 0.3f)
                * (0.95f + id * 0.1f);
            c *= Mathf.Lerp(0.92f, 1f, crack) * Mathf.Lerp(0.7f, 1f, seam);
            float lichen = TileNoise.Fbm(u, v, 10, 3, 303);
            if (lichen > 0.64f)
                c = Color.Lerp(c, new Color(1.07f, 1.09f, 0.93f), Mathf.Clamp01((lichen - 0.64f) * 6f) * 0.5f);
        }

        static void Snow(float u, float v, out Color c, out float h)
        {
            float drifts = TileNoise.Fbm(u, v, 4, 4, 401);
            float fine = TileNoise.Fbm(u, v, 64, 2, 402);
            h = Mathf.Clamp01(drifts * 0.8f + fine * 0.2f);
            c = Color.Lerp(new Color(0.94f, 0.96f, 1f), new Color(1.02f, 1.02f, 1.01f), h);
        }

        static void Gravel(float u, float v, out Color c, out float h)
        {
            float sand = TileNoise.Fbm(u, v, 64, 2, 501);
            h = sand * 0.3f;
            c = Color.Lerp(new Color(0.88f, 0.87f, 0.83f), new Color(1f, 0.99f, 0.95f), sand);
            TileNoise.Cells(u, v, 22, 502, out float f1, out float f2, out float id);
            float stone = Mathf.Clamp01(1 - f1 / 0.5f);
            if (stone > 0)
            {
                h = Mathf.Max(h, 0.3f + Mathf.Sqrt(stone) * 0.7f);
                var tone = Color.Lerp(new Color(0.91f, 0.9f, 0.88f), new Color(1.18f, 1.15f, 1.09f), id);
                c = Color.Lerp(c, tone, Mathf.Clamp01(stone * 4f));
            }
        }
    }
}

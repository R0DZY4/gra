// Czarne kreski na pniach brzóz z modeli Meshy.
//
// [decyzja gracza 2026-12-28] Pnie brzóz mają charakterystyczne czarne kreski. W modelach są tylko na teksturze, której gra
// nie używa (kolory daje gra), więc dorabiamy je w kodzie jako osobną część bryły (materiał BirchMark).
// [propozycja Claude] Kreska jest wycięta z powierzchni samego pnia i lekko odsunięta na zewnątrz, więc przylega także do
// wygiętego pnia. Kreski leżą poziomo, w nierównych odstępach, z różnych stron, różnej długości i grubości, a w każdym modelu
// zawsze tak samo. Tylko z bliska (poziom 0), jak dawne plamy na brzozach z kodu.

using System.Collections.Generic;
using UnityEngine;

namespace Osada.View
{
    public sealed partial class VegetationView
    {
        const float MarkLift = 0.004f;     // odsunięcie kreski od kory (część wysokości drzewa; szerzej ok. 2 cm)
        const float MarkFirst = 0.05f, MarkLast = 0.8f;     // najniższa i najwyższa możliwa kreska
        const float MarkStepMin = 0.03f, MarkStepMax = 0.065f;
        const float MarkHalfHeightMin = 0.0045f, MarkHalfHeightMax = 0.0095f;
        // Pień dzielimy na poziome pasy tej wysokości: wiatr wygina wierzchołki z kwadratem wysokości, więc wysoka ściana
        // odstawałaby od kreski w połowie swojej długości.
        const float StemSlice = 0.12f;

        // Ściana pnia; trzy wierzchołki i odcień.
        struct StemFace
        {
            public Vector3 A, B, C;
            public Vector2 Tone;
        }

        static void AddStem(MeshBuilder builder, List<StemFace> stem)
        {
            foreach (var face in stem)
            {
                float low = Mathf.Min(face.A.y, face.B.y, face.C.y), high = Mathf.Max(face.A.y, face.B.y, face.C.y);
                if (high - low <= StemSlice)
                {
                    builder.Triangle(0, face.A, face.B, face.C, face.Tone, face.Tone, face.Tone);
                    continue;
                }
                // Te same wysokości cięcia we wszystkich ścianach, więc między sąsiednimi nie ma szpar.
                for (int k = Mathf.FloorToInt(low / StemSlice); k * StemSlice < high; k++)
                {
                    var piece = new List<Vector3> { face.A, face.B, face.C };
                    piece = Clip(piece, Vector3.down, -k * StemSlice);
                    piece = Clip(piece, Vector3.up, (k + 1) * StemSlice);
                    AddPolygon(builder, 0, piece, face.Tone);
                }
            }
        }

        static void AddBirchMarks(MeshBuilder builder, List<StemFace> stem, string modelName, float top, float widthToHeight)
        {
            int seed = 17;
            foreach (char letter in modelName)
                seed = unchecked(seed * 31 + letter);
            var random = new System.Random(seed);

            // Drugi pień i grube konary: osobny los, więc kreski na głównym pniu nie zależą od rozwidleń.
            var sideRandom = new System.Random(seed + 1);
            var trunk = new StemRing { Center = Vector2.zero, Radius = 0.15f };
            // Idziemy w górę małymi krokami i śledzimy środek pnia, więc przy wygiętym pniu i konarach nie gubimy drogi.
            const float step = 0.01f;
            float next = MarkFirst + Rnd(random, 0f, MarkStepMin);
            float angle = Rnd(random, 0f, Mathf.PI * 2);
            for (float y = 0.02f; y < Mathf.Min(top, MarkLast); y += step)
            {
                var rings = StemRings(stem, y);
                if (!FollowTrunk(rings, ref trunk))
                    break;
                if (y < next)
                    continue;
                next = y + Rnd(random, MarkStepMin, MarkStepMax);
                // Kolejna kreska z innej strony: z każdej strony drzewa widać ich kilka.
                angle += Rnd(random, 1.6f, 2.9f);
                Dash(random, trunk, y, angle, Rnd(random, 0.65f, 1f));
                if (random.NextDouble() < 0.4)
                    Dash(random, trunk, y + Rnd(random, 0.008f, 0.02f), angle + Mathf.PI, Rnd(random, 0.45f, 0.8f));
                foreach (var ring in rings)
                    if (ring.Center != trunk.Center && ring.Radius > trunk.Radius * 0.5f && ring.Radius < trunk.Radius * 1.5f)
                        Dash(sideRandom, ring, y + Rnd(sideRandom, -0.012f, 0.012f), Rnd(sideRandom, 0f, Mathf.PI * 2), Rnd(sideRandom, 0.65f, 1f));
            }

            void Dash(System.Random r, StemRing ring, float y, float direction, float width)
            {
                float halfWidth = ring.Radius * width;
                // Zawsze wyraźnie dłuższa niż wyższa, także na chudym pniu.
                float halfHeight = Mathf.Min(Rnd(r, MarkHalfHeightMin, MarkHalfHeightMax), halfWidth * widthToHeight * 0.3f);
                BirchMark(builder, stem, y, ring.Center, ring.Radius, direction, halfWidth, halfHeight);
            }
        }

        // Przekrój jednego pnia albo konara na pewnej wysokości: środek i średni promień.
        struct StemRing
        {
            public Vector2 Center;
            public float Radius;
        }

        // Pień w następnym przekroju: pierścień najbliżej poprzedniego, pomijając dużo cieńsze (gałązki), jeśli jest grubszy.
        static bool FollowTrunk(List<StemRing> rings, ref StemRing trunk)
        {
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < rings.Count; i++)
            {
                float distance = (rings[i].Center - trunk.Center).magnitude;
                if (distance > trunk.Radius * 2.2f)
                    continue;
                float score = distance + (rings[i].Radius < trunk.Radius * 0.5f ? trunk.Radius * 3f : 0f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }
            if (best < 0)
                return false;
            trunk = rings[best];
            return true;
        }

        // Wszystkie przekroje na wysokości y: odcinki przecięcia ścian połączone końcami w osobne pierścienie.
        static List<StemRing> StemRings(List<StemFace> stem, float y)
        {
            var points = new List<Vector2>();   // po dwa końce odcinka z każdej ściany
            foreach (var face in stem)
            {
                Cross(face.A, face.B);
                Cross(face.B, face.C);
                Cross(face.C, face.A);
            }
            int count = points.Count / 2;
            var ring = new int[count];
            for (int i = 0; i < count; i++)
                ring[i] = i;
            const float same = 1e-4f;
            for (int i = 0; i < count; i++)
            for (int j = 0; j < i; j++)
                if (ring[i] != ring[j] && (Near(i * 2, j * 2) || Near(i * 2, j * 2 + 1) || Near(i * 2 + 1, j * 2) || Near(i * 2 + 1, j * 2 + 1)))
                {
                    int from = ring[i], to = ring[j];
                    for (int k = 0; k < count; k++)
                        if (ring[k] == from)
                            ring[k] = to;
                }
            var rings = new List<StemRing>();
            for (int id = 0; id < count; id++)
            {
                var middle = Vector2.zero;
                int n = 0;
                for (int i = 0; i < count; i++)
                    if (ring[i] == id)
                    {
                        middle += points[i * 2] + points[i * 2 + 1];
                        n += 2;
                    }
                if (n < 6)
                    continue;   // mniej niż trójkąt: pojedyncze ściany, nie pień
                middle /= n;
                float mean = 0f;
                for (int i = 0; i < count; i++)
                    if (ring[i] == id)
                        mean += (points[i * 2] - middle).magnitude + (points[i * 2 + 1] - middle).magnitude;
                if (mean / n > 0.004f)
                    rings.Add(new StemRing { Center = middle, Radius = mean / n });
            }
            return rings;

            bool Near(int a, int b) => (points[a] - points[b]).sqrMagnitude < same * same;

            void Cross(Vector3 a, Vector3 b)
            {
                if (a.y < y == b.y < y)
                    return;
                var p = Vector3.Lerp(a, b, (y - a.y) / (b.y - a.y));
                points.Add(new Vector2(p.x, p.z));
            }
        }

        // Jedna kreska: sześciokąt (dłuższy w poziomie, zwężony na końcach) odbity na ścianach pnia od strony „angle”.
        static void BirchMark(MeshBuilder builder, List<StemFace> stem, float y, Vector2 center, float radius, float angle,
                              float halfWidth, float halfHeight)
        {
            var outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            var side = new Vector3(-outward.z, 0, outward.x);
            var at = new Vector3(center.x, y, center.y);
            foreach (var face in stem)
            {
                if (Mathf.Min(face.A.y, face.B.y, face.C.y) > y + halfHeight || Mathf.Max(face.A.y, face.B.y, face.C.y) < y - halfHeight)
                    continue;
                var normal = Vector3.Cross(face.B - face.A, face.C - face.A).normalized;
                if (Vector3.Dot(normal, outward) < 0.05f)
                    continue;
                var piece = new List<Vector3> { face.A, face.B, face.C };
                piece = Cut(piece, -outward, 0f);
                piece = Cut(piece, outward, radius * 2f);
                piece = Cut(piece, Vector3.up, halfHeight);
                piece = Cut(piece, Vector3.down, halfHeight);
                for (int s = -1; s <= 1; s += 2)
                for (int v = -1; v <= 1; v += 2)
                    piece = Cut(piece, side * (s / halfWidth) + Vector3.up * (v / (halfHeight * 2f)), 1f);
                // Odsunięcie od osi pnia, a nie od ściany: na krawędzi obie ściany przesuwają punkt tak samo, bez szpary.
                for (int i = 0; i < piece.Count; i++)
                    piece[i] += new Vector3(piece[i].x - at.x, 0, piece[i].z - at.z).normalized * MarkLift;
                AddPolygon(builder, 2, piece, Vector2.zero);
            }

            List<Vector3> Cut(List<Vector3> polygon, Vector3 direction, float limit) =>
                Clip(polygon, direction, limit + Vector3.Dot(direction, at));
        }

        // Część wielokąta wypukłego, dla której dot(direction, p) <= limit.
        static List<Vector3> Clip(List<Vector3> polygon, Vector3 direction, float limit)
        {
            var result = new List<Vector3>(polygon.Count + 1);
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector3 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
                float da = Vector3.Dot(direction, a) - limit, db = Vector3.Dot(direction, b) - limit;
                if (da <= 0)
                    result.Add(a);
                if (da < 0 && db > 0 || da > 0 && db < 0)
                    result.Add(Vector3.Lerp(a, b, da / (da - db)));
            }
            return result;
        }

        static void AddPolygon(MeshBuilder builder, int submesh, List<Vector3> polygon, Vector2 tone)
        {
            for (int i = 2; i < polygon.Count; i++)
                if (Vector3.Cross(polygon[i - 1] - polygon[0], polygon[i] - polygon[0]).sqrMagnitude > 1e-14f)
                    builder.Triangle(submesh, polygon[0], polygon[i - 1], polygon[i], tone, tone, tone);
        }
    }
}

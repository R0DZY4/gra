// Liście wiszące w powietrzu na niektórych modelach wierzb z Meshy.
//
// [decyzja gracza 2026-12-28] Liście nie mogą wisieć w powietrzu. [propozycja Claude] Dwie poprawki przy wczytaniu modelu:
//   - AttachLoose: kawałek modelu, który nie dotyka reszty drzewa, jest dosuwany do najbliższego miejsca,
//   - GrowBranches: od pnia albo końca istniejącej gałęzi dorasta cienka gałąź do kępki liści, która nie ma się na czym trzymać.
// Tylko dla modeli z list poniżej: pozostałe są całe, a szukanie przerw wydłużałoby start.

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Osada.View
{
    public sealed partial class VegetationView
    {
        static readonly HashSet<string> LooseModels = new HashSet<string>
        {
            "wierzba_04_szeroka_niska", "wierzba_07_stara", "wierzba_08_wysoka", "wierzba_09_jednostronna"
        };
        static readonly HashSet<string> BareModels = new HashSet<string> { "wierzba_08_wysoka" };

        // Wszystko w częściach wysokości drzewa.
        const float LooseGap = 0.004f;      // większa przerwa: kawałek wisi w powietrzu
        const float LooseOverlap = 0.015f;  // jak głęboko dosunięty kawałek wchodzi w sąsiada
        const float BranchReach = 0.035f;   // kępka z drewnem bliżej niż tyle ma już swoją gałąź

        // Kawałek modelu: jego ściany i punkty, z których mierzy się odległość.
        sealed class ModelPiece
        {
            public int[] Faces;
            public bool Leaves;
            public Vector3[] Samples;
            public Bounds Bounds;
        }

        static List<ModelPiece> ListPieces(List<Vector3> points, List<int> triangles, ModelPart[] part, int[] pieces)
        {
            var list = Enumerable.Range(0, pieces.Length).GroupBy(f => pieces[f]).Select(g => new ModelPiece { Faces = g.ToArray() }).ToList();
            foreach (var piece in list)
            {
                piece.Leaves = piece.Faces.Count(f => part[f] == ModelPart.Crown) * 2 > piece.Faces.Length;
                Measure(piece, points, triangles);
            }
            return list;
        }

        static void Measure(ModelPiece piece, List<Vector3> points, List<int> triangles)
        {
            piece.Samples = piece.Faces.SelectMany(f =>
            {
                Vector3 a = points[triangles[f * 3]], b = points[triangles[f * 3 + 1]], c = points[triangles[f * 3 + 2]];
                return new[] { a, b, c, (a + b) / 2, (b + c) / 2, (c + a) / 2, (a + b + c) / 3 };
            }).ToArray();
            piece.Bounds = new Bounds(piece.Samples[0], Vector3.zero);
            foreach (var p in piece.Samples)
                piece.Bounds.Encapsulate(p);
        }

        // Najkrótsza droga z punktów na ściany kawałka; tylko krótsza niż podana.
        static void Nearest(Vector3[] from, ModelPiece to, List<Vector3> points, List<int> triangles, ref float best, ref Vector3 step)
        {
            foreach (var p in from)
            {
                if (to.Bounds.SqrDistance(p) >= best * best)
                    continue;
                foreach (int f in to.Faces)
                {
                    var d = ClosestOnTriangle(p, points[triangles[f * 3]], points[triangles[f * 3 + 1]], points[triangles[f * 3 + 2]]) - p;
                    if (d.sqrMagnitude >= best * best)
                        continue;
                    best = d.magnitude;
                    step = d;
                }
            }
        }

        static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a, bp = p - b, cp = p - c;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap), d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp),
                  d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d1 <= 0 && d2 <= 0) return a;
            if (d3 >= 0 && d4 <= d3) return b;
            if (d6 >= 0 && d5 <= d6) return c;
            float vc = d1 * d4 - d3 * d2, vb = d5 * d2 - d1 * d6, va = d3 * d6 - d5 * d4;
            if (vc <= 0 && d1 >= 0 && d3 <= 0) return d1 - d3 > 0 ? a + ab * (d1 / (d1 - d3)) : a;
            if (vb <= 0 && d2 >= 0 && d6 <= 0) return d2 - d6 > 0 ? a + ac * (d2 / (d2 - d6)) : a;
            if (va <= 0 && d4 >= d3 && d5 >= d6) return b + (c - b) * ((d4 - d3) / Mathf.Max(d4 - d3 + d5 - d6, 1e-12f));
            float sum = va + vb + vc;
            return sum > 0 ? a + ab * (vb / sum) + ac * (vc / sum) : a;
        }

        // Od pnia dołącza kolejno najbliższe kawałki; ten, do którego jest przerwa, przesuwa razem z jego punktami.
        static void AttachLoose(List<Vector3> points, List<int> triangles, List<ModelPiece> list)
        {
            var left = list.ToList();
            var added = left.OrderBy(p => p.Bounds.min.y).First();
            left.Remove(added);
            var gap = left.ToDictionary(p => p, p => float.MaxValue);
            var move = left.ToDictionary(p => p, p => Vector3.zero);
            while (left.Count > 0)
            {
                foreach (var piece in left)
                {
                    float best = Mathf.Min(gap[piece], 10f);
                    var step = move[piece];
                    Nearest(piece.Samples, added, points, triangles, ref best, ref step);
                    float before = best;
                    Vector3 back = Vector3.zero;
                    Nearest(added.Samples, piece, points, triangles, ref best, ref back);
                    gap[piece] = best;
                    move[piece] = best < before ? -back : step;
                }
                added = left.OrderBy(p => gap[p]).First();
                left.Remove(added);
                if (gap[added] <= LooseGap)
                    continue;
                var shift = move[added] * (1f + LooseOverlap / gap[added]);
                foreach (int i in added.Faces.SelectMany(f => new[] { triangles[f * 3], triangles[f * 3 + 1], triangles[f * 3 + 2] }).Distinct())
                    points[i] += shift;
                Measure(added, points, triangles);
            }
        }

        // Gałęzie do kępek liści, które nie wiszą ani na drewnie, ani na wyższej kępce.
        static void GrowBranches(MeshBuilder b, List<Vector3> points, List<int> triangles, List<ModelPiece> list)
        {
            var wood = list.Where(p => !p.Leaves).SelectMany(p => p.Samples).ToList();
            foreach (var piece in list.Where(p => p.Leaves && p.Faces.Length >= 4).OrderBy(p => p.Bounds.max.y))
            {
                // Czubek kępki, odrobinę w głąb, żeby koniec gałęzi schował się w liściach.
                float high = piece.Bounds.max.y - piece.Bounds.size.y * 0.15f;
                var tops = piece.Samples.Where(p => p.y >= high).ToArray();
                var top = tops.Aggregate(Vector3.zero, (sum, p) => sum + p) / tops.Length;
                if (wood.Any(p => (p - top).sqrMagnitude < BranchReach * BranchReach))
                    continue;
                bool hangs = false;
                foreach (var other in list.Where(p => p.Leaves && p != piece && p.Bounds.max.y > piece.Bounds.max.y + 0.03f))
                {
                    float best = LooseOverlap;
                    var step = Vector3.zero;
                    Nearest(tops, other, points, triangles, ref best, ref step);
                    hangs |= best < LooseOverlap;
                }
                if (hangs)
                    continue;
                // Gałąź rośnie w górę i na zewnątrz: początek niżej niż kępka, najlepiej blisko.
                var start = wood.OrderBy(p => (p - top).magnitude + Mathf.Max(0f, p.y - top.y + 0.03f) * 3f).First();
                var bend = Vector3.Lerp(start, top, 0.55f) + Vector3.up * (top - start).magnitude * 0.12f;
                Limb(b, start, bend, 0.011f, 0.008f);
                Limb(b, bend, top, 0.008f, 0.004f);
                // Następne kępki mogą wyrastać z tej gałęzi.
                for (int k = 1; k < 4; k++)
                    wood.Add(Vector3.Lerp(start, bend, k / 3f));
                wood.Add(top);
            }
        }

        // Odcinek gałęzi: czworokątny graniastosłup zwężający się ku końcowi.
        static void Limb(MeshBuilder b, Vector3 from, Vector3 to, float r0, float r1)
        {
            var axis = (to - from).normalized;
            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var up = Vector3.Cross(side, axis);
            const int sides = 4;
            for (int s = 0; s < sides; s++)
            {
                float a0 = s * Mathf.PI * 2 / sides, a1 = (s + 1) * Mathf.PI * 2 / sides;
                Vector3 d0 = side * Mathf.Cos(a0) + up * Mathf.Sin(a0), d1 = side * Mathf.Cos(a1) + up * Mathf.Sin(a1);
                b.Triangle(0, from + d0 * r0, to + d1 * r1, from + d1 * r0);
                b.Triangle(0, from + d0 * r0, to + d0 * r1, to + d1 * r1);
            }
        }
    }
}

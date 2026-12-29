// Chmury low-poly [decyzja gracza z 2026-12-29]: kanciaste bryły z kłębów zamiast miękkich, liczonych dla każdego piksela.
// Kształty (15) powstały z zarysów chmur z paczki „Stylized Clouds Pack - Vol 07” (Unity Asset Store).
// Plik Resources/Clouds/chmury.bytes nie trafia do repozytorium (licencja sklepu); bez niego gra działa, tylko bez chmur.
//
// Każda chmura ma własną długość, szerokość, wysokość i obrót [decyzja gracza: nie mogą być zawsze takie same].
// Pole chmur powtarza się co FieldSize i przesuwa z wiatrem; pokazujemy tę kopię chmury, która jest najbliżej kamery.
// Cienie na ziemi liczymy z tych samych brył, więc każdy leży pod swoją chmurą.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Osada.View
{
    sealed class CloudField
    {
        // [propozycja Claude: liczby] Dalej niż VisibleRadius chmur nie widać (rozpływają się w mgiełce).
        const float FieldSize = 14000f;
        public const float VisibleRadius = 6800f;
        const int CellsPerSide = 21;                    // oczko ok. 670 m, w oczku najwyżej jedna chmura
        const float LowestBase = 330f, HighestBase = 630f, HighestTop = 1050f;

        struct Cloud
        {
            public Vector2 At;
            public float Base, Phase, Pace;
            public Quaternion Turn;
            public Vector3 Size;                        // długość, wysokość, szerokość względem bryły o długości 1
        }

        readonly Mesh[] meshes;
        readonly List<Cloud>[] clouds;
        readonly Matrix4x4[][] matrices;
        readonly Material material;

        public bool Empty => meshes.Length == 0;

        public CloudField(Material material)
        {
            this.material = material;
            material.enableInstancing = true;
            meshes = LoadMeshes();
            clouds = new List<Cloud>[meshes.Length];
            matrices = new Matrix4x4[meshes.Length][];
            for (int m = 0; m < meshes.Length; m++)
                clouds[m] = new List<Cloud>();
            if (!Empty)
                Scatter(new System.Random(20261229));
            for (int m = 0; m < meshes.Length; m++)
                matrices[m] = new Matrix4x4[clouds[m].Count];
        }

        static Mesh[] LoadMeshes()
        {
            var data = Resources.Load<TextAsset>("Clouds/chmury");
            if (data == null)
            {
                Debug.LogWarning("Brak pliku Resources/Clouds/chmury.bytes: gra działa bez chmur.");
                return new Mesh[0];
            }
            using var reader = new BinaryReader(new MemoryStream(data.bytes));
            var result = new Mesh[reader.ReadInt32()];
            for (int m = 0; m < result.Length; m++)
            {
                var points = new Vector3[reader.ReadInt32()];
                var order = new int[points.Length];
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    order[i] = i;
                }
                var mesh = new Mesh { name = "Cloud " + (m + 1), vertices = points, triangles = order };
                mesh.RecalculateNormals();              // trójkąty nie mają wspólnych punktów, więc ścianki są płaskie
                mesh.RecalculateBounds();
                mesh.UploadMeshData(false);
                result[m] = mesh;
            }
            return result;
        }

        void Scatter(System.Random random)
        {
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            const float cell = FieldSize / CellsPerSide;
            for (int cz = 0; cz < CellsPerSide; cz++)
            for (int cx = 0; cx < CellsPerSide; cx++)
            {
                if (R(0, 1) < 0.2f)
                    continue;
                int m = random.Next(meshes.Length);
                Vector3 shape = meshes[m].bounds.size;
                // Dużo małych i średnich chmur, mało wielkich.
                float length = Mathf.Lerp(250f, 850f, Mathf.Pow(R(0, 1), 1.5f));
                // Szerokość i wysokość losowane osobno: ta sama bryła raz jest wąska i długa, raz szeroka i krótka.
                float width = Mathf.Clamp(length * shape.z * R(0.7f, 1.5f), length * 0.3f, length);
                float height = Mathf.Clamp(length * shape.y * R(0.6f, 1.05f), 70f, Mathf.Min(length, width * 1.3f) * 0.6f);
                height = Mathf.Min(height, 380f);
                clouds[m].Add(new Cloud
                {
                    At = new Vector2((cx + 0.5f + R(-0.45f, 0.45f)) * cell, (cz + 0.5f + R(-0.45f, 0.45f)) * cell),
                    Base = Mathf.Min(R(LowestBase, HighestBase), HighestTop - height),
                    Phase = R(0, 6.28f),
                    Pace = 6.28f / R(150f, 320f),
                    Turn = Quaternion.Euler(0, R(0, 360f), 0),
                    Size = new Vector3(length, height / shape.y, width / shape.z)
                });
            }
        }

        // Ustawia kopie chmur najbliższe punktowi center (x, z). Zwraca macierze dla każdej bryły.
        Matrix4x4[][] Place(Vector2 center, Vector2 wind, float time)
        {
            for (int m = 0; m < meshes.Length; m++)
                for (int i = 0; i < clouds[m].Count; i++)
                {
                    var c = clouds[m][i];
                    float x = center.x + Mathf.Repeat(c.At.x + wind.x - center.x + FieldSize * 0.5f, FieldSize) - FieldSize * 0.5f;
                    float z = center.y + Mathf.Repeat(c.At.y + wind.y - center.y + FieldSize * 0.5f, FieldSize) - FieldSize * 0.5f;
                    // Kształt powoli się zmienia: chmura na przemian trochę się wydłuża i poszerza.
                    float s = Mathf.Sin(c.Phase + time * c.Pace) * 0.07f;
                    var size = new Vector3(c.Size.x * (1 + s), c.Size.y * (1 - s * 0.6f), c.Size.z * (1 - s));
                    matrices[m][i] = Matrix4x4.TRS(new Vector3(x, c.Base, z), c.Turn, size);
                }
            return matrices;
        }

        public void Draw(Vector3 camera, Vector2 wind, float time)
        {
            if (Empty)
                return;
            Place(new Vector2(camera.x, camera.z), wind, time);
            var rp = new RenderParams(material)
            {
                worldBounds = new Bounds(new Vector3(camera.x, 700f, camera.z), new Vector3(FieldSize, 1400f, FieldSize)),
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off
            };
            for (int m = 0; m < meshes.Length; m++)
                if (matrices[m].Length > 0)
                    Graphics.RenderMeshInstanced(rp, meshes[m], 0, matrices[m]);
        }

        // Rysuje chmury do tekstury cieni. center: środek pola chmur, z których cienie padają w okolicę kamery
        // (nisko nad horyzontem słońce świeci zza odległych chmur).
        public void DrawShadows(CommandBuffer buffer, Material shadow, Vector2 center, Vector2 wind, float time)
        {
            if (Empty)
                return;
            Place(center, wind, time);
            for (int m = 0; m < meshes.Length; m++)
                if (matrices[m].Length > 0)
                    buffer.DrawMeshInstanced(meshes[m], 0, shadow, 0, matrices[m]);
        }
    }
}

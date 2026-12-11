// Dźwięki otoczenia (decyzja gracza z 2026-12-11): szum rzeki, który rośnie, gdy kamera się zbliża, huk wodospadu,
// wiatr w górach, ptaki w lesie, żaby nad bagnem, a nocą świerszcze i sowa.
//
// W projekcie nie ma nagrań, więc wszystkie dźwięki są składane w kodzie przy starcie gry (AmbientSynth niżej):
// szumy filtrowane jak woda i wiatr, krótkie ćwierknięcia, rechot, cykanie i pohukiwanie. Każdy to pętla kilku sekund.
//
// - Rzeka: spokojny, cichy szmer z delikatnym pluskaniem (większość rzek płynie spokojnie). Jedno źródło dźwięku
//   stoi zawsze w najbliższym kamerze punkcie rzeki, więc szum rośnie, gdy kamera się zbliża (do ok. 15 m pełna głośność, cichnie do ok. 400 m). Szersza rzeka szumi głośniej.
// - Wodospad: źródło przy każdym wodospadzie, słychać go z dalej (do ok. 700 m); im wyższy próg, tym głośniej.
// - Wiatr: słychać go wysoko w górach (na halach, skałach i śniegu) i gdy kamera jest wysoko nad ziemią.
// - Ptaki w lesie: za dnia, najwięcej rano i wieczorem (jak ptaki w BirdView). Słychać je tylko z bliska
//   (pełna głośność do ok. 15 m od koron, cisza od ok. 110 m) i nie bez przerwy: pojedyncze śpiewy 9 gatunków
//   z losowych miejsc w koronach, z losowymi przerwami (decyzje gracza z 2026-12-11).
// - Żaby: nad mokradłami i stawami, najgłośniej wieczorem i w nocy.
// - Nocą: świerszcze na łąkach i od czasu do czasu sowa w lesie (z boku, w innym miejscu za każdym razem).
//
// Dźwięki z otoczenia kamery (las, żaby, świerszcze, wiatr) cichną, gdy kamera wznosi się wysoko nad ziemię.
// Głośności zmieniają się płynnie. Dźwięki grają w czasie rzeczywistym, także przy pauzie.
using System.Collections.Generic;
using Osada.Simulation.Map;
using UnityEngine;

namespace Osada.View
{
    public sealed class AmbientSound
    {
        // [propozycja Claude] Głośności poszczególnych dźwięków (0..1) w najlepszym miejscu i porze.
        const float RiverVolume = 0.25f, WaterfallVolume = 0.9f, WindVolume = 0.16f;
        const float ForestBirdVolume = 0.2f, FrogVolume = 0.4f, CricketVolume = 0.22f, OwlVolume = 0.6f;
        const float SampleRadius = 90f;   // m wokół kamery, z których liczymy, ile jest lasu, wody i łąki
        const float BirdHearFull = 15f, BirdHearMax = 110f;   // m: ptaki w lesie pełną głośnością i granica słyszenia

        static AudioClip riverClip, waterfallClip, windClip, frogsClip, cricketsClip, owlClip;
        static AudioClip[] birdSongs;

        readonly MapData map;
        readonly GameObject root;
        readonly AudioSource river, wind, frogs, crickets, owl;
        readonly AudioSource[] birdVoices = new AudioSource[3];
        readonly List<Vector3> forestSpots = new List<Vector3>();
        readonly List<AudioSource> waterfalls = new List<AudioSource>();
        readonly System.Random random = new System.Random(5);
        readonly float haleStart;
        float sampleTimer, owlTimer = 20f, birdTimer = 2f;
        float forestShare, wetShare, meadowShare, mountainShare, riverWidth = 10f;
        Vector3 riverPoint;

        public AmbientSound(MapData map, Transform parent)
        {
            this.map = map;
            BuildClips();
            root = new GameObject("Ambient sound");
            root.transform.SetParent(parent, false);

            river = NewSource("River", riverClip, true, 15f, 400f);
            wind = NewSource("Wind", windClip, false);
            // Ptaki w lesie (decyzje gracza z 2026-12-11): słychać je tylko z bliska i nie bez przerwy. Każdy śpiew to
            // pojedynczy krótki zwrot jednego ptaka, z losowego miejsca w koronach blisko kamery; między nimi przerwy.
            for (int k = 0; k < birdVoices.Length; k++)
            {
                birdVoices[k] = NewSource("Forest bird", null, true, BirdHearFull, BirdHearMax, loop: false);
                birdVoices[k].rolloffMode = AudioRolloffMode.Linear;
            }
            frogs = NewSource("Frogs", frogsClip, false);
            crickets = NewSource("Crickets", cricketsClip, false);
            owl = NewSource("Owl", owlClip, true, 30f, 600f, loop: false);

            foreach (var fall in map.Waterfalls)
            {
                var s = NewSource("Waterfall", waterfallClip, true, 12f, 700f);
                s.transform.position = new Vector3(fall.X, (fall.Top + fall.Bottom) * 0.5f, fall.Z);
                s.volume = WaterfallVolume * Mathf.Clamp01(0.45f + (fall.Top - fall.Bottom) / 12f);
                s.time = (float)random.NextDouble() * waterfallClip.length;
                waterfalls.Add(s);
            }

            float lowestHala = float.MaxValue;
            for (int i = 0; i < map.Ground.Length; i += 3)
                if (map.Ground[i] == GroundKind.AlpineMeadow && map.Heights[i] < lowestHala)
                    lowestHala = map.Heights[i];
            haleStart = lowestHala == float.MaxValue ? map.MaxHeight * 0.6f : lowestHala;
        }

        AudioSource NewSource(string name, AudioClip clip, bool spatial, float min = 1f, float max = 500f, bool loop = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = loop;
            s.playOnAwake = false;
            s.volume = 0f;
            s.spatialBlend = spatial ? 1f : 0f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = min;
            s.maxDistance = max;
            s.dopplerLevel = 0f;
            if (loop)
            {
                s.time = Random.Range(0f, clip.length * 0.9f);
                s.Play();
            }
            return s;
        }

        public void Destroy()
        {
            if (root != null)
                Object.Destroy(root);
        }

        // Wołane co klatkę.
        public void Update(float dt, float dayFraction, Vector3 eye)
        {
            float hour = dayFraction * 24f;
            float ground = map.HeightAt(eye.x, eye.z);
            float above = eye.y - ground;
            // Dźwięki z otoczenia kamery: pełne do ok. 40 m nad ziemią, cichną do ok. 300 m.
            float near = Mathf.Clamp01(1f - (above - 40f) / 260f);

            sampleTimer -= dt;
            if (sampleTimer <= 0f)
            {
                sampleTimer = 0.25f;
                SampleSurroundings(eye);
                FindRiverPoint(eye);
            }
            river.transform.position = riverPoint;

            float dayBirds = BirdActivity(hour);
            float night = NightFactor(hour);
            float dusk = Mathf.Max(night, Mathf.Exp(-Sq((hour - 20f) / 1.5f)));

            // Wiatr: wysoko w górach i gdy kamera jest wysoko.
            float highGround = Mathf.Clamp01((ground - haleStart) / 40f);
            float highCamera = Mathf.Clamp01((above - 150f) / 600f);
            float windTarget = WindVolume * Mathf.Clamp01(0.08f + highGround * 0.8f + mountainShare * 0.4f + highCamera * 0.5f);

            Fade(river, RiverVolume * Mathf.Clamp01(0.4f + riverWidth / 25f), dt);
            Fade(wind, windTarget, dt);
            UpdateBirdSongs(dt, dayBirds * Mathf.Clamp01(0.4f + forestShare));
            Fade(frogs, FrogVolume * wetShare * Mathf.Lerp(0.25f, 1f, dusk) * near, dt);
            Fade(crickets, CricketVolume * meadowShare * night * near, dt);

            // Sowa: nocą, w lesie, co ok. 20–60 s, za każdym razem z innej strony.
            owlTimer -= dt;
            if (owlTimer <= 0f)
            {
                owlTimer = 20f + (float)random.NextDouble() * 40f;
                if (night > 0.5f && forestShare > 0.15f && near > 0.3f)
                {
                    float a = (float)random.NextDouble() * Mathf.PI * 2f;
                    float r = 50f + (float)random.NextDouble() * 90f;
                    var p = new Vector3(eye.x + Mathf.Cos(a) * r, 0, eye.z + Mathf.Sin(a) * r);
                    p.y = map.HeightAt(p.x, p.z) + 10f;
                    owl.transform.position = p;
                    owl.volume = OwlVolume * near;
                    owl.pitch = 0.95f + (float)random.NextDouble() * 0.1f;
                    owl.Play();
                }
            }
        }

        // Ptaki w lesie: co jakiś czas jeden ptak śpiewa krótki zwrot z losowego miejsca w koronach blisko kamery.
        // [propozycja Claude] Przy pełnej aktywności (rano, gęsty las) śpiew co ok. 1,5–5 s, w południe rzadziej;
        // co ok. czwarty raz dłuższa cisza (12–30 s). Śpiewają najwyżej 3 ptaki naraz.
        void UpdateBirdSongs(float dt, float activity)
        {
            birdTimer -= dt;
            if (birdTimer > 0f)
                return;
            float gap = Mathf.Lerp(14f, 3f, activity) * Rnd(0.5f, 1.6f);
            birdTimer = random.NextDouble() < 0.25 ? Rnd(12f, 30f) : gap;
            if (activity < 0.03f || forestSpots.Count == 0)
                return;
            AudioSource voice = null;
            foreach (var v in birdVoices)
                if (!v.isPlaying)
                {
                    voice = v;
                    break;
                }
            if (voice == null)
                return;
            var spot = forestSpots[random.Next(forestSpots.Count)];
            voice.transform.position = spot + new Vector3(Rnd(-5f, 5f), Rnd(-4f, 6f), Rnd(-5f, 5f));
            voice.clip = birdSongs[random.Next(birdSongs.Length)];
            voice.volume = ForestBirdVolume * Rnd(0.6f, 1f);
            voice.pitch = Rnd(0.93f, 1.07f);
            voice.Play();
        }

        float Rnd(float a, float b) => a + (float)random.NextDouble() * (b - a);

        static float Sq(float x) => x * x;

        static void Fade(AudioSource s, float target, float dt)
        {
            s.volume = Mathf.MoveTowards(s.volume, target, dt * 0.5f);
        }

        // Ptaki w lesie: od świtu do zmierzchu, najgłośniej rano i wieczorem.
        static float BirdActivity(float hour)
        {
            if (hour < 4.5f || hour > 21f)
                return 0f;
            float ramp = Mathf.Clamp01(hour - 4.5f) * Mathf.Clamp01(21f - hour);
            float peaks = Mathf.Exp(-Sq((hour - 6.5f) / 1.8f)) + Mathf.Exp(-Sq((hour - 19f) / 1.6f));
            return ramp * (0.45f + 0.55f * Mathf.Min(1f, peaks));
        }

        // 1 w nocy, 0 za dnia, płynnie o zmierzchu i świcie.
        static float NightFactor(float hour)
        {
            float evening = Mathf.Clamp01((hour - 20.5f) / 1.5f);
            float morning = Mathf.Clamp01((5.5f - hour) / 1.5f);
            return Mathf.Max(evening, morning);
        }

        // Ile wokół kamery jest lasu, mokradeł, łąki i gór (część punktów siatki 9×9).
        void SampleSurroundings(Vector3 eye)
        {
            int forest = 0, wet = 0, meadow = 0, mountain = 0, total = 0;
            for (int gz = -4; gz <= 4; gz++)
            for (int gx = -4; gx <= 4; gx++)
            {
                float x = eye.x + gx * SampleRadius / 4f, z = eye.z + gz * SampleRadius / 4f;
                total++;
                if (x < 0 || z < 0 || x >= MapData.SizeMeters || z >= MapData.SizeMeters)
                    continue;
                int i = MapData.Index((int)x, (int)z);
                if (map.Forest[i] >= 1)
                    forest++;
                if (map.Wetland[i] != WetlandKind.None || map.StillWater[i] > 0.05f)
                    wet++;
                var t = map.Types[i];
                if (t == TerrainType.Mountain || t == TerrainType.Peak)
                    mountain++;
                else if ((t == TerrainType.Meadow || t == TerrainType.Hill) && map.Forest[i] == 0 && map.StillWater[i] <= 0)
                    meadow++;
            }
            forestShare = Mathf.Clamp01(forest / (float)total * 1.6f);
            wetShare = Mathf.Clamp01(wet / (float)total * 2.5f);
            meadowShare = Mathf.Clamp01(meadow / (float)total * 1.4f);
            mountainShare = mountain / (float)total;

            // Miejsca lasu wokół kamery (co 10 m, do ok. 100 m), na wysokości koron: stąd śpiewają ptaki.
            forestSpots.Clear();
            for (int gz = -10; gz <= 10; gz++)
            for (int gx = -10; gx <= 10; gx++)
            {
                float x = eye.x + gx * 10f, z = eye.z + gz * 10f;
                if (x < 0 || z < 0 || x >= MapData.SizeMeters || z >= MapData.SizeMeters)
                    continue;
                if (map.Forest[MapData.Index((int)x, (int)z)] >= 1)
                    forestSpots.Add(new Vector3(x, map.HeightAt(x, z) + 12f, z));
            }
        }

        // Najbliższy kamerze punkt na którejś rzece (na lustrze wody).
        void FindRiverPoint(Vector3 eye)
        {
            float best = float.MaxValue;
            foreach (var r in map.Rivers)
            {
                var pts = r.Points;
                for (int k = 0; k + 1 < pts.Count; k++)
                {
                    var a = new Vector3(pts[k].X, r.Levels[k], pts[k].Y);
                    var b = new Vector3(pts[k + 1].X, r.Levels[k + 1], pts[k + 1].Y);
                    var ab = b - a;
                    float t = Mathf.Clamp01(Vector3.Dot(eye - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
                    var p = a + ab * t;
                    float d = (p - eye).sqrMagnitude;
                    if (d < best)
                    {
                        best = d;
                        riverPoint = p;
                        riverWidth = r.HalfWidths[k] * 2f;
                    }
                }
            }
            if (best == float.MaxValue)
                riverPoint = new Vector3(0, -10000f, 0);
        }

        // --- Składanie dźwięków ------------------------------------------------------------------------------

        static void BuildClips()
        {
            if (riverClip != null)
                return;
            riverClip = AmbientSynth.River();
            waterfallClip = AmbientSynth.Waterfall();
            windClip = AmbientSynth.Wind();
            birdSongs = AmbientSynth.BirdSongs();
            frogsClip = AmbientSynth.Frogs();
            cricketsClip = AmbientSynth.Crickets();
            owlClip = AmbientSynth.Owl();
        }
    }

    // Proste składanie dźwięków z szumu i tonów. Pętle mają połączony koniec z początkiem (przenikanie),
    // więc nie słychać trzasku przy zapętleniu.
    static class AmbientSynth
    {
        const int Rate = 44100;
        const float TwoPi = Mathf.PI * 2f;

        static float Coef(float cutoff) => 1f - Mathf.Exp(-TwoPi * cutoff / Rate);

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Pętla: liczymy o fade próbek więcej i końcówkę przenikamy z początkiem.
        static float[] Loop(float[] x, int fade)
        {
            int n = x.Length - fade;
            var y = new float[n];
            System.Array.Copy(x, y, n);
            for (int i = 0; i < fade; i++)
            {
                float t = i / (float)fade;
                y[i] = x[i] * t + x[n + i] * (1f - t);
            }
            return y;
        }

        static void Normalize(float[] x, float peak)
        {
            float max = 0.0001f;
            foreach (var v in x)
                max = Mathf.Max(max, Mathf.Abs(v));
            float k = peak / max;
            for (int i = 0; i < x.Length; i++)
                x[i] *= k;
        }

        // Szum różowy (metoda Paula Kelleta, uproszczona).
        static float[] Pink(int n, System.Random r)
        {
            var x = new float[n];
            float b0 = 0, b1 = 0, b2 = 0;
            for (int i = 0; i < n; i++)
            {
                float w = (float)r.NextDouble() * 2f - 1f;
                b0 = 0.99765f * b0 + w * 0.0990460f;
                b1 = 0.96300f * b1 + w * 0.2965164f;
                b2 = 0.57000f * b2 + w * 1.0526913f;
                x[i] = (b0 + b1 + b2 + w * 0.1848f) * 0.2f;
            }
            return x;
        }

        static void LowPass(float[] x, float cutoff)
        {
            float a = Coef(cutoff), y = 0;
            for (int i = 0; i < x.Length; i++)
            {
                y += a * (x[i] - y);
                x[i] = y;
            }
        }

        static void HighPass(float[] x, float cutoff)
        {
            float a = Coef(cutoff), low = 0;
            for (int i = 0; i < x.Length; i++)
            {
                low += a * (x[i] - low);
                x[i] -= low;
            }
        }

        // Rzeka (decyzja gracza z 2026-12-11: większość rzek płynie spokojnie, więc nie brzmi jak rwąca woda):
        // cichy, miękki, niski szmer, który powoli faluje, i od czasu do czasu delikatne pluski i bulgotanie
        // w małych skupiskach, jak woda opływająca kamień przy brzegu.
        public static AudioClip River()
        {
            var r = new System.Random(11);
            int fade = Rate, n = Rate * 12 + fade;
            var x = Pink(n, r);
            HighPass(x, 90f);
            LowPass(x, 650f);
            LowPass(x, 900f);
            Normalize(x, 0.3f);
            for (int i = 0; i < n; i++)
            {
                float s = i / (float)Rate;
                x[i] *= 0.75f + 0.25f * Mathf.Sin(s * TwoPi / 5.3f) * Mathf.Sin(s * TwoPi / 2.1f + 0.7f);
            }
            int groups = 12 * 3;
            for (int g = 0; g < groups; g++)
            {
                int center = r.Next(n - Rate);
                int count = 2 + r.Next(5);
                for (int k = 0; k < count; k++)
                {
                    int start = center + r.Next(Rate * 6 / 10);
                    float f = 280f + (float)r.NextDouble() * 700f, amp = 0.08f + (float)r.NextDouble() * 0.17f;
                    int len = Rate / 30 + r.Next(Rate / 20);
                    float phase = 0;
                    for (int i = 0; i < len && start + i < n; i++)
                    {
                        float t = i / (float)len;
                        phase += TwoPi * f * (1f + t * 0.5f) / Rate;   // bąbel: ton lekko rośnie
                        x[start + i] += Mathf.Sin(phase) * amp * Mathf.Sin(t * Mathf.PI) * Mathf.Pow(1f - t, 1.5f);
                    }
                }
            }
            var y = Loop(x, fade);
            Normalize(y, 0.7f);
            return Make("River", y);
        }

        // Wodospad: gęsty, niski huk (szum brązowy z różowym).
        public static AudioClip Waterfall()
        {
            var r = new System.Random(12);
            int fade = Rate / 2, n = Rate * 6 + fade;
            var x = Pink(n, r);
            float brown = 0;
            for (int i = 0; i < n; i++)
            {
                brown = brown * 0.995f + ((float)r.NextDouble() * 2f - 1f) * 0.05f;
                x[i] = x[i] * 0.6f + brown * 2.2f;
            }
            HighPass(x, 35f);
            LowPass(x, 1500f);
            var y = Loop(x, fade);
            Normalize(y, 0.9f);
            return Make("Waterfall", y);
        }

        // Wiatr (decyzja gracza z 2026-12-11: bardziej naturalny): miękki, niski szum, którego siła zmienia się
        // nieregularnie (podmuchy przychodzą co kilka sekund, raz słabsze, raz mocniejsze, i powoli gasną),
        // w podmuchu trochę jaśniejszy, z cichym szelestem i ledwie słyszalnym, zmiennym zawodzeniem w najsilniejszych
        // podmuchach. Pętla 24 s z 2 s przenikania, żeby nie było słychać powtórzeń.
        public static AudioClip Wind()
        {
            var r = new System.Random(13);
            int fade = Rate * 2, n = Rate * 24 + fade;

            // Siła wiatru co 10 ms: dąży do losowego celu zmienianego co 1,5–6 s; rośnie szybciej, niż gaśnie.
            const int Step = Rate / 100;
            int steps = n / Step + 2;
            var gustAt = new float[steps];
            float g = 0.4f, target = 0.4f, nextChange = 0f, jitter = 0f;
            for (int c = 0; c < steps; c++)
            {
                float s = c * 0.01f;
                if (s >= nextChange)
                {
                    target = r.NextDouble() < 0.3 ? Rnd(r, 0.7f, 1f) : Rnd(r, 0.15f, 0.55f);
                    nextChange = s + Rnd(r, 1.5f, 6f);
                }
                g += (target - g) * (target > g ? 0.012f : 0.006f);
                jitter += (Rnd(r, -1f, 1f) - jitter) * 0.05f;
                gustAt[c] = Mathf.Clamp01(g + jitter * 0.06f);
            }

            var x = new float[n];
            var pink = Pink(n, r);
            var hiss = Pink(n, r);
            HighPass(hiss, 1500f);
            LowPass(hiss, 4500f);
            float low1 = 0, low2 = 0, a = Coef(300f);
            float bpLow = 0, bpBand = 0;
            for (int i = 0; i < n; i++)
            {
                float fc = i / (float)Step;
                int c = (int)fc;
                float gust = Mathf.Lerp(gustAt[c], gustAt[c + 1], fc - c);
                if (i % Step == 0)
                    a = Coef(160f + 520f * gust);
                low1 += a * (pink[i] - low1);
                low2 += a * (low1 - low2);
                // Zawodzenie: wąski filtr rezonansowy, którego wysokość idzie za siłą wiatru.
                float f = 2f * Mathf.Sin(Mathf.PI * (380f + 260f * gust) / Rate);
                bpLow += f * bpBand;
                float high = pink[i] - bpLow - 0.04f * bpBand;
                bpBand += f * high;
                float whistle = bpBand * 0.004f * Mathf.SmoothStep(0f, 1f, (gust - 0.6f) / 0.4f);
                x[i] = low2 * (0.25f + 0.75f * gust) + hiss[i] * 0.05f * gust * gust + whistle;
            }
            HighPass(x, 40f);
            var y = Loop(x, fade);
            Normalize(y, 0.8f);
            return Make("Wind", y);
        }

        // Ptaki w lesie: osobne, krótkie śpiewy kilku gatunków (po 2 odmiany każdego), puszczane pojedynczo
        // z przerwami (AmbientSound). Uproszczone naśladowanie: zięba, kos, bogatka, kukułka, rudzik, strzyżyk,
        // grzywacz, drozd śpiewak i bębnienie dzięcioła.
        public static AudioClip[] BirdSongs()
        {
            var r = new System.Random(14);
            var songs = new List<AudioClip>();
            for (int v = 0; v < 2; v++)
            {
                songs.Add(Song("Chaffinch", Chaffinch(r)));
                songs.Add(Song("Blackbird", Blackbird(r)));
                songs.Add(Song("GreatTit", GreatTit(r)));
                songs.Add(Song("Cuckoo", Cuckoo(r)));
                songs.Add(Song("Robin", Robin(r)));
                songs.Add(Song("Wren", Wren(r)));
                songs.Add(Song("WoodPigeon", WoodPigeon(r)));
                songs.Add(Song("Thrush", Thrush(r)));
                songs.Add(Song("Woodpecker", Woodpecker(r)));
            }
            return songs.ToArray();
        }

        static float Rnd(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
        static int At(float seconds) => (int)(seconds * Rate);

        // Lekki pogłos lasu (dwa krótkie odbicia) i wyrównanie głośności.
        static AudioClip Song(string name, float[] x)
        {
            for (int i = x.Length - 1; i >= 0; i--)
            {
                if (i >= Rate / 17) x[i] += x[i - Rate / 17] * 0.25f;
                if (i >= Rate / 9) x[i] += x[i - Rate / 9] * 0.12f;
            }
            Normalize(x, 0.7f);
            return Make(name, x);
        }

        // Zięba: przyspieszająca seria opadających nut zakończona zamaszystym zawijasem w dół.
        static float[] Chaffinch(System.Random r)
        {
            var x = new float[At(2.6f)];
            int notes = 9 + r.Next(4);
            float t = 0.1f, f = Rnd(r, 4600f, 5200f);
            for (int m = 0; m < notes; m++)
            {
                Tone(x, At(t), At(0.05f), f, f * 0.85f, 0.6f, 0f);
                t += Mathf.Lerp(0.14f, 0.07f, m / (float)notes);
                f *= 0.975f;
            }
            Tone(x, At(t + 0.03f), At(0.28f), 4300f, 2500f, 0.8f, 0f);
            return x;
        }

        // Kos: niski, fletowy, melodyjny zwrot z kilku nut z poślizgami, na końcu cichy, wysoki szczebiot.
        static float[] Blackbird(System.Random r)
        {
            var x = new float[At(3f)];
            int notes = 5 + r.Next(4);
            float t = 0.08f;
            for (int m = 0; m < notes; m++)
            {
                float len = Rnd(r, 0.12f, 0.3f), f = Rnd(r, 1300f, 2600f);
                Tone(x, At(t), At(len), f, f * Rnd(r, 0.8f, 1.2f), 0.7f, 0f);
                t += len + Rnd(r, 0.03f, 0.1f);
            }
            for (int m = 0; m < 3; m++)
                Tone(x, At(t + m * 0.06f), At(0.04f), Rnd(r, 5000f, 6200f), Rnd(r, 4500f, 6000f), 0.18f, 0f);
            return x;
        }

        // Bogatka: „ti-ta, ti-ta, ti-ta”: na zmianę wysoka i niższa nuta.
        static float[] GreatTit(System.Random r)
        {
            int reps = 3 + r.Next(3);
            var x = new float[At(0.3f * reps + 0.3f)];
            float hi = Rnd(r, 5000f, 5600f), lo = hi * Rnd(r, 0.66f, 0.74f);
            for (int m = 0; m < reps; m++)
            {
                Tone(x, At(0.1f + m * 0.3f), At(0.08f), hi, hi * 0.97f, 0.7f, 0f);
                Tone(x, At(0.21f + m * 0.3f), At(0.1f), lo, lo * 0.95f, 0.7f, 0f);
            }
            return x;
        }

        // Kukułka: „ku-ku” kilka razy, niskie, czyste tony.
        static float[] Cuckoo(System.Random r)
        {
            int reps = 2 + r.Next(3);
            var x = new float[At(0.95f * reps + 0.3f)];
            float f = Rnd(r, 660f, 720f);
            for (int m = 0; m < reps; m++)
            {
                Tone(x, At(0.1f + m * 0.95f), At(0.2f), f, f * 0.98f, 0.8f, 0f);
                Tone(x, At(0.38f + m * 0.95f), At(0.32f), f * 0.8f, f * 0.77f, 0.8f, 0f);
            }
            return x;
        }

        // Rudzik: cienkie, wysokie, zmienne nuty i krótkie trele, raz wyżej, raz niżej.
        static float[] Robin(System.Random r)
        {
            var x = new float[At(2.4f)];
            float t = 0.08f;
            while (t < 2.1f)
            {
                float len = Rnd(r, 0.04f, 0.13f), f = Rnd(r, 3500f, 7000f);
                bool trill = r.NextDouble() < 0.25;
                Tone(x, At(t), At(trill ? len * 2.5f : len), f, f * Rnd(r, 0.75f, 1.25f), 0.5f, trill ? Rnd(r, 25f, 40f) : 0f);
                t += (trill ? len * 2.5f : len) + Rnd(r, 0.02f, 0.12f);
            }
            return x;
        }

        // Strzyżyk: bardzo szybkie, głośne trele wysoko, kilka odcinków na różnej wysokości.
        static float[] Wren(System.Random r)
        {
            var x = new float[At(2.3f)];
            float t = 0.08f;
            for (int m = 0; m < 5; m++)
            {
                float len = Rnd(r, 0.2f, 0.45f), f = Rnd(r, 4500f, 6500f);
                Tone(x, At(t), At(len), f, f * Rnd(r, 0.9f, 1.1f), 0.6f, Rnd(r, 35f, 55f));
                t += len + Rnd(r, 0.01f, 0.05f);
            }
            return x;
        }

        // Grzywacz: niskie, miękkie gruchanie „hu-HUU-hu, hu-hu”.
        static float[] WoodPigeon(System.Random r)
        {
            var x = new float[At(2.6f)];
            float f = Rnd(r, 420f, 480f);
            Tone(x, At(0.1f), At(0.25f), f, f * 0.95f, 0.5f, 0f);
            Tone(x, At(0.45f), At(0.5f), f * 1.08f, f, 0.8f, 0f);
            Tone(x, At(1.05f), At(0.25f), f, f * 0.95f, 0.5f, 0f);
            Tone(x, At(1.6f), At(0.22f), f, f * 0.95f, 0.5f, 0f);
            Tone(x, At(1.95f), At(0.3f), f, f * 0.92f, 0.5f, 0f);
            LowPass(x, 1500f);
            return x;
        }

        // Drozd śpiewak: krótki motyw z 2–3 nut powtórzony 2–3 razy, potem nowy motyw.
        static float[] Thrush(System.Random r)
        {
            var x = new float[At(3f)];
            float t = 0.08f;
            for (int motif = 0; motif < 2; motif++)
            {
                int notes = 2 + r.Next(2), reps = 2 + r.Next(2);
                var fs = new float[notes];
                for (int k = 0; k < notes; k++)
                    fs[k] = Rnd(r, 2000f, 4200f);
                for (int rep = 0; rep < reps; rep++)
                {
                    for (int k = 0; k < notes; k++)
                    {
                        Tone(x, At(t), At(0.07f), fs[k], fs[k] * 1.1f, 0.6f, 0f);
                        t += 0.1f;
                    }
                    t += 0.08f;
                }
                t += 0.25f;
            }
            return x;
        }

        // Dzięcioł: bębnienie, ok. 15–20 szybkich stuknięć na sekundę, na końcu słabnie.
        static float[] Woodpecker(System.Random r)
        {
            var x = new float[At(1.3f)];
            float rate = Rnd(r, 15f, 20f), length = Rnd(r, 0.7f, 1f);
            int knocks = (int)(rate * length);
            for (int k = 0; k < knocks; k++)
            {
                int start = At(0.05f + k / rate);
                float amp = 1f - 0.6f * k / knocks;
                float phase = 0;
                for (int i = 0; i < At(0.012f); i++)
                {
                    float env = Mathf.Exp(-i / (Rate * 0.003f));
                    phase += TwoPi * 900f / Rate;
                    x[start + i] += (Mathf.Sin(phase) * 0.7f + ((float)r.NextDouble() * 2f - 1f) * 0.5f) * env * amp;
                }
            }
            LowPass(x, 3000f);
            return x;
        }

        // Ton od f0 do f1 z miękkim początkiem i końcem; tremolo (Hz) > 0 robi z niego trel.
        static void Tone(float[] x, int start, int len, float f0, float f1, float amp, float tremolo)
        {
            float phase = 0;
            for (int i = 0; i < len && start + i < x.Length; i++)
            {
                float t = i / (float)len;
                phase += TwoPi * Mathf.Lerp(f0, f1, t) / Rate;
                float env = Mathf.Sin(t * Mathf.PI);
                if (tremolo > 0)
                    env *= 0.5f + 0.5f * Mathf.Sin(i * TwoPi * tremolo / Rate);
                x[start + i] += (Mathf.Sin(phase) + 0.25f * Mathf.Sin(phase * 2f)) * env * amp;
            }
        }

        // Żaby: wiele rechotów („rrek”) o różnej wysokości, każdy to kilka szybkich, chrapliwych uderzeń.
        public static AudioClip Frogs()
        {
            var r = new System.Random(15);
            int n = Rate * 9;
            var x = new float[n];
            int croaks = 40;
            for (int k = 0; k < croaks; k++)
            {
                int start = r.Next(n - Rate / 2);
                float f = 170f + (float)r.NextDouble() * 160f;
                float amp = 0.15f + (float)r.NextDouble() * 0.3f;
                int pulses = 2 + r.Next(3);
                float pulseRate = 28f + (float)r.NextDouble() * 14f;
                int len = (int)(Rate * pulses / pulseRate);
                float phase = 0;
                for (int i = 0; i < len && start + i < n; i++)
                {
                    float t = i / (float)len;
                    phase += TwoPi * f * (1f - 0.15f * t) / Rate;
                    float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(i * Mathf.PI * pulseRate / Rate)), 2f);
                    // Chrapliwa barwa: kilka harmonicznych.
                    float v = Mathf.Sin(phase) + 0.6f * Mathf.Sin(phase * 2f) + 0.4f * Mathf.Sin(phase * 3f) + 0.25f * Mathf.Sin(phase * 5f);
                    x[start + i] += v * pulse * amp * Mathf.Sin(t * Mathf.PI);
                }
            }
            LowPass(x, 2200f);
            Normalize(x, 0.7f);
            return Make("Frogs", x);
        }

        // Świerszcze: wysokie cykanie (po 3–4 uderzenia), kilka świerszczy w różnym rytmie.
        public static AudioClip Crickets()
        {
            var r = new System.Random(16);
            int n = Rate * 6;
            var x = new float[n];
            for (int c = 0; c < 5; c++)
            {
                float f = 4200f + (float)r.NextDouble() * 900f;
                float period = 0.32f + (float)r.NextDouble() * 0.3f;
                float amp = 0.12f + (float)r.NextDouble() * 0.15f;
                int pulses = 3 + r.Next(2);
                // Okres dobrany tak, żeby w 6 s mieściła się całkowita liczba cyknięć (bez przerwy w pętli).
                int chirps = Mathf.Max(1, Mathf.RoundToInt(6f / period));
                period = 6f / chirps;
                float offset = (float)r.NextDouble() * period;
                for (int k = 0; k < chirps; k++)
                    for (int p = 0; p < pulses; p++)
                    {
                        int start = (int)((offset + k * period + p * 0.028f) * Rate) % n;
                        int len = (int)(0.016f * Rate);
                        for (int i = 0; i < len; i++)
                        {
                            float t = i / (float)len;
                            x[(start + i) % n] += Mathf.Sin(i * TwoPi * f / Rate) * Mathf.Sin(t * Mathf.PI) * amp;
                        }
                    }
            }
            Normalize(x, 0.6f);
            return Make("Crickets", x);
        }

        // Sowa (puszczyk): „huu… hu-huuuu” z lekkim drżeniem głosu.
        public static AudioClip Owl()
        {
            int n = (int)(Rate * 3.2f);
            var x = new float[n];
            Hoot(x, 0f, 0.55f, 410f, 0f);
            Hoot(x, 1.05f, 0.18f, 380f, 0f);
            Hoot(x, 1.35f, 1.3f, 400f, 7f);
            Normalize(x, 0.8f);
            return Make("Owl", x);
        }

        static void Hoot(float[] x, float at, float length, float f, float vibrato)
        {
            int start = (int)(at * Rate), len = (int)(length * Rate);
            float phase = 0;
            for (int i = 0; i < len && start + i < x.Length; i++)
            {
                float t = i / (float)len;
                float freq = f * (1f - 0.08f * t) * (1f + (vibrato > 0 ? 0.03f * Mathf.Sin(i * TwoPi * vibrato / Rate) : 0f));
                phase += TwoPi * freq / Rate;
                float env = Mathf.Clamp01(t * 12f) * Mathf.Clamp01((1f - t) * 5f);
                x[start + i] += (Mathf.Sin(phase) + 0.15f * Mathf.Sin(phase * 2f)) * env;
            }
        }
    }
}

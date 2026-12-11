// Dźwięki otoczenia (decyzja gracza z 2026-12-11): szum rzeki, który rośnie, gdy kamera się zbliża, huk wodospadu,
// wiatr w górach, ptaki w lesie, żaby nad bagnem, a nocą świerszcze i sowa.
//
// W projekcie nie ma nagrań, więc wszystkie dźwięki są składane w kodzie przy starcie gry (AmbientSynth niżej):
// szumy filtrowane jak woda i wiatr, krótkie ćwierknięcia, rechot, cykanie i pohukiwanie. Każdy to pętla kilku sekund.
//
// - Rzeka: jedno źródło dźwięku stoi zawsze w najbliższym kamerze punkcie rzeki, więc szum rośnie, gdy kamera
//   się zbliża (do ok. 15 m pełna głośność, cichnie do ok. 400 m). Szersza rzeka szumi głośniej.
// - Wodospad: źródło przy każdym wodospadzie, słychać go z dalej (do ok. 700 m); im wyższy próg, tym głośniej.
// - Wiatr: słychać go wysoko w górach (na halach, skałach i śniegu) i gdy kamera jest wysoko nad ziemią.
// - Ptaki w lesie: za dnia, najwięcej rano i wieczorem (jak ptaki w BirdView). Słychać je tylko z bliska
//   (decyzja gracza z 2026-12-11): śpiewają z najbliższego kamerze miejsca lasu, pełną głośnością do ok. 15 m
//   od koron, cichną do zera ok. 110 m od nich.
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
        const float RiverVolume = 0.55f, WaterfallVolume = 0.9f, WindVolume = 0.45f;
        const float ForestBirdVolume = 0.4f, FrogVolume = 0.4f, CricketVolume = 0.22f, OwlVolume = 0.6f;
        const float SampleRadius = 90f;   // m wokół kamery, z których liczymy, ile jest lasu, wody i łąki
        const float BirdHearFull = 15f, BirdHearMax = 110f;   // m: ptaki w lesie pełną głośnością i granica słyszenia

        static AudioClip riverClip, waterfallClip, windClip, birdsClip, frogsClip, cricketsClip, owlClip;

        readonly MapData map;
        readonly GameObject root;
        readonly AudioSource river, wind, birds, frogs, crickets, owl;
        readonly List<AudioSource> waterfalls = new List<AudioSource>();
        readonly System.Random random = new System.Random(5);
        readonly float haleStart;
        float sampleTimer, owlTimer = 20f;
        float forestShare, wetShare, meadowShare, mountainShare, riverWidth = 10f;
        Vector3 riverPoint, forestPoint = new Vector3(0, -10000f, 0);

        public AmbientSound(MapData map, Transform parent)
        {
            this.map = map;
            BuildClips();
            root = new GameObject("Ambient sound");
            root.transform.SetParent(parent, false);

            river = NewSource("River", riverClip, true, 15f, 400f);
            wind = NewSource("Wind", windClip, false);
            // Ptaki w lesie (decyzja gracza z 2026-12-11): słychać je dopiero, gdy kamera jest blisko lasu, w którym
            // śpiewają. Dźwięk stoi w najbliższym kamerze miejscu lasu, na wysokości koron, i cichnie do zera
            // ok. 110 m od niego.
            birds = NewSource("Forest birds", birdsClip, true, BirdHearFull, BirdHearMax);
            birds.rolloffMode = AudioRolloffMode.Linear;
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
            // Płynnie, żeby dźwięk nie skakał z miejsca na miejsce; z daleka od razu.
            var bp = birds.transform.position;
            birds.transform.position = (bp - forestPoint).sqrMagnitude > 200f * 200f ? forestPoint : Vector3.MoveTowards(bp, forestPoint, dt * 40f);

            float dayBirds = BirdActivity(hour);
            float night = NightFactor(hour);
            float dusk = Mathf.Max(night, Mathf.Exp(-Sq((hour - 20f) / 1.5f)));

            // Wiatr: wysoko w górach i gdy kamera jest wysoko.
            float highGround = Mathf.Clamp01((ground - haleStart) / 40f);
            float highCamera = Mathf.Clamp01((above - 150f) / 600f);
            float windTarget = WindVolume * Mathf.Clamp01(0.08f + highGround * 0.8f + mountainShare * 0.4f + highCamera * 0.5f);

            Fade(river, RiverVolume * Mathf.Clamp01(0.4f + riverWidth / 25f), dt);
            Fade(wind, windTarget, dt);
            Fade(birds, ForestBirdVolume * Mathf.Clamp01(0.4f + forestShare) * dayBirds, dt);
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

            // Najbliższe kamerze miejsce lasu (co 10 m, do ok. 100 m), na wysokości koron: stąd śpiewają ptaki.
            float best = float.MaxValue;
            var found = new Vector3(0, -10000f, 0);
            for (int gz = -10; gz <= 10; gz++)
            for (int gx = -10; gx <= 10; gx++)
            {
                float x = eye.x + gx * 10f, z = eye.z + gz * 10f;
                if (x < 0 || z < 0 || x >= MapData.SizeMeters || z >= MapData.SizeMeters)
                    continue;
                if (map.Forest[MapData.Index((int)x, (int)z)] < 1)
                    continue;
                var p = new Vector3(x, map.HeightAt(x, z) + 12f, z);
                float d = (p - eye).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    found = p;
                }
            }
            forestPoint = found;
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
            birdsClip = AmbientSynth.ForestBirds();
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

        // Rzeka: szum w środku pasma, który lekko faluje, i bulgotanie (krótkie, opadające tony).
        public static AudioClip River()
        {
            var r = new System.Random(11);
            int fade = Rate / 2, n = Rate * 8 + fade;
            var x = Pink(n, r);
            HighPass(x, 180f);
            LowPass(x, 2400f);
            for (int i = 0; i < n; i++)
                x[i] *= 0.85f + 0.15f * Mathf.Sin(i * TwoPi * 0.37f / Rate) * Mathf.Sin(i * TwoPi * 0.11f / Rate + 1f);
            int bubbles = 8 * 18;
            for (int k = 0; k < bubbles; k++)
            {
                int start = r.Next(n - Rate / 10);
                float f = 450f + (float)r.NextDouble() * 1100f, amp = 0.04f + (float)r.NextDouble() * 0.08f;
                int len = Rate / 25 + r.Next(Rate / 25);
                float phase = 0;
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)len;
                    phase += TwoPi * f * (1f + t * 0.6f) / Rate;   // bąbel: ton lekko rośnie
                    x[start + i] += Mathf.Sin(phase) * amp * Mathf.Sin(t * Mathf.PI) * (1f - t);
                }
            }
            var y = Loop(x, fade);
            Normalize(y, 0.8f);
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

        // Wiatr: szum, któremu powoli zmienia się barwa i siła (podmuchy), z lekkim świstem.
        public static AudioClip Wind()
        {
            var r = new System.Random(13);
            int fade = Rate, n = Rate * 14 + fade;
            var x = new float[n];
            float low = 0, band = 0;
            for (int i = 0; i < n; i++)
            {
                float s = i / (float)Rate;
                float gust = 0.55f + 0.3f * Mathf.Sin(s * TwoPi / 7f) + 0.15f * Mathf.Sin(s * TwoPi / 2.3f + 1.3f);
                float cutoff = 250f + 700f * gust;
                float w = (float)r.NextDouble() * 2f - 1f;
                low += Coef(cutoff) * (w - low);
                band += Coef(cutoff * 0.5f) * (low - band);
                x[i] = (low - band * 0.6f) * gust;
            }
            var y = Loop(x, fade);
            Normalize(y, 0.8f);
            return Make("Wind", y);
        }

        // Ptaki w lesie: kilka głosów (gwizdy w górę, trele, dwa tony), rozrzuconych w czasie, z lekkim pogłosem.
        public static AudioClip ForestBirds()
        {
            var r = new System.Random(14);
            int n = Rate * 12;
            var x = new float[n];
            int calls = 26;
            for (int k = 0; k < calls; k++)
            {
                int start = r.Next(n - Rate);
                float amp = 0.15f + (float)r.NextDouble() * 0.35f;
                int kind = r.Next(3);
                float baseF = 2400f + (float)r.NextDouble() * 1800f;
                if (kind == 0)
                {
                    // Seria gwizdów w górę.
                    int notes = 3 + r.Next(4);
                    for (int m = 0; m < notes; m++)
                        Tone(x, start + m * Rate / 8, Rate / 12, baseF, baseF * 1.4f, amp, 0f);
                }
                else if (kind == 1)
                {
                    // Trel: szybkie drganie siły tonu.
                    Tone(x, start, Rate * 6 / 10, baseF, baseF * 1.05f, amp * 0.8f, 24f + (float)r.NextDouble() * 10f);
                }
                else
                {
                    // Dwa tony: wyżej i niżej.
                    Tone(x, start, Rate / 7, baseF, baseF, amp, 0f);
                    Tone(x, start + Rate / 5, Rate / 6, baseF * 0.8f, baseF * 0.78f, amp, 0f);
                }
            }
            // Pogłos lasu: dwa krótkie odbicia.
            for (int i = n - 1; i >= 0; i--)
            {
                if (i >= Rate / 17) x[i] += x[i - Rate / 17] * 0.25f;
                if (i >= Rate / 9) x[i] += x[i - Rate / 9] * 0.12f;
            }
            Normalize(x, 0.7f);
            return Make("ForestBirds", x);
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

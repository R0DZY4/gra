// Słońce, niebo, noc i chmury (decyzje gracza z 2026-12-10):
//   A. Słońce wędruje z zegarem gry: rano wschodzi nisko na wschodzie, w południe stoi najwyżej (na południu),
//      wieczorem zachodzi na zachodzie. Cienie drzew i gór obracają się i wydłużają w ciągu dnia.
//   B. Barwa światła zależy od pory dnia: rano i wieczorem ciepłe, złotopomarańczowe światło i długie cienie,
//      w południe białe i jasne. Przy zachodzie niebo nad horyzontem robi się pomarańczowo-różowe.
//   C. Noc: przyciemnione, chłodne, niebieskawe światło, księżyc i gwiazdy. Noc jest ciemna tylko lekko, nie czarna:
//      gra musi pozostać czytelna.
//   E. Chmury na niebie: pierzaste i kłębiaste, powoli płynące z wiatrem, widoczne zwłaszcza nad horyzontem.
//   F. Cienie chmur na ziemi: duże, miękkie plamy cienia przesuwające się po łąkach, lasach i górach.
//
// [propozycja Claude] Słońce wschodzi o 6:00 i zachodzi o 18:00 (na razie tak samo w każdej porze roku),
// w południe stoi ok. 55° nad horyzontem. Nocą to samo światło kierunkowe świeci jako księżyc (z przeciwnej
// strony nieba), słabo i niebiesko. Chmury to warstwa w świecie (Clouds.hlsl), widoczna z dołu na niebie i z góry
// po oddaleniu kamery. Cienie chmur to tekstura („cookie”) na świetle słońca liczona co klatkę z tej warstwy,
// więc padają na wszystko, co oświetla słońce, dokładnie pod chmurami. Wiatr wieje z zachodu na wschód.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Osada.View
{
    public sealed class SkyView
    {
        const float NoonElevation = 55f * Mathf.Deg2Rad;
        // [decyzja gracza] Chmury 3D w świecie, na różnych wysokościach: kamera może wyjść ponad nie.
        // [propozycja Claude] Podstawa chmur ok. 330–630 m nad poziomem morza (średnio 480 m), wierzchołki dużych
        // kłębów do ok. 1050 m; kamera w pełnym oddaleniu (ok. 1150–1500 m) jest nad chmurami.
        // Ok. 45% zachmurzenia. Chmury 3D w promieniu ok. 5 km od kamery, dalej obraz na niebie.
        // Cienie chmur liczone co klatkę na obszarze 12 km wokół kamery.
        const float CloudHeight = 480f;
        const float CloudCover = 0.45f;
        const float CloudRadius = 5000f;
        const float CloudBoxHalf = 5600f;               // pudło, na którym rysujemy chmury 3D (w zasięgu kamery 9 km)
        const float CookieArea = 12000f;
        const int CookieResolution = 1024;
        const float CloudShadowStrength = 0.7f;         // o tyle słabnie słońce w cieniu chmury (światło otoczenia o połowę tego)
        // [decyzja gracza: chmury żywsze] Chmury płyną z wiatrem ok. 15 m/s (z zachodu), a ich kształt powoli się zmienia
        // (druga, szersza warstwa szumu płynie w innym kierunku).
        static readonly Vector2 WindMetersPerSecond = new Vector2(14f, 5f);
        static readonly Vector2 ShapeDriftMetersPerSecond = new Vector2(-4f, 6f);

        readonly Light light;
        readonly UniversalAdditionalLightData lightData;
        readonly Material sky;
        readonly Material cookieMaterial;
        readonly RenderTexture cookie;
        readonly Transform cloudLayer;
        float lastReflectionUpdate = -999f;

        static readonly int ZenithId = Shader.PropertyToID("_ZenithColor"), HorizonId = Shader.PropertyToID("_HorizonColor"),
            GlowId = Shader.PropertyToID("_GlowColor"), SunColorId = Shader.PropertyToID("_SunColor"),
            SunDirId = Shader.PropertyToID("_SunDir"), NightId = Shader.PropertyToID("_Night"),
            SunsetId = Shader.PropertyToID("_Sunset"), CloudLightId = Shader.PropertyToID("_CloudLight"),
            CloudShadeId = Shader.PropertyToID("_CloudShade"), GlobalNightId = Shader.PropertyToID("_OsadaNight"),
            CloudHeightId = Shader.PropertyToID("_CloudHeight"), CloudOffsetId = Shader.PropertyToID("_CloudOffset"),
            CloudCoverId = Shader.PropertyToID("_CloudCover"), CloudLightGlobalId = Shader.PropertyToID("_CloudLightColor"),
            CloudShadeGlobalId = Shader.PropertyToID("_CloudShadeColor"), CloudSunDirId = Shader.PropertyToID("_CloudSunDir"),
            LightToWorldId = Shader.PropertyToID("_LightToWorld"), CookieCenterId = Shader.PropertyToID("_CookieCenter"),
            CookieSizeId = Shader.PropertyToID("_CookieSize"), WindId = Shader.PropertyToID("_Wind"),
            CloudSunColorId = Shader.PropertyToID("_CloudSunColor"), CloudRadiusId = Shader.PropertyToID("_CloudRadius"),
            CloudShapeTexId = Shader.PropertyToID("_CloudShapeTex"), CloudNoise3DId = Shader.PropertyToID("_CloudNoise3D"), CloudTimeId = Shader.PropertyToID("_CloudTime");

        // Klucze barw według wysokości słońca (sinus kąta nad horyzontem).
        // [decyzja gracza 2026-12-13: styl wersji 3, światło jak w Foundation] Za dnia ciepłe, złotawe słońce, ciepłoszare
        // światło otoczenia (cienie nie są sine), kremowy horyzont i przygaszony błękit nieba. [wartości: propozycja Claude]
        // Noc, świt i zmierzch bez zmian.
        static readonly (float y, Color c)[] Zenith =
        {
            (-0.3f, new Color(0.06f, 0.10f, 0.23f)), (-0.08f, new Color(0.14f, 0.18f, 0.36f)), (0.02f, new Color(0.27f, 0.33f, 0.55f)),
            (0.2f, new Color(0.34f, 0.50f, 0.78f)), (0.5f, new Color(0.35f, 0.52f, 0.82f))
        };
        static readonly (float y, Color c)[] Horizon =
        {
            (-0.3f, new Color(0.13f, 0.18f, 0.32f)), (-0.08f, new Color(0.34f, 0.30f, 0.42f)), (0.02f, new Color(0.96f, 0.62f, 0.46f)),
            (0.12f, new Color(0.92f, 0.80f, 0.68f)), (0.3f, new Color(0.80f, 0.80f, 0.77f)), (0.6f, new Color(0.78f, 0.79f, 0.77f))
        };
        static readonly (float y, Color c)[] SunLight =
        {
            (0.0f, new Color(1f, 0.50f, 0.25f)), (0.12f, new Color(1f, 0.72f, 0.48f)), (0.3f, new Color(1f, 0.86f, 0.70f)),
            (0.55f, new Color(1f, 0.88f, 0.72f))
        };
        static readonly (float y, Color c)[] AmbientSky =
        {
            (-0.3f, new Color(0.30f, 0.36f, 0.56f)), (-0.05f, new Color(0.42f, 0.40f, 0.56f)), (0.05f, new Color(0.58f, 0.50f, 0.52f)),
            (0.25f, new Color(0.60f, 0.60f, 0.60f)), (0.6f, new Color(0.62f, 0.62f, 0.62f))
        };
        static readonly (float y, Color c)[] CloudLight =
        {
            (-0.3f, new Color(0.20f, 0.23f, 0.32f)), (-0.06f, new Color(0.45f, 0.36f, 0.46f)), (0.03f, new Color(1f, 0.66f, 0.52f)),
            (0.15f, new Color(1f, 0.90f, 0.82f)), (0.35f, new Color(1f, 1f, 1f))
        };
        static readonly (float y, Color c)[] CloudShade =
        {
            (-0.3f, new Color(0.10f, 0.12f, 0.19f)), (-0.06f, new Color(0.26f, 0.22f, 0.32f)), (0.03f, new Color(0.56f, 0.40f, 0.46f)),
            (0.15f, new Color(0.62f, 0.62f, 0.70f)), (0.35f, new Color(0.64f, 0.68f, 0.77f))
        };

        public SkyView(Light sunLight, Material skyTemplate, Material cloudLayerTemplate, Material cloudShadowTemplate)
        {
            light = sunLight;
            sky = new Material(skyTemplate) { name = "Sky (instance)" };
            sky.SetVector(WindId, new Vector4(0.02f, 0.007f, 0, 0));   // smugi pierzastych chmur
            RenderSettings.skybox = sky;
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            Shader.SetGlobalFloat(CloudHeightId, CloudHeight);
            Shader.SetGlobalFloat(CloudCoverId, CloudCover);
            Shader.SetGlobalFloat(CloudRadiusId, CloudRadius);
            Shader.SetGlobalTexture(CloudShapeTexId, CloudShapeTexture(256));
            Shader.SetGlobalTexture(CloudNoise3DId, CloudNoiseTexture3D(48));

            lightData = light.GetUniversalAdditionalLightData();
            lightData.lightCookieSize = new Vector2(CookieArea, CookieArea);
            if (cloudShadowTemplate != null)
            {
                cookieMaterial = new Material(cloudShadowTemplate) { name = "Cloud shadows (instance)" };
                cookieMaterial.SetFloat("_ShadowStrength", CloudShadowStrength);
                cookie = new RenderTexture(CookieResolution, CookieResolution, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear)
                {
                    name = "Cloud shadows", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
                };
                cookie.Create();
                light.cookie = cookie;
            }
            if (cloudLayerTemplate != null)
                cloudLayer = BuildCloudLayer(new Material(cloudLayerTemplate) { name = "Cloud layer (instance)" });
        }

        // Pudło wokół kamery, na którym shader Osada/CloudLayer liczy chmury 3D (rysuje tylne ściany, więc działa
        // i z kamerą w środku pudła, i nad nim).
        static Transform BuildCloudLayer(Material material)
        {
            float h = CloudBoxHalf;
            float y0 = CloudHeight - 300f, y1 = CloudHeight + 900f;
            var v = new[]
            {
                new Vector3(-h, y0, -h), new Vector3(h, y0, -h), new Vector3(h, y0, h), new Vector3(-h, y0, h),
                new Vector3(-h, y1, -h), new Vector3(h, y1, -h), new Vector3(h, y1, h), new Vector3(-h, y1, h)
            };
            // Ściany skierowane na zewnątrz.
            int[] tris =
            {
                0, 1, 2, 0, 2, 3,   4, 6, 5, 4, 7, 6,   0, 4, 5, 0, 5, 1,
                1, 5, 6, 1, 6, 2,   2, 6, 7, 2, 7, 3,   3, 7, 4, 3, 4, 0
            };
            var mesh = new Mesh { name = "Cloud volume box", vertices = v, triangles = tris };
            mesh.bounds = new Bounds(new Vector3(0, (y0 + y1) * 0.5f, 0), new Vector3(2 * h, y1 - y0, 2 * h));
            var go = new GameObject("Cloud layer");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go.transform;
        }

        // Powtarzalny szum chmur: r zarys chmur, g wysokość podstawy, b powolna zmiana kształtu.
        static Texture2D CloudShapeTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "Cloud shape", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, w = (float)y / size;
                px[y * size + x] = new Color32(
                    (byte)(255 * Mathf.Clamp01(TileNoise.Fbm(u, w, 8, 5, 8201))),
                    (byte)(255 * Mathf.Clamp01(TileNoise.Fbm(u, w, 2, 3, 8202))),
                    (byte)(255 * Mathf.Clamp01(TileNoise.Fbm(u, w, 4, 3, 8203))), 255);
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        // Powtarzalny szum 3D (kłęby chmur): suma trzech warstw szumu wartości, wyostrzona w „kłęby”.
        static Texture3D CloudNoiseTexture3D(int size)
        {
            var tex = new Texture3D(size, size, size, TextureFormat.R8, false)
            {
                name = "Cloud noise 3D", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear
            };
            var px = new byte[size * size * size];
            for (int z = 0; z < size; z++)
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = 0, amp = 0.55f, sum = 0;
                for (int o = 0, period = 4; o < 3; o++, period *= 2)
                {
                    float s = (float)period / size;
                    n += amp * Value3D(x * s, y * s, z * s, period, 9100 + o);
                    sum += amp;
                    amp *= 0.5f;
                }
                n /= sum;
                // Kłęby: zaokrąglone „bąble” zamiast miękkiej mgiełki.
                n = 1f - Mathf.Abs(2f * n - 1f);
                px[(z * size + y) * size + x] = (byte)(255 * Mathf.Clamp01(n));
            }
            tex.SetPixelData(px, 0);
            tex.Apply(false, true);
            return tex;
        }

        static float Value3D(float x, float y, float z, int period, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y), zi = Mathf.FloorToInt(z);
            float fx = x - xi, fy = y - yi, fz = z - zi;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
            float Corner(int dx, int dy, int dz) => Hash3((xi + dx) % period, (yi + dy) % period, (zi + dz) % period, seed);
            float x00 = Mathf.Lerp(Corner(0, 0, 0), Corner(1, 0, 0), fx), x10 = Mathf.Lerp(Corner(0, 1, 0), Corner(1, 1, 0), fx);
            float x01 = Mathf.Lerp(Corner(0, 0, 1), Corner(1, 0, 1), fx), x11 = Mathf.Lerp(Corner(0, 1, 1), Corner(1, 1, 1), fx);
            return Mathf.Lerp(Mathf.Lerp(x00, x10, fy), Mathf.Lerp(x01, x11, fy), fz);
        }

        static float Hash3(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647 + seed * 144665);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        // dayFraction: 0 północ, 0,5 południe. time: sekundy czasu gry (ruch chmur, razem z prędkością gry). camera: pozycja kamery.
        public void Update(float dayFraction, float time, Vector3 camera)
        {
            float a = (dayFraction - 0.25f) * 2f * Mathf.PI;   // 0 o 6:00 (wschód), π o 18:00 (zachód)
            // Wschód to +X, południe to -Z. W południe słońce na południu, NoonElevation nad horyzontem.
            var sunDir = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(NoonElevation), -Mathf.Sin(a) * Mathf.Cos(NoonElevation)).normalized;
            float y = sunDir.y;

            float night = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.18f, 0f, y));
            float sunset = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.2f, -0.02f, y)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.06f, 0.3f, y)));

            // Światło: w dzień słońce, nocą księżyc (z przeciwnej strony nieba). Przełączenie, gdy oba prawie nie świecą.
            float sunPower = 1.15f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.02f, 0.12f, y));
            float moonPower = 0.45f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.026f, -0.1f, y));
            bool day = y > -0.025f;
            var lightDir = day ? sunDir : -sunDir;
            // Nisko nad horyzontem kąt światła nie schodzi poniżej ok. 4°: cienie są bardzo długie, ale nie nieskończone.
            if (lightDir.y < 0.07f)
                lightDir = new Vector3(lightDir.x, 0.07f, lightDir.z).normalized;
            light.transform.rotation = Quaternion.LookRotation(-lightDir);
            light.color = day ? Evaluate(SunLight, y) : new Color(0.62f, 0.72f, 1f);
            light.intensity = day ? sunPower : moonPower;
            light.shadowStrength = day ? 0.75f : 0.6f;   // [decyzja gracza 2026-12-13] miękkie, łagodne cienie

            var horizon = Evaluate(Horizon, y);
            var ambient = Evaluate(AmbientSky, y);
            RenderSettings.ambientSkyColor = ambient;
            RenderSettings.ambientEquatorColor = Color.Lerp(ambient, horizon, 0.3f) * 0.85f;
            RenderSettings.ambientGroundColor = ambient * 0.5f;
            // Daleka okolica rozpływa się w barwie nieba nad horyzontem. Za dnia mgiełka jest jaśniejsza i bardziej
            // niebieska niż sam horyzont (powietrze rozprasza błękit), rano i wieczorem bierze barwę zorzy.
            float hazeBlue = Mathf.Clamp01(y * 3f) * 0.4f;
            // [decyzja gracza 2026-12-13] Za dnia mgiełka kremowo-szara, nie niebieska.
            RenderSettings.fogColor = Color.Lerp(horizon, new Color(0.80f, 0.79f, 0.74f) * Mathf.Max(horizon.maxColorComponent, 0.2f), hazeBlue);

            sky.SetColor(ZenithId, Evaluate(Zenith, y));
            sky.SetColor(HorizonId, horizon);
            sky.SetColor(GlowId, new Color(1f, 0.52f, 0.22f));
            sky.SetColor(SunColorId, Evaluate(SunLight, Mathf.Max(y, 0f)));
            sky.SetVector(SunDirId, sunDir);
            sky.SetFloat(NightId, night);
            sky.SetFloat(SunsetId, sunset);
            sky.SetColor(CloudLightId, Evaluate(CloudLight, y));
            sky.SetColor(CloudShadeId, Evaluate(CloudShade, y));
            Shader.SetGlobalFloat(GlobalNightId, night);

            Shader.SetGlobalFloat(CloudTimeId, time);
            // Chmury płyną z wiatrem; ich cienie liczymy z tej samej warstwy, przy obecnym kierunku światła.
            Shader.SetGlobalVector(CloudOffsetId, new Vector4(-WindMetersPerSecond.x * time, -WindMetersPerSecond.y * time,
                -ShapeDriftMetersPerSecond.x * time, -ShapeDriftMetersPerSecond.y * time));
            Shader.SetGlobalColor(CloudLightGlobalId, Evaluate(CloudLight, y));
            Shader.SetGlobalColor(CloudShadeGlobalId, Evaluate(CloudShade, y));
            Shader.SetGlobalVector(CloudSunDirId, lightDir);
            // Barwa światła, które oświetla chmury od słońca (nocą słabe, od księżyca).
            Shader.SetGlobalColor(CloudSunColorId, (day ? Evaluate(SunLight, y) * Mathf.Min(1f, sunPower) : new Color(0.62f, 0.72f, 1f) * moonPower) * 1.1f);
            if (cloudLayer != null)
                cloudLayer.position = new Vector3(camera.x, 0, camera.z);
            if (cookie != null)
            {
                Vector3 center = light.transform.InverseTransformPoint(camera);
                lightData.lightCookieOffset = new Vector2(center.x, center.y);
                cookieMaterial.SetMatrix(LightToWorldId, light.transform.localToWorldMatrix);
                cookieMaterial.SetVector(CookieCenterId, new Vector4(center.x, center.y, 0, 0));
                cookieMaterial.SetFloat(CookieSizeId, CookieArea);
                Graphics.Blit(null, cookie, cookieMaterial);
            }

            // Odbicie nieba w wodzie: odświeżane co ok. 1 s (to rysuje niebo do małej mapy otoczenia).
            if (Time.realtimeSinceStartup - lastReflectionUpdate > 1f)
            {
                lastReflectionUpdate = Time.realtimeSinceStartup;
                DynamicGI.UpdateEnvironment();
            }
        }

        static Color Evaluate((float y, Color c)[] keys, float y)
        {
            if (y <= keys[0].y)
                return keys[0].c;
            for (int k = 1; k < keys.Length; k++)
                if (y <= keys[k].y)
                    return Color.Lerp(keys[k - 1].c, keys[k].c, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(keys[k - 1].y, keys[k].y, y)));
            return keys[keys.Length - 1].c;
        }

    }
}

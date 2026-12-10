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
// strony nieba), słabo i niebiesko. Cienie chmur to tekstura („cookie”) na świetle słońca, przesuwana z wiatrem,
// więc padają na wszystko, co oświetla słońce. Wiatr wieje z zachodu na wschód.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Osada.View
{
    public sealed class SkyView
    {
        const float NoonElevation = 55f * Mathf.Deg2Rad;
        const float CloudShadowTile = 2600f;            // m: jeden powtarzalny wzór cieni chmur
        const float CloudShadowStrength = 0.42f;        // o tyle słabnie słońce w cieniu chmury
        static readonly Vector2 WindMetersPerSecond = new Vector2(9f, 3f);

        readonly Light light;
        readonly UniversalAdditionalLightData lightData;
        readonly Material sky;
        float lastReflectionUpdate = -999f;

        static readonly int ZenithId = Shader.PropertyToID("_ZenithColor"), HorizonId = Shader.PropertyToID("_HorizonColor"),
            GlowId = Shader.PropertyToID("_GlowColor"), SunColorId = Shader.PropertyToID("_SunColor"),
            SunDirId = Shader.PropertyToID("_SunDir"), NightId = Shader.PropertyToID("_Night"),
            SunsetId = Shader.PropertyToID("_Sunset"), CloudLightId = Shader.PropertyToID("_CloudLight"),
            CloudShadeId = Shader.PropertyToID("_CloudShade"), GlobalNightId = Shader.PropertyToID("_OsadaNight");

        // Klucze barw według wysokości słońca (sinus kąta nad horyzontem).
        static readonly (float y, Color c)[] Zenith =
        {
            (-0.3f, new Color(0.06f, 0.10f, 0.23f)), (-0.08f, new Color(0.14f, 0.18f, 0.36f)), (0.02f, new Color(0.27f, 0.33f, 0.55f)),
            (0.2f, new Color(0.30f, 0.47f, 0.80f)), (0.5f, new Color(0.30f, 0.50f, 0.86f))
        };
        static readonly (float y, Color c)[] Horizon =
        {
            (-0.3f, new Color(0.13f, 0.18f, 0.32f)), (-0.08f, new Color(0.34f, 0.30f, 0.42f)), (0.02f, new Color(0.96f, 0.62f, 0.46f)),
            (0.12f, new Color(0.92f, 0.80f, 0.68f)), (0.3f, new Color(0.76f, 0.83f, 0.90f)), (0.6f, new Color(0.74f, 0.82f, 0.90f))
        };
        static readonly (float y, Color c)[] SunLight =
        {
            (0.0f, new Color(1f, 0.50f, 0.25f)), (0.12f, new Color(1f, 0.72f, 0.48f)), (0.3f, new Color(1f, 0.90f, 0.78f)),
            (0.55f, new Color(1f, 0.97f, 0.90f))
        };
        static readonly (float y, Color c)[] AmbientSky =
        {
            (-0.3f, new Color(0.30f, 0.36f, 0.56f)), (-0.05f, new Color(0.42f, 0.40f, 0.56f)), (0.05f, new Color(0.58f, 0.50f, 0.52f)),
            (0.25f, new Color(0.60f, 0.66f, 0.78f)), (0.6f, new Color(0.64f, 0.70f, 0.82f))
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

        public SkyView(Light sunLight, Material skyTemplate)
        {
            light = sunLight;
            sky = new Material(skyTemplate) { name = "Sky (instance)" };
            RenderSettings.skybox = sky;
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

            light.cookie = CloudShadowTexture(256);
            lightData = light.GetUniversalAdditionalLightData();
            lightData.lightCookieSize = new Vector2(CloudShadowTile, CloudShadowTile);
        }

        // dayFraction: 0 północ, 0,5 południe. time: sekundy (do ruchu chmur).
        public void Update(float dayFraction, float time)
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
            light.shadowStrength = day ? 1f : 0.6f;

            var horizon = Evaluate(Horizon, y);
            var ambient = Evaluate(AmbientSky, y);
            RenderSettings.ambientSkyColor = ambient;
            RenderSettings.ambientEquatorColor = Color.Lerp(ambient, horizon, 0.3f) * 0.85f;
            RenderSettings.ambientGroundColor = ambient * 0.5f;
            // Daleka okolica rozpływa się w barwie nieba nad horyzontem.
            RenderSettings.fogColor = horizon;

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

            // Cienie chmur płyną z wiatrem.
            lightData.lightCookieOffset = WindMetersPerSecond * time;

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

        // Duże, miękkie plamy cienia chmur (1 = pełne słońce). Bez szwu, bo tekstura się powtarza.
        static Texture2D CloudShadowTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Cloud shadows", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float n = TileNoise.Fbm(u, v, 5, 4, 8101) * 0.8f + TileNoise.Fbm(u, v, 13, 2, 8102) * 0.2f;
                float cloud = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.66f, n));
                byte b = (byte)(255 * (1f - CloudShadowStrength * cloud));
                px[y * size + x] = new Color32(b, b, b, 255);
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }
    }
}

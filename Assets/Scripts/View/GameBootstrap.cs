// Punkt startowy gry w scenie. Tworzy symulację z nową mapą, odrysowuje ją i co klatkę przesuwa czas.
// Obsługuje też klawisze ogólne (pauza, prędkość, podgląd kosztów ruchu, nowa mapa)
// i pokazuje prosty, tymczasowy pasek informacji w rogu ekranu.
using Osada.Simulation.Core;
using Osada.Simulation.Map;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Osada.View
{
    // Po kamerze (która rusza się w LateUpdate), żeby rośliny były wybierane do rysowania z jej aktualnego położenia.
    [DefaultExecutionOrder(100)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Tooltip("Losuj nową mapę przy każdym starcie. Wyłącz, żeby zagrać na mapie z pola Seed.")]
        [SerializeField] bool useRandomSeed = true;
        [Tooltip("Ziarno mapy. To samo ziarno zawsze daje tę samą mapę.")]
        [SerializeField] int seed = 12345;
        [SerializeField] Material treeMaterial;
        [SerializeField] Material waterMaterial;
        [SerializeField] Material groundMaterial;
        [SerializeField] Material grassMaterial;
        [SerializeField] Material flowerMaterial;
        [SerializeField] Material mistMaterial;
        [SerializeField] Material skyMaterial;
        [SerializeField] Material cloudLayerMaterial;
        [SerializeField] Material cloudShadowMaterial;
        [SerializeField] CameraController cameraController;

        GameSimulation simulation;
        MapView mapView;
        SkyView skyView;
        BirdView birdView;
        AmbientSound ambientSound;
        float dayFraction;
        float cloudTime;
        GameSpeed speedBeforePause = GameSpeed.Normal;
        float generationSeconds;
        GUIStyle hudStyle;

        public GameSimulation Simulation => simulation;
        public BirdView Birds => birdView;

        void Awake()
        {
            // Mgiełka w oddali (decyzja gracza z 2026-12-11): im dalej, tym jaśniejsze i bardziej niebieskawe są góry
            // i lasy. Mgła rośnie z kwadratem odległości: [propozycja Claude] ok. 6% na 500 m, 22% na 1 km, 43% na 1,5 km,
            // 63% na 2 km, 90% na 3 km; okolica za mapą prawie całkiem rozpływa się w barwie nieba (SkyView ją barwi).
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.74f, 0.80f, 0.86f);
            RenderSettings.fogDensity = 0.0005f;
            var cam = cameraController.GetComponent<Camera>();
            cam.farClipPlane = 9000f;
            SetupPostProcessing(cam);
            var sun = RenderSettings.sun != null ? RenderSettings.sun : FindFirstLight();
            if (skyMaterial != null && sun != null)
                skyView = new SkyView(sun, skyMaterial, cloudLayerMaterial, cloudShadowMaterial);
        }

        // Obróbka obrazu jak w aparacie (decyzja gracza: teren ma wyglądać jak z prawdziwego świata):
        // filmowe odwzorowanie tonów (jasne niebo i śnieg nie są płaskie i przepalone), trochę kontrastu,
        // lekka poświata jasnych miejsc i delikatne przyciemnienie rogów. Wygładzanie krawędzi SMAA.
        void SetupPostProcessing(Camera cam)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Atmosphere";
            var tone = profile.Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>();
            color.postExposure.Override(0.35f);
            color.contrast.Override(6f);
            color.saturation.Override(-6f);
            var white = profile.Add<WhiteBalance>();
            white.temperature.Override(4f);
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.25f);
            bloom.scatter.Override(0.6f);
            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.5f);

            var go = new GameObject("PostProcessing");
            go.transform.SetParent(transform, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            volume.sharedProfile = profile;
        }

        void Start()
        {
            StartNewGame(useRandomSeed ? Random.Range(1, 1000000) : seed);
        }

        void StartNewGame(int mapSeed)
        {
            float started = Time.realtimeSinceStartup;
            var map = MapGenerator.Generate(mapSeed);
            generationSeconds = Time.realtimeSinceStartup - started;
            if (!map.Validation.Passed)
                Debug.LogWarning($"Mapa {mapSeed} nie przeszła sprawdzenia grywalności: {map.Validation.FailReason}");

            simulation = new GameSimulation(map);
            seed = mapSeed;

            mapView?.Destroy();
            mapView = new MapView(map, transform, treeMaterial, waterMaterial, groundMaterial, grassMaterial, flowerMaterial, mistMaterial);
            birdView?.Destroy();
            birdView = new BirdView(map, treeMaterial);
            ambientSound?.Destroy();
            ambientSound = new AmbientSound(map, transform);

            var start = map.StartPosition;
            cameraController.Setup(MapData.SizeMeters, map.HeightAt,
                new Vector3(start.X, map.HeightAt(start.X, start.Y), start.Y));
        }

        static Light FindFirstLight()
        {
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional)
                    return l;
            return null;
        }

        void Update()
        {
            HandleKeys();
            simulation.Advance(Time.unscaledDeltaTime);
            // Pora dnia płynnie między krokami symulacji (krok to 1/10 s).
            var clock = simulation.Clock;
            float day = clock.DayFraction + simulation.StepProgress / GameClock.TicksPerDay;
            // Chmury płyną w czasie gry: przy x2 i x4 szybciej, przy pauzie stoją (decyzja gracza).
            cloudTime += Time.unscaledDeltaTime * (int)simulation.Speed;
            dayFraction = day - Mathf.Floor(day);
            skyView?.Update(dayFraction, cloudTime, cameraController.transform.position);
            ambientSound?.Update(Time.unscaledDeltaTime, dayFraction, cameraController.transform.position);
        }

        void LateUpdate()
        {
            mapView.DrawVegetation(cameraController.Camera);
            birdView?.Update(Time.deltaTime, dayFraction, cameraController.Camera);
        }

        void HandleKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                if (simulation.Speed == GameSpeed.Paused)
                    simulation.SetSpeed(speedBeforePause);
                else
                {
                    speedBeforePause = simulation.Speed;
                    simulation.SetSpeed(GameSpeed.Paused);
                }
            }
            if (keyboard.digit1Key.wasPressedThisFrame) simulation.SetSpeed(GameSpeed.Normal);
            if (keyboard.digit2Key.wasPressedThisFrame) simulation.SetSpeed(GameSpeed.Fast);
            if (keyboard.digit3Key.wasPressedThisFrame) simulation.SetSpeed(GameSpeed.Fastest);
            if (keyboard.mKey.wasPressedThisFrame) mapView.SetCostOverlay(!mapView.ShowingCostOverlay);
            if (keyboard.nKey.wasPressedThisFrame) StartNewGame(Random.Range(1, 1000000));
        }

        // Tymczasowy pasek informacji (greybox). Prawdziwy interfejs powstanie w późniejszym etapie.
        void OnGUI()
        {
            if (simulation == null)
                return;
            hudStyle ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14, wordWrap = false };

            var clock = simulation.Clock;
            int minutes = (int)(clock.DayFraction * 24 * 60);
            string speed = simulation.Speed == GameSpeed.Paused ? UiText.Paused : "x" + (int)simulation.Speed;
            var map = simulation.Map;
            string text =
                $"{UiText.Year} {clock.Year + 1}, {UiText.SeasonName(clock.Season)}, {UiText.Day} {clock.DayOfSeason + 1}   " +
                $"{minutes / 60:00}:{minutes % 60:00}   [{speed}]\n" +
                $"{UiText.Seed}: {map.Seed} ({UiText.GeneratedIn} {generationSeconds:0.0}s)" +
                (mapView.ShowingCostOverlay ? $"\n{UiText.CostOverlay}" : "") +
                (map.Validation.Passed ? "" : $"\n{UiText.MapCheckFailed}: {map.Validation.FailReason}") +
                $"\n{UiText.Controls}";
            var content = new GUIContent(text);
            Vector2 size = hudStyle.CalcSize(content);
            GUI.Box(new Rect(10, 10, size.x + 10, size.y + 6), content, hudStyle);
        }
    }
}

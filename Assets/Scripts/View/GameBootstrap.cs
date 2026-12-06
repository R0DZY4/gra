// Punkt startowy gry w scenie. Tworzy symulację z nową mapą, odrysowuje ją i co klatkę przesuwa czas.
// Obsługuje też klawisze ogólne (pauza, prędkość, podgląd kosztów ruchu, nowa mapa)
// i pokazuje prosty, tymczasowy pasek informacji w rogu ekranu.
using Osada.Simulation.Core;
using Osada.Simulation.Map;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Osada.View
{
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Tooltip("Losuj nową mapę przy każdym starcie. Wyłącz, żeby zagrać na mapie z pola Seed.")]
        [SerializeField] bool useRandomSeed = true;
        [Tooltip("Ziarno mapy. To samo ziarno zawsze daje tę samą mapę.")]
        [SerializeField] int seed = 12345;
        [SerializeField] Material treeMaterial;
        [SerializeField] Material waterMaterial;
        [SerializeField] CameraController cameraController;

        GameSimulation simulation;
        MapView mapView;
        GameSpeed speedBeforePause = GameSpeed.Normal;
        float generationSeconds;
        GUIStyle hudStyle;

        public GameSimulation Simulation => simulation;

        void Awake()
        {
            // Mgła na horyzoncie: daleka okolica za mapą płynnie w niej znika.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.74f, 0.80f, 0.86f);
            RenderSettings.fogStartDistance = 2500f;
            RenderSettings.fogEndDistance = 7500f;
            var cam = cameraController.GetComponent<Camera>();
            cam.farClipPlane = 9000f;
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
            mapView = new MapView(map, transform, treeMaterial, waterMaterial);

            var start = map.StartPosition;
            cameraController.Setup(MapData.SizeMeters, map.HeightAt,
                new Vector3(start.X, map.HeightAt(start.X, start.Y), start.Y));
        }

        void Update()
        {
            HandleKeys();
            simulation.Advance(Time.unscaledDeltaTime);
            mapView.DrawTrees();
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

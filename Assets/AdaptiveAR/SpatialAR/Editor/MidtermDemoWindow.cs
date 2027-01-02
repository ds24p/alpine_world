using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using AdaptiveAR.Spatial;

namespace AdaptiveAR.SpatialEditor
{
    [InitializeOnLoad]
    public sealed class MidtermDemoWindow : EditorWindow
    {
        public const string AssetPath = "Assets/HDRPStudy/MidtermDemoScenario.asset";
        const string PendingKey = "MidtermDemo.Pending", ReenterKey = "MidtermDemo.Reenter";
        static double prepareAt;
        static bool SafeProject => AssetDatabase.AssetPathToGUID(AssetPath) == "45ee52d04b49de847b08bd327bae256c";

        static MidtermDemoWindow()
        {
            if (!SafeProject) return;
            EditorApplication.playModeStateChanged += StateChanged;
            EditorApplication.update += Tick;
        }

        [MenuItem("Adaptive AR/Midterm Demo/Open controls")]
        public static void Open()
        {
            if (!SafeProject) return;
            var window = GetWindow<MidtermDemoWindow>("Midterm Demo");
            window.minSize = new Vector2(420, 350);
            window.Show();
        }

        void OnGUI()
        {
            GUILayout.Label("December 8 · Midterm demo", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Automatic follows context. Adaptive allows corrections and learns from them. The check-in asks for perceived fatigue.", MessageType.Info);
            var scenario = AssetDatabase.LoadAssetAtPath<MidtermDemoScenario>(AssetPath);
            EditorGUILayout.ObjectField("Scenario", scenario, typeof(MidtermDemoScenario), false);
            var nav = UnityEngine.Object.FindFirstObjectByType<DestinationNavigation>();
            var router = nav ? nav.Router : null;
            string DisplayName(string id, string fallback) =>
                router != null && router.nodes.TryGetValue(id, out var node) ? node.name : fallback;
            int selected = SessionState.GetString("MidtermDemo.Destination", "hut-d") == "hut-d" ? 0 : 1;
            int next = EditorGUILayout.Popup("Destination", selected, new[] {
                DisplayName("hut-d", "Short destination") + " · validated 128 m demo",
                DisplayName("view-10", "Viewpoint") + " · optional longer destination" });
            if (next != selected) SessionState.SetString("MidtermDemo.Destination", next == 0 ? "hut-d" : "view-10");
            GUILayout.Label("Destination selection applies on restart.", EditorStyles.miniLabel);
            if (scenario) GUILayout.Label("Start near " + DisplayName(scenario.junctionId, "a trail junction"));
            using (new EditorGUI.DisabledScope(!SafeProject || !scenario || EditorApplication.isCompiling))
            {
                if (GUILayout.Button("Start / restart demo · F8", GUILayout.Height(32))) Restart();
            }
            if (EditorApplication.isPlaying && nav)
            {
                var density = nav.GetComponent<InformationDensityController>();
                GUILayout.Label(density.mode + " · " + nav.ContextName);
                if (density.AllowsManualDensity)
                {
                    int current = density.AppliedDensity;
                    int nextLevel = EditorGUILayout.IntSlider("Information density", current, 1, 5);
                    if (nextLevel != current) SetLevel(DensityCategory.Trail, nextLevel);
                }
            }
            if (GUILayout.Button("Show Game View · maximize")) ShowGameView();
            GUILayout.Label("WASD · Move the crosshair with the mouse; move it toward an edge to turn\nAdaptive only: point + scroll, or hold Z or X while scrolling\nE details · H weather · Esc closes details/releases cursor\nClick Game View before walking. F8 starts a fresh demo session.", EditorStyles.wordWrappedLabel);
            GUILayout.Label("Developer-only controls. Existing navigation, movement and event logging are used.", EditorStyles.miniLabel);
        }

        public static void SetLevel(DensityCategory category, int level)
        {
            var nav = UnityEngine.Object.FindFirstObjectByType<DestinationNavigation>();
            if (!EditorApplication.isPlaying || !nav) return;
            var density = nav.GetComponent<InformationDensityController>();
            if (!density.AllowsManualDensity) return;
            nav.log.DeveloperEventScope = true;
            density.SetDeveloperLevel(level);
            nav.log.Record("MIDTERM_DEMO_DENSITY", "Explicit presenter control · Information density " + level);
        }

        [MenuItem("Adaptive AR/Midterm Demo/Start or restart _F8")]
        public static void Restart()
        {
            if (!SafeProject || EditorApplication.isCompiling || SessionState.GetBool(ReenterKey, false) ||
                EditorApplication.isPlaying != EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scenario = AssetDatabase.LoadAssetAtPath<MidtermDemoScenario>(AssetPath);
            if (!scenario || UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != scenario.scenePath)
            {
                Debug.LogWarning("Open the saved AlpineHikingWorld scene in Experiment before starting Midterm Demo.");
                return;
            }
            SessionState.SetBool(PendingKey, true);
            if (EditorApplication.isPlaying)
            {
                SessionState.SetBool(ReenterKey, true);
                EditorApplication.isPlaying = false;
            }
            else EditorApplication.isPlaying = true;
        }

        static void StateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                prepareAt = 0;
                if (!SessionState.GetBool(ReenterKey, false)) SessionState.EraseBool(PendingKey);
            }
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                SessionState.EraseBool(ReenterKey);
                if (!SessionState.GetBool(PendingKey, false)) return;
                prepareAt = EditorApplication.timeSinceStartup + 1;
            }
        }

        static void Tick()
        {
            // The edit-mode notification can arrive before Unity will accept a new play request.
            if (SessionState.GetBool(ReenterKey, false) && !EditorApplication.isPlaying &&
                !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating)
            {
                EditorApplication.EnterPlaymode();
                return;
            }

            if (prepareAt <= 0 || !EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.timeSinceStartup < prepareAt) return;
            prepareAt = 0;
            SessionState.EraseBool(PendingKey);
            try { Prepare(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        static void Prepare()
        {
            var scenario = AssetDatabase.LoadAssetAtPath<MidtermDemoScenario>(AssetPath);
            var nav = UnityEngine.Object.FindFirstObjectByType<DestinationNavigation>();
            nav.log.DeveloperEventScope = true;
            nav.destinationId = SessionState.GetString("MidtermDemo.Destination", scenario.destinationId);
            nav.context.preferredJunctionId = scenario.junctionId;
            nav.context.preferredIncomingEdgeId = scenario.incomingEdgeId;
            nav.context.restrictToPreferredJunction = true;
            var density = nav.GetComponent<InformationDensityController>();
            density.mode = HikingExperimentMode.Automatic;
            density.SetDeveloperLevel(scenario.initialDensity);
            nav.motor.GetComponent<TrailMovementConstraint>().constraintEnabled = true;
            var edge = nav.Router.edges[scenario.incomingEdgeId];
            float arc = edge.to == scenario.junctionId ? edge.Length - scenario.startDistanceFromJunction : scenario.startDistanceFromJunction;
            HikingScenarioTester.Place(nav, edge, arc);
            HikingScenarioTester.Aim(nav, scenario.startLookTarget);
            var treatment = nav.gameObject.AddComponent<MidtermDemoPresentation>();
            treatment.information = density.presentation;
            treatment.AddExistingRock();
            nav.ResetForDeveloper();
            // Keep the configured starting density without carrying a developer hold into the hike.
            density.ResumeDeveloperPolicy();
            // The initial questionnaire may already have rendered before this explicit demo setup.
            // Refresh its existing modal transition so it describes Manual mode and clears old ratings.
            var ui = nav.GetComponent<HikingScenarioInterface>();
            typeof(HikingScenarioInterface).GetField("lastModal", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(ui, false);
            nav.log.Record("MIDTERM_DEMO_DESTINATION_SELECTED", nav.destinationId);
            nav.log.Record("MIDTERM_DEMO_RESET", "Fixed pose; existing routes; manual density; developer-only corridor filter");
            foreach (var tester in Resources.FindObjectsOfTypeAll<HikingScenarioTester>()) tester.Close();
            foreach (var controls in Resources.FindObjectsOfTypeAll<MidtermDemoWindow>()) controls.Close();
            EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor")).Focus();
            MidtermDemoPresentation.WriteDiagnostic("Prepared.txt", "Position=" + nav.motor.transform.position + "\nCamera=" + Camera.main.transform.rotation + "\nDestination=" + nav.destinationId + "\nMode=" + density.mode + " Environment L" + density.Applied.environment + " · Trail L" + density.Applied.trail);
        }

        static void ShowGameView()
        {
            EditorApplication.delayCall += () => {
            foreach (var tester in Resources.FindObjectsOfTypeAll<HikingScenarioTester>()) tester.Close();
            foreach (var controls in Resources.FindObjectsOfTypeAll<MidtermDemoWindow>()) controls.Close();
            var game = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            game.maximized = true;
            object zoom = game.GetType().GetField("m_ZoomArea", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(game);
            var scale = zoom?.GetType().GetProperty("scale", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (scale?.CanWrite == true && scale.PropertyType == typeof(Vector2)) scale.SetValue(zoom, Vector2.one);
            game.Focus();
            };
        }
    }
}

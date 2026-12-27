using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using AdaptiveAR.Spatial;
using UnityEngine;
using AdaptiveAR.SpatialValidation;
namespace AdaptiveAR.SpatialEditor
{
    [InitializeOnLoad]public static class AdaptiveHikingValidation
    {
        const string ContextCheckKey = "RunAdaptiveContextChecks";
        const string Phase2CheckKey = "RunIndependentDensityChecks";
        const string Phase3CheckKey = "RunRuleBasedDensityChecks";
        const string Phase4ABCheckKey = "RunPreferenceLearningChecks";
        const string Phase4CCheckKey = "RunDensityOptimizationChecks";
        const string Phase4DCheckKey = "RunPersonalizedApplicationChecks";
        static double contextCheckDeadline;

        [MenuItem("Adaptive AR/Run Context Checks")]
        public static void RunContextChecks() => StartContextChecks(false);

        [MenuItem("Adaptive AR/Run Phase 2 Checks")]
        public static void RunPhase2Checks() => StartContextChecks(true);

        [MenuItem("Adaptive AR/Run Phase 3 Checks")]
        public static void RunPhase3Checks() => StartContextChecks(false, true);

        [MenuItem("Adaptive AR/Run Phase 4A–B Checks")]
        public static void RunPhase4ABChecks() => StartContextChecks(false, false, true);

        [MenuItem("Adaptive AR/Run Phase 4C Checks")]
        public static void RunPhase4CChecks() => StartContextChecks(false, false, false, true);

        [MenuItem("Adaptive AR/Run Phase 4D Checks")]
        public static void RunPhase4DChecks() => StartContextChecks(false, false, false, false, true);

        static void StartContextChecks(bool phase2, bool phase3 = false, bool phase4AB = false, bool phase4C = false, bool phase4D = false)
        {
            if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Exit Play first");
            string root = File.ReadAllText("Assets/Alpine/PhaseB/Latest.txt").Trim();
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (active.path != root + "/AlpineHikingWorld.unity" || active.isDirty)
                throw new System.InvalidOperationException("Run the context checks with the saved AlpineHikingWorld scene already active.");
            SessionState.SetBool(Phase2CheckKey, phase2);
            SessionState.SetBool(Phase3CheckKey, phase3);
            SessionState.SetBool(Phase4ABCheckKey, phase4AB);
            SessionState.SetBool(Phase4CCheckKey, phase4C);
            SessionState.SetBool(Phase4DCheckKey, phase4D);
            SessionState.SetBool(ContextCheckKey, true);
            EditorApplication.isPlaying = true;
        }

        static AdaptiveHikingValidation(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=ContextCheckStateChanged;EditorApplication.update+=PollContextChecks;}
        [MenuItem("Adaptive AR/Milestone 2B/Run Scenario Checks")]
        public static void Start(){if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Exit Play first");SessionState.SetBool("Run2BChecks",true);EditorApplication.isPlaying=true;}
        static void Changed(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("Run2BChecks",false)){var p=new GameObject("Temporary Milestone2B validation").AddComponent<AdaptiveHikingProbe>();p.folder=AdaptiveHikingEditor.Root;}if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("Verify2BEnd",false)){SessionState.SetBool("Verify2BEnd",false);string root=AdaptiveHikingEditor.Root;string path=File.ReadAllText(root+"SessionLogPath.txt");File.Copy(path,root+"ValidationSession.jsonl",true);File.WriteAllText(root+"SessionEndValidation.txt",File.ReadAllText(path).Contains("SESSION_END")?"PASS SESSION_END recorded after exiting Play Mode":"FAIL SESSION_END missing");}}
        static void ContextCheckStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(ContextCheckKey, false)) return;
            contextCheckDeadline = EditorApplication.timeSinceStartup + 90;
            if (!Application.isBatchMode) EditorApplication.ExecuteMenuItem("Window/General/Game");
            var nav = Object.FindFirstObjectByType<DestinationNavigation>();
            nav.log.loggingEnabled = false;
            var probe = new GameObject("Adaptive context verification").AddComponent<AdaptiveHikingProbe>();
            probe.contextChecksOnly = true;
            probe.independentDensityChecks = SessionState.GetBool(Phase2CheckKey, false);
            probe.ruleBasedDensityChecks = SessionState.GetBool(Phase3CheckKey, false);
            probe.preferenceLearningChecks = SessionState.GetBool(Phase4ABCheckKey, false);
            probe.optimizationChecks = SessionState.GetBool(Phase4CCheckKey, false);
            probe.personalizedApplicationChecks = SessionState.GetBool(Phase4DCheckKey, false);
        }

        static void PollContextChecks()
        {
            if (!EditorApplication.isPlaying || !SessionState.GetBool(ContextCheckKey, false)) return;
            var probe = Object.FindFirstObjectByType<AdaptiveHikingProbe>();
            if ((!probe || !probe.finished) && EditorApplication.timeSinceStartup < contextCheckDeadline) return;
            bool passed = probe && probe.finished && probe.FailureCount == 0;
            string suite = SessionState.GetBool(Phase4DCheckKey, false) ? "Phase 4D application checks" :
                SessionState.GetBool(Phase4CCheckKey, false) ? "Phase 4C optimization checks" :
                SessionState.GetBool(Phase4ABCheckKey, false) ? "Phase 4A–B preference checks" :
                SessionState.GetBool(Phase3CheckKey, false) ? "Phase 3 rule-based checks" :
                SessionState.GetBool(Phase2CheckKey, false) ? "Phase 2 density checks" : "Adaptive context checks";
            SessionState.SetBool(Phase3CheckKey, false);
            SessionState.SetBool(Phase4ABCheckKey, false);
            SessionState.SetBool(Phase4CCheckKey, false);
            SessionState.SetBool(Phase4DCheckKey, false);
            Debug.Log(suite + (passed ? " passed" : " failed or timed out"));
            SessionState.SetBool(Phase2CheckKey, false);
            SessionState.SetBool(ContextCheckKey, false);
            if (Application.isBatchMode || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-adaptiveContextVerification") >= 0)
                EditorApplication.Exit(passed ? 0 : 1);
            else EditorApplication.isPlaying = false;
        }

        static void Poll(){if(!EditorApplication.isPlaying||!SessionState.GetBool("Run2BChecks",false))return;var p=Object.FindFirstObjectByType<AdaptiveHikingProbe>();if(!p||!p.finished)return;SessionState.SetBool("Run2BChecks",false);SessionState.SetBool("Verify2BEnd",true);EditorApplication.isPlaying=false;}
    }
}

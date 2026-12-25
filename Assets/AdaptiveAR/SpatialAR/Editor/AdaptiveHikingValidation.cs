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
        static double contextCheckDeadline;

        [MenuItem("Adaptive AR/Run Context Checks")]
        public static void RunContextChecks() => StartContextChecks(false);

        [MenuItem("Adaptive AR/Run Phase 2 Checks")]
        public static void RunPhase2Checks() => StartContextChecks(true);

        static void StartContextChecks(bool phase2)
        {
            if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Exit Play first");
            string root = File.ReadAllText("Assets/Alpine/PhaseB/Latest.txt").Trim();
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (active.path != root + "/AlpineHikingWorld.unity" || active.isDirty)
                throw new System.InvalidOperationException("Run the context checks with the saved AlpineHikingWorld scene already active.");
            SessionState.SetBool(Phase2CheckKey, phase2);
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
        }

        static void PollContextChecks()
        {
            if (!EditorApplication.isPlaying || !SessionState.GetBool(ContextCheckKey, false)) return;
            var probe = Object.FindFirstObjectByType<AdaptiveHikingProbe>();
            if ((!probe || !probe.finished) && EditorApplication.timeSinceStartup < contextCheckDeadline) return;
            bool passed = probe && probe.finished && probe.FailureCount == 0;
            string suite = SessionState.GetBool(Phase2CheckKey, false) ? "Phase 2 density checks" : "Adaptive context checks";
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

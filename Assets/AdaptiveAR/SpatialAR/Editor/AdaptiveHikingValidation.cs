using System.IO;
using UnityEditor;
using UnityEngine;
using AdaptiveAR.SpatialValidation;
namespace AdaptiveAR.SpatialEditor
{
    [InitializeOnLoad]public static class AdaptiveHikingValidation
    {
        static AdaptiveHikingValidation(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Poll;}
        [MenuItem("Adaptive AR/Milestone 2B/Run Scenario Checks")]
        public static void Start(){if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Exit Play first");SessionState.SetBool("Run2BChecks",true);EditorApplication.isPlaying=true;}
        static void Changed(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("Run2BChecks",false)){var p=new GameObject("Temporary Milestone2B validation").AddComponent<AdaptiveHikingProbe>();p.folder=AdaptiveHikingEditor.Root;}if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("Verify2BEnd",false)){SessionState.SetBool("Verify2BEnd",false);string root=AdaptiveHikingEditor.Root;string path=File.ReadAllText(root+"SessionLogPath.txt");File.Copy(path,root+"ValidationSession.jsonl",true);File.WriteAllText(root+"SessionEndValidation.txt",File.ReadAllText(path).Contains("SESSION_END")?"PASS SESSION_END recorded after exiting Play Mode":"FAIL SESSION_END missing");}}
        static void Poll(){if(!EditorApplication.isPlaying||!SessionState.GetBool("Run2BChecks",false))return;var p=Object.FindFirstObjectByType<AdaptiveHikingProbe>();if(!p||!p.finished)return;SessionState.SetBool("Run2BChecks",false);SessionState.SetBool("Verify2BEnd",true);EditorApplication.isPlaying=false;}
    }
}

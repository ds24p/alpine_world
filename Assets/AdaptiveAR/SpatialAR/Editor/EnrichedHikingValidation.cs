using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace AdaptiveAR.SpatialEditor
{
    [InitializeOnLoad]public static class EnrichedHikingValidation
    {
        static EnrichedHikingValidation(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Poll;}
        [MenuItem("Adaptive AR/Milestone 2D/Run Enrichment Checks")]
        public static void Start(){if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play first");EditorApplication.ExecuteMenuItem("Window/General/Game");SessionState.SetBool("Run2DChecks",true);EditorApplication.isPlaying=true;}
        static void Changed(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("Run2DChecks",false))new GameObject("Temporary enrichment checks").AddComponent<EnrichedHikingProbe>();if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("Verify2DEnd",false)){SessionState.SetBool("Verify2DEnd",false);string root=EnrichedHikingEditor.Root;string path=File.ReadAllText(root+"SessionPath.txt");File.Copy(path,root+"ValidationSession.jsonl",true);File.WriteAllText(root+"SessionEnd.txt",File.ReadAllText(path).Contains("SESSION_END")?"PASS Session end logged":"FAIL Missing end");}}
        static void Poll(){if(!EditorApplication.isPlaying||!SessionState.GetBool("Run2DChecks",false))return;var p=UnityEngine.Object.FindFirstObjectByType<EnrichedHikingProbe>();if(!p||!p.finished)return;SessionState.SetBool("Run2DChecks",false);SessionState.SetBool("Verify2DEnd",true);EditorApplication.isPlaying=false;}
    }
}

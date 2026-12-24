using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace AdaptiveAR.SpatialEditor
{
    [InitializeOnLoad]public static class ImmersiveHikingValidation
    {
        static ImmersiveHikingValidation(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Poll;}
        [MenuItem("Adaptive AR/Milestone 2C/Run Immersive Checks")]
        public static void Start(){if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play first");EditorApplication.ExecuteMenuItem("Window/General/Game");SessionState.SetBool("Run2CChecks",true);EditorApplication.isPlaying=true;}
        static void Changed(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("Run2CChecks",false))new GameObject("Temporary immersive checks").AddComponent<ImmersiveHikingProbe>();if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("Verify2CEnd",false)){SessionState.SetBool("Verify2CEnd",false);string root=ImmersiveHikingEditor.Root;string path=File.ReadAllText(root+"SessionPath.txt");File.Copy(path,root+"ValidationSession.jsonl",true);File.WriteAllText(root+"SessionEnd.txt",File.ReadAllText(path).Contains("SESSION_END")?"PASS Session end logged":"FAIL Missing session end");}}
        static void Poll(){if(!EditorApplication.isPlaying||!SessionState.GetBool("Run2CChecks",false))return;var probe=UnityEngine.Object.FindFirstObjectByType<ImmersiveHikingProbe>();if(!probe||!probe.finished)return;SessionState.SetBool("Run2CChecks",false);SessionState.SetBool("Verify2CEnd",true);EditorApplication.isPlaying=false;}
    }
}

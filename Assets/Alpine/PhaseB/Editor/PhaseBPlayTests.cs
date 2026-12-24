using UnityEditor;
using UnityEngine;
using System.IO;
using UnityEngine.SceneManagement;
namespace Alpine.PhaseB.Editor
{
    [InitializeOnLoad] public static class PhaseBPlayTests
    {
        static PhaseBPlayTests(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Poll;}
        public static void Start(){SessionState.SetString("PhaseBProbe",Path.GetDirectoryName(SceneManager.GetActiveScene().path)+"/RuntimeValidation.txt");EditorApplication.isPlaying=true;}
        static void Changed(PlayModeStateChange state){if(state!=PlayModeStateChange.EnteredPlayMode)return;string path=SessionState.GetString("PhaseBProbe","");if(path.Length==0)return;var probe=new GameObject("Temporary explicit runtime validation").AddComponent<HikingRuntimeProbe>();probe.reportPath=path;}
        static void Poll(){if(!EditorApplication.isPlaying)return;var probe=Object.FindFirstObjectByType<HikingRuntimeProbe>();if(!probe||!probe.finished)return;SessionState.SetString("PhaseBProbe","");EditorApplication.isPlaying=false;PhaseBJobs.Status("Runtime validation complete");}
    }
}

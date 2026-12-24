using System.IO;
using AdaptiveAR.SpatialValidation;
using UnityEditor;
using UnityEngine;
namespace AdaptiveAR.SpatialEditor
{
    [InitializeOnLoad]public static class SpatialARValidation
    {
        static SpatialARValidation(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Poll;}
        [MenuItem("Adaptive AR/Milestone 2A/Run Junction And Interaction Checks")]
        public static void Start(){if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Exit Play mode first.");SessionState.SetString("SpatialARTestPlan",File.ReadAllText(SpatialAREditor.Root+"Integration.json"));EditorApplication.isPlaying=true;}
        static void Changed(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredPlayMode){string json=SessionState.GetString("SpatialARTestPlan","");if(json.Length==0)return;var probe=new GameObject("Temporary spatial AR verification").AddComponent<SpatialARProbe>();probe.plan=JsonUtility.FromJson<SpatialCheckPlan>(json);probe.folder=SpatialAREditor.Root.TrimEnd('/');}
            if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("SpatialARVerifyAfter",false)){SessionState.SetBool("SpatialARVerifyAfter",false);EditorApplication.delayCall+=SpatialAREditor.Verify;}
        }
        static void Poll(){if(!EditorApplication.isPlaying)return;var probe=Object.FindFirstObjectByType<SpatialARProbe>();if(!probe||!probe.finished)return;SessionState.SetString("SpatialARTestPlan","");SessionState.SetBool("SpatialARVerifyAfter",true);EditorApplication.isPlaying=false;}
    }
}

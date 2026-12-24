using System.IO;
using AdaptiveAR.SpatialValidation;
using UnityEditor;
using UnityEngine;
namespace AdaptiveAR.SpatialEditor
{
    [InitializeOnLoad]public static class ImmersiveRefinementValidation
    {
        static ImmersiveRefinementValidation(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Poll;}
        [MenuItem("Adaptive AR/Milestone 2A.1/Run Projection And Interaction Checks")]
        public static void Start(){if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Exit Play mode first.");SessionState.SetString("ImmersiveRefinementPlan",File.ReadAllText(SpatialAREditor.Root+"Integration.json"));EditorApplication.isPlaying=true;}
        static void Changed(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredPlayMode){string json=SessionState.GetString("ImmersiveRefinementPlan","");if(json.Length==0)return;var probe=new GameObject("Temporary immersive refinement checks").AddComponent<ImmersiveRefinementProbe>();probe.plan=JsonUtility.FromJson<SpatialCheckPlan>(json);probe.folder=ImmersiveRefinementEditor.Root.TrimEnd('/');}
            if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("ImmersiveRefinementVerify",false)){SessionState.SetBool("ImmersiveRefinementVerify",false);EditorApplication.delayCall+=SpatialAREditor.Verify;}
        }
        static void Poll(){if(!EditorApplication.isPlaying)return;var probe=Object.FindFirstObjectByType<ImmersiveRefinementProbe>();if(!probe||!probe.finished)return;SessionState.SetString("ImmersiveRefinementPlan","");SessionState.SetBool("ImmersiveRefinementVerify",true);EditorApplication.isPlaying=false;}
    }
}

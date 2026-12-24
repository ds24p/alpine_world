using System;
using System.IO;
using System.Linq;
using AdaptiveAR.Spatial;
using AdaptiveAR.Exploration;
using AdaptiveAR.AlpineAdapter;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace AdaptiveAR.SpatialEditor
{
    [InitializeOnLoad]public static class EnrichedHikingEditor
    {
        public const string Root="Assets/AdaptiveAR/SpatialAR/Reports/Milestone2D/";
        static double next;
        static EnrichedHikingEditor(){EditorApplication.update+=Poll;}
        static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlaying||EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+1;if(!File.Exists(Root+"Enable.flag"))return;string file=Root+"Request.txt";if(!File.Exists(file))return;string request=File.ReadAllText(file).Trim();if(SessionState.GetString("Enriched2DJob","")==request)return;SessionState.SetString("Enriched2DJob",request);try{if(request.StartsWith("integrate"))Integrate();else if(request.StartsWith("test"))EnrichedHikingValidation.Start();else if(request.StartsWith("save"))EditorSceneManager.SaveScene(SceneManager.GetActiveScene());File.WriteAllText(Root+"Status.txt","DONE "+request);}catch(Exception e){File.WriteAllText(Root+"Failure.txt",e.ToString());Debug.LogException(e);}}
        [MenuItem("Adaptive AR/Milestone 2D/Integrate Immersive Experience")]
        public static void Integrate()
        {
            var scene=SceneManager.GetActiveScene();if(!scene.path.EndsWith("Full-20261203-133013/AlpineHikingWorld.unity"))throw new InvalidOperationException("Open specified existing scene");string backup="Assets/AdaptiveAR/Backups/AlpineHikingWorld-Before2D.unity";if(!File.Exists(backup))AssetDatabase.CopyAsset(scene.path,backup);
            var nav=UnityEngine.Object.FindFirstObjectByType<DestinationNavigation>();var root=nav.gameObject;var information=root.GetComponent<UnifiedInformationPresenter>();var target=root.GetComponent<EnvironmentalGazeTargeting>()??root.AddComponent<EnvironmentalGazeTargeting>();target.information=information;target.navigation=nav;target.details=nav.details;target.routes=root.GetComponent<HeadDirectedTargeting>();root.GetComponent<ARInputRouter>().environment=target;
            File.WriteAllText(Root+"Audit.txt","Tester exists in Development/HikingScenarioTester.cs as an editor-only floating EditorWindow. Menu registration retained; visibility/discoverability improved with Window menu alias, focus, larger minimum size and Play-state instructions.\nRemoved repeated simulation qualifiers from ambient strings; disclosure and provenance retained.\nReused existing landmarks, weather configuration, graph and constraint hook. No world regeneration.");
            foreach(var c in root.GetComponents<Component>())EditorUtility.SetDirty(c);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        }
    }
}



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
    [InitializeOnLoad]public static class ImmersiveHikingEditor
    {
        public const string Root="Assets/AdaptiveAR/SpatialAR/Reports/Milestone2C/";
        static double next;
        static ImmersiveHikingEditor(){EditorApplication.update+=Poll;}
        static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlaying||EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+1;if(!File.Exists(Root+"Enable.flag"))return;string file=Root+"Request.txt";if(!File.Exists(file))return;string request=File.ReadAllText(file).Trim();if(SessionState.GetString("Immersive2CJob","")==request)return;SessionState.SetString("Immersive2CJob",request);try{if(request.StartsWith("integrate"))Integrate();else if(request.StartsWith("test"))ImmersiveHikingValidation.Start();else if(request.StartsWith("save"))EditorSceneManager.SaveScene(SceneManager.GetActiveScene());File.WriteAllText(Root+"Status.txt","DONE "+request);}catch(Exception e){File.WriteAllText(Root+"Failure.txt",e.ToString());Debug.LogException(e);}}
        [MenuItem("Adaptive AR/Milestone 2C/Integrate Immersive Experience")]
        public static void Integrate()
        {
            var scene=SceneManager.GetActiveScene();if(!scene.path.EndsWith("Full-20261203-133013/AlpineHikingWorld.unity"))throw new InvalidOperationException("Open specified existing scene");string backup="Assets/AdaptiveAR/Backups/AlpineHikingWorld-Before2C.unity";if(!File.Exists(backup))AssetDatabase.CopyAsset(scene.path,backup);
            var nav=UnityEngine.Object.FindFirstObjectByType<DestinationNavigation>();var root=nav.gameObject;var source=(AlpineRoutingAdapter)nav.source;
            var constraint=nav.motor.GetComponent<TrailMovementConstraint>()??nav.motor.gameObject.AddComponent<TrailMovementConstraint>();constraint.source=source;nav.motor.horizontalMovementConstraint=constraint;
            var env=root.GetComponent<AlpineEnvironmentInformationSource>()??root.AddComponent<AlpineEnvironmentInformationSource>();env.world=source.network.world;env.Refresh();
            var authored=root.GetComponent<AuthoredNatureLandmarks>()??root.AddComponent<AuthoredNatureLandmarks>();
            var view=root.GetComponent<UnifiedInformationPresenter>()??root.AddComponent<UnifiedInformationPresenter>();view.navigation=nav;view.density=root.GetComponent<InformationDensityController>();view.routes=root.GetComponent<SpatialAnnotationPresenter>();view.viewer=Camera.main;view.sources=new EnvironmentInformationSource[]{env,authored};view.density.presentation=view;
            string path="Assets/AdaptiveAR/SpatialAR/Visuals/WeatherStudyScenario.asset";var weather=AssetDatabase.LoadAssetAtPath<WeatherScenarioData>(path);if(!weather){weather=ScriptableObject.CreateInstance<WeatherScenarioData>();AssetDatabase.CreateAsset(weather,path);}view.weather=weather;
            File.WriteAllText(Root+"Audit.txt","Existing landmarks: "+env.Landmarks.Count+"; peaks "+env.Landmarks.Count(l=>l.informationCategory==InformationCategory.Peak)+"; natural features "+env.Landmarks.Count(l=>l.informationCategory==InformationCategory.Nature)+"\nElevations are actual terrain heights relative to simulation origin, displayed as sim. height; no sea-level claim.\nWeather: explicit simulated study asset, clear 12C, wind 8km/h, visibility 12km; values remain fixed within session.\nTrail widths copied from completed WalkingSegment metadata. Incomplete segments remain excluded. Capsule radius subtracted.\nSource walking width min/max: "+source.Edges.Where(e=>e.usable).Min(e=>e.walkingWidth)+" / "+source.Edges.Where(e=>e.usable).Max(e=>e.walkingWidth));
            foreach(var c in root.GetComponents<Component>())EditorUtility.SetDirty(c);EditorUtility.SetDirty(constraint);EditorUtility.SetDirty(nav.motor);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        }
    }
}

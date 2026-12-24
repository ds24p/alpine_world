using System;
using System.IO;
using System.Linq;
using AdaptiveAR.Exploration;
using AdaptiveAR.AlpineAdapter;
using AdaptiveAR.Spatial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace AdaptiveAR.SpatialEditor
{
    [InitializeOnLoad]public static class ImmersiveRefinementEditor
    {
        public const string Root="Assets/AdaptiveAR/SpatialAR/Reports/Refinement/";
        public const string Version="R2";
        static double next;
        static ImmersiveRefinementEditor(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlaying||EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+1;
            if(File.Exists(Root+"Prepare.flag")){try{Prepare();File.Delete(Root+"Prepare.flag");}catch(Exception e){File.WriteAllText(Root+"Failure.txt",e.ToString());File.Delete(Root+"Prepare.flag");Debug.LogException(e);}return;}
            if(!File.Exists(Root+"Enable.flag")||!File.Exists(Root+"Request.txt"))return;string request=File.ReadAllText(Root+"Request.txt").Trim();var p=request.Split('|');if(p.Length<2||p[1]!=Version||SessionState.GetString("RefinementJob","")==request)return;SessionState.SetString("RefinementJob",request);
            try{switch(p[0]){case "configure":Configure();break;case "test":ImmersiveRefinementValidation.Start();break;case "finalize":EditorSceneManager.SaveScene(SceneManager.GetActiveScene());VerifyCurrent();break;default:throw new InvalidOperationException("Unknown refinement action");}File.WriteAllText(Root+"Status.txt","DONE "+request);}catch(Exception e){File.WriteAllText(Root+"Failure.txt",e.ToString());Debug.LogException(e);}
        }
        [MenuItem("Adaptive AR/Milestone 2A.1/Back Up And Inspect")]
        public static void Prepare()
        {
            var scene=SceneManager.GetActiveScene();if(!scene.path.EndsWith("Full-20261203-133013/AlpineHikingWorld.unity"))throw new InvalidOperationException("Open the specified Alpine scene first.");
            string backup="Assets/AdaptiveAR/Backups/AlpineHikingWorld-Before2A1-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".unity";EditorSceneManager.SaveScene(scene,backup,true);File.WriteAllText(Root+"SceneBackup.txt",backup);
            var adapter=UnityEngine.Object.FindFirstObjectByType<AlpineJunctionAdapter>();adapter.RefreshReadOnlySnapshot();var detector=UnityEngine.Object.FindFirstObjectByType<JunctionContextDetector>();var motor=UnityEngine.Object.FindFirstObjectByType<HikingFirstPersonController>();
            var lines=new System.Collections.Generic.List<string>{"Scene: "+scene.path,"Backup: "+backup,"Walking speed: "+motor.walkingSpeed,"Configured junction: "+detector.preferredJunctionId,"Incoming edge: "+detector.preferredIncomingEdgeId,"Source graph and network references valid: "+(adapter.graph&&adapter.network)};
            foreach(var junction in adapter.Junctions.Where(j=>j.id==detector.preferredJunctionId))foreach(var b in junction.branches)lines.Add((b.edgeId==detector.preferredIncomingEdgeId?"INCOMING ":"OUTGOING ")+b.edgeId+" | name="+b.title+" | destination="+b.destinationId+" | sign metrics="+b.hasDestinationMetrics+" | "+b.provenance);
            lines.Add("Sizing diagnosis: radial distance is used where projected depth/quad bounds are required; smoothing allows transient clamp violations on approach/resolution changes. Detail card is parented to Camera and remains head-locked.");File.WriteAllText(Root+"Inspection.txt",string.Join("\n",lines));
        }
        [MenuItem("Adaptive AR/Milestone 2A.1/Apply Refined Visual Configuration")]
        public static void Configure()
        {
            if(!File.Exists(Root+"SceneBackup.txt"))throw new InvalidOperationException("Create the pre-refinement backup first.");
            var motor=UnityEngine.Object.FindFirstObjectByType<HikingFirstPersonController>();float speed=motor.walkingSpeed;
            var view=UnityEngine.Object.FindFirstObjectByType<SpatialAnnotationPresenter>();view.opacity=.24f;view.minimumPixelWidth=90;view.maximumPixelWidth=190;view.maximumPixelHeight=54;view.targetTextPixels=16;view.maximumViewportWidthFraction=.24f;view.maximumLayoutLift=.65f;
            var card=UnityEngine.Object.FindFirstObjectByType<RouteDetailCard>();card.opacity=.28f;card.cameraOffset=new Vector3(.3f,-.1f,1.8f);card.widthMetres=.6f;card.desiredPixelWidth=280;card.maximumViewportWidthFraction=.34f;card.maximumViewportHeightFraction=.28f;card.maximumWorldWidth=1.1f;
            var material=view.lineMaterial;if(material){material.SetColor("_BaseColor",new Color(.5f,.86f,.81f,.72f));EditorUtility.SetDirty(material);}
            var adapter=UnityEngine.Object.FindFirstObjectByType<AlpineJunctionAdapter>();adapter.RefreshReadOnlySnapshot();var detector=UnityEngine.Object.FindFirstObjectByType<JunctionContextDetector>();var junction=adapter.Junctions.Single(j=>j.id==detector.preferredJunctionId);
            File.WriteAllText(Root+"NamingAudit.txt",string.Join("\n",junction.branches.Select(b=>b.edgeId+" | "+b.title+" | "+b.metricScope+" | "+b.provenance)));
            if(motor.walkingSpeed!=speed||speed!=8)throw new InvalidOperationException("Walking speed changed.");EditorUtility.SetDirty(view);EditorUtility.SetDirty(card);EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();VerifyCurrent();
        }
        [Serializable]class Entry{public string path,hash;}[Serializable]class Baseline{public System.Collections.Generic.List<Entry> files;}
        public static void VerifyCurrent(){string path=Root+"PreservationBaseline-AfterBackup.json";if(!File.Exists(path))return;var b=JsonUtility.FromJson<Baseline>(File.ReadAllText(path));var changed=new System.Collections.Generic.List<string>();foreach(var e in b.files){using(var sha=System.Security.Cryptography.SHA256.Create())using(var stream=File.OpenRead(e.path))if(BitConverter.ToString(sha.ComputeHash(stream))!=e.hash)changed.Add(e.path);}File.WriteAllText(Root+"Preservation.txt","Current post-backup baseline files checked: "+b.files.Count+"\nChanged during visual refinement: "+changed.Count+"\n"+string.Join("\n",changed)+"\nWalking speed: "+UnityEngine.Object.FindFirstObjectByType<HikingFirstPersonController>().walkingSpeed);}
    }
}

using System;
using System.IO;
using System.Linq;
using AdaptiveAR.Spatial;
using UnityEditor;
using UnityEngine;
namespace AdaptiveAR.SpatialEditor
{
    [InitializeOnLoad]public static class DensityVisibilityCorrectionEditor
    {
        const string Control="Temp/Milestone2D1/";public const string Root="Assets/AdaptiveAR/SpatialAR/Reports/Milestone2D1/";static string last;static double next;
        static DensityVisibilityCorrectionEditor(){EditorApplication.update+=Poll;}
        static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists(Control+"Enable.flag"))return;
            if(EditorApplication.timeSinceStartup>next){next=EditorApplication.timeSinceStartup+.3;var n=UnityEngine.Object.FindFirstObjectByType<DestinationNavigation>();if(EditorApplication.isPlaying&&n&&n.log.SessionId!=null){var d=n.GetComponent<InformationDensityController>();var p=d.presentation;File.WriteAllText(Control+"State.json",JsonUtility.ToJson(new State{level=d.Level,mode=d.mode.ToString(),cursor=Cursor.lockState.ToString(),context=p.ContextNow(),path=n.log.FilePath,position=n.motor.transform.position,peaks=p.Exposures.Count(e=>e.category=="Peak"&&e.disposition=="Visible"),snapshot=p.CaptureSnapshot()},true));}}
            if(!File.Exists(Control+"Request.txt"))return;string cmd;try{cmd=File.ReadAllText(Control+"Request.txt").Trim();}catch(IOException){return;}if(string.IsNullOrEmpty(cmd)||cmd==last)return;last=cmd;
            try{var nav=UnityEngine.Object.FindFirstObjectByType<DestinationNavigation>();if(cmd.StartsWith("play")){EditorApplication.ExecuteMenuItem("Window/General/Game");EditorApplication.isPlaying=true;}
                else if(cmd.StartsWith("stop"))EditorApplication.isPlaying=false;
                else if(cmd.StartsWith("configure")){var density=nav.GetComponent<InformationDensityController>();density.gestureThreshold=.8f;EditorUtility.SetDirty(density);UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(nav.gameObject.scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(nav.gameObject.scene);}
                else if(cmd.StartsWith("manual")||cmd.StartsWith("correctable")||cmd.StartsWith("automatic")){if(!nav.Started)nav.SubmitRatings(3,2);nav.log.DeveloperEventScope=true;nav.GetComponent<InformationDensityController>().mode=cmd.StartsWith("manual")?HikingExperimentMode.Manual:cmd.StartsWith("correctable")?HikingExperimentMode.UserCorrectableAutomatic:HikingExperimentMode.Automatic;EditorApplication.ExecuteMenuItem("Window/General/Game");nav.motor.CaptureCursor();}
                else if(cmd.StartsWith("tester"))HikingScenarioTester.Open();
                else if(cmd.StartsWith("calm"))HikingScenarioTester.RunScenario("Calm walking",3);
                else if(cmd.StartsWith("export"))File.Copy(nav.log.FilePath,Root+cmd+".jsonl",true);
                else if(cmd.StartsWith("validate")){new GameObject("Temporary 2D1 validation").AddComponent<DensityVisibilityCorrectionProbe>();}
                File.WriteAllText(Control+"Status.txt","DONE "+cmd);
            }catch(Exception e){File.WriteAllText(Control+"Status.txt",e.ToString());}
        }
        [Serializable]class State{public int level,peaks;public string mode,cursor,context,path;public Vector3 position;public PresentedInformationSnapshot snapshot;}
    }
}


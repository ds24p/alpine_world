using System;
using System.IO;
using UnityEditor;
namespace Alpine.PhaseB.Editor
{
    // Explicit local build queue. Only these known authoring/test actions can be dispatched.
    // Disabled unless EnableJobs.flag exists; no runtime behavior or arbitrary-code execution.
    [InitializeOnLoad] public static class PhaseBJobs
    {
        const string Root="Assets/Alpine/PhaseB";
        static double next;static bool busy;
        static PhaseBJobs(){EditorApplication.update+=Poll;}
        public static void Status(string message){File.WriteAllText(Root+"/Status.txt",DateTime.UtcNow.ToString("O")+" "+message);UnityEngine.Debug.Log("[Phase B] "+message);}
        static void Poll()
        {
            if(busy||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
            next=EditorApplication.timeSinceStartup+1;if(!File.Exists(Root+"/EnableJobs.flag")||!File.Exists(Root+"/Request.txt"))return;
            string request=File.ReadAllText(Root+"/Request.txt").Trim();if(request==SessionState.GetString("AlpinePhaseBJob", ""))return;
            var parts=request.Split('|');if(parts.Length<2||parts[1]!=PhaseBBuilder.BuildVersion)return;
            SessionState.SetString("AlpinePhaseBJob",request);string command=parts[0];busy=true;
            try
            {
                Status("Starting "+command);
                switch(command)
                {
                    case "slice":PhaseBBuilder.Build(true);break;
                    case "full":PhaseBBuilder.Build(false);break;
                    case "capture":PhaseBCapture.Capture();break;
                    case "verify":PhaseBValidation.VerifyActive();break;
                    case "playtest":PhaseBPlayTests.Start();break;
                    case "repeat":PhaseBDeterminism.Verify();break;
                    default:throw new ArgumentException("Unknown Phase B action");
                }
                Status("DONE "+command);
            }
            catch(Exception e){File.WriteAllText(Root+"/Failure.txt",e.ToString());Status("FAILED "+command+": "+e.Message);UnityEngine.Debug.LogException(e);}
            finally{busy=false;}
        }
    }
}

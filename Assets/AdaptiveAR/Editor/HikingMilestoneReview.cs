using System;
using System.IO;
using System.Linq;
using System.Text;
using AdaptiveAR.Exploration;
using Alpine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AdaptiveAR.EditorTools
{
    public static class HikingMilestoneReview
    {
        const string Root="Assets/AdaptiveAR/Reports/";
        [MenuItem("Adaptive AR/Milestone 1/Save Review And Audit Trail Surfaces")]
        public static void Finish()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Finish review outside Play mode.");
            var motor=HikingMilestoneEditor.InScene<HikingFirstPersonController>().Single();
            var terrains=HikingMilestoneEditor.InScene<Terrain>();
            var report=new StringBuilder();int checkedPoints=0,steepPoints=0;float max=0;
            report.AppendLine("READ-ONLY TRAIL SURFACE AUDIT: centerline and +/- capsule radius; TerrainData interpolated normals, not an exhaustive controller traversal.");
            foreach(var graph in HikingMilestoneEditor.InScene<TrailGraph>())foreach(var edge in graph.edges)
            {
                float edgeMax=0;Vector3 worst=Vector3.zero;
                for(int i=1;i<edge.points.Count;i++)
                {
                    Vector3 p=edge.points[i],side=Vector3.Cross(Vector3.up,p-edge.points[i-1]).normalized;
                    foreach(int lane in new[]{-1,0,1})
                    {
                        Vector3 point=p+side*(motor.GetComponent<CharacterController>().radius*lane);
                        var terrain=terrains.FirstOrDefault(t=>point.x>=t.transform.position.x&&point.z>=t.transform.position.z&&point.x<=t.transform.position.x+t.terrainData.size.x&&point.z<=t.transform.position.z+t.terrainData.size.z);
                        if(!terrain)continue;var size=terrain.terrainData.size;
                        Vector3 normal=terrain.terrainData.GetInterpolatedNormal((point.x-terrain.transform.position.x)/size.x,(point.z-terrain.transform.position.z)/size.z);
                        float angle=Vector3.Angle(normal,Vector3.up);checkedPoints++;if(angle>38)steepPoints++;
                        if(angle>edgeMax){edgeMax=angle;worst=point;}
                    }
                }
                max=Mathf.Max(max,edgeMax);if(edgeMax>38)report.AppendLine(edge.id+": interpolated surface normal "+edgeMax.ToString("F2")+" deg at "+worst+" — review local collision surface before assuming walkability.");
            }
            report.AppendLine("Samples checked: "+checkedPoints+"; maximum interpolated normal angle: "+max.ToString("F3")+" degrees; samples over configured 38-degree limit: "+steepPoints);
            report.AppendLine("No terrain, trail, or collision geometry was modified by this audit. Actual runtime contact-normal and walking results are in RuntimeValidation.txt.");
            File.WriteAllText(Root+"SurfaceSlopeAudit.txt",report.ToString());
            var cameras=HikingMilestoneEditor.InScene<Camera>().Where(c=>c.enabled&&c.gameObject.activeInHierarchy).ToArray();
            File.WriteAllText(Root+"RigValidation.txt","Active scene: "+SceneManager.GetActiveScene().path+"\nPortable runtime assembly loaded: "+typeof(HikingFirstPersonController).Assembly.GetName().Name+"\nMotor enabled: "+motor.enabled+"\nCapsule enabled: "+motor.GetComponent<CharacterController>().enabled+"\nActive gameplay cameras: "+cameras.Length+"\nMainCamera under CameraRoot: "+(Camera.main.transform.parent==motor.cameraRoot)+"\nEye height: "+motor.cameraRoot.localPosition.y+"\nInput asset: "+AssetDatabase.GetAssetPath(motor.inputActions));
            Capture(Camera.main,Root+"SpawnView.png");
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            HikingMilestoneEditor.VerifyPreservation();
            AssetDatabase.Refresh();
        }
        static void Capture(Camera source,string file)
        {
            var go=new GameObject("Temporary milestone review camera"){hideFlags=HideFlags.HideAndDontSave};
            var camera=go.AddComponent<Camera>();camera.CopyFrom(source);camera.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
            var rt=RenderTexture.GetTemporary(1600,1000,24);var previous=RenderTexture.active;Texture2D texture=null;
            try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;texture=new Texture2D(1600,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1600,1000),0,0);texture.Apply();File.WriteAllBytes(file,texture.EncodeToPNG());}
            finally{RenderTexture.active=previous;camera.targetTexture=null;RenderTexture.ReleaseTemporary(rt);if(texture)UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}

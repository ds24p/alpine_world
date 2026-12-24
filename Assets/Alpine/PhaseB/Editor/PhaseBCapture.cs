using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
namespace Alpine.PhaseB.Editor
{
    public static class PhaseBCapture
    {
        [MenuItem("Alpine/Phase B/Capture Review")]
        public static void Capture()
        {
            var n=UnityEngine.Object.FindFirstObjectByType<HikingNetwork>();if(!n)return;string folder=Path.GetDirectoryName(SceneManager.GetActiveScene().path);var go=new GameObject("Temporary review camera"){hideFlags=HideFlags.HideAndDontSave};var c=go.AddComponent<Camera>();c.CopyFrom(Camera.main);var labels=new GameObject("Temporary annotations"){hideFlags=HideFlags.HideAndDontSave};bool fog=RenderSettings.fog;
            try
            {
                RenderSettings.fog=false;c.orthographic=true;c.orthographicSize=2100;c.transform.position=new Vector3(2000,4500,2000);c.transform.rotation=Quaternion.Euler(90,0,0);
                foreach(var e in n.graph.edges){var line=new GameObject(e.id).AddComponent<LineRenderer>();line.transform.SetParent(labels.transform);var mat=new Material(Shader.Find("Universal Render Pipeline/Unlit")){hideFlags=HideFlags.HideAndDontSave};mat.SetColor("_BaseColor",e.difficulty==TrailDifficulty.Easy?Color.green:e.difficulty==TrailDifficulty.Moderate?new Color(1,.7f,.08f):Color.red);line.sharedMaterial=mat;line.widthMultiplier=4;line.positionCount=e.points.Count;line.SetPositions(e.points.Select(p=>new Vector3(p.x,1500,p.z)).ToArray());}
                foreach(var v in n.graph.nodes.Where(v=>!v.id.StartsWith("merge-"))){var l=new GameObject("Label");l.transform.SetParent(labels.transform);l.transform.position=new Vector3(v.position.x,1600,v.position.z+14);l.transform.rotation=Quaternion.Euler(90,0,0);var t=l.AddComponent<TextMesh>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.text=v.id.Replace("junction-","J");t.fontSize=48;t.characterSize=3;t.anchor=TextAnchor.MiddleCenter;t.color=Color.white;l.GetComponent<Renderer>().sharedMaterial=t.font.material;}
                Save(c,folder+"/TrailNetworkOverview.png",2200,2200);foreach(var r in labels.GetComponentsInChildren<LineRenderer>())UnityEngine.Object.DestroyImmediate(r.sharedMaterial);UnityEngine.Object.DestroyImmediate(labels);labels=null;
                c.orthographic=false;c.fieldOfView=68;RenderSettings.fog=fog;
                foreach(TrailDifficulty d in Enum.GetValues(typeof(TrailDifficulty))){var edge=n.graph.edges.Where(e=>e.difficulty==d&&e.points.Count>40).OrderByDescending(e=>e.Length).FirstOrDefault();if(edge==null)continue;int i=Mathf.Min(edge.points.Count-15,edge.points.Count/3);Ground(c,n,edge.points[i],edge.points[Mathf.Min(i+22,edge.points.Count-1)]+Vector3.up*1.6f);Save(c,folder+"/Trail-"+d+".png",1600,1000);}
                var cross=n.graph.edges.FirstOrDefault(e=>e.points.Any(p=>Mathf.Abs(p.x-1000)<2||Mathf.Abs(p.z-1000)<2));if(cross!=null){int i=cross.points.FindIndex(p=>Mathf.Abs(p.x-1000)<2||Mathf.Abs(p.z-1000)<2);i=Mathf.Clamp(i,15,cross.points.Count-16);Ground(c,n,cross.points[i-12],cross.points[i+12]+Vector3.up*1.5f);Save(c,folder+"/CrossTileTrail.png",1600,1000);}
                var board=n.boards.FirstOrDefault();if(board!=null){Vector3 p=board.postPosition-board.direction*5+Vector3.Cross(Vector3.up,board.direction)*3;Ground(c,n,p,board.postPosition+Vector3.up*2.3f);Save(c,folder+"/JunctionSigns.png",1600,1000);}
                var lake=n.graph.nodes.FirstOrDefault(v=>v.kind==TrailNodeKind.Lake);if(lake!=null){var e=n.graph.edges.FirstOrDefault(a=>a.from==lake.id||a.to==lake.id);if(e!=null){var p=e.from==lake.id?e.points:e.points.AsEnumerable().Reverse().ToList();Ground(c,n,p[Mathf.Min(35,p.Count-1)],lake.position+Vector3.up*1.3f);Save(c,folder+"/LakeApproach.png",1600,1000);}}
            }
            finally{RenderSettings.fog=fog;if(labels)UnityEngine.Object.DestroyImmediate(labels);UnityEngine.Object.DestroyImmediate(go);}AssetDatabase.Refresh();
        }
        static void Ground(Camera c,HikingNetwork n,Vector3 p,Vector3 look){p.y=n.world.Height(p)+1.65f;c.transform.position=p;c.transform.LookAt(look);}
        static void Save(Camera c,string file,int width,int height){var rt=RenderTexture.GetTemporary(width,height,24);var prev=RenderTexture.active;c.targetTexture=rt;c.Render();RenderTexture.active=rt;var tex=new Texture2D(width,height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,width,height),0,0);tex.Apply();File.WriteAllBytes(file,tex.EncodeToPNG());c.targetTexture=null;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(tex);}
    }
}

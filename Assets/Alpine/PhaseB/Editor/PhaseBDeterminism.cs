using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Alpine.Expansion;
namespace Alpine.PhaseB.Editor
{
    public static class PhaseBDeterminism
    {
        public static void Verify()
        {
            var actual=UnityEngine.Object.FindFirstObjectByType<HikingNetwork>();var active=SceneManager.GetActiveScene();string folder=Path.GetDirectoryName(active.path);var scene=EditorSceneManager.OpenScene(actual.settings.sourceScene,OpenSceneMode.Additive);var temp=new GameObject("Temporary deterministic rebuild"){hideFlags=HideFlags.HideAndDontSave};
            try
            {
                var source=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ExpandedWorld>()).First();var f=new TrailHeightfield(source,actual.settings.heightResolution);bool slice=actual.startNodeId!="entrance";var requests=PhaseBLayout.Requests(slice);var planner=new HikingRoutePlanner(f,actual.settings);var n=temp.AddComponent<HikingNetwork>();n.settings=actual.settings;n.world=source;n.graph=temp.AddComponent<TrailGraph>();
                if(!slice){PhaseBBuilder.SummitLandings(f,actual.settings);planner=new HikingRoutePlanner(f,actual.settings);}
                foreach(var l in PhaseBLayout.Landmarks(source,requests))planner.Add(l);foreach(var r in requests)planner.Route(r,out _);if(!slice)planner.ConnectRegions(n);planner.Finish(n);new TiledTrailCarver(f,n).Carve();string hash=PhaseBBuilder.Hash(f.height);bool match=hash==actual.geometryHash;
                bool graph=actual.graph.edges.Count==n.graph.edges.Count&&actual.graph.nodes.Select(v=>v.id).SequenceEqual(n.graph.nodes.Select(v=>v.id));bool points=graph;
                if(graph)for(int e=0;e<n.graph.edges.Count;e++){var a=actual.graph.edges[e];var b=n.graph.edges[e];if(a.id!=b.id||a.points.Count!=b.points.Count){points=false;break;}for(int i=0;i<a.points.Count;i++)if(a.points[i]!=b.points[i]){points=false;break;}}
                File.WriteAllText(folder+"/Determinism.txt","Rebuilt routing, graph compression, smoothing and carving from original saved Phase A geography.\nExpected geometry SHA256: "+actual.geometryHash+"\nRepeat: "+hash+"\nWorld heightfield bit-identical: "+match+"\nStable node IDs/order: "+graph+"\nAll edge IDs and design points identical: "+points+"\nVisual variation uses stable string hash + configured seed; asset GUIDs deliberately excluded.");
            }
            finally{UnityEngine.Object.DestroyImmediate(temp);EditorSceneManager.CloseScene(scene,true);SceneManager.SetActiveScene(active);}
        }
    }
}

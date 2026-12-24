using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using AdaptiveAR.Spatial;
using AdaptiveAR.AlpineAdapter;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace AdaptiveAR.SpatialEditor
{
    [InitializeOnLoad]public static class AdaptiveHikingEditor
    {
        public const string Root="Assets/AdaptiveAR/SpatialAR/Reports/Milestone2B/";
        static double next;
        static AdaptiveHikingEditor(){EditorApplication.update+=Poll;}
        static void Poll(){if(EditorApplication.isPlaying||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+1;if(!File.Exists(Root+"Enable.flag"))return;string file=Root+"Request.txt";if(!File.Exists(file))return;string request=File.ReadAllText(file).Trim();if(SessionState.GetString("Milestone2BJob","")==request)return;SessionState.SetString("Milestone2BJob",request);try{if(request.StartsWith("inspect"))Inspect();else if(request.StartsWith("integrate"))Integrate();else if(request.StartsWith("test"))AdaptiveHikingValidation.Start();else if(request.StartsWith("save"))EditorSceneManager.SaveScene(SceneManager.GetActiveScene());File.WriteAllText(Root+"Status.txt","DONE "+request);}catch(Exception e){File.WriteAllText(Root+"Failure.txt",e.ToString());Debug.LogException(e);}}
        public static void Inspect()
        {
            var existing=UnityEngine.Object.FindFirstObjectByType<AlpineJunctionAdapter>();var temp=new GameObject("Temporary routing inspection");
            try{var source=temp.AddComponent<AlpineRoutingAdapter>();source.graph=existing.graph;source.network=existing.network;source.Refresh();var router=new HikingRouter(source);var context=existing.GetComponent<JunctionContextDetector>();var destination=source.Nodes.FirstOrDefault(n=>n.name=="Woodland hut site");if(destination==null)throw new InvalidOperationException("Preferred destination not present");
                var start=source.Nodes.First(n=>n.id==source.network.startNodeId);var visited=source.Nodes.Where(n=>router.Find(start.id,n.id)!=null).ToList();var routes=router.Alternatives(context.preferredJunctionId,context.preferredIncomingEdgeId,destination.id);
                var lines=new List<string>{"Read-only graph feasibility inspection","Nodes: "+source.Nodes.Count+"; edges: "+source.Edges.Count+"; usable completed edges: "+source.Edges.Count(e=>e.usable),"Reachable from "+start.name+": "+visited.Count+" / "+source.Nodes.Count,"Destination: "+destination.id+" / "+destination.name,"J01 valid simple forced-first-edge routes to destination: "+routes.Count,"Routes forbid returning through J01; source graph remains unchanged. Length is measured 3D polyline distance; ascent is directional, minutes use existing 5 km/h + 600 m/hour ascent approximation; maximum edge difficulty is not safety certification."};
                foreach(var r in routes)lines.Add(r.edges[0]+" : "+r.distance.ToString("F1")+" m, "+r.Minutes+" min, +"+r.ascent.ToString("F1")+" m, max difficulty "+r.difficulty+"; path="+string.Join(",",r.edges));
                File.WriteAllText(Root+"RoutingFeasibility.txt",string.Join("\n",lines));File.WriteAllText(Root+"RoutingSnapshot.json",JsonUtility.ToJson(new Snapshot{nodes=source.Nodes.ToList(),edges=source.Edges.ToList()},true));
            }finally{UnityEngine.Object.DestroyImmediate(temp);}
        }
        [Serializable]class Snapshot{public List<HikingRouteNode> nodes;public List<HikingRouteEdge> edges;}
        [MenuItem("Adaptive AR/Milestone 2B/Integrate Inspected Scenario")]
        public static void Integrate()
        {
            var scene=SceneManager.GetActiveScene();if(!scene.path.EndsWith("Full-20261203-133013/AlpineHikingWorld.unity"))throw new InvalidOperationException("Open the specified existing scene");
            string backup="Assets/AdaptiveAR/Backups/AlpineHikingWorld-Before2B.unity";if(!File.Exists(backup))AssetDatabase.CopyAsset(scene.path,backup);
            var adapter=UnityEngine.Object.FindFirstObjectByType<AlpineJunctionAdapter>();var root=adapter.gameObject;
            T Add<T>()where T:Component=>root.GetComponent<T>()??root.AddComponent<T>();
            var source=Add<AlpineRoutingAdapter>();source.graph=adapter.graph;source.network=adapter.network;source.Refresh();
            var nav=Add<DestinationNavigation>();var density=Add<InformationDensityController>();var log=Add<HikingResearchLog>();var ui=Add<HikingScenarioInterface>();var input=root.GetComponent<ARInputRouter>();var view=root.GetComponent<SpatialAnnotationPresenter>();
            nav.source=source;nav.context=root.GetComponent<JunctionContextDetector>();nav.motor=input.motor;nav.details=input.details;nav.log=log;nav.destinationId="hut-d";
            density.navigation=nav;density.log=log;log.navigation=nav;log.density=density;ui.navigation=nav;ui.density=density;input.navigation=nav;input.details.navigation=nav;view.navigation=nav;view.density=density;
            nav.context.restrictToPreferredJunction=false;
            var router=new HikingRouter(source);var route=router.Find(nav.context.preferredJunctionId,nav.destinationId);bool found=false;
            // Choose an actual completed route sample away from every junction, not a fictional checkpoint location.
            foreach(var id in route.edges){var edge=router.edges[id];for(float arc=70;arc<edge.Length-70;arc+=20){Vector3 p=TrailPolyline.Sample(edge.points,arc,out _);if(source.Nodes.Where(n=>n.kind=="Junction").All(n=>Vector3.Distance(n.position,p)>75)){nav.checkInPosition=p;found=true;break;}}if(found)break;}
            nav.checkInEnabled=found;File.WriteAllText(Root+"Checkpoint.txt",found?"Real completed trail checkpoint: "+nav.checkInPosition+"; excludes junctions by >75m at authoring; runtime guards also apply.":"No automatically suitable checkpoint; configure checkInPosition manually and enable.");
            foreach(var c in root.GetComponents<Component>())EditorUtility.SetDirty(c);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            if(nav.motor.walkingSpeed!=8)throw new InvalidOperationException("Walking speed must remain 8");
        }
    }
}



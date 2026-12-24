using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using AdaptiveAR.Exploration;
using AdaptiveAR.Spatial;
using AdaptiveAR.AlpineAdapter;
using AdaptiveAR.EditorTools;
using Alpine;
using Alpine.Expansion;
using Alpine.PhaseB;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AdaptiveAR.SpatialEditor
{
    [InitializeOnLoad] public static class SpatialAREditor
    {
        public const string Root="Assets/AdaptiveAR/SpatialAR/Reports/",Version="A4";
        const string ScenePath="Assets/Alpine/PhaseB/Generated/Full-20261203-133013/AlpineHikingWorld.unity";
        static double next;
        static SpatialAREditor(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+1;
            if(!File.Exists(Root+"Enable.flag")||!File.Exists(Root+"Request.txt"))return;string request=File.ReadAllText(Root+"Request.txt").Trim();var p=request.Split('|');if(p.Length<2||p[1]!=Version||SessionState.GetString("SpatialARJob","")==request)return;SessionState.SetString("SpatialARJob",request);
            try{switch(p[0]){case "inspect":Inspect();break;case "integrate":Integrate();break;case "test":Style();SpatialARValidation.Start();break;case "verify":Verify();break;case "finalize":Style();EditorSceneManager.SaveScene(SceneManager.GetActiveScene());Verify();break;default:throw new InvalidOperationException("Unknown AR authoring action");}File.WriteAllText(Root+"Status.txt","DONE "+request);}catch(Exception e){File.WriteAllText(Root+"Failure.txt",e.ToString());Debug.LogException(e);}
        }
        static T[] All<T>()where T:Component=>HikingMilestoneEditor.InScene<T>();
        [Serializable]public class Plan{public string junctionId,incomingId;public Vector3 spawn,tangent,junction;public float arcDistance,yaw,walkingSpeed;public List<Vector3> incoming=new List<Vector3>();public string[] outgoing;public string backup;}
        public static Plan Select()
        {
            var graph=All<TrailGraph>().Single();var marker=All<HikingSpawnPoint>().Single();var motor=All<HikingFirstPersonController>().Single();var edge=graph.edges.First(e=>e.id==marker.trailId);
            float along=TrailPolyline.Project(edge.points,marker.transform.position,out _);TrailPolyline.Sample(edge.points,along,out Vector3 initial);bool forward=Vector3.Dot(initial,marker.transform.forward)>0;
            var visited=new HashSet<string>();TrailNode node=null;
            while(visited.Add(edge.id))
            {
                node=graph.Node(forward?edge.to:edge.from);var incident=graph.edges.Where(e=>e.from==node.id||e.to==node.id).ToList();
                if(node.kind==TrailNodeKind.Junction&&incident.Count>=3)break;
                if(incident.Count!=2)throw new InvalidOperationException("Starting trail approach is ambiguous before a suitable junction.");var nextEdge=incident.First(e=>e.id!=edge.id);forward=nextEdge.from==node.id;edge=nextEdge;
            }
            if(node==null||node.kind!=TrailNodeKind.Junction)throw new InvalidOperationException("No real junction found along starting trail.");
            var outward=edge.to==node.id?edge.points.AsEnumerable().Reverse().ToList():new List<Vector3>(edge.points);
            if(TrailPolyline.Length(outward)<25)throw new InvalidOperationException("Incoming edge is too short for a 22m approach.");
            Vector3 point=TrailPolyline.Sample(outward,22,out Vector3 away),feet=point;
            var body=motor.GetComponent<CharacterController>();bool wasEnabled=body.enabled;body.enabled=false;Physics.SyncTransforms();
            try
            {
                if(!Physics.Raycast(point+Vector3.up*6,Vector3.down,out var hit,12,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||!(hit.collider is TerrainCollider)||Vector3.Angle(hit.normal,Vector3.up)>body.slopeLimit)throw new InvalidOperationException("Junction spawn does not have a walkable TerrainCollider.");feet=hit.point+Vector3.up*.08f;
                if(Physics.CheckCapsule(feet+Vector3.up*body.radius,feet+Vector3.up*(body.height-body.radius),body.radius-body.skinWidth,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))throw new InvalidOperationException("Junction spawn overlaps another collider.");
                foreach(var world in All<ExpandedWorld>())if(world.landmarks.Any(l=>l.kind==PlannedKind.Lake&&Vector2.Distance(new Vector2(feet.x,feet.z),new Vector2(l.position.x,l.position.z))<Mathf.Max(l.lakeRadii.x,l.lakeRadii.y)*2&&feet.y<l.waterLevel+1))throw new InvalidOperationException("Junction spawn is too close to lake water level.");
            }finally{body.enabled=wasEnabled;}
            Vector3 toward=-away;toward.y=0;toward.Normalize();return new Plan{junctionId=node.id,incomingId=edge.id,spawn=feet,tangent=toward,junction=node.position,arcDistance=TrailPolyline.Project(outward,feet,out _),yaw=Quaternion.LookRotation(toward).eulerAngles.y,walkingSpeed=motor.walkingSpeed,incoming=outward,outgoing=graph.edges.Where(e=>(e.from==node.id||e.to==node.id)&&e.id!=edge.id).Select(e=>e.id).ToArray()};
        }
        [MenuItem("Adaptive AR/Milestone 2A/Inspect And Select Junction")]
        public static void Inspect()
        {
            if(SceneManager.GetActiveScene().path!=ScenePath)throw new InvalidOperationException("Open the specified AlpineHikingWorld scene first.");var plan=Select();File.WriteAllText(Root+"JunctionPlan.json",JsonUtility.ToJson(plan,true));
            var graph=All<TrailGraph>().Single();var adapter=All<AlpineJunctionAdapter>().FirstOrDefault();var node=graph.Node(plan.junctionId);var lines=new List<string>{"Active scene: "+ScenePath,"Walking speed (preserve): "+plan.walkingSpeed,"Graph: "+graph.nodes.Count+" nodes, "+graph.edges.Count+" edges","First real junction along existing starting trail: "+node.id+" / "+node.displayName,"Incoming: "+plan.incomingId,"Outgoing: "+string.Join(", ",plan.outgoing),"Arc distance: "+plan.arcDistance+" m; spawn "+plan.spawn+" yaw "+plan.yaw,"Existing metadata used: NavigationBoard.firstEdge, junctionId, destinationId, distance, ascent, minutes, difficulty; TrailEdge.points/from/to/difficulty. No route search added."};
            File.WriteAllText(Root+"Inspection.txt",string.Join("\n",lines));
        }
        [MenuItem("Adaptive AR/Milestone 2A/Integrate Inspected Junction")]
        public static void Integrate()
        {
            if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=ScenePath)throw new InvalidOperationException("Integrate in the specified scene outside Play Mode.");var plan=JsonUtility.FromJson<Plan>(File.ReadAllText(Root+"JunctionPlan.json"));var motor=All<HikingFirstPersonController>().Single();float speed=motor.walkingSpeed;
            string backup="Assets/AdaptiveAR/Backups/AlpineHikingWorld-BeforeSpatialAR-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".unity";EditorSceneManager.SaveScene(SceneManager.GetActiveScene(),backup,true);plan.backup=backup;Baseline();
            var existing=SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g=>g.name=="Spatial AR Navigation");var root=existing?existing:new GameObject("Spatial AR Navigation");
            T Component<T>()where T:Component=>root.GetComponent<T>()??root.AddComponent<T>();
            var adapter=Component<AlpineJunctionAdapter>();adapter.graph=All<TrailGraph>().Single();adapter.network=All<HikingNetwork>().Single();adapter.RefreshReadOnlySnapshot();
            var context=Component<JunctionContextDetector>();context.source=adapter;context.walker=motor.transform;context.preferredJunctionId=plan.junctionId;context.preferredIncomingEdgeId=plan.incomingId;
            var placement=Component<SpatialAnnotationPlacement>();placement.ignoredPlayer=motor.transform;
            var card=Component<RouteDetailCard>();card.viewer=Camera.main;
            var view=Component<SpatialAnnotationPresenter>();view.context=context;view.placement=placement;view.viewer=Camera.main;view.details=card;
            string folder="Assets/AdaptiveAR/SpatialAR/Visuals";Directory.CreateDirectory(folder);AssetDatabase.Refresh();var mat=AssetDatabase.LoadAssetAtPath<Material>(folder+"/QuietCyanLine.mat");if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));mat.SetColor("_BaseColor",Color.white);mat.SetFloat("_Surface",1);mat.SetFloat("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);mat.SetFloat("_ZWrite",0);mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.renderQueue=3000;AssetDatabase.CreateAsset(mat,folder+"/QuietCyanLine.mat");}view.lineMaterial=mat;
            var target=Component<HeadDirectedTargeting>();target.presentation=view;var input=Component<ARInputRouter>();input.motor=motor;input.targeting=target;input.details=card;motor.cursorInputOwner=input;
            var spawn=All<HikingSpawnPoint>().Single();spawn.transform.SetPositionAndRotation(plan.spawn,Quaternion.LookRotation(plan.tangent));spawn.trailId=plan.incomingId;spawn.sourceDescription="22m along the existing incoming polyline before junction "+plan.junctionId;
            var body=motor.GetComponent<CharacterController>();body.enabled=false;motor.transform.SetPositionAndRotation(plan.spawn,spawn.transform.rotation);body.enabled=true;motor.cameraRoot.localRotation=Quaternion.identity;
            if(motor.walkingSpeed!=speed)throw new InvalidOperationException("Walking speed changed unexpectedly.");plan.walkingSpeed=speed;File.WriteAllText(Root+"Integration.json",JsonUtility.ToJson(plan,true));
            EditorUtility.SetDirty(motor);EditorUtility.SetDirty(spawn);foreach(var c in root.GetComponents<Component>())EditorUtility.SetDirty(c);EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();Verify();Selection.activeGameObject=root;
        }
        [Serializable]class Entry{public string path,hash;}[Serializable]class BaselineData{public List<Entry> files=new List<Entry>();}
        static string Hash(string path){using(var sha=SHA256.Create())using(var stream=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(stream));}
        static void Baseline()
        {
            var b=new BaselineData();var paths=All<Terrain>().SelectMany(t=>AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(t.terrainData),true)).Where(File.Exists).Concat(new[]{"Packages/manifest.json","ProjectSettings/ProjectSettings.asset","ProjectSettings/GraphicsSettings.asset","Assets/InputSystem_Actions.inputactions"}).Distinct();foreach(string p in paths)b.files.Add(new Entry{path=p,hash=Hash(p)});File.WriteAllText(Root+"PreservationBaseline.json",JsonUtility.ToJson(b,true));
        }
        public static void Verify()
        {
            var b=JsonUtility.FromJson<BaselineData>(File.ReadAllText(Root+"PreservationBaseline.json"));var changed=b.files.Where(e=>Hash(e.path)!=e.hash).Select(e=>e.path).ToArray();var motor=All<HikingFirstPersonController>().Single();var report="Checked Terrain/dependency/input/pipeline files: "+b.files.Count+"\nChanged files: "+changed.Length+"\n"+string.Join("\n",changed)+"\nWalking speed: "+motor.walkingSpeed+"\nPortable controllers: "+All<HikingFirstPersonController>().Count(c=>c.enabled)+"\nActive cameras: "+All<Camera>().Count(c=>c.enabled&&c.gameObject.activeInHierarchy);File.WriteAllText(Root+"Preservation.txt",report);
        }
        static void Style(){var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/AdaptiveAR/SpatialAR/Visuals/QuietCyanLine.mat");if(mat){mat.SetColor("_BaseColor",new Color(.43f,.83f,.76f,.85f));EditorUtility.SetDirty(mat);AssetDatabase.SaveAssets();}}
    }
}

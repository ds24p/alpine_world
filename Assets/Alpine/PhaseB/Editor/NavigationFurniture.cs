using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
namespace Alpine.PhaseB.Editor
{
    public static class NavigationFurniture
    {
        static Material wood,white,easy,moderate,difficult,fontMaterial;
        static HikingNetwork cachedNetwork;static readonly Dictionary<string,Dictionary<string,NavigationBoard>> routes=new Dictionary<string,Dictionary<string,NavigationBoard>>();
        public static void Build(HikingNetwork n,string folder)
        {
            cachedNetwork=n;routes.Clear();
            wood=Mat("Post",new Color(.27f,.2f,.13f),folder);white=Mat("Sign",new Color(.85f,.77f,.5f),folder);easy=Mat("Easy",new Color(.1f,.5f,.17f),folder);moderate=Mat("Moderate",new Color(.9f,.62f,.08f),folder);difficult=Mat("Difficult",new Color(.7f,.08f,.06f),folder);
            fontMaterial=new Material(Shader.Find("Alpine/WorldText"));AssetDatabase.CreateAsset(fontMaterial,folder+"/Text.mat");
            var root=new GameObject("Navigation furniture").transform;root.SetParent(n.transform);
            foreach(var node in n.graph.nodes)
            {
                bool junction=node.kind==TrailNodeKind.Junction;
                var source=n.world.landmarks.Find(l=>l.id==node.id);string family=junction?"junction-decision":source!=null&&source.kind==Alpine.Expansion.PlannedKind.Summit?"summit-arrival":"destination-arrival";
                var tags=junction?new[]{"ROUTE_DECISION"}:node.kind==TrailNodeKind.Summit?new[]{"POINT_OF_INTEREST","SUMMIT_REACHED"}:node.kind==TrailNodeKind.Hut?new[]{"POINT_OF_INTEREST","REST_OPPORTUNITY"}:new[]{"POINT_OF_INTEREST"};
                n.contexts.Add(new SemanticContext{id="context-"+node.id,graphId=node.id,sourceLandmarkId=source?.id,situationFamily=family,tags=tags,position=node.position});
                if(!junction)continue;
                // One destination per outgoing branch, plus local destination coverage. A graph-derived regional sign, not every remote POI on every pole.
                var options=n.majorDestinations.Where(id=>id!=node.id).Select(id=>Route(n,node.id,id)).Where(b=>b!=null).OrderBy(b=>b.distance).ToList();
                var selected=options.GroupBy(b=>b.firstEdge).Select(g=>g.First()).ToList();
                foreach(var b in options.Where(b=>b.distance<350))if(!selected.Any(x=>x.destinationId==b.destinationId))selected.Add(b);
                int level=0;foreach(var b in selected.Take(6))
                {
                    var edge=n.graph.edges.Find(e=>e.id==b.firstEdge);Vector3 tangent=b.direction;Vector3 side=Vector3.Cross(Vector3.up,tangent).normalized;
                    Vector3 post=node.position+side*(n.settings.Width(edge.difficulty)*.5f+1.3f);post.y=n.world.Height(post);
                    b.postPosition=post;n.boards.Add(b);var parent=new GameObject(b.id).transform;parent.SetParent(root);parent.position=post;
                    Box("Post",parent,Vector3.up*1.25f,new Vector3(.13f,2.5f,.13f),wood);
                    var board=new GameObject("Arrow and route label").transform;board.SetParent(parent,false);board.localPosition=Vector3.up*(2.25f+(level++%3)*.32f);board.rotation=Quaternion.LookRotation(Vector3.Cross(tangent,Vector3.up),Vector3.up);
                    // Board local +X follows outgoing route. A distinct triangular arrowhead makes orientation unambiguous.
                    Box("Board",board,new Vector3(.5f,0,0),new Vector3(1.15f,.27f,.06f),white);Arrow(board);
                    var info=board.gameObject.AddComponent<HikingSignpost>();info.junctionId=node.id;info.destinationId=b.destinationId;info.distanceMeters=b.distance;info.ascentMeters=b.ascent;info.routeDirection=tangent;
                    string label=n.graph.Node(b.destinationId).displayName+"\n"+(b.distance/1000).ToString("F2")+" km  "+b.minutes+" min  "+b.difficulty;
                    Label(board,label,false);Label(board,label,true);
                }
            }
            // Ensure remote summits/viewpoints are explicitly signposted at their last decision point.
            foreach(string id in n.majorDestinations.Where(id=>!n.boards.Any(b=>b.destinationId==id)))
            {
                var closest=n.graph.nodes.Where(v=>v.kind==TrailNodeKind.Junction).Select(v=>Route(n,v.id,id)).Where(b=>b!=null).OrderBy(b=>b.distance).FirstOrDefault();
                    if(closest!=null)
                    {
                        var node=n.graph.Node(closest.junctionId);var edge=n.graph.edges.Find(e=>e.id==closest.firstEdge);Vector3 tangent=closest.direction,side=Vector3.Cross(Vector3.up,tangent).normalized;Vector3 post=node.position+side*(n.settings.Width(edge.difficulty)*.5f+1.3f);post.y=n.world.Height(post);closest.postPosition=post;n.boards.Add(closest);
                        var parent=new GameObject(closest.id).transform;parent.SetParent(root);parent.position=post;Box("Post",parent,Vector3.up*1.25f,new Vector3(.13f,2.5f,.13f),wood);var board=new GameObject("Destination arrow").transform;board.SetParent(parent,false);board.localPosition=Vector3.up*2.1f;board.rotation=Quaternion.LookRotation(Vector3.Cross(tangent,Vector3.up),Vector3.up);Box("Board",board,new Vector3(.5f,0,0),new Vector3(1.15f,.27f,.06f),white);Arrow(board);var sign=board.gameObject.AddComponent<HikingSignpost>();sign.junctionId=closest.junctionId;sign.destinationId=id;sign.distanceMeters=closest.distance;sign.ascentMeters=closest.ascent;sign.routeDirection=tangent;string text=n.graph.Node(id).displayName+"\n"+(closest.distance/1000).ToString("F2")+" km  "+closest.minutes+" min  "+closest.difficulty;Label(board,text,false);Label(board,text,true);
                    }
            }
            foreach(var edge in n.graph.edges)
            {
                float distance=0,next=n.settings.markerSpacing;for(int i=1;i<edge.points.Count;i++){distance+=Vector3.Distance(edge.points[i-1],edge.points[i]);if(distance<next)continue;string id="marker-"+edge.id+"-"+Mathf.RoundToInt(next);next+=n.settings.markerSpacing;Vector3 tangent=(edge.points[i]-edge.points[i-1]).normalized,side=Vector3.Cross(Vector3.up,tangent).normalized;Vector3 p=edge.points[i]+side*(n.settings.Width(edge.difficulty)*.5f+.9f);p.y=n.world.Height(p);var marker=new GameObject(id).transform;marker.SetParent(root);marker.position=p;Box("Post",marker,Vector3.up*.45f,new Vector3(.09f,.9f,.09f),wood);Box("Painted band",marker,Vector3.up*.77f,new Vector3(.105f,.12f,.105f),edge.difficulty==TrailDifficulty.Easy?easy:edge.difficulty==TrailDifficulty.Moderate?moderate:difficult);var lod=marker.gameObject.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.015f,marker.GetComponentsInChildren<Renderer>())});lod.RecalculateBounds();n.contexts.Add(new SemanticContext{id=id,graphId=edge.id,situationFamily="route-progress",tags=new[]{"ROUTE_PROGRESS"},position=edge.points[i],radius=5});}
            }
        }
        public static NavigationBoard Route(HikingNetwork n,string from,string to)
        {
            if(cachedNetwork!=n){cachedNetwork=n;routes.Clear();}if(!routes.ContainsKey(from))
            {
                var costs=n.graph.nodes.ToDictionary(v=>v.id,v=>float.PositiveInfinity);var ascent=n.graph.nodes.ToDictionary(v=>v.id,v=>0f);var difficulty=n.graph.nodes.ToDictionary(v=>v.id,v=>TrailDifficulty.Easy);var first=new Dictionary<string,string>();var direction=new Dictionary<string,Vector3>();var open=new HashSet<string>(n.graph.nodes.Select(v=>v.id));costs[from]=0;
                while(open.Count>0)
                {
                    string current=null;float best=float.PositiveInfinity;foreach(string id in open)if(costs[id]<best){current=id;best=costs[id];}if(current==null)break;open.Remove(current);
                    foreach(var e in n.graph.edges){bool reverse=e.to==current;string next=e.from==current?e.to:reverse?e.from:null;if(next==null||!open.Contains(next)||e.points.Count<2)continue;float cost=costs[current]+e.Length;if(cost>=costs[next])continue;costs[next]=cost;ascent[next]=ascent[current]+e.Ascent(reverse);difficulty[next]=e.difficulty>difficulty[current]?e.difficulty:difficulty[current];first[next]=current==from?e.id:first[current];if(current==from){Vector3 d=reverse?e.points[e.points.Count-2]-e.points[e.points.Count-1]:e.points[1]-e.points[0];d.y=0;direction[next]=d.normalized;}else direction[next]=direction[current];}
                }
                var table=new Dictionary<string,NavigationBoard>();foreach(var pair in first){string id=pair.Key;table[id]=new NavigationBoard{id="sign-"+from+"-"+id,junctionId=from,destinationId=id,firstEdge=pair.Value,direction=direction[id],distance=costs[id],ascent=ascent[id],minutes=TrailGraph.WalkingMinutes(costs[id],ascent[id]),difficulty=difficulty[id]};}routes[from]=table;
            }
            return routes[from].TryGetValue(to,out var result)?result:null;
        }
        static Material Mat(string name,Color c,string folder){var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",.1f);AssetDatabase.CreateAsset(m,folder+"/"+name+".mat");return m;}
        static void Box(string name,Transform parent,Vector3 p,Vector3 scale,Material m){var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=m;UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());}
        static void Arrow(Transform parent){var go=new GameObject("Arrowhead");go.transform.SetParent(parent,false);var mesh=new Mesh();mesh.vertices=new[]{new Vector3(1.04f,-.135f,-.031f),new Vector3(1.3f,0,-.031f),new Vector3(1.04f,.135f,-.031f),new Vector3(1.04f,-.135f,.031f),new Vector3(1.3f,0,.031f),new Vector3(1.04f,.135f,.031f)};mesh.triangles=new[]{0,1,2,2,1,0,3,5,4,4,5,3};mesh.RecalculateNormals();go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=white;AssetDatabase.AddObjectToAsset(mesh,white);}
        static void Label(Transform parent,string text,bool reverse){var go=new GameObject("Readable route");go.transform.SetParent(parent,false);go.transform.localPosition=new Vector3(.5f,0,reverse?.037f:-.037f);go.transform.localRotation=reverse?Quaternion.Euler(0,180,0):Quaternion.identity;var t=go.AddComponent<TextMesh>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.text=text;t.fontSize=48;t.characterSize=.025f;t.anchor=TextAnchor.MiddleCenter;t.color=new Color(.08f,.07f,.05f);var wt=go.AddComponent<WorldText>();wt.template=fontMaterial;wt.Refresh();}
    }
}

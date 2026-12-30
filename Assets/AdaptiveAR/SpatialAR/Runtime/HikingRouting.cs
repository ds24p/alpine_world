using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace AdaptiveAR.Spatial
{
    [Serializable] public sealed class HikingRouteNode { public string id,name,kind; public Vector3 position; public string[] tags=Array.Empty<string>(); public bool destination; }
    [Serializable] public sealed class HikingRouteEdge
    {
        public string id,from,to; public int difficulty; public bool usable; public string review;
        public float walkingWidth;
        public List<Vector3> points=new List<Vector3>();
        public float Length=>TrailPolyline.Length(points);
        public float Ascent(string fromNode){float sum=0;for(int i=1;i<points.Count;i++)sum+=Mathf.Max(0,(points[i].y-points[i-1].y)*(fromNode==from?1:-1));return sum;}
        public string Other(string node)=>node==from?to:node==to?from:null;
    }
    [Serializable] public sealed class HikingRoute
    {
        public List<string> nodes=new List<string>(),edges=new List<string>(); public float distance,ascent; public int difficulty;
        public int Minutes=>Mathf.CeilToInt(60*(distance/5000f+ascent/600f));
    }
    public abstract class HikingRoutingSource:MonoBehaviour
    { public abstract IReadOnlyList<HikingRouteNode> Nodes{get;} public abstract IReadOnlyList<HikingRouteEdge> Edges{get;} public abstract void Refresh(); }
    /// <summary>Read-only deterministic Dijkstra. Optional banned nodes prevent a forced-first-edge route returning through its decision junction.</summary>
    public sealed class HikingRouter
    {
        public readonly Dictionary<string,HikingRouteNode> nodes;
        public readonly Dictionary<string,HikingRouteEdge> edges;
        readonly Dictionary<string,List<HikingRouteEdge>> incident;
        readonly Dictionary<string,int> physicalDegree;
        public HikingRouter(HikingRoutingSource source)
        {
            nodes=source.Nodes.ToDictionary(n=>n.id);edges=source.Edges.ToDictionary(e=>e.id);incident=nodes.Keys.ToDictionary(n=>n,n=>new List<HikingRouteEdge>());
            physicalDegree = nodes.Keys.ToDictionary(id => id, _ => 0);
            foreach (var edge in edges.Values.OrderBy(edge => edge.id, StringComparer.Ordinal))
            {
                if (!nodes.ContainsKey(edge.from) || !nodes.ContainsKey(edge.to) || edge.points.Count < 2 || edge.Length <= 0)
                    continue;
                physicalDegree[edge.from]++;
                physicalDegree[edge.to]++;
                if (!edge.usable) continue;
                incident[edge.from].Add(edge);
                incident[edge.to].Add(edge);
            }
        }
        public IEnumerable<HikingRouteEdge> Incident(string node)=>incident.TryGetValue(node,out var list)?list:Enumerable.Empty<HikingRouteEdge>();
        public HikingRoute Find(string start,string destination,HashSet<string> banned=null,int maxDifficulty=2)
        {
            if(!nodes.ContainsKey(start)||!nodes.ContainsKey(destination)||(banned!=null&&(banned.Contains(start)||banned.Contains(destination))))return null;
            var cost=new Dictionary<string,float>{{start,0}};var prev=new Dictionary<string,HikingRouteEdge>();var open=new HashSet<string>{start};var closed=new HashSet<string>();
            while(open.Count>0)
            {
                string current=open.OrderBy(n=>cost[n]).ThenBy(n=>n,StringComparer.Ordinal).First();open.Remove(current);if(current==destination)break;closed.Add(current);
                foreach(var e in incident[current]){string next=e.Other(current);if(e.difficulty>maxDifficulty||closed.Contains(next)||(banned!=null&&banned.Contains(next)))continue;float c=cost[current]+e.Length;if(!cost.TryGetValue(next,out float old)||c<old-.001f){cost[next]=c;prev[next]=e;open.Add(next);}}
            }
            if(!cost.ContainsKey(destination))return null;
            var route=new HikingRoute();string step=destination;route.nodes.Add(step);
            while(step!=start){if(!prev.TryGetValue(step,out var e))return null;route.edges.Add(e.id);step=e.Other(step);route.nodes.Add(step);}
            route.nodes.Reverse();route.edges.Reverse();Measure(route);return route;
        }
        public bool IsDecisionJunction(string node) =>
            incident.TryGetValue(node, out var links) && links.Count >= 2 && physicalDegree[node] >= 3;

        public bool TryGetNextDecision(HikingRoute route, int edgeIndex, float segmentRemaining,
            out string junction, out string outgoing, out float distance)
        {
            junction = outgoing = null;
            distance = Mathf.Max(0, segmentRemaining);
            for (int i = edgeIndex + 1; i < route.edges.Count; i++)
            {
                if (IsDecisionJunction(route.nodes[i]))
                {
                    junction = route.nodes[i];
                    outgoing = route.edges[i];
                    return true;
                }
                distance += edges[route.edges[i]].Length;
            }
            distance = float.PositiveInfinity;
            return false;
        }

        public HikingRoute FindFromTrail(HikingRouteEdge edge, float arc, string destination, out float distance)
        {
            distance = float.PositiveInfinity;
            if (edge == null || !edge.usable) return null;
            float length = edge.Length;
            arc = Mathf.Clamp(arc, 0, length);
            var towardFrom = Find(edge.from, destination, new HashSet<string> { edge.to });
            var towardTo = Find(edge.to, destination, new HashSet<string> { edge.from });
            float viaFrom = towardFrom == null ? float.PositiveInfinity : towardFrom.distance + arc;
            float viaTo = towardTo == null ? float.PositiveInfinity : towardTo.distance + length - arc;
            bool forward = viaTo <= viaFrom;
            var route = forward ? towardTo : towardFrom;
            if (route == null) return null;
            distance = forward ? viaTo : viaFrom;
            route.nodes.Insert(0, forward ? edge.from : edge.to);
            route.edges.Insert(0, edge.id);
            Measure(route);
            return route;
        }

        public HikingRoute Via(string junction,string firstEdge,string destination)
        {
            if(!edges.TryGetValue(firstEdge,out var edge)||!edge.usable)return null;string next=edge.Other(junction);if(next==null)return null;
            var route=Find(next,destination,new HashSet<string>{junction});if(route==null)return null;route.nodes.Insert(0,junction);route.edges.Insert(0,edge.id);Measure(route);return route;
        }
        public List<HikingRoute> Alternatives(string junction,string incoming,string destination)=>Incident(junction).Where(e=>e.id!=incoming).Select(e=>Via(junction,e.id,destination)).Where(r=>r!=null).OrderBy(r=>r.distance).ThenBy(r=>r.edges[0],StringComparer.Ordinal).ToList();
        public void Measure(HikingRoute route){route.distance=route.ascent=0;route.difficulty=0;for(int i=0;i<route.edges.Count;i++){var e=edges[route.edges[i]];route.distance+=e.Length;route.ascent+=e.Ascent(route.nodes[i]);route.difficulty=Mathf.Max(route.difficulty,e.difficulty);}}
        public bool Validate(HikingRoute route){if(route==null||route.nodes.Count!=route.edges.Count+1)return false;var seen=new HashSet<string>();for(int i=0;i<route.nodes.Count;i++){if(!seen.Add(route.nodes[i]))return false;if(i<route.edges.Count&&(!edges.TryGetValue(route.edges[i],out var e)||!e.usable||e.Other(route.nodes[i])!=route.nodes[i+1]))return false;}return true;}
    }
}

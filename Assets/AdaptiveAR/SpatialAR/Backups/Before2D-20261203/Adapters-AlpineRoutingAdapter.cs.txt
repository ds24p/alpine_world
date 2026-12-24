using System.Collections.Generic;
using System.Linq;
using Alpine;
using Alpine.PhaseB;
using AdaptiveAR.Spatial;
namespace AdaptiveAR.AlpineAdapter
{
    public sealed class AlpineRoutingAdapter:HikingRoutingSource
    {
        public TrailGraph graph;public HikingNetwork network;
        readonly List<HikingRouteNode> nodes=new List<HikingRouteNode>();readonly List<HikingRouteEdge> edges=new List<HikingRouteEdge>();
        public override IReadOnlyList<HikingRouteNode> Nodes{get{if(nodes.Count==0)Refresh();return nodes;}}
        public override IReadOnlyList<HikingRouteEdge> Edges{get{if(nodes.Count==0)Refresh();return edges;}}
        public override void Refresh()
        {
            nodes.Clear();edges.Clear();if(!graph)return;
            foreach(var n in graph.nodes){var lm=network&&network.world?network.world.landmarks.Find(l=>l.id==n.id):null;nodes.Add(new HikingRouteNode{id=n.id,name=lm?.name??n.displayName,position=n.position,kind=n.kind.ToString(),destination=n.IsDestination||lm!=null,tags=network?network.contexts.Where(c=>c.graphId==n.id).SelectMany(c=>c.tags??System.Array.Empty<string>()).Distinct().ToArray():System.Array.Empty<string>()});}
            foreach(var e in graph.edges){var segment=network?network.segments.Find(s=>s.id==e.id):null;edges.Add(new HikingRouteEdge{id=e.id,from=e.from,to=e.to,difficulty=(int)e.difficulty,walkingWidth=segment?.walkingWidth??0,points=new List<UnityEngine.Vector3>(e.points),usable=e.points.Count>=2&&(!network||segment!=null&&segment.complete),review=segment?.reviewReason});}
        }
    }
}

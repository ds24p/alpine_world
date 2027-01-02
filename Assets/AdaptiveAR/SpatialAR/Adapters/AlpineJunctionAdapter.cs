using System.Collections.Generic;
using System.Linq;
using Alpine;
using Alpine.PhaseB;
using AdaptiveAR.Spatial;
using UnityEngine;

namespace AdaptiveAR.AlpineAdapter
{
    /// <summary>Read-only translation of existing Alpine data. No graph creation, route search or mutation.</summary>
    public sealed class AlpineJunctionAdapter : JunctionDataSource
    {
        public TrailGraph graph;
        public HikingNetwork network;
        readonly List<JunctionAnnotationData> snapshot=new List<JunctionAnnotationData>();
        public override IReadOnlyList<JunctionAnnotationData> Junctions { get { if(snapshot.Count==0)RefreshReadOnlySnapshot();return snapshot; } }
        Renderer[] signRenderers = System.Array.Empty<Renderer>();
        public override IReadOnlyList<Renderer> SignRenderers => signRenderers;

        void Awake()
        {
            RefreshReadOnlySnapshot();
            signRenderers = FindObjectsByType<HikingSignpost>(FindObjectsSortMode.None)
                .SelectMany(sign => (sign.transform.parent ? sign.transform.parent : sign.transform).GetComponentsInChildren<Renderer>())
                .Distinct().ToArray();
        }
        public override void RefreshReadOnlySnapshot()
        {
            snapshot.Clear();if(!graph)return;
            foreach(var node in graph.nodes.Where(n=>n.kind==TrailNodeKind.Junction))
            {
                var junction=new JunctionAnnotationData{id=node.id,name=node.displayName,position=node.position};int index=0;
                if(network){var contexts=network.contexts.Where(c=>c.graphId==node.id).ToArray();junction.semanticTags=contexts.SelectMany(c=>c.tags??System.Array.Empty<string>()).Distinct().ToArray();junction.semanticContextIds=contexts.Select(c=>c.id).ToArray();}
                foreach(var edge in graph.edges.Where(e=>(e.from==node.id||e.to==node.id)&&e.points.Count>=2))
                {
                    bool reverse=edge.to==node.id;
                    var board=network?network.boards.Where(b=>b.junctionId==node.id&&b.firstEdge==edge.id).OrderBy(b=>b.distance).FirstOrDefault():null;
                    var destination=board==null?null:graph.Node(board.destinationId);
                    string otherId=reverse?edge.from:edge.to;var other=graph.Node(otherId);
                    var landmark=network&&network.world?network.world.landmarks.Find(l=>l.id==otherId):null;
                    bool namedDestination=other!=null&&(other.IsDestination||landmark!=null);
                    string meaningfulName=destination?.displayName;
                    if(string.IsNullOrWhiteSpace(meaningfulName)&&namedDestination)meaningfulName=landmark?.name??other.displayName;
                    var data=new RouteAnnotationData{edgeId=edge.id,destinationId=destination?.id??(namedDestination?otherId:null),title=string.IsNullOrWhiteSpace(meaningfulName)?"Trail continuation":meaningfulName,difficulty=edge.difficulty.ToString(),outwardPolyline=reverse?edge.points.AsEnumerable().Reverse().ToList():new List<Vector3>(edge.points),provenance="Existing TrailGraph edge "+edge.id};
                    if(board!=null){data.hasDestinationMetrics=true;data.distanceMeters=board.distance;data.ascentMeters=board.ascent;data.walkingMinutes=board.minutes;data.difficulty=board.difficulty.ToString();data.metricScope="To destination";data.provenance+="; existing NavigationBoard "+board.id;}
                    else {data.distanceMeters=edge.Length;data.ascentMeters=edge.Ascent(reverse);data.walkingMinutes=TrailGraph.WalkingMinutes(data.distanceMeters,data.ascentMeters);data.metricScope="This trail segment";}
                    if(network)data.requiresReview=network.segments.Any(s=>s.id==edge.id&&!s.complete);
                    if(network)data.semanticTags=network.contexts.Where(c=>c.graphId==edge.id).SelectMany(c=>c.tags??System.Array.Empty<string>()).Distinct().ToArray();
                    junction.branches.Add(data);index++;
                }
                snapshot.Add(junction);
            }
        }
    }
}

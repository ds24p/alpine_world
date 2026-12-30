using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace AdaptiveAR.Spatial
{
    public sealed class JunctionContextDetector : MonoBehaviour
    {
        public JunctionDataSource source;
        public Transform walker;
        [Tooltip("Scene configuration only; reusable logic has no fixed Alpine ID or world position.")]
        public string preferredJunctionId, preferredIncomingEdgeId;
        public bool restrictToPreferredJunction=true;
        public float activationDistance=20,exitDistance=28,maximumTrailLateralDistance=4,exitLateralDistance=9,pollInterval=.08f;
        public JunctionAnnotationData Current { get; private set; }
        public string IncomingEdgeId { get; private set; }
        public float TrailDistance { get; private set; }
        public float LastEnterDistance { get; private set; }
        public int EnterCount { get; private set; }
        public int ExitCount { get; private set; }
        public event Action Entered,Updated,Exited;
        float next;
        DestinationNavigation navigation;
        void Awake() => navigation = GetComponent<DestinationNavigation>();
        void Update(){if(Time.unscaledTime<next)return;next=Time.unscaledTime+pollInterval;Evaluate();}
        public void Evaluate()
        {
            if (navigation && navigation.Started && !restrictToPreferredJunction)
            {
                EvaluateRouteDecision();
                return;
            }
            if(!source||!walker)return;
            if(Current!=null)
            {
                Nearest(Current,out float arc,out float lateral,out _);TrailDistance=arc;
                if(arc>exitDistance||lateral>exitLateralDistance){Current=null;IncomingEdgeId=null;ExitCount++;Exited?.Invoke();}
                else Updated?.Invoke();
                return;
            }
            JunctionAnnotationData best=null;string incoming=null;float bestDistance=float.PositiveInfinity;
            foreach(var junction in source.Junctions)
            {
                if(restrictToPreferredJunction&&junction.id!=preferredJunctionId)continue;
                // Cheap rejection before projecting onto only the real incident polylines.
                if(Vector3.Distance(walker.position,junction.position)>activationDistance+maximumTrailLateralDistance+3)continue;
                Nearest(junction,out float arc,out float lateral,out string edge);
                if(arc<=activationDistance&&lateral<=maximumTrailLateralDistance&&arc<bestDistance){best=junction;incoming=edge;bestDistance=arc;}
            }
            if(best==null)return;Current=best;IncomingEdgeId=incoming;TrailDistance=LastEnterDistance=bestDistance;EnterCount++;Entered?.Invoke();
        }
        void EvaluateRouteDecision()
        {
            string junction = navigation.NextJunctionId;
            string incoming = navigation.NextJunctionIncomingEdgeId;
            float distance = navigation.DistanceToNextJunction;
            bool same = Current != null && Current.id == junction && IncomingEdgeId == incoming;
            if (same && distance <= exitDistance)
            {
                TrailDistance = distance;
                Updated?.Invoke();
                return;
            }

            if (Current != null)
            {
                Current = null;
                IncomingEdgeId = null;
                ExitCount++;
                Exited?.Invoke();
            }
            if (junction == null || distance > activationDistance) return;
            Current = BuildRouteDecision(navigation.Router, junction);
            if (Current == null) return;
            IncomingEdgeId = incoming;
            TrailDistance = LastEnterDistance = distance;
            EnterCount++;
            Entered?.Invoke();
        }

        public JunctionAnnotationData BuildRouteDecision(HikingRouter router, string id)
        {
            if (!router.IsDecisionJunction(id)) return null;
            var node = router.nodes[id];
            var authored = source ? source.Junctions.FirstOrDefault(data => data.id == id) : null;
            var result = new JunctionAnnotationData
            {
                id = id,
                name = node.name,
                position = node.position,
                semanticTags = authored?.semanticTags ?? Array.Empty<string>(),
                semanticContextIds = authored?.semanticContextIds ?? Array.Empty<string>()
            };
            foreach (var edge in router.Incident(id))
            {
                var metadata = authored?.branches.Find(branch => branch.edgeId == edge.id);
                bool outward = edge.from == id;
                result.branches.Add(new RouteAnnotationData
                {
                    edgeId = edge.id,
                    title = metadata?.title ?? "Trail branch",
                    destinationId = metadata?.destinationId,
                    difficulty = edge.difficulty == 0 ? "Easy" : edge.difficulty == 1 ? "Moderate" : "Difficult",
                    distanceMeters = edge.Length,
                    ascentMeters = edge.Ascent(id),
                    metricScope = "This trail segment",
                    provenance = "Validated routing edge " + edge.id,
                    semanticTags = metadata?.semanticTags ?? Array.Empty<string>(),
                    outwardPolyline = outward ? new List<Vector3>(edge.points) : edge.points.AsEnumerable().Reverse().ToList()
                });
            }
            return result;
        }

        void Nearest(JunctionAnnotationData junction,out float arc,out float lateral,out string edge)
        {
            arc=float.PositiveInfinity;lateral=float.PositiveInfinity;edge=null;
            foreach(var branch in junction.branches)
            {
                float d=TrailPolyline.Project(branch.outwardPolyline,walker.position,out float separation);
                // The configured incoming approach wins only when the player is actually on it.
                if(Current==null&&junction.id==preferredJunctionId&&branch.edgeId==preferredIncomingEdgeId&&separation<=maximumTrailLateralDistance){arc=d;lateral=separation;edge=branch.edgeId;return;}
                if(separation<lateral){lateral=separation;arc=d;edge=branch.edgeId;}
            }
        }
        public IEnumerable<RouteAnnotationData> Outgoing()
        {if(Current==null)yield break;foreach(var b in Current.branches)if(b.edgeId!=IncomingEdgeId)yield return b;}
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using Alpine.Expansion;
namespace Alpine.PhaseB
{
    [Serializable] public class SemanticContext
    {
        public string id,graphId,sourceLandmarkId,situationFamily;
        public string[] tags;
        public Vector3 position;
        public float radius=8;
    }
    [Serializable] public class WalkingSegment
    {
        public string id,from,to;
        public TrailDifficulty difficulty;
        public float walkingWidth,visualWidthMin,visualWidthMax,maximumGrade,maximumCrossGrade,maxCutFill;
        public List<Vector3> design=new List<Vector3>();
        public List<string> sourceRequests=new List<string>();
        public bool complete;
        public string reviewReason;
    }
    [Serializable] public class RouteReview
    {public string id,from,to,reason;public TrailDifficulty assignedDifficulty;}
    [Serializable] public class NavigationBoard
    {
        public string id,junctionId,destinationId,firstEdge;
        public Vector3 direction,postPosition;
        public float distance,ascent;
        public int minutes;
        public TrailDifficulty difficulty;
    }
    public class HikingNetwork : MonoBehaviour
    {
        public HikingNetworkSettings settings;
        public ExpandedWorld world;
        public TrailGraph graph;
        public string startNodeId,sourceGeographyHash,geometryHash;
        public List<WalkingSegment> segments=new List<WalkingSegment>();
        public List<RouteReview> unresolved=new List<RouteReview>();
        public List<SemanticContext> contexts=new List<SemanticContext>();
        public List<NavigationBoard> boards=new List<NavigationBoard>();
        public List<string> majorDestinations=new List<string>();
        public bool drawSafeCorridors;
        // Query-only integration seam: no event detection, adaptation or AR presentation.
        public IEnumerable<SemanticContext> ContextsNear(Vector3 p,float distance)
        {foreach(var c in contexts)if((c.position-p).sqrMagnitude<=Mathf.Pow(distance+c.radius,2))yield return c;}
        void OnDrawGizmosSelected()
        {
            if(!drawSafeCorridors)return;Gizmos.color=new Color(.2f,.8f,1,.5f);
            foreach(var s in segments)for(int i=1;i<s.design.Count;i+=4){var p=s.design[i];var d=(p-s.design[i-1]).normalized;var side=Vector3.Cross(Vector3.up,d)*s.walkingWidth*.5f;Gizmos.DrawLine(p-side,p+side);}
        }
    }
}

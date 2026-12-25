using System;
using System.Collections.Generic;
using UnityEngine;
namespace AdaptiveAR.Spatial
{
    [Serializable] public sealed class RouteAnnotationData
    {
        public string edgeId, destinationId, title, difficulty, provenance, metricScope;
        public string contextDescription;
        public List<Vector3> outwardPolyline = new List<Vector3>();
        public bool hasDestinationMetrics, requiresReview;
        public float distanceMeters, ascentMeters;
        public int walkingMinutes;
        public string[] semanticTags=Array.Empty<string>();
    }
    [Serializable] public sealed class JunctionAnnotationData
    {
        public string id, name;
        public Vector3 position;
        public string[] semanticTags=Array.Empty<string>(),semanticContextIds=Array.Empty<string>();
        public List<RouteAnnotationData> branches = new List<RouteAnnotationData>();
    }
    public abstract class JunctionDataSource : MonoBehaviour
    {
        public abstract IReadOnlyList<JunctionAnnotationData> Junctions { get; }
        public virtual IReadOnlyList<Renderer> SignRenderers => Array.Empty<Renderer>();
        public abstract void RefreshReadOnlySnapshot();
    }
    public static class TrailPolyline
    {
        public static float Length(IReadOnlyList<Vector3> p) { float d=0;for(int i=1;i<p.Count;i++)d+=Vector3.Distance(p[i-1],p[i]);return d; }
        public static Vector3 Sample(IReadOnlyList<Vector3> p,float distance,out Vector3 tangent)
        {
            tangent=Vector3.forward;if(p.Count==0)return Vector3.zero;
            for(int i=1;i<p.Count;i++){Vector3 delta=p[i]-p[i-1];float length=delta.magnitude;if(length<.0001f)continue;if(distance<=length){tangent=delta/length;return p[i-1]+tangent*Mathf.Max(0,distance);}distance-=length;tangent=delta/length;}
            return p[p.Count-1];
        }
        public static float Project(IReadOnlyList<Vector3> p,Vector3 position,out float lateral)
        {
            float arc=0,best=0; lateral=float.PositiveInfinity;
            for(int i=1;i<p.Count;i++){Vector3 delta=p[i]-p[i-1];float length=delta.magnitude;if(length<.0001f)continue;float t=Mathf.Clamp01(Vector3.Dot(position-p[i-1],delta)/(length*length));float distance=Vector3.Distance(position,p[i-1]+delta*t);if(distance<lateral){lateral=distance;best=arc+length*t;}arc+=length;}return best;
        }
    }
}

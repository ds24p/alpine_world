using System.Collections.Generic;
using UnityEngine;
using AdaptiveAR.Exploration;
namespace AdaptiveAR.Spatial
{
    /// <summary>Filters proposed horizontal displacement before CharacterController collision. No position snapping.</summary>
    public sealed class TrailMovementConstraint:MonoBehaviour,IHorizontalMovementConstraint
    {
        public HikingRoutingSource source;
        public bool constraintEnabled=true,drawDevelopmentCorridor;
        [Min(.7f)]public float fallbackCorridorWidth=2;
        [Min(0)]public float boundaryTolerance=.035f;
        [Min(.1f)]public float junctionTransitionRadius=2;
        public bool useSourceWalkingWidths=true;
        public string ActiveEdgeId=>active?.id;public bool Bound=>active!=null;
        HikingRouteEdge active;readonly List<HikingRouteEdge> allowed=new List<HikingRouteEdge>();
        static Vector2 Flat(Vector3 p)=>new Vector2(p.x,p.z);
        public static float Project(HikingRouteEdge edge,Vector3 p,out Vector3 closest,out Vector3 tangent,out float arc)
        {
            float best=float.PositiveInfinity,run=0;closest=p;tangent=Vector3.forward;arc=0;
            for(int i=1;i<edge.points.Count;i++){Vector2 a=Flat(edge.points[i-1]),b=Flat(edge.points[i]),d=b-a;float length=d.magnitude;if(length<.00001f)continue;float t=Mathf.Clamp01(Vector2.Dot(Flat(p)-a,d)/(length*length));Vector3 q=Vector3.Lerp(edge.points[i-1],edge.points[i],t);float distance=Vector2.Distance(Flat(q),Flat(p));if(distance<best){best=distance;closest=q;tangent=new Vector3(d.x,0,d.y)/length;arc=run+t*length;}run+=length;}return best;
        }
        float Radius(HikingRouteEdge e,float capsule)=>Mathf.Max(0,(useSourceWalkingWidths&&e.walkingWidth>0?e.walkingWidth:fallbackCorridorWidth)*.5f-capsule-boundaryTolerance);
        public bool Rebind(Vector3 position,float capsuleRadius=.32f)
        {
            active=null;float best=float.PositiveInfinity;foreach(var e in source.Edges){if(!e.usable)continue;float d=Project(e,position,out var p,out _,out _);if(Mathf.Abs(p.y-position.y)>2||d>Radius(e,capsuleRadius)+.05f||d>=best)continue;active=e;best=d;}return active!=null;
        }
        void Candidates(Vector3 p)
        {
            allowed.Clear();allowed.Add(active);Project(active,p,out _,out _,out float arc);float length=0;for(int i=1;i<active.points.Count;i++)length+=Vector2.Distance(Flat(active.points[i-1]),Flat(active.points[i]));
            bool nearFrom=arc<=junctionTransitionRadius,nearTo=length-arc<=junctionTransitionRadius;if(!nearFrom&&!nearTo)return;
            foreach(var e in source.Edges)if(e.usable&&e.id!=active.id&&(nearFrom&&(e.from==active.from||e.to==active.from)||nearTo&&(e.from==active.to||e.to==active.to)))allowed.Add(e);
        }
        bool Inside(Vector3 p,float capsule,out HikingRouteEdge bestEdge,out Vector3 tangent)
        {bestEdge=null;tangent=Vector3.zero;float best=float.PositiveInfinity;foreach(var e in allowed){float d=Project(e,p,out var closest,out var t,out _);if(d<=Radius(e,capsule)+.0001f&&Mathf.Abs(closest.y-p.y)<2&&d<best){best=d;bestEdge=e;tangent=t;}}return bestEdge!=null;}
        Vector3 Clip(Vector3 origin,Vector3 delta,float radius)
        {
            int samples=Mathf.Max(1,Mathf.CeilToInt(delta.magnitude/.1f));float last=0;
            for(int i=1;i<=samples;i++){float t=(float)i/samples;if(Inside(origin+delta*t,radius,out _,out _)){last=t;continue;}float low=last,high=t;for(int j=0;j<10;j++){float mid=(low+high)*.5f;if(Inside(origin+delta*mid,radius,out _,out _))low=mid;else high=mid;}return delta*low;}return delta;
        }
        public Vector3 Constrain(Vector3 position,Vector3 displacement,float capsuleRadius)
        {
            displacement.y=0;if(!constraintEnabled)return displacement;if(active==null&&!Rebind(position,capsuleRadius))return Vector3.zero;
            Candidates(position);Vector3 clipped=Clip(position,displacement,capsuleRadius);
            // Preserve a component parallel to the corridor, never a jump to a nearby disconnected polyline.
            if((clipped-displacement).sqrMagnitude>.000001f){Project(active,position+clipped,out _,out var tangent,out _);Vector3 remaining=Vector3.Project(displacement-clipped,tangent);clipped+=Clip(position+clipped,remaining,capsuleRadius);}
            if(Inside(position+clipped,capsuleRadius,out var next,out _))active=next;return clipped;
        }
        void OnDrawGizmosSelected(){if(!drawDevelopmentCorridor||!source)return;Gizmos.color=Color.cyan;foreach(var e in source.Edges)if(e.usable)for(int i=1;i<e.points.Count;i+=8){Vector3 t=(e.points[i]-e.points[i-1]).normalized,s=Vector3.Cross(Vector3.up,t)*(e.walkingWidth>0?e.walkingWidth:fallbackCorridorWidth)*.5f;Gizmos.DrawLine(e.points[i]-s,e.points[i]+s);}}
    }
}

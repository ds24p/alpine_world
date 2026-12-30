using UnityEngine;
namespace AdaptiveAR.Spatial
{
    public sealed class SpatialAnnotationPlacement : MonoBehaviour
    {
        [Range(4,8)] public float anchorDistance=6;
        [Range(1.5f,2.5f)] public float heightAboveSurface=2;
        public LayerMask surfaceMask=Physics.DefaultRaycastLayers;
        public Transform ignoredPlayer;
        public Vector3 Position(RouteAnnotationData route,out Vector3 surface,out Vector3 tangent,out bool resolved)
        {
            float distance = Mathf.Min(anchorDistance, TrailPolyline.Length(route.outwardPolyline) * .5f);
            Vector3 point=TrailPolyline.Sample(route.outwardPolyline,distance,out tangent);surface=point;resolved=false;
            var hits=Physics.RaycastAll(point+Vector3.up*6,Vector3.down,14,surfaceMask,QueryTriggerInteraction.Ignore);float best=float.PositiveInfinity;
            foreach(var hit in hits){if(!(hit.collider is TerrainCollider))continue;if(hit.distance<best){best=hit.distance;surface=hit.point;resolved=true;}}
            return surface+Vector3.up*heightAboveSurface;
        }
    }
}

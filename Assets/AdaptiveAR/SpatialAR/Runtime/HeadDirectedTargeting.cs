using UnityEngine;
using UnityEngine.UI;
namespace AdaptiveAR.Spatial
{
    [DefaultExecutionOrder(100)] public sealed class HeadDirectedTargeting : MonoBehaviour
    {
        public SpatialAnnotationPresenter presentation;
        public SpatialRouteLabel Target {get;private set;}
        ARInputRouter input;
        void Awake() => input = GetComponent<ARInputRouter>();
        void LateUpdate(){Evaluate();}
        public void Evaluate()
        {
            Target=null;float nearest=float.PositiveInfinity;
            Ray ray = default;
            bool interactive = input && input.TryGetPointerRay(presentation.viewer, out ray);
            foreach(var v in presentation.Labels)
            {
                if(!interactive||!v.root.activeInHierarchy||!v.visible||!v.panel.gameObject.activeInHierarchy)continue;var plane=new Plane(v.panel.forward,v.panel.position);
                if(!plane.Raycast(ray,out float distance)||distance>=nearest)continue;Vector3 local=v.panel.InverseTransformPoint(ray.GetPoint(distance));if(!v.panel.rect.Contains(new Vector2(local.x,local.y)))continue;Target=v;nearest=distance;
            }
            foreach(var v in presentation.Labels)if(v.root.activeSelf)v.SetTarget(v==Target,presentation.opacity);
        }
        void OnDisable() => Target = null;
    }
}

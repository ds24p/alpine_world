using UnityEngine;
namespace AdaptiveAR.Spatial
{
    [DefaultExecutionOrder(150)]public sealed class EnvironmentalGazeTargeting:MonoBehaviour
    {
        public UnifiedInformationPresenter information;public HeadDirectedTargeting routes;public RouteDetailCard details;public DestinationNavigation navigation;
        public UnifiedInformationPresenter.EnvironmentTarget Target{get;private set;}
        public bool CanInspect=>navigation.Started&&!navigation.ModalOpen&&navigation.context.Current==null&&!navigation.ComparisonOpen&&navigation.DistanceToNextJunction>information.approachSuppressionDistance;
        void LateUpdate()
        {
            if(!CanInspect&&details.EnvironmentId!=null)details.Close();Target=null;
            if(CanInspect&&!details.IsOpen&&routes.Target==null&&Cursor.lockState==CursorLockMode.Locked){var ray=new Ray(information.viewer.transform.position,information.viewer.transform.forward);float nearest=float.PositiveInfinity;foreach(var candidate in information.EnvironmentTargets){if(!candidate.panel.gameObject.activeSelf)continue;var plane=new Plane(candidate.panel.forward,candidate.panel.position);if(!plane.Raycast(ray,out float distance)||distance>=nearest)continue;Vector3 local=candidate.panel.InverseTransformPoint(ray.GetPoint(distance));if(!candidate.panel.rect.Contains(new Vector2(local.x,local.y)))continue;nearest=distance;Target=candidate;}}
            foreach(var candidate in information.EnvironmentTargets){bool peak=candidate.data.informationCategory==InformationCategory.Peak;candidate.hint.text=candidate==Target?"E · Details":peak?"Aim + E · Summit details":"";candidate.background.color=new Color(.025f,.075f,.08f,peak?(candidate==Target?.82f:.66f):candidate==Target?.23f:.10f);}
        }
        public bool SelectTarget(){if(Target==null||!CanInspect)return false;return information.InspectLandmark(Target.data.id);}
    }
}


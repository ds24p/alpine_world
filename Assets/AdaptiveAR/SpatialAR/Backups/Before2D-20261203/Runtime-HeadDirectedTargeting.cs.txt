using UnityEngine;
using UnityEngine.UI;
namespace AdaptiveAR.Spatial
{
    [DefaultExecutionOrder(100)] public sealed class HeadDirectedTargeting : MonoBehaviour
    {
        public SpatialAnnotationPresenter presentation;
        public SpatialRouteLabel Target {get;private set;}
        public bool showTargetPoint=true;
        [Range(1,3)] public float targetPointPixels=2;
        RectTransform dot;
        void Awake(){dot=MinimalARWidgets.Panel("Subtle gaze point",presentation.viewer.transform,new Vector2(4,4),new Color(.65f,.85f,.8f,.45f),out _);dot.localPosition=Vector3.forward;dot.localRotation=Quaternion.identity;dot.localScale=Vector3.one*.0015f;}
        void LateUpdate(){Evaluate();}
        public void Evaluate()
        {
            Target=null;float nearest=float.PositiveInfinity;var ray=new Ray(presentation.viewer.transform.position,presentation.viewer.transform.forward);bool any=false;
            bool interactive=Cursor.lockState==CursorLockMode.Locked&&!(presentation.details&&presentation.details.IsOpen);
            foreach(var v in presentation.Labels)
            {
                if(!v.root.activeSelf||!v.visible)continue;any=true;if(!interactive)continue;var plane=new Plane(v.panel.forward,v.panel.position);
                if(!plane.Raycast(ray,out float distance)||distance>=nearest)continue;Vector3 local=v.panel.InverseTransformPoint(ray.GetPoint(distance));if(!v.panel.rect.Contains(new Vector2(local.x,local.y)))continue;Target=v;nearest=distance;
            }
            foreach(var v in presentation.Labels)if(v.root.activeSelf)v.SetTarget(v==Target,presentation.opacity);
            if(dot){dot.gameObject.SetActive(showTargetPoint&&Target!=null&&interactive);float perPixel=2*Mathf.Tan(presentation.viewer.fieldOfView*.5f*Mathf.Deg2Rad)/Mathf.Max(1,presentation.viewer.pixelHeight);dot.localScale=Vector3.one*(targetPointPixels*perPixel/4);}
        }
        void OnDisable(){if(dot)dot.gameObject.SetActive(false);Target=null;}
        void OnDestroy(){if(dot)Destroy(dot.gameObject);}
    }
}

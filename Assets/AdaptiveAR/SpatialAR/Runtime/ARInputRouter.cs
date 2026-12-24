using AdaptiveAR.Exploration;
using UnityEngine;
using UnityEngine.InputSystem;
namespace AdaptiveAR.Spatial
{
    [DefaultExecutionOrder(200)] public sealed class ARInputRouter : MonoBehaviour
    {
        public HikingFirstPersonController motor;
        public HeadDirectedTargeting targeting;
        public RouteDetailCard details;
        public DestinationNavigation navigation;
        public EnvironmentalGazeTargeting environment;
        void LateUpdate()
        {
            var keys=Keyboard.current;if(keys==null||navigation&&navigation.ModalOpen)return;
            if(details.EnvironmentId!=null){if(keys.rightArrowKey.wasPressedThisFrame)details.PageEnvironment(1);if(keys.leftArrowKey.wasPressedThisFrame)details.PageEnvironment(-1);}
            if(environment&&environment.CanInspect&&keys.hKey.wasPressedThisFrame){environment.information.InspectWeather();return;}
            if(navigation&&navigation.ComparisonOpen){if(keys.digit1Key.wasPressedThisFrame){navigation.ContinueSelected();return;}if(keys.digit2Key.wasPressedThisFrame){navigation.ViewAlternative();return;}if(keys.digit3Key.wasPressedThisFrame){navigation.AcceptAlternative();return;}}
            if(navigation&&keys.rKey.wasPressedThisFrame&&details.IsOpen&&details.Selected!=null){string edge=details.Selected.edgeId;details.Close();navigation.ChooseBranch(edge);return;}
            if(navigation&&keys.vKey.wasPressedThisFrame){navigation.RequestComparison();return;}
            if(keys.escapeKey.wasPressedThisFrame){HandleEscape();return;}
            if(keys.eKey.wasPressedThisFrame&&Cursor.lockState==CursorLockMode.Locked){if(details.IsOpen){details.Recenter();if(details.EnvironmentId!=null)navigation.log.RecordOnDemand("ENVIRONMENT_DETAIL_RECENTER",details.EnvironmentId,details.EnvironmentCategory.ToString(),null);else if(navigation)navigation.DetailRecentered();}else SelectTarget();}
        }
        public bool SelectTarget(){if(targeting.Target!=null){details.Open(targeting.Target.data);return true;}return environment&&environment.SelectTarget();}
        public void HandleEscape(){if(navigation&&navigation.ComparisonOpen)navigation.ContinueSelected();else if(details.IsOpen)details.Close();else motor.ReleaseCursor();}
    }
}

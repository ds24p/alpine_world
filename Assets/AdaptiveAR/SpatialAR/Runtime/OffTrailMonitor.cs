using System;
using UnityEngine;
using UnityEngine.UI;
namespace AdaptiveAR.Spatial
{
    /// <summary>Horizontal completed-corridor membership, independent of decorative physics colliders.</summary>
    [DefaultExecutionOrder(10)] public sealed class OffTrailMonitor:MonoBehaviour
    {
        public DestinationNavigation navigation;
        public float departureMargin=.65f,returnMargin=.15f,stabilizationSeconds=.4f,pollSeconds=.1f;
        public bool IsOffTrail{get;private set;}public bool WarningDisplayed=>panel&&panel.gameObject.activeSelf;
        public RectTransform WarningPanel=>panel;
        public string WarningText => text ? text.text : null;
        public float CorridorDistance{get;private set;}public float OffTrailDuration=>IsOffTrail?Time.unscaledTime-departed:0;
        public Vector3 NearestPoint{get;private set;}public string NearestEdge{get;private set;}
        public bool ReturnGuidanceAvailable{get;private set;}public Vector3 ReturnPoint{get;private set;}
        public bool OnUnvalidatedPath { get; private set; }
        public event Action StateChanged;
        string recoveryEdgeId, recoveryDestinationId;
        bool recoveryConnected;
        float next,pendingSince,departed;bool pending;RectTransform panel;Text text;
        void Start(){panel=MinimalARWidgets.Panel("Off-trail safety warning",Camera.main.transform,new Vector2(650,100),new Color(.25f,.015f,.02f,.88f),out _);text=MinimalARWidgets.Text("Off trail",panel,new Vector2(620,90),Vector2.zero,28,Color.white,TextAnchor.MiddleCenter);panel.gameObject.SetActive(false);}
        void Update(){if(Time.unscaledTime<next)return;next=Time.unscaledTime+pollSeconds;Evaluate(Time.unscaledTime);}
        public void Evaluate(float now)
        {
            if(!navigation||!navigation.Started)return;
            float best=float.PositiveInfinity;HikingRouteEdge nearest=null;Vector3 point=transform.position;
            Vector3 player = navigation.motor.transform.position;
            bool nearUnvalidatedPath = false;
            foreach(var e in navigation.Router.edges.Values)
            {
                if(e.points.Count<2 || !e.usable && string.IsNullOrEmpty(e.review)) continue;
                float center=TrailMovementConstraint.Project(e,player,out var q,out _,out _);
                float separation=Mathf.Max(0,center-Mathf.Max(.35f,e.walkingWidth*.5f));
                if (!e.usable)
                {
                    if (separation <= returnMargin && Mathf.Abs(q.y-player.y) < 2f) nearUnvalidatedPath = true;
                    continue;
                }
                if(Mathf.Abs(q.y-player.y)<2f&&separation<best){best=separation;nearest=e;point=q;}
            }
            CorridorDistance=best;NearestPoint=point;NearestEdge=nearest?.id;
            OnUnvalidatedPath = best > departureMargin && nearUnvalidatedPath;
            bool desired=IsOffTrail?best>returnMargin:best>departureMargin;
            if(desired!=pending){pending=desired;pendingSince=now;}
            if(desired!=IsOffTrail&&now-pendingSince>=stabilizationSeconds){IsOffTrail=desired;if(desired)departed=now;StateChanged?.Invoke();navigation.EvaluateProgress();UpdateWarning();navigation.log.RecordTrail(desired?"TRAIL_DEPARTURE":"TRAIL_RETURN",best,desired?0:now-departed,WarningDisplayed,NearestEdge);}
            ReturnGuidanceAvailable=false;
            if(IsOffTrail&&!OnUnvalidatedPath&&nearest!=null){
                // A network connection is verified, but a straight bearing is never described as a walkable route.
                if (recoveryEdgeId != nearest.id || recoveryDestinationId != navigation.destinationId)
                {
                    recoveryEdgeId = nearest.id;
                    recoveryDestinationId = navigation.destinationId;
                    recoveryConnected = navigation.Router.Find(nearest.from, recoveryDestinationId) != null ||
                        navigation.Router.Find(nearest.to, recoveryDestinationId) != null;
                }
                if(recoveryConnected){ReturnPoint=point;ReturnGuidanceAvailable=true;}
            }
            UpdateWarning();
        }
        public void UpdateWarning(){if(!panel)return;panel.gameObject.SetActive(IsOffTrail&&navigation.Started&&!navigation.ModalOpen);if(!panel.gameObject.activeSelf)return;var cam=Camera.main;panel.position=cam.ViewportToWorldPoint(new Vector3(.5f,.22f,1.4f));panel.rotation=cam.transform.rotation;float pixel=2*1.4f*Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f)/cam.pixelHeight;panel.localScale=Vector3.one*pixel*.65f;
            text.text=OnUnvalidatedPath ? "<b>Unvalidated path</b>\n<size=21>Use a completed trail to resume navigation</size>" :
                "<b>Off trail — return to the marked path</b>"+(ReturnGuidanceAvailable?"\n<size=21>"+UnifiedInformationRules.RelativeArrow(cam.transform,ReturnPoint-navigation.motor.transform.position)+" Bearing to trail · "+Vector3.Distance(ReturnPoint,navigation.motor.transform.position).ToString("F0")+" m · straight-line bearing (not a route)</size>":"");}
        void OnDestroy(){if(panel)Destroy(panel.gameObject);}
    }
}

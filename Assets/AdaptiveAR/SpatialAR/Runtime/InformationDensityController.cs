using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
namespace AdaptiveAR.Spatial
{
    public enum HikingExperimentMode{Manual,Automatic,UserCorrectableAutomatic}
    [Serializable]public struct DensityContext{public bool nearJunction,comparison,offTrail,routeDeviation,arrived;public int mood,fatigue,preferenceOffset;public float junctionDistance;public string destination;}
    public static class HikingDensityPolicy
    {
        // Explicit research hypotheses; self-reported mood/fatigue are not cognitive-load measurements.
        public static int Decide(DensityContext c,int highFatigue,out string reason)
        {
            // Mood: 1 very negative -> 5 very positive. Fatigue: 1 not tired -> 5 extremely tired.
            int level=3;reason="Calm walking baseline 3";
            if(c.mood<=2){level--;reason+="; lower reported mood reduces optional information";}else if(c.mood>=4){level++;reason+="; positive reported mood permits more optional information";}
            if(c.fatigue>=highFatigue){level-=c.fatigue==5?2:1;reason+="; high reported fatigue reduces optional environmental information";}
            if(c.preferenceOffset!=0){level+=c.preferenceOffset;reason+="; repeated accepted corrections add session preference "+c.preferenceOffset;}
            level=Mathf.Clamp(level,1,5);
            if(c.offTrail){level=2;reason+="; off-trail: retain destination and return bearing, reduce optional information";}
            else if(c.comparison){level=4;reason+="; route comparison requires navigation metrics";}
            else if(c.nearJunction){level=Mathf.Max(3,level);reason+="; junction approach/decision requires at least navigation level 3";}
            else if(c.routeDeviation){level=3;reason+="; route deviation requires navigation context";}
            else if(c.arrived){level=2;reason+="; arrival reduces optional information";}
            return level;
        }
    }
    public sealed class InformationDensityController:MonoBehaviour
    {
        public DestinationNavigation navigation;public HikingResearchLog log;
        public UnifiedInformationPresenter presentation;
        public HikingExperimentMode mode=HikingExperimentMode.UserCorrectableAutomatic;
        [Range(1,5)]public int initialLevel=2;
        public float manualOverrideSeconds=45,automaticCooldownSeconds=8,contextHoldSeconds=1.5f,approachEnterMeters=35,approachExitMeters=45,scrollCooldownSeconds=.15f;
        [Tooltip("Accumulated wheel ticks, in normalized Input System units.")]public float gestureThreshold=.8f,gestureQuietSeconds=.22f,gestureConfirmationSeconds=1.5f;
        [Range(1,5)]public int highFatigueThreshold=4;
        public int Level{get;private set;}=2;public float OverrideUntil{get;private set;}public bool OverrideActive=>mode==HikingExperimentMode.UserCorrectableAutomatic&&Time.unscaledTime<OverrideUntil;
        public int CandidateDensity{get;private set;}=2;public string DecisionExplanation{get;private set;}="Awaiting initial self-report";public string NavigationContext{get;private set;}="PRE_HIKE";
        readonly Queue<int> acceptedDirections=new Queue<int>();
        public int AcceptedCorrectionCount=>acceptedDirections.Count;
        public float SessionPreferenceEstimate{get{int sum=0;foreach(int value in acceptedDirections)sum+=value;return acceptedDirections.Count==0?0:(float)sum/acceptedDirections.Count;}}
        public int SessionPreferenceOffset=>acceptedDirections.Count>=3&&Mathf.Abs(SessionPreferenceEstimate)>=.6f?Math.Sign(SessionPreferenceEstimate):0;
        public string Feedback{get;private set;}public float FeedbackUntil{get;private set;}
        public string ParticipantFeedback{get;private set;}public float ParticipantFeedbackUntil{get;private set;}
        public event Action Changed;
        float nextScroll,nextDecision,candidateSince,nextPolicyPoll;int candidate=-1;string lastPolicy;bool approaching,lastAutomatic;
        float gestureAccum,lastGestureInput=float.NegativeInfinity;int gestureDirection;bool gestureLatched;
        void Awake(){Level=Mathf.Clamp(initialLevel,1,5);}
        void Update()
        {
            if(!navigation||!navigation.Started||navigation.ModalOpen)return;
            if(Mouse.current!=null)
            {
                float raw=Mouse.current.scroll.ReadValue().y;
                if(Mathf.Abs(raw)>.001f)
                {
                    float normalized=NormalizeWheel(raw);
                    log.Record("DENSITY_SCROLL_INPUT","raw="+raw+"; normalized="+normalized+"; behavior="+InputSystem.settings.scrollDeltaBehavior+"; focus="+Application.isFocused+"; cursor="+Cursor.lockState);
                    if(Cursor.lockState==CursorLockMode.Locked&&Application.isFocused)ProcessScroll(normalized,Time.unscaledTime);
                    else log.Record("MANUAL_DENSITY_GESTURE_REJECTED","Gameplay focus/cursor unavailable");
                }
            }
            if(Time.unscaledTime>=nextPolicyPoll){nextPolicyPoll=Time.unscaledTime+.2f;TickPolicy();}
        }
        public static float NormalizeWheel(float raw)=>InputSystem.settings.scrollDeltaBehavior==InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange&&(Application.platform==RuntimePlatform.WindowsPlayer||Application.platform==RuntimePlatform.WindowsEditor)?raw/120f:raw;
        public void ManualStep(int direction)
        {
            if(mode==HikingExperimentMode.Automatic){Feedback="Automatic condition · manual correction disabled";FeedbackUntil=Time.unscaledTime+2;log.Record("MANUAL_DENSITY_UNAVAILABLE");return;}
            int previous=Level;Level=Mathf.Clamp(Level+Math.Sign(direction),1,5);if(Level==previous)return;
            if(mode==HikingExperimentMode.UserCorrectableAutomatic){acceptedDirections.Enqueue(Math.Sign(Level-previous));if(acceptedDirections.Count>8)acceptedDirections.Dequeue();log.Record("SESSION_PREFERENCE_UPDATED","Accepted corrections="+AcceptedCorrectionCount+"; mean direction="+SessionPreferenceEstimate+"; density offset="+SessionPreferenceOffset);}
            ParticipantFeedback=LevelIndicator(Level);ParticipantFeedbackUntil=Time.unscaledTime+gestureConfirmationSeconds;
            bool correction=mode==HikingExperimentMode.UserCorrectableAutomatic&&(lastAutomatic||OverrideActive);OverrideUntil=Time.unscaledTime+manualOverrideSeconds;lastAutomatic=false;Feedback="You set detail level "+Level;FeedbackUntil=Time.unscaledTime+3;Changed?.Invoke();presentation?.RefreshPresentation();log.RecordDensityChange("MANUAL_DENSITY_CORRECTION","manual","Temporary override "+manualOverrideSeconds+" seconds",previous,correction);
        }
        public static string LevelIndicator(int level)=>new string('●',level)+new string('○',5-level)+"   "+level+"/5";
        public bool ProcessScroll(float delta,float now)
        {
            if(now-lastGestureInput>=gestureQuietSeconds){gestureAccum=0;gestureLatched=false;gestureDirection=0;}
            if(Mathf.Abs(delta)<.01f)return false;int sign=Math.Sign(delta);if(gestureDirection!=0&&sign!=gestureDirection){gestureAccum=0;gestureLatched=false;}gestureDirection=sign;lastGestureInput=now;
            if(gestureLatched||now<nextScroll){log.Record("MANUAL_DENSITY_GESTURE_REJECTED",gestureLatched?"Same gesture burst":"Gesture cooldown");return false;}gestureAccum+=delta;if(Mathf.Abs(gestureAccum)<gestureThreshold){log.Record("MANUAL_DENSITY_GESTURE_PENDING","Accumulating normalized wheel delta="+gestureAccum);return false;}gestureLatched=true;nextScroll=now+scrollCooldownSeconds;int previous=Level;log.Record("MANUAL_DENSITY_GESTURE",sign>0?"Forward temple swipe (scroll up)":"Backward temple swipe (scroll down)",null,previous);ManualStep(sign);bool accepted=Level!=previous;log.Record(accepted?"MANUAL_DENSITY_GESTURE_ACCEPTED":"MANUAL_DENSITY_GESTURE_REJECTED",mode==HikingExperimentMode.Automatic?"Automatic mode policy":accepted?(sign>0?"Forward temple swipe (scroll up)":"Backward temple swipe (scroll down)"):"Density bound",null,previous);return accepted;
        }
        #if UNITY_EDITOR
        public void SetDeveloperLevel(int value){int previous=Level;Level=Mathf.Clamp(value,1,5);if(mode==HikingExperimentMode.UserCorrectableAutomatic)OverrideUntil=Time.unscaledTime+manualOverrideSeconds;Changed?.Invoke();log.RecordDensityChange("DEVELOPER_DENSITY_SELECTION","developer","Scenario tester",previous,false);}
        #endif
        public void TickPolicy()
        {
            float distance=navigation.DistanceToNextJunction;approaching=approaching?distance<=approachExitMeters:distance<=approachEnterMeters;
            var c=new DensityContext{nearJunction=approaching||navigation.context.Current!=null,comparison=navigation.ComparisonOpen,offTrail=navigation.OffTrail,routeDeviation=navigation.OffPlannedRoute,arrived=navigation.Completed,mood=navigation.Mood,fatigue=navigation.Fatigue,preferenceOffset=SessionPreferenceOffset,junctionDistance=distance,destination=navigation.destinationId};
            int proposed=HikingDensityPolicy.Decide(c,highFatigueThreshold,out string reason);
            CandidateDensity=proposed;DecisionExplanation=reason;NavigationContext=c.offTrail?"OFF_TRAIL":c.comparison?"ROUTE_COMPARISON":c.nearJunction?"JUNCTION_APPROACH_OR_DECISION":c.routeDeviation?"ROUTE_DEVIATION":c.arrived?"ARRIVAL":"CALM_WALKING";
            if(candidate!=proposed){candidate=proposed;candidateSince=Time.unscaledTime;}
            if(Time.unscaledTime-candidateSince<contextHoldSeconds||Time.unscaledTime<nextDecision)return;
            // Log each stable policy decision/override disposition once, not every frame.
            string decisionKey=proposed+"|"+OverrideActive+"|"+mode+"|"+c.mood+"|"+c.fatigue+"|"+NavigationContext+"|"+SessionPreferenceOffset;
            if(lastPolicy!=decisionKey){log.Record("AUTOMATIC_DENSITY_DECISION",reason+"; proposed="+proposed+"; distance="+distance.ToString("F1",System.Globalization.CultureInfo.InvariantCulture)+"; "+(mode==HikingExperimentMode.Manual?"manual condition, not applied":OverrideActive?"manual override respected":"eligible"));lastPolicy=decisionKey;}
            if(mode==HikingExperimentMode.Manual||OverrideActive||Level==proposed)return;
            int previous=Level;Level=proposed;ParticipantFeedbackUntil=0;lastAutomatic=true;nextDecision=Time.unscaledTime+automaticCooldownSeconds;if(navigation.Mood>2){Feedback=reason;FeedbackUntil=Time.unscaledTime+3;}Changed?.Invoke();presentation?.RefreshPresentation();log.RecordDensityChange("AUTOMATIC_DENSITY_CHANGE","automatic",reason,previous,false);
        }
    }
    public static class DensityContentRules
    {
        public static string Primary(int level,bool recommended,string destination,string branchName)=>level==1?(recommended?"Follow this trail":"Trail option"):recommended?destination:branchName;
        public static string Secondary(int level,RouteAnnotationData d)
        {
            if(level<3)return "";string text=(d.distanceMeters/1000).ToString("F2")+" km · "+d.walkingMinutes+" min";
            if(level>=4)text+="\n"+d.difficulty+" · +"+d.ascentMeters.ToString("F0")+" m";
            if(level>=5&&!string.IsNullOrEmpty(d.contextDescription))text+="\n"+d.contextDescription;return text;
        }
    }
}


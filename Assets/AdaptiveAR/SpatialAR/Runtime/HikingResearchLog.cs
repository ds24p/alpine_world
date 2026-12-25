using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace AdaptiveAR.Spatial
{
    [Serializable]public sealed class HikingResearchEvent
    {
        public int schemaVersion=4;public string sessionId,timestamp,eventType,scenarioId,destinationId,context,junctionId,edgeId,reason,mode,changeSource;
        public bool developerTriggered,manualOverrideActive;public float manualOverrideRemainingSeconds;
        public PresentedInformationSnapshot presentedInformation;
        public string targetedLandmarkId,targetCategory,dataProvenance,accessType;
        public string trailContext, physicalActivity; public bool hasPerceivedFatigue;
        public int fatigue,previousDensity,density;public bool overridesAutomatic;public float remainingMeters;public string[] routeEdges;
        public float nearestCorridorDistance,offTrailDurationSeconds;public bool offTrailWarningDisplayed;
        public DensityLevels appliedLevels,candidateLevels; public float environmentOverrideSeconds, trailOverrideSeconds;
        public string densityCategory; public int newDensity; public bool accepted;public string adaptationExplanation,adaptationContext;
    }
    [DefaultExecutionOrder(300)]public sealed class HikingResearchLog:MonoBehaviour
    {
        public bool loggingEnabled=true;public string relativeDirectory="AdaptiveARResearch";
        public string SessionId{get;private set;}public string FilePath{get;private set;}public int EventCount{get;private set;}
        public DestinationNavigation navigation;public InformationDensityController density;
        public bool DeveloperEventScope{get;set;}
        readonly List<HikingResearchEvent> pendingDensity=new List<HikingResearchEvent>();
        StreamWriter writer;bool ended;
        public void Begin(){if(SessionId!=null)return;SessionId=Guid.NewGuid().ToString("N");if(loggingEnabled)try{string directory=Path.Combine(Application.persistentDataPath,relativeDirectory);Directory.CreateDirectory(directory);FilePath=Path.Combine(directory,SessionId+".jsonl");writer=new StreamWriter(FilePath,false);writer.AutoFlush=true;}catch(Exception e){Debug.LogError("Local research log unavailable: "+e.Message,this);}Record("SESSION_START");}
        public void Record(string type,string reason=null,string edge=null,int previous=0,bool correction=false)
        {
            if(SessionId==null)return;var e=Build(type,reason,edge,previous,correction);e.presentedInformation=density&&density.presentation?density.presentation.CaptureSnapshot():null;Write(e);
        }
        HikingResearchEvent Build(string type,string reason,string edge,int previous,bool correction)=>new HikingResearchEvent{sessionId=SessionId,timestamp=DateTime.UtcNow.ToString("o"),eventType=type,scenarioId=navigation?navigation.scenarioId:null,destinationId=navigation?navigation.destinationId:null,context=navigation?navigation.ContextName:null,junctionId=navigation&&navigation.context.Current!=null?navigation.context.Current.id:null,edgeId=edge,reason=reason,trailContext=navigation?navigation.CurrentContext.TrailContext.ToString():null,physicalActivity=navigation?navigation.CurrentContext.PhysicalActivity.ToString():null,hasPerceivedFatigue=navigation&&navigation.PerceivedFatigue.HasValue,fatigue=navigation?(navigation.PerceivedFatigue??0):0,density=density?density.Applied.trail:0,previousDensity=previous,overridesAutomatic=correction,mode=density?density.mode.ToString():null,remainingMeters=navigation?navigation.RemainingMeters:0,routeEdges=navigation?.PlannedRoute?.edges.ToArray(),developerTriggered=DeveloperEventScope,manualOverrideActive=density&&(density.OverrideRemaining(DensityCategory.Environment,Time.unscaledTime)>0||density.OverrideRemaining(DensityCategory.Trail,Time.unscaledTime)>0),manualOverrideRemainingSeconds=density?density.OverrideRemaining(DensityCategory.Trail,Time.unscaledTime):0};
        public HikingResearchEvent LastDensityInteraction { get; private set; }

        public void RecordDensityInteraction(DensityCategory? category, int previous, int next, bool accepted, string source, string reason)
        {
            var e = Build(accepted ? "MANUAL_DENSITY_CORRECTION" : "MANUAL_DENSITY_GESTURE_REJECTED", reason, null, previous,
                accepted && density.mode == HikingExperimentMode.UserCorrectableAutomatic);
            e.densityCategory = category?.ToString();
            e.newDensity = next;
            e.accepted = accepted;
            e.changeSource = source;
            LastDensityInteraction = e;
            if (SessionId != null) pendingDensity.Add(e);
        }

        public void RecordDensityChange(string type, string source, string reason, int previous, bool correction, DensityCategory category)
        {
            if (SessionId == null) return;
            var e = Build(type, reason, null, previous, correction);
            e.changeSource = source;
            e.densityCategory = category.ToString();
            e.newDensity = density.LevelFor(category);
            e.accepted = true;
            pendingDensity.Add(e);
        }
        public void RecordTrail(string type,float distance,float duration,bool warning,string edge){if(SessionId==null)return;var e=Build(type,"Completed corridor membership; straight-line return bearing is not a routed path",edge,0,false);e.nearestCorridorDistance=distance;e.offTrailDurationSeconds=duration;e.offTrailWarningDisplayed=warning;Write(e);}
        public void RecordOnDemand(string type,string id,string category,string provenance){if(SessionId==null)return;var e=Build(type,null,null,0,false);e.targetedLandmarkId=id;e.targetCategory=category;e.dataProvenance=provenance;e.accessType="on-demand";e.presentedInformation=density&&density.presentation?density.presentation.CaptureSnapshot():null;Write(e);}
        void LateUpdate(){foreach(var e in pendingDensity){e.presentedInformation=density&&density.presentation?density.presentation.CaptureSnapshot():null;Write(e);}pendingDensity.Clear();}
        void Write(HikingResearchEvent e)
        {
            if (density)
            {
                e.appliedLevels = density.Applied;
                e.candidateLevels = density.Candidates;
                e.environmentOverrideSeconds = density.OverrideRemaining(DensityCategory.Environment, Time.unscaledTime);
                e.trailOverrideSeconds = density.OverrideRemaining(DensityCategory.Trail, Time.unscaledTime);
                e.adaptationExplanation = density.DecisionExplanation;
                e.adaptationContext = density.NavigationContext;
            }
            EventCount++;if(!loggingEnabled||writer==null)return;try{writer.WriteLine(JsonUtility.ToJson(e));}catch(Exception ex){Debug.LogError("Research log write failed: "+ex.Message,this);writer.Dispose();writer=null;}
        }
        void End(){if(ended||SessionId==null)return;ended=true;LateUpdate();var trail=navigation?navigation.TrailState:null;if(trail&&trail.IsOffTrail)RecordTrail("OFF_TRAIL_SESSION_END",trail.CorridorDistance,trail.OffTrailDuration,trail.WarningDisplayed,trail.NearestEdge);Record("SESSION_END");writer?.Dispose();writer=null;}
        public string ReadLocalSnapshot(){writer?.Flush();if(string.IsNullOrEmpty(FilePath)||!File.Exists(FilePath))return "";using(var stream=new FileStream(FilePath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var reader=new StreamReader(stream))return reader.ReadToEnd();}
        void OnApplicationQuit(){End();}void OnDestroy(){End();}
    }
}

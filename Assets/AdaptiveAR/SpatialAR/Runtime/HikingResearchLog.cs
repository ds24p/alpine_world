using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace AdaptiveAR.Spatial
{
    [Serializable]public sealed class HikingResearchEvent
    {
        public int schemaVersion=8;public string sessionId,timestamp,eventType,scenarioId,destinationId,context,junctionId,edgeId,reason,mode,changeSource;
        public bool developerTriggered,manualOverrideActive;public float manualOverrideRemainingSeconds;
        public PresentedInformationSnapshot presentedInformation;
        public string targetedLandmarkId,targetCategory,dataProvenance,accessType;
        public string trailContext, physicalActivity; public bool hasPerceivedFatigue;
        public int fatigue,previousDensity,density;public bool overridesAutomatic;public float remainingMeters;public string[] routeEdges;
        public float nearestCorridorDistance,offTrailDurationSeconds;public bool offTrailWarningDisplayed;
        public DensityLevels appliedLevels,candidateLevels; public float environmentOverrideSeconds, trailOverrideSeconds;
        public string stabilizedTrailContext, stabilizedPhysicalActivity, policyVersion, policyConfiguration;
        public bool adaptationContextStable;
        public DensityRecommendation ruleRecommendation;
        public int appliedDensityAtEvent, preferenceResidual, correctionCount;
        public float overrideDurationSeconds;
        public string observationId;
        internal float? PreferenceSessionSeconds;
        public bool personalizationShadowMode;
        public string learningVersion, learningConfiguration, learningStatus;
        public int preferenceMemorySize, contributingObservationCount;
        public double learningTrailWeight, learningActivityWeight, learningFatigueWeight, similarityExponent, regularization;
        public double effectiveObservationWeight, evidenceStrength, estimatedResidual, unclampedPersonalizedTarget, personalizedTarget;
        public PreferenceContribution[] preferenceContributions;
        public bool optimizationShadowMode, optimizationWeightsValid, optimizationHasScores;
        public string optimizationVersion, optimizationConfiguration, optimizationFallback, optimizationTieBreak;
        public string configuredRelevanceWeight, configuredPreferenceWeight;
        public double normalizedRelevanceWeight, normalizedPreferenceWeight;
        public double environmentPersonalizedTarget, trailPersonalizedTarget;
        public double environmentEstimatedResidual, trailEstimatedResidual, environmentEvidenceStrength, trailEvidenceStrength;
        public DensityLevels optimizedLevels, optimizationRuleLevels, optimizationAppliedLevels;
        public int optimizationCandidateCount, manuallySelectedEnvironment, manuallySelectedTrail;
        public double selectedRelevance, selectedPreferenceAlignment, selectedUtility;
        public bool personalizationActive, applicationDeferred;
        public DensityLevels effectiveLevels;
        public int effectiveDensity, pendingDensityLevel, manualDensityAtEvent;
        public float automaticCooldownRemainingSeconds;
        public string densityDecisionSource, densityDecisionTrigger, recommendationFallback, associatedObservationId;
        internal HikingResearchEvent Copy() => (HikingResearchEvent)MemberwiseClone();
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
        float sessionStartedAt;
        internal DensityDecisionHistory DecisionHistory { get; } = new DensityDecisionHistory();
        bool HistoryActive => SessionId != null && SessionId == DecisionHistory.SessionId;
        internal float? ApplicationSessionTime(float? timestamp) =>
            HistoryActive && timestamp >= sessionStartedAt ? timestamp - sessionStartedAt : null;
        float HistoryTime => Time.unscaledTime - sessionStartedAt;

        public void Begin(){if(SessionId!=null)return;SessionId=Guid.NewGuid().ToString("N");sessionStartedAt=Time.unscaledTime;DecisionHistory.Reset(SessionId);density?.SetPreferenceSession(SessionId);if(loggingEnabled)try{string directory=Path.Combine(Application.persistentDataPath,relativeDirectory);Directory.CreateDirectory(directory);FilePath=Path.Combine(directory,SessionId+".jsonl");writer=new StreamWriter(FilePath,false);writer.AutoFlush=true;}catch(Exception e){Debug.LogError("Local research log unavailable: "+e.Message,this);}Record("SESSION_START");}
        public void Record(string type,string reason=null,string edge=null,int previous=0,bool correction=false)
        {
            if(SessionId==null)return;var e=Build(type,reason,edge,previous,correction);e.presentedInformation=density&&density.presentation?density.presentation.CaptureSnapshot():null;Write(e);
            if (HistoryActive && navigation && (type == "INITIAL_SELF_REPORT" || type == "UPDATED_SELF_REPORT"))
                DecisionHistory.Add(HistoryTime, "Confirmed fatigue", navigation.CurrentContext, reason: reason);
        }
        HikingResearchEvent Build(string type,string reason,string edge,int previous,bool correction)=>new HikingResearchEvent{sessionId=SessionId,timestamp=DateTime.UtcNow.ToString("o"),eventType=type,scenarioId=navigation?navigation.scenarioId:null,destinationId=navigation?navigation.destinationId:null,context=navigation?navigation.ContextName:null,junctionId=navigation&&navigation.context.Current!=null?navigation.context.Current.id:null,edgeId=edge,reason=reason,trailContext=navigation?navigation.CurrentContext.TrailContext.ToString():null,physicalActivity=navigation?navigation.CurrentContext.PhysicalActivity.ToString():null,hasPerceivedFatigue=navigation&&navigation.PerceivedFatigue.HasValue,fatigue=navigation?(navigation.PerceivedFatigue??0):0,density=density?density.Applied.trail:0,previousDensity=previous,overridesAutomatic=correction,mode=density&&(!navigation||navigation.Started||DeveloperEventScope)?density.mode.ToString():null,remainingMeters=navigation?navigation.RemainingMeters:0,routeEdges=navigation?.PlannedRoute?.edges.ToArray(),developerTriggered=DeveloperEventScope,manualOverrideActive=density&&(density.OverrideRemaining(DensityCategory.Environment,Time.unscaledTime)>0||density.OverrideRemaining(DensityCategory.Trail,Time.unscaledTime)>0),manualOverrideRemainingSeconds=density?density.OverrideRemaining(DensityCategory.Trail,Time.unscaledTime):0};
        public HikingResearchEvent LastDensityInteraction { get; private set; }
        public HikingResearchEvent LastCorrectionObservation { get; private set; }
        HikingResearchEvent correctionSequence;
        internal string PendingAdaptiveCorrectionCategory(string sessionId) =>
            correctionSequence != null && correctionSequence.sessionId == sessionId &&
            correctionSequence.mode == nameof(HikingExperimentMode.Adaptive)
                ? correctionSequence.densityCategory : null;
        float lastCorrectionTime;
        const float CorrectionSequenceQuietSeconds = .65f;
        AdaptiveContextSnapshot lastRaw, lastStable;
        bool? lastContextStable;
        HikingExperimentMode lastMode;
        string lastConfiguration;
        public bool DensityContextChanged { get; private set; }

        internal void ObserveApplicationContext(AdaptiveContextSnapshot context)
        {
            if (HistoryActive) DecisionHistory.ObserveContext(HistoryTime, context);
        }

        internal void ObserveApplicationRule(AdaptiveContextSnapshot context, DensityCategory category, int rule)
        {
            if (HistoryActive) DecisionHistory.ObserveRule(HistoryTime, context, category, rule);
        }

        public void UpdateCorrectionContext(AdaptiveContextSnapshot raw, AdaptiveContextSnapshot stable, bool contextStable, float now)
        {
            DensityContextChanged = !lastRaw.Equals(raw) || !lastStable.Equals(stable) || lastContextStable != contextStable ||
                lastMode != density.mode || lastConfiguration != density.policy.configurationId;
            if (DensityContextChanged || now - lastCorrectionTime >= CorrectionSequenceQuietSeconds)
                FinalizeCorrection();
            lastRaw = raw;
            lastStable = stable;
            lastContextStable = contextStable;
            lastMode = density.mode;
            lastConfiguration = density.policy.configurationId;
        }

        public void EndCorrectionIfCategoryChanged(DensityCategory? category)
        {
            if (correctionSequence != null && correctionSequence.densityCategory != category?.ToString())
                FinalizeCorrection();
        }

        void FinalizeCorrection()
        {
            if (correctionSequence == null) return;
            var finalized = correctionSequence;
            correctionSequence = null;
            LastCorrectionObservation = finalized;
            if (SessionId == null) return;
            pendingDensity.Add(finalized);
            ObserveCorrectionHistory(finalized, "Correction group finalized", null);
            if (density) density.ObserveFinalizedCorrection(finalized);
        }

        void ObserveCorrectionHistory(HikingResearchEvent e, string kind, string reason)
        {
            if (!HistoryActive || !Enum.TryParse(e.densityCategory, out DensityCategory category) ||
                !Enum.TryParse(e.stabilizedTrailContext, out TrailContext trailContext) ||
                !Enum.TryParse(e.stabilizedPhysicalActivity, out AdaptiveAR.Exploration.PhysicalActivity activity)) return;
            var context = new AdaptiveContextSnapshot(trailContext, activity, e.hasPerceivedFatigue ? (int?)e.fatigue : null);
            DecisionHistory.Add(HistoryTime, kind, context, category, reason, e.previousDensity, e.newDensity, e.observationId);
        }

        void AddRuleFields(HikingResearchEvent e, DensityCategory category, AdaptiveContextSnapshot raw, float now)
        {
            var stable = density.StabilizedContext;
            e.trailContext = raw.TrailContext.ToString();
            e.physicalActivity = raw.PhysicalActivity.ToString();
            e.hasPerceivedFatigue = raw.PerceivedFatigue.HasValue;
            e.fatigue = raw.PerceivedFatigue ?? 0;
            e.stabilizedTrailContext = stable.TrailContext.ToString();
            e.stabilizedPhysicalActivity = stable.PhysicalActivity.ToString();
            e.adaptationContextStable = density.ContextStable;
            e.policyVersion = HikingDensityPolicy.Version;
            e.policyConfiguration = density.policy.configurationId;
            e.ruleRecommendation = density.RecommendationFor(category);
            e.appliedDensityAtEvent = density.LevelFor(category);
            e.manualOverrideRemainingSeconds = density.OverrideRemaining(category, now);
            e.manualOverrideActive = e.manualOverrideRemainingSeconds > 0;
        }

        internal void RecordAutomaticDecision(DensityCategory category, AdaptiveContextSnapshot raw, int previous,
            bool applied, string reason, string source, string trigger, float now, bool overrideExpiredNow)
        {
            if (SessionId == null) return;
            var e = Build(applied ? "AUTOMATIC_DENSITY_CHANGE" : "AUTOMATIC_DENSITY_DECISION", reason, null, previous, false);
            e.densityCategory = category.ToString();
            e.changeSource = "automatic";
            e.newDensity = density.LevelFor(category);
            e.accepted = applied;
            AddRuleFields(e, category, raw, now);
            AddApplicationFields(e, category, now);
            e.densityDecisionSource = source;
            e.densityDecisionTrigger = trigger;
            pendingDensity.Add(e);
            if (HistoryActive) DecisionHistory.ObserveDecision(HistoryTime, density.StabilizedContext, e, overrideExpiredNow);
        }

        public void RecordDensityInteraction(DensityCategory? category, int previous, int next, bool accepted, string source, string reason,
            float? eventTime = null, bool renewedOverride = false)
        {
            var e = Build(accepted ? "MANUAL_DENSITY_CORRECTION" : "MANUAL_DENSITY_GESTURE_REJECTED", reason, null, previous,
                accepted);
            e.densityCategory = category?.ToString();
            e.newDensity = next;
            e.accepted = accepted;
            e.changeSource = source;
            LastDensityInteraction = e;
            if (accepted && category.HasValue)
            {
                float now = eventTime ?? Time.unscaledTime;
                if (SessionId != null && now >= sessionStartedAt) e.PreferenceSessionSeconds = now - sessionStartedAt;
                AddRuleFields(e, category.Value, density.DetectedContext, now);
                AddApplicationFields(e, category.Value, now);
                e.densityDecisionSource = "manual_correction";
                e.densityDecisionTrigger = "explicit_input";
                e.overrideDurationSeconds = density.manualOverrideSeconds;
                e.preferenceResidual = next - e.ruleRecommendation.level;
                var sequence = correctionSequence;
                bool compatible = sequence != null && now - lastCorrectionTime < CorrectionSequenceQuietSeconds &&
                    sequence.densityCategory == e.densityCategory && sequence.changeSource == source &&
                    sequence.mode == e.mode && sequence.developerTriggered == e.developerTriggered &&
                    sequence.policyConfiguration == e.policyConfiguration && sequence.ruleRecommendation.Equals(e.ruleRecommendation) &&
                    sequence.trailContext == e.trailContext && sequence.physicalActivity == e.physicalActivity &&
                    sequence.stabilizedTrailContext == e.stabilizedTrailContext &&
                    sequence.stabilizedPhysicalActivity == e.stabilizedPhysicalActivity &&
                    sequence.adaptationContextStable == e.adaptationContextStable &&
                    sequence.hasPerceivedFatigue == e.hasPerceivedFatigue && sequence.fatigue == e.fatigue;
                if (!compatible) FinalizeCorrection();
                e.observationId = compatible ? sequence.observationId : Guid.NewGuid().ToString("N");
                correctionSequence = e.Copy();
                correctionSequence.eventType = "FINALIZED_DENSITY_CORRECTION";
                correctionSequence.previousDensity = compatible ? sequence.previousDensity : previous;
                correctionSequence.correctionCount = compatible ? sequence.correctionCount + 1 : 1;
                lastCorrectionTime = now;
                ObserveCorrectionHistory(e, "Manual correction",
                    e.manualOverrideActive ? renewedOverride ? "Override renewed" : "Override started" : reason);
            }
            if (SessionId != null) pendingDensity.Add(e);
        }

        internal void RecordPreferenceObservation(HikingResearchEvent observation, string rejection, int count)
        {
            var e = observation.Copy();
            e.eventType = rejection == null ? "PREFERENCE_OBSERVATION_ACCEPTED" : "PREFERENCE_OBSERVATION_REJECTED";
            e.reason = rejection ?? "Eligible finalized explicit correction";
            e.accepted = rejection == null;
            e.preferenceMemorySize = count;
            SetLearningFields(e, density.preferenceLearning);
            pendingDensity.Add(e);
            if (rejection == null) ObserveCorrectionHistory(e, "Preference observation accepted", e.reason);
        }

        internal void RecordPreferenceEstimate(DensityCategory category, PreferenceEstimate estimate, PreferenceLearningSettings settings)
        {
            if (HistoryActive) DecisionHistory.ObserveEstimate(HistoryTime, category, estimate);
            if (SessionId == null || !loggingEnabled) return;
            var e = Build("PREFERENCE_ESTIMATE", estimate.Status, null, density.LevelFor(category), false);
            e.densityCategory = category.ToString();
            e.newDensity = density.LevelFor(category);
            AddRuleFields(e, category, density.DetectedContext, Time.unscaledTime);
            e.preferenceMemorySize = estimate.StoredCount;
            e.contributingObservationCount = estimate.ContributingCount;
            e.effectiveObservationWeight = estimate.EffectiveWeight;
            e.evidenceStrength = estimate.EvidenceStrength;
            e.estimatedResidual = estimate.EstimatedResidual;
            e.unclampedPersonalizedTarget = estimate.UnclampedTarget;
            e.personalizedTarget = estimate.Target;
            e.learningStatus = estimate.Status;
            e.preferenceContributions = new PreferenceContribution[estimate.Contributions.Count];
            for (int i = 0; i < e.preferenceContributions.Length; i++)
                e.preferenceContributions[i] = estimate.Contributions[i];
            SetLearningFields(e, settings);
            pendingDensity.Add(e);
        }

        void AddApplicationFields(HikingResearchEvent e, DensityCategory category, float now)
        {
            var estimate = density.PreferenceEstimateFor(category);
            var optimized = density.OptimizationResult;
            e.effectiveLevels = density.EffectiveRecommendation;
            e.effectiveDensity = e.effectiveLevels.For(category);
            e.pendingDensityLevel = density.PendingRecommendationFor(category) ?? 0;
            e.applicationDeferred = e.pendingDensityLevel != 0;
            e.manualDensityAtEvent = density.ManualSelectionFor(category, now) ?? 0;
            e.automaticCooldownRemainingSeconds = density.CooldownRemaining(category, now);
            e.recommendationFallback = density.ApplicationFallback;
            e.estimatedResidual = estimate.EstimatedResidual;
            e.personalizedTarget = estimate.Target;
            e.evidenceStrength = estimate.EvidenceStrength;
            e.personalizationActive = density.mode == HikingExperimentMode.Adaptive;
            if (!e.personalizationActive) return;
            e.optimizedLevels = optimized?.Selected ?? density.Candidates;
            e.optimizationVersion = DensityOptimizationSettings.Version;
            e.optimizationConfiguration = density.SessionObjectiveWeights.ConfigurationId;
            e.associatedObservationId = density.LastPreferenceObservationFor(category);
            SetLearningFields(e, density.preferenceLearning);
        }

        internal void RecordOptimization(DensityOptimizationDiagnostics diagnostics)
        {
            if (HistoryActive) DecisionHistory.ObserveOptimization(HistoryTime, diagnostics);
            if (SessionId == null || !loggingEnabled) return;
            var result = diagnostics.Result;
            var environment = diagnostics.Environment;
            var trail = diagnostics.Trail;
            var e = Build("DENSITY_OPTIMIZATION", result.FallbackReason ?? result.TieBreak, null, 0, false);
            var weights = result.Weights;
            e.personalizationActive = true;
            e.effectiveLevels = result.Selected;
            e.recommendationFallback = density.ApplicationFallback;
            e.optimizationVersion = DensityOptimizationSettings.Version;
            e.optimizationConfiguration = weights.ConfigurationId;
            e.optimizationFallback = result.FallbackReason;
            e.optimizationTieBreak = result.TieBreak;
            e.optimizationWeightsValid = weights.Valid;
            // Keep invalid configured values reconstructible without writing nonfinite JSON numbers.
            e.configuredRelevanceWeight = weights.ConfiguredRelevance.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            e.configuredPreferenceWeight = weights.ConfiguredPreference.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            e.normalizedRelevanceWeight = weights.Relevance;
            e.normalizedPreferenceWeight = weights.Preference;
            e.stabilizedTrailContext = environment.Context.TrailContext.ToString();
            e.stabilizedPhysicalActivity = environment.Context.PhysicalActivity.ToString();
            e.hasPerceivedFatigue = environment.Context.PerceivedFatigue.HasValue;
            e.fatigue = environment.Context.PerceivedFatigue ?? 0;
            e.environmentPersonalizedTarget = result.EnvironmentTarget;
            e.trailPersonalizedTarget = result.TrailTarget;
            e.environmentEstimatedResidual = environment.EstimatedResidual;
            e.trailEstimatedResidual = trail.EstimatedResidual;
            e.environmentEvidenceStrength = environment.EvidenceStrength;
            e.trailEvidenceStrength = trail.EvidenceStrength;
            e.optimizedLevels = result.Selected;
            e.optimizationRuleLevels = result.Rule;
            e.optimizationAppliedLevels = diagnostics.AppliedAtEvaluation;
            e.manuallySelectedEnvironment = diagnostics.ManualEnvironmentAtEvaluation ?? 0;
            e.manuallySelectedTrail = diagnostics.ManualTrailAtEvaluation ?? 0;
            e.optimizationCandidateCount = result.Ranking.Count;
            if (result.SelectedScore is DensityCandidate selected)
            {
                e.optimizationHasScores = true;
                e.selectedRelevance = selected.Relevance;
                e.selectedPreferenceAlignment = selected.Preference;
                e.selectedUtility = selected.Utility;
            }
            pendingDensity.Add(e);
        }

        static void SetLearningFields(HikingResearchEvent e, PreferenceLearningSettings settings)
        {
            e.personalizationActive = e.mode == nameof(HikingExperimentMode.Adaptive);
            e.learningVersion = PreferenceLearningSettings.Version;
            e.learningConfiguration = settings.configurationId;
            if (!settings.TryNormalize(out var normalized)) return;
            e.learningTrailWeight = normalized.trail;
            e.learningActivityWeight = normalized.activity;
            e.learningFatigueWeight = normalized.fatigue;
            e.similarityExponent = normalized.exponent;
            e.regularization = normalized.regularization;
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
        void LateUpdate(){if(Time.unscaledTime-lastCorrectionTime>=CorrectionSequenceQuietSeconds)FinalizeCorrection();foreach(var e in pendingDensity){e.presentedInformation=density&&density.presentation?density.presentation.CaptureSnapshot():null;Write(e);}pendingDensity.Clear();}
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
        void End(){if(ended||SessionId==null)return;ended=true;FinalizeCorrection();LateUpdate();var trail=navigation?navigation.TrailState:null;if(trail&&trail.IsOffTrail)RecordTrail("OFF_TRAIL_SESSION_END",trail.CorridorDistance,trail.OffTrailDuration,trail.WarningDisplayed,trail.NearestEdge);Record("SESSION_END");if(density)density.SetPreferenceSession(null);DecisionHistory.Reset(null);writer?.Dispose();writer=null;}
        public string ReadLocalSnapshot(){writer?.Flush();if(string.IsNullOrEmpty(FilePath)||!File.Exists(FilePath))return "";using(var stream=new FileStream(FilePath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var reader=new StreamReader(stream))return reader.ReadToEnd();}
        void OnApplicationQuit(){End();}void OnDestroy(){End();}
    }
}

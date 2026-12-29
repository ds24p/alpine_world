using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
namespace AdaptiveAR.Spatial
{
    // Keep the serialized values used by existing scenes. Legacy value 0 migrates to Automatic.
    public enum HikingExperimentMode { Automatic = 1, Adaptive = 2 }

    public enum DensityCategory { Environment, Trail }

    [Serializable]
    public struct DensityLevels
    {
        public int environment, trail;
        public DensityLevels(int environment, int trail)
        {
            this.environment = Mathf.Clamp(environment, 1, 5);
            this.trail = Mathf.Clamp(trail, 1, 5);
        }
        public int For(DensityCategory category) => category == DensityCategory.Environment ? environment : trail;
    }

    [Serializable]
    public sealed class DensityBudget
    {
        [Min(0)] public int level1, level2, level3, level4, level5;
        public DensityBudget(int first)
        {
            level1 = first; level2 = first + 1; level3 = first + 2; level4 = first + 3; level5 = first + 4;
        }
        public void Validate()
        {
            level1 = Mathf.Max(0, level1);
            level2 = Mathf.Max(level1, level2);
            level3 = Mathf.Max(level2, level3);
            level4 = Mathf.Max(level3, level4);
            level5 = Mathf.Max(level4, level5);
        }
        public int At(int level) => level switch { 1 => level1, 2 => level2, 3 => level3, 4 => level4, _ => level5 };
    }

    public sealed class InformationDensityController : MonoBehaviour
    {
        public DestinationNavigation navigation;
        public HikingResearchLog log;
        public UnifiedInformationPresenter presentation;
        public HikingExperimentMode mode = HikingExperimentMode.Adaptive;
        [Header("Rule-based adaptation")]
        public HikingDensityPolicy policy = new HikingDensityPolicy();
        public AdaptationTiming timing = new AdaptationTiming();
        public float automaticCooldownSeconds { get => timing.automaticCooldown; set => timing.automaticCooldown = value; }
        [Header("Adaptive preference estimation")]
        public PreferenceLearningSettings preferenceLearning = new PreferenceLearningSettings();
        [Header("Weighted-sum optimization")]
        public DensityOptimizationSettings optimization = new DensityOptimizationSettings();
        [Header("Density and correction")]
        [SerializeField, Range(1, 5)] int initialLevel = 2;
        [SerializeField] DensityBudget environmentBudget = new DensityBudget(1);
        [SerializeField] DensityBudget supplementaryTrailBudget = new DensityBudget(0);
        [Min(0)] public float manualOverrideSeconds = 45;
        public bool expireManualOverrideOnContextChange;
        public float scrollCooldownSeconds = .15f;
        public float gestureThreshold = .8f, gestureQuietSeconds = .22f, gestureConfirmationSeconds = 1.5f;

        sealed class AdaptationState
        {
            public int applied, candidate;
            public float overrideUntil, nextDecision;
            public int? manualSelection;
            public AdaptiveContextSnapshot overrideContext;
            public bool wasOverridden, overrideExpired, evidenceChanged;
            public string observationId;
            public DensityRecommendation recommendation;
            public string decisionReason;
            public string recommendationSource, appliedSource, appliedReason, appliedTrigger;
            public float? appliedAt;
            public float overrideDuration;
            public PreferenceEstimate preferenceEstimate;
            public (HikingExperimentMode mode, AdaptiveContextSnapshot context, int recommendation, int count,
                string configurationId, float trail, float activity, float fatigue, float exponent, float regularization) preferenceKey;
        }
        readonly PreferenceMemory preferenceMemory = new PreferenceMemory();
        readonly AdaptationState state = new AdaptationState();
        public int AppliedDensity => state.applied;
        public string AppliedSource => state.appliedSource;
        public int RuleDensity => state.candidate;
        public int RecommendedDensity => OptimizationResult?.SelectedLevel ?? RuleDensity;
        public DensityLevels Applied => new DensityLevels(AppliedDensity, AppliedDensity);
        public DensityLevels Candidates => new DensityLevels(RuleDensity, RuleDensity);
        public int LevelFor(DensityCategory category) => AppliedDensity;
        internal DensityApplicationSnapshot ApplicationFor(DensityCategory category, float now)
        {
            return new DensityApplicationSnapshot(AppliedDensity, RecommendedDensity,
                state.appliedSource, state.appliedReason, state.appliedTrigger, state.appliedAt,
                state.recommendationSource, state.decisionReason, ManualSelectionFor(category, now),
                OverrideRemaining(category, now), state.overrideDuration, CooldownRemaining(category, now),
                timing.automaticCooldown, PendingRecommendationFor(category));
        }
        public float OverrideRemaining(float now) => Mathf.Max(0f, state.overrideUntil - now);
        public float OverrideRemaining(DensityCategory category, float now) => OverrideRemaining(now);
        public int BudgetFor(DensityCategory category) =>
            (category == DensityCategory.Environment ? environmentBudget : supplementaryTrailBudget).At(LevelFor(category));
        public string DecisionExplanation { get; private set; } = "Awaiting initial self-report";
        public string NavigationContext { get; private set; } = "PRE_HIKE";
        public string Feedback { get; private set; }
        public string ParticipantFeedback { get; private set; }
        public string OverrideExpirationReason { get; private set; }
        public DensityCategory? FeedbackCategory { get; private set; }
        public float ParticipantFeedbackUntil { get; private set; }
        public bool AllowsManualDensity => mode == HikingExperimentMode.Adaptive;
        public DensityCategory? SelectedCategory { get; private set; }
        public event Action<DensityCategory, int, int> CategoryChanged;

        ARInputRouter input;
        DensityCategory? burstCategory;
        float nextScroll, gestureAccum, lastGestureInput = float.NegativeInfinity;
        string burstSource;
        int gestureDirection;
        bool gestureLatched;
        const float WheelNoise = .01f;

        void OnValidate()
        {
            initialLevel = Mathf.Clamp(initialLevel, 1, 5);
            environmentBudget?.Validate();
            supplementaryTrailBudget?.Validate();
        }

        void Awake()
        {
            OnValidate();
            sessionWeights = optimization.Capture();
            if (mode != HikingExperimentMode.Adaptive) mode = HikingExperimentMode.Automatic;
            input = GetComponent<ARInputRouter>();
            state.applied = initialLevel;
            state.recommendation = policy.Evaluate(StabilizedContext);
            state.candidate = state.recommendation.level;
        }

        void Update()
        {
            if (!navigation || !navigation.Started || navigation.ModalOpen)
            {
                SelectedCategory = null;
                ResetGesture();
                return;
            }

            float now = Time.unscaledTime;
            TickPolicy();
            if (!AllowsManualDensity)
            {
                SelectedCategory = null;
                ResetGesture();
                return;
            }
            if (now - lastGestureInput >= gestureQuietSeconds) ResetGesture();
            bool suppressGameplayInput = input && input.SuppressGameplayInput();
            bool hud = input && input.HudInteractionActive;
            bool transition = input && input.HudTransitionThisFrame;
            var target = hud
                ? (input.PointerHudTarget() == UnifiedInformationPresenter.HudPanel.Navigation ? (DensityCategory?)DensityCategory.Trail : null)
                : Application.isFocused && input ? input.ResolveDensityTarget() : null;
            if (transition || hud && !target.HasValue) ResetGesture();
            log?.EndCorrectionIfCategoryChanged(target.HasValue ? DensityCategory.Trail : (DensityCategory?)null);
            SelectedCategory = now - lastGestureInput < gestureQuietSeconds ? burstCategory : target;
            float scroll = Mouse.current == null || hud && input.PointerOverInspector
                ? 0f : NormalizeWheel(Mouse.current.scroll.ReadValue().y);
            if (!transition && Mathf.Abs(scroll) >= WheelNoise)
            {
                if (hud)
                    ProcessScroll(scroll, now, target, "hud-wheel");
                else if (!suppressGameplayInput && Application.isFocused && Cursor.lockState == CursorLockMode.Locked)
                    ProcessScroll(scroll, now, target);
                else
                {
                    ResetGesture();
                    log?.RecordDensityInteraction(null, 0, 0, false, "wheel", "Gameplay focus or cursor unavailable");
                }
            }

        }

        void OnDisable()
        {
            log?.EndCorrectionIfCategoryChanged(null);
            ResetGesture();
        }

        void ResetGesture()
        {
            burstCategory = null;
            burstSource = null;
            gestureAccum = 0f;
            gestureDirection = 0;
            gestureLatched = false;
            lastGestureInput = float.NegativeInfinity;
        }

        public static float NormalizeWheel(float raw) =>
            InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
            (Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor)
                ? raw / 120f : raw;

        public bool ProcessScroll(float delta, float now, DensityCategory? target, string source = "wheel")
        {
            if (!AllowsManualDensity || Mathf.Abs(delta) < WheelNoise) return false;
            if (now - lastGestureInput >= gestureQuietSeconds || burstSource != source)
            {
                ResetGesture();
                burstCategory = target;
                burstSource = source;
            }
            log?.EndCorrectionIfCategoryChanged(target.HasValue ? DensityCategory.Trail : (DensityCategory?)null);
            lastGestureInput = now;
            SelectedCategory = burstCategory;
            if (!burstCategory.HasValue || gestureLatched || now < nextScroll)
            {
                int level = burstCategory.HasValue ? LevelFor(burstCategory.Value) : 0;
                log?.RecordDensityInteraction(burstCategory, level, level, false, source,
                    !burstCategory.HasValue ? "No density target at burst start" : gestureLatched ? "Same gesture burst" : "Gesture cooldown");
                return false;
            }

            int direction = Math.Sign(delta);
            if (gestureDirection != direction) gestureAccum = 0f;
            gestureDirection = direction;
            gestureAccum += delta;
            if (Mathf.Abs(gestureAccum) + .00001f < gestureThreshold) return false;
            gestureLatched = true;
            nextScroll = now + scrollCooldownSeconds;
            return ManualStep(burstCategory.Value, direction, now, source);
        }

        public bool ManualStep(DensityCategory category, int direction, float now, string source)
        {
            if (!AllowsManualDensity) return false;
            int previous = state.applied;
            int next = Mathf.Clamp(previous + Math.Sign(direction), 1, 5);
            if (next == previous)
            {
                Feedback = "Density limit";
                log?.RecordDensityInteraction(DensityCategory.Trail, previous, previous, false, source, Feedback);
                return false;
            }

            bool renewedOverride = state.overrideUntil > now;
            state.overrideUntil = now + manualOverrideSeconds;
            state.overrideDuration = manualOverrideSeconds;
            state.manualSelection = next;
            state.overrideContext = StabilizedContext;
            OverrideExpirationReason = null;
            state.wasOverridden = manualOverrideSeconds > 0;
            state.overrideExpired = false;
            Apply(category, next, "manual_correction", "Manual density step", "explicit_input", now);
            FeedbackCategory = category;
            ShowParticipantFeedback("Information density " + LevelIndicator(next), now);
            log?.RecordDensityInteraction(DensityCategory.Trail, previous, next, true, source, "Manual density step", now, renewedOverride);
            return true;
        }

        void ShowParticipantFeedback(string message, float now)
        {
            ParticipantFeedback = Feedback = message;
            ParticipantFeedbackUntil = now + gestureConfirmationSeconds;
        }

        static string LevelIndicator(int level) => new string('●', level) + new string('○', 5 - level) + "   " + level + "/5";

        void Apply(DensityCategory category, int level, string source, string reason, string trigger, float now)
        {
            int previous = state.applied;
            state.applied = Mathf.Clamp(level, 1, 5);
            state.appliedSource = source;
            state.appliedReason = reason;
            state.appliedTrigger = trigger;
            state.appliedAt = now;
            if (previous != state.applied) CategoryChanged?.Invoke(DensityCategory.Trail, previous, state.applied);
        }

#if UNITY_EDITOR
        public void SetDeveloperLevel(DensityCategory category, int level)
        {
            int previous = state.applied;
            state.overrideUntil = Time.unscaledTime + manualOverrideSeconds;
            state.overrideDuration = manualOverrideSeconds;
            state.manualSelection = null;
            state.wasOverridden = manualOverrideSeconds > 0;
            state.overrideExpired = false;
            Apply(category, level, "developer", "Scenario tester", null, Time.unscaledTime);
            log?.RecordDensityChange("DEVELOPER_DENSITY_SELECTION", "developer", "Scenario tester", previous, false, category);
        }

        public void ResumeDeveloperPolicy()
        {
            state.overrideUntil = 0;
            state.nextDecision = 0;
            TickPolicy();
        }

        // Historical scenarios explicitly set both channels to the same starting value.
        public void SetDeveloperLevel(int level)
        {
            SetDeveloperLevel(DensityCategory.Trail, level);
        }

#endif
        // Compatibility entry points for the historical single-channel validation probes.
        public void ManualStep(int direction) => ManualStep(DensityCategory.Trail, direction, Time.unscaledTime, "developer");
        public bool ProcessScroll(float delta, float now) => ProcessScroll(delta, now, DensityCategory.Trail);
        public int Level => AppliedDensity;
        public int CandidateDensity => RuleDensity;
        public float OverrideUntil => state.overrideUntil;
        public bool OverrideActive => OverrideRemaining(DensityCategory.Trail, Time.unscaledTime) > 0;

        public PreferenceEstimate PreferenceEstimateFor(DensityCategory category)
        {
            if (state.preferenceEstimate != null && state.preferenceKey.mode == mode) return state.preferenceEstimate;
            return PreferenceEstimate.Neutral(StabilizedContext, Candidates.For(category), 0,
                mode == HikingExperimentMode.Adaptive ? "Awaiting estimate" : "Automatic mode");
        }

        internal string AdaptivePreferenceSessionId =>
            mode == HikingExperimentMode.Adaptive ? preferenceMemory.SessionId : null;

        internal System.Collections.Generic.IReadOnlyList<PreferenceObservation> AdaptiveObservations(DensityCategory category) =>
            AdaptivePreferenceSessionId != null ? preferenceMemory.Observations : System.Array.Empty<PreferenceObservation>();

        internal PreferenceEstimate CachedAdaptiveEstimate(DensityCategory category)
        {
            return AdaptivePreferenceSessionId != null && state.preferenceKey.mode == HikingExperimentMode.Adaptive
                ? state.preferenceEstimate : null;
        }

        internal void SetPreferenceSession(string sessionId)
        {
            preferenceMemory.SetSession(sessionId);
            log?.DecisionHistory.Reset(sessionId);
            sessionWeights = optimization.Capture();
            optimizationResult = null;
            lastEstimate = null;
            stabilizer.Reset();
            DetectedContext = default;
            ResetGesture();
            nextScroll = 0;
            SelectedCategory = null;
            FeedbackCategory = null;
            ParticipantFeedback = Feedback = OverrideExpirationReason = null;
            ParticipantFeedbackUntil = 0;
            state.overrideUntil = state.nextDecision = 0;
            state.manualSelection = null;
            state.wasOverridden = state.overrideExpired = state.evidenceChanged = false;
            state.observationId = state.decisionReason = null;
            state.recommendationSource = state.appliedSource = state.appliedReason = state.appliedTrigger = null;
            state.appliedAt = null;
            state.overrideDuration = 0f;
            state.preferenceEstimate = null;
            state.recommendation = policy.Evaluate(StabilizedContext);
            state.candidate = state.recommendation.level;
            DecisionExplanation = "Awaiting initial self-report";
            if (sessionId != null)
                Apply(DensityCategory.Trail, initialLevel, "initial", "Configured session start", null, Time.unscaledTime);
        }

        bool evaluatingContext;

        internal void ObserveFinalizedCorrection(HikingResearchEvent observation, float now)
        {
            string rejection = preferenceMemory.TryRemember(observation, mode);
            log?.RecordPreferenceObservation(observation, rejection,
                mode == HikingExperimentMode.Adaptive ? preferenceMemory.Count : 0);
            if (rejection != null) return;
            state.observationId = observation.observationId;
            state.evidenceChanged = true;
            ShowParticipantFeedback("Preference saved · " + observation.newDensity + "/5", now);
            if (!evaluatingContext) RefreshPreferenceEstimates();
        }

        void RefreshPreferenceEstimates()
        {
            bool adaptive = mode == HikingExperimentMode.Adaptive;
            var observations = preferenceMemory.Observations;
            var settings = preferenceLearning;
            var key = (mode, StabilizedContext, RuleDensity, adaptive ? observations.Count : 0,
                settings.configurationId, settings.trailContextWeight, settings.activityWeight, settings.fatigueWeight,
                settings.similarityExponent, settings.regularization);
            if (state.preferenceEstimate != null && state.preferenceKey.Equals(key)) return;
            state.preferenceKey = key;
            state.preferenceEstimate = !adaptive
                ? PreferenceEstimate.Neutral(StabilizedContext, RuleDensity, 0, "Automatic mode")
                : settings.TryNormalize(out var parameters)
                    ? ContextWeightedResidual.Estimate(StabilizedContext, RuleDensity, observations, parameters)
                    : PreferenceEstimate.Neutral(StabilizedContext, RuleDensity, observations.Count, "Invalid learning configuration");
            if (adaptive) log?.RecordPreferenceEstimate(DensityCategory.Trail, state.preferenceEstimate, settings);
            RefreshOptimization();
        }

        DensityObjectiveWeights sessionWeights;
        DensityOptimizationResult optimizationResult;
        PreferenceEstimate lastEstimate;

        public DensityOptimizationResult OptimizationResult => mode == HikingExperimentMode.Adaptive ? optimizationResult : null;
        public string ApplicationFallback => OptimizationResult?.FallbackReason ??
            (mode == HikingExperimentMode.Adaptive && state.preferenceEstimate?.StoredCount == 0 ? "No eligible preference observations" : null);
        public int? PendingRecommendation => RecommendedDensity != AppliedDensity ? RecommendedDensity : (int?)null;
        public int? PendingRecommendationFor(DensityCategory category) => PendingRecommendation;
        public float CooldownRemaining(DensityCategory category, float now) =>
            Mathf.Max(0, state.nextDecision - now);
        internal string LastPreferenceObservationFor(DensityCategory category) => state.observationId;
        public DensityObjectiveWeights SessionObjectiveWeights => sessionWeights;
        public int? ManualSelectionFor(DensityCategory category, float now) =>
            OverrideRemaining(category, now) > 0 ? state.manualSelection : null;

        void RefreshOptimization()
        {
            if (mode != HikingExperimentMode.Adaptive)
            {
                optimizationResult = null;
                lastEstimate = null;
                return;
            }

            var estimate = state.preferenceEstimate;
            if (ReferenceEquals(estimate, lastEstimate)) return;
            lastEstimate = estimate;
            string fallback = !StabilizedContext.PerceivedFatigue.HasValue ? "Fatigue unset" :
                estimate.Status == "Invalid learning configuration" ? "Invalid learning configuration" :
                !sessionWeights.Valid ? "Invalid objective weights" : null;

            optimizationResult = DensityOptimizer.Optimize(RuleDensity, estimate.Target, sessionWeights, fallback);
            var diagnostics = new DensityOptimizationDiagnostics(optimizationResult, estimate, AppliedDensity,
                ManualSelectionFor(DensityCategory.Trail, Time.unscaledTime));
            log?.RecordOptimization(diagnostics);
        }

        readonly AdaptationContextStabilizer stabilizer = new AdaptationContextStabilizer();
        public AdaptiveContextSnapshot DetectedContext { get; private set; }
        public AdaptiveContextSnapshot StabilizedContext => stabilizer.Context;
        public bool ContextStable => !stabilizer.JunctionPending && !stabilizer.ActivityPending;
        internal float? JunctionStabilizationRemaining(float now) =>
            stabilizer.JunctionRemaining(DetectedContext.TrailContext, timing, now);
        internal float? ActivityStabilizationRemaining(float now) =>
            stabilizer.ActivityRemaining(DetectedContext.PhysicalActivity, timing, now);
        public DensityRecommendation RecommendationFor(DensityCategory category) => state.recommendation;

        public void TickPolicy()
        {
            if (navigation && navigation.Started && !navigation.ModalOpen)
            {
                NavigationContext = navigation.ContextName;
                EvaluateContext(navigation.CurrentContext, Time.unscaledTime);
            }
        }

        public void EvaluateContext(AdaptiveContextSnapshot detected, float now)
        {
            DetectedContext = detected;
            var previousContext = StabilizedContext;
            bool fatigueChanged = detected.PerceivedFatigue.HasValue &&
                previousContext.PerceivedFatigue != detected.PerceivedFatigue;
            stabilizer.Advance(detected, timing, now);
            if (!previousContext.Equals(StabilizedContext))
                log?.ObserveApplicationContext(StabilizedContext);
            evaluatingContext = true;
            try { log?.UpdateCorrectionContext(detected, StabilizedContext, ContextStable, now); }
            finally { evaluatingContext = false; }
            const DensityCategory category = DensityCategory.Trail;
            var previousRule = state.recommendation;
            var previousOptimization = OptimizationResult;
            state.recommendation = policy.Evaluate(StabilizedContext);
            state.candidate = state.recommendation.level;
            bool ruleChanged = !previousRule.Equals(state.recommendation);
            if (ruleChanged || state.decisionReason == null)
                log?.ObserveApplicationRule(StabilizedContext, category, RuleDensity);

            RefreshPreferenceEstimates();
            bool contextChanged = !previousContext.Equals(StabilizedContext);
            bool detailsChanged = !ReferenceEquals(previousOptimization, OptimizationResult);
            if (ApplyRecommendation(category, RecommendedDensity, now, fatigueChanged,
                contextChanged, ruleChanged || detailsChanged))
                DecisionExplanation = $"Information density {state.recommendation} → {RecommendedDensity} · {state.decisionReason}";
        }

        bool ApplyRecommendation(DensityCategory category, int target, float now, bool fatigueChanged,
            bool contextChanged, bool recommendationChanged)
        {
            bool scopeEnded = expireManualOverrideOnContextChange && ContextStable && state.manualSelection.HasValue &&
                OverrideRemaining(now) > 0 && !state.overrideContext.Equals(StabilizedContext);
            if (scopeEnded) state.overrideUntil = now;
            bool overridden = OverrideRemaining(now) > 0;
            bool justExpired = state.wasOverridden && !overridden;
            if (justExpired) OverrideExpirationReason = scopeEnded ? "Stabilized context changed" : "Timer elapsed";
            state.wasOverridden = overridden;
            state.overrideExpired |= justExpired;
            bool different = state.applied != target;
            bool cooldown = !fatigueChanged && now < state.nextDecision;
            string reason = !different ? (ContextStable ? "Already at recommendation" : "Context stabilizing") :
                overridden ? "Manual override" : !ContextStable ? "Context stabilizing" :
                cooldown ? "Automatic cooldown" : "Recommendation applied";
            bool applied = different && !overridden && !cooldown && ContextStable;
            string source = target != RuleDensity ? "personalized_automatic" :
                mode == HikingExperimentMode.Adaptive && state.preferenceEstimate.EffectiveWeight > 0 &&
                ApplicationFallback == null ? "evidence_aligned_with_rule" : "rule_based_automatic";
            string trigger = fatigueChanged ? "confirmed_fatigue" : state.overrideExpired ? "override_expiration" :
                contextChanged ? "context_transition" : state.evidenceChanged ? "finalized_observation" :
                mode == HikingExperimentMode.Adaptive && ApplicationFallback != null ? "rule_based_fallback" : "policy_evaluation";
            int previous = state.applied;
            if (applied)
            {
                Apply(category, target, source, reason, trigger, now);
                if (source == "personalized_automatic")
                    ShowParticipantFeedback("Personalized density · " + target + "/5", now);
                state.nextDecision = now + timing.automaticCooldown;
            }
            bool decisionChanged = recommendationChanged || reason != state.decisionReason || justExpired || state.evidenceChanged;
            if (applied || decisionChanged || log && log.DensityContextChanged)
                log?.RecordAutomaticDecision(category, DetectedContext, previous, applied, reason, source, trigger, now, justExpired);
            state.decisionReason = reason;
            state.recommendationSource = source;
            state.evidenceChanged = false;
            if (!different || applied) state.overrideExpired = false;
            return decisionChanged;
        }
    }

    public static class DensityContentRules
    {
        public static string Primary(int level,bool recommended,string destination,string branchName)=>recommended?destination:branchName;
        public static string Secondary(int level,RouteAnnotationData d,string movingTime)
        {
            if(level<2)return "";string text=(d.distanceMeters/1000).ToString("F2")+" km";
            if(level>=3&&!string.IsNullOrEmpty(movingTime))text+=" · "+movingTime;
            if(level>=4)text+="\n"+d.difficulty+" · +"+d.ascentMeters.ToString("F0")+" m";
            if(level>=5&&!string.IsNullOrEmpty(d.contextDescription))text+="\n"+d.contextDescription;return text;
        }
    }
}


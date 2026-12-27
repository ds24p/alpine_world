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
        [SerializeField] DensityLevels initialLevels = new DensityLevels(2, 2);
        [SerializeField] DensityBudget environmentBudget = new DensityBudget(1);
        [SerializeField] DensityBudget supplementaryTrailBudget = new DensityBudget(0);
        [Min(0)] public float manualOverrideSeconds = 45;
        public float scrollCooldownSeconds = .15f;
        public float gestureThreshold = .8f, gestureQuietSeconds = .22f, gestureConfirmationSeconds = 1.5f;
        public static readonly IReadOnlyList<DensityCategory> Categories = System.Array.AsReadOnly(new[] { DensityCategory.Environment, DensityCategory.Trail });

        sealed class CategoryState
        {
            public int applied, candidate;
            public float overrideUntil, nextDecision;
            public int? manualSelection;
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
        readonly CategoryState environment = new CategoryState();
        readonly CategoryState trail = new CategoryState();
        CategoryState State(DensityCategory category) => category == DensityCategory.Environment ? environment : trail;
        public DensityLevels Applied => new DensityLevels(environment.applied, trail.applied);
        public DensityLevels Candidates => new DensityLevels(environment.candidate, trail.candidate);
        public int LevelFor(DensityCategory category) => State(category).applied;
        internal DensityApplicationSnapshot ApplicationFor(DensityCategory category, float now)
        {
            var state = State(category);
            return new DensityApplicationSnapshot(state.applied, EffectiveRecommendation.For(category),
                state.appliedSource, state.appliedReason, state.appliedTrigger, state.appliedAt,
                state.recommendationSource, state.decisionReason, ManualSelectionFor(category, now),
                OverrideRemaining(category, now), state.overrideDuration, CooldownRemaining(category, now),
                timing.automaticCooldown, PendingRecommendationFor(category));
        }
        public float OverrideRemaining(DensityCategory category, float now) =>
            Mathf.Max(0f, State(category).overrideUntil - now);
        public int BudgetFor(DensityCategory category) =>
            (category == DensityCategory.Environment ? environmentBudget : supplementaryTrailBudget).At(LevelFor(category));
        public string DecisionExplanation { get; private set; } = "Awaiting initial self-report";
        public string NavigationContext { get; private set; } = "PRE_HIKE";
        public string Feedback { get; private set; }
        public string ParticipantFeedback { get; private set; }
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
            initialLevels = new DensityLevels(initialLevels.environment, initialLevels.trail);
            environmentBudget?.Validate();
            supplementaryTrailBudget?.Validate();
        }

        void Awake()
        {
            OnValidate();
            sessionWeights = optimization.Capture();
            if (mode != HikingExperimentMode.Adaptive) mode = HikingExperimentMode.Automatic;
            input = GetComponent<ARInputRouter>();
            foreach (var category in Categories)
            {
                var state = State(category);
                state.applied = initialLevels.For(category);
                state.recommendation = policy.Evaluate(category, StabilizedContext);
                state.candidate = state.recommendation.level;
            }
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
            log?.EndCorrectionIfCategoryChanged(target);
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
            log?.EndCorrectionIfCategoryChanged(target);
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
            var state = State(category);
            int previous = state.applied;
            int next = Mathf.Clamp(previous + Math.Sign(direction), 1, 5);
            if (next == previous)
            {
                Feedback = "Density limit";
                log?.RecordDensityInteraction(category, previous, previous, false, source, Feedback);
                return false;
            }

            bool renewedOverride = state.overrideUntil > now;
            state.overrideUntil = now + manualOverrideSeconds;
            state.overrideDuration = manualOverrideSeconds;
            state.manualSelection = next;
            state.wasOverridden = manualOverrideSeconds > 0;
            state.overrideExpired = false;
            Apply(category, next, "manual_correction", "Manual density step", "explicit_input", now);
            ParticipantFeedback = category + " " + LevelIndicator(next);
            FeedbackCategory = category;
            ParticipantFeedbackUntil = now + gestureConfirmationSeconds;
            Feedback = ParticipantFeedback;
            log?.RecordDensityInteraction(category, previous, next, true, source, "Manual density step", now, renewedOverride);
            return true;
        }

        static string LevelIndicator(int level) => new string('●', level) + new string('○', 5 - level) + "   " + level + "/5";

        void Apply(DensityCategory category, int level, string source, string reason, string trigger, float now)
        {
            var state = State(category);
            int previous = state.applied;
            state.applied = Mathf.Clamp(level, 1, 5);
            state.appliedSource = source;
            state.appliedReason = reason;
            state.appliedTrigger = trigger;
            state.appliedAt = now;
            if (previous != state.applied) CategoryChanged?.Invoke(category, previous, state.applied);
        }

#if UNITY_EDITOR
        public void SetDeveloperLevel(DensityCategory category, int level)
        {
            var state = State(category);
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
            foreach (var category in Categories)
            {
                var state = State(category);
                state.overrideUntil = 0;
                state.nextDecision = 0;
            }
            TickPolicy();
        }

        // Historical scenarios explicitly set both channels to the same starting value.
        public void SetDeveloperLevel(int level)
        {
            foreach (var category in Categories) SetDeveloperLevel(category, level);
        }

#endif
        // Compatibility entry points for the historical single-channel validation probes.
        public void ManualStep(int direction) => ManualStep(DensityCategory.Trail, direction, Time.unscaledTime, "developer");
        public bool ProcessScroll(float delta, float now) => ProcessScroll(delta, now, DensityCategory.Trail);
        public int Level => Applied.trail;
        public int CandidateDensity => Candidates.trail;
        public float OverrideUntil => trail.overrideUntil;
        public bool OverrideActive => OverrideRemaining(DensityCategory.Trail, Time.unscaledTime) > 0;

        public PreferenceEstimate PreferenceEstimateFor(DensityCategory category)
        {
            var state = State(category);
            if (state.preferenceEstimate != null && state.preferenceKey.mode == mode) return state.preferenceEstimate;
            return PreferenceEstimate.Neutral(StabilizedContext, Candidates.For(category), 0,
                mode == HikingExperimentMode.Adaptive ? "Awaiting estimate" : "Automatic mode");
        }

        internal string AdaptivePreferenceSessionId =>
            mode == HikingExperimentMode.Adaptive ? preferenceMemory.SessionId : null;

        internal System.Collections.Generic.IReadOnlyList<PreferenceObservation> AdaptiveObservations(DensityCategory category) =>
            AdaptivePreferenceSessionId != null ? preferenceMemory.For(category) : System.Array.Empty<PreferenceObservation>();

        internal PreferenceEstimate CachedAdaptiveEstimate(DensityCategory category)
        {
            var state = State(category);
            return AdaptivePreferenceSessionId != null && state.preferenceKey.mode == HikingExperimentMode.Adaptive
                ? state.preferenceEstimate : null;
        }

        internal void SetPreferenceSession(string sessionId)
        {
            preferenceMemory.SetSession(sessionId);
            log?.DecisionHistory.Reset(sessionId);
            sessionWeights = optimization.Capture();
            optimizationResult = null;
            optimizationDiagnostics = null;
            lastEnvironmentEstimate = lastTrailEstimate = null;
            stabilizer.Reset();
            DetectedContext = default;
            ResetGesture();
            nextScroll = 0;
            foreach (var category in Categories)
            {
                var state = State(category);
                state.overrideUntil = state.nextDecision = 0;
                state.manualSelection = null;
                state.wasOverridden = state.overrideExpired = state.evidenceChanged = false;
                state.observationId = state.decisionReason = null;
                state.recommendationSource = state.appliedSource = state.appliedReason = state.appliedTrigger = null;
                state.appliedAt = null;
                state.overrideDuration = 0f;
                state.preferenceEstimate = null;
                state.recommendation = policy.Evaluate(category, StabilizedContext);
                state.candidate = state.recommendation.level;
                if (sessionId != null)
                    Apply(category, initialLevels.For(category), "initial", "Configured session start", null, Time.unscaledTime);
            }
        }

        bool evaluatingContext;

        internal void ObserveFinalizedCorrection(HikingResearchEvent observation)
        {
            string rejection = preferenceMemory.TryRemember(observation, mode);
            log?.RecordPreferenceObservation(observation, rejection,
                mode == HikingExperimentMode.Adaptive ? preferenceMemory.Count : 0);
            if (rejection != null) return;
            var state = State((DensityCategory)Enum.Parse(typeof(DensityCategory), observation.densityCategory));
            state.observationId = observation.observationId;
            state.evidenceChanged = true;
            if (!evaluatingContext) RefreshPreferenceEstimates();
        }

        void RefreshPreferenceEstimates()
        {
            bool adaptive = mode == HikingExperimentMode.Adaptive;
            foreach (var category in Categories)
            {
                var state = State(category);
                var observations = adaptive ? preferenceMemory.For(category) : null;
                var settings = preferenceLearning;
                var key = (mode, StabilizedContext, state.candidate, observations?.Count ?? 0,
                    settings.configurationId, settings.trailContextWeight, settings.activityWeight, settings.fatigueWeight,
                    settings.similarityExponent, settings.regularization);
                if (state.preferenceEstimate != null && state.preferenceKey.Equals(key)) continue;
                state.preferenceKey = key;
                state.preferenceEstimate = !adaptive
                    ? PreferenceEstimate.Neutral(StabilizedContext, state.candidate, 0, "Automatic mode")
                    : settings.TryNormalize(out var parameters)
                        ? ContextWeightedResidual.Estimate(StabilizedContext, state.candidate, observations, parameters)
                        : PreferenceEstimate.Neutral(StabilizedContext, state.candidate, observations.Count, "Invalid learning configuration");
                if (adaptive) log?.RecordPreferenceEstimate(category, state.preferenceEstimate, settings);
            }
            RefreshOptimization();
        }

        DensityObjectiveWeights sessionWeights;
        DensityOptimizationResult optimizationResult;
        DensityOptimizationDiagnostics optimizationDiagnostics;
        PreferenceEstimate lastEnvironmentEstimate, lastTrailEstimate;

        public DensityOptimizationResult OptimizationResult => mode == HikingExperimentMode.Adaptive ? optimizationResult : null;
        public DensityOptimizationDiagnostics OptimizationResultDiagnostics =>
            mode == HikingExperimentMode.Adaptive ? optimizationDiagnostics : null;
        public DensityLevels EffectiveRecommendation => OptimizationResult?.Selected ?? Candidates;
        public string ApplicationFallback => OptimizationResult?.FallbackReason ??
            (mode == HikingExperimentMode.Adaptive && environment.preferenceEstimate?.StoredCount == 0 &&
                trail.preferenceEstimate?.StoredCount == 0 ? "No eligible preference observations" : null);
        public int? PendingRecommendationFor(DensityCategory category)
        {
            int target = EffectiveRecommendation.For(category);
            return target != LevelFor(category) ? target : (int?)null;
        }
        public float CooldownRemaining(DensityCategory category, float now) =>
            Mathf.Max(0, State(category).nextDecision - now);
        internal string LastPreferenceObservationFor(DensityCategory category) => State(category).observationId;
        public DensityObjectiveWeights SessionObjectiveWeights => sessionWeights;
        public int? ManualSelectionFor(DensityCategory category, float now) =>
            OverrideRemaining(category, now) > 0 ? State(category).manualSelection : null;

        void RefreshOptimization()
        {
            if (mode != HikingExperimentMode.Adaptive)
            {
                optimizationResult = null;
                optimizationDiagnostics = null;
                lastEnvironmentEstimate = lastTrailEstimate = null;
                return;
            }

            var e = environment.preferenceEstimate;
            var t = trail.preferenceEstimate;
            if (ReferenceEquals(e, lastEnvironmentEstimate) && ReferenceEquals(t, lastTrailEstimate)) return;
            lastEnvironmentEstimate = e;
            lastTrailEstimate = t;
            string fallback = !StabilizedContext.PerceivedFatigue.HasValue ? "Fatigue unset" :
                e.Status == "Invalid learning configuration" || t.Status == "Invalid learning configuration"
                    ? "Invalid learning configuration" : !sessionWeights.Valid ? "Invalid objective weights" : null;

            // Changing the evidence or context can warrant a new diagnostic event
            // while the actual score table remains identical.
            var rule = Candidates;
            if (optimizationResult == null || optimizationResult.Rule.environment != rule.environment ||
                optimizationResult.Rule.trail != rule.trail || optimizationResult.EnvironmentTarget != e.Target ||
                optimizationResult.TrailTarget != t.Target || optimizationResult.FallbackReason != fallback)
                optimizationResult = DensityOptimizer.Optimize(rule, e.Target, t.Target, sessionWeights, fallback);
            float now = Time.unscaledTime;
            optimizationDiagnostics = new DensityOptimizationDiagnostics(optimizationResult, e, t, Applied,
                ManualSelectionFor(DensityCategory.Environment, now), ManualSelectionFor(DensityCategory.Trail, now));
            log?.RecordOptimization(optimizationDiagnostics);
        }

        readonly AdaptationContextStabilizer stabilizer = new AdaptationContextStabilizer();
        public AdaptiveContextSnapshot DetectedContext { get; private set; }
        public AdaptiveContextSnapshot StabilizedContext => stabilizer.Context;
        public bool ContextStable => !stabilizer.JunctionPending && !stabilizer.ActivityPending;
        internal float? JunctionStabilizationRemaining(float now) =>
            stabilizer.JunctionRemaining(DetectedContext.TrailContext, timing, now);
        internal float? ActivityStabilizationRemaining(float now) =>
            stabilizer.ActivityRemaining(DetectedContext.PhysicalActivity, timing, now);
        public DensityRecommendation RecommendationFor(DensityCategory category) => State(category).recommendation;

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
            var previousEnvironmentRule = environment.recommendation;
            var previousTrailRule = trail.recommendation;
            var previousTarget = EffectiveRecommendation;
            var previousOptimization = OptimizationResult;
            foreach (var category in Categories)
            {
                var state = State(category);
                int previousRule = state.candidate;
                state.recommendation = policy.Evaluate(category, StabilizedContext);
                state.candidate = state.recommendation.level;
                if (state.candidate != previousRule || state.decisionReason == null)
                    log?.ObserveApplicationRule(StabilizedContext, category, state.candidate);
            }

            // Build both recommendations from the same stabilized context before
            // independently applying each component through its existing gates.
            RefreshPreferenceEstimates();
            var effective = EffectiveRecommendation;
            bool contextChanged = !previousContext.Equals(StabilizedContext);
            bool detailsChanged = !ReferenceEquals(previousOptimization, OptimizationResult);
            bool explanationChanged = false;
            foreach (var category in Categories)
            {
                var state = State(category);
                bool policyChanged = !state.recommendation.Equals(category == DensityCategory.Environment ?
                    previousEnvironmentRule : previousTrailRule);
                explanationChanged |= ApplyRecommendation(category, effective.For(category), now, fatigueChanged,
                    contextChanged, policyChanged || detailsChanged || previousTarget.For(category) != effective.For(category));
            }
            if (explanationChanged)
                DecisionExplanation = $"Environment {environment.recommendation} → {effective.environment} · {environment.decisionReason}\n" +
                    $"Trail {trail.recommendation} → {effective.trail} · {trail.decisionReason}";
        }

        bool ApplyRecommendation(DensityCategory category, int target, float now, bool fatigueChanged,
            bool contextChanged, bool recommendationChanged)
        {
            var state = State(category);
            bool overridden = OverrideRemaining(category, now) > 0;
            bool justExpired = state.wasOverridden && !overridden;
            state.wasOverridden = overridden;
            state.overrideExpired |= justExpired;
            bool different = state.applied != target;
            bool cooldown = !fatigueChanged && now < state.nextDecision;
            string reason = !different ? (ContextStable ? "Already at recommendation" : "Context stabilizing") :
                overridden ? "Manual override" : cooldown ? "Automatic cooldown" : "Recommendation applied";
            bool applied = different && !overridden && !cooldown;
            string source = mode == HikingExperimentMode.Adaptive && ApplicationFallback == null &&
                state.preferenceEstimate.EffectiveWeight > 0
                ? "personalized_automatic" : "rule_based_automatic";
            string trigger = fatigueChanged ? "confirmed_fatigue" : state.overrideExpired ? "override_expiration" :
                contextChanged ? "context_transition" : state.evidenceChanged ? "finalized_observation" :
                mode == HikingExperimentMode.Adaptive && ApplicationFallback != null ? "rule_based_fallback" : "policy_evaluation";
            int previous = state.applied;
            if (applied)
            {
                Apply(category, target, source, reason, trigger, now);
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


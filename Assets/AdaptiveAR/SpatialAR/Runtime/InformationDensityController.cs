using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
namespace AdaptiveAR.Spatial
{
    public enum HikingExperimentMode{Manual,Automatic,UserCorrectableAutomatic}
    public struct DensityNavigationConstraints { public bool comparison, offTrail, routeDeviation, arrived; }
    public static class HikingDensityPolicy
    {
        // Existing density rules retained for explicit fatigue and navigation.
        public static int Decide(AdaptiveContextSnapshot context, DensityNavigationConstraints navigation, int preferenceOffset, int highFatigue, out string reason)
        {
            int level=3;reason="Baseline density 3";
            if(context.PerceivedFatigue>=highFatigue){level-=context.PerceivedFatigue==5?2:1;reason+="; high reported fatigue reduces optional environmental information";}
            if(preferenceOffset!=0){level+=preferenceOffset;reason+="; repeated accepted corrections add session preference "+preferenceOffset;}
            level=Mathf.Clamp(level,1,5);
            if(navigation.offTrail){level=2;reason+="; off-trail: retain destination and return bearing, reduce optional information";}
            else if(navigation.comparison){level=4;reason+="; route comparison requires navigation metrics";}
            else if((context.TrailContext==TrailContext.Junction)){level=Mathf.Max(3,level);reason+="; junction approach/decision requires at least navigation level 3";}
            else if(navigation.routeDeviation){level=3;reason+="; route deviation requires navigation context";}
            else if(navigation.arrived){level=2;reason+="; arrival reduces optional information";}
            return level;
        }
    }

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
        public HikingExperimentMode mode = HikingExperimentMode.UserCorrectableAutomatic;
        [SerializeField] DensityLevels initialLevels = new DensityLevels(2, 2);
        [SerializeField] DensityBudget environmentBudget = new DensityBudget(1);
        [SerializeField] DensityBudget supplementaryTrailBudget = new DensityBudget(0);
        public float manualOverrideSeconds = 45, automaticCooldownSeconds = 8, contextHoldSeconds = 1.5f, scrollCooldownSeconds = .15f;
        public float gestureThreshold = .8f, gestureQuietSeconds = .22f, gestureConfirmationSeconds = 1.5f;
        [Range(1,5)] public int highFatigueThreshold = 4;
        public static readonly IReadOnlyList<DensityCategory> Categories = System.Array.AsReadOnly(new[] { DensityCategory.Environment, DensityCategory.Trail });

        sealed class CategoryState
        {
            public int applied, candidate;
            public float overrideUntil, nextDecision, candidateSince;
        }
        readonly CategoryState environment = new CategoryState();
        readonly CategoryState trail = new CategoryState();
        CategoryState State(DensityCategory category) => category == DensityCategory.Environment ? environment : trail;
        public DensityLevels Applied => new DensityLevels(environment.applied, trail.applied);
        public DensityLevels Candidates => new DensityLevels(environment.candidate, trail.candidate);
        public int LevelFor(DensityCategory category) => State(category).applied;
        public float OverrideRemaining(DensityCategory category, float now) =>
            mode == HikingExperimentMode.UserCorrectableAutomatic ? Mathf.Max(0f, State(category).overrideUntil - now) : 0f;
        public int BudgetFor(DensityCategory category) =>
            (category == DensityCategory.Environment ? environmentBudget : supplementaryTrailBudget).At(LevelFor(category));
        public string DecisionExplanation { get; private set; } = "Awaiting initial self-report";
        public string NavigationContext { get; private set; } = "PRE_HIKE";
        public string Feedback { get; private set; }
        public string ParticipantFeedback { get; private set; }
        public float ParticipantFeedbackUntil { get; private set; }
        public DensityCategory? SelectedCategory { get; private set; }
        public event Action<DensityCategory, int, int> CategoryChanged;

        ARInputRouter input;
        DensityCategory? burstCategory;
        float nextScroll, nextPolicyPoll, gestureAccum, lastGestureInput = float.NegativeInfinity;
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
            input = GetComponent<ARInputRouter>();
            foreach (var category in Categories)
                State(category).applied = State(category).candidate = initialLevels.For(category);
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
            if (now - lastGestureInput >= gestureQuietSeconds) ResetGesture();
            bool suppressGameplayInput = input && input.SuppressGameplayInput();
            bool hud = input && input.HudInteractionActive;
            bool transition = input && input.HudTransitionThisFrame;
            var target = hud
                ? (input.PointerHudTarget() == UnifiedInformationPresenter.HudPanel.Navigation ? (DensityCategory?)DensityCategory.Trail : null)
                : Application.isFocused && input ? input.ResolveDensityTarget() : null;
            if (transition || hud && !target.HasValue) ResetGesture();
            SelectedCategory = now - lastGestureInput < gestureQuietSeconds ? burstCategory : target;
            float scroll = Mouse.current == null ? 0f : NormalizeWheel(Mouse.current.scroll.ReadValue().y);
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

            if (now < nextPolicyPoll) return;
            nextPolicyPoll = now + .2f;
            TickPolicy();
        }

        void ResetGesture()
        {
            burstCategory = null;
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
            if (Mathf.Abs(delta) < WheelNoise) return false;
            if (now - lastGestureInput >= gestureQuietSeconds)
            {
                ResetGesture();
                burstCategory = target;
            }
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
            var state = State(category);
            int previous = state.applied;
            int next = Mathf.Clamp(previous + Math.Sign(direction), 1, 5);
            if (mode == HikingExperimentMode.Automatic || next == previous)
            {
                Feedback = mode == HikingExperimentMode.Automatic ? "Automatic condition · manual correction disabled" : "Density limit";
                log?.RecordDensityInteraction(category, previous, previous, false, source, Feedback);
                return false;
            }

            if (mode == HikingExperimentMode.UserCorrectableAutomatic) state.overrideUntil = now + manualOverrideSeconds;
            Apply(category, next);
            ParticipantFeedback = category + " " + LevelIndicator(next);
            ParticipantFeedbackUntil = now + gestureConfirmationSeconds;
            Feedback = ParticipantFeedback;
            log?.RecordDensityInteraction(category, previous, next, true, source, "Manual density step");
            return true;
        }

        static string LevelIndicator(int level) => new string('●', level) + new string('○', 5 - level) + "   " + level + "/5";

        void Apply(DensityCategory category, int level)
        {
            var state = State(category);
            int previous = state.applied;
            state.applied = Mathf.Clamp(level, 1, 5);
            if (previous != state.applied) CategoryChanged?.Invoke(category, previous, state.applied);
        }

#if UNITY_EDITOR
        public void SetDeveloperLevel(DensityCategory category, int level)
        {
            var state = State(category);
            int previous = state.applied;
            if (mode == HikingExperimentMode.UserCorrectableAutomatic)
                state.overrideUntil = Time.unscaledTime + manualOverrideSeconds;
            Apply(category, level);
            log?.RecordDensityChange("DEVELOPER_DENSITY_SELECTION", "developer", "Scenario tester", previous, false, category);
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

        public void TickPolicy()
        {
            var context = navigation.CurrentContext;
            var constraints = new DensityNavigationConstraints
            {
                comparison = navigation.ComparisonOpen, offTrail = navigation.OffTrail,
                routeDeviation = navigation.OffPlannedRoute, arrived = navigation.Completed
            };
            int proposed = HikingDensityPolicy.Decide(context, constraints, 0, highFatigueThreshold, out string reason);
            DecisionExplanation = reason;
            NavigationContext = constraints.offTrail ? "OFF_TRAIL" : constraints.comparison ? "ROUTE_COMPARISON" :
                context.TrailContext == TrailContext.Junction ? "JUNCTION_APPROACH_OR_DECISION" :
                constraints.routeDeviation ? "ROUTE_DEVIATION" : constraints.arrived ? "ARRIVAL" : "CALM_TRAIL";
            float now = Time.unscaledTime;
            foreach (var category in Categories)
            {
                var state = State(category);
                if (state.candidate != proposed)
                {
                    state.candidate = proposed;
                    state.candidateSince = now;
                    log?.Record("AUTOMATIC_DENSITY_DECISION", category + " " + proposed + " · " + reason);
                }
                if (mode == HikingExperimentMode.Manual || OverrideRemaining(category, now) > 0 ||
                    now - state.candidateSince < contextHoldSeconds || now < state.nextDecision || state.applied == proposed)
                    continue;

                int previous = state.applied;
                Apply(category, proposed);
                state.nextDecision = now + automaticCooldownSeconds;
                log?.RecordDensityChange("AUTOMATIC_DENSITY_CHANGE", "automatic", reason, previous, false, category);
            }
        }
    }

    public static class DensityContentRules
    {
        public static string Primary(int level,bool recommended,string destination,string branchName)=>recommended?destination:branchName;
        public static string Secondary(int level,RouteAnnotationData d)
        {
            if(level<2)return "";string text=(d.distanceMeters/1000).ToString("F2")+" km";
            if(level>=3)text+=" · "+d.walkingMinutes+" min";
            if(level>=4)text+="\n"+d.difficulty+" · +"+d.ascentMeters.ToString("F0")+" m";
            if(level>=5&&!string.IsNullOrEmpty(d.contextDescription))text+="\n"+d.contextDescription;return text;
        }
    }
}


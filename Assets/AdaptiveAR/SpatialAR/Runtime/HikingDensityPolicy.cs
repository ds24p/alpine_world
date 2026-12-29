using System;
using UnityEngine;
using AdaptiveAR.Exploration;

namespace AdaptiveAR.Spatial
{
    [Serializable]
    public sealed class DensityRule
    {
        [Range(1, 5)] public int baseline = 3;
        public int nonJunction, junction;
        public int moving, standingStill = 1;
        public int fatigueUnset, fatigue1, fatigue2, fatigue3, fatigue4, fatigue5;

        public DensityRule(int junction, int fatigue4 = 0, int fatigue5 = 0)
        {
            this.junction = junction;
            this.fatigue4 = fatigue4;
            this.fatigue5 = fatigue5;
        }

        public DensityRecommendation Evaluate(AdaptiveContextSnapshot context) => new DensityRecommendation(
            baseline, context.TrailContext == TrailContext.Junction ? junction : nonJunction,
            context.PhysicalActivity == PhysicalActivity.Moving ? moving : standingStill,
            context.PerceivedFatigue switch
            {
                1 => fatigue1, 2 => fatigue2, 3 => fatigue3, 4 => fatigue4, 5 => fatigue5, _ => fatigueUnset
            });
    }

    [Serializable]
    public struct DensityRecommendation : IEquatable<DensityRecommendation>
    {
        public int baseline, junctionModifier, activityModifier, fatigueModifier, sum, level;

        public DensityRecommendation(int baseline, int junction, int activity, int fatigue)
        {
            this.baseline = baseline;
            junctionModifier = junction;
            activityModifier = activity;
            fatigueModifier = fatigue;
            sum = baseline + junction + activity + fatigue;
            level = Mathf.Clamp(sum, 1, 5);
        }

        public bool Equals(DensityRecommendation other) => baseline == other.baseline &&
            junctionModifier == other.junctionModifier && activityModifier == other.activityModifier &&
            fatigueModifier == other.fatigueModifier && sum == other.sum && level == other.level;
        public override bool Equals(object obj) => obj is DensityRecommendation other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(baseline, junctionModifier, activityModifier, fatigueModifier, sum, level);

        public override string ToString() =>
            $"{baseline} + ({junctionModifier}) + ({activityModifier}) + ({fatigueModifier}) = {sum} → {level}";
    }

    // Workload and visual clutter motivate prioritizing task-relevant information.
    // Wickens (2008), doi:10.1518/001872008X288394; Rosenholtz et al. (2007), doi:10.1167/7.2.17.
    // The modifier magnitudes are prototype heuristics.
    [Serializable]
    public sealed class HikingDensityPolicy
    {
        public const string Version = "phase5g2-unified-rules-v1";
        [Tooltip("Set a distinct identifier for each experimental configuration.")]
        public string configurationId = "initial";
        public DensityRule information = new DensityRule(-1, -1, -2);
        public DensityRule environment => information;
        public DensityRule trail => information;

        public DensityRecommendation Evaluate(AdaptiveContextSnapshot context) => information.Evaluate(context);

        public DensityRecommendation Evaluate(DensityCategory category, AdaptiveContextSnapshot context) => Evaluate(context);
    }

    [Serializable]
    public sealed class AdaptationTiming
    {
        [Min(0)] public float enterJunction = .5f, leaveJunction = 2f;
        [Min(0)] public float startMoving = .5f, stopMoving = 2f;
        [Min(0)] public float automaticCooldown = 3f;
        [Min(0)] public float correctionGrouping = .65f;
    }

    // Each binary signal has its own pending start time. A return to the stable
    // value clears its timer, independently of the other signal.
    public sealed class AdaptationContextStabilizer
    {
        float? junctionSince, activitySince;
        public bool JunctionPending => junctionSince.HasValue;
        public bool ActivityPending => activitySince.HasValue;
        public AdaptiveContextSnapshot Context { get; private set; }

        internal float? JunctionRemaining(TrailContext detected, AdaptationTiming timing, float now) =>
            Remaining(junctionSince, detected == TrailContext.Junction ? timing.enterJunction : timing.leaveJunction, now);

        internal float? ActivityRemaining(PhysicalActivity detected, AdaptationTiming timing, float now) =>
            Remaining(activitySince, detected == PhysicalActivity.Moving ? timing.startMoving : timing.stopMoving, now);

        static float? Remaining(float? since, float delay, float now) =>
            since.HasValue ? Mathf.Max(0f, delay - (now - since.Value)) : (float?)null;

        internal void Reset()
        {
            junctionSince = activitySince = null;
            Context = default;
        }

        public void Advance(AdaptiveContextSnapshot detected, AdaptationTiming timing, float now)
        {
            var junction = AdvanceSignal(Context.TrailContext, detected.TrailContext, ref junctionSince, now,
                detected.TrailContext == TrailContext.Junction ? timing.enterJunction : timing.leaveJunction);
            var activity = AdvanceSignal(Context.PhysicalActivity, detected.PhysicalActivity, ref activitySince, now,
                detected.PhysicalActivity == PhysicalActivity.Moving ? timing.startMoving : timing.stopMoving);
            Context = new AdaptiveContextSnapshot(junction, activity, detected.PerceivedFatigue);
        }

        static T AdvanceSignal<T>(T stable, T detected, ref float? since, float now, float delay) where T : Enum
        {
            if (System.Collections.Generic.EqualityComparer<T>.Default.Equals(stable, detected))
            {
                since = null;
                return stable;
            }
            since ??= now;
            if (now - since.Value < delay) return stable;
            since = null;
            return detected;
        }
    }
}

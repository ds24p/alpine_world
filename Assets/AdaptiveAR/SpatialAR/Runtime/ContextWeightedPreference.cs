using System;
using System.Collections.Generic;
using AdaptiveAR.Exploration;
using UnityEngine;

namespace AdaptiveAR.Spatial
{
    [Serializable]
    public sealed class PreferenceLearningSettings
    {
        public const string Version = "phase4ab-gower-residual-v1";
        public string configurationId = "initial";
        [Min(0)] public float trailContextWeight = .4f, activityWeight = .3f, fatigueWeight = .3f;
        [Min(0)] public float similarityExponent = 2f, regularization = 1f;

        public bool TryNormalize(out PreferenceParameters parameters)
        {
            double sum = (double)trailContextWeight + activityWeight + fatigueWeight;
            parameters = default;
            if (!Nonnegative(trailContextWeight) || !Nonnegative(activityWeight) || !Nonnegative(fatigueWeight) ||
                sum <= 0 || !Nonnegative(similarityExponent) || similarityExponent == 0 ||
                !Nonnegative(regularization) || regularization == 0) return false;
            parameters = new PreferenceParameters(trailContextWeight / sum, activityWeight / sum, fatigueWeight / sum,
                similarityExponent, regularization);
            return true;
        }

        static bool Nonnegative(float value) => value >= 0 && !float.IsInfinity(value);
    }

    public readonly struct PreferenceParameters
    {
        public readonly double trail, activity, fatigue, exponent, regularization;

        internal PreferenceParameters(double trail, double activity, double fatigue, double exponent, double regularization)
        {
            this.trail = trail;
            this.activity = activity;
            this.fatigue = fatigue;
            this.exponent = exponent;
            this.regularization = regularization;
        }

        // Weighted Gower similarity (Gower, 1971, doi:10.2307/2528823).
        // Fatigue uses equally spaced ordinal levels as a prototype assumption.
        public bool TrySimilarity(AdaptiveContextSnapshot left, AdaptiveContextSnapshot right, out double similarity) =>
            TrySimilarity(left, right, out similarity, out _);

        internal bool TrySimilarity(AdaptiveContextSnapshot left, AdaptiveContextSnapshot right, out double similarity,
            out PreferenceDifferences differences)
        {
            similarity = 0;
            differences = default;
            if (exponent <= 0 || !Rated(left.PerceivedFatigue) || !Rated(right.PerceivedFatigue)) return false;
            if (left.Equals(right)) { similarity = 1; return true; }
            differences = new PreferenceDifferences(left.TrailContext == right.TrailContext ? 0 : 1,
                left.PhysicalActivity == right.PhysicalActivity ? 0 : 1,
                Math.Abs(left.PerceivedFatigue.Value - right.PerceivedFatigue.Value) / 4d, this);
            similarity = Math.Min(1, (differences.Trail == 0 ? trail : 0) +
                (differences.Activity == 0 ? activity : 0) + fatigue * (1 - differences.Fatigue));
            return true;
        }

        internal static bool Rated(int? fatigue) => fatigue >= 1 && fatigue <= 5;
    }

    internal readonly struct PreferenceDifferences
    {
        internal readonly double Trail, Activity, Fatigue;
        internal readonly double TrailPenalty, ActivityPenalty, FatiguePenalty;

        internal PreferenceDifferences(double trail, double activity, double fatigue, PreferenceParameters parameters)
        {
            Trail = trail;
            Activity = activity;
            Fatigue = fatigue;
            TrailPenalty = trail * parameters.trail;
            ActivityPenalty = activity * parameters.activity;
            FatiguePenalty = fatigue * parameters.fatigue;
        }
    }

    public readonly struct PreferenceObservation
    {
        public readonly string sessionId, timestamp, id, policyVersion, policyConfiguration;
        public readonly DensityCategory category;
        public readonly AdaptiveContextSnapshot context;
        public readonly int recommendation, selectedDensity;
        internal readonly float? SessionSeconds;
        public int Residual => selectedDensity - recommendation;

        internal PreferenceObservation(HikingResearchEvent e, DensityCategory category, AdaptiveContextSnapshot context)
        {
            sessionId = e.sessionId;
            timestamp = e.timestamp;
            id = e.observationId;
            policyVersion = e.policyVersion;
            policyConfiguration = e.policyConfiguration;
            this.category = category;
            this.context = context;
            recommendation = e.ruleRecommendation.level;
            selectedDensity = e.newDensity;
            SessionSeconds = e.PreferenceSessionSeconds;
        }
    }

    public sealed class PreferenceMemory
    {
        readonly HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
        readonly List<PreferenceObservation> environment = new List<PreferenceObservation>();
        readonly List<PreferenceObservation> trail = new List<PreferenceObservation>();
        readonly IReadOnlyList<PreferenceObservation> environmentView, trailView;

        public PreferenceMemory()
        {
            environmentView = environment.AsReadOnly();
            trailView = trail.AsReadOnly();
        }

        public string SessionId { get; private set; }
        public int Count => ids.Count;
        public IReadOnlyList<PreferenceObservation> For(DensityCategory category) =>
            category == DensityCategory.Environment ? environmentView : trailView;

        public void SetSession(string sessionId)
        {
            if (SessionId == sessionId) return;
            SessionId = sessionId;
            ids.Clear();
            environment.Clear();
            trail.Clear();
        }

        public string TryRemember(HikingResearchEvent e, HikingExperimentMode activeMode)
        {
            if (e.eventType != "FINALIZED_DENSITY_CORRECTION" || !e.accepted || e.correctionCount < 1)
                return "Not a successful finalized explicit correction";
            if (e.mode != nameof(HikingExperimentMode.Adaptive) || activeMode != HikingExperimentMode.Adaptive)
                return "Adaptive mode required";
            if (e.developerTriggered) return "Development correction";
            if (SessionId == null || e.sessionId != SessionId) return "Different or inactive session";
            if (!e.adaptationContextStable) return "Correction context was unstable";
            if (!e.hasPerceivedFatigue || !PreferenceParameters.Rated(e.fatigue)) return "Fatigue was unset or invalid";
            if (!Enum.TryParse(e.densityCategory, out DensityCategory category) || !Enum.IsDefined(typeof(DensityCategory), category) ||
                !Enum.TryParse(e.stabilizedTrailContext, out TrailContext junction) || !Enum.IsDefined(typeof(TrailContext), junction) ||
                !Enum.TryParse(e.stabilizedPhysicalActivity, out PhysicalActivity activity) || !Enum.IsDefined(typeof(PhysicalActivity), activity))
                return "Invalid category or stabilized context";
            if (string.IsNullOrEmpty(e.observationId) || string.IsNullOrEmpty(e.timestamp) ||
                string.IsNullOrEmpty(e.policyVersion) || e.ruleRecommendation.level < 1 ||
                e.ruleRecommendation.level > 5 || e.newDensity < 1 || e.newDensity > 5 ||
                e.preferenceResidual != e.newDensity - e.ruleRecommendation.level)
                return "Invalid correction provenance or values";
            if (!ids.Add(e.observationId)) return "Duplicate observation";
            var observation = new PreferenceObservation(e, category, new AdaptiveContextSnapshot(junction, activity, e.fatigue));
            (category == DensityCategory.Environment ? environment : trail).Add(observation);
            return null;
        }
    }

    [Serializable]
    public struct PreferenceContribution
    {
        public string observationId;
        public double similarity, weight, weightedResidual;
        public int residual;
        internal PreferenceDifferences Differences;
    }

    public sealed class PreferenceEstimate
    {
        public AdaptiveContextSnapshot Context { get; }
        public int Recommendation { get; }
        public int StoredCount { get; }
        public int ContributingCount { get; }
        public double EffectiveWeight { get; }
        public double EvidenceStrength { get; }
        public double EstimatedResidual { get; }
        public double UnclampedTarget => Recommendation + EstimatedResidual;
        public double Target => Math.Max(1, Math.Min(5, UnclampedTarget));
        public string Status { get; }
        public IReadOnlyList<PreferenceContribution> Contributions { get; }
        internal PreferenceParameters? Parameters { get; }
        internal double WeightedResidualSum { get; }

        internal PreferenceEstimate(AdaptiveContextSnapshot context, int recommendation, int stored, int contributing,
            double weight, double evidence, double residual, string status, PreferenceContribution[] contributions = null,
            PreferenceParameters? parameters = null, double weightedResidualSum = 0)
        {
            Context = context;
            Recommendation = recommendation;
            StoredCount = stored;
            ContributingCount = contributing;
            EffectiveWeight = weight;
            EvidenceStrength = evidence;
            EstimatedResidual = residual;
            Status = status;
            Parameters = parameters;
            WeightedResidualSum = weightedResidualSum;
            Contributions = contributions == null ? Array.Empty<PreferenceContribution>() : Array.AsReadOnly(contributions);
        }

        internal static PreferenceEstimate Neutral(AdaptiveContextSnapshot context, int recommendation, int stored, string status,
            PreferenceParameters? parameters = null) =>
            new PreferenceEstimate(context, recommendation, stored, 0, 0, 0, 0, status, parameters: parameters);
    }

    public static class ContextWeightedResidual
    {
        public static PreferenceEstimate Estimate(AdaptiveContextSnapshot context, int recommendation,
            IReadOnlyList<PreferenceObservation> observations, PreferenceParameters parameters)
        {
            if (!PreferenceParameters.Rated(context.PerceivedFatigue))
                return PreferenceEstimate.Neutral(context, recommendation, observations.Count, "Fatigue unset or invalid", parameters);
            if (parameters.regularization <= 0)
                return PreferenceEstimate.Neutral(context, recommendation, observations.Count, "Invalid learning configuration");
            if (observations.Count == 0)
                return PreferenceEstimate.Neutral(context, recommendation, 0, "No observations", parameters);

            var contributions = new PreferenceContribution[observations.Count];
            double totalWeight = 0, weightedResidual = 0;
            int contributing = 0;
            for (int i = 0; i < observations.Count; i++)
            {
                var observation = observations[i];
                parameters.TrySimilarity(context, observation.context, out double similarity, out var differences);
                double weight = Math.Pow(similarity, parameters.exponent);
                double contribution = weight * observation.Residual;
                if (weight > 0) contributing++;
                totalWeight += weight;
                weightedResidual += contribution;
                contributions[i] = new PreferenceContribution { observationId = observation.id, residual = observation.Residual,
                    similarity = similarity, weight = weight, weightedResidual = contribution, Differences = differences };
            }
            double denominator = parameters.regularization + totalWeight;
            return new PreferenceEstimate(context, recommendation, observations.Count, contributing, totalWeight,
                totalWeight / denominator, weightedResidual / denominator,
                contributing == 0 ? "No contributing observations" : "Estimated", contributions, parameters, weightedResidual);
        }
    }
}

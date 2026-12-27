using System;
using System.Collections.Generic;
using UnityEngine;

namespace AdaptiveAR.Spatial
{
    [Serializable]
    public sealed class DensityOptimizationSettings
    {
        public const string Version = "phase4c-weighted-sum-v1";
        public string configurationId = "initial";
        [Min(0)] public double relevanceWeight = .30, preferenceWeight = .70;

        public DensityObjectiveWeights Capture() =>
            new DensityObjectiveWeights(configurationId, relevanceWeight, preferenceWeight);
    }

    public readonly struct DensityObjectiveWeights
    {
        public readonly string ConfigurationId;
        public readonly double ConfiguredRelevance, ConfiguredPreference, Relevance, Preference;
        public readonly bool Valid;

        internal DensityObjectiveWeights(string id, double relevance, double preference)
        {
            ConfigurationId = id;
            ConfiguredRelevance = relevance;
            ConfiguredPreference = preference;
            double scale = Math.Max(relevance, preference);
            Valid = relevance >= 0 && preference >= 0 && scale > 0 && !double.IsInfinity(scale);
            Relevance = Preference = 0;
            if (!Valid) return;
            double sum = relevance / scale + preference / scale;
            Relevance = relevance / scale / sum;
            Preference = preference / scale / sum;
        }
    }

    public readonly struct DensityCandidate
    {
        public DensityLevels Levels { get; }
        public double Relevance { get; }
        public double Preference { get; }
        public double Utility { get; }
        internal double WeightedRelevance { get; }
        internal double WeightedPreference { get; }

        internal DensityCandidate(DensityLevels levels, double relevance, double preference, DensityObjectiveWeights weights)
        {
            Levels = levels;
            Relevance = relevance;
            Preference = preference;
            WeightedRelevance = weights.Relevance * relevance;
            WeightedPreference = weights.Preference * preference;
            Utility = Math.Min(1, WeightedRelevance + WeightedPreference);
        }
    }

    public sealed class DensityOptimizationResult
    {
        public DensityLevels Rule { get; }
        public double EnvironmentTarget { get; }
        public double TrailTarget { get; }
        public DensityObjectiveWeights Weights { get; }
        public DensityLevels Selected => Ranking.Count == 0 ? Rule : Ranking[0].Levels;
        public DensityCandidate? SelectedScore => Ranking.Count == 0 ? (DensityCandidate?)null : Ranking[0];
        public string FallbackReason { get; }
        public string TieBreak { get; }
        public IReadOnlyList<DensityCandidate> Ranking { get; }

        internal DensityOptimizationResult(DensityLevels rule, double environment, double trail, DensityObjectiveWeights weights,
            string fallback, string tieBreak = null, DensityCandidate[] ranking = null)
        {
            Rule = rule;
            EnvironmentTarget = environment;
            TrailTarget = trail;
            Weights = weights;
            FallbackReason = fallback;
            TieBreak = tieBreak;
            Ranking = ranking == null ? Array.Empty<DensityCandidate>() : Array.AsReadOnly(ranking);
        }
    }

    public sealed class DensityOptimizationDiagnostics
    {
        public DensityOptimizationResult Result { get; }
        public PreferenceEstimate Environment { get; }
        public PreferenceEstimate Trail { get; }
        public AdaptiveContextSnapshot Context => Environment.Context;
        public HikingExperimentMode Mode => HikingExperimentMode.Adaptive;
        public bool PersonalizationActive => true;
        public DensityLevels AppliedAtEvaluation { get; }
        public int? ManualEnvironmentAtEvaluation { get; }
        public int? ManualTrailAtEvaluation { get; }

        internal DensityOptimizationDiagnostics(DensityOptimizationResult result, PreferenceEstimate environment,
            PreferenceEstimate trail, DensityLevels applied, int? manualEnvironment, int? manualTrail)
        {
            Result = result;
            Environment = environment;
            Trail = trail;
            AppliedAtEvaluation = applied;
            ManualEnvironmentAtEvaluation = manualEnvironment;
            ManualTrailAtEvaluation = manualTrail;
        }
    }

    public static class DensityOptimizer
    {
        // Anchor each tie group to its maximum utility. Pairwise epsilon comparisons
        // would not be transitive and could make the ranking depend on input order.
        public const double UtilityTieTolerance = 1e-12;

        public static DensityOptimizationResult Optimize(DensityLevels rule, double environment, double trail,
            DensityObjectiveWeights weights, string fallback = null)
        {
            rule = new DensityLevels(rule.environment, rule.trail);
            if (fallback == null && !weights.Valid) fallback = "Invalid objective weights";
            if (fallback == null && (!ValidTarget(environment) || !ValidTarget(trail))) fallback = "Invalid personalized target";
            if (fallback != null) return new DensityOptimizationResult(rule, environment, trail, weights, fallback);

            var ranking = new DensityCandidate[25];
            int i = 0;
            for (int e = 1; e <= 5; e++)
            for (int t = 1; t <= 5; t++)
                ranking[i++] = new DensityCandidate(new DensityLevels(e, t),
                    Score(e, t, rule.environment, rule.trail), Score(e, t, environment, trail), weights);

            Array.Sort(ranking, (a, b) => b.Utility.CompareTo(a.Utility));
            string tieBreak = null;
            for (int start = 0; start < ranking.Length;)
            {
                int end = start + 1;
                while (end < ranking.Length && ranking[start].Utility - ranking[end].Utility <= UtilityTieTolerance) end++;
                if (end - start > 1)
                {
                    Array.Sort(ranking, start, end - start, TieOrder);
                    if (start == 0)
                    {
                        var first = ranking[0];
                        var second = ranking[1];
                        tieBreak = first.Relevance != second.Relevance ? "Higher contextual relevance" :
                            first.Levels.environment != second.Levels.environment ? "Lower Environment density" : "Lower Trail density";
                    }
                }
                start = end;
            }
            return new DensityOptimizationResult(rule, environment, trail, weights, null, tieBreak, ranking);
        }

        static readonly IComparer<DensityCandidate> TieOrder = Comparer<DensityCandidate>.Create((a, b) =>
        {
            int comparison = b.Relevance.CompareTo(a.Relevance);
            if (comparison != 0) return comparison;
            comparison = a.Levels.environment.CompareTo(b.Levels.environment);
            return comparison != 0 ? comparison : a.Levels.trail.CompareTo(b.Levels.trail);
        });

        static bool ValidTarget(double level) => level >= 1 && level <= 5;

        static double Score(int environment, int trail, double environmentTarget, double trailTarget)
        {
            double e = environment - environmentTarget, t = trail - trailTarget;
            return 1 - (e * e + t * t) / 32;
        }
    }
}

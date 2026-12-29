using System;
using System.Collections.Generic;
using UnityEngine;

namespace AdaptiveAR.Spatial
{
    [Serializable]
    public sealed class DensityOptimizationSettings
    {
        public const string Version = "phase5g2-unified-weighted-sum-v1";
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
        public int Level { get; }
        public double Relevance { get; }
        public double Preference { get; }
        public double Utility { get; }
        internal double WeightedRelevance { get; }
        internal double WeightedPreference { get; }

        internal DensityCandidate(int level, double relevance, double preference, DensityObjectiveWeights weights)
        {
            Level = level;
            Relevance = relevance;
            Preference = preference;
            WeightedRelevance = weights.Relevance * relevance;
            WeightedPreference = weights.Preference * preference;
            Utility = Math.Min(1, WeightedRelevance + WeightedPreference);
        }
    }

    public sealed class DensityOptimizationResult
    {
        public int RuleLevel { get; }
        public double Target { get; }
        public DensityObjectiveWeights Weights { get; }
        public int SelectedLevel => Ranking.Count == 0 ? RuleLevel : Ranking[0].Level;
        public DensityCandidate? SelectedScore => Ranking.Count == 0 ? (DensityCandidate?)null : Ranking[0];
        public string FallbackReason { get; }
        public string TieBreak { get; }
        public IReadOnlyList<DensityCandidate> Ranking { get; }

        internal DensityOptimizationResult(int rule, double target, DensityObjectiveWeights weights,
            string fallback, string tieBreak = null, DensityCandidate[] ranking = null)
        {
            RuleLevel = rule;
            Target = target;
            Weights = weights;
            FallbackReason = fallback;
            TieBreak = tieBreak;
            Ranking = ranking == null ? Array.Empty<DensityCandidate>() : Array.AsReadOnly(ranking);
        }
    }

    public sealed class DensityOptimizationDiagnostics
    {
        public DensityOptimizationResult Result { get; }
        public PreferenceEstimate Estimate { get; }
        public AdaptiveContextSnapshot Context => Estimate.Context;
        public int AppliedDensity { get; }
        public int? ManualDensity { get; }

        internal DensityOptimizationDiagnostics(DensityOptimizationResult result, PreferenceEstimate estimate,
            int applied, int? manual)
        {
            Result = result;
            Estimate = estimate;
            AppliedDensity = applied;
            ManualDensity = manual;
        }
    }

    public static class DensityOptimizer
    {
        // Anchor each tie group to its maximum utility. Pairwise epsilon comparisons
        // would not be transitive and could make the ranking depend on input order.
        public const double UtilityTieTolerance = 1e-12;

        public static DensityOptimizationResult Optimize(int rule, double target, DensityObjectiveWeights weights,
            string fallback = null)
        {
            rule = Mathf.Clamp(rule, 1, 5);
            if (fallback == null && !weights.Valid) fallback = "Invalid objective weights";
            if (fallback == null && !ValidTarget(target)) fallback = "Invalid personalized target";
            if (fallback != null) return new DensityOptimizationResult(rule, target, weights, fallback);
            var ranking = new DensityCandidate[5];
            for (int level = 1; level <= 5; level++)
                ranking[level - 1] = new DensityCandidate(level, Score(level, rule), Score(level, target), weights);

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
                            "Lower density";
                    }
                }
                start = end;
            }
            return new DensityOptimizationResult(rule, target, weights, null, tieBreak, ranking);
        }

        static readonly IComparer<DensityCandidate> TieOrder = Comparer<DensityCandidate>.Create((a, b) =>
        {
            int comparison = b.Relevance.CompareTo(a.Relevance);
            if (comparison != 0) return comparison;
            return a.Level.CompareTo(b.Level);
        });

        static bool ValidTarget(double level) => level >= 1 && level <= 5;

        static double Score(int level, double target)
        {
            double difference = level - target;
            return 1 - difference * difference / 16;
        }
    }
}

using System;
using System.Linq;
using AdaptiveAR.Exploration;
using AdaptiveAR.Spatial;

namespace AdaptiveAR.SpatialValidation
{
    public static class DensityOptimizationChecks
    {
        public static void Run(Action<string, bool> check)
        {
            var weights = new DensityOptimizationSettings().Capture();
            var policy = new HikingDensityPolicy();
            CheckRow(check, policy, weights, TrailContext.NonJunction, PhysicalActivity.Moving, 3, 3, 3, 2, 1);
            CheckRow(check, policy, weights, TrailContext.NonJunction, PhysicalActivity.StandingStill, 4, 4, 4, 3, 2);
            CheckRow(check, policy, weights, TrailContext.Junction, PhysicalActivity.Moving, 2, 2, 2, 1, 1);
            CheckRow(check, policy, weights, TrailContext.Junction, PhysicalActivity.StandingStill, 3, 3, 3, 2, 1);

            var result = DensityOptimizer.Optimize(3, 4, weights);
            check("Five distinct candidates and scalar objective values",
                result.SelectedLevel == 4 && result.Ranking.Select(c => c.Level).Distinct().Count() == 5 &&
                result.Ranking.All(c => Near(c.Relevance, 1 - Math.Pow(c.Level - 3, 2) / 16) &&
                    Near(c.Preference, 1 - Math.Pow(c.Level - 4, 2) / 16) &&
                    Near(c.Utility, .30 * c.Relevance + .70 * c.Preference)));

            var equal = new DensityOptimizationSettings { relevanceWeight = .5, preferenceWeight = .5 }.Capture();
            var relevanceTie = DensityOptimizer.Optimize(3, 4, equal);
            check("Utility tie favors the contextual rule", relevanceTie.SelectedLevel == 3 &&
                relevanceTie.TieBreak == "Higher contextual relevance");
            var densityTie = DensityOptimizer.Optimize(3, 3, weights);
            check("Equal relevance and utility rank lower density first",
                densityTie.Ranking.Select(candidate => candidate.Level).SequenceEqual(new[] { 3, 2, 4, 1, 5 }));
            check("Invalid objective and target fall back to Q",
                DensityOptimizer.Optimize(3, 4, default).SelectedLevel == 3 &&
                DensityOptimizer.Optimize(3, double.NaN, weights).FallbackReason == "Invalid personalized target");
        }

        static void CheckRow(Action<string, bool> check, HikingDensityPolicy policy, DensityObjectiveWeights weights,
            TrailContext trail, PhysicalActivity activity, params int[] expected)
        {
            for (int i = 0; i < expected.Length; i++)
            {
                int q = policy.Evaluate(new AdaptiveContextSnapshot(trail, activity, i + 1)).level;
                check($"{trail}/{activity}/fatigue {i + 1} selects Q with no evidence",
                    q == expected[i] && DensityOptimizer.Optimize(q, q, weights).SelectedLevel == q);
            }
            var unset = new AdaptiveContextSnapshot(trail, activity, null);
            check($"{trail}/{activity}/unset stays distinguishable and neutral",
                !unset.PerceivedFatigue.HasValue && policy.Evaluate(unset).level == expected[0]);
        }

        static bool Near(double a, double b) => Math.Abs(a - b) < 1e-10;
    }
}

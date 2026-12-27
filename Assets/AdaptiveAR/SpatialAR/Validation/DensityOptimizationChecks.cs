using System;
using System.Linq;
using AdaptiveAR.Exploration;
using AdaptiveAR.Spatial;
using UnityEngine;

namespace AdaptiveAR.SpatialValidation
{
    public static class DensityOptimizationChecks
    {
        static bool Near(double a, double b) => Math.Abs(a - b) < 1e-10;
        static bool Pair(DensityLevels levels, int e, int t) => levels.environment == e && levels.trail == t;
        static DensityObjectiveWeights Weights(double r, double p) =>
            new DensityOptimizationSettings { relevanceWeight = r, preferenceWeight = p }.Capture();

        public static void Run(Action<string, bool> check)
        {
            var weights = Weights(.30, .70);
            var rule = new DensityLevels(2, 4);
            var a = DensityOptimizer.Optimize(rule, 2, 4, weights);
            check("4C A neutral target", Scores(a, 2, 4, 1, 1, 1));
            check("4C B Environment-only target", Scores(DensityOptimizer.Optimize(rule, 3, 4, weights),
                3, 4, .96875, 1, .990625));
            check("4C C both categories", Scores(DensityOptimizer.Optimize(rule, 3.5, 3.2, weights),
                3, 3, .9375, .9909375, .97490625));
            check("4C D small deviation", Pair(DensityOptimizer.Optimize(new DensityLevels(3, 3), 3.2, 2.8, weights).Selected, 3, 3));
            check("4C E relevance only", Pair(DensityOptimizer.Optimize(rule, 5, 1, Weights(1, 0)).Selected, 2, 4));
            check("4C F preference only including nearest tie", Pair(DensityOptimizer.Optimize(rule, 2.5, 1.8, Weights(0, 1)).Selected, 2, 2));
            var g = DensityOptimizer.Optimize(rule, 3, 4, Weights(.5, .5));
            check("4C G exact utility tie", Pair(g.Selected, 2, 4) && g.TieBreak == "Higher contextual relevance" &&
                Near(g.Ranking[0].Utility, g.Ranking[1].Utility));
            var ranked = DensityOptimizer.Optimize(new DensityLevels(3, 3), 3, 3, weights).Ranking;
            check("4C equal relevance and utility rank by lower Environment then Trail",
                Pair(ranked[1].Levels, 2, 3) && Pair(ranked[2].Levels, 3, 2) &&
                Pair(ranked[3].Levels, 3, 4) && Pair(ranked[4].Levels, 4, 3));

            var cornerRule = new DensityLevels(3, 3);
            foreach (int e in new[] { 1, 5 })
            foreach (int t in new[] { 1, 5 })
                check($"4C H corner {e}/{t}", Scores(DensityOptimizer.Optimize(cornerRule, e, t, weights),
                    e == 1 ? 2 : 4, t == 1 ? 2 : 4, .9375, .9375, .9375));
            foreach (var invalid in new[] { Weights(-1, 1), Weights(double.NaN, 1), Weights(1, double.PositiveInfinity), Weights(0, 0) })
            {
                var result = DensityOptimizer.Optimize(rule, 3, 4, invalid);
                check("4C I invalid weights fall back", !invalid.Valid && Pair(result.Selected, 2, 4) &&
                    result.FallbackReason == "Invalid objective weights" && result.Ranking.Count == 0);
            }
            check("4C normalization including large finite weights", Near(Weights(3, 7).Relevance, .30) &&
                Near(Weights(3, 7).Preference, .70) && Near(Weights(double.MaxValue, double.MaxValue).Preference, .5));
            check("4C invalid target falls back", DensityOptimizer.Optimize(rule, double.NaN, 4, weights).FallbackReason == "Invalid personalized target");

            int evaluations = 0;
            bool exhaustive = true, agrees = true;
            var targets = new[] { 1d, 1.4, 1.5, 2.25, 2.5, 3d, 3.2, 3.5, 4.5, 5d };
            foreach (var w in new[] { weights, Weights(.5, .5), Weights(0, 1), Weights(1, 0) })
            for (int e = 1; e <= 5; e++)
            for (int t = 1; t <= 5; t++)
            foreach (double pe in targets)
            foreach (double pt in targets)
            {
                var result = DensityOptimizer.Optimize(new DensityLevels(e, t), pe, pt, w);
                evaluations++;
                exhaustive &= result.Ranking.Count == 25 &&
                    result.Ranking.Select(c => (c.Levels.environment, c.Levels.trail)).Distinct().Count() == 25 &&
                    result.Ranking.All(c => c.Levels.environment >= 1 && c.Levels.environment <= 5 &&
                        c.Levels.trail >= 1 && c.Levels.trail <= 5 && InRange(c.Relevance) && InRange(c.Preference) && InRange(c.Utility));
                agrees &= Pair(result.Selected, Nearest(w.Relevance * e + w.Preference * pe, e),
                    Nearest(w.Relevance * t + w.Preference * pt, t));
            }
            check($"4C exhaustive candidate uniqueness, ranges and bounds across {evaluations} cases", exhaustive);
            check($"4C independent weighted-mean agreement across {evaluations} cases", agrees);
            CheckController(check);
            CheckTrailAndSession(check);
        }

        static bool InRange(double x) => x >= 0 && x <= 1;
        static int Nearest(double mean, int rule)
        {
            int floor = (int)Math.Floor(mean), ceiling = (int)Math.Ceiling(mean);
            if (Near(mean - floor, ceiling - mean))
                return Math.Abs(floor - rule) <= Math.Abs(ceiling - rule) ? floor : ceiling;
            return mean - floor < ceiling - mean ? floor : ceiling;
        }

        static bool Scores(DensityOptimizationResult result, int e, int t, double r, double p, double u) =>
            Pair(result.Selected, e, t) && result.SelectedScore is DensityCandidate c &&
            Near(c.Relevance, r) && Near(c.Preference, p) && Near(c.Utility, u);

        static void CheckTrailAndSession(Action<string, bool> check)
        {
            var fixture = new GameObject("Temporary Trail-only optimization verification");
            fixture.SetActive(false);
            try
            {
                var d = fixture.AddComponent<InformationDensityController>();
                var log = fixture.AddComponent<HikingResearchLog>();
                d.log = log;
                log.density = d;
                log.loggingEnabled = false;
                fixture.SetActive(true);
                d.enabled = false;
                log.Begin();
                var calm = new AdaptiveContextSnapshot(TrailContext.NonJunction, PhysicalActivity.Moving, 3);
                var trail = DensityCategory.Trail;
                d.EvaluateContext(calm, 10);
                d.EvaluateContext(calm, 14);
                check("4C new runtime session begins with the unpersonalized pair", Pair(d.EffectiveRecommendation, 3, 3));
                d.ManualStep(trail, 1, 15, "wheel");
                d.ManualStep(trail, 1, 15.3f, "wheel");
                d.EvaluateContext(calm, 16);
                check("4C Trail-only correction stays independent and avoids evidence double weighting",
                    Pair(d.EffectiveRecommendation, 3, 4) && Near(d.OptimizationResult.TrailTarget, 4) &&
                    Near(d.PreferenceEstimateFor(trail).EvidenceStrength, .5));
                d.ManualStep(trail, -1, 17, "wheel");
                d.ManualStep(trail, -1, 17.3f, "wheel");
                d.EvaluateContext(calm, 18);
                check("4C explicit zero residual weakens the positive deviation",
                    log.LastCorrectionObservation.preferenceResidual == 0 &&
                    Near(d.OptimizationResult.TrailTarget, 3 + 2d/3) && Pair(d.EffectiveRecommendation, 3, 3));
                d.ManualStep(trail, -1, 19, "wheel");
                d.ManualStep(trail, -1, 19.3f, "wheel");
                d.EvaluateContext(calm, 20);
                check("4C opposing corrections cancel while evidence grows",
                    d.PreferenceEstimateFor(trail).StoredCount == 3 && Near(d.PreferenceEstimateFor(trail).EvidenceStrength, .75) &&
                    Scores(d.OptimizationResult, 3, 3, 1, 1, 1));
            }
            finally { UnityEngine.Object.Destroy(fixture); }
        }

        static void CheckController(Action<string, bool> check)
        {
            var fixture = new GameObject("Temporary density optimization verification");
            fixture.SetActive(false);
            try
            {
                var d = fixture.AddComponent<InformationDensityController>();
                var log = fixture.AddComponent<HikingResearchLog>();
                d.log = log;
                log.density = d;
                log.loggingEnabled = false;
                fixture.SetActive(true);
                d.enabled = false;
                log.Begin();
                var env = DensityCategory.Environment;
                var trail = DensityCategory.Trail;
                var rated = new AdaptiveContextSnapshot(TrailContext.Junction, PhysicalActivity.Moving, 3);
                d.EvaluateContext(rated, 10);
                d.EvaluateContext(rated, 14);
                var initial = d.OptimizationResult;
                check("4C empty session optimizes to the rule", Scores(initial, 2, 4, 1, 1, 1));
                d.optimization.relevanceWeight = 1;
                d.optimization.preferenceWeight = 0;
                d.EvaluateContext(rated, 14.5f);
                check("4C weights frozen and unchanged inputs reuse score table",
                    ReferenceEquals(initial, d.OptimizationResult) && Near(d.SessionObjectiveWeights.Preference, .70));
                d.ManualStep(env, 1, 15, "wheel");
                d.ManualStep(env, 1, 15.3f, "wheel");
                d.EvaluateContext(rated, 16);
                check("4C finalized Environment learning changes the effective recommendation while override holds",
                    Pair(d.EffectiveRecommendation, 3, 4) && Pair(d.Applied, 4, 4) &&
                    d.ManualSelectionFor(env, 16) == 4 && d.OverrideRemaining(trail, 16) == 0 &&
                    Near(d.OptimizationResult.EnvironmentTarget, 3));
                d.ManualStep(trail, -1, 17, "wheel");
                d.ManualStep(trail, -1, 17.3f, "wheel");
                d.EvaluateContext(rated, 18);
                check("4C both categories learn with independent override timers",
                    Pair(d.EffectiveRecommendation, 3, 3) && Pair(d.Applied, 4, 2) &&
                    d.OverrideRemaining(trail, 18) > d.OverrideRemaining(env, 18));
                var tired = new AdaptiveContextSnapshot(TrailContext.Junction, PhysicalActivity.Moving, 4);
                d.EvaluateContext(tired, 19);
                check("4C confirmed fatigue updates rule and generalized personalized targets",
                    Pair(d.OptimizationResult.Rule, 1, 4) && d.OptimizationResult.EnvironmentTarget > 1.9 &&
                    d.OptimizationResult.TrailTarget < 3.1 && Pair(d.Applied, 4, 2));
                var moving = new AdaptiveContextSnapshot(TrailContext.NonJunction, PhysicalActivity.Moving, 4);
                var before = d.OptimizationResult;
                d.EvaluateContext(moving, 20);
                check("4C pending detected context keeps cached optimization", ReferenceEquals(before, d.OptimizationResult));
                d.EvaluateContext(moving, 22.1f);
                check("4C stabilized context updates optimization", !ReferenceEquals(before, d.OptimizationResult) &&
                    Pair(d.OptimizationResult.Rule, 2, 3));
                d.EvaluateContext(moving, 64);
                check("4C override expiry applies the optimized pair for the latest context",
                    Pair(d.Applied, 2, 3) && Pair(d.EffectiveRecommendation, 2, 3));
                d.mode = HikingExperimentMode.Automatic;
                d.EvaluateContext(moving, 65);
                check("4C Automatic bypasses optimizer and preference evidence",
                    d.OptimizationResult == null && Pair(d.EffectiveRecommendation, 2, 3) &&
                    d.PreferenceEstimateFor(env).StoredCount == 0);
                d.mode = HikingExperimentMode.Adaptive;
                var unrated = new AdaptiveContextSnapshot(TrailContext.NonJunction, PhysicalActivity.Moving, null);
                d.EvaluateContext(unrated, 66);
                check("4C unset fatigue falls back", d.OptimizationResult.FallbackReason == "Fatigue unset" &&
                    Pair(d.EffectiveRecommendation, 3, 3));
                d.preferenceLearning.regularization = 0;
                d.EvaluateContext(moving, 67);
                check("4C invalid learning configuration falls back", d.OptimizationResult.FallbackReason == "Invalid learning configuration" &&
                    Pair(d.EffectiveRecommendation, 2, 3));
            }
            finally { UnityEngine.Object.Destroy(fixture); }
        }
    }
}

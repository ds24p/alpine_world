using System;
using AdaptiveAR.Exploration;
using AdaptiveAR.Spatial;
using UnityEngine;

namespace AdaptiveAR.SpatialValidation
{
    public static class PersonalizedApplicationChecks
    {
        static readonly DensityCategory Environment = DensityCategory.Environment;
        static readonly DensityCategory Trail = DensityCategory.Trail;
        static readonly AdaptiveContextSnapshot Rated = new AdaptiveContextSnapshot(TrailContext.Junction, PhysicalActivity.Moving, 3);
        static readonly AdaptiveContextSnapshot Tired = new AdaptiveContextSnapshot(TrailContext.Junction, PhysicalActivity.Moving, 4);

        static bool Pair(DensityLevels value, int environment, int trail) =>
            value.environment == environment && value.trail == trail;
        static bool Near(double a, double b) => Math.Abs(a - b) < 1e-6;

        public static void Run(Action<string, bool> check)
        {
            foreach (var mode in new[] { HikingExperimentMode.Automatic, HikingExperimentMode.Adaptive })
                InSession(mode, (d, log) => CheckMode(check, d, log, mode));
            InSession(HikingExperimentMode.Adaptive, (d, log) => CheckCooldown(check, d, log));
            InSession(HikingExperimentMode.Adaptive, (d, log) => CheckFeedback(check, d, log));
            InSession(HikingExperimentMode.Adaptive, (d, log) =>
            {
                d.EvaluateContext(Rated, 10);
                d.EvaluateContext(Rated, 14);
                d.ManualStep(Environment, -1, 15, "wheel");
                var stopped = new AdaptiveContextSnapshot(TrailContext.Junction, PhysicalActivity.StandingStill, 3);
                d.EvaluateContext(stopped, 16);
                d.EvaluateContext(stopped, 18.1f);
                check("4D unoverridden Trail adapts while Environment remains pinned",
                    d.Applied.environment == 1 && d.PendingRecommendationFor(Environment) == d.EffectiveRecommendation.environment &&
                    d.Applied.trail == 5 && d.OverrideRemaining(Environment, 18.1f) > 40);
            });
            InSession(HikingExperimentMode.Adaptive, (d, log) =>
            {
                d.EvaluateContext(Rated, 10);
                d.EvaluateContext(Rated, 14);
                check("4D I fresh session has no evidence, override or pending density",
                    Pair(d.Applied, 2, 4) && d.PreferenceEstimateFor(Environment).StoredCount == 0 &&
                    d.PreferenceEstimateFor(Trail).StoredCount == 0 && d.OverrideRemaining(Environment, 14) == 0 &&
                    d.OverrideRemaining(Trail, 14) == 0 && !d.PendingRecommendationFor(Environment).HasValue);
            });
        }

        static void CheckMode(Action<string, bool> check, InformationDensityController d, HikingResearchLog log, HikingExperimentMode mode)
        {
            bool adaptive = mode == HikingExperimentMode.Adaptive;
            d.EvaluateContext(Rated, 10);
            d.EvaluateContext(Rated, 14);
            check($"4D A {mode} cold start", Pair(d.Candidates, 2, 4) && Pair(d.Applied, 2, 4) &&
                Pair(d.EffectiveRecommendation, 2, 4) && d.PreferenceEstimateFor(Environment).StoredCount == 0);

            if (!adaptive)
            {
                check("4D Automatic rejects gaze, HUD and direct corrections",
                    !d.ProcessScroll(1, 15, Environment) && !d.ProcessScroll(-1, 15.3f, Trail, "hud-wheel") &&
                    !d.ManualStep(Environment, 1, 15.6f, "test") && Pair(d.Applied, 2, 4) &&
                    log.LastDensityInteraction == null && log.LastCorrectionObservation == null &&
                    !d.ManualSelectionFor(Environment, 16).HasValue && !d.ManualSelectionFor(Trail, 16).HasValue &&
                    d.OverrideRemaining(Environment, 16) == 0 && d.OverrideRemaining(Trail, 16) == 0 &&
                    d.PreferenceEstimateFor(Environment).StoredCount == 0 && d.OptimizationResult == null);
                d.EvaluateContext(Tired, 16);
                check("4D Automatic applies the rule after confirmed fatigue",
                    Pair(d.Candidates, 1, 4) && Pair(d.Applied, 1, 4) && Pair(d.EffectiveRecommendation, 1, 4));
                return;
            }

            d.ProcessScroll(1, 15, Environment);
            d.ProcessScroll(1, 15.3f, Environment);
            d.EvaluateContext(Rated, 16);
            var e = d.PreferenceEstimateFor(Environment);
            check($"4D B {mode} raw correction, grouping and renewal",
                log.LastCorrectionObservation.preferenceResidual == 2 && log.LastCorrectionObservation.correctionCount == 2 &&
                Pair(d.Applied, 4, 4) && Near(d.OverrideRemaining(Environment, 16), 44.3) &&
                !d.ManualSelectionFor(Trail, 16).HasValue && d.ManualSelectionFor(Environment, 16) == 4 &&
                Near(e.EstimatedResidual, adaptive ? 1 : 0) && Near(e.Target, adaptive ? 3 : 2) &&
                d.PendingRecommendationFor(Environment) == (adaptive ? 3 : 2));
            d.EvaluateContext(Rated, 60.2f);
            check($"4D B {mode} renewal keeps the selection active through the original expiry", d.Applied.environment == 4);
            d.EvaluateContext(Rated, 60.4f);
            check($"4D B {mode} expiry applies the correct source", Pair(d.Applied, adaptive ? 3 : 2, 4) &&
                !d.PendingRecommendationFor(Environment).HasValue && e.StoredCount == (adaptive ? 1 : 0));

            d.EvaluateContext(Tired, 61);
            e = d.PreferenceEstimateFor(Environment);
            check($"4D D {mode} fatigue generalizes and bypasses cooldown",
                d.Candidates.environment == 1 && d.Applied.environment == (adaptive ? 2 : 1) &&
                (!adaptive || (Near(e.Contributions[0].similarity, .925) &&
                    Near(e.Contributions[0].weight, .855625) && Near(e.EstimatedResidual, .9221960255978443) &&
                    Near(e.Target, 1.9221960255978443))));

            d.ManualStep(Environment, 1, 62, "wheel");
            d.ManualStep(Trail, -1, 63, "hud-wheel");
            d.ManualStep(Trail, -1, 63.3f, "hud-wheel");
            d.EvaluateContext(Tired, 64);
            check($"4D C {mode} Trail-only correction stays independent",
                log.LastCorrectionObservation.densityCategory == "Trail" && log.LastCorrectionObservation.preferenceResidual == -2 &&
                d.PreferenceEstimateFor(Environment).StoredCount == (adaptive ? 2 : 0) &&
                Near(d.PreferenceEstimateFor(Trail).EstimatedResidual, adaptive ? -1 : 0) &&
                d.EffectiveRecommendation.trail == (adaptive ? 3 : 4));
            var stationary = new AdaptiveContextSnapshot(TrailContext.NonJunction, PhysicalActivity.StandingStill, 5);
            d.EvaluateContext(stationary, 66);
            d.EvaluateContext(stationary, 68.1f);
            var latest = d.EffectiveRecommendation;
            check($"4D E {mode} context changes retain both manual selections",
                d.StabilizedContext.Equals(stationary) && d.ManualSelectionFor(Environment, 68.1f).HasValue &&
                d.ManualSelectionFor(Trail, 68.1f) == 2 && d.Applied.trail == 2 && d.Applied.environment == (adaptive ? 3 : 2) && latest.environment == 2);
            d.EvaluateContext(stationary, 107.1f);
            check($"4D H {mode} Environment expires independently to the latest recommendation",
                d.Applied.environment == latest.environment && d.Applied.trail == 2 && d.OverrideRemaining(Trail, 107.1f) > 0);
            d.EvaluateContext(stationary, 108.4f);
            check($"4D H {mode} Trail expires to the latest recommendation",
                Pair(d.Applied, latest.environment, latest.trail) && !d.PendingRecommendationFor(Trail).HasValue);
        }

        static void CheckCooldown(Action<string, bool> check, InformationDensityController d, HikingResearchLog log)
        {
            d.EvaluateContext(Rated, 10);
            d.EvaluateContext(Rated, 14);
            d.EvaluateContext(Tired, 15);
            d.manualOverrideSeconds = .3f;
            d.ManualStep(Environment, 1, 15.1f, "wheel");
            d.ManualStep(Environment, 1, 15.2f, "wheel");
            d.EvaluateContext(Tired, 15.9f);
            check("4D preference update respects an existing automatic cooldown", d.Applied.environment == 3 &&
                d.EffectiveRecommendation.environment == 2 && d.PendingRecommendationFor(Environment) == 2 &&
                d.CooldownRemaining(Environment, 15.9f) > 0);

            int transitions = 0;
            d.CategoryChanged += (category, _, __) => { if (category == Environment) transitions++; };
            var stationary = new AdaptiveContextSnapshot(TrailContext.NonJunction, PhysicalActivity.StandingStill, 4);
            d.EvaluateContext(stationary, 15.95f);
            d.EvaluateContext(stationary, 17.97f);
            check("4D latest compatible recommendation replaces stale pending values", d.EffectiveRecommendation.environment == 3 &&
                !d.PendingRecommendationFor(Environment).HasValue);
            d.EvaluateContext(stationary, 18.1f);
            check("4D no redundant applied transitions or automatic feedback",
                transitions == 0 && d.PreferenceEstimateFor(Environment).StoredCount == 1 && d.Applied.environment == 3);
        }

        static void CheckFeedback(Action<string, bool> check, InformationDensityController d, HikingResearchLog log)
        {
            var calm = new AdaptiveContextSnapshot(TrailContext.NonJunction, PhysicalActivity.Moving, 3);
            d.EvaluateContext(calm, 10);
            d.EvaluateContext(calm, 14);
            d.ManualStep(Environment, 1, 15, "wheel");
            d.ManualStep(Environment, 1, 15.3f, "wheel");
            d.EvaluateContext(calm, 16);
            d.ManualStep(Environment, -1, 17, "wheel");
            d.ManualStep(Environment, -1, 17.3f, "wheel");
            d.EvaluateContext(calm, 18);
            check("4D F explicit zero residual changes estimation", log.LastCorrectionObservation.preferenceResidual == 0 &&
                d.PreferenceEstimateFor(Environment).StoredCount == 2 && Near(d.PreferenceEstimateFor(Environment).EstimatedResidual, 2d/3));
            d.ManualStep(Environment, -1, 19, "wheel");
            d.ManualStep(Environment, -1, 19.3f, "wheel");
            d.EvaluateContext(calm, 20);
            check("4D G conflicting residuals cancel without reducing evidence", d.PreferenceEstimateFor(Environment).StoredCount == 3 &&
                Near(d.PreferenceEstimateFor(Environment).EstimatedResidual, 0) && Near(d.PreferenceEstimateFor(Environment).EvidenceStrength, .75));
            d.preferenceLearning.regularization = 0;
            d.EvaluateContext(calm, 21);
            check("4D invalid learning fallback preserves the active override", d.ApplicationFallback == "Invalid learning configuration" &&
                d.PendingRecommendationFor(Environment) == 3 && d.Applied.environment == 1 && d.OverrideRemaining(Environment, 21) > 0);
        }

        static void InSession(HikingExperimentMode mode, Action<InformationDensityController, HikingResearchLog> test)
        {
            var fixture = new GameObject("Temporary personalized application verification");
            fixture.SetActive(false);
            try
            {
                var density = fixture.AddComponent<InformationDensityController>();
                var log = fixture.AddComponent<HikingResearchLog>();
                density.mode = mode;
                density.log = log;
                log.density = density;
                log.loggingEnabled = false;
                fixture.SetActive(true);
                density.enabled = false;
                log.Begin();
                test(density, log);
            }
            finally { UnityEngine.Object.Destroy(fixture); }
        }
    }
}

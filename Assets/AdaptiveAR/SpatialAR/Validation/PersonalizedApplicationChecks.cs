using System;
using AdaptiveAR.Exploration;
using AdaptiveAR.Spatial;
using UnityEngine;

namespace AdaptiveAR.SpatialValidation
{
    public static class PersonalizedApplicationChecks
    {
        static readonly AdaptiveContextSnapshot Moving =
            new AdaptiveContextSnapshot(TrailContext.NonJunction, PhysicalActivity.Moving, 2);
        static readonly AdaptiveContextSnapshot Standing =
            new AdaptiveContextSnapshot(TrailContext.NonJunction, PhysicalActivity.StandingStill, 2);
        static readonly DensityCategory Environment = DensityCategory.Environment;
        static readonly DensityCategory Trail = DensityCategory.Trail;

        public static void Run(Action<string, bool> check)
        {
            WithSession(HikingExperimentMode.Adaptive, (density, log) => CheckAdaptive(check, density, log));
            WithSession(HikingExperimentMode.Adaptive, (density, log) => CheckContextScopedOverride(check, density, log));
            WithSession(HikingExperimentMode.Adaptive, (density, log) =>
                check("A fresh session clears preference, override, recommendation state, and applied level",
                    density.AppliedDensity == 2 && density.OverrideRemaining(59) == 0 &&
                    density.PreferenceEstimateFor(Trail).StoredCount == 0 && density.OptimizationResult == null));
            WithSession(HikingExperimentMode.Automatic, (density, log) =>
            {
                density.EvaluateContext(Standing, 10);
                density.EvaluateContext(Moving, 14);
                density.EvaluateContext(Moving, 15);
                check("Automatic follows the stabilized scalar rule", density.AppliedDensity == 3);
                check("Automatic ignores wheel and direct correction and has no learner or optimizer",
                    !density.ProcessScroll(1, 16, Environment) && !density.ManualStep(Trail, 1, 16, "wheel") &&
                    density.PreferenceEstimateFor(Trail).StoredCount == 0 && density.OptimizationResult == null &&
                    log.LastDensityInteraction == null);
            });
        }

        static void CheckAdaptive(Action<string, bool> check, InformationDensityController density, HikingResearchLog log)
        {
            density.EvaluateContext(Moving, 10);
            density.EvaluateContext(Moving, 11);
            check("A single burst applies only one shared step",
                density.ProcessScroll(1, 12, Environment) && !density.ProcessScroll(1, 12.1f, Trail) &&
                density.AppliedDensity == 4 && density.LevelFor(Environment) == density.LevelFor(Trail));
            check("A new burst through the other target changes the shared level",
                density.ProcessScroll(1, 12.4f, Trail) && density.AppliedDensity == 5);
            density.EvaluateContext(Moving, 13.1f);
            var observation = log.LastCorrectionObservation;
            check("Compatible gestures form one residual observation",
                observation != null && observation.correctionCount == 2 && observation.previousDensity == 3 &&
                observation.newDensity == 5 && observation.preferenceResidual == 2 &&
                density.PreferenceEstimateFor(Trail).StoredCount == 1);
            check("Finalization uses event time for the shared override and stores both timestamps",
                observation != null && DateTimeOffset.TryParse(observation.gestureTimestamp, out var gesture) &&
                DateTimeOffset.TryParse(observation.finalizedTimestamp, out var finalized) &&
                finalized >= gesture && observation.timestamp == observation.finalizedTimestamp &&
                Math.Abs(observation.manualOverrideRemainingSeconds - 44.3f) < .001f);
            check("Residual and optimizer use one stream and return five candidates",
                density.PreferenceEstimateFor(Trail).EstimatedResidual == 1 &&
                density.OptimizationResult.Ranking.Count == 5 && density.RecommendedDensity == 4);
            density.EvaluateContext(Standing, 14);
            density.EvaluateContext(Standing, 16.1f);
            check("Stable context changes its Q while one override holds both presentation mappings",
                density.RuleDensity == 4 && density.AppliedDensity == 5 && density.PendingRecommendation == 4 &&
                density.BudgetFor(Environment) == 5 && density.BudgetFor(Trail) == 4);
            density.EvaluateContext(Standing, 58);
            check("Expiry applies Q and records evidence without personalized attribution",
                density.AppliedDensity == 4 && density.OverrideRemaining(58) == 0 && !density.PendingRecommendation.HasValue &&
                density.AppliedSource == "evidence_aligned_with_rule");
        }

        static void CheckContextScopedOverride(Action<string, bool> check, InformationDensityController density,
            HikingResearchLog log)
        {
            check("Context-scoped override is opt-in and the baseline timer remains 45 seconds",
                !density.expireManualOverrideOnContextChange && density.manualOverrideSeconds == 45);
            density.expireManualOverrideOnContextChange = true;
            density.manualOverrideSeconds = 12;
            density.EvaluateContext(Standing, 10);
            density.ManualStep(Environment, 1, 10.5f, "wheel");
            density.EvaluateContext(Moving, 10.8f);
            density.EvaluateContext(Standing, 10.9f);
            check("A raw activity fluctuation leaves the override and applied level intact",
                density.OverrideRemaining(10.9f) > 11 && density.AppliedDensity == 5 &&
                density.OverrideExpirationReason == null);
            check("The correction closed with its original stabilized context and rule",
                log.LastCorrectionObservation?.stabilizedPhysicalActivity == nameof(PhysicalActivity.StandingStill) &&
                log.LastCorrectionObservation.preferenceResidual == 1);

            density.EvaluateContext(Moving, 11.9f);
            density.EvaluateContext(Moving, 12.5f);
            check("A stabilized change expires the scoped override while cooldown still gates application",
                density.OverrideRemaining(12.5f) == 0 && density.AppliedDensity == 5 &&
                density.PendingRecommendation == 3 && density.OverrideExpirationReason == "Stabilized context changed");
            density.EvaluateContext(Moving, 13.1f);
            check("The first eligible decision applies the new context's recommendation",
                density.AppliedDensity == 3 && !density.PendingRecommendation.HasValue);

            density.ManualStep(Trail, 1, 14f, "wheel");
            density.EvaluateContext(new AdaptiveContextSnapshot(TrailContext.NonJunction, PhysicalActivity.Moving, 4), 14.2f);
            check("A confirmed fatigue change expires the previous context's override",
                density.OverrideRemaining(14.2f) == 0 && density.RuleDensity == 2 &&
                density.OverrideExpirationReason == "Stabilized context changed");
        }

        static void WithSession(HikingExperimentMode mode, Action<InformationDensityController, HikingResearchLog> test)
        {
            var fixture = new GameObject("Unified density application verification");
            fixture.SetActive(false);
            try
            {
                var density = fixture.AddComponent<InformationDensityController>();
                var log = fixture.AddComponent<HikingResearchLog>();
                log.loggingEnabled = false;
                density.log = log;
                log.density = density;
                density.mode = mode;
                fixture.SetActive(true);
                density.enabled = false;
                log.Begin();
                test(density, log);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fixture);
            }
        }
    }
}

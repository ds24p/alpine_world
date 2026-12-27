using System;
using AdaptiveAR.Exploration;
using AdaptiveAR.Spatial;
using UnityEngine;

namespace AdaptiveAR.SpatialValidation
{
    public static class PreferenceLearningChecks
    {
        static readonly AdaptiveContextSnapshot Rated = new AdaptiveContextSnapshot(TrailContext.Junction, PhysicalActivity.Moving, 3);
        const string Session = "preference-check";

        static bool Near(double a, double b) => Math.Abs(a - b) < .000001;
        static AdaptiveContextSnapshot Context(TrailContext junction, PhysicalActivity activity, int? fatigue) =>
            new AdaptiveContextSnapshot(junction, activity, fatigue);

        public static void Run(Action<string, bool> check)
        {
            var settings = new PreferenceLearningSettings();
            check("4AB default settings normalize", settings.TryNormalize(out var p) &&
                Near(p.trail, .4) && Near(p.activity, .3) && Near(p.fatigue, .3) && p.exponent == 2 && p.regularization == 1);
            ExampleSimilarity(check, p, Rated, Rated, 1);
            ExampleSimilarity(check, p, Rated, Context(TrailContext.Junction, PhysicalActivity.Moving, 4), .925);
            ExampleSimilarity(check, p, Rated, Context(TrailContext.Junction, PhysicalActivity.Moving, 5), .85);
            ExampleSimilarity(check, p, Rated, Context(TrailContext.Junction, PhysicalActivity.StandingStill, 3), .7);
            ExampleSimilarity(check, p, Rated, Context(TrailContext.NonJunction, PhysicalActivity.Moving, 3), .6);
            ExampleSimilarity(check, p, Rated, Context(TrailContext.NonJunction, PhysicalActivity.StandingStill, 3), .3);
            ExampleSimilarity(check, p, Context(TrailContext.Junction, PhysicalActivity.Moving, 1),
                Context(TrailContext.NonJunction, PhysicalActivity.StandingStill, 5), 0);

            var contexts = new AdaptiveContextSnapshot[20];
            for (int i = 0; i < contexts.Length; i++)
                contexts[i] = Context(i < 10 ? TrailContext.Junction : TrailContext.NonJunction,
                    i % 10 < 5 ? PhysicalActivity.Moving : PhysicalActivity.StandingStill, i % 5 + 1);
            bool pairwise = true;
            foreach (var a in contexts)
            foreach (var b in contexts)
            {
                bool forward = p.TrySimilarity(a, b, out double ab);
                bool reverse = p.TrySimilarity(b, a, out double ba);
                pairwise &= forward && reverse && ab >= 0 && ab <= 1 && Near(ab, ba) &&
                    (a.Equals(b) ? ab == 1 : ab < 1);
            }
            check("4AB all 400 rated pairs symmetric, bounded and identity-preserving", pairwise);
            var unset = Context(TrailContext.Junction, PhysicalActivity.Moving, null);
            check("4AB unrated context has no similarity", !p.TrySimilarity(unset, Rated, out _));
            check("4AB custom weights normalize", new PreferenceLearningSettings { trailContextWeight = 8, activityWeight = 3, fatigueWeight = 1 }
                .TryNormalize(out var custom) && Near(custom.trail, 8d/12) && Near(custom.activity, .25) && Near(custom.fatigue, 1d/12));
            check("4AB invalid settings rejected",
                !new PreferenceLearningSettings { activityWeight = -1 }.TryNormalize(out _) &&
                !new PreferenceLearningSettings { fatigueWeight = float.NaN }.TryNormalize(out _) &&
                !new PreferenceLearningSettings { trailContextWeight = float.PositiveInfinity }.TryNormalize(out _) &&
                !new PreferenceLearningSettings { trailContextWeight = 0, activityWeight = 0, fatigueWeight = 0 }.TryNormalize(out _) &&
                !new PreferenceLearningSettings { similarityExponent = 0 }.TryNormalize(out _) &&
                !new PreferenceLearningSettings { regularization = float.NaN }.TryNormalize(out _) &&
                !new PreferenceLearningSettings { regularization = -1 }.TryNormalize(out _));

            var memory = new PreferenceMemory();
            memory.SetSession(Session);
            var mode = HikingExperimentMode.Adaptive;
            var empty = ContextWeightedResidual.Estimate(Rated, 2, memory.For(DensityCategory.Environment), p);
            check("4AB A no observations", empty.EstimatedResidual == 0 && empty.Target == 2 && empty.EvidenceStrength == 0);
            var plus = Observation("plus", DensityCategory.Environment, 2, 4);
            check("4AB Automatic cannot write even with an Adaptive event", memory.TryRemember(plus, HikingExperimentMode.Automatic) != null && memory.Count == 0);
            var automatic = Observation("auto", DensityCategory.Environment, 2, 4); automatic.mode = "Automatic";
            check("4AB Automatic-origin corrections never enter memory", memory.TryRemember(automatic, mode) != null && memory.Count == 0);
            check("4AB eligible Adaptive correction stored", memory.TryRemember(plus, mode) == null && memory.Count == 1);
            check("4AB duplicate finalized ID rejected", memory.TryRemember(plus, mode) == "Duplicate observation" && memory.Count == 1);
            var one = ContextWeightedResidual.Estimate(Rated, 2, memory.For(DensityCategory.Environment), p);
            check("4AB B one matching correction", Near(one.EstimatedResidual, 1) && Near(one.Target, 3) &&
                Near(one.EvidenceStrength, .5) && one.ContributingCount == 1 && Near(one.Contributions[0].weight, 1));
            var nearby = Context(TrailContext.Junction, PhysicalActivity.Moving, 4);
            var generalization = ContextWeightedResidual.Estimate(nearby, 1, memory.For(DensityCategory.Environment), p);
            check("4AB D generalization uses the current rule", Near(generalization.Contributions[0].weight, .855625) &&
                Near(generalization.EstimatedResidual, 2 * .855625 / 1.855625) && Near(generalization.Target, 1 + generalization.EstimatedResidual));
            var unweighted = new PreferenceLearningSettings { similarityExponent = 1, regularization = 2 };
            unweighted.TryNormalize(out var altered);
            var changed = ContextWeightedResidual.Estimate(nearby, 1, memory.For(DensityCategory.Environment), altered);
            check("4AB configurable exponent and regularization", Near(changed.Contributions[0].weight, .925) &&
                Near(changed.EstimatedResidual, 2 * .925 / 2.925));
            var unrated = ContextWeightedResidual.Estimate(unset, 2, memory.For(DensityCategory.Environment), p);
            check("4AB unset fatigue stays neutral despite saved evidence", unrated.StoredCount == 1 && unrated.Target == 2 && unrated.EvidenceStrength == 0);
            var otherCategory = ContextWeightedResidual.Estimate(Rated, 4, memory.For(DensityCategory.Trail), p);
            check("4AB F category independence", otherCategory.StoredCount == 0 && otherCategory.Target == 4);
            memory.TryRemember(Observation("p2", DensityCategory.Environment, 2, 4), mode);
            memory.TryRemember(Observation("p3", DensityCategory.Environment, 2, 4), mode);
            var three = ContextWeightedResidual.Estimate(Rated, 2, memory.For(DensityCategory.Environment), p);
            check("4AB C three matching corrections", Near(three.EffectiveWeight, 3) && Near(three.EstimatedResidual, 1.5) &&
                Near(three.Target, 3.5) && Near(three.EvidenceStrength, .75));
            var high = ContextWeightedResidual.Estimate(Rated, 5, memory.For(DensityCategory.Environment), p);
            check("4AB H upper clamp", high.UnclampedTarget > 5 && high.Target == 5);

            memory.SetSession("other");
            check("4AB different session drops all observations and rejects replay", memory.Count == 0 &&
                memory.TryRemember(plus, mode) == "Different or inactive session");
            memory.SetSession(Session);
            var negative = Observation("negative", DensityCategory.Environment, 4, 2);
            memory.TryRemember(negative, mode);
            var low = ContextWeightedResidual.Estimate(Rated, 1, memory.For(DensityCategory.Environment), p);
            check("4AB H lower clamp with negative estimate", low.UnclampedTarget < 1 && low.Target == 1 && low.EstimatedResidual == -1);
            memory.TryRemember(plus, mode);
            var conflict = ContextWeightedResidual.Estimate(Rated, 3, memory.For(DensityCategory.Environment), p);
            check("4AB E conflict leaves neutral target despite evidence", conflict.EstimatedResidual == 0 &&
                conflict.Target == 3 && Near(conflict.EvidenceStrength, 2d/3));
            var zero = Observation("zero", DensityCategory.Environment, 2, 2);
            check("4AB G zero residual accepted", memory.TryRemember(zero, mode) == null);
            var zeroExample = new PreferenceMemory();
            zeroExample.SetSession(Session);
            zeroExample.TryRemember(plus, mode);
            zeroExample.TryRemember(zero, mode);
            var shrunk = ContextWeightedResidual.Estimate(Rated, 2, zeroExample.For(DensityCategory.Environment), p);
            check("4AB zero residual changes subsequent estimation", Near(shrunk.EstimatedResidual, 2d/3) && Near(shrunk.EvidenceStrength, 2d/3));
            var withZero = ContextWeightedResidual.Estimate(Rated, 3, memory.For(DensityCategory.Environment), p);
            check("4AB zero observations contribute weight", withZero.StoredCount == 3 && withZero.ContributingCount == 3 &&
                withZero.EstimatedResidual == 0 && Near(withZero.EvidenceStrength, .75));
            var distant = Observation("distant", DensityCategory.Trail, 2, 4);
            distant.fatigue = 5; distant.stabilizedTrailContext = "NonJunction"; distant.stabilizedPhysicalActivity = "StandingStill";
            memory.TryRemember(distant, mode);
            var noContribution = ContextWeightedResidual.Estimate(Context(TrailContext.Junction, PhysicalActivity.Moving, 1),
                2, memory.For(DensityCategory.Trail), p);
            check("4AB zero similarity contributes exactly zero", noContribution.StoredCount == 1 &&
                noContribution.ContributingCount == 0 && noContribution.EffectiveWeight == 0 && noContribution.Target == 2);
            var rejected = Observation("rejected", DensityCategory.Trail, 4, 2); rejected.accepted = false;
            var raw = Observation("raw", DensityCategory.Trail, 4, 2); raw.eventType = "MANUAL_DENSITY_CORRECTION";
            var unstable = Observation("unstable", DensityCategory.Trail, 4, 2); unstable.adaptationContextStable = false;
            var noFatigue = Observation("unset", DensityCategory.Trail, 4, 2); noFatigue.hasPerceivedFatigue = false;
            var developer = Observation("developer", DensityCategory.Trail, 4, 2); developer.developerTriggered = true;
            check("4AB rejected, raw, unstable, unrated and development events excluded",
                memory.TryRemember(rejected, mode) != null && memory.TryRemember(raw, mode) != null &&
                memory.TryRemember(unstable, mode) == "Correction context was unstable" &&
                memory.TryRemember(noFatigue, mode) == "Fatigue was unset or invalid" &&
                memory.TryRemember(developer, mode) == "Development correction" && memory.Count == 4);
            CheckController(check);
        }

        static void ExampleSimilarity(Action<string, bool> check, PreferenceParameters p,
            AdaptiveContextSnapshot a, AdaptiveContextSnapshot b, double expected) =>
            check($"4AB specified similarity {expected:F3}", p.TrySimilarity(a, b, out double actual) && Near(actual, expected));

        static HikingResearchEvent Observation(string id, DensityCategory category, int recommendation, int selected) =>
            new HikingResearchEvent
            {
                sessionId = Session, timestamp = "2026-01-01T00:00:00Z", observationId = id,
                eventType = "FINALIZED_DENSITY_CORRECTION", correctionCount = 1, accepted = true, mode = "Adaptive",
                densityCategory = category.ToString(), stabilizedTrailContext = "Junction", stabilizedPhysicalActivity = "Moving",
                adaptationContextStable = true, hasPerceivedFatigue = true, fatigue = 3,
                policyVersion = HikingDensityPolicy.Version, policyConfiguration = "initial",
                ruleRecommendation = new DensityRecommendation(recommendation, 0, 0, 0), newDensity = selected,
                preferenceResidual = selected - recommendation
            };

        static void CheckController(Action<string, bool> check)
        {
            var fixture = new GameObject("Temporary preference verification");
            fixture.SetActive(false);
            try
            {
                var density = fixture.AddComponent<InformationDensityController>();
                var log = fixture.AddComponent<HikingResearchLog>();
                density.log = log;
                log.density = density;
                log.loggingEnabled = false;
                fixture.SetActive(true);
                density.enabled = false;
                log.Begin();
                var env = DensityCategory.Environment;
                var trail = DensityCategory.Trail;
                density.EvaluateContext(Rated, 10);
                density.EvaluateContext(Rated, 14);
                density.ManualStep(env, 1, 15, "wheel");
                density.ManualStep(env, 1, 15.3f, "wheel");
                check("4AB individual successful steps do not train", density.PreferenceEstimateFor(env).StoredCount == 0);
                density.EvaluateContext(Rated, 16);
                var estimate = density.PreferenceEstimateFor(env);
                check("4AB grouped correction trains once and leaves independent override", estimate.StoredCount == 1 &&
                    log.LastCorrectionObservation.correctionCount == 2 && Near(estimate.Target, 3) &&
                    density.Applied.environment == 4 && density.PreferenceEstimateFor(trail).StoredCount == 0 &&
                    density.OverrideRemaining(trail, 16) == 0 && density.OverrideRemaining(env, 16) > 40);
                density.EvaluateContext(Rated, 16.1f);
                check("4AB unchanged inputs reuse the estimate", ReferenceEquals(estimate, density.PreferenceEstimateFor(env)));

                density.ManualStep(env, -1, 16.2f, "wheel");
                var next = Context(TrailContext.Junction, PhysicalActivity.Moving, 4);
                density.EvaluateContext(next, 16.3f);
                var changed = density.PreferenceEstimateFor(env);
                check("4AB changed context finalizes against the original fatigue", log.LastCorrectionObservation.fatigue == 3 &&
                    changed.StoredCount == 2 && changed.Recommendation == 1 && Near(changed.Contributions[1].similarity, .925) &&
                    density.Applied.environment == 3);
                density.EvaluateContext(next, 62);
                check("4AB override expiry applies the learned discrete recommendation", density.Applied.environment == 2 &&
                    density.EffectiveRecommendation.environment == 2 && density.Candidates.environment == 1 &&
                    density.PreferenceEstimateFor(env).Target > 1);

                density.mode = HikingExperimentMode.Automatic;
                density.EvaluateContext(next, 63);
                density.ManualStep(env, 1, 64, "wheel");
                density.EvaluateContext(next, 65);
                check("4AB Automatic returns to the rule recommendation and hides Adaptive evidence during override",
                    density.PreferenceEstimateFor(env).Target == 1 && density.PreferenceEstimateFor(env).StoredCount == 0 &&
                    density.EffectiveRecommendation.environment == 1 && density.Applied.environment == 3 &&
                    density.PendingRecommendationFor(env) == 1);
                density.mode = HikingExperimentMode.Adaptive;
                density.EvaluateContext(next, 66);
                check("4AB returning to Adaptive preserves only prior Adaptive evidence", density.PreferenceEstimateFor(env).StoredCount == 2);
                var nextSession = new GameObject("Temporary new preference session");
                nextSession.SetActive(false);
                try
                {
                    var nextDensity = nextSession.AddComponent<InformationDensityController>();
                    var nextLog = nextSession.AddComponent<HikingResearchLog>();
                    nextDensity.log = nextLog;
                    nextLog.density = nextDensity;
                    nextLog.loggingEnabled = false;
                    nextSession.SetActive(true);
                    nextDensity.enabled = false;
                    nextLog.Begin();
                    nextDensity.EvaluateContext(next, 67);
                    nextDensity.EvaluateContext(next, 68);
                    check("4AB fresh log session starts with empty estimates and memory", nextLog.SessionId != log.SessionId &&
                        nextDensity.PreferenceEstimateFor(env).StoredCount == 0 && nextDensity.PreferenceEstimateFor(env).Target == 1);
                }
                finally { UnityEngine.Object.Destroy(nextSession); }
            }
            finally { UnityEngine.Object.Destroy(fixture); }
        }
    }
}

using System;
using UnityEngine;

namespace AdaptiveAR.Spatial
{
    internal readonly struct DensityApplicationSnapshot
    {
        internal readonly int Applied, Effective;
        internal readonly string AppliedSource, AppliedReason, AppliedTrigger, AutomaticSource, DecisionReason;
        internal readonly float? AppliedAt;
        internal readonly int? Manual, Pending;
        internal readonly float OverrideRemaining, OverrideDuration, CooldownRemaining, CooldownDuration;

        internal DensityApplicationSnapshot(int applied, int effective, string appliedSource, string appliedReason,
            string appliedTrigger, float? appliedAt, string automaticSource, string decisionReason, int? manual,
            float overrideRemaining, float overrideDuration, float cooldownRemaining, float cooldownDuration, int? pending)
        {
            Applied = applied;
            Effective = effective;
            AppliedSource = appliedSource;
            AppliedReason = appliedReason;
            AppliedTrigger = appliedTrigger;
            AppliedAt = appliedAt;
            AutomaticSource = automaticSource;
            DecisionReason = decisionReason;
            Manual = manual;
            Pending = pending;
            OverrideRemaining = overrideRemaining;
            OverrideDuration = overrideDuration;
            CooldownRemaining = cooldownRemaining;
            CooldownDuration = cooldownDuration;
        }
    }

    internal readonly struct DensityHistoryEntry
    {
        internal readonly long Id;
        internal readonly float Elapsed;
        internal readonly string Kind, Reason, ObservationId;
        internal readonly DensityCategory? Category;
        internal readonly AdaptiveContextSnapshot Context;
        internal readonly int? Previous, Next;
        internal readonly DensityLevels? Pair;

        internal DensityHistoryEntry(long id, float elapsed, string kind, string reason, string observationId,
            DensityCategory? category, AdaptiveContextSnapshot context, int? previous, int? next, DensityLevels? pair)
        {
            Id = id;
            Elapsed = elapsed;
            Kind = kind;
            Reason = reason;
            ObservationId = observationId;
            Category = category;
            Context = context;
            Previous = previous;
            Next = next;
            Pair = pair;
        }
    }

    // One session-local ring of compact values. Entries never retain research payloads or presented annotations.
    internal sealed class DensityDecisionHistory
    {
        internal const int Capacity = 100;
        readonly DensityHistoryEntry[] entries = new DensityHistoryEntry[Capacity];
        readonly DecisionState environment = new DecisionState();
        readonly DecisionState trail = new DecisionState();
        int start;
        AdaptiveContextSnapshot? lastContext;
        DensityOptimizationResult lastOptimization;

        internal string SessionId { get; private set; }
        internal int Count { get; private set; }
        internal long Revision { get; private set; }
        internal DensityHistoryEntry? LatestAppliedChange { get; private set; }
        internal DensityHistoryEntry At(int index) => entries[(start + index) % Capacity];

        internal void Reset(string sessionId)
        {
            if (SessionId == sessionId) return;
            SessionId = sessionId;
            Array.Clear(entries, 0, entries.Length);
            start = Count = 0;
            lastContext = null;
            lastOptimization = null;
            LatestAppliedChange = null;
            environment.Reset();
            trail.Reset();
            Revision++;
        }

        internal void Add(float elapsed, string kind, AdaptiveContextSnapshot context,
            DensityCategory? category = null, string reason = null, int? previous = null, int? next = null,
            string observationId = null, DensityLevels? pair = null)
        {
            if (SessionId == null) return;
            int index = (start + Count) % Capacity;
            entries[index] = new DensityHistoryEntry(++Revision, elapsed, kind, reason, observationId, category,
                context, previous, next, pair);
            if ((kind == "Density applied" || kind == "Manual correction") &&
                category.HasValue && previous.HasValue && next.HasValue && previous != next)
                LatestAppliedChange = entries[index];
            if (Count == Capacity) start = (start + 1) % Capacity;
            else Count++;
        }

        internal void ObserveContext(float elapsed, AdaptiveContextSnapshot context)
        {
            if (!lastContext.HasValue || !lastContext.Value.Equals(context))
            {
                Add(elapsed, "Stabilized context", context);
                lastContext = context;
            }
        }

        internal void ObserveRule(float elapsed, AdaptiveContextSnapshot context, DensityCategory category, int rule)
        {
            var state = State(category);
            if (state.Rule != rule)
                Add(elapsed, "Rule recommendation", context, category, previous: state.Rule, next: rule);
            state.Rule = rule;
        }

        internal void ObserveDecision(float elapsed, AdaptiveContextSnapshot context, HikingResearchEvent decision, bool expired)
        {
            var category = decision.densityCategory == nameof(DensityCategory.Environment)
                ? DensityCategory.Environment : DensityCategory.Trail;
            var state = State(category);

            if (expired)
                Add(elapsed, "Override expired", context, category, reason: decision.reason);
            if (decision.accepted)
            {
                Add(elapsed, "Density applied", context, category,
                    decision.densityDecisionTrigger == "override_expiration" ? "Latest recommendation after override" :
                    decision.densityDecisionTrigger == "confirmed_fatigue" ? "Confirmed fatigue update" :
                    decision.densityDecisionSource == "personalized_automatic" ? "Personalized optimization" : "Rule-based policy",
                    decision.previousDensity, decision.newDensity, decision.associatedObservationId);
            }
            else if ((decision.reason == "Manual override" || decision.reason == "Automatic cooldown") &&
                (state.Reason != decision.reason || state.Effective != decision.effectiveDensity))
                Add(elapsed, "Application deferred", context, category, decision.reason,
                    decision.newDensity, decision.effectiveDensity, decision.associatedObservationId);

            state.Reason = decision.reason;
            state.Effective = decision.effectiveDensity;
        }

        internal void ObserveEstimate(float elapsed, DensityCategory category, PreferenceEstimate estimate)
        {
            var state = State(category);
            if (estimate.StoredCount != 0 && estimate.Parameters.HasValue &&
                PreferenceParameters.Rated(estimate.Context.PerceivedFatigue) && state.PersonalizedTarget != estimate.Target)
                Add(elapsed, "Personalized target", estimate.Context, category, $"Continuous T {estimate.Target:0.####}");
            state.PersonalizedTarget = estimate.Target;
        }

        internal void ObserveOptimization(float elapsed, DensityOptimizationDiagnostics diagnostics)
        {
            var result = diagnostics.Result;
            if (ReferenceEquals(lastOptimization, result)) return;
            lastOptimization = result;
            if (result.FallbackReason != null)
                Add(elapsed, "Rule fallback", diagnostics.Context, reason: result.FallbackReason, pair: result.Rule);
            else
                Add(elapsed, "Optimized recommendation", diagnostics.Context,
                    reason: result.TieBreak ?? "Highest utility", pair: result.Selected);
        }

        DecisionState State(DensityCategory category) => category == DensityCategory.Environment ? environment : trail;

        sealed class DecisionState
        {
            internal int? Rule, Effective;
            internal double? PersonalizedTarget;
            internal string Reason;

            internal void Reset()
            {
                Rule = Effective = null;
                PersonalizedTarget = null;
                Reason = null;
            }
        }
    }
}

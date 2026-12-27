using System;
using UnityEngine;
using UnityEngine.UI;

namespace AdaptiveAR.Spatial
{
    internal sealed partial class AdaptationInspector
    {
        sealed class InspectorControl
        {
            readonly RectTransform rect;
            readonly Image surface;
            readonly Text label;

            internal InspectorControl(RectTransform parent, string name, float left, float right, float top, float height,
                int fontSize = 12)
            {
                rect = Box(parent, name, left, right, top, height, 2f);
                surface = Fill(rect, Border);
                label = Label(rect, name, 0f, height, fontSize, Ink, TextAnchor.MiddleCenter);
            }

            internal bool Contains(Vector2 point) => rect.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(rect, point);

            internal void Show(string value, bool selected, Color accent)
            {
                label.text = value;
                label.color = selected ? Ink : accent;
                surface.color = selected ? new Color(.22f, .29f, .35f) : new Color(.10f, .14f, .18f);
            }
        }

        sealed class LearningSection
        {
            const float AdaptiveHeight = 298f;
            const float DetailHeight = 146f;
            readonly InformationDensityController density;
            readonly RectTransform adaptiveContent, history;
            readonly InspectorControl environment, trail, older, newer, observationButton;
            readonly Text automaticMessage, pending, latest, summary, current, estimateStatus, detail;
            DensityCategory selected;
            string session, expandedId, displayedId, pendingCategory;
            int index, previousCount, previousEnvironmentCount = -1, previousTrailCount = -1;
            PreferenceEstimate displayedEstimate;
            bool summaryDirty = true, rowDirty = true;

            internal RectTransform Root { get; }

            internal LearningSection(RectTransform parent, InformationDensityController density)
            {
                this.density = density;
                Root = Box(parent, "Preference Memory & Learning", 0f, 1f, 0f, AdaptiveHeight);
                Heading(Root, "03  Preference Memory & Learning", 0f);
                automaticMessage = Wrapped(Root, "Preference learning is disabled in Automatic Mode. Information density is determined by the context-aware rule-based policy.", 30f, 72f);

                adaptiveContent = Box(Root, "Adaptive diagnostics", 0f, 1f, 0f, AdaptiveHeight);
                environment = new InspectorControl(adaptiveContent, "Select Environment", 0f, .5f, 25f, 24f);
                trail = new InspectorControl(adaptiveContent, "Select Trail", .5f, 1f, 25f, 24f);
                current = Wrapped(adaptiveContent, "", 52f, 29f);
                current.color = Ink;
                pending = Label(adaptiveContent, "", 81f, 16f, 12, Secondary);
                latest = Label(adaptiveContent, "", 97f, 16f, 12, Secondary);
                summary = Wrapped(adaptiveContent, "", 114f, 74f);
                estimateStatus = Wrapped(adaptiveContent, "", 189f, 43f);

                history = Box(adaptiveContent, "Observation history", 0f, 1f, 232f, 66f);
                older = new InspectorControl(history, "Older observation", 0f, .25f, 0f, 21f);
                newer = new InspectorControl(history, "Newer observation", .75f, 1f, 0f, 21f);
                observationButton = new InspectorControl(history, "Observation details", 0f, 1f, 25f, 34f);
                detail = Wrapped(adaptiveContent, "", 295f, DetailHeight);
            }

            internal float Refresh(bool adaptive)
            {
                automaticMessage.enabled = !adaptive;
                adaptiveContent.gameObject.SetActive(adaptive);
                if (!adaptive)
                {
                    if (session != null) Reset(null);
                    return 112f;
                }

                var liveSession = density.AdaptivePreferenceSessionId;
                if (session != liveSession) Reset(liveSession);
                int environmentCount = density.AdaptiveObservations(DensityCategory.Environment).Count;
                int trailCount = density.AdaptiveObservations(DensityCategory.Trail).Count;
                if (environmentCount != previousEnvironmentCount || trailCount != previousTrailCount || summaryDirty)
                {
                    environment.Show($"Environment  {environmentCount}", selected == DensityCategory.Environment, EnvironmentAccent);
                    trail.Show($"Trail  {trailCount}", selected == DensityCategory.Trail, TrailAccent);
                    previousEnvironmentCount = environmentCount;
                    previousTrailCount = trailCount;
                }

                string category = session == null ? null : density.log?.PendingAdaptiveCorrectionCategory(session);
                if (pendingCategory != category)
                {
                    pendingCategory = category;
                    pending.text = category == null ? "" : $"Correction group pending · {category}";
                }

                var observations = density.AdaptiveObservations(selected);
                var estimate = density.CachedAdaptiveEstimate(selected);
                bool estimateChanged = !ReferenceEquals(displayedEstimate, estimate);
                if (summaryDirty || estimateChanged)
                {
                    ShowSummary(estimate, environmentCount + trailCount, observations.Count);
                    displayedEstimate = estimate;
                    summaryDirty = false;
                }

                int count = observations.Count;
                if (count != previousCount)
                {
                    if (index >= previousCount - 1) index = count - 1;
                    previousCount = count;
                    latest.text = count == 0 ? "" : $"Latest accepted · {selected} · r {Signed(observations[count - 1].Residual)}";
                    rowDirty = true;
                }

                history.gameObject.SetActive(count != 0);
                if (count == 0)
                {
                    detail.enabled = false;
                    displayedId = expandedId = null;
                    return AdaptiveHeight;
                }

                index = Mathf.Clamp(index, 0, count - 1);
                var observation = observations[index];
                bool expanded = expandedId == observation.id;
                if (rowDirty || estimateChanged || displayedId != observation.id)
                {
                    displayedId = observation.id;
                    ShowObservation(observation, estimate, count, expanded);
                    rowDirty = false;
                }
                detail.enabled = expanded;
                return expanded ? AdaptiveHeight + DetailHeight : AdaptiveHeight;
            }

            void ShowSummary(PreferenceEstimate estimate, int total, int stored)
            {
                var stable = density.StabilizedContext;
                current.text = $"Stable · Fatigue {stable.PerceivedFatigue?.ToString() ?? "unset"} · {TrailName(stable.TrailContext)} · {ActivityName(stable.PhysicalActivity)}";
                if (estimate == null)
                {
                    summary.text = "Learning estimate unavailable.";
                    estimateStatus.text = EmptyMessage(total, stored);
                    return;
                }

                bool valid = estimate.Parameters.HasValue && estimate.Parameters.Value.regularization > 0 &&
                    PreferenceParameters.Rated(estimate.Context.PerceivedFatigue);
                string regularization = estimate.Parameters.HasValue && estimate.Parameters.Value.regularization > 0
                    ? estimate.Parameters.Value.regularization.ToString("0.####") : "—";

                summary.text = $"Eligible stored  {stored}   ·   Contributing  {estimate.ContributingCount}\n" +
                    (valid
                        ? $"Σ weights  {estimate.EffectiveWeight:0.######}   ·   Σ weighted r  {Signed(estimate.WeightedResidualSum)}\n" +
                          $"λ  {regularization}   ·   Estimated residual  {(estimate.ContributingCount > 0 ? Signed(estimate.EstimatedResidual) : "—")}\n" +
                          $"Evidence strength  {estimate.EvidenceStrength:0.####}   ·   Rule Q  {estimate.Recommendation}\n"
                        : $"Regularization  {regularization}    ·    Estimate unavailable\nRule  {estimate.Recommendation}\n") +
                    (valid ? $"Continuous target T  {estimate.Target:0.####}" : "Continuous target T  —");

                if (!valid)
                {
                    estimateStatus.text = stored == 0 && total == 0
                        ? EmptyMessage(total, stored) : estimate.Status + ". Using the rule target.";
                }
                else if (stored == 0)
                    estimateStatus.text = EmptyMessage(total, stored);
                else if (estimate.ContributingCount == 0)
                    estimateStatus.text = "No similar observations. Using the rule target.";
                else
                    estimateStatus.text = "λ is regularization. Evidence accumulates with weight. Opposing residuals can cancel.";
            }

            void ShowObservation(PreferenceObservation observation, PreferenceEstimate estimate, int count, bool expanded)
            {
                var accent = selected == DensityCategory.Environment ? EnvironmentAccent : TrailAccent;
                older.Show("‹ Older", index > 0, Secondary);
                newer.Show("Newer ›", index < count - 1, Secondary);
                bool available = estimate != null && index < estimate.Contributions.Count &&
                    estimate.Contributions[index].observationId == observation.id && estimate.Parameters.HasValue;
                var contribution = available ? estimate.Contributions[index] : default;
                string heading = $"{(expanded ? "▾" : "▸")} {index + 1}/{count}  ·  Residual {Signed(observation.Residual)}";
                observationButton.Show(heading + (available
                    ? $"   ·   S {contribution.similarity:0.####}   ·   k {contribution.weight:0.######}"
                    : "   ·   Similarity unavailable"), expanded, accent);

                if (!expanded) return;
                string time = observation.SessionSeconds.HasValue
                    ? $"+{observation.SessionSeconds.Value:0.0}s into session" : $"UTC {observation.timestamp}";
                detail.text = $"ID {observation.id}\n{time}\nHistorical · {Describe(observation.context)}\n" +
                    $"Rule {observation.recommendation} → selected {observation.selectedDensity}  ·  Residual {Signed(observation.Residual)}";
                if (!available)
                {
                    detail.text += "\nSimilarity and weight unavailable for the current estimate.";
                    return;
                }

                var p = estimate.Parameters.Value;
                var d = contribution.Differences;
                detail.text += $"\nDifference × configured weight = penalty\n" +
                    $"Junction   {d.Trail:0} × {p.trail:0.####} = {d.TrailPenalty:0.####}\n" +
                    $"Activity    {d.Activity:0} × {p.activity:0.####} = {d.ActivityPenalty:0.####}\n" +
                    $"Fatigue     {d.Fatigue:0.##} × {p.fatigue:0.####} = {d.FatiguePenalty:0.####}\n" +
                    $"S {contribution.similarity:0.####}  ·  k = S^{p.exponent:0.####} = {contribution.weight:0.######}";
            }

            internal bool Click(Vector2 point)
            {
                if (!adaptiveContent.gameObject.activeInHierarchy) return false;
                if (environment.Contains(point)) Select(DensityCategory.Environment);
                else if (trail.Contains(point)) Select(DensityCategory.Trail);
                else if (older.Contains(point) && index > 0) { index--; expandedId = null; }
                else if (newer.Contains(point) && index < previousCount - 1) { index++; expandedId = null; }
                else if (observationButton.Contains(point) && displayedId != null)
                    expandedId = expandedId == displayedId ? null : displayedId;
                else return false;
                rowDirty = true;
                return true;
            }

            void Select(DensityCategory category)
            {
                selected = category;
                index = int.MaxValue;
                previousCount = -1;
                expandedId = displayedId = null;
                summaryDirty = true;
            }

            void Reset(string liveSession)
            {
                session = liveSession;
                displayedEstimate = null;
                pendingCategory = null;
                pending.text = latest.text = detail.text = "";
                Select(DensityCategory.Environment);
            }

            static string EmptyMessage(int total, int stored) => total == 0
                ? "No preference observations yet. Correct Environment or Trail information density to personalize future recommendations."
                : stored == 0 ? "No preference observations for this category yet." : "";

            static string Describe(AdaptiveContextSnapshot value) =>
                $"{TrailName(value.TrailContext)} · {ActivityName(value.PhysicalActivity)} · Fatigue {value.PerceivedFatigue?.ToString() ?? "unset"}";

            static string Signed(double value) => (Math.Abs(value) < .00005 ? 0d : value).ToString("+0.####;-0.####;0");

            static Text Wrapped(RectTransform parent, string value, float top, float height)
            {
                var label = Label(parent, value, top, height, 12, Secondary, TextAnchor.UpperLeft);
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                return label;
            }
        }
    }
}

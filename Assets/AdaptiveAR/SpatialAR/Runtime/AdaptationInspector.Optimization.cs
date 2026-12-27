using System;
using UnityEngine;
using UnityEngine.UI;

namespace AdaptiveAR.Spatial
{
    internal sealed partial class AdaptationInspector
    {
        sealed class OptimizationSection
        {
            const int LevelsPerAxis = 5;
            const float FullHeight = 501f;
            const float StatusHeight = 117f;
            static readonly Color LowScore = new Color(.10f, .14f, .19f);
            static readonly Color HighScore = new Color(.23f, .40f, .37f);
            static readonly Color OptimumAccent = new Color(.95f, .77f, .37f);
            static readonly string[] MetricNames = { "Utility U", "Relevance R", "Preference P" };

            enum Metric { Utility, Relevance, Preference }

            readonly InformationDensityController density;
            readonly RectTransform scored, weightBar;
            readonly Text context, rules, explanation, targets, weights, optimumLevels, optimumScores, reason, details;
            readonly RectTransform relevanceFraction, preferenceFraction;
            readonly Levels environmentLevels, trailLevels;
            readonly InspectorControl[] metricTabs = new InspectorControl[3];
            readonly HeatCell[] cells = new HeatCell[LevelsPerAxis * LevelsPerAxis];
            DensityOptimizationDiagnostics shownDiagnostics;
            DensityOptimizationResult shownResult;
            string session;
            bool? wasAdaptive;
            Metric metric;
            int inspected = -1, optimum = -1;

            internal RectTransform Root { get; }

            internal OptimizationSection(RectTransform parent, InformationDensityController density)
            {
                this.density = density;
                Root = Box(parent, "Optimization page", 0f, 1f, 0f, FullHeight);
                Heading(Root, "04  Multi-Criteria Optimization", 0f);
                context = Wrapped(Root, "Current stable context", 25f, 29f);
                rules = Label(Root, "Rule pair", 54f, 17f, 13, Ink);
                explanation = Wrapped(Root, "Optimization status", 72f, 44f);

                scored = Box(Root, "Cached candidate scores", 0f, 1f, 0f, FullHeight);
                targets = Label(scored, "Continuous targets", 72f, 17f, 13, Ink);
                weights = Label(scored, "Normalized weights", 90f, 17f, 12, Secondary);
                weightBar = Box(scored, "Objective weight proportions", 0f, 1f, 110f, 6f, Margin);
                relevanceFraction = Box(weightBar, "Relevance weight", 0f, 1f, 0f, 6f);
                preferenceFraction = Box(weightBar, "Preference weight", 0f, 1f, 0f, 6f);
                Fill(relevanceFraction, EnvironmentAccent);
                Fill(preferenceFraction, TrailAccent);

                Label(scored, "Scale 0–1  ·  Gold = D*  ·  Blue or dot = inspected", 117f, 16f, 11, Secondary);
                for (int i = 0; i < metricTabs.Length; i++)
                    metricTabs[i] = new InspectorControl(scored, MetricNames[i], i / 3f, (i + 1) / 3f, 134f, 21f);

                var axis = Label(scored, "Environment density →", 156f, 16f, 12, EnvironmentAccent, TextAnchor.MiddleCenter);
                axis.rectTransform.anchorMin = new Vector2(.16f, 1f);
                var vertical = Label(scored, "Trail ↑", 173f, 17f, 11, TrailAccent, TextAnchor.MiddleCenter);
                vertical.rectTransform.anchorMax = new Vector2(.16f, 1f);
                vertical.rectTransform.sizeDelta = new Vector2(0f, 17f);
                BuildHeatmap();
                BuildScale();

                Heading(scored, "Optimized recommendation D*", 306f);
                optimumLevels = Label(scored, "Optimal pair", 328f, 17f, 13, Ink);
                environmentLevels = new Levels(Box(scored, "Optimal Environment levels", 0f, .49f, 346f, 10f, Margin), EnvironmentAccent);
                trailLevels = new Levels(Box(scored, "Optimal Trail levels", .51f, 1f, 346f, 10f, Margin), TrailAccent);
                optimumScores = Wrapped(scored, "Selected scores and maximum utility", 358f, 29f);
                reason = Wrapped(scored, "Selection reason", 387f, 29f);

                Heading(scored, "Inspected candidate", 416f);
                details = Wrapped(scored, "Inspected scores", 437f, 64f);
                ShowMetric();
            }

            internal float Refresh(bool adaptive) => Render(adaptive, density.AdaptivePreferenceSessionId,
                density.StabilizedContext, density.Candidates, adaptive ? density.OptimizationResultDiagnostics : null);

            // The controller supplies an immutable result and the estimates that produced it.
            float Render(bool adaptive, string sessionId, AdaptiveContextSnapshot stable, DensityLevels rule,
                DensityOptimizationDiagnostics diagnostics)
            {
                bool reset = sessionId != session || wasAdaptive != adaptive;
                if (reset)
                {
                    session = sessionId;
                    wasAdaptive = adaptive;
                    inspected = -1;
                    metric = Metric.Utility;
                    ShowMetric();
                }

                var result = diagnostics?.Result;
                bool valid = adaptive && result != null && result.Ranking.Count != 0 && result.FallbackReason == null;
                if (reset || !ReferenceEquals(diagnostics, shownDiagnostics) || !valid)
                {
                    var current = diagnostics?.Context ?? stable;
                    string fatigue = current.PerceivedFatigue?.ToString() ?? "unset";
                    context.text = $"Stable · Fatigue {fatigue} · {TrailName(current.TrailContext)} · {ActivityName(current.PhysicalActivity)}";
                    var q = result?.Rule ?? rule;
                    rules.text = $"Rule Q   Environment {q.environment}   ·   Trail {q.trail}";
                    if (!adaptive)
                        explanation.text = "Multi-criteria optimization is disabled in Automatic Mode. The effective recommendation is determined by the context-aware rule-based policy.";
                    else if (!valid)
                        explanation.text = result?.FallbackReason is string fallback
                        ? $"Rule fallback · {fallback}"
                            : "Awaiting a cached optimization result for this session.";
                    else
                    {
                        explanation.text = "";
                        bool cold = diagnostics.Environment.StoredCount == 0 && diagnostics.Trail.StoredCount == 0;
                        targets.text = cold ? $"Continuous T   ({q.environment}, {q.trail}) = Q · No evidence" :
                            $"Continuous T   Env {result.EnvironmentTarget:0.####} · Trail {result.TrailTarget:0.####}";
                    }
                    shownDiagnostics = diagnostics;
                }

                scored.gameObject.SetActive(valid);
                if (!valid)
                {
                    shownResult = null;
                    optimum = -1;
                    return StatusHeight;
                }

                if (reset || !ReferenceEquals(shownResult, result))
                {
                    shownResult = result;
                    ShowResult(result);
                }
                return FullHeight;
            }

            void BuildHeatmap()
            {
                const float start = .16f;
                const float step = (1f - start) / LevelsPerAxis;
                for (int i = 0; i < LevelsPerAxis; i++)
                {
                    float left = start + i * step;
                    AxisTick(i + 1, left, left + step, 172f, EnvironmentAccent);
                    AxisTick(LevelsPerAxis - i, 0f, start, 187f + i * 20f, TrailAccent);
                }
                for (int t = 1; t <= LevelsPerAxis; t++)
                for (int e = 1; e <= LevelsPerAxis; e++)
                {
                    float left = start + (e - 1) * step;
                    var rect = Box(scored, $"Candidate E{e} T{t}", left, left + step, 185f + (LevelsPerAxis - t) * 20f, 19f, 1f);
                    cells[Index(e, t)] = new HeatCell(rect);
                }
            }

            void AxisTick(int value, float left, float right, float top, Color color)
            {
                var rect = Box(scored, "Axis tick", left, right, top, 15f);
                var label = Label(rect, value.ToString(), 0f, 15f, 12, color, TextAnchor.MiddleCenter);
                label.rectTransform.sizeDelta = new Vector2(0f, 15f);
            }

            void BuildScale()
            {
                AxisTick(0, 0f, .16f, 286f, Secondary);
                AxisTick(1, .84f, 1f, 286f, Secondary);
                for (int i = 0; i < 5; i++)
                {
                    var swatch = Box(scored, "Score legend", .16f + .136f * i, .16f + .136f * (i + 1), 290f, 8f);
                    Fill(swatch, Color.Lerp(LowScore, HighScore, i / 4f));
                }
            }

            void ShowResult(DensityOptimizationResult result)
            {
                weights.text = $"wR {result.Weights.Relevance:0.####}   ·   wP {result.Weights.Preference:0.####}   ·   {result.Ranking.Count} candidates";
                float split = (float)result.Weights.Relevance;
                relevanceFraction.anchorMax = new Vector2(split, 1f);
                preferenceFraction.anchorMin = new Vector2(split, 1f);

                var selected = result.Ranking[0];
                var pair = selected.Levels;
                optimum = Index(pair.environment, pair.trail);
                if (inspected < 0) inspected = optimum;
                double max = selected.Utility;
                for (int rank = 0; rank < result.Ranking.Count; rank++)
                {
                    var candidate = result.Ranking[rank];
                    var cell = cells[Index(candidate.Levels.environment, candidate.Levels.trail)];
                    cell.Score = candidate;
                    cell.Rank = rank + 1;
                    max = Math.Max(max, candidate.Utility);
                }

                optimumLevels.text = $"Environment {pair.environment}/5   ·   Trail {pair.trail}/5";
                environmentLevels.Show(pair.environment);
                trailLevels.Show(pair.trail);
                optimumScores.text = $"R {Precision(selected.Relevance)}   ·   P {Precision(selected.Preference)}\n" +
                    (selected.Utility == max ? $"Max U {Precision(max)}" :
                        $"Selected U {Precision(selected.Utility)}   ·   Max U {Precision(max)}");
                reason.text = result.TieBreak == null ? "Selection reason · Highest utility" :
                    $"Tie-break · {result.TieBreak}\nUtility tie tolerance {DensityOptimizer.UtilityTieTolerance:0e+0}";
                PaintScores();
                ShowInspection();
            }

            void PaintScores()
            {
                for (int i = 0; i < cells.Length; i++)
                {
                    var cell = cells[i];
                    double value = metric == Metric.Relevance ? cell.Score.Relevance :
                        metric == Metric.Preference ? cell.Score.Preference : cell.Score.Utility;
                    cell.Paint(value, i == optimum);
                }
            }

            void ShowInspection()
            {
                var cell = cells[inspected];
                var score = cell.Score;
                details.text = $"E {score.Levels.environment} · T {score.Levels.trail} · Rank {cell.Rank}" +
                    (inspected == optimum ? " · Selected optimum" : "") +
                    $"\nR {Precision(score.Relevance)} · P {Precision(score.Preference)} · U {Precision(score.Utility)}" +
                    $"\nwR·R {Precision(score.WeightedRelevance)} · wP·P {Precision(score.WeightedPreference)}";
                for (int i = 0; i < cells.Length; i++) cells[i].MarkInspection(i == inspected, i == optimum);
            }

            void ShowMetric()
            {
                for (int i = 0; i < metricTabs.Length; i++)
                    metricTabs[i].Show(MetricNames[i], i == (int)metric, Secondary);
            }

            internal bool Click(Vector2 point)
            {
                if (shownResult == null || !scored.gameObject.activeInHierarchy) return false;
                for (int i = 0; i < metricTabs.Length; i++)
                {
                    if (!metricTabs[i].Contains(point)) continue;
                    if ((int)metric == i) return false;
                    metric = (Metric)i;
                    ShowMetric();
                    PaintScores();
                    return true;
                }
                for (int i = 0; i < cells.Length; i++)
                {
                    if (i == inspected || !cells[i].Contains(point)) continue;
                    inspected = i;
                    ShowInspection();
                    return true;
                }
                return false;
            }

            string Precision(double value) => value.ToString(shownResult?.TieBreak == null ? "0.######" : "0.############");
            static int Index(int environment, int trail) => (trail - 1) * LevelsPerAxis + environment - 1;

            static Text Wrapped(RectTransform parent, string name, float top, float height)
            {
                var text = Label(parent, name, top, height, 12, Secondary, TextAnchor.UpperLeft);
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                return text;
            }

            sealed class HeatCell
            {
                readonly RectTransform rect;
                readonly Image border, fill;
                readonly Text value, marker;
                internal DensityCandidate Score;
                internal int Rank;

                internal HeatCell(RectTransform rect)
                {
                    this.rect = rect;
                    border = Fill(rect, Border);
                    fill = Fill(Box(rect, "Score fill", 0f, 1f, 2f, 15f, 2f), LowScore);
                    value = Label(rect, "Score", 0f, 19f, 12, Ink, TextAnchor.MiddleCenter);
                    value.rectTransform.sizeDelta = new Vector2(0f, 19f);
                    marker = Label(rect, "•", 0f, 19f, 14, Ink);
                    marker.rectTransform.sizeDelta = new Vector2(-6f, 19f);
                }

                internal bool Contains(Vector2 point) => RectTransformUtility.RectangleContainsScreenPoint(rect, point);

                internal void Paint(double score, bool selected)
                {
                    UpdateBorder(selected);
                    value.text = score.ToString("0.000");
                    fill.color = Color.Lerp(LowScore, HighScore, (float)score);
                }

                internal void MarkInspection(bool inspected, bool selected)
                {
                    marker.enabled = inspected;
                    UpdateBorder(selected);
                }

                void UpdateBorder(bool selected) =>
                    border.color = selected ? OptimumAccent : marker.enabled ? TrailAccent : Border;
            }
        }
    }
}

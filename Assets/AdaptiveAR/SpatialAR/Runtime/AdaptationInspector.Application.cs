using UnityEngine;
using UnityEngine.UI;

namespace AdaptiveAR.Spatial
{
    internal sealed partial class AdaptationInspector
    {
        sealed class ApplicationSection
        {
            const float HistoryTop = 311f;
            const float RowsTop = 80f;
            const float RowHeight = 94f;
            const int PageSize = 3;
            static readonly string[] FilterNames = { "All events", "Environment", "Trail" };
            static readonly string[] PipelineNames = { "Rule Q", "Continuous T", "Optimized D*", "Effective auto", "Applied density" };
            readonly InformationDensityController density;
            readonly Text modeNote, historyNote, navigationNote;
            readonly InspectorControl historyJump, overviewJump, older, newer;
            readonly InspectorControl[] filters = new InspectorControl[3];
            readonly HistoryRow[] rows = new HistoryRow[PageSize];
            readonly int[] filteredIndices = new int[DensityDecisionHistory.Capacity];
            readonly long[] filteredIds = new long[DensityDecisionHistory.Capacity];
            readonly ApplicationColumn environment, trail;
            string session;
            int filter, matchCount, first, end;
            long revision = -1;
            long? pageEnd;
            bool historyDirty = true;

            internal RectTransform Root { get; }

            internal ApplicationSection(RectTransform parent, InformationDensityController density)
            {
                this.density = density;
                Root = Box(parent, "Application page", 0f, 1f, 0f, HistoryTop);
                Heading(Root, "05  Applied Density", 0f);
                historyJump = new InspectorControl(Root, "History ↓", .73f, 1f, 3f, 19f);
                modeNote = Wrapped(Root, "Application mode status", 27f, 29f);
                for (int i = 0; i < PipelineNames.Length; i++)
                    Label(Root, PipelineNames[i], 74f + i * 17f, 17f, 13, i == 4 ? Ink : Secondary);
                environment = new ApplicationColumn(Root, "Environment", .42f, .71f, 0f, .5f, EnvironmentAccent);
                trail = new ApplicationColumn(Root, "Trail", .71f, 1f, .5f, 1f, TrailAccent);

                var recent = Box(Root, "Recent decision history", 0f, 1f, HistoryTop, RowsTop + PageSize * RowHeight);
                Heading(recent, "Recent decision history", 0f);
                overviewJump = new InspectorControl(recent, "Overview ↑", .72f, 1f, 3f, 19f);
                historyNote = Label(recent, "Latest 100 events · Shared context included", 24f, 15f, 11, Secondary);
                for (int i = 0; i < filters.Length; i++)
                    filters[i] = new InspectorControl(recent, FilterNames[i], i / 3f, (i + 1) / 3f, 41f, 19f);
                older = new InspectorControl(recent, "‹ Older", 0f, .24f, 62f, 17f);
                newer = new InspectorControl(recent, "Newer ›", .76f, 1f, 62f, 17f);
                navigationNote = Label(recent, "History position", 62f, 17f, 11, Secondary, TextAnchor.MiddleCenter);
                navigationNote.rectTransform.anchorMin = new Vector2(.24f, 1f);
                navigationNote.rectTransform.anchorMax = new Vector2(.76f, 1f);
                for (int i = 0; i < rows.Length; i++)
                    rows[i] = new HistoryRow(Box(recent, $"Recent event {i + 1}", 0f, 1f, RowsTop + i * RowHeight, RowHeight - 3f, 2f));
                historyJump.Show("History ↓", false, Secondary);
                overviewJump.Show("Overview ↑", false, Secondary);
            }

            internal float Refresh(bool adaptive, float now)
            {
                var log = density.log;
                var result = adaptive ? density.OptimizationResult : null;
                bool optimized = result != null && result.Ranking.Count != 0 && result.FallbackReason == null;
                modeNote.text = !adaptive ? "Automatic Mode · Context controls density · Manual corrections disabled" :
                    result?.FallbackReason != null ? $"Rule fallback · {result.FallbackReason}" :
                    !optimized ? "Adaptive Mode · Optimization unavailable" :
                    density.ApplicationFallback != null ? "Adaptive Mode · No eligible observations" :
                    "Adaptive Mode · Personalized optimization";
                var rule = density.Candidates;
                UpdateColumn(environment, DensityCategory.Environment, rule.environment,
                    optimized ? (int?)result.Selected.environment : null, adaptive, now, log);
                UpdateColumn(trail, DensityCategory.Trail, rule.trail,
                    optimized ? (int?)result.Selected.trail : null, adaptive, now, log);
                RefreshHistory(log ? log.DecisionHistory : null);
                return HistoryTop + RowsTop + (end - first) * RowHeight;
            }

            void UpdateColumn(ApplicationColumn column, DensityCategory category, int rule, int? optimum, bool adaptive,
                float now, HikingResearchLog log)
            {
                var estimate = adaptive ? density.CachedAdaptiveEstimate(category) : null;
                double? target = estimate != null && estimate.Parameters.HasValue &&
                    estimate.Parameters.Value.regularization > 0 && PreferenceParameters.Rated(estimate.Context.PerceivedFatigue)
                    ? (double?)estimate.Target : null;
                var state = density.ApplicationFor(category, now);
                column.Show(rule, target, optimum, state, log ? log.ApplicationSessionTime(state.AppliedAt) : null);
            }

            void RefreshHistory(DensityDecisionHistory source)
            {
                if (session != source?.SessionId)
                {
                    session = source?.SessionId;
                    pageEnd = null;
                    filter = 0;
                    historyDirty = true;
                    foreach (var row in rows) row.Show(null);
                }

                long latestRevision = source?.Revision ?? 0;
                if (!historyDirty && revision == latestRevision) return;
                historyDirty = false;
                revision = latestRevision;
                for (int i = 0; i < filters.Length; i++)
                    filters[i].Show(FilterNames[i], i == filter, i == 1 ? EnvironmentAccent : i == 2 ? TrailAccent : Secondary);

                matchCount = 0;
                for (int i = 0; source != null && i < source.Count; i++)
                {
                    var item = source.At(i);
                    if (filter != 0 && item.Category.HasValue &&
                        item.Category.Value != (filter == 1 ? DensityCategory.Environment : DensityCategory.Trail)) continue;
                    filteredIndices[matchCount] = i;
                    filteredIds[matchCount++] = item.Id;
                }

                end = matchCount;
                if (pageEnd.HasValue)
                {
                    while (end > 0 && filteredIds[end - 1] > pageEnd.Value) end--;
                    if (end == 0) end = Mathf.Min(PageSize, matchCount);
                }
                first = Mathf.Max(0, end - PageSize);
                historyNote.text = $"Latest {DensityDecisionHistory.Capacity} events · Shared context included";
                navigationNote.text = matchCount == 0 ? "No matching events" : $"{first + 1}–{end} of {matchCount}";
                older.Show("‹ Older", first > 0, Secondary);
                newer.Show("Newer ›", end < matchCount, Secondary);
                for (int i = 0; i < rows.Length; i++)
                    rows[i].Show(first + i < end ? (DensityHistoryEntry?)source.At(filteredIndices[first + i]) : null);
            }

            internal bool Click(Vector2 point, out float? jump)
            {
                jump = null;
                if (historyJump.Contains(point)) { jump = HistoryTop; return true; }
                if (overviewJump.Contains(point)) { jump = 0f; return true; }
                for (int i = 0; i < filters.Length; i++)
                {
                    if (filter == i || !filters[i].Contains(point)) continue;
                    filter = i;
                    pageEnd = null;
                    historyDirty = true;
                    return true;
                }

                if (first > 0 && older.Contains(point)) pageEnd = filteredIds[first - 1];
                else if (end < matchCount && newer.Contains(point))
                {
                    int next = end + PageSize;
                    pageEnd = next < matchCount ? (long?)filteredIds[next - 1] : null;
                }
                else return false;
                historyDirty = true;
                return true;
            }

            static Text Wrapped(RectTransform parent, string name, float top, float height, int size = 12)
            {
                var text = Label(parent, name, top, height, size, Secondary, TextAnchor.UpperLeft);
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                return text;
            }

            static string SourceName(string source)
            {
                switch (source)
                {
                    case "manual_correction": return "Manual correction";
                    case "personalized_automatic": return "Personalized";
                    case "rule_based_automatic": return "Rule-based";
                    case "developer": return "Scenario tester";
                    case "initial": return "Session start";
                    default: return "Unavailable";
                }
            }

            static string ApplicationReason(DensityApplicationSnapshot state)
            {
                switch (state.AppliedTrigger)
                {
                    case "override_expiration": return "After override expiry";
                    case "confirmed_fatigue": return "Confirmed fatigue update";
                    default: return state.AppliedReason == "Recommendation applied" ? "Auto applied" :
                        state.AppliedReason ?? "Unavailable";
                }
            }

            static string DecisionReason(DensityApplicationSnapshot state)
            {
                switch (state.DecisionReason)
                {
                    case "Manual override": return "Deferred by override";
                    case "Automatic cooldown": return "Deferred by cooldown";
                    case "Already at recommendation": return "Matches auto";
                    default: return state.DecisionReason ?? "Decision unavailable";
                }
            }

            sealed class ApplicationColumn
            {
                readonly Text[] values = new Text[PipelineNames.Length];
                readonly Text overrideStatus, pending, cooldown, appliedBy, appliedReason, recommendedBy, reason;
                readonly RectTransform timerFill;
                readonly Levels levels;

                internal ApplicationColumn(RectTransform root, string category, float left, float right,
                    float cardLeft, float cardRight, Color accent)
                {
                    var column = Box(root, category + " pipeline", left, right, 51f, 117f, 2f);
                    Cell(column, category, 0f, 19f, 13, accent).fontStyle = FontStyle.Bold;
                    for (int i = 0; i < values.Length; i++)
                        values[i] = Cell(column, "", 23f + i * 17f, 17f, 13, i == 4 ? accent : Ink);
                    values[4].fontStyle = FontStyle.Bold;
                    levels = new Levels(Box(column, category + " applied levels", 0f, 1f, 109f, 10f, 2f), accent);

                    var card = Box(root, category + " application state", cardLeft, cardRight, 171f, 133f, 2f);
                    Fill(card, new Color(.09f, .12f, .16f, 1f));
                    overrideStatus = Wrapped(card, "", 5f, 17f);
                    overrideStatus.color = accent;
                    overrideStatus.fontStyle = FontStyle.Bold;
                    pending = Wrapped(card, "", 22f, 27f);
                    var timer = Box(card, "Override countdown", 0f, 1f, 45f, 4f, Margin);
                    Fill(timer, Border);
                    timerFill = Box(timer, "Time remaining", 0f, 0f, 0f, 4f);
                    Fill(timerFill, accent);
                    cooldown = Wrapped(card, "", 51f, 15f);
                    appliedBy = Wrapped(card, "", 66f, 15f);
                    appliedReason = Wrapped(card, "", 81f, 26f, 11);
                    recommendedBy = Wrapped(card, "", 107f, 14f, 11);
                    reason = Wrapped(card, "", 120f, 13f, 11);
                }

                internal void Show(int rule, double? target, int? optimum, DensityApplicationSnapshot state, float? appliedAt)
                {
                    values[0].text = rule.ToString();
                    values[1].text = target?.ToString("0.####") ?? "—";
                    values[2].text = optimum?.ToString() ?? "—";
                    values[3].text = state.Effective.ToString();
                    values[4].text = state.Applied.ToString();
                    levels.Show(state.Applied);

                    overrideStatus.text = state.OverrideRemaining > 0
                        ? $"Override {state.OverrideRemaining:0.0}/{state.OverrideDuration:0.#}s" : "Override inactive";
                    pending.text = (state.Manual.HasValue ? $"Manual {state.Manual} · " : "") +
                        (state.Pending.HasValue ? $"Pending {state.Pending}" : "No pending density");
                    timerFill.anchorMax = new Vector2(state.OverrideDuration > 0
                        ? Mathf.Clamp01(state.OverrideRemaining / state.OverrideDuration) : 0f, 1f);
                    cooldown.text = state.CooldownRemaining > 0
                        ? $"Cooldown {state.CooldownRemaining:0.0}/{state.CooldownDuration:0.#}s" : "Cooldown inactive";
                    appliedBy.text = SourceName(state.AppliedSource);
                    appliedReason.text = (appliedAt.HasValue ? $"+{appliedAt:0.0}s · " : "") + ApplicationReason(state);
                    recommendedBy.text = "Auto · " + SourceName(state.AutomaticSource);
                    reason.text = DecisionReason(state);
                }

                static Text Cell(RectTransform column, string name, float top, float height, int size, Color color)
                {
                    var text = Label(column, name, top, height, size, color, TextAnchor.MiddleCenter);
                    text.rectTransform.sizeDelta = new Vector2(0f, height);
                    return text;
                }
            }

            sealed class HistoryRow
            {
                readonly RectTransform rect;
                readonly Text heading, body, observation;
                long? id;

                internal HistoryRow(RectTransform parent)
                {
                    rect = parent;
                    Fill(rect, new Color(.09f, .12f, .16f, 1f));
                    heading = Wrapped(rect, "", 5f, 29f);
                    heading.fontStyle = FontStyle.Bold;
                    body = Wrapped(rect, "", 32f, 42f);
                    observation = Wrapped(rect, "", 74f, 15f, 11);
                }

                internal void Show(DensityHistoryEntry? item)
                {
                    rect.gameObject.SetActive(item.HasValue);
                    if (id == item?.Id) return;
                    id = item?.Id;
                    if (!item.HasValue)
                    {
                        heading.text = body.text = observation.text = "";
                        return;
                    }
                    var entry = item.Value;
                    string category = entry.Category?.ToString() ?? "Shared";
                    heading.color = entry.Category == DensityCategory.Environment ? EnvironmentAccent :
                        entry.Category == DensityCategory.Trail ? TrailAccent : Ink;
                    heading.text = $"+{entry.Elapsed:0.0}s · {category} · {entry.Kind}";
                    string transition = entry.Kind == "Application deferred"
                        ? $"Applied {entry.Previous} · Pending {entry.Next} · " :
                        entry.Previous.HasValue && entry.Next.HasValue
                        ? $"{entry.Previous} → {entry.Next} · " : entry.Next.HasValue ? $"{entry.Next} · " :
                        entry.Pair.HasValue ? $"E {entry.Pair.Value.environment} / T {entry.Pair.Value.trail} · " : "";
                    var current = entry.Context;
                    string fatigue = current.PerceivedFatigue?.ToString() ?? "unset";
                    body.text = transition + $"{TrailName(current.TrailContext)} · {ActivityName(current.PhysicalActivity)} · F {fatigue}" +
                        (string.IsNullOrEmpty(entry.Reason) ? "" : "\n" + entry.Reason);
                    observation.text = string.IsNullOrEmpty(entry.ObservationId) ? "" : "ID " + entry.ObservationId;
                }
            }
        }
    }
}

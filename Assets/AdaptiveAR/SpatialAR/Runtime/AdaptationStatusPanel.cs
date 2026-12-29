using AdaptiveAR.Exploration;
using UnityEngine;
using UnityEngine.UI;

namespace AdaptiveAR.Spatial
{
    internal sealed class AdaptationStatusPanel
    {
        static readonly Color Ink = new Color(.93f, .96f, .95f);
        static readonly Color Secondary = new Color(.75f, .81f, .84f);
        readonly RectTransform root;
        readonly Text heading, context, summary, application;
        float nextRefresh;

        internal AdaptationStatusPanel(Transform owner)
        {
            root = MinimalARWidgets.Rect("Live adaptation status", owner, Vector2.zero, Vector2.zero);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var card = Surface("Status panel", root, new Vector2(346, 140), MinimalARWidgets.WeatherSurface(.94f));
            card.anchorMin = card.anchorMax = card.pivot = Vector2.zero;
            card.anchoredPosition = new Vector2(12, 12);
            heading = Label("Mode", card, 324, 21, 7, 16, Ink);
            heading.fontStyle = FontStyle.Bold;
            Label("Inspector shortcut", card, 324, 21, 7, 12, Secondary, TextAnchor.MiddleRight)
                .text = "F7 · Detailed Inspector";
            context = Label("Stable context and confirmed fatigue", card, 324, 17, 26, 13, Secondary);

            summary = Label("Information density", card, 324, 45, 45, 13, Ink);
            application = Label("Application status", card, 324, 43, 91, 12, Secondary);
            root.gameObject.SetActive(false);
        }

        static RectTransform Surface(string name, Transform parent, Vector2 size, Color color)
        {
            var rect = MinimalARWidgets.Rect(name, parent, size, Vector2.zero);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = MinimalARWidgets.Rounded;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        static Text Label(string name, RectTransform parent, float width, float height, float top, int size,
            Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var text = MinimalARWidgets.Text(name, parent, new Vector2(width, height), Vector2.zero, size, color, alignment);
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
            rect.pivot = new Vector2(.5f, 1);
            rect.anchoredPosition = new Vector2(0, -top);
            return text;
        }

        internal void Hide()
        {
            if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
        }

        internal void Refresh(InformationDensityController density, float now)
        {
            if (!root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(true);
                nextRefresh = 0f;
            }
            if (now < nextRefresh) return;
            nextRefresh = now + .125f;

            bool adaptive = density.AllowsManualDensity;
            heading.text = adaptive ? "Adaptive Mode" : "Automatic Mode";
            var stable = density.StabilizedContext;
            string location = stable.TrailContext == TrailContext.Junction ? "Junction" : "Non-junction";
            string activity = stable.PhysicalActivity == PhysicalActivity.Moving ? "Moving" : "Standing still";
            string fatigue = stable.PerceivedFatigue.HasValue ? $"{stable.PerceivedFatigue}/5" : "Not reported";
            context.text = $"{location}  ·  {activity}  ·  Confirmed fatigue {fatigue}";
            var state = density.ApplicationFor(DensityCategory.Trail, now);
            var estimate = density.PreferenceEstimateFor(DensityCategory.Trail);
            string match = estimate.StoredCount > 0 && state.Effective == density.RuleDensity ? " (= Q)" : "";
            string adaptiveValues = adaptive
                ? $"  ·  T {estimate.Target:0.###}  ·  D* {density.OptimizationResult?.SelectedLevel.ToString() ?? "—"}{match}\nAccepted observations {estimate.StoredCount}"
                : "";
            summary.text = $"<b>Information density {state.Applied}/5</b>\nQ {density.RuleDensity}{adaptiveValues}";
            string pending = state.Pending.HasValue ? $"Pending {state.Pending}  ·  " : "";
            string hold = state.OverrideRemaining > 0 ? $"Manual override {Mathf.CeilToInt(state.OverrideRemaining)} s" : state.DecisionReason;
            if (state.Pending.HasValue && state.CooldownRemaining > 0)
                pending += $"Cooldown {state.CooldownRemaining:0.0}s  ·  ";
            string provenance = state.AppliedSource == "personalized_automatic" ? "Personalized application" :
                state.AppliedSource == "evidence_aligned_with_rule" ? "Rule applied with evidence" : "";
            string expiry = state.OverrideRemaining <= 0 ? density.OverrideExpirationReason : null;
            if (expiry != null)
                provenance = provenance.Length == 0 ? expiry : provenance + " · " + expiry;
            application.text = pending + (hold ?? "Awaiting policy") + "\n" + provenance;
        }
    }
}

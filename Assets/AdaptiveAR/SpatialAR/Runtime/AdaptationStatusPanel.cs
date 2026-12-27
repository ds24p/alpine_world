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
        readonly Text heading, context, environment, trail, latest;
        float nextRefresh;

        internal AdaptationStatusPanel(Transform owner)
        {
            root = MinimalARWidgets.Rect("Live adaptation status", owner, Vector2.zero, Vector2.zero);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var card = Surface("Status panel", root, new Vector2(346, 161), MinimalARWidgets.WeatherSurface(.94f));
            card.anchorMin = card.anchorMax = card.pivot = Vector2.zero;
            card.anchoredPosition = new Vector2(12, 12);
            heading = Label("Mode", card, 324, 21, 7, 16, Ink);
            heading.fontStyle = FontStyle.Bold;
            Label("Inspector shortcut", card, 324, 21, 7, 12, Secondary, TextAnchor.MiddleRight)
                .text = "F7 · Detailed Inspector";
            context = Label("Stable context and confirmed fatigue", card, 324, 17, 26, 13, Secondary);

            environment = Channel(card, "Environment", 0, MinimalARWidgets.EnvironmentSurface(1f));
            trail = Channel(card, "Trail", 1, MinimalARWidgets.TrailSurface(1f));
            latest = Label("Latest applied change", card, 324, 34, 121, 13, Ink);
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

        static Text Channel(RectTransform card, string name, int slot, Color color)
        {
            var panel = Surface(name, card, new Vector2(158, 70), color);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0, 1);
            panel.anchoredPosition = new Vector2(11 + slot * 166, -45);
            return Label(name + " density", panel, 142, 64, 3, 12, Ink);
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
            environment.text = Describe(density, DensityCategory.Environment, adaptive, now);
            trail.text = Describe(density, DensityCategory.Trail, adaptive, now);

            var entry = density.log ? density.log.DecisionHistory.LatestAppliedChange : null;
            latest.text = entry.HasValue
                ? $"<b>{entry.Value.Category} {entry.Value.Previous} → {entry.Value.Next}</b> · {entry.Value.Kind}\n{entry.Value.Reason}"
                : "Waiting for an applied density change";
        }

        static string Describe(InformationDensityController density, DensityCategory category, bool adaptive, float now)
        {
            var state = density.ApplicationFor(category, now);
            int rule = density.Candidates.For(category);
            string text = $"<b>{category}</b> · Applied {state.Applied}\nContext Q {rule}";
            if (!adaptive) return text;

            string recommendation = density.OptimizationResult == null || density.OptimizationResult.FallbackReason != null
                ? "D* —" : state.Effective == rule ? $"D* {state.Effective} (= Q)" : $"D* {state.Effective}";
            text += $"  ·  {recommendation}\nAccepted preferences {density.AdaptiveObservations(category).Count}";
            if (state.Manual.HasValue && state.OverrideRemaining > 0)
                return text + $"\nManual override · {Mathf.CeilToInt(state.OverrideRemaining)} s";
            return text + (state.AppliedSource == "personalized_automatic" ? "\nApplied by personalization" :
                state.AppliedSource == "manual_correction" ? "\nLast applied by correction" : "");
        }
    }
}

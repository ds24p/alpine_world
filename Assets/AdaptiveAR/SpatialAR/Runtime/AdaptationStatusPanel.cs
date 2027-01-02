using AdaptiveAR.Exploration;
using UnityEngine;
using UnityEngine.UI;

namespace AdaptiveAR.Spatial
{
    internal sealed class AdaptationStatusPanel
    {
        const float Width = 402f;
        const float Inset = 14f;
        static readonly Color Ink = new Color(.97f, .97f, 1f);
        static readonly Color Secondary = new Color(.80f, .81f, .87f);
        static readonly Color Accent = new Color(.76f, .82f, 1f);
        static readonly Color SegmentOff = new Color(.34f, .35f, .43f);
        readonly RectTransform root, card;
        readonly RectTransform changeDivider;
        readonly Text mode, context, applied, rule, personalized, observations, transition, timing;
        readonly Image[] segments = new Image[5];
        readonly Vector3[] corners = new Vector3[4];
        float nextRefresh;
        int boundsFrame = -1;
        Rect boundsThisFrame;

        internal AdaptationStatusPanel(Transform owner)
        {
            root = MinimalARWidgets.Rect("Live adaptation status", owner, Vector2.zero, Vector2.zero);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            card = Surface("Status panel", root, new Vector2(Width, 162),
                new Color32(48, 48, 62, 249), rounded: true).rectTransform;
            card.anchorMin = card.anchorMax = card.pivot = Vector2.zero;
            card.anchoredPosition = new Vector2(12, 12);
            Label("Heading", 237, 17, 10, 13, Accent, bold: true).text = "LIVE ADAPTATION STATUS";
            Label("Inspector shortcut", Width - Inset * 2, 17, 10, 12, Secondary, TextAnchor.MiddleRight)
                .text = "F7 · Adaptation Inspector";
            mode = Label("Mode", Width - Inset * 2, 21, 28, 16, Ink, bold: true);
            context = Label("Stable context and confirmed fatigue", Width - Inset * 2, 18, 49, 13, Secondary);
            Divider("Context divider", 72);
            applied = Label("Applied density", 236, 28, 78, 20, Ink, bold: true);
            for (int i = 0; i < segments.Length; i++)
            {
                segments[i] = Surface("Density segment", card, new Vector2(20, 6), SegmentOff);
                Place(segments[i].rectTransform, 268 + 24 * i, 90);
            }
            rule = Label("Context recommendation", Width - Inset * 2, 18, 107, 14, Ink);
            personalized = Label("Personalized recommendation", Width - Inset * 2, 18, 126, 14, Ink);
            observations = Label("Finalized valid preferences", Width - Inset * 2, 18, 144, 13, Secondary);
            changeDivider = Divider("Application divider", 130);
            transition = Label("Last density change", Width - Inset * 2, 18, 136, 13, Ink);
            timing = Label("Override and application status", Width - Inset * 2, 18, 154, 13, Secondary);
            root.gameObject.SetActive(false);
        }

        static Image Surface(string name, Transform parent, Vector2 size, Color color, bool rounded = false)
        {
            var rect = MinimalARWidgets.Rect(name, parent, size, Vector2.zero);
            var image = rect.gameObject.AddComponent<Image>();
            if (rounded)
            {
                image.sprite = MinimalARWidgets.Rounded;
                image.type = Image.Type.Sliced;
            }
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        RectTransform Divider(string name, float top)
        {
            var rect = Surface(name, card, new Vector2(Width - Inset * 2, 1),
                new Color(.65f, .67f, .76f, .32f)).rectTransform;
            Place(rect, Inset, top);
            return rect;
        }

        Text Label(string name, float width, float height, float top, int size, Color color,
            TextAnchor alignment = TextAnchor.MiddleLeft, bool bold = false)
        {
            var label = MinimalARWidgets.Text(name, card, new Vector2(width, height), Vector2.zero,
                size, color, alignment);
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            Place(label.rectTransform, Inset, top);
            return label;
        }

        static void Place(RectTransform rect, float left, float top)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            var position = new Vector2(left, -top);
            if (rect.anchoredPosition != position) rect.anchoredPosition = position;
        }

        internal bool TryGetBounds(out Rect bounds)
        {
            bounds = default;
            if (!card || !card.gameObject.activeInHierarchy) return false;
            if (boundsFrame != Time.frameCount)
            {
                card.GetWorldCorners(corners);
                var min = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
                var max = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
                boundsThisFrame = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                boundsFrame = Time.frameCount;
            }
            bounds = boundsThisFrame;
            return bounds.width > 0 && bounds.height > 0;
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
                boundsFrame = -1;
            }
            if (now >= nextRefresh)
            {
                nextRefresh = now + .125f;
                RefreshText(density, now);
            }
            float scale = Mathf.Min(1f, Screen.width * .45f / Width, Screen.height * .36f / card.rect.height);
            var size = Vector3.one * scale;
            if (card.localScale != size)
            {
                card.localScale = size;
                boundsFrame = -1;
            }
        }

        void RefreshText(InformationDensityController density, float now)
        {
            const DensityCategory category = DensityCategory.Trail;
            var state = density.ApplicationFor(category, now);
            bool adaptive = density.AllowsManualDensity;
            SetText(mode, adaptive ? "Adaptive Mode" : "Automatic Mode");
            var stable = density.StabilizedContext;
            string location = stable.TrailContext == TrailContext.Junction ? "Junction" : "Non-junction";
            string activity = stable.PhysicalActivity == PhysicalActivity.Moving ? "Moving" : "Standing still";
            string fatigue = stable.PerceivedFatigue.HasValue ? $"{stable.PerceivedFatigue}/5" : "Not reported";
            SetText(context, $"{location}  ·  {activity}  ·  Confirmed fatigue {fatigue}");
            SetText(applied, $"Applied density  {state.Applied}/5");
            for (int i = 0; i < segments.Length; i++)
            {
                var shade = i < state.Applied ? Accent : SegmentOff;
                if (segments[i].color != shade) segments[i].color = shade;
            }
            SetText(rule, $"Context recommendation (Q)  {density.RuleDensity}/5");
            personalized.gameObject.SetActive(adaptive);
            observations.gameObject.SetActive(adaptive);
            if (adaptive)
            {
                var estimate = density.PreferenceEstimateFor(category);
                var result = density.OptimizationResult;
                string recommendation = result == null ? "—" :
                    $"{result.SelectedLevel}/5" + (result.SelectedLevel == density.RuleDensity ? " · agrees with context" : "");
                SetText(personalized, $"Personalized (D*)  {recommendation}");
                SetText(observations, $"Finalized valid observations  {estimate.StoredCount}");
            }

            float dividerTop = adaptive ? 169 : 131;
            Place(changeDivider, Inset, dividerTop);
            var last = density.log ? density.log.DecisionHistory.LatestAppliedChange : null;
            SetText(transition, last.HasValue
                ? $"Latest change  {last.Value.Previous} → {last.Value.Next}  ·  {TransitionReason(last.Value)}"
                : "Latest change  ·  No density transition yet");
            float bottom = PlaceContent(transition, dividerTop + 6f);
            string application = adaptive ? ApplicationStatus(state, density.OverrideExpirationReason) : "";
            timing.gameObject.SetActive(application.Length > 0);
            if (timing.gameObject.activeSelf)
            {
                SetText(timing, application);
                bottom = PlaceContent(timing, bottom + 3f);
            }
            var dimensions = new Vector2(Width, bottom + 10f);
            if (card.sizeDelta != dimensions)
            {
                card.sizeDelta = dimensions;
                boundsFrame = -1;
            }
        }

        static string TransitionReason(DensityHistoryEntry change) =>
            change.Kind == "Manual correction" ? "Manual adjustment" : change.Reason;

        static string ApplicationStatus(DensityApplicationSnapshot state, string overrideEnd)
        {
            string status = state.Manual.HasValue && state.OverrideRemaining > 0f
                ? $"Manual override · level {state.Manual} · {Mathf.CeilToInt(state.OverrideRemaining)} s remaining"
                : overrideEnd != null && state.OverrideRemaining <= 0f ? $"Override ended · {overrideEnd}" : "";
            if (state.Pending.HasValue)
            {
                string pending = $"Pending recommendation  {state.Pending}/5";
                if (state.DecisionReason == "Automatic cooldown")
                    pending += $" · cooldown {Mathf.CeilToInt(state.CooldownRemaining)} s";
                else if (state.DecisionReason == "Context stabilizing")
                    pending += " · context stabilizing";
                status = status.Length == 0 ? pending : status + "\n" + pending;
            }
            return status;
        }

        static float PlaceContent(Text label, float top)
        {
            var rect = label.rectTransform;
            Place(rect, Inset, top);
            float height = Mathf.Max(17f, Mathf.Ceil(label.preferredHeight));
            if (rect.sizeDelta.y != height) rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
            return top + height;
        }

        static void SetText(Text label, string value)
        {
            if (label.text != value) label.text = value;
        }
    }
}

using System;
using AdaptiveAR.Exploration;
using UnityEngine;
using UnityEngine.UI;

namespace AdaptiveAR.Spatial
{
    // Owned by the input router. Sections read cached runtime state and update retained controls.
    internal sealed partial class AdaptationInspector
    {
        const float HeaderHeight = 64f;
        const float ContentHeight = 298f;
        const float Margin = 12f;
        static readonly Color Ink = new Color(.93f, .96f, .98f);
        static readonly Color Secondary = new Color(.70f, .76f, .81f);
        static readonly Color Border = new Color(.27f, .33f, .39f);
        static readonly Color EnvironmentAccent = new Color(.58f, .77f, .65f);
        static readonly Color TrailAccent = new Color(.61f, .73f, .91f);

        readonly InformationDensityController density;
        readonly DestinationNavigation navigation;
        readonly Canvas canvas;
        readonly RectTransform panel, viewport, content, contextPage;
        readonly Text status;
        readonly RectTransform scrollTrack, scrollThumb;
        readonly InspectorControl contextTab, learningTab, optimizationTab, applicationTab;
        readonly LearningSection learning;
        readonly OptimizationSection optimization;
        readonly ApplicationSection application;
        readonly Action<float>[] refreshSections;
        enum Page { Unset, Context, Learning, Optimization, Application }
        bool requested;
        Page page;
        float contentHeight = ContentHeight;
        float nextRefresh, scroll;

        internal AdaptationInspector(Transform owner, InformationDensityController density, DestinationNavigation navigation)
        {
            this.density = density;
            this.navigation = navigation;
            var root = MinimalARWidgets.Rect("Adaptation Inspector overlay", owner, Vector2.zero, Vector2.zero);
            canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            root.gameObject.SetActive(false);

            panel = MinimalARWidgets.Rect("Adaptation Inspector", root, Vector2.zero, Vector2.zero);
            panel.anchorMin = panel.anchorMax = new Vector2(1f, 0f);
            panel.pivot = new Vector2(1f, 0f);
            panel.anchoredPosition = new Vector2(-Margin, Margin);
            Fill(panel, new Color(.052f, .067f, .084f, .96f));

            var title = Label(panel, "Adaptation Inspector", 8f, 25f, 20, Ink);
            title.fontStyle = FontStyle.Bold;
            var shortcut = Label(panel, "F7 close", 8f, 25f, 13, Secondary, TextAnchor.MiddleRight);
            shortcut.rectTransform.anchorMin = new Vector2(.70f, 1f);
            status = Label(panel, "", 34f, 18f, 13, Ink);
            contextTab = new InspectorControl(panel, "Context & Rules", 0f, .25f, 49f, 15f, 11);
            learningTab = new InspectorControl(panel, "Preference Memory", .25f, .52f, 49f, 15f, 11);
            optimizationTab = new InspectorControl(panel, "Optimization", .52f, .75f, 49f, 15f, 11);
            applicationTab = new InspectorControl(panel, "Applied Density", .75f, 1f, 49f, 15f, 11);
            var interaction = Label(panel, "Left Alt · click & scroll", 34f, 15f, 11, Secondary, TextAnchor.MiddleRight);
            interaction.rectTransform.anchorMin = new Vector2(.59f, 1f);

            viewport = Box(panel, "Section viewport", 0f, 1f, HeaderHeight, ContentHeight, Margin);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Box(viewport, "Sections", 0f, 1f, 0f, ContentHeight);
            scrollTrack = Box(panel, "Scroll position", 1f, 1f, HeaderHeight, 0f);
            scrollTrack.pivot = new Vector2(1f, 1f);
            scrollTrack.anchoredPosition = new Vector2(-5f, -HeaderHeight);
            Fill(scrollTrack, new Color(.22f, .27f, .32f));
            scrollThumb = Box(scrollTrack, "Visible range", 0f, 1f, 0f, 0f);
            Fill(scrollThumb, Secondary);

            contextPage = Box(content, "Context and rule sections", 0f, 1f, 0f, ContentHeight);
            refreshSections = new[] { BuildContextSection(), BuildRuleSection() };
            learning = new LearningSection(content, density);
            optimization = new OptimizationSection(content, density);
            application = new ApplicationSection(content, density);
            ShowPage(Page.Context);
        }

        internal void Toggle()
        {
            requested = !requested;
            if (requested) nextRefresh = 0f;
        }

        internal void Close()
        {
            requested = false;
            if (canvas) canvas.gameObject.SetActive(false);
        }

        internal bool Contains(Vector2 screenPosition) =>
            canvas && canvas.isActiveAndEnabled && RectTransformUtility.RectangleContainsScreenPoint(panel, screenPosition);

        internal void Refresh(bool available, float now)
        {
            bool visible = requested && available;
            if (canvas.gameObject.activeSelf != visible)
            {
                canvas.gameObject.SetActive(visible);
                if (visible) nextRefresh = 0f;
            }
            if (!visible || now < nextRefresh) return;
            nextRefresh = now + .125f;

            bool adaptive = density.mode == HikingExperimentMode.Adaptive;
            if (page == Page.Learning) contentHeight = learning.Refresh(adaptive);
            else if (page == Page.Optimization) contentHeight = optimization.Refresh(adaptive);
            else if (page == Page.Application) contentHeight = application.Refresh(adaptive, now);
            else foreach (var refresh in refreshSections) refresh(now);
            Layout();

            string session = navigation.Completed ? "Arrived" : "Hike active";
            status.text = (adaptive ? "Adaptive Mode" : "Automatic Mode") + "  ·  " + session;
            status.color = adaptive ? new Color(.72f, .89f, .83f) : new Color(.80f, .86f, .98f);
        }

        void Layout()
        {
            // Reserve upper HUD space and the central off-trail warning on narrow screens.
            float width = Mathf.Min(Screen.width - 2f * Margin, Mathf.Clamp(Screen.width * .34f, 300f, 640f));
            float availableHeight = Screen.height * .55f;
            if (navigation.OffTrail && Screen.width * .5f - width - Margin < 212f)
                availableHeight = Screen.height * .22f - 35f;
            float bodyHeight = Mathf.Clamp(availableHeight - HeaderHeight - 2f * Margin, 0f, contentHeight);
            panel.sizeDelta = new Vector2(width, HeaderHeight + bodyHeight + Margin);
            viewport.sizeDelta = new Vector2(-2f * Margin, bodyHeight);
            PositionContent(scroll);
        }

        void ShowPage(Page selected)
        {
            if (page == selected) return;
            page = selected;
            contextPage.gameObject.SetActive(page == Page.Context);
            learning.Root.gameObject.SetActive(page == Page.Learning);
            optimization.Root.gameObject.SetActive(page == Page.Optimization);
            application.Root.gameObject.SetActive(page == Page.Application);
            contextTab.Show("Context & Rules", page == Page.Context, Secondary);
            learningTab.Show("Preferences", page == Page.Learning, Secondary);
            optimizationTab.Show("Optimization", page == Page.Optimization, Secondary);
            applicationTab.Show("Applied Density", page == Page.Application, Secondary);
            contentHeight = ContentHeight;
            scroll = 0f;
            nextRefresh = 0f;
        }

        internal void Click(Vector2 point, float now)
        {
            if (contextTab.Contains(point)) ShowPage(Page.Context);
            else if (learningTab.Contains(point)) ShowPage(Page.Learning);
            else if (optimizationTab.Contains(point)) ShowPage(Page.Optimization);
            else if (applicationTab.Contains(point)) ShowPage(Page.Application);
            else
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(viewport, point)) return;
                bool handled = page == Page.Learning && learning.Click(point) ||
                    page == Page.Optimization && optimization.Click(point);
                if (page == Page.Application)
                {
                    handled = application.Click(point, out float? jump);
                    if (jump.HasValue) PositionContent(jump.Value);
                }
                if (!handled) return;
                nextRefresh = 0f;
            }
            Refresh(true, now);
        }

        internal void Scroll(float wheel)
        {
            if (wheel != 0f) PositionContent(scroll - Mathf.Sign(wheel) * 34f);
        }

        void PositionContent(float position)
        {
            float visibleHeight = viewport.rect.height;
            float range = Mathf.Max(0f, contentHeight - visibleHeight);
            scroll = Mathf.Clamp(position, 0f, range);
            content.anchoredPosition = new Vector2(0f, scroll);
            bool showScroll = range > 0f && visibleHeight > 0f;
            scrollTrack.gameObject.SetActive(showScroll);
            if (!showScroll) return;
            scrollTrack.sizeDelta = new Vector2(3f, visibleHeight);
            float thumbHeight = Mathf.Min(visibleHeight, Mathf.Max(12f, visibleHeight * visibleHeight / contentHeight));
            scrollThumb.sizeDelta = new Vector2(0f, thumbHeight);
            scrollThumb.anchoredPosition = new Vector2(0f, -scroll / range * (visibleHeight - thumbHeight));
        }

        Action<float> BuildContextSection()
        {
            Heading(contextPage, "01  Context Detection", 0f);
            var trail = Label(contextPage, "", 24f, 19f, 14, Ink);
            var rawTrail = Label(contextPage, "", 43f, 17f, 12, Secondary);
            var activity = Label(contextPage, "", 66f, 19f, 14, Ink);
            var rawActivity = Label(contextPage, "", 85f, 17f, 12, Secondary);
            var fatigue = Label(contextPage, "", 103f, 19f, 14, Ink);
            var fatigueLevels = new Levels(Box(contextPage, "Fatigue scale", .68f, 1f, 107f, 12f), Secondary);

            return now =>
            {
                var stable = density.StabilizedContext;
                var raw = density.DetectedContext;
                trail.text = "Trail context   " + TrailName(stable.TrailContext);
                rawTrail.text = RawText(TrailName(raw.TrailContext), density.JunctionStabilizationRemaining(now));
                float speed = navigation.motor ? navigation.motor.MeasuredHorizontalSpeed : 0f;
                activity.text = $"Activity   {ActivityName(stable.PhysicalActivity)}  ·  {speed:0.00} m/s";
                rawActivity.text = RawText(ActivityName(raw.PhysicalActivity), density.ActivityStabilizationRemaining(now));
                fatigue.text = "Confirmed fatigue   " + (stable.PerceivedFatigue.HasValue ? $"{stable.PerceivedFatigue}/5" : "Unset");
                fatigueLevels.Show(stable.PerceivedFatigue ?? 0);
            };
        }

        Action<float> BuildRuleSection()
        {
            Heading(contextPage, "02  Rule-Based Recommendations", 125f);
            var environment = new RuleColumn(Box(contextPage, "Environment density", 0f, .5f, 148f, 149f, 2f),
                "Environment", MinimalARWidgets.EnvironmentSurface(1f), EnvironmentAccent);
            var trail = new RuleColumn(Box(contextPage, "Trail density", .5f, 1f, 148f, 149f, 2f),
                "Trail", MinimalARWidgets.TrailSurface(1f), TrailAccent);
            return _ =>
            {
                environment.Show(density.RecommendationFor(DensityCategory.Environment));
                trail.Show(density.RecommendationFor(DensityCategory.Trail));
            };
        }

        static void Heading(RectTransform parent, string label, float top)
        {
            Fill(Box(parent, "Section divider", 0f, 1f, top, 1f), Border);
            Label(parent, label, top + 2f, 21f, 15, Ink).fontStyle = FontStyle.Bold;
        }

        static string RawText(string value, float? remaining) => remaining.HasValue
            ? $"Raw: {value}  ·  Pending {remaining.Value:0.0}s" : $"Raw: {value}";

        static string TrailName(TrailContext state) => state == TrailContext.Junction ? "Junction" : "Non-junction";
        static string ActivityName(PhysicalActivity state) => state == PhysicalActivity.Moving ? "Moving" : "Standing still";

        static RectTransform Box(Transform parent, string name, float left, float right, float top, float height, float inset = 0f)
        {
            var box = MinimalARWidgets.Rect(name, parent, Vector2.zero, Vector2.zero);
            box.anchorMin = new Vector2(left, 1f);
            box.anchorMax = new Vector2(right, 1f);
            box.pivot = new Vector2(.5f, 1f);
            box.sizeDelta = new Vector2(-2f * inset, height);
            box.anchoredPosition = new Vector2(0f, -top);
            return box;
        }

        static Text Label(RectTransform parent, string value, float top, float height, int size, Color color,
            TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var label = MinimalARWidgets.Text(value, parent, Vector2.zero, Vector2.zero, size, color, alignment);
            var rect = label.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, 1f);
            rect.sizeDelta = new Vector2(-2f * Margin, height);
            rect.anchoredPosition = new Vector2(0f, -top);
            label.text = value;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            return label;
        }

        static Image Fill(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            return image;
        }

        sealed class Levels
        {
            readonly Image[] cells = new Image[5];
            readonly Color accent;

            internal Levels(RectTransform parent, Color accent)
            {
                this.accent = accent;
                for (int i = 0; i < cells.Length; i++)
                    cells[i] = Fill(Box(parent, $"Level {i + 1}", i / 5f, (i + 1) / 5f, 0f, 10f, 1f), Border);
            }

            internal void Show(int level)
            {
                for (int i = 0; i < cells.Length; i++)
                    cells[i].color = i < level ? accent : Border;
            }
        }

        sealed class RuleColumn
        {
            readonly Text[] values = new Text[5];
            readonly Text level;
            readonly Levels levels;
            DensityRecommendation previous;
            bool initialized;

            internal RuleColumn(RectTransform root, string category, Color surface, Color accent)
            {
                Fill(root, surface);
                Label(root, category, 4f, 19f, 15, accent).fontStyle = FontStyle.Bold;
                Label(root, "Information Density", 21f, 17f, 12, Secondary);
                string[] names = { "Baseline", "Trail context", "Activity", "Fatigue", "Unclamped sum" };
                for (int i = 0; i < names.Length; i++)
                {
                    Label(root, names[i], 38f + i * 15f, 15f, 12, Secondary);
                    values[i] = Label(root, "", 38f + i * 15f, 15f, 12, Ink, TextAnchor.MiddleRight);
                }
                level = Label(root, "", 114f, 18f, 13, accent);
                levels = new Levels(Box(root, "Density scale", 0f, 1f, 132f, 10f, Margin), accent);
            }

            internal void Show(DensityRecommendation value)
            {
                if (initialized && previous.Equals(value)) return;
                previous = value;
                initialized = true;
                values[0].text = value.baseline.ToString();
                values[1].text = Signed(value.junctionModifier);
                values[2].text = Signed(value.activityModifier);
                values[3].text = Signed(value.fatigueModifier);
                values[4].text = value.sum.ToString();
                level.text = $"Clamped level   {value.level}/5";
                levels.Show(value.level);
            }

            static string Signed(int value) => value.ToString("+0;-0;0");
        }
    }
}

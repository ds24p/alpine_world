using AdaptiveAR.Exploration;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace AdaptiveAR.Spatial
{
    [DefaultExecutionOrder(200)] public sealed class ARInputRouter : MonoBehaviour, IHikingInputGate
    {
        public HikingFirstPersonController motor;
        public HeadDirectedTargeting targeting;
        public RouteDetailCard details;
        public DestinationNavigation navigation;
        public EnvironmentalGazeTargeting environment;
        readonly Image[] reticleStrokes = new Image[4];
        GameObject gazeReticle;
        AdaptationInspector inspector;
        AdaptationStatusPanel statusPanel;
        InformationDensityController density;
        bool altWasHeld;

        void Awake() => density = GetComponent<InformationDensityController>();
        int hudTransitionFrame = -1;
        int inspectorPointerFrame = -1;
        public bool HudInteractionActive { get; private set; }
        public bool HudTransitionThisFrame => hudTransitionFrame == Time.frameCount;
        UnifiedInformationPresenter Presenter => environment ? environment.information : null;

        public bool SuppressGameplayInput()
        {
            var keyboard = Keyboard.current;
            bool held = keyboard != null && keyboard.leftAltKey.isPressed;
            bool pressed = held && !altWasHeld;
            altWasHeld = held;
            bool allowed = Application.isFocused && navigation && navigation.Started &&
                !navigation.ModalOpen && !navigation.ComparisonOpen && motor && motor.isActiveAndEnabled && Presenter;
            bool escape = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            if (HudInteractionActive)
            {
                if (!held || !allowed || escape) EndHudInteraction(allowed && !escape);
            }
            else if (pressed && allowed && !escape && Cursor.lockState == CursorLockMode.Locked)
            {
                HudInteractionActive = true;
                hudTransitionFrame = Time.frameCount;
                motor.ReleaseCursor();
            }
            return HudInteractionActive || HudTransitionThisFrame;
        }

        void EndHudInteraction(bool captureCursor)
        {
            HudInteractionActive = false;
            hudTransitionFrame = Time.frameCount;
            if (Presenter) Presenter.ShowHudHover(UnifiedInformationPresenter.HudPanel.None);
            if (captureCursor) motor.CaptureCursor();
        }

        internal UnifiedInformationPresenter.HudPanel PointerHudTarget()
        {
            if (!HudInteractionActive || HudTransitionThisFrame || !Presenter || Mouse.current == null ||
                inspectorPointerFrame == Time.frameCount || PointerOverInspector)
                return UnifiedInformationPresenter.HudPanel.None;
            return Presenter.HudPanelAt(Mouse.current.position.ReadValue());
        }

        internal bool PointerOverInspector => inspector != null && Mouse.current != null &&
            inspector.Contains(Mouse.current.position.ReadValue());

        void UpdateInspector(Keyboard keys)
        {
            bool available = navigation && navigation.Started && !navigation.ModalOpen && !navigation.ComparisonOpen;
            if (available && Application.isFocused && keys != null && keys.f7Key.wasPressedThisFrame)
            {
                if (inspector == null && TryGetComponent<InformationDensityController>(out var density))
                    inspector = new AdaptationInspector(transform, density, navigation);
                inspector?.Toggle();
            }
            if (inspector == null) return;
            inspector.Refresh(available, Time.unscaledTime);
            if (HudInteractionActive && !HudTransitionThisFrame && PointerOverInspector)
            {
                inspectorPointerFrame = Time.frameCount;
                var mouse = Mouse.current;
                inspector.Scroll(mouse.scroll.ReadValue().y);
                if (mouse.leftButton.wasPressedThisFrame)
                    inspector.Click(mouse.position.ReadValue(), Time.unscaledTime);
            }
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && HudInteractionActive) EndHudInteraction(false);
        }

        void LateUpdate()
        {
            bool suppressGameplayInput = SuppressGameplayInput();
            UpdateGazeReticle();
            var keys=Keyboard.current;
            UpdateInspector(keys);
            if (density && navigation && navigation.Started && !navigation.Completed && !navigation.ModalOpen &&
                !navigation.ComparisonOpen && !(details && details.IsOpen) &&
                !(navigation.TrailState && navigation.TrailState.WarningDisplayed))
            {
                if (statusPanel == null) statusPanel = new AdaptationStatusPanel(transform);
                statusPanel.Refresh(density, Time.unscaledTime);
            }
            else statusPanel?.Hide();
            if(keys==null||navigation&&navigation.ModalOpen)return;
            if (HudInteractionActive)
            {
                var target = PointerHudTarget();
                Presenter.ShowHudHover(target);
                if (target == UnifiedInformationPresenter.HudPanel.Weather && Mouse.current.leftButton.wasPressedThisFrame ||
                    !HudTransitionThisFrame && keys.hKey.wasPressedThisFrame)
                    Presenter.InspectWeather();
                return;
            }
            if (suppressGameplayInput)
            {
                if (keys.escapeKey.wasPressedThisFrame) HandleEscape();
                return;
            }
            if(details.EnvironmentId!=null){if(keys.rightArrowKey.wasPressedThisFrame)details.PageEnvironment(1);if(keys.leftArrowKey.wasPressedThisFrame)details.PageEnvironment(-1);}
            if(environment&&navigation.Started&&!navigation.ComparisonOpen&&keys.hKey.wasPressedThisFrame){environment.information.InspectWeather();return;}
            if(navigation&&navigation.ComparisonOpen){if(keys.digit1Key.wasPressedThisFrame){navigation.ContinueSelected();return;}if(keys.digit2Key.wasPressedThisFrame){navigation.ViewAlternative();return;}if(keys.digit3Key.wasPressedThisFrame){navigation.AcceptAlternative();return;}}
            if(navigation&&keys.rKey.wasPressedThisFrame&&details.IsOpen&&details.Selected!=null){string edge=details.Selected.edgeId;details.Close();navigation.ChooseBranch(edge);return;}
            if(navigation&&keys.vKey.wasPressedThisFrame){navigation.RequestComparison();return;}
            if(keys.escapeKey.wasPressedThisFrame){HandleEscape();return;}
            if(keys.eKey.wasPressedThisFrame&&Cursor.lockState==CursorLockMode.Locked){if(details.IsOpen){details.Recenter();if(details.EnvironmentId!=null)navigation.log.RecordOnDemand("ENVIRONMENT_DETAIL_RECENTER",details.EnvironmentId,details.EnvironmentCategory.ToString(),null);else if(navigation)navigation.DetailRecentered();}else SelectTarget();}
        }
        // Hold one explicit fallback key when a category has no visible annotation.
        public DensityCategory? ResolveDensityTarget()
        {
            if (!density || !density.AllowsManualDensity || HudInteractionActive || HudTransitionThisFrame ||
                !navigation || !navigation.Started ||
                navigation.ModalOpen || Cursor.lockState != CursorLockMode.Locked)
                return null;
            var keyboard = Keyboard.current;
            bool selectEnvironment = keyboard != null && keyboard.zKey.isPressed;
            bool selectTrail = keyboard != null && keyboard.xKey.isPressed;
            if (selectEnvironment && selectTrail) return null;
            if (selectEnvironment) return DensityCategory.Environment;
            if (selectTrail) return DensityCategory.Trail;
            return ResolveGazeAnnotation();
        }

        DensityCategory? ResolveGazeAnnotation()
        {
            if (targeting && targeting.Target != null && targeting.Target.visible) return DensityCategory.Trail;
            if (environment && environment.CanInspect && environment.Target != null && environment.Target.panel.gameObject.activeSelf)
                return DensityCategory.Environment;
            return null;
        }

        void UpdateGazeReticle()
        {
            bool visible = !HudInteractionActive && navigation && navigation.Started && !navigation.ModalOpen &&
                !navigation.ComparisonOpen && Application.isFocused && Cursor.lockState == CursorLockMode.Locked;
            if (!visible)
            {
                if (gazeReticle) gazeReticle.SetActive(false);
                return;
            }

            // The overlay can survive a script reload while the readonly stroke cache is reset.
            if (!HasCompleteGazeReticle())
            {
                if (gazeReticle)
                {
                    gazeReticle.SetActive(false);
                    Destroy(gazeReticle);
                }
                gazeReticle = new GameObject("Gaze reticle overlay", typeof(RectTransform), typeof(Canvas));
                gazeReticle.transform.SetParent(transform, false);
                var canvas = gazeReticle.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.pixelPerfect = true;
                for (int i = 0; i < reticleStrokes.Length; i++)
                {
                    var rect = MinimalARWidgets.Rect("Reticle stroke", gazeReticle.transform, Vector2.zero, Vector2.zero);
                    reticleStrokes[i] = rect.gameObject.AddComponent<Image>();
                    reticleStrokes[i].raycastTarget = false;
                }
            }

            bool hasTarget = !details.IsOpen && ResolveGazeAnnotation().HasValue;
            float length = hasTarget ? 6f : 4f;
            float offset = 2f + length * .5f;
            Color color = hasTarget ? new Color(.32f, 1f, .87f, .95f) : new Color(1f, 1f, 1f, .65f);
            for (int i = 0; i < reticleStrokes.Length; i++)
            {
                bool horizontal = i < 2;
                float position = i % 2 == 0 ? -offset : offset;
                var stroke = reticleStrokes[i];
                stroke.rectTransform.sizeDelta = horizontal ? new Vector2(length, 2f) : new Vector2(2f, length);
                stroke.rectTransform.anchoredPosition = horizontal ? new Vector2(position, 0f) : new Vector2(0f, position);
                stroke.color = color;
            }
            gazeReticle.SetActive(true);
        }

        bool HasCompleteGazeReticle()
        {
            if (!gazeReticle) return false;
            foreach (var stroke in reticleStrokes)
                if (!stroke) return false;
            return true;
        }

        void OnDisable()
        {
            if (HudInteractionActive) EndHudInteraction(false);
            if (gazeReticle) gazeReticle.SetActive(false);
            inspector?.Close();
            statusPanel?.Hide();
        }
        public bool SelectTarget(){if(targeting.Target!=null){details.Open(targeting.Target.data);return true;}return environment&&environment.SelectTarget();}
        public void HandleEscape(){if(navigation&&navigation.ComparisonOpen)navigation.ContinueSelected();else if(details.IsOpen)details.Close();else motor.ReleaseCursor();}
    }
}

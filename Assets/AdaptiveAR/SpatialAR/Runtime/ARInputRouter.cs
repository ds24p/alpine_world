using AdaptiveAR.Exploration;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace AdaptiveAR.Spatial
{
    [DefaultExecutionOrder(200)] public sealed class ARInputRouter : MonoBehaviour, IHikingInputGate, IHikingPointerInput
    {
        public HikingFirstPersonController motor;
        public HeadDirectedTargeting targeting;
        public RouteDetailCard details;
        public DestinationNavigation navigation;
        public EnvironmentalGazeTargeting environment;
        [SerializeField, Min(.1f)] float crosshairSizeScale = 1.3f;
        readonly Image[] reticleStrokes = new Image[4];
        GameObject gazeReticle;
        AdaptationInspector inspector;
        AdaptationStatusPanel statusPanel;
        InformationDensityController density;
        bool altWasHeld;
        bool applicationPaused;

        void Awake() => density = GetComponent<InformationDensityController>();
        int hudTransitionFrame = -1;
        int inspectorPointerFrame = -1;
        public bool HudInteractionActive { get; private set; }
        public bool HudTransitionThisFrame => hudTransitionFrame == Time.frameCount;
        UnifiedInformationPresenter Presenter => environment ? environment.information : null;
        Camera PointerCamera => targeting && targeting.presentation ? targeting.presentation.viewer : Presenter ? Presenter.viewer : null;
        bool GameplayBlocked => applicationPaused || Time.timeScale <= 0f ||
            (navigation && (navigation.ModalOpen || navigation.ComparisonOpen));

        public bool TryGetGameplayViewport(out Rect viewport)
        {
            var camera = PointerCamera;
            viewport = camera ? camera.pixelRect : default;
            return camera && viewport.width > 0f && viewport.height > 0f && Application.isFocused && !GameplayBlocked &&
                (!navigation || navigation.Started) &&
                motor && motor.isActiveAndEnabled && !(details && details.IsOpen) &&
                !HudInteractionActive && !HudTransitionThisFrame && Cursor.lockState == CursorLockMode.Locked;
        }

        public bool TryGetPointerRay(Camera camera, out Ray ray)
        {
            ray = default;
            if (!camera || !TryGetGameplayViewport(out var viewport)) return false;
            Vector2 point = motor.PointerScreenPosition(viewport);
            if (IsPointerOverHud(point) || IsPointerOverStatus(point)) return false;
            ray = camera.ScreenPointToRay(point);
            return true;
        }

        public bool SuppressGameplayInput()
        {
            var keyboard = Keyboard.current;
            bool held = keyboard != null && keyboard.leftAltKey.isPressed;
            bool pressed = held && !altWasHeld;
            altWasHeld = held;
            bool allowed = Application.isFocused && !GameplayBlocked && navigation && navigation.Started &&
                motor && motor.isActiveAndEnabled && Presenter;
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
                var camera = PointerCamera;
                if (camera && Mouse.current != null)
                    Mouse.current.WarpCursorPosition(motor.PointerScreenPosition(camera.pixelRect));
            }
            return GameplayBlocked || HudInteractionActive || HudTransitionThisFrame;
        }

        void EndHudInteraction(bool captureCursor)
        {
            HudInteractionActive = false;
            hudTransitionFrame = Time.frameCount;
            if (Presenter) Presenter.ShowHudHover(UnifiedInformationPresenter.HudPanel.None);
            if (captureCursor)
            {
                var camera = PointerCamera;
                if (camera && Mouse.current != null)
                    motor.SyncPointerToScreen(Mouse.current.position.ReadValue(), camera.pixelRect);
                motor.CaptureCursor();
            }
        }

        internal UnifiedInformationPresenter.HudPanel PointerHudTarget()
        {
            if (!Presenter || !Application.isFocused || GameplayBlocked || HudTransitionThisFrame || !navigation ||
                !navigation.Started || details && details.IsOpen)
                return UnifiedInformationPresenter.HudPanel.None;
            if (HudInteractionActive)
                return Mouse.current != null && inspectorPointerFrame != Time.frameCount && !PointerOverInspector
                    ? Presenter.HudPanelAt(Mouse.current.position.ReadValue())
                    : UnifiedInformationPresenter.HudPanel.None;
            return TryGetGameplayViewport(out var viewport)
                ? Presenter.HudPanelAt(motor.PointerScreenPosition(viewport))
                : UnifiedInformationPresenter.HudPanel.None;
        }

        public bool IsPointerOverHud(Vector2 point) =>
            Presenter && Presenter.HudPanelAt(point) != UnifiedInformationPresenter.HudPanel.None;

        bool OpenHudTarget(UnifiedInformationPresenter.HudPanel target) => target switch
        {
            UnifiedInformationPresenter.HudPanel.Navigation => Presenter.InspectNavigation(),
            UnifiedInformationPresenter.HudPanel.Weather => Presenter.InspectWeather(),
            _ => false
        };

        bool HudDetailRequested(Keyboard keys) => keys?.eKey.wasPressedThisFrame == true ||
            Mouse.current?.leftButton.wasPressedThisFrame == true;

        internal bool TryGetStatusPanelBounds(out Rect bounds)
        {
            bounds = default;
            return ShouldShowStatus && statusPanel != null && statusPanel.TryGetBounds(out bounds);
        }

        bool IsPointerOverStatus(Vector2 screenPosition) =>
            TryGetStatusPanelBounds(out var bounds) && bounds.Contains(screenPosition);

        bool ShouldShowStatus => density && navigation && navigation.Started && !navigation.Completed &&
            !navigation.ModalOpen && !navigation.ComparisonOpen && !(details && details.IsOpen) &&
            !(navigation.TrailState && navigation.TrailState.WarningDisplayed);

        void Update()
        {
            if (ShouldShowStatus)
            {
                if (statusPanel == null) statusPanel = new AdaptationStatusPanel(transform);
                statusPanel.Refresh(density, Time.unscaledTime);
            }
            else statusPanel?.Hide();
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
            if (focused) return;
            altWasHeld = Keyboard.current != null && Keyboard.current.leftAltKey.isPressed;
            if (HudInteractionActive) EndHudInteraction(false);
            if (gazeReticle) gazeReticle.SetActive(false);
        }

        void OnApplicationPause(bool paused) => applicationPaused = paused;

        void LateUpdate()
        {
            bool suppressGameplayInput = SuppressGameplayInput();
            UpdateGazeReticle();
            var keys=Keyboard.current;
            UpdateInspector(keys);
            var hudTarget = PointerHudTarget();
            if (Presenter) Presenter.ShowHudHover(hudTarget);
            if(!Application.isFocused||applicationPaused||Time.timeScale<=0f||keys==null||navigation&&navigation.ModalOpen)return;
            if (HudInteractionActive)
            {
                if (inspectorPointerFrame != Time.frameCount && HudDetailRequested(keys) && OpenHudTarget(hudTarget)) return;
                if (!HudTransitionThisFrame && keys.hKey.wasPressedThisFrame) Presenter.InspectWeather();
                return;
            }
            if(navigation&&navigation.ComparisonOpen){if(keys.digit1Key.wasPressedThisFrame){navigation.ContinueSelected();return;}if(keys.digit2Key.wasPressedThisFrame){navigation.ViewAlternative();return;}if(keys.digit3Key.wasPressedThisFrame){navigation.AcceptAlternative();return;}if(keys.escapeKey.wasPressedThisFrame)HandleEscape();return;}
            if (suppressGameplayInput)
            {
                if (keys.escapeKey.wasPressedThisFrame) HandleEscape();
                return;
            }
            if(details.EnvironmentId!=null){if(keys.rightArrowKey.wasPressedThisFrame)details.PageEnvironment(1);if(keys.leftArrowKey.wasPressedThisFrame)details.PageEnvironment(-1);}
            if(environment&&navigation.Started&&!navigation.ComparisonOpen&&keys.hKey.wasPressedThisFrame){environment.information.InspectWeather();return;}
            if(navigation&&keys.rKey.wasPressedThisFrame&&details.IsOpen&&details.Selected!=null){string edge=details.Selected.edgeId;details.Close();navigation.ChooseBranch(edge);return;}
            if(navigation&&keys.vKey.wasPressedThisFrame){navigation.RequestComparison();return;}
            if(keys.escapeKey.wasPressedThisFrame){HandleEscape();return;}
            if (Mouse.current?.leftButton.wasPressedThisFrame == true && OpenHudTarget(hudTarget)) return;
            if(keys.eKey.wasPressedThisFrame&&Cursor.lockState==CursorLockMode.Locked){if(details.IsOpen){details.Recenter();if(details.EnvironmentId!=null)navigation.log.RecordOnDemand("ENVIRONMENT_DETAIL_RECENTER",details.EnvironmentId,details.EnvironmentCategory.ToString(),null);else if(navigation)navigation.DetailRecentered();}else SelectTarget();}
        }
        // Hold one explicit fallback key when a category has no visible annotation.
        public DensityCategory? ResolveDensityTarget()
        {
            if (!density || !density.AllowsManualDensity || !navigation) return null;
            var keyboard = Keyboard.current;
            var hud = PointerHudTarget();
            if (hud != UnifiedInformationPresenter.HudPanel.None)
            {
                if (HudDetailRequested(keyboard) || keyboard?.hKey.wasPressedThisFrame == true) return null;
                return hud == UnifiedInformationPresenter.HudPanel.Navigation ? DensityCategory.Trail : DensityCategory.Environment;
            }
            if (!TryGetGameplayViewport(out var viewport) || IsPointerOverStatus(motor.PointerScreenPosition(viewport)) ||
                keyboard?.hKey.wasPressedThisFrame == true ||
                keyboard?.eKey.wasPressedThisFrame == true) return null;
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
            if (!TryGetGameplayViewport(out var viewport))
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

            bool hasTarget = IsPointerOverHud(motor.PointerScreenPosition(viewport)) || ResolveGazeAnnotation().HasValue;
            Vector2 point = motor.PointerScreenPosition(viewport);
            Vector2 normalized = new Vector2(point.x / Mathf.Max(1, Screen.width), point.y / Mathf.Max(1, Screen.height));
            float length = (hasTarget ? 6f : 4f) * crosshairSizeScale;
            float offset = 2f * crosshairSizeScale + length * .5f;
            Color color = hasTarget ? new Color(.32f, 1f, .87f, .95f) : new Color(1f, 1f, 1f, .65f);
            for (int i = 0; i < reticleStrokes.Length; i++)
            {
                bool horizontal = i < 2;
                float position = i % 2 == 0 ? -offset : offset;
                var stroke = reticleStrokes[i];
                stroke.rectTransform.anchorMin = stroke.rectTransform.anchorMax = normalized;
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
        public bool SelectTarget(){if(!TryGetGameplayViewport(out var viewport)||IsPointerOverStatus(motor.PointerScreenPosition(viewport)))return false;if(OpenHudTarget(PointerHudTarget()))return true;if(targeting&&targeting.Target!=null){details.Open(targeting.Target.data);return true;}return environment&&environment.SelectTarget();}
        public void HandleEscape(){if(navigation&&navigation.ComparisonOpen)navigation.ContinueSelected();else if(details.IsOpen)details.Close();else motor.ReleaseCursor();}
    }
}

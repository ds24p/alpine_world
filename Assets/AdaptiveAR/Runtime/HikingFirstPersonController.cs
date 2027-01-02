using UnityEngine;
using UnityEngine.InputSystem;

namespace AdaptiveAR.Exploration
{
    public enum PhysicalActivity { StandingStill, Moving }

    public interface IHikingInputGate
    {
        bool SuppressGameplayInput();
    }

    public interface IHikingPointerInput
    {
        bool TryGetGameplayViewport(out Rect viewport);
        bool IsPointerOverHud(Vector2 screenPosition);
    }

    /// <summary>Render-pipeline and environment independent, free walking with native capsule collision.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(CharacterController))]
    public sealed class HikingFirstPersonController : MonoBehaviour
    {
        public InputActionAsset inputActions;
        public Transform cameraRoot;
        [Min(.1f)] public float walkingSpeed = 2f;
        [Min(.1f)] public float acceleration = 10f;
        [Min(.001f)] public float mouseSensitivity = .1f;
        [Header("Mouse-directed AR pointer")]
        [Min(.01f)] public float pointerSensitivity = 1f;
        [Range(.01f, .49f)] public float edgeZoneFraction = .15f;
        [Min(0f)] public float edgeYawDegreesPerSecond = 90f;
        [Min(0f)] public float edgePitchDegreesPerSecond = 65f;
        public Vector2 PointerViewportPosition { get; private set; } = new Vector2(.5f, .5f);
        public bool CenteredMouseLook { get; private set; }
        bool edgeRotationArmed;
        const float PointerInsetPixels = 8f;

        public float gravity = -20f;
        [Range(30, 89)] public float pitchLimit = 85;
        public LayerMask groundMask = Physics.DefaultRaycastLayers;
        public bool lockCursorOnEnable = true;
        [Header("Continuous movement")]
        [Min(0f)] public float movementAccelerationDelay = 1f;
        [Min(.01f)] public float movementRampDuration = 4f;
        [Min(1f)] public float maximumMovementMultiplier = 2.5f;

        [Tooltip("Optional input coordinator. When active, it owns Escape; movement and mouse look remain here.")]
        public MonoBehaviour cursorInputOwner;
        [Tooltip("Optional pre-collision corridor filter. Does not own gravity or mouse look.")]
        public MonoBehaviour horizontalMovementConstraint;

        public bool Grounded { get; private set; }
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        public float VerticalSpeed => verticalSpeed;
        public Vector3 PlanarVelocity => planarVelocity;

        [Header("Physical activity (provisional)")]
        [Min(.01f)] public float movingEnterSpeed = .20f;
        [Min(0f)] public float movingExitSpeed = .10f;
        [Min(.01f)] public float activitySmoothingSeconds = .12f;
        [Min(0f)] public float activityHoldSeconds = .20f;
        [Min(.01f)] public float externalDisplacementResetMeters = .50f;

        public PhysicalActivity Activity { get; private set; }
        public float MeasuredHorizontalSpeed { get; private set; }
        public float SmoothedHorizontalSpeed { get; private set; }
        public string LastActivityTransition { get; private set; } = "Standing still (initial)";
        public float LastActivityTransitionTime { get; private set; }
        Vector3 lastMeasuredPosition;
        bool hasMeasuredPosition;
        float pendingActivitySeconds;

        CharacterController body;
        InputActionAsset instance;
        InputAction move, look;
        float pitch, verticalSpeed, movementHeldSeconds;
        bool waitForMovementRelease;
        int ignoreLookThroughFrame = -1;
        Vector3 planarVelocity;
        readonly RaycastHit[] groundHits = new RaycastHit[12];

        void OnEnable()
        {
            body = GetComponent<CharacterController>();
            if (!inputActions || !cameraRoot)
            {
                Debug.LogError("Hiking controller requires an input action asset and CameraRoot.", this);
                enabled = false;
                return;
            }
            instance = Instantiate(inputActions);
            move = instance.FindAction("Player/Move", true);
            look = instance.FindAction("Player/Look", true);
            move.Enable();
            look.Enable();
            pitch = Mathf.DeltaAngle(0, cameraRoot.localEulerAngles.x);
            planarVelocity = Vector3.zero;
            verticalSpeed = 0;
            movementHeldSeconds = 0f;
            waitForMovementRelease = true;
            ignoreLookThroughFrame = -1;
            ResetActivity("Motor enabled");
            if (lockCursorOnEnable) CaptureCursor();
        }

        void OnDisable()
        {
            if (instance) { instance.Disable(); Destroy(instance); }
            instance = null;
            planarVelocity = Vector3.zero;
            ResetActivity("Motor disabled");
            ReleaseCursor();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) { waitForMovementRelease = true; planarVelocity = Vector3.zero; ResetActivity("Focus lost"); ReleaseCursor(); }
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) OnApplicationFocus(false);
        }

        void Update()
        {
            if (!body.enabled || !instance)
            {
                movementHeldSeconds = 0f;
                planarVelocity = Vector3.zero;
                ResetActivity("Movement unavailable");
                return;
            }
            float dt = Mathf.Min(Time.deltaTime, .05f);
            bool hasInputOwner = cursorInputOwner && cursorInputOwner.isActiveAndEnabled;
            bool suspended = (hasInputOwner && cursorInputOwner is IHikingInputGate gate && gate.SuppressGameplayInput()) ||
                Time.timeScale <= 0f;
            if (!suspended && Application.isFocused)
            {
                if (!hasInputOwner && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ReleaseCursor();
                else if (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) CaptureCursor();
            }

            bool captured = !suspended && Application.isFocused && Cursor.lockState == CursorLockMode.Locked;
            Vector2 requested = suspended || captured ? Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1) : Vector2.zero;
            if (suspended)
            {
                waitForMovementRelease = requested.sqrMagnitude > 0f;
                ignoreLookThroughFrame = Time.frameCount + 1;
            }
            else if (captured && requested.sqrMagnitude == 0f)
                waitForMovementRelease = false;
            Vector2 input = captured && !waitForMovementRelease ? requested : Vector2.zero;
            Vector3 beforeMove = transform.position;
            bool externallyMoved = hasMeasuredPosition &&
                (beforeMove - lastMeasuredPosition).sqrMagnitude >= externalDisplacementResetMeters * externalDisplacementResetMeters;
            bool hasMovement = input.sqrMagnitude > 0f;
            if (externallyMoved || !hasMovement || !(move.activeControl?.device is Keyboard))
                movementHeldSeconds = 0f;
            else
                movementHeldSeconds += dt;
            float ramp = Mathf.Clamp01((movementHeldSeconds - movementAccelerationDelay) / Mathf.Max(.01f, movementRampDuration));
            float speedMultiplier = Mathf.SmoothStep(1f, Mathf.Max(1f, maximumMovementMultiplier), ramp);
            var pointer = hasInputOwner ? cursorInputOwner as IHikingPointerInput : null;
            Rect viewport = default;
            bool pointerAvailable = captured && pointer != null && pointer.TryGetGameplayViewport(out viewport);
            var keyboard = Keyboard.current;
            SetCenteredMouseLook(pointerAvailable && keyboard != null &&
                (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed));
            if (pointer != null && !pointerAvailable)
            {
                edgeRotationArmed = false;
                IgnoreLookThrough(Time.frameCount + 1);
            }

            if (captured && Time.frameCount > ignoreLookThroughFrame)
            {
                if (pointerAvailable)
                {
                    if (CenteredMouseLook)
                        RotateView((Mouse.current?.delta.ReadValue() ?? Vector2.zero) * mouseSensitivity);
                    else if (look.activeControl?.device is Gamepad)
                        RotateView(look.ReadValue<Vector2>() * (mouseSensitivity * 100f * Time.deltaTime));
                    else
                        UpdatePointer(pointer, viewport, Time.deltaTime);
                }
                else if (pointer == null)
                {
                    Vector2 delta = look.ReadValue<Vector2>() * mouseSensitivity;
                    if (look.activeControl?.device is Gamepad) delta *= 100f * dt;
                    RotateView(delta);
                }
            }

            ProbeGround();
            Vector3 forward = Vector3.ProjectOnPlane(cameraRoot.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 desired = (right * input.x + forward * input.y) * (walkingSpeed * speedMultiplier);
            planarVelocity = hasMovement && !externallyMoved
                ? Vector3.MoveTowards(planarVelocity, desired, acceleration * dt)
                : Vector3.zero;
            if (Grounded && verticalSpeed < 0) verticalSpeed = -2f;
            verticalSpeed = Mathf.Max(verticalSpeed + gravity * dt, -45f);
            // CharacterController resolves steps and walkable slopes. No raycast teleporting or route following.
            Vector3 horizontal = planarVelocity * dt;
            if(horizontalMovementConstraint && horizontalMovementConstraint.isActiveAndEnabled && horizontalMovementConstraint is IHorizontalMovementConstraint constraint)
                horizontal = constraint.Constrain(transform.position,horizontal,body.radius);
            CollisionFlags flags = body.Move(horizontal + Vector3.up * verticalSpeed * dt);
            if (!captured)
                ResetActivity("Gameplay input suspended");
            else if (externallyMoved)
                ResetActivity("External reposition");
            else
                MeasureActivity(beforeMove, Time.deltaTime);
            lastMeasuredPosition = transform.position;
            hasMeasuredPosition = true;
            if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0) verticalSpeed = 0;
            if ((flags & CollisionFlags.Below) != 0) { Grounded = true; verticalSpeed = -2f; }
        }

        void SetCenteredMouseLook(bool centered)
        {
            if (CenteredMouseLook == centered) return;
            CenteredMouseLook = centered;
            PointerViewportPosition = new Vector2(.5f, .5f);
            edgeRotationArmed = false;
            IgnoreLookThrough(Time.frameCount);
        }

        void IgnoreLookThrough(int frame) => ignoreLookThroughFrame = Mathf.Max(ignoreLookThroughFrame, frame);

        void ProbeGround()
        {
            Grounded = body.isGrounded;
            GroundNormal = Vector3.up;
            Vector3 feet = transform.TransformPoint(body.center) - Vector3.up * (body.height * .5f);
            float radius = body.radius * .9f;
            int count = Physics.SphereCastNonAlloc(feet + Vector3.up * (radius + .12f), radius,
                Vector3.down, groundHits, .22f, groundMask, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = groundHits[i];
                if (hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest) continue;
                if (Vector3.Angle(Vector3.up, hit.normal) > body.slopeLimit + .1f) continue;
                nearest = hit.distance; Grounded = true; GroundNormal = hit.normal;
            }
        }

        void UpdatePointer(IHikingPointerInput pointer, Rect viewport, float dt)
        {
            Vector2 mouseDelta = Mouse.current?.delta.ReadValue() ?? Vector2.zero;
            if (mouseDelta.sqrMagnitude > 0f)
            {
                PointerViewportPosition = AdvancePointer(PointerViewportPosition, mouseDelta, PointerUsableRect(viewport).size, pointerSensitivity);
                edgeRotationArmed = true;
            }
            if (edgeRotationArmed && !pointer.IsPointerOverHud(PointerScreenPosition(viewport)))
                RotateView(Vector2.Scale(EdgeDemand(PointerViewportPosition, edgeZoneFraction),
                    new Vector2(edgeYawDegreesPerSecond, edgePitchDegreesPerSecond)) * dt);
        }

        void RotateView(Vector2 degrees)
        {
            pitch = ClampedPitch(pitch, degrees.y, pitchLimit);
            cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            transform.Rotate(Vector3.up, degrees.x, Space.World);
        }

        public static float ClampedPitch(float current, float verticalDegrees, float limit) =>
            Mathf.Clamp(current - verticalDegrees, -limit, limit);

        public static Vector2 AdvancePointer(Vector2 current, Vector2 pixels, Vector2 viewportSize, float sensitivity) =>
            new Vector2(Mathf.Clamp01(current.x + pixels.x * sensitivity / Mathf.Max(1f, viewportSize.x)),
                        Mathf.Clamp01(current.y + pixels.y * sensitivity / Mathf.Max(1f, viewportSize.y)));

        public static Vector2 EdgeDemand(Vector2 pointer, float zone) =>
            new Vector2(AxisDemand(pointer.x, zone), AxisDemand(pointer.y, zone));

        static float AxisDemand(float position, float zone)
        {
            zone = Mathf.Clamp(zone, .01f, .49f);
            float signed = position - .5f;
            float depth = Mathf.Clamp01((Mathf.Abs(signed) - (.5f - zone)) / zone);
            return Mathf.Sign(signed) * Mathf.SmoothStep(0f, 1f, depth);
        }

        static Rect PointerUsableRect(Rect viewport)
        {
            float x = Mathf.Min(PointerInsetPixels, viewport.width * .25f);
            float y = Mathf.Min(PointerInsetPixels, viewport.height * .25f);
            return Rect.MinMaxRect(viewport.xMin + x, viewport.yMin + y, viewport.xMax - x, viewport.yMax - y);
        }

        public Vector2 PointerScreenPosition(Rect viewport)
        {
            Rect usable = PointerUsableRect(viewport);
            return usable.min + Vector2.Scale(usable.size, PointerViewportPosition);
        }

        public void SyncPointerToScreen(Vector2 position, Rect viewport)
        {
            Rect usable = PointerUsableRect(viewport);
            PointerViewportPosition = new Vector2(Mathf.InverseLerp(usable.xMin, usable.xMax, position.x),
                Mathf.InverseLerp(usable.yMin, usable.yMax, position.y));
            edgeRotationArmed = false;
        }

        public void CaptureCursor()
        {
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                ignoreLookThroughFrame = Time.frameCount + 1;
                edgeRotationArmed = false;
            }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        public void ReleaseCursor()
        {
            SetCenteredMouseLook(false);
            edgeRotationArmed = false;
            movementHeldSeconds = 0f;
            planarVelocity = Vector3.zero;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        public void ResetMotion()
        {
            verticalSpeed = 0;
            planarVelocity = Vector3.zero;
            movementHeldSeconds = 0f;
            ResetActivity("Motion reset");
        }

        void MeasureActivity(Vector3 beforeMove, float seconds)
        {
            if (seconds <= 0f) return;
            Vector3 displacement = transform.position - beforeMove;
            displacement.y = 0f;
            MeasuredHorizontalSpeed = displacement.magnitude / seconds;
            float smoothing = 1f - Mathf.Exp(-seconds / Mathf.Max(.01f, activitySmoothingSeconds));
            SmoothedHorizontalSpeed = Mathf.Lerp(SmoothedHorizontalSpeed, MeasuredHorizontalSpeed, smoothing);

            float exitSpeed = Mathf.Clamp(movingExitSpeed, 0f, movingEnterSpeed);
            bool change = Activity == PhysicalActivity.Moving
                ? SmoothedHorizontalSpeed <= exitSpeed
                : SmoothedHorizontalSpeed >= movingEnterSpeed;
            pendingActivitySeconds = change ? pendingActivitySeconds + seconds : 0f;
            if (!change || pendingActivitySeconds < activityHoldSeconds) return;

            SetActivity(Activity == PhysicalActivity.Moving ? PhysicalActivity.StandingStill : PhysicalActivity.Moving,
                "Measured displacement");
            pendingActivitySeconds = 0f;
        }

        void ResetActivity(string reason)
        {
            MeasuredHorizontalSpeed = SmoothedHorizontalSpeed = pendingActivitySeconds = 0f;
            hasMeasuredPosition = false;
            SetActivity(PhysicalActivity.StandingStill, reason);
        }

        void SetActivity(PhysicalActivity next, string reason)
        {
            if (Activity == next) return;
            Activity = next;
            LastActivityTransition = (next == PhysicalActivity.Moving ? "Moving" : "Standing still") + " (" + reason + ")";
            LastActivityTransitionTime = Time.unscaledTime;
        }
    }
}

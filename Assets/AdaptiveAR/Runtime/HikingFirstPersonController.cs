using UnityEngine;
using UnityEngine.InputSystem;

namespace AdaptiveAR.Exploration
{
    public enum PhysicalActivity { StandingStill, Moving }

    public interface IHikingInputGate
    {
        bool SuppressGameplayInput();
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
            waitForMovementRelease = false;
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
            if (!focused) { planarVelocity = Vector3.zero; ResetActivity("Focus lost"); ReleaseCursor(); }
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
            bool suspended = hasInputOwner && cursorInputOwner is IHikingInputGate gate && gate.SuppressGameplayInput();
            if (!suspended)
            {
                if (!hasInputOwner && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ReleaseCursor();
                else if (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) CaptureCursor();
            }

            bool captured = !suspended && Cursor.lockState == CursorLockMode.Locked;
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
            if (captured && Time.frameCount > ignoreLookThroughFrame)
            {
                Vector2 delta = look.ReadValue<Vector2>() * mouseSensitivity;
                // Mouse delta is measured in pixels per input update, not degrees per second.
                if (look.activeControl?.device is Gamepad) delta *= 100f * dt;
                pitch = Mathf.Clamp(pitch - delta.y, -pitchLimit, pitchLimit);
                cameraRoot.localRotation = Quaternion.Euler(pitch, 0, 0);
                transform.Rotate(Vector3.up, delta.x, Space.World);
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

        public void CaptureCursor() { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        public void ReleaseCursor()
        {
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

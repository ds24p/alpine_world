using UnityEngine;
using UnityEngine.InputSystem;

namespace AdaptiveAR.Exploration
{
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
        [Tooltip("Optional input coordinator. When active, it owns Escape; movement and mouse look remain here.")]
        public MonoBehaviour cursorInputOwner;
        [Tooltip("Optional pre-collision corridor filter. Does not own gravity or mouse look.")]
        public MonoBehaviour horizontalMovementConstraint;

        public bool Grounded { get; private set; }
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        public float VerticalSpeed => verticalSpeed;
        public Vector3 PlanarVelocity => planarVelocity;

        CharacterController body;
        InputActionAsset instance;
        InputAction move, look;
        float pitch, verticalSpeed;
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
            if (lockCursorOnEnable) CaptureCursor();
        }

        void OnDisable()
        {
            if (instance) { instance.Disable(); Destroy(instance); }
            instance = null;
            planarVelocity = Vector3.zero;
            ReleaseCursor();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) { planarVelocity = Vector3.zero; ReleaseCursor(); }
        }

        void Update()
        {
            if (!body.enabled || !instance) return;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            if (!(cursorInputOwner && cursorInputOwner.isActiveAndEnabled) && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ReleaseCursor();
            else if (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) CaptureCursor();

            bool captured = Cursor.lockState == CursorLockMode.Locked;
            Vector2 input = captured ? Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1) : Vector2.zero;
            if (captured)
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
            Vector3 desired = (right * input.x + forward * input.y) * walkingSpeed;
            planarVelocity = Vector3.MoveTowards(planarVelocity, desired, acceleration * dt);
            if (Grounded && verticalSpeed < 0) verticalSpeed = -2f;
            verticalSpeed = Mathf.Max(verticalSpeed + gravity * dt, -45f);
            // CharacterController resolves steps and walkable slopes. No raycast teleporting or route following.
            Vector3 horizontal = planarVelocity * dt;
            if(horizontalMovementConstraint && horizontalMovementConstraint.isActiveAndEnabled && horizontalMovementConstraint is IHorizontalMovementConstraint constraint)
                horizontal = constraint.Constrain(transform.position,horizontal,body.radius);
            CollisionFlags flags = body.Move(horizontal + Vector3.up * verticalSpeed * dt);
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
        public void ReleaseCursor() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        public void ResetMotion() { verticalSpeed = 0; planarVelocity = Vector3.zero; }
    }
}

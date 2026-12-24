using UnityEngine;
namespace AdaptiveAR.Exploration
{
    [DefaultExecutionOrder(-200), RequireComponent(typeof(CharacterController))]
    public sealed class GroundedPlayerSpawn : MonoBehaviour
    {
        public HikingSpawnPoint spawnPoint;
        public LayerMask surfaceMask = Physics.DefaultRaycastLayers;
        [Min(.02f)] public float clearance = .08f;
        public bool Succeeded { get; private set; }
        public string Failure { get; private set; }
        void Start() { Place(); }
        public bool Place()
        {
            var body = GetComponent<CharacterController>();
            var motor = GetComponent<HikingFirstPersonController>();
            Succeeded = false;
            if (!spawnPoint) return Fail("Assign a validated HikingSpawnPoint.", motor);
            bool active = body.enabled; body.enabled = false;
            Physics.SyncTransforms();
            if (!Physics.Raycast(spawnPoint.transform.position + Vector3.up * 5, Vector3.down,
                out var hit, 15, surfaceMask, QueryTriggerInteraction.Ignore) || Vector3.Angle(hit.normal, Vector3.up) > body.slopeLimit)
            { body.enabled = active; return Fail("Spawn surface is missing or exceeds the capsule slope limit.", motor); }
            Vector3 feet = hit.point + Vector3.up * clearance;
            Vector3 bottom = feet + Vector3.up * body.radius;
            Vector3 top = feet + Vector3.up * (body.height - body.radius);
            if (Physics.CheckCapsule(bottom, top, body.radius - body.skinWidth, surfaceMask, QueryTriggerInteraction.Ignore))
            { body.enabled = active; return Fail("Spawn capsule overlaps another collider.", motor); }
            transform.SetPositionAndRotation(feet, Quaternion.Euler(0, spawnPoint.transform.eulerAngles.y, 0));
            body.enabled = active;
            if (motor) motor.ResetMotion();
            Physics.SyncTransforms(); Succeeded = true; Failure = ""; return true;
        }
        bool Fail(string message, HikingFirstPersonController motor)
        { Failure = message; Debug.LogError(message, this); if (motor) motor.enabled = false; return false; }
    }
}

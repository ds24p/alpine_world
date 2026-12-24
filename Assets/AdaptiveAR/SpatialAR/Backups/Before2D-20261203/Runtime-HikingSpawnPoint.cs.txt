using UnityEngine;
namespace AdaptiveAR.Exploration
{
    /// <summary>Authored scene configuration; movement never needs to know where this came from.</summary>
    public sealed class HikingSpawnPoint : MonoBehaviour
    {
        public string sourceDescription;
        public string trailId;
        void OnDrawGizmosSelected() { Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(transform.position, .4f); Gizmos.DrawRay(transform.position, transform.forward * 3); }
    }
}

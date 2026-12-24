using UnityEngine;
namespace Alpine
{
    // Serialized provenance allows validation and later adaptive AR consumers to resolve each board.
    public class HikingSignpost : MonoBehaviour
    {
        public string junctionId, destinationId;
        public float distanceMeters, ascentMeters;
        public Vector3 routeDirection;
    }
}

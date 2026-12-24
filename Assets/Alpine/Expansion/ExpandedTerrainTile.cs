using UnityEngine;
namespace Alpine.Expansion
{
    public class ExpandedTerrainTile : MonoBehaviour
    {
        public string tileId, regionId;
        public int x,z;
        public Terrain terrain;
        public Bounds worldBounds;
        [Tooltip("Future systems consume these budgets; this component does not stream or spawn objects.")]
        public float vegetationDrawDistance, wildlifeActivationRadius;
    }
}

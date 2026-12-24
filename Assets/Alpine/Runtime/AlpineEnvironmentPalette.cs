using UnityEngine;
namespace Alpine
{
    [CreateAssetMenu(menuName = "Alpine/Environment Asset Palette")]
    public class AlpineEnvironmentPalette : ScriptableObject
    {
        public GameObject[] conifers, shrubs, meadowPlants, rocks, huts;
    }
}

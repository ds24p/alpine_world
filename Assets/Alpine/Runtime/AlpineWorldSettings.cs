using UnityEngine;
namespace Alpine
{
    [CreateAssetMenu(menuName = "Alpine/World Settings")]
    public class AlpineWorldSettings : ScriptableObject
    {
        public int seed = 1420;
        [Range(500, 2000)] public float worldSize = 1000;
        [Range(80, 400)] public float relief = 180;
        [Range(3, 8)] public float trailWidth = 4;
        [Range(2, 12)] public float shoulder = 6;
        [Range(5, 30)] public float maxGradeDegrees = 18;
        [Range(1, 30)] public float walkingSpeed = 3;
    }
}

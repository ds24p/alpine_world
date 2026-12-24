using UnityEngine;
namespace Alpine.PhaseB
{
    [CreateAssetMenu(menuName="Alpine/Phase B Hiking Settings")]
    public class HikingNetworkSettings : ScriptableObject
    {
        public string sourceScene="Assets/Alpine/Expansion/Generated/World4km 4/ExpandedAlpineWorld.unity";
        public int seed=1420, heightResolution=1025, alphamapResolution=1024, planningResolution=513;
        public float easyDegrees=8, moderateDegrees=12, difficultDegrees=18;
        public float gradeMargin=2.8f, minimumSwitchbackLeg=22, detourFactor=2.75f, detourAllowance=250;
        public float easyWalkingWidth=3.5f, moderateWalkingWidth=3.0f, difficultWalkingWidth=2.5f;
        public Vector2 easyVisualWidth=new Vector2(1.6f,2.2f), moderateVisualWidth=new Vector2(1.15f,1.75f), difficultVisualWidth=new Vector2(.85f,1.25f);
        public float easyCutFill=1.3f, moderateCutFill=1.8f, difficultCutFill=2.2f, landingCutFill=3;
        public float shoulder=2.5f, markerSpacing=65, walkingSpeed=2.2f;
        public TerrainLayer dirtLayer,gravelLayer;
        public float Limit(TrailDifficulty d)=>d==TrailDifficulty.Easy?easyDegrees:d==TrailDifficulty.Moderate?moderateDegrees:difficultDegrees;
        public float Width(TrailDifficulty d)=>d==TrailDifficulty.Easy?easyWalkingWidth:d==TrailDifficulty.Moderate?moderateWalkingWidth:difficultWalkingWidth;
        public float Cut(TrailDifficulty d)=>d==TrailDifficulty.Easy?easyCutFill:d==TrailDifficulty.Moderate?moderateCutFill:difficultCutFill;
        public Vector2 Visual(TrailDifficulty d)=>d==TrailDifficulty.Easy?easyVisualWidth:d==TrailDifficulty.Moderate?moderateVisualWidth:difficultVisualWidth;
    }
}

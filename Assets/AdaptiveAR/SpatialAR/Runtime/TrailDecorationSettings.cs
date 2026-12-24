using System;
using UnityEngine;
namespace AdaptiveAR.Spatial
{
    public enum SceneryCategory{Tree,Shrub,Grass,Rock}
    [CreateAssetMenu(menuName="Adaptive AR/Trail decoration settings")]
    public sealed class TrailDecorationSettings:ScriptableObject
    {
        public int seed=2061205;
        [Range(.1f,3)]public float globalDensity=1,treeDensity=1,shrubDensity=1,grassDensity=1,rockDensity=1;
        public float anchorInterval=9,minimumTrailClearance=1.2f,nearTrailDistance=3.5f,farTrailDistance=32;
        public float treeSpacing=6,shrubSpacing=1.8f,grassSpacing=.65f,rockSpacing=3;
        public float treeMaximumSlope=27,shrubMaximumSlope=39,grassMaximumSlope=43,rockMaximumSlope=42,largeRockMaximumSlope=20;
        public float contactTolerance=.045f;public Vector2 rockBurialDepth=new Vector2(.04f,.16f);
        public float treeDrawDistance=700,rockDrawDistance=350,shrubDrawDistance=180,grassDrawDistance=95;
        public float MaximumSlope(SceneryCategory c)=>c==SceneryCategory.Tree?treeMaximumSlope:c==SceneryCategory.Rock?rockMaximumSlope:c==SceneryCategory.Shrub?shrubMaximumSlope:grassMaximumSlope;
        public float Spacing(SceneryCategory c)=>c==SceneryCategory.Tree?treeSpacing:c==SceneryCategory.Rock?rockSpacing:c==SceneryCategory.Shrub?shrubSpacing:grassSpacing;
        public float DrawDistance(SceneryCategory c)=>c==SceneryCategory.Tree?treeDrawDistance:c==SceneryCategory.Rock?rockDrawDistance:c==SceneryCategory.Shrub?shrubDrawDistance:grassDrawDistance;
    }
}

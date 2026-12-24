using System;
using UnityEngine;
namespace AdaptiveAR.Spatial
{
    [Serializable]public sealed class SceneryPart{public Mesh mesh;public Material[] materials;public Matrix4x4 localMatrix=Matrix4x4.identity;}
    [Serializable]public sealed class SceneryPrototype
    {
        public string source;public SceneryCategory category;public SceneryPart[] near,medium,far;
        public Vector3[] contactVertices;public float height,radius,bottom;
    }
    [Serializable]public sealed class SceneryPlacement
    {
        public int prototype,tile;public string segment,pattern;public float arc,scale,minimumGap,medianGap,supportFraction,slope,burial;
        public Vector3 position;public Quaternion rotation=Quaternion.identity;
    }
    [CreateAssetMenu(menuName="Adaptive AR/Baked trail scenery")]
    public sealed class TrailDecorationData:ScriptableObject
    {
        public SceneryPrototype[] prototypes;public SceneryPlacement[] placements;
        public int seed;public string geometryHash;public float chunkSize=64;
    }
}

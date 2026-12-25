using System;
using System.Collections.Generic;
using UnityEngine;

namespace Alpine
{
    public enum GeographyKind { ValleyEntrance, LakeBasin, Summit, HutSite }
    [Serializable] public class GeographyLandmark
    {
        public string id, displayName;
        public GeographyKind kind;
        public Vector2 normalizedPosition;
        public Vector2 basinRadii;
        public float basinDepth = 18;
    }

    [CreateAssetMenu(menuName = "Alpine/Phase A Geography Settings")]
    public class AlpineGeographySettings : ScriptableObject
    {
        public int seed = 1420;
        public float worldSize = 2000, terrainHeight = 900, reliefScale = 1;
        public int heightmapResolution = 1025;
        public float altitudeDatum = 1420;
        [Range(0, 20)] public int thermalIterations = 8;
        [Range(25, 45)] public float talusAngle = 34;
        [Tooltip("Optional real PBR layers. Null entries use labeled diagnostic preview colors.")]
        public TerrainLayer meadow, soil, scree, bedrock;
        [Tooltip("Optional later asset library; Phase A never instantiates these prefabs.")]
        public AlpineEnvironmentPalette environmentPalette;
        public List<GeographyLandmark> landmarks = new List<GeographyLandmark>
        {
            new GeographyLandmark { id="valley", displayName="Valley entrance", kind=GeographyKind.ValleyEntrance, normalizedPosition=new Vector2(.50f,.08f) },
            new GeographyLandmark { id="lake-a", displayName="Lake A", kind=GeographyKind.LakeBasin, normalizedPosition=new Vector2(.33f,.34f), basinRadii=new Vector2(115,85) },
            new GeographyLandmark { id="lake-b", displayName="Lake B", kind=GeographyKind.LakeBasin, normalizedPosition=new Vector2(.71f,.51f), basinRadii=new Vector2(130,95) },
            new GeographyLandmark { id="lake-c", displayName="Lake C", kind=GeographyKind.LakeBasin, normalizedPosition=new Vector2(.47f,.77f), basinRadii=new Vector2(140,95), basinDepth=24 },
            new GeographyLandmark { id="summit-a", displayName="Kesselgratspitze", kind=GeographyKind.Summit, normalizedPosition=new Vector2(.14f,.36f) },
            new GeographyLandmark { id="summit-b", displayName="Falkenschartenhorn", kind=GeographyKind.Summit, normalizedPosition=new Vector2(.85f,.80f) },
            new GeographyLandmark { id="summit-c", displayName="Silberkammspitze", kind=GeographyKind.Summit, normalizedPosition=new Vector2(.23f,.86f) },
            new GeographyLandmark { id="hut-a", displayName="Hut A site", kind=GeographyKind.HutSite, normalizedPosition=new Vector2(.68f,.25f) },
            new GeographyLandmark { id="hut-b", displayName="Hut B site", kind=GeographyKind.HutSite, normalizedPosition=new Vector2(.30f,.52f) },
            new GeographyLandmark { id="hut-c", displayName="Hut C site", kind=GeographyKind.HutSite, normalizedPosition=new Vector2(.76f,.67f) }
        };
    }

}

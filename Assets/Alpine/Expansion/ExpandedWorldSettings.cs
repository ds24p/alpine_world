using System;
using System.Collections.Generic;
using UnityEngine;

namespace Alpine.Expansion
{
    public enum PlannedKind { Entrance, Lake, Hut, Summit, Junction, Viewpoint, Wildlife, Pass, Waterfall }
    [Serializable] public class PlannedLocation
    {
        public string id, name, region;
        public PlannedKind kind;
        public Vector2 point, lakeRadii;
        public float lakeDepth, rotation, shapePhase;
    }
    [Serializable] public class RidgeSpine
    {
        public string id;
        public Vector2[] points;
        public float width, height;
    }
    [CreateAssetMenu(menuName="Alpine/Expanded World Recipe")]
    public class ExpandedWorldSettings : ScriptableObject
    {
        public int seed=1420;
        public int tilesPerAxis=4, tileResolution=513, alphamapResolution=256;
        public float tileSize=1000, terrainHeight=1400, altitudeDatum=1420;
        [Range(0,12)] public int thermalPasses=6;
        [Range(12,30)] public float maximumCorridorGrade=26;
        [Range(30,60)] public float maximumPlanningTerrainSlope=55;
        [Range(0,40)] public int postBlendThermalPasses=24;
        [Range(35,48)] public float maximumTalusFaceAngle=41;
        [Tooltip("Named hiking tops can include subsidiary summits; measured prominence is exported for review.")]
        public float minimumSummitProminence=40;
        public TerrainData referenceTerrain;
        public AlpineGeographySettings referenceRecipe;
        public Vector2 referenceOffset=new Vector2(1000,1000);
        public float referenceBlendMargin=180;
        public TerrainLayer woodlandFloor, meadow, soil, scree, bedrock;
        public AlpineEnvironmentPalette environmentPalette;
        public float vegetationDrawDistance=180, wildlifeActivationRadius=250;
        public List<PlannedLocation> locations=new List<PlannedLocation>();
        public List<RidgeSpine> ridges=new List<RidgeSpine>();
        [Tooltip("Broad planning attractors, not trail control points. Terrain grade and water tests always take precedence.")]
        public Vector2[] mainValleyGuide={new Vector2(2000,220),new Vector2(1850,500),new Vector2(1970,800),new Vector2(2150,1120),new Vector2(2050,1450),new Vector2(1900,1680),new Vector2(2090,1950),new Vector2(2010,2250),new Vector2(2220,2670),new Vector2(2250,3100),new Vector2(2670,3230)};
        public Vector2[] woodlandGuide={new Vector2(1850,500),new Vector2(1550,660),new Vector2(1370,900),new Vector2(1090,1000),new Vector2(850,1090),new Vector2(760,870)};
        public Vector2[] westernValleyGuide={new Vector2(1370,900),new Vector2(1180,1340),new Vector2(1010,1800),new Vector2(1080,2260),new Vector2(1000,2520),new Vector2(1180,2940),new Vector2(1250,3200),new Vector2(1750,3300)};
        public Vector2[] easternValleyGuide={new Vector2(2150,1120),new Vector2(2600,1270),new Vector2(2840,1510),new Vector2(3010,1850),new Vector2(3200,2080),new Vector2(3060,2510),new Vector2(3080,2860),new Vector2(2780,3170)};
        public float Size=>tilesPerAxis*tileSize;
    }
}

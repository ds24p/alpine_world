using System;
using System.Collections.Generic;
using UnityEngine;
namespace Alpine.Expansion
{
    [Serializable] public class WorldLandmark
    {
        public string id,name,region;
        public PlannedKind kind;
        public Vector3 position, approach;
        public Vector2 lakeRadii;
        public float waterLevel, depth, prominence, grade, approachDistance;
        public bool reachable;
    }
    [Serializable] public class FeasibilityCorridor
    {
        public string destinationId;
        public List<Vector3> points=new List<Vector3>();
        public float length, ascent, maximumGrade;
    }
    [Serializable] public class PlannedDrainage
    {
        public string id;
        public List<Vector3> points=new List<Vector3>();
        public bool endsInLake;
    }
    public class ExpandedWorld : MonoBehaviour
    {
        public ExpandedWorldSettings recipe;
        public List<ExpandedTerrainTile> tiles=new List<ExpandedTerrainTile>();
        public List<WorldLandmark> landmarks=new List<WorldLandmark>();
        public List<FeasibilityCorridor> corridors=new List<FeasibilityCorridor>();
        public List<PlannedDrainage> drainage=new List<PlannedDrainage>();
        public bool drawLandmarks=true, drawCorridors=false, drawDrainage=true;
        public float Height(Vector3 p)
        {
            int x=Mathf.Clamp(Mathf.FloorToInt(p.x/recipe.tileSize),0,recipe.tilesPerAxis-1),z=Mathf.Clamp(Mathf.FloorToInt(p.z/recipe.tileSize),0,recipe.tilesPerAxis-1);
            var tile=tiles.Find(t=>t.x==x&&t.z==z);
            return tile==null?0:tile.terrain.SampleHeight(p)+tile.transform.position.y;
        }
        void OnDrawGizmos()
        {
            if(drawLandmarks) foreach(var l in landmarks)
            {
                Gizmos.color=l.kind==PlannedKind.Lake?Color.cyan:l.kind==PlannedKind.Summit?Color.white:l.kind==PlannedKind.Wildlife?new Color(.8f,.5f,.2f):Color.yellow;
                Gizmos.DrawWireSphere(l.position+Vector3.up*4,l.kind==PlannedKind.Wildlife?35:8);
                #if UNITY_EDITOR
                UnityEditor.Handles.Label(l.position+Vector3.up*16,l.name);
                #endif
            }
            if(drawCorridors){Gizmos.color=new Color(1,.7f,.15f);foreach(var c in corridors)for(int i=1;i<c.points.Count;i++)Gizmos.DrawLine(c.points[i-1]+Vector3.up,c.points[i]+Vector3.up);}
            if(drawDrainage){Gizmos.color=new Color(.2f,.7f,1);foreach(var d in drainage)for(int i=1;i<d.points.Count;i++)Gizmos.DrawLine(d.points[i-1]+Vector3.up,d.points[i]+Vector3.up);}
        }
    }
}

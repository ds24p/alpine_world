using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using AdaptiveAR.Spatial;
namespace AdaptiveAR.SpatialEditor
{
    public static class TrailSceneryGrounding
    {
        public struct Surface{public Vector3 position,normal;public float slope;public int tile;}
        public static Terrain[] Terrains;
        public static bool Sample(Vector3 p,out Surface surface){surface=default;if(Terrains==null)Terrains=UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None).OrderBy(t=>t.transform.position.x).ThenBy(t=>t.transform.position.z).ToArray();for(int i=0;i<Terrains.Length;i++){var terrain=Terrains[i];var data=terrain.terrainData;Vector3 q=p-terrain.transform.position;if(q.x<0||q.z<0||q.x>data.size.x||q.z>data.size.z)continue;float x=q.x/data.size.x,z=q.z/data.size.z;surface.position=new Vector3(p.x,data.GetInterpolatedHeight(x,z)+terrain.transform.position.y,p.z);surface.normal=data.GetInterpolatedNormal(x,z);surface.slope=Vector3.Angle(surface.normal,Vector3.up);surface.tile=i;return true;}return false;}
        public static Vector3[] MeshVertices(GameObject root,out float height,out float radius,out float bottom)
        {
            var lod=root.GetComponentInChildren<LODGroup>();Renderer[] renderers=lod&&lod.lodCount>0?lod.GetLODs()[0].renderers:root.GetComponentsInChildren<Renderer>();var vertices=new List<Vector3>();
            foreach(var renderer in renderers){if(!renderer)continue;var filter=renderer.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;Matrix4x4 matrix=root.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;foreach(var vertex in filter.sharedMesh.vertices)vertices.Add(matrix.MultiplyPoint3x4(vertex));}
            if(vertices.Count==0)throw new InvalidOperationException("No readable LOD0 mesh vertices: "+root.name);bottom=vertices.Min(v=>v.y);height=vertices.Max(v=>v.y)-bottom;radius=vertices.Max(v=>new Vector2(v.x,v.z).magnitude);return vertices.ToArray();
        }
        public static Vector3[] ContactProfile(Vector3[] vertices,SceneryCategory category,float height,float bottom)
        {
            // Actual mesh vertices, including child transforms. A lower-envelope grid discards foliage
            // above the root/trunk and the upper shell of a rock; it is not Renderer.bounds.
            float band=category==SceneryCategory.Tree?.012f:category==SceneryCategory.Rock?.42f:.15f;
            var low=vertices.Where(v=>v.y<=bottom+Mathf.Max(.015f,height*band)).ToArray();float minX=low.Min(v=>v.x),maxX=low.Max(v=>v.x),minZ=low.Min(v=>v.z),maxZ=low.Max(v=>v.z);var bins=new Dictionary<int,Vector3>();
            foreach(var p in low){int x=Mathf.Clamp((int)(8*(p.x-minX)/Mathf.Max(.001f,maxX-minX)),0,8),z=Mathf.Clamp((int)(8*(p.z-minZ)/Mathf.Max(.001f,maxZ-minZ)),0,8),key=x+z*9;if(!bins.TryGetValue(key,out var v)||p.y<v.y)bins[key]=p;}return bins.OrderBy(e=>e.Key).Select(e=>e.Value).ToArray();
        }
        public static bool Fit(Vector3[] contact,Vector3 intended,Quaternion rotation,float scale,float burial,float maximumSlope,float tolerance,out SceneryPlacement result,out string reason)
        {
            result=null;reason="";if(!Sample(intended,out var surface)){reason="Outside terrain";return false;}if(surface.slope>maximumSlope){reason="Slope limit";return false;}var shifts=new List<float>();var terrainHeights=new List<float>();
            foreach(var vertex in contact){Vector3 q=rotation*(vertex*scale)+new Vector3(intended.x,0,intended.z);if(!Sample(q,out var local)){reason="Footprint outside terrain";return false;}shifts.Add(local.position.y-q.y);terrainHeights.Add(local.position.y);}
            if(shifts.Count==0){reason="Missing contact geometry";return false;}
            // Highest supporting terrain/underside pair, minus shallow burial, guarantees actual mesh
            // contact. Multiple supporting patches and median clearance reject implausible perching.
            float y=shifts.Max()-burial;var gaps=shifts.Select(s=>y-s).OrderBy(v=>v).ToArray();float median=gaps[gaps.Length/2],support=(float)gaps.Count(g=>g<=tolerance)/gaps.Length;
            if(median>.20f||support<.12f){reason="Irregular/insufficient underside support";return false;}
            result=new SceneryPlacement{position=new Vector3(intended.x,y,intended.z),rotation=rotation,scale=scale,tile=surface.tile,minimumGap=gaps[0],medianGap=median,supportFraction=support,slope=surface.slope,burial=burial};return true;
        }
        public static float[] Measure(Vector3[] points,Vector3 position,Quaternion rotation,float scale){var gaps=new List<float>();foreach(var p in points){Vector3 q=position+rotation*(p*scale);if(Sample(q,out var surface))gaps.Add(q.y-surface.position.y);}return gaps.OrderBy(g=>g).ToArray();}
    }
}

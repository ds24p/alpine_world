using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace AdaptiveAR.Spatial
{
    /// <summary>Baked instances, spatial batches and mesh LODs. No runtime placement or streaming.</summary>
    public sealed class TrailSceneryRenderer:MonoBehaviour
    {
        public TrailDecorationSettings settings;public TrailDecorationData data;
        public int LogicalInstances=>data&&data.placements!=null?data.placements.Length:0;
        public int VisibleInstances{get;private set;}public int DrawCalls{get;private set;}
        sealed class Batch{public int prototype;public int lodLevel=-1;public Vector3 center;public Bounds bounds;public readonly List<Matrix4x4[]> lod=new List<Matrix4x4[]>();public int count;}
        readonly List<Batch> batches=new List<Batch>();readonly Plane[] planes=new Plane[6];Camera viewer;
        void OnEnable(){Build();}
        public void Build(){batches.Clear();if(!data||data.placements==null)return;var groups=new Dictionary<string,List<SceneryPlacement>>();foreach(var p in data.placements){string key=Mathf.FloorToInt(p.position.x/data.chunkSize)+":"+Mathf.FloorToInt(p.position.z/data.chunkSize)+":"+p.prototype;if(!groups.TryGetValue(key,out var list)){list=new List<SceneryPlacement>();groups[key]=list;}list.Add(p);}
            foreach(var group in groups.Values)for(int start=0;start<group.Count;start+=1023){int count=Mathf.Min(1023,group.Count-start);var batch=new Batch{prototype=group[start].prototype,count=count};var matrices=new Matrix4x4[count];Vector3 center=Vector3.zero;for(int i=0;i<count;i++){var p=group[start+i];matrices[i]=Matrix4x4.TRS(p.position,p.rotation,Vector3.one*p.scale);center+=p.position;var proto=data.prototypes[p.prototype];float radius=Mathf.Max(proto.radius,Mathf.Abs(proto.bottom)+proto.height)*p.scale;var bound=new Bounds(p.position,Vector3.one*radius*2);if(i==0)batch.bounds=bound;else batch.bounds.Encapsulate(bound);}batch.center=center/count;var prototype=data.prototypes[batch.prototype];foreach(var parts in new[]{prototype.near,prototype.medium,prototype.far})foreach(var part in parts){var output=new Matrix4x4[count];for(int i=0;i<count;i++)output[i]=matrices[i]*part.localMatrix;batch.lod.Add(output);}batches.Add(batch);}}
        // A tree batch keeps its current mesh inside a narrow band around each boundary.
        // On first visibility and after a large displacement, select the appropriate distance tier directly.
        static int SelectLod(float distance, int current)
        {
            const float near = 55f, far = 160f, hysteresis = 2f;
            float nearBoundary = current == 0 ? near + hysteresis : current > 0 ? near - hysteresis : near;
            float farBoundary = current == 2 ? far - hysteresis : current >= 0 ? far + hysteresis : far;
            if (distance < nearBoundary) return 0;
            return distance < farBoundary ? 1 : 2;
        }
        void LateUpdate(){if(!data||!settings)return;if(batches.Count==0&&LogicalInstances>0)Build();if(!viewer)viewer=Camera.main;if(!viewer)return;GeometryUtility.CalculateFrustumPlanes(viewer,planes);VisibleInstances=DrawCalls=0;
            foreach(var batch in batches){var prototype=data.prototypes[batch.prototype];float distance=Vector3.Distance(viewer.transform.position,batch.center);float cutoff=settings.DrawDistance(prototype.category);if(distance>cutoff+data.chunkSize||!GeometryUtility.TestPlanesAABB(planes,batch.bounds))continue;int level=SelectLod(distance,prototype.category==SceneryCategory.Tree?batch.lodLevel:-1);batch.lodLevel=level;var parts=level==0?prototype.near:level==1?prototype.medium:prototype.far;int offset=level==0?0:level==1?prototype.near.Length:prototype.near.Length+prototype.medium.Length;VisibleInstances+=batch.count;
                for(int i=0;i<parts.Length;i++){var part=parts[i];for(int sub=0;sub<part.mesh.subMeshCount&&sub<part.materials.Length;sub++){var material=part.materials[sub];if(!material)continue;Graphics.DrawMeshInstanced(part.mesh,sub,material,batch.lod[offset+i],batch.count,null,prototype.category==SceneryCategory.Grass||prototype.category==SceneryCategory.Shrub||distance>180?ShadowCastingMode.Off:ShadowCastingMode.On,true,0,viewer,LightProbeUsage.Off);DrawCalls++;}}}}
    }
}

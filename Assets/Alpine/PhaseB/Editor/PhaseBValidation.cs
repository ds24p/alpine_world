using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace Alpine.PhaseB.Editor
{
    public static class PhaseBValidation
    {
        internal static (float grade,float crossfall,float mismatch,int crossings,Vector3 worst) Measure(
            HikingNetwork network, WalkingSegment segment, System.Collections.Generic.IReadOnlyList<Vector3> points)
        {
            float grade=0,crossfall=0,mismatch=0;
            int crossings=0;
            Vector3 worst=Vector3.zero;
            for(int i=1;i<points.Count;i++)
            {
                Vector3 a=points[i-1],b=points[i],delta=b-a;
                float run=new Vector2(delta.x,delta.z).magnitude;
                if(run<.01f)continue;
                Vector3 side=Vector3.Cross(Vector3.up,delta).normalized;
                for(int lane=-2;lane<=2;lane++)
                {
                    Vector3 offset=side*segment.walkingWidth*.25f*lane;
                    float ha=network.world.Height(a+offset),hb=network.world.Height(b+offset);
                    float slope=Mathf.Atan2(Mathf.Abs(hb-ha),run)*Mathf.Rad2Deg;
                    if(slope>grade){grade=slope;worst=b+offset;}
                    if(lane==0)mismatch=Mathf.Max(mismatch,Mathf.Abs(hb-b.y));
                }
                float left=network.world.Height(b-side*segment.walkingWidth*.5f);
                float right=network.world.Height(b+side*segment.walkingWidth*.5f);
                crossfall=Mathf.Max(crossfall,Mathf.Atan2(Mathf.Abs(right-left),segment.walkingWidth)*Mathf.Rad2Deg);
                if(Mathf.FloorToInt(a.x/1000)!=Mathf.FloorToInt(b.x/1000)||Mathf.FloorToInt(a.z/1000)!=Mathf.FloorToInt(b.z/1000))crossings++;
            }
            return (grade,crossfall,mismatch,crossings,worst);
        }

        internal static bool Accepted(HikingNetwork network, WalkingSegment segment, float grade, float crossfall, float mismatch)
        {
            float limit=network.settings.Limit(segment.difficulty)+.05f;
            return grade<=limit&&crossfall<=limit&&mismatch<=.18f;
        }

        [MenuItem("Alpine/Phase B/Validate Active Network")]
        public static void VerifyActive()
        {
            var n=UnityEngine.Object.FindFirstObjectByType<HikingNetwork>();if(!n)throw new InvalidOperationException("No Phase B network");string folder=Path.GetDirectoryName(SceneManager.GetActiveScene().path);var report=new StringBuilder();int failures=0;
            report.AppendLine("PHASE B NATIVE TERRAIN VALIDATION — "+DateTime.UtcNow.ToString("O"));report.AppendLine("Settings "+JsonUtility.ToJson(n.settings));
            var missing=n.majorDestinations.Where(id=>!n.graph.Route(n.startNodeId,id,out _,out _,out _)).ToList();report.AppendLine("Unreachable major destinations: "+string.Join(", ",missing));failures+=missing.Count;
            float allGrade=0,allCross=0,mismatch=0,seam=0;int crossings=0;var csv=new StringBuilder("id,difficulty,length_m,max_grade_deg,max_cross_grade_deg,max_mismatch_m,status\n");
            foreach(var s in n.segments)
            {
                var measured=Measure(n,s,s.design);
                s.maximumGrade=measured.grade;s.maximumCrossGrade=measured.crossfall;s.maxCutFill=0;
                float localMismatch=measured.mismatch;Vector3 worst=measured.worst;crossings+=measured.crossings;
                s.complete=Accepted(n,s,measured.grade,measured.crossfall,localMismatch);
                report.AppendLine(s.id+" acceptance limit="+n.settings.Limit(s.difficulty)+" mismatch="+localMismatch+" accepted="+s.complete+" worst="+worst);
                s.reviewReason=s.complete?"":"Native terrain full-width grade/crossfall or profile mismatch exceeds acceptance";if(!s.complete)failures++;
                allGrade=Mathf.Max(allGrade,s.maximumGrade);allCross=Mathf.Max(allCross,s.maximumCrossGrade);mismatch=Mathf.Max(mismatch,localMismatch);
                csv.AppendLine(s.id+","+s.difficulty+","+n.graph.edges.Find(e=>e.id==s.id).Length.ToString("F2")+","+s.maximumGrade.ToString("F3")+","+s.maximumCrossGrade.ToString("F3")+","+localMismatch.ToString("F4")+","+(s.complete?"PASS":"REVIEW"));
            }
            foreach(var t in n.world.tiles)
            {
                int r=t.terrain.terrainData.heightmapResolution;foreach(bool east in new[]{true,false}){var other=n.world.tiles.Find(a=>a.x==t.x+(east?1:0)&&a.z==t.z+(east?0:1));if(!other)continue;var a=t.terrain.terrainData.GetHeights(east?r-1:0,east?0:r-1,east?1:r,east?r:1);var b=other.terrain.terrainData.GetHeights(0,0,east?1:r,east?r:1);for(int i=0;i<r;i++)seam=Mathf.Max(seam,Mathf.Abs((east?a[i,0]:a[0,i])-(east?b[i,0]:b[0,i]))*1400);}
            }
            int signErrors=0;foreach(var b in n.boards){if(!n.graph.Route(b.junctionId,b.destinationId,out float d,out float a,out Vector3 dir)||Mathf.Abs(d-b.distance)>.02f||Mathf.Abs(a-b.ascent)>.02f||Vector3.Angle(dir,b.direction)>.1f||b.minutes!=TrailGraph.WalkingMinutes(d,a))signErrors++;}
            var unsigned=n.majorDestinations.Where(id=>!n.boards.Any(b=>b.destinationId==id)).ToList();failures+=signErrors+unsigned.Count;if(seam>.001f)failures++;
            report.AppendLine("Nodes: "+n.graph.nodes.Count+"; actual junctions: "+n.graph.nodes.Count(v=>v.kind==TrailNodeKind.Junction)+"; edges: "+n.graph.edges.Count+"; cycle rank (if connected): "+(n.graph.edges.Count-n.graph.nodes.Count+1));
            report.AppendLine("Length km: "+(n.graph.edges.Sum(e=>e.Length)/1000).ToString("F2"));report.AppendLine("Max full-width longitudinal grade: "+allGrade.ToString("F3")+" deg; crossfall: "+allCross.ToString("F3")+" deg; design/native mismatch: "+mismatch.ToString("F4")+" m");report.AppendLine("Cross-tile path crossings: "+crossings+"; max shared-height mismatch: "+seam+" m");
            if(n.graph.edges.Count>0){var point=n.graph.edges[0].points[10];var tile=n.world.tiles.Find(t=>t.x==Mathf.FloorToInt(point.x/1000)&&t.z==Mathf.FloorToInt(point.z/1000));var data=tile.terrain.terrainData;int ax=Mathf.Clamp(Mathf.RoundToInt((point.x-tile.x*1000)/1000*(data.alphamapWidth-1)),0,data.alphamapWidth-1),az=Mathf.Clamp(Mathf.RoundToInt((point.z-tile.z*1000)/1000*(data.alphamapHeight-1)),0,data.alphamapHeight-1);var a=data.GetAlphamaps(ax,az,1,1);report.AppendLine("Trail paint sample: layers="+data.alphamapLayers+" weights="+string.Join("/",Enumerable.Range(0,data.alphamapLayers).Select(l=>a[0,0,l].ToString("F3")))+" shader="+tile.terrain.materialTemplate.shader.name);}
            report.AppendLine("Sign calculation errors: "+signErrors+"; destinations without physical boards: "+string.Join(", ",unsigned));report.AppendLine("Route search reviews: "+n.unresolved.Count);foreach(var r in n.unresolved)report.AppendLine("REVIEW "+r.id+" ["+r.assignedDifficulty+"]: "+r.reason);
            report.AppendLine("Terrain/profile failed segments: "+n.segments.Count(s=>!s.complete));foreach(var s in n.segments.Where(s=>!s.complete))report.AppendLine("REVIEW "+s.id+": "+s.maximumGrade.ToString("F2")+" longitudinal, "+s.maximumCrossGrade.ToString("F2")+" crossfall");
            report.AppendLine("Result: "+(failures==0?"GEOMETRY PASS (runtime traversal and determinism separate)":"INCOMPLETE — "+failures+" acceptance failures"));
            File.WriteAllText(folder+"/Validation.txt",report.ToString());File.WriteAllText(folder+"/Segments.csv",csv.ToString());File.WriteAllText(folder+"/Network.json",JsonUtility.ToJson(n,true));EditorUtility.SetDirty(n);EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }
    }
}

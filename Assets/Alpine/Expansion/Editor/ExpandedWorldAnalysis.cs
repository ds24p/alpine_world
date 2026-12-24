using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
namespace Alpine.Expansion.Editor
{
    public static class ExpandedWorldAnalysis
    {
        public static void Prominence(ExpandedHeightfield f)
        {
            foreach(var l in f.landmarks)if(l.kind==PlannedKind.Summit)
            {
                int x=Mathf.RoundToInt(l.position.x/f.cell),z=Mathf.RoundToInt(l.position.z/f.cell);
                for(int step=0;step<600;step++)
                {
                    int bx=x,bz=z;for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)if(x+dx>20&&z+dz>20&&x+dx<f.n-21&&z+dz<f.n-21&&f.heights[z+dz,x+dx]>f.heights[bz,bx]){bx=x+dx;bz=z+dz;}
                    if(bx==x&&bz==z)break;x=bx;z=bz;
                }
                l.position=new Vector3(x*f.cell,f.heights[z,x],z*f.cell);
            }
            const int n=513;float spacing=f.recipe.Size/(n-1);int count=n*n;
            var h=new float[count];var order=new int[count];var parent=new int[count];var peak=new int[count];var prominence=new float[count];
            for(int i=0;i<count;i++){h[i]=f.Height(i%n*spacing,i/n*spacing);order[i]=i;parent[i]=-1;}
            Array.Sort(order,(a,b)=>{int c=h[b].CompareTo(h[a]);return c==0?a.CompareTo(b):c;});
            foreach(int i in order)
            {
                parent[i]=i;peak[i]=i;int x=i%n,z=i/n;
                for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)
                {
                    int xx=x+dx,zz=z+dz;if(xx<0||zz<0||xx>=n||zz>=n)continue;int other=zz*n+xx;if(parent[other]<0)continue;
                    int a=Root(parent,i),b=Root(parent,other);if(a==b)continue;
                    if(h[peak[a]]<h[peak[b]]||(h[peak[a]]==h[peak[b]]&&peak[a]>peak[b])){int t=a;a=b;b=t;}
                    prominence[peak[b]]=h[peak[b]]-h[i];parent[b]=a;
                }
            }
            int top=peak[Root(parent,order[0])];prominence[top]=h[top]-h[order[count-1]];
            foreach(var l in f.landmarks)if(l.kind==PlannedKind.Summit)
            {
                int cx=Mathf.RoundToInt(l.position.x/spacing),cz=Mathf.RoundToInt(l.position.z/spacing),best=cz*n+cx;
                for(int z=Mathf.Max(0,cz-5);z<=Mathf.Min(n-1,cz+5);z++)for(int x=Mathf.Max(0,cx-5);x<=Mathf.Min(n-1,cx+5);x++){int i=z*n+x;if(h[i]>h[best]||(h[i]==h[best]&&i<best))best=i;}
                l.prominence=prominence[best];
            }
        }
        static int Root(int[] p,int i){int r=i;while(p[r]!=r)r=p[r];while(p[i]!=i){int next=p[i];p[i]=r;i=next;}return r;}
        public static List<PlannedDrainage> Drainage(ExpandedHeightfield f)
        {
            var result=new List<PlannedDrainage>();
            var sources=new[]{new Vector2(800,3050),new Vector2(1200,3450),new Vector2(2540,3650),new Vector2(3290,2990),new Vector2(3750,2500),new Vector2(1150,1500)};
            int id=0;float step=f.cell*4;
            foreach(var source in sources)
            {
                var d=new PlannedDrainage{id="drainage-"+(++id)};Vector2 p=source;var visited=new HashSet<int>();
                for(int i=0;i<1000;i++)
                {
                    Vector3 point=new Vector3(p.x,f.Height(p.x,p.y),p.y);d.points.Add(point);
                    if(f.Water(p.x,p.y)){d.endsInLake=true;break;}
                    float current=point.y,best=current;Vector2 next=p;
                    for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)
                    {Vector2 q=p+new Vector2(dx*step,dz*step);if(q.x<10||q.y<10||q.x>f.recipe.Size-10||q.y>f.recipe.Size-10)continue;float h=f.Height(q.x,q.y);if(h<best){best=h;next=q;}}
                    if(next==p)break;int index=Mathf.RoundToInt(next.y/step)*2049+Mathf.RoundToInt(next.x/step);if(!visited.Add(index))break;p=next;
                }
                if(d.points.Count>8)result.Add(d);
            }
            int falls=0;
            foreach(var d in result)
            {
                for(int i=4;i<d.points.Count-4;i++)
                {
                    float drop=d.points[i-3].y-d.points[i+3].y;
                    if(drop<16||f.Water(d.points[i].x,d.points[i].z))continue;
                    f.landmarks.Add(new WorldLandmark{id="cascade-"+(++falls),name="Cascade candidate "+falls,kind=PlannedKind.Waterfall,position=d.points[i],region=ExpandedRecipeDefaults.Region(d.points[i].x,d.points[i].z)});break;
                }
                if(falls==3)break;
            }
            return result;
        }
        public static string Validate(ExpandedWorld world,ExpandedHeightfield f)
        {
            var errors=new List<string>();var sb=new StringBuilder();float min=float.MaxValue,max=0;
            for(int z=0;z<f.n;z++)for(int x=0;x<f.n;x++){float h=f.heights[z,x];if(float.IsNaN(h)||float.IsInfinity(h)||h<0||h>f.recipe.terrainHeight-1)throw new InvalidOperationException("Invalid or clipped world height");min=Mathf.Min(min,h);max=Mathf.Max(max,h);}
            float seam=0,derivative=0,paintSeam=0;int comparisons=0;
            int count=f.recipe.tilesPerAxis;
            foreach(var tile in world.tiles)
            {
                int res=tile.terrain.terrainData.heightmapResolution;
                foreach(bool east in new[]{true,false})
                {
                    var adjacent=world.tiles.Find(t=>t.x==tile.x+(east?1:0)&&t.z==tile.z+(east?0:1));if(!adjacent)continue;
                    var a=tile.terrain.terrainData.GetHeights(east?res-2:0,east?0:res-2,east?2:res,east?res:2);
                    var b=adjacent.terrain.terrainData.GetHeights(0,0,east?2:res,east?res:2);
                    for(int i=0;i<res;i++)
                    {
                        float av=east?a[i,1]:a[1,i],bv=east?b[i,0]:b[0,i];seam=Mathf.Max(seam,Mathf.Abs(av-bv)*f.recipe.terrainHeight);
                        float d1=(av-(east?a[i,0]:a[0,i]))*f.recipe.terrainHeight/f.cell,d2=((east?b[i,1]:b[1,i])-bv)*f.recipe.terrainHeight/f.cell;derivative=Mathf.Max(derivative,Mathf.Abs(Mathf.Atan(d1)-Mathf.Atan(d2))*Mathf.Rad2Deg);comparisons++;
                    }
                    if((east?tile.terrain.rightNeighbor:tile.terrain.topNeighbor)!=adjacent.terrain)errors.Add("Missing terrain neighbor: "+tile.tileId);
                    int ar=tile.terrain.terrainData.alphamapResolution;
                    var aa=tile.terrain.terrainData.GetAlphamaps(east?ar-1:0,east?0:ar-1,east?1:ar,east?ar:1);
                    var ab=adjacent.terrain.terrainData.GetAlphamaps(0,0,east?1:ar,east?ar:1);
                    for(int j=0;j<ar;j++)for(int k=0;k<aa.GetLength(2);k++)paintSeam=Mathf.Max(paintSeam,Mathf.Abs(east?aa[j,0,k]-ab[j,0,k]:aa[0,j,k]-ab[0,j,k]));
                }
                if(!tile.GetComponent<TerrainCollider>())errors.Add("Missing collider: "+tile.tileId);
                if(tile.terrain.terrainData.treeInstanceCount>0||tile.terrain.terrainData.detailPrototypes.Length>0)errors.Add("Unexpected population");
            }
            if(seam>.001f)errors.Add("Tile height seam exceeds 1 mm");
            if(paintSeam>.01f)errors.Add("Tile surface-weight seam exceeds 0.01");
            sb.AppendFormat("Terrain: {0} tiles; 4000 x 4000 m; height {1:F2}..{2:F2} m\nSeams: {3} samples; max mismatch {4:F6} m; max adjacent-cell slope change {5:F2} deg (curvature diagnostic, separate from shared-edge height mismatch; inspect crest shading visually)\n",world.tiles.Count,min,max,comparisons,seam,derivative);
            sb.AppendFormat("Maximum shared-edge surface-weight difference: {0:F6}\n",paintSeam);
            var counts=new int[10];foreach(var l in f.landmarks)counts[(int)l.kind]++;
            sb.AppendFormat("Landmarks: {0} lakes, {1} huts, {2} summits, {3} junctions, {4} viewpoints, {5} wildlife areas, {6} passes, {7} cascade candidates\n",counts[1],counts[2],counts[3],counts[4],counts[5],counts[6],counts[7],counts[8]);
            byte lakeId=0;
            foreach(var l in f.landmarks)
            {
                if(l.kind==PlannedKind.Lake)
                {
                    lakeId++;int area=0;for(int z=0;z<f.n;z++)for(int x=0;x<f.n;x++)if(f.lakeMask[z,x]==lakeId)area++;
                    float square=area*f.cell*f.cell;if(square<2500||square>180000)errors.Add("Implausible lake area: "+l.id);
                    sb.AppendFormat("{0}: area {1:F0} m2; floor {2:F1} m; water {3:F1} m; enclosed; approach {4:F0} m from center\n",l.id,square,l.position.y,l.waterLevel,l.approachDistance);
                }
                if(l.kind==PlannedKind.Hut)
                {
                    float slope=f.Slope(l.position.x,l.position.z),footprint=0;
                    for(int dz=-10;dz<=10;dz+=5)for(int dx=-10;dx<=10;dx+=5)footprint=Mathf.Max(footprint,f.Slope(l.position.x+dx,l.position.z+dz));
                    if(slope>3||footprint>6||f.Water(l.position.x,l.position.z))errors.Add("Unsuitable hut shelf: "+l.id);
                    sb.AppendFormat("{0}: slope {1:F2} deg, 20m footprint max {2:F2} deg; approach offset {3:F1} m\n",l.id,slope,footprint,l.approachDistance);
                }
                if(l.kind==PlannedKind.Summit)
                {
                    if(l.prominence<f.recipe.minimumSummitProminence)errors.Add("Summit prominence below recipe minimum: "+l.id);
                    for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)if(f.Height(l.position.x+dx*f.cell,l.position.z+dz*f.cell)>l.position.y+.05f)errors.Add("Summit marker is not a local maximum: "+l.id);
                    sb.AppendFormat("{0}: elevation {1:F1} m; approximate topographic prominence {2:F1} m (7.8m analysis grid); approach offset {3:F1} m\n",l.id,l.position.y,l.prominence,l.approachDistance);
                }
                if(l.kind!=PlannedKind.Waterfall&&l.kind!=PlannedKind.Wildlife&&!l.reachable)errors.Add("Unreachable planned destination: "+l.id);
            }
            float maxGrade=0,maxCrossSlope=0;int crossTile=0,wet=0;
            foreach(var c in world.corridors)
            {
                maxGrade=Mathf.Max(maxGrade,c.maximumGrade);
                for(int i=1;i<c.points.Count;i++)
                {
                    var p=c.points[i];if(f.Water(p.x,p.z))wet++;maxCrossSlope=Mathf.Max(maxCrossSlope,f.Slope(p.x,p.z));
                    if((int)(p.x/1000)!=(int)(c.points[i-1].x/1000)||(int)(p.z/1000)!=(int)(c.points[i-1].z/1000))crossTile++;
                }
            }
            if(wet>0)errors.Add("Corridors intersect water");
            if(maxGrade>f.recipe.maximumCorridorGrade+.15f)errors.Add("Corridor grade exceeds configured maximum plus 0.15deg sampling tolerance");
            sb.AppendFormat("Planning corridors: {0}; tile crossings {1}; max sampled longitudinal grade {2:F2} deg; max underlying terrain slope {3:F2} deg; water intersections {4}\n",world.corridors.Count,crossTile,maxGrade,maxCrossSlope,wet);
            sb.AppendLine("Corridors are sampled centerline feasibility only, not a walkable finished trail. Cross-slope earthworks, path width, switchback geometry and detailed trail carving remain unvalidated.");
            foreach(var d in world.drainage)sb.AppendFormat("{0}: {1} downhill samples; ends in planned lake: {2}; otherwise terminal depression/catchment candidate, not a simulated flowing stream\n",d.id,d.points.Count,d.endsInLake);
            sb.Insert(0,errors.Count==0?"PASS\n":"FAIL\n");foreach(var e in errors)sb.AppendLine("ERROR: "+e);
            return sb.ToString();
        }
    }
}

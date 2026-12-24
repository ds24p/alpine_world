using System;
using System.Collections.Generic;
using UnityEngine;
namespace Alpine.Expansion.Editor
{
    public sealed class ExpandedCorridorPlanner
    {
        const int N=513;
        static readonly int[] DX={1,-1,0,0,1,1,-1,-1,2,2,-2,-2,1,1,-1,-1};
        static readonly int[] DZ={0,0,1,-1,1,-1,1,-1,1,-1,1,-1,2,-2,2,-2};
        readonly ExpandedHeightfield field;
        readonly float spacing;
        readonly float[] height,slope,guideCost;
        readonly bool[] valid;
        float[] distance;
        int[] parent;
        public int reachableCells;
        public List<FeasibilityCorridor> corridors=new List<FeasibilityCorridor>();
        public ExpandedCorridorPlanner(ExpandedHeightfield f)
        {
            field=f;spacing=f.recipe.Size/(N-1);height=new float[N*N];slope=new float[N*N];guideCost=new float[N*N];valid=new bool[N*N];
            for(int z=0;z<N;z++)for(int x=0;x<N;x++){int i=z*N+x;float xx=x*spacing,zz=z*spacing;height[i]=f.Height(xx,zz);slope[i]=f.Slope(xx,zz);valid[i]=slope[i]<f.recipe.maximumPlanningTerrainSlope&&!f.Water(xx,zz)&&!f.Water(xx+3,zz)&&!f.Water(xx-3,zz)&&!f.Water(xx,zz+3)&&!f.Water(xx,zz-3);}
            var guides=new[]{f.recipe.mainValleyGuide,f.recipe.woodlandGuide,f.recipe.westernValleyGuide,f.recipe.easternValleyGuide};
            for(int z=0;z<N;z++)for(int x=0;x<N;x++)
            {
                Vector2 p=new Vector2(x*spacing,z*spacing);float distance=float.PositiveInfinity;
                foreach(var guide in guides)if(guide!=null)for(int j=1;j<guide.Length;j++){Vector2 ab=guide[j]-guide[j-1];float t=Mathf.Clamp01(Vector2.Dot(p-guide[j-1],ab)/Mathf.Max(.01f,ab.sqrMagnitude));distance=Mathf.Min(distance,Vector2.Distance(p,guide[j-1]+ab*t));}
                guideCost[z*N+x]=.72f+Mathf.SmoothStep(0,1,Mathf.InverseLerp(60,340,distance))*1.05f;
            }
        }
        public void Build()
        {
            var entry=field.landmarks.Find(l=>l.kind==PlannedKind.Entrance);
            int root=Nearest(entry.position,200,null,35);if(root<0)throw new InvalidOperationException("Entrance has no traversable planning cell");
            Search(root);
            foreach(var l in field.landmarks)
            {
                float radius=l.kind==PlannedKind.Lake?Mathf.Max(l.lakeRadii.x,l.lakeRadii.y)*1.6f+45:l.kind==PlannedKind.Summit?32:l.kind==PlannedKind.Hut?20:l.kind==PlannedKind.Viewpoint?260:130;
                int goal=Nearest(l.position,radius,distance,l.kind==PlannedKind.Hut?12:l.kind==PlannedKind.Viewpoint?32:field.recipe.maximumPlanningTerrainSlope);
                l.reachable=goal>=0;
                if(goal<0)
                {
                    if(l.kind==PlannedKind.Summit){int nearby=Nearest(l.position,1200,distance,field.recipe.maximumPlanningTerrainSlope);if(nearby>=0){l.approach=Point(nearby);l.approachDistance=Vector2.Distance(new Vector2(l.position.x,l.position.z),new Vector2(l.approach.x,l.approach.z));}}
                    continue;
                }
                l.approach=Point(goal);l.approachDistance=Vector2.Distance(new Vector2(l.position.x,l.position.z),new Vector2(l.approach.x,l.approach.z));
                if(l.kind==PlannedKind.Junction||l.kind==PlannedKind.Viewpoint||l.kind==PlannedKind.Pass||l.kind==PlannedKind.Wildlife)
                {l.position=l.approach;l.grade=slope[goal];}
                if(l.kind!=PlannedKind.Wildlife&&l.kind!=PlannedKind.Entrance)corridors.Add(Route(goal,l.id));
            }
            // Two further searches establish genuine regional alternatives rather than only a radial tree.
            foreach(string id in new[]{"pass-north","pass-east"})
            {
                var start=field.landmarks.Find(l=>l.id==id);if(!start.reachable)continue;
                int source=Nearest(start.approach,30,null,field.recipe.maximumPlanningTerrainSlope);Search(source);
                foreach(string target in new[]{"pass-west","hut-d","hut-e"})
                {
                    var l=field.landmarks.Find(v=>v.id==target);int goal=Nearest(l.approach,30,distance,field.recipe.maximumPlanningTerrainSlope);if(goal>=0)corridors.Add(Route(goal,id+"-alternative-to-"+target));
                }
            }
        }
        int Nearest(Vector3 p,float radius,float[] reached,float maxSlope)
        {
            int cx=Mathf.RoundToInt(p.x/spacing),cz=Mathf.RoundToInt(p.z/spacing),r=Mathf.CeilToInt(radius/spacing),best=-1;float score=float.MaxValue;
            for(int z=Mathf.Max(1,cz-r);z<Mathf.Min(N-1,cz+r+1);z++)for(int x=Mathf.Max(1,cx-r);x<Mathf.Min(N-1,cx+r+1);x++)
            {
                int i=z*N+x;if(!valid[i]||slope[i]>maxSlope||(reached!=null&&float.IsInfinity(reached[i])))continue;
                float d=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(x*spacing,z*spacing));if(d>radius)continue;
                float cost=d+slope[i]*.15f;if(cost<score){score=cost;best=i;}
            }
            return best;
        }
        void Search(int root)
        {
            distance=new float[N*N];parent=new int[N*N];for(int i=0;i<distance.Length;i++){distance[i]=float.PositiveInfinity;parent[i]=-1;}
            var heap=new MinHeap();distance[root]=0;heap.Push(root,0);reachableCells=0;
            while(heap.Count>0)
            {
                float cost;int current=heap.Pop(out cost);if(cost>distance[current])continue;reachableCells++;
                int x=current%N,z=current/N;
                for(int k=0;k<DX.Length;k++)
                {
                    int xx=x+DX[k],zz=z+DZ[k];if(xx<=0||zz<=0||xx>=N-1||zz>=N-1)continue;int next=zz*N+xx;if(!valid[next])continue;
                    float length=spacing*Mathf.Sqrt(DX[k]*DX[k]+DZ[k]*DZ[k]);
                    if(Mathf.Abs(height[next]-height[current])/length>Mathf.Tan(field.recipe.maximumCorridorGrade*Mathf.Deg2Rad))continue;
                    // Reject shortcuts through a steep cell or a lake between graph samples.
                    bool legal=true;float previous=height[current];int steps=Mathf.CeilToInt(length);float maxGrade=0;
                    for(int j=1;j<=steps;j++)
                    {
                        float t=j/(float)steps,px=(x+DX[k]*t)*spacing,pz=(z+DZ[k]*t)*spacing,h=field.Height(px,pz);
                        float grade=Mathf.Atan2(Mathf.Abs(h-previous),length/steps)*Mathf.Rad2Deg;
                        if(grade>field.recipe.maximumCorridorGrade-.2f||field.Water(px,pz)){legal=false;break;}maxGrade=Mathf.Max(maxGrade,grade);previous=h;
                    }
                    if(!legal)continue;
                    float candidate=cost+length*(1+Mathf.Pow(maxGrade/16,2)*.8f+slope[next]/90)*guideCost[next];
                    if(candidate>=distance[next])continue;distance[next]=candidate;parent[next]=current;heap.Push(next,candidate);
                }
            }
        }
        Vector3 Point(int i)=>new Vector3(i%N*spacing,height[i],i/N*spacing);
        FeasibilityCorridor Route(int goal,string id)
        {
            var c=new FeasibilityCorridor{destinationId=id};var reversed=new List<Vector3>();
            for(int i=goal;i>=0;i=parent[i])reversed.Add(Point(i));reversed.Reverse();
            if(reversed.Count>0)c.points.Add(reversed[0]);
            for(int i=1;i<reversed.Count;i++)
            {
                Vector3 a=reversed[i-1],b=reversed[i];int steps=Mathf.CeilToInt(Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z)));
                for(int j=1;j<=steps;j++){Vector3 p=Vector3.Lerp(a,b,j/(float)steps);p.y=field.Height(p.x,p.z);var previous=c.points[c.points.Count-1];float horizontal=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(previous.x,previous.z));c.length+=Vector3.Distance(previous,p);c.ascent+=Mathf.Max(0,p.y-previous.y);c.maximumGrade=Mathf.Max(c.maximumGrade,Mathf.Atan2(Mathf.Abs(p.y-previous.y),horizontal)*Mathf.Rad2Deg);c.points.Add(p);}
            }
            return c;
        }
        // Stable binary heap; tie ordering by index makes equal-cost searches deterministic.
        sealed class MinHeap
        {
            struct Item{public int id;public float cost;}
            readonly List<Item> data=new List<Item>();public int Count=>data.Count;
            static bool Less(Item a,Item b)=>a.cost<b.cost||(a.cost==b.cost&&a.id<b.id);
            public void Push(int id,float cost){var item=new Item{id=id,cost=cost};data.Add(item);int i=data.Count-1;while(i>0){int p=(i-1)/2;if(!Less(item,data[p]))break;data[i]=data[p];i=p;}data[i]=item;}
            public int Pop(out float cost){var first=data[0];var last=data[data.Count-1];data.RemoveAt(data.Count-1);if(data.Count>0){int i=0;while(i*2+1<data.Count){int child=i*2+1;if(child+1<data.Count&&Less(data[child+1],data[child]))child++;if(!Less(data[child],last))break;data[i]=data[child];i=child;}data[i]=last;}cost=first.cost;return first.id;}
        }
    }
}

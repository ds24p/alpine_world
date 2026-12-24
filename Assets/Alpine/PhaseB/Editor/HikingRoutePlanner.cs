using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Alpine.Expansion;
namespace Alpine.PhaseB.Editor
{
    public sealed class RouteRequest {public string a,b;public TrailDifficulty d;public string Id=>a+"__"+b+"__"+d;public RouteRequest(string a,string b,TrailDifficulty d){this.a=a;this.b=b;this.d=d;}}
    public sealed class HikingRoutePlanner
    {
        readonly TrailHeightfield f;readonly HikingNetworkSettings s;readonly int n;readonly float step;
        readonly float[] heights,slopes;readonly bool[] blocked;readonly uint[][] checkedLinks,allowedLinks;readonly Dictionary<int,List<int>> links=new Dictionary<int,List<int>>();
        readonly Dictionary<long,TrailDifficulty> classes=new Dictionary<long,TrailDifficulty>();readonly Dictionary<long,List<string>> provenance=new Dictionary<long,List<string>>();
        readonly Dictionary<int,TrailNode> anchors=new Dictionary<int,TrailNode>();
        public readonly Dictionary<string,TrailNode> named=new Dictionary<string,TrailNode>();
        static readonly Vector2Int[] directions=Directions();static readonly int[] dx=directions.Select(p=>p.x).ToArray(),dz=directions.Select(p=>p.y).ToArray();
        static Vector2Int[] Directions(){var list=new List<Vector2Int>();for(int z=-3;z<=3;z++)for(int x=-3;x<=3;x++){int a=Math.Abs(x),b=Math.Abs(z);while(b!=0){int t=b;b=a%b;a=t;}if(a==1)list.Add(new Vector2Int(x,z));}return list.OrderBy(p=>Mathf.Atan2(p.y,p.x)).ToArray();}
        public HikingRoutePlanner(TrailHeightfield f,HikingNetworkSettings s){this.f=f;this.s=s;n=s.planningResolution;step=4000f/(n-1);heights=new float[n*n];slopes=new float[n*n];blocked=new bool[n*n];checkedLinks=new uint[3][];allowedLinks=new uint[3][];for(int d=0;d<3;d++){checkedLinks[d]=new uint[n*n];allowedLinks[d]=new uint[n*n];}for(int z=0;z<n;z++)for(int x=0;x<n;x++){int i=z*n+x;heights[i]=f.H(x*step,z*step);slopes[i]=f.Slope(x*step,z*step);blocked[i]=f.Water(x*step,z*step,8);}}
        public TrailNode Add(WorldLandmark l)
        {
            Vector3 p=l.position;if(l.kind==PlannedKind.Junction&&l.id=="junction-21")p=f.source.landmarks.Find(a=>a.id=="pass-north").position;
            if(l.kind==PlannedKind.Lake)
            {
                float best=float.PositiveInfinity;Vector3 chosen=p;
                for(int z=-45;z<=45;z++)for(int x=-45;x<=45;x++){Vector3 q=f.P(p.x+x*step,p.z+z*step);if(f.Water(q.x,q.z,10)||q.y<l.waterLevel+2)continue;float score=Vector3.Distance(q,l.approach)+Mathf.Abs(q.y-l.waterLevel-5)*4+f.Slope(q.x,q.z)*2;if(score<best){best=score;chosen=q;}}p=chosen;
            }
            if(l.kind==PlannedKind.Hut)p+=new Vector3(9,0,-9);
            int cell=Cell(p);if(blocked[cell]){float best=float.PositiveInfinity;int chosen=cell;for(int z=-12;z<=12;z++)for(int x=-12;x<=12;x++){int xx=cell%n+x,zz=cell/n+z;if(xx<0||zz<0||xx>=n||zz>=n)continue;int c=zz*n+xx;if(!blocked[c]&&x*x+z*z<best){best=x*x+z*z;chosen=c;}}cell=chosen;}
            // Native peak coordinates are retained in metadata; graph arrival is the nearest planning cell.
            var node=new TrailNode{id=l.id,displayName=l.name,kind=l.kind==PlannedKind.Entrance?TrailNodeKind.Start:l.kind==PlannedKind.Junction?TrailNodeKind.Junction:l.kind==PlannedKind.Hut?TrailNodeKind.Hut:l.kind==PlannedKind.Lake?TrailNodeKind.Lake:l.kind==PlannedKind.Summit?TrailNodeKind.Summit:TrailNodeKind.Waypoint,position=Point(cell)};
            if(anchors.ContainsKey(cell))return anchors[cell];anchors[cell]=node;named[l.id]=node;return node;
        }
        int Cell(Vector3 p)=>Mathf.Clamp(Mathf.RoundToInt(p.z/step),0,n-1)*n+Mathf.Clamp(Mathf.RoundToInt(p.x/step),0,n-1);
        Vector3 Point(int c)=>new Vector3(c%n*step,heights[c],c/n*step);
        static long Key(int a,int b)=>(long)Math.Min(a,b)<<32|(uint)Math.Max(a,b);
        public bool Route(RouteRequest r,out string reason,bool retainReviewDetour=false,bool adaptiveMargin=false)
        {
            reason="";if(!named.ContainsKey(r.a)||!named.ContainsKey(r.b)){reason="Missing endpoint";return false;}
            string startId=r.a,goalId=r.b;if(startId.StartsWith("lake-")){startId=r.b;goalId=r.a;}int start=Cell(named[startId].position),goal=Cell(named[goalId].position);
            var cost=new float[n*n];var prev=new int[n*n];for(int i=0;i<cost.Length;i++){cost[i]=float.PositiveInfinity;prev[i]=-1;}cost[start]=0;
            var open=new Heap();open.Push(start,0);int visited=0;float margin=adaptiveMargin?Mathf.Min(1.5f,s.gradeMargin):s.gradeMargin;float tangent=Mathf.Tan((s.Limit(r.d)-margin)*Mathf.Deg2Rad);
            while(open.Count>0)
            {
                int c=open.Pop(out float priority);if(priority>cost[c]+Heuristic(c,goal)+.01f)continue;if(c==goal)break;if(++visited>n*n*3)break;
                int x=c%n,z=c/n;
                for(int k=0;k<dx.Length;k++)
                {
                    int nx=x+dx[k],nz=z+dz[k];if(nx<2||nz<2||nx>=n-2||nz>=n-2)continue;int next=nz*n+nx;if(blocked[next])continue;
                    float run=step*Mathf.Sqrt(dx[k]*dx[k]+dz[k]*dz[k]);if(Mathf.Abs(heights[next]-heights[c])>run*tangent)continue;
                    int category=(int)r.d;uint bit=1u<<k;bool okay=(allowedLinks[category][c]&bit)!=0;
                    if((checkedLinks[category][c]&bit)==0){okay=true;int count=Mathf.CeilToInt(run/2);for(int j=1;j<=count;j++){float t=j/(float)count,px=Mathf.Lerp(x,nx,t)*step,pz=Mathf.Lerp(z,nz,t)*step,h=f.H(px,pz);int sample=Mathf.Clamp(Mathf.RoundToInt(pz/step),0,n-1)*n+Mathf.Clamp(Mathf.RoundToInt(px/step),0,n-1);if(blocked[sample]||Mathf.Abs(h-Mathf.Lerp(heights[c],heights[next],t))>s.Cut(r.d)){okay=false;break;}}checkedLinks[category][c]|=bit;if(okay)allowedLinks[category][c]|=bit;}if(!okay)continue;
                    float turn=0;if(prev[c]>=0){Vector3 a=Point(c)-Point(prev[c]),b=Point(next)-Point(c);a.y=b.y=0;float angle=Vector3.Angle(a,b);turn=angle*angle*.0008f;}
                    float cross=(slopes[c]+slopes[next])*.5f;float reuse=classes.ContainsKey(Key(c,next))?.78f:1;
                    float candidate=cost[c]+run*(1+cross*cross*.0006f+turn)*reuse;
                    if(candidate>=cost[next])continue;cost[next]=candidate;prev[next]=c;open.Push(next,candidate+Heuristic(next,goal));
                }
            }
            if(prev[goal]<0&&goalId.StartsWith("lake-"))
            {
                var lake=f.source.landmarks.Find(l=>l.id==goalId);float best=float.PositiveInfinity;int alternative=-1;
                for(int c=0;c<cost.Length;c++){if(float.IsInfinity(cost[c])||blocked[c])continue;Vector3 p=Point(c);float distance=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(lake.position.x,lake.position.z));if(distance>Mathf.Max(lake.lakeRadii.x,lake.lakeRadii.y)*1.9f||!f.Water(p.x,p.z,23)||p.y<lake.waterLevel+2)continue;float score=distance+Mathf.Abs(p.y-lake.waterLevel-4)*5+cost[c]*.03f;if(score<best&&!anchors.ContainsKey(c)){best=score;alternative=c;}}
                if(alternative>=0){var node=named[goalId];anchors.Remove(goal);goal=alternative;node.position=Point(goal);anchors[goal]=node;}
            }
            if(prev[goal]<0){reason="No water-safe terrain route at assigned "+s.Limit(r.d)+"° (search margin "+s.gradeMargin+"°)";return false;}
            var path=new List<int>();int current=goal;while(current!=start){path.Add(current);current=prev[current];}path.Add(start);path.Reverse();
            float length=0;for(int i=1;i<path.Count;i++)length+=Vector3.Distance(Point(path[i-1]),Point(path[i]));float direct=Vector3.Distance(Point(start),Point(goal));if(length>direct*s.detourFactor+s.detourAllowance){reason="Detour budget exceeded: "+length.ToString("F0")+" m";float physicalMinimum=Mathf.Abs(heights[start]-heights[goal])/tangent;if(!retainReviewDetour||length>Mathf.Max(direct*6+500,physicalMinimum*3+500))return false;}
            for(int i=1;i<path.Count;i++){int a=path[i-1],b=path[i];if(!links.ContainsKey(a))links[a]=new List<int>();if(!links.ContainsKey(b))links[b]=new List<int>();if(!links[a].Contains(b))links[a].Add(b);if(!links[b].Contains(a))links[b].Add(a);long key=Key(a,b);if(!classes.ContainsKey(key)||r.d<classes[key])classes[key]=r.d;if(!provenance.ContainsKey(key))provenance[key]=new List<string>();provenance[key].Add(r.Id);}
            return true;
        }
        float Heuristic(int c,int goal)=>Vector2.Distance(new Vector2(c%n,c/n),new Vector2(goal%n,goal/n))*step*.75f;
        HashSet<int> Reachable(string start)
        {
            var seen=new HashSet<int>();var queue=new Queue<int>();int cell=Cell(named[start].position);seen.Add(cell);queue.Enqueue(cell);while(queue.Count>0){int c=queue.Dequeue();if(!links.ContainsKey(c))continue;foreach(int next in links[c])if(seen.Add(next))queue.Enqueue(next);}return seen;
        }
        public void ConnectRegions(HikingNetwork net)
        {
            var attempted=new HashSet<string>();
            for(int iteration=0;iteration<4;iteration++)
            {
                var reachable=Reachable("entrance");var pending=named.Values.Where(v=>!reachable.Contains(Cell(v.position))).OrderBy(v=>v.id).ToList();if(pending.Count==0)return;bool progress=false;
                foreach(var target in pending)
                {
                    reachable=Reachable("entrance");if(reachable.Contains(Cell(target.position)))continue;
                    var candidates=named.Values.Where(v=>reachable.Contains(Cell(v.position))).OrderBy(v=>Vector3.Distance(v.position,target.position)+Mathf.Abs(v.position.y-target.position.y)*1.2f).Take(12).ToList();
                    foreach(var from in candidates)
                    {
                        // Explicit new alternatives, not difficulty promotion of rejected primary requests.
                        foreach(var d in target.kind==TrailNodeKind.Summit?new[]{TrailDifficulty.Difficult}:new[]{TrailDifficulty.Moderate,TrailDifficulty.Difficult})
                        {
                            var request=new RouteRequest(from.id,target.id,d);if(!attempted.Add(request.Id))continue;PhaseBJobs.Status("Alternative "+request.Id);
                            if(Route(request,out _,false,true)){progress=true;break;}
                        }
                        if(Reachable("entrance").Contains(Cell(target.position)))break;
                    }
                    if(!Reachable("entrance").Contains(Cell(target.position)))foreach(var from in candidates.Take(3))
                    {
                        var request=new RouteRequest(from.id,target.id,TrailDifficulty.Difficult);PhaseBJobs.Status("Reviewable scenic detour "+request.Id);
                        if(Route(request,out string reason,true,true)){progress=true;if(reason.Length>0)net.unresolved.Add(new RouteReview{id=request.Id,from=from.id,to=target.id,assignedDifficulty=request.d,reason="GENERATED grade-constrained scenic alternative; geographic review required. "+reason});break;}
                    }
                }
                if(!progress)break;
            }
        }
        public void Finish(HikingNetwork net)
        {
            foreach(var pair in links)
            {
                bool boundary=pair.Value.Count!=2||anchors.ContainsKey(pair.Key)||classes[Key(pair.Key,pair.Value[0])]!=classes[Key(pair.Key,pair.Value[1])];
                if(!boundary)continue;if(!anchors.ContainsKey(pair.Key))anchors[pair.Key]=new TrailNode{id="merge-"+pair.Key,displayName="Trail junction "+pair.Key,kind=pair.Value.Count>=3?TrailNodeKind.Junction:TrailNodeKind.Waypoint,position=Point(pair.Key)};
            }
            net.graph.nodes=anchors.OrderBy(p=>p.Key).Select(p=>p.Value).ToList();var used=new HashSet<long>();
            foreach(var pair in anchors.OrderBy(p=>p.Key))
            {
                if(!links.ContainsKey(pair.Key))continue;foreach(int first in links[pair.Key].OrderBy(x=>x))
                {
                    if(used.Contains(Key(pair.Key,first)))continue;var cells=new List<int>{pair.Key};int previous=pair.Key,c=first;var sources=new HashSet<string>();TrailDifficulty d=classes[Key(previous,c)];
                    while(true){long key=Key(previous,c);used.Add(key);foreach(var sourceId in provenance[key])sources.Add(sourceId);cells.Add(c);if(anchors.ContainsKey(c))break;int next=links[c][0]==previous?links[c][1]:links[c][0];previous=c;c=next;}
                    string id="trail-"+Math.Min(pair.Key,c)+"-"+Math.Max(pair.Key,c)+"-"+TiledTrailCarver.Stable(string.Join("-",cells)).ToString("X8");var raw=cells.Select(Point).ToList();var points=Curve(raw,d);
                    var edge=new TrailEdge{id=id,from=pair.Value.id,to=anchors[c].id,difficulty=d,points=points};net.graph.edges.Add(edge);Vector2 visual=s.Visual(d);
                    net.segments.Add(new WalkingSegment{id=id,from=edge.from,to=edge.to,difficulty=d,walkingWidth=s.Width(d),visualWidthMin=visual.x,visualWidthMax=visual.y,design=new List<Vector3>(points),sourceRequests=sources.OrderBy(x=>x).ToList()});
                }
            }
            foreach(var node in net.graph.nodes)if(node.kind==TrailNodeKind.Junction&&net.graph.edges.Count(e=>e.from==node.id||e.to==node.id)<3)node.kind=TrailNodeKind.Waypoint;
        }
        List<Vector3> Curve(List<Vector3> raw,TrailDifficulty d)
        {
            // Corner cutting is conservative: each rounded vertex remains close to its contour route.
            var rounded=new List<Vector3>{raw[0]};for(int i=1;i<raw.Count-1;i++){Vector3 a=Vector3.Lerp(raw[i],raw[i-1],.18f),b=Vector3.Lerp(raw[i],raw[i+1],.18f);rounded.Add(a);rounded.Add(b);}rounded.Add(raw[raw.Count-1]);
            var points=new List<Vector3>{rounded[0]};for(int i=1;i<rounded.Count;i++){float dist=Vector3.Distance(rounded[i-1],rounded[i]);int count=Mathf.Max(1,Mathf.CeilToInt(dist/.65f));for(int j=1;j<=count;j++)points.Add(Vector3.Lerp(rounded[i-1],rounded[i],j/(float)count));}
            // Smooth the profile without changing endpoint heights. Grade-limited routes retain spare capacity for native rasterization.
            for(int pass=0;pass<5;pass++){var copy=points.ToArray();for(int i=1;i<points.Count-1;i++){Vector3 p=points[i];p.y=(copy[i-1].y+copy[i].y*2+copy[i+1].y)*.25f;points[i]=p;}}
            return points;
        }
        sealed class Heap
        {
            readonly List<(int,float)> a=new List<(int,float)>();public int Count=>a.Count;
            public void Push(int v,float p){a.Add((v,p));int i=a.Count-1;while(i>0){int parent=(i-1)/2;if(a[parent].Item2<=p)break;a[i]=a[parent];i=parent;}a[i]=(v,p);}
            public int Pop(out float p){var root=a[0];var last=a[a.Count-1];a.RemoveAt(a.Count-1);int i=0;while(i*2+1<a.Count){int child=i*2+1;if(child+1<a.Count&&a[child+1].Item2<a[child].Item2)child++;if(a[child].Item2>=last.Item2)break;a[i]=a[child];i=child;}if(a.Count>0)a[i]=last;p=root.Item2;return root.Item1;}
        }
    }
}

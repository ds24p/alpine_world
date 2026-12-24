using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Alpine.PhaseB.Editor
{
    public sealed class TiledTrailCarver
    {
        public readonly float[,] visual;readonly TrailHeightfield f;readonly HikingNetwork net;
        public TiledTrailCarver(TrailHeightfield f,HikingNetwork net){this.f=f;this.net=net;visual=new float[f.n,f.n];}
        public void Carve()
        {
            int n=f.n;var nearest=new float[n,n];var targets=new float[n,n];var widths=new float[n,n];var limits=new byte[n,n];var active=new List<int>();for(int z=0;z<n;z++)for(int x=0;x<n;x++)nearest[z,x]=float.PositiveInfinity;
            foreach(var segment in net.segments)
            {
                var points=segment.design;float distance=0;int hash=Stable(segment.id)^net.settings.seed;
                for(int i=1;i<points.Count;i++)
                {
                    Vector3 a=points[i-1],b=points[i];Vector2 av=new Vector2(a.x,a.z),bv=new Vector2(b.x,b.z),delta=bv-av;float length=delta.magnitude;if(length<.001f)continue;
                    float walk=segment.walkingWidth*.5f+1.6f; // Native bilinear samples need support outside the tested corridor.
                    float shoulder=net.settings.shoulder*(.85f+.15f*Mathf.Sin(distance*.08f+hash%31));float radius=walk+shoulder;
                    int minX=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(a.x,b.x)-radius)/f.step)),maxX=Mathf.Min(n-1,Mathf.CeilToInt((Mathf.Max(a.x,b.x)+radius)/f.step));
                    int minZ=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(a.z,b.z)-radius)/f.step)),maxZ=Mathf.Min(n-1,Mathf.CeilToInt((Mathf.Max(a.z,b.z)+radius)/f.step));
                    float vwidth=Mathf.Lerp(segment.visualWidthMin,segment.visualWidthMax,.5f+.3f*Mathf.Sin(distance*.047f+hash%27)+.2f*Mathf.Sin(distance*.13f));
                    for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++)
                    {
                        Vector2 p=new Vector2(x*f.step,z*f.step);float t=Mathf.Clamp01(Vector2.Dot(p-av,delta)/delta.sqrMagnitude),d=Vector2.Distance(p,av+delta*t);if(d>radius||f.Water(p.x,p.y,3))continue;
                        if(d<nearest[z,x]){nearest[z,x]=d;targets[z,x]=Mathf.Lerp(a.y,b.y,t);widths[z,x]=walk;}
                        if(d<=walk){byte limit=(byte)((int)segment.difficulty+1);if(limits[z,x]==0){active.Add(z*n+x);limits[z,x]=limit;}else limits[z,x]=Math.Min(limits[z,x],limit);}
                        float edgeNoise=.06f*Mathf.Sin(p.x*1.7f+p.y*.8f)+.05f*Mathf.Sin(p.y*2.3f);visual[z,x]=Mathf.Max(visual[z,x],1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(vwidth*.5f-.22f,vwidth*.5f+.38f,d+edgeNoise)));
                    }
                    distance+=length;
                }
            }
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)if(!float.IsInfinity(nearest[z,x])){float blend=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(widths[z,x],widths[z,x]+net.settings.shoulder,nearest[z,x]));f.height[z,x]=Mathf.Lerp(f.original[z,x],targets[z,x],blend);}
            // Unity's native Terrain height lattice uses 32766 normalized intervals. Constrain integer
            // height units directly: rounding a floating-point bench later can otherwise violate grade.
            float unit=1400f/32766;var queue=new Queue<int>(active);var queued=new HashSet<int>(active);
            foreach(int cell in active)f.height[cell/n,cell%n]=Mathf.Round(f.height[cell/n,cell%n]/unit);
            while(queue.Count>0)
            {
                int cell=queue.Dequeue();queued.Remove(cell);int x=cell%n,z=cell/n;
                for(int k=0;k<8;k++){int dx=k<3?-1:k<5?0:1,dz=k<3?k-1:k<5?(k==3?-1:1):k-6;int xx=x+dx,zz=z+dz;if(xx<0||zz<0||xx>=n||zz>=n||limits[zz,xx]==0)continue;var d=(TrailDifficulty)(Math.Min(limits[z,x],limits[zz,xx])-1);int max=Allowed(d,dx,dz,unit);float ceiling=f.height[z,x]+max;if(f.height[zz,xx]<=ceiling)continue;f.height[zz,xx]=ceiling;int other=zz*n+xx;if(queued.Add(other))queue.Enqueue(other);}
            }
            foreach(var l in f.source.landmarks)if(l.kind==Alpine.Expansion.PlannedKind.Summit){int x=Mathf.RoundToInt(l.position.x/f.step),z=Mathf.RoundToInt(l.position.z/f.step);if(limits[z,x]==0)continue;f.height[z,x]=Mathf.Round(f.original[z,x]/unit);int cell=z*n+x;if(queued.Add(cell))queue.Enqueue(cell);}
            // Keep summit height fixed and propagate a bounded, grade-safe landing around it.
            while(queue.Count>0){int cell=queue.Dequeue();queued.Remove(cell);int x=cell%n,z=cell/n;for(int k=0;k<8;k++){int dx=k<3?-1:k<5?0:1,dz=k<3?k-1:k<5?(k==3?-1:1):k-6,xx=x+dx,zz=z+dz;if(xx<0||zz<0||xx>=n||zz>=n||limits[zz,xx]==0)continue;var d=(TrailDifficulty)(Math.Min(limits[z,x],limits[zz,xx])-1);float floor=f.height[z,x]-Allowed(d,dx,dz,unit);if(f.height[zz,xx]>=floor)continue;f.height[zz,xx]=floor;int other=zz*n+xx;if(queued.Add(other))queue.Enqueue(other);}}
            foreach(int cell in active)f.height[cell/n,cell%n]*=unit;
            foreach(var s in net.segments)for(int i=0;i<s.design.Count;i++){var p=s.design[i];p.y=f.H(p.x,p.z);s.design[i]=p;}
            foreach(var e in net.graph.edges){var s=net.segments.Find(v=>v.id==e.id);e.points=new List<Vector3>(s.design);}
            foreach(var node in net.graph.nodes)node.position=f.P(node.position.x,node.position.z);
            // Keep the exact authored summit sample and lake floors. All other modifications remain local to paths.
            foreach(var l in f.source.landmarks)if(l.kind==Alpine.Expansion.PlannedKind.Summit){int x=Mathf.RoundToInt(l.position.x/f.step),z=Mathf.RoundToInt(l.position.z/f.step);f.height[z,x]=f.original[z,x];}
        }
        public static int Stable(string value){unchecked{int h=23;foreach(char c in value)h=h*31+c;return h&0x7fffffff;}}
        int Allowed(TrailDifficulty d,int dx,int dz,float unit)=>Mathf.Max(1,Mathf.FloorToInt(Mathf.Tan((net.settings.Limit(d)-1.5f)*Mathf.Deg2Rad)*f.step*Mathf.Sqrt(dx*dx+dz*dz)/unit));
    }
}

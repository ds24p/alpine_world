using System;
using System.Collections.Generic;
using UnityEngine;
using Alpine.Expansion;
namespace Alpine.PhaseB.Editor
{
    // One world-space lattice owns border samples. Terrain tiles never carve independently.
    public sealed class TrailHeightfield
    {
        public readonly int n;public readonly float step;public float[,] height,original;
        public bool[,] wet;public ExpandedWorld source;
        public TrailHeightfield(ExpandedWorld w,int resolution)
        {
            source=w;n=(resolution-1)*4+1;step=4000f/(n-1);height=new float[n,n];
            int sn=2049;var saved=new float[sn,sn];
            foreach(var t in w.tiles){var a=t.terrain.terrainData.GetHeights(0,0,513,513);for(int z=0;z<513;z++)for(int x=0;x<513;x++)saved[t.z*512+z,t.x*512+x]=a[z,x]*1400;}
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)height[z,x]=Sample(saved,x*2048f/(n-1),z*2048f/(n-1));
            original=(float[,])height.Clone();wet=new bool[sn,sn];
            foreach(var lake in w.landmarks)if(lake.kind==PlannedKind.Lake)
            {
                var q=new Queue<int>();int sx=Mathf.RoundToInt(lake.position.x/4000*2048),sz=Mathf.RoundToInt(lake.position.z/4000*2048);q.Enqueue(sz*sn+sx);wet[sz,sx]=true;
                while(q.Count>0){int v=q.Dequeue(),x=v%sn,z=v/sn;for(int k=0;k<4;k++){int nx=x+(k==0?1:k==1?-1:0),nz=z+(k==2?1:k==3?-1:0);if(nx<0||nz<0||nx>=sn||nz>=sn||wet[nz,nx]||saved[nz,nx]>lake.waterLevel+.5f)continue;wet[nz,nx]=true;q.Enqueue(nz*sn+nx);}}
            }
        }
        public static float Sample(float[,] a,float x,float z){int w=a.GetLength(1),h=a.GetLength(0);x=Mathf.Clamp(x,0,w-1.001f);z=Mathf.Clamp(z,0,h-1.001f);int ix=(int)x,iz=(int)z;return Mathf.Lerp(Mathf.Lerp(a[iz,ix],a[iz,ix+1],x-ix),Mathf.Lerp(a[iz+1,ix],a[iz+1,ix+1],x-ix),z-iz);}
        public float H(float x,float z,bool before=false)=>Sample(before?original:height,x/step,z/step);
        public bool Water(float x,float z,float buffer=5){for(int k=0;k<9;k++){float a=k*Mathf.PI*.25f,dist=k==8?0:buffer;int ix=Mathf.Clamp(Mathf.RoundToInt((x+Mathf.Cos(a)*dist)/4000*2048),0,2048),iz=Mathf.Clamp(Mathf.RoundToInt((z+Mathf.Sin(a)*dist)/4000*2048),0,2048);if(wet[iz,ix])return true;}return false;}
        public Vector3 P(float x,float z)=>new Vector3(x,H(x,z),z);
        public float Slope(float x,float z){float dx=(H(x+3,z)-H(x-3,z))/6,dz=(H(x,z+3)-H(x,z-3))/6;return Mathf.Atan(Mathf.Sqrt(dx*dx+dz*dz))*Mathf.Rad2Deg;}
    }
}

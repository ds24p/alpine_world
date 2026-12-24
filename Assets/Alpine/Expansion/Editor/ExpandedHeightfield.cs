using System;
using System.Collections.Generic;
using UnityEngine;
namespace Alpine.Expansion.Editor
{
    public sealed class ExpandedHeightfield
    {
        public readonly ExpandedWorldSettings recipe;
        public float[,] heights;
        public byte[,] lakeMask;
        public readonly int n;
        public readonly float cell;
        public List<WorldLandmark> landmarks=new List<WorldLandmark>();
        public ExpandedHeightfield(ExpandedWorldSettings s){recipe=s;n=s.tilesPerAxis*(s.tileResolution-1)+1;cell=s.Size/(n-1);}
        float Noise(float x,float z,float scale,int salt)=>Mathf.PerlinNoise(x/scale+recipe.seed*.0137f+salt*17.3f,z/scale+recipe.seed*.0191f+salt*11.7f)*2-1;
        static float Dist(Vector2 p,Vector2 a,Vector2 b){var v=b-a;return Vector2.Distance(p,a+v*Mathf.Clamp01(Vector2.Dot(p-a,v)/Mathf.Max(.01f,v.sqrMagnitude)));}
        public float Base(float x,float z)
        {
            var p=new Vector2(x+Noise(x,z,680,1)*43,z+Noise(x,z,770,2)*32);
            float mass=0;
            foreach(var ridge in recipe.ridges)
            {
                float d=float.MaxValue;for(int i=1;i<ridge.points.Length;i++)d=Mathf.Min(d,Dist(p,ridge.points[i-1],ridge.points[i]));
                float q=d/ridge.width;
                float profile=(.68f*Mathf.Exp(-q*q)+.32f*Mathf.Exp(-q*q*9));
                float value=ridge.height*profile*(1+Noise(p.x,p.y,280,4)*.15f);
                float blend=Mathf.Max(0,45-Mathf.Abs(value-mass))/45;
                mass=Mathf.Max(value,mass)+blend*blend*11.25f;
            }
            float peak=0;
            foreach(var l in recipe.locations)if(l.kind==PlannedKind.Summit&&l.region!="Heritage")
            {
                Vector2 delta=p-l.point;float angle=(l.point.x*.017f+l.point.y*.011f);
                float dx=(delta.x*Mathf.Cos(angle)+delta.y*Mathf.Sin(angle))/310;
                float dz=(-delta.x*Mathf.Sin(angle)+delta.y*Mathf.Cos(angle))/220;
                float q=Mathf.Pow(Mathf.Abs(dx),1.65f)+Mathf.Pow(Mathf.Abs(dz),1.65f);
                peak+=250*Mathf.Exp(-q);
            }
            float rough=Mathf.Lerp(.5f,1.8f,Mathf.Clamp01((mass+peak)/500));
            float detail=(Noise(x,z,530,7)*24+Noise(x,z,170,11)*10+Noise(x,z,62,13)*3.5f+Noise(x,z,23,17)*.8f)*rough;
            float folded=Noise(p.x+Noise(x,z,290,23)*45,p.y,130,29);
            float incision=Mathf.Pow(1-Mathf.Sqrt(folded*folded+.035f),2)*Mathf.Clamp01(mass/160)*12;
            float valleyX=2000+Mathf.Sin(z/460)*105;
            float valley=Mathf.Exp(-Mathf.Pow((x-valleyX)/420,2))*35;
            float h=75+z*.055f+mass+peak+detail-incision-valley;
            // Broad saddle depressions reserve possible regional crossings, without grading any paths.
            foreach(var l in recipe.locations)if(l.kind==PlannedKind.Pass)
            {
                float d=Vector2.Distance(new Vector2(x,z),l.point);
                float w=Mathf.Exp(-d*d/(150*150));h-=Mathf.Min(mass*.35f,100)*w;
            }
            return Mathf.Max(15,h);
        }
        public void Generate()
        {
            heights=new float[n,n];for(int z=0;z<n;z++)for(int x=0;x<n;x++)heights[z,x]=Base(x*cell,z*cell);
            Thermal(recipe.thermalPasses);
            var source=recipe.referenceTerrain;var reference=source.GetHeights(0,0,source.heightmapResolution,source.heightmapResolution);
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)
            {
                float xx=x*cell-recipe.referenceOffset.x,zz=z*cell-recipe.referenceOffset.y;
                float edge=Mathf.Min(xx,zz,source.size.x-xx,source.size.z-zz);
                if(edge<=0)continue;
                float old=Alpine.Editor.AlpineGeographyHeightfield.Sample(reference,xx/source.size.x*(source.heightmapResolution-1),zz/source.size.z*(source.heightmapResolution-1))*source.size.y;
                float oval=Mathf.Sqrt(Mathf.Pow((xx-1000)/1100,2)+Mathf.Pow((zz-1100)/1200,2));
                float inherited=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.50f,1,oval));
                foreach(var anchor in recipe.locations)if(anchor.region=="Heritage"&&anchor.kind==PlannedKind.Summit)
                {
                    float d=Vector2.Distance(new Vector2(x*cell,z*cell),anchor.point);inherited=Mathf.Max(inherited,Mathf.Exp(-d*d/(240*240)));
                }
                float weight=Mathf.SmoothStep(0,1,Mathf.Clamp01(edge/recipe.referenceBlendMargin))*inherited;heights[z,x]=Mathf.Lerp(heights[z,x],old,weight);
            }
            // Relax steep inherited banks and cliff-like joins in the NEW copy only.
            Thermal(recipe.postBlendThermalPasses);
            // Erode the mountain masses before imposing the final basin/shelf constraints.
            // Otherwise erosion could breach a newly reserved high tarn's rim.
            TalusEnvelope();
            Weathering();
            foreach(var l in recipe.locations)
            {
                float water=0;
                if(l.kind==PlannedKind.Lake||(l.region!="Heritage"&&l.kind==PlannedKind.Hut))
                {
                    float level=Height(l.point.x,l.point.y)-(l.kind==PlannedKind.Lake?3:0);
                    if(l.kind==PlannedKind.Lake&&l.region=="Heritage")level=Alpine.Editor.AlpineGeographyHeightfield.Sample(reference,(l.point.x-recipe.referenceOffset.x)/source.size.x*(source.heightmapResolution-1),(l.point.y-recipe.referenceOffset.y)/source.size.z*(source.heightmapResolution-1))*source.size.y+l.lakeDepth;
                    if(l.kind==PlannedKind.Lake)water=level;
                    float radius=l.kind==PlannedKind.Lake?Mathf.Max(l.lakeRadii.x,l.lakeRadii.y)*2.1f:48;
                    int x0=Mathf.Max(0,(int)((l.point.x-radius)/cell)),x1=Mathf.Min(n-1,Mathf.CeilToInt((l.point.x+radius)/cell));
                    int z0=Mathf.Max(0,(int)((l.point.y-radius)/cell)),z1=Mathf.Min(n-1,Mathf.CeilToInt((l.point.y+radius)/cell));
                    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
                    {
                        float dx=x*cell-l.point.x,dz=z*cell-l.point.y;
                        if(l.kind==PlannedKind.Hut){float w=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(15,48,Mathf.Sqrt(dx*dx+dz*dz)));heights[z,x]=Mathf.Lerp(heights[z,x],level,w);}
                        else
                        {
                            float a=l.rotation*Mathf.Deg2Rad,xx=dx*Mathf.Cos(a)+dz*Mathf.Sin(a),zz=-dx*Mathf.Sin(a)+dz*Mathf.Cos(a);
                            float theta=Mathf.Atan2(zz,xx);
                            float shape=1+.10f*Mathf.Sin(theta*3+l.shapePhase)+.055f*Mathf.Sin(theta*5+.7f)+.035f*Mathf.Sin(theta*2+2);
                            float q=Mathf.Sqrt(xx*xx/(l.lakeRadii.x*l.lakeRadii.x)+zz*zz/(l.lakeRadii.y*l.lakeRadii.y))/shape;
                            float floor=level-l.lakeDepth+(l.lakeDepth+5)*Mathf.Pow(q,2.4f);
                            // One continuous profile across the shoreline: no conditional height jump at q=1.
                            float target=floor;
                            float w=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,1.95f,q));heights[z,x]=Mathf.Lerp(heights[z,x],target,w);
                        }
                    }
                }
                Vector2 p=l.point;
                if(l.kind==PlannedKind.Summit)
                {
                    int cx=Mathf.RoundToInt(p.x/cell),cz=Mathf.RoundToInt(p.y/cell),r=Mathf.CeilToInt(130/cell),bx=cx,bz=cz;
                    for(int z=Mathf.Max(1,cz-r);z<Mathf.Min(n-1,cz+r);z++)for(int x=Mathf.Max(1,cx-r);x<Mathf.Min(n-1,cx+r);x++)if(heights[z,x]>heights[bz,bx]){bx=x;bz=z;}
                    for(int i=0;i<150;i++){int xx=bx,zz=bz;for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)if(bx+dx>0&&bx+dx<n-1&&bz+dz>0&&bz+dz<n-1&&heights[bz+dz,bx+dx]>heights[zz,xx]){xx=bx+dx;zz=bz+dz;}if(xx==bx&&zz==bz)break;bx=xx;bz=zz;}
                    p=new Vector2(bx*cell,bz*cell);
                }
                float y=Height(p.x,p.y);
                landmarks.Add(new WorldLandmark{id=l.id,name=l.name,kind=l.kind,region=l.region,position=new Vector3(p.x,y,p.y),lakeRadii=l.lakeRadii,depth=l.lakeDepth,waterLevel=water});
            }
            // A global erosion envelope removes inaccessible steep rings around peaks, leaving
            // asymmetric ridge structure and stable talus faces rather than grading hiking paths.
            foreach(var l in recipe.locations)if(l.kind==PlannedKind.Hut)
            {
                float level=Height(l.point.x,l.point.y);int r=Mathf.CeilToInt(48/cell),cx=Mathf.RoundToInt(l.point.x/cell),cz=Mathf.RoundToInt(l.point.y/cell);
                for(int z=cz-r;z<=cz+r;z++)for(int x=cx-r;x<=cx+r;x++)
                {float distance=Vector2.Distance(new Vector2(x*cell,z*cell),l.point),w=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(15,48,distance));heights[z,x]=Mathf.Lerp(heights[z,x],level,w);}
            }
            foreach(var l in landmarks)if(l.kind==PlannedKind.Summit)
            {
                int cx=Mathf.RoundToInt(l.position.x/cell),cz=Mathf.RoundToInt(l.position.z/cell),r=Mathf.CeilToInt(150/cell),bx=cx,bz=cz;
                for(int z=Mathf.Max(1,cz-r);z<Mathf.Min(n-1,cz+r);z++)for(int x=Mathf.Max(1,cx-r);x<Mathf.Min(n-1,cx+r);x++)if(heights[z,x]>heights[bz,bx]){bx=x;bz=z;}
                l.position=new Vector3(bx*cell,heights[bz,bx],bz*cell);
            }
            // Match Unity's stored height precision before corridor and seam validation.
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)heights[z,x]=Mathf.Round(heights[z,x]/recipe.terrainHeight*32766)/32766*recipe.terrainHeight;
            foreach(var l in landmarks)l.position=new Vector3(l.position.x,Height(l.position.x,l.position.z),l.position.z);
            FloodLakes();
        }
        void Thermal(int passes)
        {
            float limit=Mathf.Tan(34*Mathf.Deg2Rad)*cell;var delta=new float[n,n];
            for(int pass=0;pass<passes;pass++)
            {
                Array.Clear(delta,0,delta.Length);
                for(int z=1;z<n-1;z++)for(int x=1;x<n-1;x++)
                {
                    float excess=limit;int bx=x,bz=z;
                    for(int k=0;k<4;k++){int xx=x+(k==0?1:k==1?-1:0),zz=z+(k==2?1:k==3?-1:0);float d=heights[z,x]-heights[zz,xx];if(d>excess){excess=d;bx=xx;bz=zz;}}
                    if(bx==x&&bz==z)continue;float move=(excess-limit)*.18f;delta[z,x]-=move;delta[bz,bx]+=move;
                }
                for(int z=1;z<n-1;z++)for(int x=1;x<n-1;x++)heights[z,x]+=delta[z,x];
            }
        }
        void TalusEnvelope()
        {
            float limit=Mathf.Tan(recipe.maximumTalusFaceAngle*Mathf.Deg2Rad)*cell;
            // Alternating sweeps propagate erosion bounds from all directions; no tile boundaries exist yet.
            for(int pass=0;pass<3;pass++)for(int sweep=0;sweep<2;sweep++)
            {
                int start=sweep==0?1:n-2,end=sweep==0?n-1:0,step=sweep==0?1:-1;
                for(int z=start;z!=end;z+=step)for(int x=start;x!=end;x+=step)
                {
                    float value=heights[z,x];
                    for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)
                    {if(dx==0&&dz==0)continue;value=Mathf.Min(value,heights[z+dz,x+dx]+limit*(dx!=0&&dz!=0?1.41421356f:1));}
                    heights[z,x]=value;
                }
            }
        }
        void Weathering()
        {
            // Reintroduce bounded meso-scale structure after slope projection. Low amplitudes
            // keep the stable flanks traversable while avoiding long, perfectly planar faces.
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)
            {
                float xx=x*cell,zz=z*cell,h=heights[z,x];
                float mountain=Mathf.SmoothStep(0,1,Mathf.InverseLerp(170,410,h));
                float regional=xx<1100?1.05f:xx>3000?.85f:zz>3000?1.2f:.8f;
                float warp=Noise(xx,zz,310,41)*32;
                float detail=Noise(xx+warp,zz,370,43)*16+Noise(xx,zz+warp,115,47)*6+Noise(xx+warp,zz,38,53)*1.6f;
                float groove=1-Mathf.Sqrt(Mathf.Pow(Noise(xx+warp,zz,95,59),2)+.04f);
                heights[z,x]+=mountain*regional*(detail-groove*groove*3);
            }
        }
        void FloodLakes()
        {
            lakeMask=new byte[n,n];byte id=0;
            foreach(var l in landmarks)if(l.kind==PlannedKind.Lake)
            {
                id++;var q=new Queue<int>();int x=Mathf.RoundToInt(l.position.x/cell),z=Mathf.RoundToInt(l.position.z/cell);lakeMask[z,x]=id;q.Enqueue(z*n+x);
                while(q.Count>0)
                {
                    int i=q.Dequeue();x=i%n;z=i/n;
                    if(x==0||z==0||x==n-1||z==n-1)throw new InvalidOperationException("Lake leaks to boundary: "+l.id);
                    for(int k=0;k<4;k++){int xx=x+(k==0?1:k==1?-1:0),zz=z+(k==2?1:k==3?-1:0);if(heights[zz,xx]>=l.waterLevel)continue;if(lakeMask[zz,xx]!=0){if(lakeMask[zz,xx]!=id)throw new InvalidOperationException("Lake basins overlap");continue;}lakeMask[zz,xx]=id;q.Enqueue(zz*n+xx);}
                }
            }
        }
        public float Height(float x,float z)=>Alpine.Editor.AlpineGeographyHeightfield.Sample(heights,x/cell,z/cell);
        public bool Water(float x,float z)=>lakeMask[Mathf.Clamp(Mathf.RoundToInt(z/cell),0,n-1),Mathf.Clamp(Mathf.RoundToInt(x/cell),0,n-1)]!=0;
        public float Slope(float x,float z)
        {float dx=(Height(x+cell,z)-Height(x-cell,z))/(cell*2),dz=(Height(x,z+cell)-Height(x,z-cell))/(cell*2);return Mathf.Atan(Mathf.Sqrt(dx*dx+dz*dz))*Mathf.Rad2Deg;}
    }
}

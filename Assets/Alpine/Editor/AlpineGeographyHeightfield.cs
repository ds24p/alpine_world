using UnityEngine;
namespace Alpine.Editor
{
    public static class AlpineGeographyHeightfield
    {
        static readonly Vector2[][] Ridges = {
            new[] {new Vector2(.08f,.13f),new Vector2(.14f,.36f),new Vector2(.11f,.53f),new Vector2(.23f,.86f),new Vector2(.35f,.98f)},
            new[] {new Vector2(.91f,.25f),new Vector2(.88f,.46f),new Vector2(.94f,.66f),new Vector2(.85f,.80f),new Vector2(.71f,.98f)},
            new[] {new Vector2(.23f,.86f),new Vector2(.40f,.96f),new Vector2(.61f,.93f),new Vector2(.71f,.98f)},
            new[] {new Vector2(.14f,.36f),new Vector2(.24f,.43f),new Vector2(.29f,.49f)},
            new[] {new Vector2(.85f,.80f),new Vector2(.74f,.75f),new Vector2(.64f,.69f)}
        };
        static float Noise(float x, float z, int seed, float frequency)
            => Mathf.PerlinNoise(x * frequency + (seed % 10000) * .173f, z * frequency + (seed % 10000) * .239f) * 2 - 1;
        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 v = b - a; return (p - (a + v * Mathf.Clamp01(Vector2.Dot(p - a,v) / v.sqrMagnitude))).magnitude;
        }
        public static float BaseHeight(float x, float z, AlpineGeographySettings s)
        {
            float u=x/s.worldSize, v=z/s.worldSize;
            // Domain warping breaks regular contours while preserving named watershed structure.
            Vector2 p = new Vector2(u + Noise(u,v,s.seed,3.1f)*.025f, v + Noise(u,v,s.seed+71,3.7f)*.02f);
            float mass=0;
            for(int r=0;r<Ridges.Length;r++)
            {
                float d=10; for(int i=1;i<Ridges[r].Length;i++) d=Mathf.Min(d,SegmentDistance(p,Ridges[r][i-1],Ridges[r][i]));
                float width=r<3?.105f:.05f;
                float profile=Mathf.Exp(-d*d/(width*width));
                float crest=Mathf.Exp(-d*d/(width*width*.10f));
                float amplitude=r<2?260:r==2?290:135;
                float ridge=amplitude*(profile*.75f+crest*.25f)*(1+Noise(p.x,p.y,s.seed+131,7)*.13f);
                // Polynomial smooth maximum avoids crease lines where tributary ridges merge.
                float blend=Mathf.Max(0,40-Mathf.Abs(mass-ridge))/40;
                mass=Mathf.Max(mass,ridge)+blend*blend*10;
            }
            float summit=0;
            foreach(var l in s.landmarks) if(l.kind==GeographyKind.Summit)
            {
                float d=Vector2.Distance(p,l.normalizedPosition);
                summit+=170*Mathf.Exp(-d*d/.0035f);
            }
            float relief=mass+summit;
            float textureStrength=Mathf.Lerp(.5f,1.8f,Mathf.Clamp01(relief/300));
            float macro=(Noise(u,v,s.seed+11,5)*22+Noise(u,v,s.seed+23,13)*9+Noise(u,v,s.seed+37,31)*3+Noise(u,v,s.seed+53,79)*.8f)*textureStrength;
            // Ridged, warped incision provides erosion-inspired gullies; thermal relaxation follows.
            float channel=1-Mathf.Sqrt(Mathf.Pow(Noise(p.x,p.y,s.seed+97,15),2)+.03f);
            float incision=channel*channel*Mathf.Clamp01(relief/170)*8;
            float valleyCenter=.5f+.035f*Mathf.Sin(v*8);
            float valley=Mathf.Exp(-Mathf.Pow((u-valleyCenter)/.13f,2))*Mathf.Clamp01(1-v)*10;
            return 45+125*v+s.reliefScale*(relief+macro-incision)-valley;
        }
        public static float[,] Generate(AlpineGeographySettings s)
        {
            int n=s.heightmapResolution;float cell=s.worldSize/(n-1);var h=new float[n,n];
            for(int z=0;z<n;z++) for(int x=0;x<n;x++) h[z,x]=BaseHeight(x*cell,z*cell,s);
            Thermal(h,cell,s.thermalIterations,s.talusAngle);
            // Basins and hut shelves are constraints applied after erosion, keeping reserved sites stable.
            foreach(var l in s.landmarks)
            {
                if(l.kind!=GeographyKind.LakeBasin && l.kind!=GeographyKind.HutSite) continue;
                Vector2 c=l.normalizedPosition*s.worldSize;
                float level=Sample(h,c.x/cell,c.y/cell)-(l.kind==GeographyKind.LakeBasin?4:0);
                float radius=l.kind==GeographyKind.LakeBasin?Mathf.Max(l.basinRadii.x,l.basinRadii.y)*1.8f:48;
                int x0=Mathf.Max(0,Mathf.FloorToInt((c.x-radius)/cell)),x1=Mathf.Min(n-1,Mathf.CeilToInt((c.x+radius)/cell));
                int z0=Mathf.Max(0,Mathf.FloorToInt((c.y-radius)/cell)),z1=Mathf.Min(n-1,Mathf.CeilToInt((c.y+radius)/cell));
                for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
                {
                    float dx=x*cell-c.x,dz=z*cell-c.y;
                    if(l.kind==GeographyKind.HutSite)
                    { float d=Mathf.Sqrt(dx*dx+dz*dz);float w=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(15,48,d));h[z,x]=Mathf.Lerp(h[z,x],level,w); }
                    else
                    {
                        float angle=Mathf.Atan2(dz,dx);
                        float shape=1+.065f*Mathf.Sin(3*angle+l.normalizedPosition.x*8)+.04f*Mathf.Sin(5*angle+1);
                        float q=Mathf.Sqrt(dx*dx/(l.basinRadii.x*l.basinRadii.x)+dz*dz/(l.basinRadii.y*l.basinRadii.y))/shape;
                        float bowl=level-l.basinDepth+(l.basinDepth+7)*q*q;
                        float target=q<=1?bowl:Mathf.Max(h[z,x],level+7);
                        float w=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,1.65f,q));
                        h[z,x]=Mathf.Lerp(h[z,x],target,w);
                    }
                }
            }
            return h;
        }
        public static float Sample(float[,] h,float x,float z)
        {
            int n=h.GetLength(0);x=Mathf.Clamp(x,0,n-1);z=Mathf.Clamp(z,0,n-1);
            int ix=Mathf.Min(n-2,Mathf.FloorToInt(x)),iz=Mathf.Min(n-2,Mathf.FloorToInt(z));
            return Mathf.Lerp(Mathf.Lerp(h[iz,ix],h[iz,ix+1],x-ix),Mathf.Lerp(h[iz+1,ix],h[iz+1,ix+1],x-ix),z-iz);
        }
        static void Thermal(float[,] h,float cell,int iterations,float angle)
        {
            int n=h.GetLength(0);float limit=Mathf.Tan(angle*Mathf.Deg2Rad)*cell;
            var delta=new float[n,n];
            for(int pass=0;pass<iterations;pass++)
            {
                System.Array.Clear(delta,0,delta.Length);
                for(int z=1;z<n-1;z++)for(int x=1;x<n-1;x++)
                {
                    float max=limit;int bx=x,bz=z;
                    for(int k=0;k<4;k++)
                    {int xx=x+(k==0?1:k==1?-1:0),zz=z+(k==2?1:k==3?-1:0);float d=h[z,x]-h[zz,xx];if(d>max){max=d;bx=xx;bz=zz;}}
                    if(bx==x&&bz==z)continue;
                    float move=(max-limit)*.18f;delta[z,x]-=move;delta[bz,bx]+=move;
                }
                for(int z=1;z<n-1;z++)for(int x=1;x<n-1;x++)h[z,x]+=delta[z,x];
            }
        }
    }
}

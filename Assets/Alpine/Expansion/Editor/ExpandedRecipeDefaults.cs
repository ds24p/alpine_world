using UnityEngine;
using UnityEditor;
namespace Alpine.Expansion.Editor
{
    public static class ExpandedRecipeDefaults
    {
        public static void Initialize(ExpandedWorldSettings s)
        {
            s.referenceTerrain=AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/Alpine/Generated/Geography/PhaseA 1/Terrain.asset");
            s.referenceRecipe=AssetDatabase.LoadAssetAtPath<AlpineGeographySettings>("Assets/Alpine/Generated/Geography/PhaseA 1/GeographyRecipe.asset");
            if(s.referenceRecipe)s.environmentPalette=s.referenceRecipe.environmentPalette;
            Add(s,"entrance","Southern valley entrance",PlannedKind.Entrance,2000,220,"South");
            Add(s,"lake-a","Lake A — heritage valley",PlannedKind.Lake,1660,1680,"Heritage",115,85,18);
            Add(s,"lake-b","Lake B — heritage east",PlannedKind.Lake,2420,2020,"Heritage",130,95,18);
            Add(s,"lake-c","Lake C — heritage cirque",PlannedKind.Lake,1940,2540,"Heritage",140,95,24);
            Add(s,"lake-d","Lake D — woodland ribbon",PlannedKind.Lake,650,820,"South",230,100,13,24,2.3f);
            Add(s,"lake-e","Lake E — eastern lake district",PlannedKind.Lake,3410,1800,"East",170,115,22,-32,4.1f);
            Add(s,"lake-f","Lake F — high tarn",PlannedKind.Lake,3050,3400,"North",72,53,15,15,1.1f);
            Add(s,"hut-a","Hut A site",PlannedKind.Hut,2360,1500,"Heritage");
            Add(s,"hut-b","Hut B site",PlannedKind.Hut,1600,2040,"Heritage");
            Add(s,"hut-c","Hut C site",PlannedKind.Hut,2520,2340,"Heritage");
            Add(s,"hut-d","Woodland hut site",PlannedKind.Hut,1020,960,"South");
            Add(s,"hut-e","East valley hut site",PlannedKind.Hut,3350,2180,"East");
            Add(s,"hut-f","Northern refuge site",PlannedKind.Hut,2680,3220,"North");
            Add(s,"summit-a","Kesselgratspitze",PlannedKind.Summit,1285,1703,"Heritage");
            Add(s,"summit-b","Falkenschartenhorn",PlannedKind.Summit,2695,2615,"Heritage");
            Add(s,"summit-c","Silberkammspitze",PlannedKind.Summit,1453,2719,"Heritage");
            Add(s,"summit-d","Western Schist Peak",PlannedKind.Summit,520,2200,"West");
            Add(s,"summit-e","Northwest Horn",PlannedKind.Summit,650,3370,"West");
            Add(s,"summit-f","Northern Crown",PlannedKind.Summit,1850,3650,"North");
            Add(s,"summit-g","Eastern Limestone Peak",PlannedKind.Summit,3530,2780,"East");
            Add(s,"summit-h","Nebelgratspitze",PlannedKind.Summit,3660,3620,"North");
            float[,] junctions={{1950,600},{1600,900},{2150,1120},{2450,1300},{1850,1460},{1990,1680},{2070,1960},{1950,2220},{2200,2410},{1600,2350},{1160,2150},{900,1800},{740,1170},{1070,680},{2750,1450},{3040,1800},{3190,2200},{3000,2500},{3100,2920},{2660,3050},{2270,3200},{1580,3200},{1120,2920},{1350,3550}};
            for(int i=0;i<24;i++)Add(s,"junction-"+(i+1).ToString("00"),"J"+(i+1).ToString("00"),PlannedKind.Junction,junctions[i,0],junctions[i,1],Region(junctions[i,0],junctions[i,1]));
            float[,] views={{1200,1500},{1500,2250},{2280,2490},{840,2070},{950,3150},{2100,3470},{2790,3380},{3310,2610},{3750,3220},{950,1200}};
            for(int i=0;i<10;i++)Add(s,"view-"+(i+1).ToString("00"),"Viewpoint "+(i+1),PlannedKind.Viewpoint,views[i,0],views[i,1],Region(views[i,0],views[i,1]));
            float[,] wildlife={{450,600},{1150,750},{1750,650},{2250,870},{2850,1150},{3520,1250},{3240,1950},{3690,2280},{3000,2800},{3200,3220},{2500,3500},{1400,3430},{900,2900},{740,2430},{1550,2420},{2200,2150}};
            for(int i=0;i<16;i++)Add(s,"wildlife-"+(i+1).ToString("00"),"Encounter area "+(i+1),PlannedKind.Wildlife,wildlife[i,0],wildlife[i,1],Region(wildlife[i,0],wildlife[i,1]));
            Add(s,"pass-west","Western saddle",PlannedKind.Pass,1000,2520,"West");
            Add(s,"pass-north","Northern saddle",PlannedKind.Pass,2250,3100,"North");
            Add(s,"pass-east","Eastern saddle",PlannedKind.Pass,3030,2520,"East");
            Add(s,"pass-northwest","Northwest saddle",PlannedKind.Pass,1250,3200,"West");
            Spine(s,"western-main",210,380,300,1450,520,2200,380,2750,650,3370,920,3920);
            Spine(s,"western-branch",130,210,520,2200,850,2240,1120,2470);
            Spine(s,"northwest-spur",155,240,650,3370,430,3540,180,3650);
            Spine(s,"northern-main",225,480,650,3370,1250,3560,1850,3650,2460,3740,2850,3970);
            Spine(s,"northern-spur",150,260,1850,3650,1960,3430,2250,3180);
            Spine(s,"eastern-main",220,370,3860,2090,3530,2780,3760,3130,3660,3620,3440,3990);
            Spine(s,"eastern-spur",135,220,3530,2780,3300,2700,3020,2470);
            Spine(s,"northeast-branch",170,280,3660,3620,3310,3680,3100,3500);
            Spine(s,"southern-foothills",230,100,100,400,350,590,800,280,1200,450);
        }
        static void Add(ExpandedWorldSettings s,string id,string name,PlannedKind kind,float x,float z,string region,float rx=0,float rz=0,float depth=0,float rotation=0,float phase=0)
            =>s.locations.Add(new PlannedLocation{id=id,name=name,kind=kind,point=new Vector2(x,z),region=region,lakeRadii=new Vector2(rx,rz),lakeDepth=depth,rotation=rotation,shapePhase=phase});
        static void Spine(ExpandedWorldSettings s,string id,float width,float height,params float[] xy)
        {var points=new Vector2[xy.Length/2];for(int i=0;i<points.Length;i++)points[i]=new Vector2(xy[i*2],xy[i*2+1]);s.ridges.Add(new RidgeSpine{id=id,width=width,height=height,points=points});}
        public static string Region(float x,float z)=>z<1250?"South":x<1100?"West":x>3000?"East":z>3000?"North":"Heritage";
    }
}

using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Alpine.Editor
{
    public static class AlpineGeographyBuilder
    {
        public const string SettingsPath = "Assets/Alpine/GeographySettings.asset";
        [MenuItem("Alpine/Phase A/Generate 2km Geography")]
        public static void Generate()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Save the current scene and stop Play Mode before generating.");
            Directory.CreateDirectory("Assets/Alpine/Generated/Geography");AssetDatabase.Refresh();
            var settings=AssetDatabase.LoadAssetAtPath<AlpineGeographySettings>(SettingsPath);
            if(settings==null){settings=ScriptableObject.CreateInstance<AlpineGeographySettings>();AssetDatabase.CreateAsset(settings,SettingsPath);}
            CheckSettings(settings);
            string folder=AssetDatabase.GenerateUniqueAssetPath("Assets/Alpine/Generated/Geography/PhaseA");
            AssetDatabase.CreateFolder("Assets/Alpine/Generated/Geography",Path.GetFileName(folder));
            var snapshot=UnityEngine.Object.Instantiate(settings);snapshot.name="GeographyRecipe";
            AssetDatabase.CreateAsset(snapshot,folder+"/GeographyRecipe.asset");
            float[,] meters=AlpineGeographyHeightfield.Generate(snapshot);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("Alpine Geography — Phase A");var geography=root.AddComponent<AlpineGeography>();
            geography.recipe=snapshot;geography.generatedSeed=snapshot.seed;geography.altitudeDatum=snapshot.altitudeDatum;
            int n=snapshot.heightmapResolution;float cell=snapshot.worldSize/(n-1);
            var normalized=new float[n,n];
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)normalized[z,x]=meters[z,x]/snapshot.terrainHeight;
            var data=new TerrainData {heightmapResolution=n,size=new Vector3(snapshot.worldSize,snapshot.terrainHeight,snapshot.worldSize),alphamapResolution=512,baseMapResolution=1024};
            data.SetHeights(0,0,normalized);AssetDatabase.CreateAsset(data,folder+"/Terrain.asset");
            var terrain=Terrain.CreateTerrainGameObject(data).GetComponent<Terrain>();terrain.name="2km Alpine Terrain";terrain.transform.SetParent(root.transform);
            geography.terrain=terrain;
            terrain.heightmapPixelError=2;terrain.basemapDistance=3000;
            var material=new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));AssetDatabase.CreateAsset(material,folder+"/Terrain.mat");terrain.materialTemplate=material;
            data.terrainLayers=new[]{snapshot.meadow?snapshot.meadow:PreviewLayer(folder,"Meadow",new Color(.30f,.36f,.23f)),snapshot.soil?snapshot.soil:PreviewLayer(folder,"Soil",new Color(.38f,.32f,.24f)),snapshot.scree?snapshot.scree:PreviewLayer(folder,"Scree",new Color(.43f,.43f,.40f)),snapshot.bedrock?snapshot.bedrock:PreviewLayer(folder,"Bedrock",new Color(.53f,.54f,.52f)),PreviewLayer(folder,"Basin floor (diagnostic)",new Color(.13f,.30f,.32f))};
            foreach(var l in snapshot.landmarks)
            {
                Vector2 p=l.normalizedPosition*snapshot.worldSize;
                if(l.kind==GeographyKind.Summit)
                {
                    // Snap each named summit to an actual local high point of its reserved mountain mass.
                    int cx=Mathf.RoundToInt(p.x/cell),cz=Mathf.RoundToInt(p.y/cell),r=Mathf.CeilToInt(150/cell),bx=cx,bz=cz;
                    for(int z=Mathf.Max(1,cz-r);z<Mathf.Min(n-1,cz+r);z++)for(int x=Mathf.Max(1,cx-r);x<Mathf.Min(n-1,cx+r);x++)
                        if(meters[z,x]>meters[bz,bx]){bx=x;bz=z;}
                    for(int k=0;k<150;k++)
                    {int nx=bx,nz=bz;for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)if(bx+dx>0&&bx+dx<n-1&&bz+dz>0&&bz+dz<n-1&&meters[bz+dz,bx+dx]>meters[nz,nx]){nx=bx+dx;nz=bz+dz;}if(nx==bx&&nz==bz)break;bx=nx;bz=nz;}
                    p=new Vector2(bx*cell,bz*cell);
                }
                float y=terrain.SampleHeight(new Vector3(p.x,0,p.y));
                geography.landmarks.Add(new GeneratedLandmark{id=l.id,displayName=l.displayName,kind=l.kind,position=new Vector3(p.x,y,p.y),altitude=y+snapshot.altitudeDatum,basinRadii=l.basinRadii,plannedWaterHeight=l.kind==GeographyKind.LakeBasin?y+l.basinDepth:0});
            }
            Paint(data,geography);
            var camera=new GameObject("Geography Overview Camera").AddComponent<Camera>();camera.tag="MainCamera";
            camera.transform.position=new Vector3(1000,1800,-350);camera.transform.LookAt(new Vector3(1000,180,1100));camera.farClipPlane=7000;camera.nearClipPlane=1;camera.fieldOfView=55;camera.gameObject.AddComponent<AudioListener>();
            var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.15f;sun.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(38,-45,0);
            RenderSettings.sun=sun;RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.54f,.61f,.69f);RenderSettings.ambientEquatorColor=new Color(.36f,.37f,.36f);RenderSettings.ambientGroundColor=new Color(.19f,.18f,.16f);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=new Color(.62f,.69f,.74f);RenderSettings.fogStartDistance=2400;RenderSettings.fogEndDistance=6000;
            Physics.SyncTransforms();
            string report=Validate(geography);File.WriteAllText(folder+"/Validation.txt",report);WriteLandmarks(folder,geography);
            EditorUtility.SetDirty(data);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,folder+"/AlpineGeography.unity");AssetDatabase.Refresh();
            Selection.activeGameObject=root;
            if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.LookAt(new Vector3(1000,200,1100),Quaternion.Euler(60,0,0),1700);
            Debug.Log(report+"\nSaved: "+folder);
        }
        static void CheckSettings(AlpineGeographySettings s)
        {
            if(s.worldSize!=2000 || s.terrainHeight<600 || s.reliefScale<=0 || s.reliefScale>1.4f || (s.heightmapResolution!=513&&s.heightmapResolution!=1025&&s.heightmapResolution!=2049))throw new ArgumentException("Phase A requires 2000 m size, 513/1025/2049 samples, height >=600 and relief scale in (0,1.4].");
            var ids=new HashSet<string>();int lakes=0,summits=0,huts=0;
            foreach(var l in s.landmarks)
            {
                if(string.IsNullOrEmpty(l.id)||!ids.Add(l.id)||l.normalizedPosition.x<.05f||l.normalizedPosition.x>.95f||l.normalizedPosition.y<.05f||l.normalizedPosition.y>.95f)throw new ArgumentException("Invalid landmark ID or position: "+l.id);
                if(l.kind==GeographyKind.LakeBasin){lakes++;if(l.basinRadii.x<40||l.basinRadii.y<40||l.basinDepth<5)throw new ArgumentException("Invalid lake dimensions.");}
                if(l.kind==GeographyKind.Summit)summits++;if(l.kind==GeographyKind.HutSite)huts++;
            }
            if(lakes!=3||summits!=3||huts!=3)throw new ArgumentException("Exactly three basins, summits and hut sites required.");
        }
        static TerrainLayer PreviewLayer(string folder,string name,Color color)
        {
            var tex=new Texture2D(2,2,TextureFormat.RGB24,false);tex.SetPixels(new[]{color,color,color,color});tex.Apply();
            AssetDatabase.CreateAsset(tex,folder+"/Preview "+name+".asset");var layer=new TerrainLayer{diffuseTexture=tex,tileSize=new Vector2(8,8),smoothness=.08f};
            AssetDatabase.CreateAsset(layer,folder+"/"+name+".terrainlayer");return layer;
        }
        static void Paint(TerrainData d,AlpineGeography g)
        {
            int n=d.alphamapResolution;var alpha=new float[n,n,5];
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)
            {
                float u=x/(float)(n-1),v=z/(float)(n-1),height=d.GetInterpolatedHeight(u,v),slope=d.GetSteepness(u,v);
                float high=Mathf.SmoothStep(0,1,Mathf.InverseLerp(230,470,height));
                float rock=Mathf.SmoothStep(0,1,Mathf.InverseLerp(28,52,slope));
                float scree=Mathf.Clamp01(high*.75f+Mathf.InverseLerp(20,38,slope)*.4f)*(1-rock);
                float soil=(1-rock-scree)*(.12f+.16f*Mathf.PerlinNoise(u*21+g.generatedSeed*.01f,v*21));
                alpha[z,x,0]=Mathf.Max(0,1-rock-scree-soil);alpha[z,x,1]=soil;alpha[z,x,2]=scree;alpha[z,x,3]=rock;
                foreach(var l in g.landmarks)if(l.kind==GeographyKind.LakeBasin)
                {
                    float dx=u*d.size.x-l.position.x,dz=v*d.size.z-l.position.z;
                    if(dx*dx/(l.basinRadii.x*l.basinRadii.x)+dz*dz/(l.basinRadii.y*l.basinRadii.y)>1.2f)continue;
                    float wet=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(l.plannedWaterHeight-1,l.plannedWaterHeight+1,height));
                    for(int k=0;k<4;k++)alpha[z,x,k]*=1-wet;alpha[z,x,4]=Mathf.Max(alpha[z,x,4],wet);
                }
            }
            d.SetAlphamaps(0,0,alpha);
        }
        static void WriteLandmarks(string folder,AlpineGeography g)
        {
            var sb=new StringBuilder("id,name,kind,east_m,north_m,terrain_y_m,altitude_m,planned_water_y_m\n");
            foreach(var l in g.landmarks)sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,"{0},{1},{2},{3:F1},{4:F1},{5:F1},{6:F1},{7:F1}\n",l.id,l.displayName,l.kind,l.position.x,l.position.z,l.position.y,l.altitude,l.plannedWaterHeight);
            File.WriteAllText(folder+"/Landmarks.csv",sb.ToString());
        }
        [MenuItem("Alpine/Phase A/Validate Active Geography")]
        public static void ValidateActive(){var g=UnityEngine.Object.FindFirstObjectByType<AlpineGeography>();if(!g)throw new InvalidOperationException("Open a Phase A geography scene.");Debug.Log(Validate(g));}
        public static string Validate(AlpineGeography g)
        {
            var errors=new List<string>();var d=g.terrain?g.terrain.terrainData:null;
            if(d==null)return "FAIL: Missing Terrain";
            int n=d.heightmapResolution;float cell=d.size.x/(n-1);var h=d.GetHeights(0,0,n,n);float min=float.MaxValue,max=0;
            for(int z=0;z<n;z++)for(int x=0;x<n;x++){float y=h[z,x]*d.size.y;if(float.IsNaN(y)||float.IsInfinity(y)||y<0||y>=d.size.y-.1f)errors.Add("Invalid/clipped height");min=Mathf.Min(min,y);max=Mathf.Max(max,y);}
            var text=new StringBuilder();
            foreach(var l in g.landmarks)
            {
                int cx=Mathf.RoundToInt(l.position.x/cell),cz=Mathf.RoundToInt(l.position.z/cell);
                if(l.kind==GeographyKind.Summit)
                {for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)if(h[cz+dz,cx+dx]>h[cz,cx]+.00002f)errors.Add("Summit not local maximum: "+l.id);}
                if(l.kind==GeographyKind.HutSite)
                {float slope=d.GetSteepness(l.position.x/d.size.x,l.position.z/d.size.z);if(slope>3)errors.Add("Hut site too steep: "+l.id);text.AppendFormat("\n{0}: center slope {1:F2} deg",l.displayName,slope);}
                if(l.kind==GeographyKind.LakeBasin)
                {
                    var seen=new HashSet<int>();var q=new Queue<int>();int start=cz*n+cx;q.Enqueue(start);seen.Add(start);bool leak=false;
                    while(q.Count>0)
                    {
                        int index=q.Dequeue(),x=index%n,z=index/n;if(x==0||z==0||x==n-1||z==n-1){leak=true;continue;}
                        for(int k=0;k<4;k++){int xx=x+(k==0?1:k==1?-1:0),zz=z+(k==2?1:k==3?-1:0),next=zz*n+xx;if(h[zz,xx]*d.size.y<l.plannedWaterHeight&&seen.Add(next))q.Enqueue(next);}
                    }
                    float area=seen.Count*cell*cell;if(leak||area<5000||area>150000)errors.Add("Basin leaks or invalid area: "+l.id);
                    text.AppendFormat("\n{0}: enclosed footprint {1:F0} m2; depth {2:F1} m",l.displayName,area,l.plannedWaterHeight-l.position.y);
                }
            }
            if(g.terrain.GetComponent<TerrainCollider>()==null)errors.Add("Missing TerrainCollider");
            if(d.treeInstanceCount>0||d.detailPrototypes.Length>0)errors.Add("Unexpected population");
            return (errors.Count==0?"PASS":"FAIL")+string.Format(" | {0:F0} x {1:F0} m; height {2:F1}–{3:F1} m; {4} landmarks",d.size.x,d.size.z,min,max,g.landmarks.Count)+text+"\n"+string.Join("\n",errors);
        }
    }
}

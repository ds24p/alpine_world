using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Security.Cryptography;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Debug=UnityEngine.Debug;
namespace Alpine.Expansion.Editor
{
    public static class ExpandedWorldBuilder
    {
        const string Root="Assets/Alpine/Expansion";
        public static string LastFolder;
        static long observedManaged,observedUnity;
        static void SampleMemory(){observedManaged=Math.Max(observedManaged,GC.GetTotalMemory(false));observedUnity=Math.Max(observedUnity,UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong());}
        [MenuItem("Alpine/Expansion/Generate 4km Tiled Geography %&g")]
        public static void Generate()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Save scene and stop Play Mode first.");
            var timer=Stopwatch.StartNew();long initialManaged=GC.GetTotalMemory(false),initialUnity=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();observedManaged=initialManaged;observedUnity=initialUnity;
            Directory.CreateDirectory(Root+"/Generated");AssetDatabase.Refresh();
            var settings=AssetDatabase.LoadAssetAtPath<ExpandedWorldSettings>(Root+"/ExpandedRecipe.asset");
            if(!settings){settings=ScriptableObject.CreateInstance<ExpandedWorldSettings>();ExpandedRecipeDefaults.Initialize(settings);AssetDatabase.CreateAsset(settings,Root+"/ExpandedRecipe.asset");}
            Check(settings);
            LastFolder=AssetDatabase.GenerateUniqueAssetPath(Root+"/Generated/World4km");AssetDatabase.CreateFolder(Root+"/Generated",Path.GetFileName(LastFolder));
            var snapshot=UnityEngine.Object.Instantiate(settings);snapshot.name="ExpandedRecipeSnapshot";AssetDatabase.CreateAsset(snapshot,LastFolder+"/Recipe.asset");
            var field=new ExpandedHeightfield(snapshot);field.Generate();SampleMemory();double heightTime=timer.Elapsed.TotalSeconds;
            var world=new GameObject("Expanded Alpine World — 4km").AddComponent<ExpandedWorld>();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.MoveGameObjectToScene(world.gameObject,scene);SceneManager.SetActiveScene(scene);
            // Close the saved reference scene; no old scene or asset is written.
            for(int i=SceneManager.sceneCount-1;i>=0;i--){var old=SceneManager.GetSceneAt(i);if(old!=scene)EditorSceneManager.CloseScene(old,true);}
            world.recipe=snapshot;world.landmarks=field.landmarks;
            ExpandedWorldAnalysis.Prominence(field);
            var planner=new ExpandedCorridorPlanner(field);planner.Build();world.corridors=planner.corridors;world.drainage=ExpandedWorldAnalysis.Drainage(field);SampleMemory();
            double planningTime=timer.Elapsed.TotalSeconds-heightTime;
            var layers=Layers(snapshot);var material=new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));AssetDatabase.CreateAsset(material,LastFolder+"/Terrain.mat");
            int r=snapshot.tileResolution;
            for(int tz=0;tz<snapshot.tilesPerAxis;tz++)for(int tx=0;tx<snapshot.tilesPerAxis;tx++)
            {
                var data=new TerrainData{heightmapResolution=r,size=new Vector3(snapshot.tileSize,snapshot.terrainHeight,snapshot.tileSize),alphamapResolution=snapshot.alphamapResolution,baseMapResolution=512};
                var h=new float[r,r];for(int z=0;z<r;z++)for(int x=0;x<r;x++)h[z,x]=field.heights[tz*(r-1)+z,tx*(r-1)+x]/snapshot.terrainHeight;
                data.SetHeights(0,0,h);AssetDatabase.CreateAsset(data,LastFolder+"/Terrain_"+tx+"_"+tz+".asset");
                var terrain=Terrain.CreateTerrainGameObject(data).GetComponent<Terrain>();terrain.name="Terrain ["+tx+","+tz+"]";terrain.transform.position=new Vector3(tx*snapshot.tileSize,0,tz*snapshot.tileSize);terrain.transform.SetParent(world.transform);
                terrain.materialTemplate=material;terrain.heightmapPixelError=3;terrain.basemapDistance=1800;terrain.treeDistance=350;terrain.detailObjectDistance=snapshot.vegetationDrawDistance;terrain.drawInstanced=true;
                terrain.allowAutoConnect=true;terrain.groupingID=42;
                var aligned=new TerrainLayer[layers.Length];for(int i=0;i<layers.Length;i++){aligned[i]=UnityEngine.Object.Instantiate(layers[i]);aligned[i].tileOffset=layers[i].tileOffset+new Vector2(tx*snapshot.tileSize,tz*snapshot.tileSize);AssetDatabase.CreateAsset(aligned[i],LastFolder+"/Layer_"+i+"_"+tx+"_"+tz+".terrainlayer");}data.terrainLayers=aligned;
                Paint(data,field,tx,tz);
                var tile=terrain.gameObject.AddComponent<ExpandedTerrainTile>();tile.x=tx;tile.z=tz;tile.tileId="alpine-"+tx+"-"+tz;tile.regionId=ExpandedRecipeDefaults.Region((tx+.5f)*1000,(tz+.5f)*1000);tile.terrain=terrain;tile.worldBounds=new Bounds(terrain.transform.position+data.size*.5f,data.size);tile.vegetationDrawDistance=snapshot.vegetationDrawDistance;tile.wildlifeActivationRadius=snapshot.wildlifeActivationRadius;world.tiles.Add(tile);EditorUtility.SetDirty(data);terrain.Flush();SampleMemory();
            }
            foreach(var t in world.tiles)
            {
                var left=world.tiles.Find(v=>v.x==t.x-1&&v.z==t.z);var top=world.tiles.Find(v=>v.x==t.x&&v.z==t.z+1);var right=world.tiles.Find(v=>v.x==t.x+1&&v.z==t.z);var bottom=world.tiles.Find(v=>v.x==t.x&&v.z==t.z-1);
                t.terrain.SetNeighbors(left?left.terrain:null,top?top.terrain:null,right?right.terrain:null,bottom?bottom.terrain:null);
            }
            var sun=new GameObject("Alpine sunlight").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.2f;sun.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(32,-35,0);RenderSettings.sun=sun;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.54f,.63f,.75f);RenderSettings.ambientEquatorColor=new Color(.40f,.43f,.46f);RenderSettings.ambientGroundColor=new Color(.22f,.21f,.19f);
            RenderSettings.skybox=AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogStartDistance=2500;RenderSettings.fogEndDistance=8500;RenderSettings.fogColor=new Color(.63f,.71f,.79f);
            var camera=new GameObject("World Review Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.gameObject.AddComponent<AudioListener>();camera.transform.position=new Vector3(2000,3300,-1400);camera.transform.LookAt(new Vector3(2000,280,2200));camera.nearClipPlane=.1f;camera.farClipPlane=12000;camera.fieldOfView=55;
            Physics.SyncTransforms();
            string report=ExpandedWorldAnalysis.Validate(world,field);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,LastFolder+"/ExpandedAlpineWorld.unity");WriteData(world,field);
            double generationTime=timer.Elapsed.TotalSeconds;
            // Repeat independently, including erosion, inheritance, basins and quantization, not only noise samples.
            var repeated=new ExpandedHeightfield(snapshot);repeated.Generate();int differences=0;for(int z=0;z<field.n;z++)for(int x=0;x<field.n;x++)if(field.heights[z,x]!=repeated.heights[z,x])differences++;
            SampleMemory();if(differences>0)report="FAIL: nondeterministic heights\n"+report;
            string hash=Hash(field.heights);report+="\nDeterminism: "+differences+" differing samples / "+field.heights.Length+"; SHA256 "+hash+"\n";
            report+=string.Format(System.Globalization.CultureInfo.InvariantCulture,"Timing: heightfield {0:F2}s; planning {1:F2}s; generation/save/validation {2:F2}s; repeated heightfield check {3:F2}s\nMemory: baseline managed {4:F1} MiB, observed-stage managed maximum {5:F1} MiB; baseline Unity allocated {6:F1} MiB, observed-stage Unity maximum {7:F1} MiB. These are stage samples, not OS high-water or streaming budgets.\n",heightTime,planningTime,generationTime,timer.Elapsed.TotalSeconds-generationTime,initialManaged/1048576d,observedManaged/1048576d,initialUnity/1048576d,observedUnity/1048576d);
            File.WriteAllText(LastFolder+"/Validation.txt",report);File.WriteAllText(Root+"/LastGeneration.txt",LastFolder);Debug.Log(report);Selection.activeGameObject=world.gameObject;
            if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.LookAt(new Vector3(2000,300,2200),Quaternion.Euler(55,0,0),3300);
            AssetDatabase.Refresh();
        }
        public static void RunBatch()
        {
            try{Generate();ExpandedWorldCapture.Capture();Debug.Log("EXPANDED_WORLD_COMPLETE "+LastFolder);}
            catch(Exception ex){File.WriteAllText(Root+"/BatchFailure.txt",ex.ToString());Debug.LogException(ex);throw;}
        }
        static void Check(ExpandedWorldSettings s)
        {
            if(s.tilesPerAxis!=4||s.tileSize!=1000||(s.tileResolution!=513&&s.tileResolution!=1025)||!s.referenceTerrain||!s.referenceRecipe)throw new ArgumentException("Expected 4x4 1000m tiles with 513/1025 samples and existing reference data.");
            var ids=new System.Collections.Generic.HashSet<string>();foreach(var l in s.locations)if(!ids.Add(l.id)||l.point.x<80||l.point.y<80||l.point.x>s.Size-80||l.point.y>s.Size-80)throw new ArgumentException("Invalid location "+l.id);
        }
        static TerrainLayer[] Layers(ExpandedWorldSettings s)
        {
            return new[]{s.woodlandFloor?s.woodlandFloor:Preview("Woodland potential",new Color(.20f,.27f,.17f)),s.meadow?s.meadow:Preview("Meadow",new Color(.35f,.39f,.23f)),s.soil?s.soil:Preview("Soil",new Color(.40f,.33f,.25f)),s.scree?s.scree:Preview("Scree",new Color(.45f,.44f,.40f)),s.bedrock?s.bedrock:Preview("Bedrock",new Color(.54f,.55f,.54f)),Preview("Basin floor diagnostic",new Color(.13f,.29f,.32f))};
        }
        static TerrainLayer Preview(string name,Color color)
        {
            var texture=new Texture2D(2,2,TextureFormat.RGB24,false);texture.SetPixels(new[]{color,color,color,color});texture.Apply();AssetDatabase.CreateAsset(texture,LastFolder+"/"+name+".asset");var layer=new TerrainLayer{diffuseTexture=texture,tileSize=new Vector2(8,8),smoothness=.08f};AssetDatabase.CreateAsset(layer,LastFolder+"/"+name+".terrainlayer");return layer;
        }
        static void Paint(TerrainData d,ExpandedHeightfield f,int tx,int tz)
        {
            int n=d.alphamapResolution;var alpha=new float[n,n,6];
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)
            {
                float xx=(tx+x/(float)(n-1))*f.recipe.tileSize,zz=(tz+z/(float)(n-1))*f.recipe.tileSize,h=f.Height(xx,zz),slope=f.Slope(xx,zz);
                if(f.Water(xx,zz)){alpha[z,x,5]=1;continue;}
                float rock=Mathf.SmoothStep(0,1,Mathf.InverseLerp(32,55,slope));float high=Mathf.SmoothStep(0,1,Mathf.InverseLerp(330,720,h));
                float scree=(1-rock)*Mathf.Clamp01(high*.7f+Mathf.InverseLerp(23,40,slope)*.25f);
                float remaining=1-rock-scree,soil=remaining*(.10f+.13f*Mathf.PerlinNoise(xx/140+f.recipe.seed*.01f,zz/140));
                float forest=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(200,400,h)))*(1-Mathf.InverseLerp(16,32,slope))*(.6f+.4f*Mathf.PerlinNoise(xx/230,zz/230));
                alpha[z,x,0]=(remaining-soil)*forest;alpha[z,x,1]=(remaining-soil)*(1-forest);alpha[z,x,2]=soil;alpha[z,x,3]=scree;alpha[z,x,4]=rock;
            }
            d.SetAlphamaps(0,0,alpha);
        }
        static string Hash(float[,] h){var bytes=new byte[h.Length*sizeof(float)];Buffer.BlockCopy(h,0,bytes,0,bytes.Length);using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","");}
        public static void WriteData(ExpandedWorld w,ExpandedHeightfield f,string folder=null)
        {
            folder=folder??LastFolder;
            var csv=new StringBuilder("id,name,kind,region,east_m,north_m,height_m,water_level_m,prominence_m,approach_offset_m,reachable\n");
            foreach(var l in w.landmarks)csv.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4:F2},{5:F2},{6:F2},{7:F2},{8:F2},{9:F2},{10}\n",l.id,l.name,l.kind,l.region,l.position.x,l.position.z,l.position.y,l.waterLevel,l.prominence,l.approachDistance,l.reachable);
            File.WriteAllText(folder+"/Landmarks.csv",csv.ToString());File.WriteAllText(folder+"/Planning.json",JsonUtility.ToJson(new PlanningExport{landmarks=w.landmarks.ToArray(),corridors=w.corridors.ToArray(),drainage=w.drainage.ToArray()},true));
        }
        [Serializable] class PlanningExport{public WorldLandmark[] landmarks;public FeasibilityCorridor[] corridors;public PlannedDrainage[] drainage;}
    }
}

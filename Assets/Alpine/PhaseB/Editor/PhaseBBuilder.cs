using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Security.Cryptography;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Alpine.Expansion;
using UnityEngine.InputSystem;
using Object=UnityEngine.Object;
namespace Alpine.PhaseB.Editor
{
    public static class PhaseBBuilder
    {
        public const string BuildVersion="B13";
        public static string Output;
        [MenuItem("Alpine/Phase B/Generate Southern Checkpoint")]
        public static void Southern()=>Build(true);
        [MenuItem("Alpine/Phase B/Generate Full Network")]
        public static void Full()=>Build(false);
        public static void Build(bool slice)
        {
            var watch=Stopwatch.StartNew();using(var memory=new MemorySampler())
            {
                string settingsPath="Assets/Alpine/PhaseB/NetworkSettings.asset";var settings=AssetDatabase.LoadAssetAtPath<HikingNetworkSettings>(settingsPath);
                if(!settings){settings=ScriptableObject.CreateInstance<HikingNetworkSettings>();AssetDatabase.CreateAsset(settings,settingsPath);}
                if(!Mathf.IsPowerOfTwo(settings.heightResolution-1)||!Mathf.IsPowerOfTwo(settings.alphamapResolution))throw new ArgumentException("Use power-of-two height intervals and alphamaps");
                Output="Assets/Alpine/PhaseB/Generated/"+(slice?"Southern":"Full")+"-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(Output);AssetDatabase.Refresh();
                EditorSceneManager.OpenScene(settings.sourceScene);EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),Output+"/AlpineHikingWorld.unity");
                settings=Object.Instantiate(AssetDatabase.LoadAssetAtPath<HikingNetworkSettings>(settingsPath));
                AssetDatabase.CreateAsset(settings,Output+"/GenerationSettings.asset");
                File.WriteAllText(Output+"/SettingsAtStart.json",JsonUtility.ToJson(settings,true));
                var world=Object.FindFirstObjectByType<ExpandedWorld>();world.drawLandmarks=world.drawCorridors=world.drawDrainage=false;
                var net=new GameObject("Phase B Hiking Network").AddComponent<HikingNetwork>();net.settings=settings;net.world=world;net.graph=net.gameObject.AddComponent<TrailGraph>();net.graph.drawGizmos=false;net.startNodeId=slice?"junction-14":"entrance";
                PhaseBJobs.Status("Reading preserved geography; "+Output);var f=new TrailHeightfield(world,settings.heightResolution);if(!slice)SummitLandings(f,settings);var requests=PhaseBLayout.Requests(slice);var planner=new HikingRoutePlanner(f,settings);
                foreach(var l in PhaseBLayout.Landmarks(world,requests)){planner.Add(l);if(l.kind==PlannedKind.Lake||l.kind==PlannedKind.Hut||l.kind==PlannedKind.Summit||l.kind==PlannedKind.Viewpoint||l.kind==PlannedKind.Pass)net.majorDestinations.Add(l.id);}
                foreach(var r in requests){PhaseBJobs.Status("Routing "+r.Id);if(!planner.Route(r,out string reason))net.unresolved.Add(new RouteReview{id=r.Id,from=r.a,to=r.b,assignedDifficulty=r.d,reason=reason});}
                if(!slice)planner.ConnectRegions(net);
                planner.Finish(net);PhaseBJobs.Status("Carving "+net.segments.Count+" graph edges ["+BuildVersion+"]");var carver=new TiledTrailCarver(f,net);carver.Carve();net.sourceGeographyHash=Hash(f.original);net.geometryHash=Hash(f.height);
                var sample=net.graph.edges[0].points[10];File.WriteAllText(Output+"/PaintDiagnostic.txt","World point "+sample+" mask="+TrailHeightfield.Sample(carver.visual,sample.x/f.step,sample.z/f.step)+"\n");
                Material terrainMaterial=world.tiles[0].terrain.materialTemplate;var dirt=Layer(settings.dirtLayer,"Dirt",new Color(.36f,.28f,.19f),Output);var gravel=Layer(settings.gravelLayer,"Gravel",new Color(.5f,.46f,.39f),Output);
                foreach(var tile in world.tiles.ToArray())
                {
                    if(slice&&(tile.x>1||tile.z>1)){world.tiles.Remove(tile);Object.DestroyImmediate(tile.gameObject);continue;}
                    PhaseBJobs.Status("Writing tile "+tile.x+","+tile.z);var old=tile.terrain.terrainData;var data=new TerrainData{heightmapResolution=settings.heightResolution,alphamapResolution=settings.alphamapResolution,size=old.size};
                    AssetDatabase.CreateAsset(data,Output+"/Terrain_"+tile.x+"_"+tile.z+".asset");
                    data.terrainLayers=old.terrainLayers.Concat(new[]{dirt,gravel}).ToArray();int res=settings.heightResolution;var h=new float[res,res];for(int z=0;z<res;z++)for(int x=0;x<res;x++)h[z,x]=f.height[tile.z*(res-1)+z,tile.x*(res-1)+x]/old.size.y;data.SetHeights(0,0,h);
                    int ar=settings.alphamapResolution;var oldAlpha=old.GetAlphamaps(0,0,old.alphamapWidth,old.alphamapHeight);var alpha=new float[ar,ar,data.alphamapLayers];
                    for(int z=0;z<ar;z++)for(int x=0;x<ar;x++)
                    {
                        float px=(tile.x+x/(float)(ar-1))*1000,pz=(tile.z+z/(float)(ar-1))*1000,paint=TrailHeightfield.Sample(carver.visual,px/f.step,pz/f.step);int ox=Mathf.Min(old.alphamapWidth-1,Mathf.RoundToInt(x/(float)(ar-1)*(old.alphamapWidth-1))),oz=Mathf.Min(old.alphamapHeight-1,Mathf.RoundToInt(z/(float)(ar-1)*(old.alphamapHeight-1)));
                        for(int l=0;l<old.alphamapLayers;l++)alpha[z,x,l]=oldAlpha[oz,ox,l]*(1-paint);float mix=.35f+.2f*Mathf.PerlinNoise(px*.17f,pz*.17f);alpha[z,x,data.alphamapLayers-2]=paint*(1-mix);alpha[z,x,data.alphamapLayers-1]=paint*mix;
                    }
                    File.AppendAllText(Output+"/PaintDiagnostic.txt","tile "+tile.x+","+tile.z+" max trail alpha="+Maximum(alpha,6)+"\n");
                    data.SetAlphamaps(0,0,alpha);EditorUtility.SetDirty(data);tile.terrain.terrainData=data;tile.terrain.GetComponent<TerrainCollider>().terrainData=data;tile.terrain.heightmapPixelError=3;tile.terrain.basemapDistance=1500;tile.terrain.drawInstanced=true;tile.terrain.materialTemplate=terrainMaterial;tile.terrain.Flush();
                    GC.Collect();
                }
                foreach(var t in world.tiles){Terrain Find(int x,int z)=>world.tiles.Find(a=>a.x==x&&a.z==z)?.terrain;t.terrain.SetNeighbors(Find(t.x-1,t.z),Find(t.x,t.z+1),Find(t.x+1,t.z),Find(t.x,t.z-1));}
                foreach (var paintedTile in TrailAlphamapFeather.Apply(world.tiles.Select(tile => tile.terrain)))
                    EditorUtility.SetDirty(paintedTile);
                File.WriteAllText(Output+"/SettingsAfterTerrain.json",JsonUtility.ToJson(settings,true));
                NavigationFurniture.Build(net,Output);Player(net);Physics.SyncTransforms();
                EditorUtility.SetDirty(net);EditorUtility.SetDirty(world);EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
                PhaseBValidation.VerifyActive();watch.Stop();File.WriteAllText(Output+"/GenerationPerformance.txt","Build: "+BuildVersion+"\nElapsed seconds (construction + validation, excluding screenshots): "+watch.Elapsed.TotalSeconds.ToString("F2")+"\nObserved 50ms sampled process working-set peak bytes: "+memory.Peak+"\nObserved process private-byte peak: "+memory.PrivatePeak+"\nProcess lifetime peak working set (includes previous work): "+memory.LifetimePeak+"\nHeightmap resolution: "+settings.heightResolution+"\nAlphamap resolution: "+settings.alphamapResolution+"\nTiles: "+world.tiles.Count+"\nUnity allocated bytes at completion: "+UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong());
                PhaseBCapture.Capture();File.WriteAllText("Assets/Alpine/PhaseB/Latest.txt",Output);AssetDatabase.Refresh();
            }
        }
        static TerrainLayer Layer(TerrainLayer assigned,string name,Color color,string folder)
        {
            if(assigned)return assigned;int n=128;var texture=new Texture2D(n,n,TextureFormat.RGB24,true,true){name="Prototype "+name};var pixels=new Color[n*n];for(int z=0;z<n;z++)for(int x=0;x<n;x++){float a=Mathf.PerlinNoise(x*.16f,z*.16f),b=Mathf.PerlinNoise(x*.7f+12,z*.7f+8);pixels[z*n+x]=color*Mathf.Lerp(.65f,1.25f,a*.55f+b*.45f);}texture.SetPixels(pixels);texture.Apply();AssetDatabase.CreateAsset(texture,folder+"/"+name+"Texture.asset");var layer=new TerrainLayer{diffuseTexture=texture,tileSize=new Vector2(3,3),smoothness=.03f};AssetDatabase.CreateAsset(layer,folder+"/"+name+"Layer.asset");return layer;
        }
        public static void SummitLandings(TrailHeightfield f,HikingNetworkSettings s)
        {
            foreach(var l in f.source.landmarks.Where(l=>l.kind==PlannedKind.Summit))
            {
                float peak=f.H(l.position.x,l.position.z);int cx=Mathf.RoundToInt(l.position.x/f.step),cz=Mathf.RoundToInt(l.position.z/f.step),r=Mathf.CeilToInt(10/f.step);
                for(int z=Mathf.Max(0,cz-r);z<=Mathf.Min(f.n-1,cz+r);z++)for(int x=Mathf.Max(0,cx-r);x<=Mathf.Min(f.n-1,cx+r);x++){float d=Vector2.Distance(new Vector2(x*f.step,z*f.step),new Vector2(l.position.x,l.position.z));float blend=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(5,10,d));float before=f.original[z,x];f.height[z,x]=Mathf.Min(peak,Mathf.Min(before+s.landingCutFill,Mathf.Lerp(before,peak,blend)));}
            }
        }
        static float Maximum(float[,,] a,int layer){float value=0;for(int z=0;z<a.GetLength(0);z++)for(int x=0;x<a.GetLength(1);x++)value=Mathf.Max(value,a[z,x,layer]);return value;}
        static void Player(HikingNetwork n)
        {
            foreach(var p in Object.FindObjectsByType<AlpineFirstPersonController>(FindObjectsSortMode.None))Object.DestroyImmediate(p.gameObject);
            if(Camera.main)Object.DestroyImmediate(Camera.main.gameObject);var go=new GameObject("Hiker");go.transform.position=n.graph.Node(n.startNodeId).position+Vector3.up*.06f;var cc=go.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.3f;cc.center=new Vector3(0,.9f,0);cc.stepOffset=.3f;cc.slopeLimit=40;cc.skinWidth=.025f;
            var cam=new GameObject("Hiker Camera");cam.tag="MainCamera";cam.transform.SetParent(go.transform,false);cam.transform.localPosition=new Vector3(0,1.65f,0);var camera=cam.AddComponent<Camera>();camera.nearClipPlane=.08f;camera.farClipPlane=6000;cam.AddComponent<AudioListener>();var controller=go.AddComponent<AlpineFirstPersonController>();controller.view=cam.transform;controller.walkingSpeed=n.settings.walkingSpeed;controller.inputActions=AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
        }
        public static string Hash(float[,] field){using(var sha=SHA256.Create()){var bytes=new byte[field.Length*4];Buffer.BlockCopy(field,0,bytes,0,bytes.Length);return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");}}
        sealed class MemorySampler:IDisposable
        {
            [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct Counters{public uint cb,pageFaults;public UIntPtr peakWorking,working,peakPaged,paged,peakNonPaged,nonPaged,pageFile,peakPageFile,privateBytes;}
            [System.Runtime.InteropServices.DllImport("kernel32.dll")]static extern IntPtr GetCurrentProcess();
            [System.Runtime.InteropServices.DllImport("psapi.dll")]static extern bool GetProcessMemoryInfo(IntPtr process,out Counters counters,uint size);
            readonly Thread thread;volatile bool running=true;public long Peak,PrivatePeak,LifetimePeak;
            public MemorySampler(){thread=new Thread(()=>{while(running){try{if(GetProcessMemoryInfo(GetCurrentProcess(),out var c,(uint)System.Runtime.InteropServices.Marshal.SizeOf<Counters>())){Peak=Math.Max(Peak,(long)c.working.ToUInt64());PrivatePeak=Math.Max(PrivatePeak,(long)c.privateBytes.ToUInt64());LifetimePeak=Math.Max(LifetimePeak,(long)c.peakWorking.ToUInt64());}}catch{}Thread.Sleep(50);}}){IsBackground=true};thread.Start();}
            public void Dispose(){running=false;thread.Join(1000);}
        }
    }
}

using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
namespace Alpine.Expansion.Editor
{
    public static class ExpandedWorldCapture
    {
        [MenuItem("Alpine/Expansion/Capture Review Views %#&p")]
        public static void Capture()
        {
            var world=Object.FindFirstObjectByType<ExpandedWorld>();if(!world)throw new System.InvalidOperationException("Open the expanded world scene first.");
            string folder=Path.GetDirectoryName(SceneManager.GetActiveScene().path);
            var cameraObject=new GameObject("Temporary review capture"){hideFlags=HideFlags.HideAndDontSave};var c=cameraObject.AddComponent<Camera>();var labels=new GameObject("Temporary map labels"){hideFlags=HideFlags.HideAndDontSave};
            bool fog=RenderSettings.fog;
            Material corridorMaterial=null;
            try
            {
                c.CopyFrom(Camera.main);c.transform.position=Camera.main.transform.position;c.transform.rotation=Camera.main.transform.rotation;Save(c,folder+"/Oblique.png",1800,1200);
                RenderSettings.fog=false;c.orthographic=true;c.orthographicSize=2150;c.transform.position=new Vector3(2000,4000,2000);c.transform.rotation=Quaternion.Euler(90,0,0);
                foreach(var l in world.landmarks)if(l.kind==PlannedKind.Lake||l.kind==PlannedKind.Summit||l.kind==PlannedKind.Hut||l.kind==PlannedKind.Pass)Label(labels.transform,ShortName(l),l.position.x,l.position.z+30,5);
                Label(labels.transform,"NORTH (+Z)",350,3890,6);Label(labels.transform,"4 x 4 km | blue = basin floors, not water",2000,90,6);
                Save(c,folder+"/Overview.png",2000,2000);Object.DestroyImmediate(labels);labels=new GameObject("Temporary planning labels"){hideFlags=HideFlags.HideAndDontSave};
                foreach(var l in world.landmarks)if(l.kind==PlannedKind.Junction||l.kind==PlannedKind.Viewpoint||l.kind==PlannedKind.Wildlife)Label(labels.transform,l.kind==PlannedKind.Junction?l.name:l.id,l.position.x,l.position.z,4);
                corridorMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit")){hideFlags=HideFlags.HideAndDontSave};corridorMaterial.SetColor("_BaseColor",new Color(.96f,.65f,.13f));
                foreach(var corridor in world.corridors)
                {
                    var go=new GameObject("Capture-only feasibility annotation"){hideFlags=HideFlags.HideAndDontSave};go.transform.SetParent(labels.transform);var line=go.AddComponent<LineRenderer>();line.sharedMaterial=corridorMaterial;line.widthMultiplier=3;line.positionCount=corridor.points.Count;
                    var points=new Vector3[corridor.points.Count];for(int i=0;i<points.Length;i++)points[i]=new Vector3(corridor.points[i].x,1750,corridor.points[i].z);line.SetPositions(points);
                }
                Label(labels.transform,"Feasibility corridors only — no trails carved",2000,100,6);
                Save(c,folder+"/PlanningLocations.png",2000,2000);Object.DestroyImmediate(labels);labels=null;
                c.orthographic=false;c.fieldOfView=65;RenderSettings.fog=fog;
                Ground(c,world,new Vector2(2000,460),new Vector3(2000,350,2100));Save(c,folder+"/SouthernValley.png",1800,1100);
                var lake=world.landmarks.Find(l=>l.id=="lake-d");Ground(c,world,LakeOverlook(world,lake),lake.position+Vector3.up*4);Save(c,folder+"/ValleyLake.png",1800,1100);
                Vector2 northView=NorthernVantage(world);float eye=world.Height(new Vector3(northView.x,0,northView.y))+1.75f;
                var crown=world.landmarks.Find(l=>l.id=="summit-f");Ground(c,world,northView,new Vector3(crown.position.x,Mathf.Lerp(eye,crown.position.y,.5f),crown.position.z));Save(c,folder+"/NorthernMountains.png",1800,1100);
                var tarn=world.landmarks.Find(l=>l.id=="lake-f");Ground(c,world,LakeOverlook(world,tarn),tarn.position+Vector3.up*7);Save(c,folder+"/HighTarn.png",1800,1100);
            }
            finally{RenderSettings.fog=fog;if(labels)Object.DestroyImmediate(labels);if(corridorMaterial)Object.DestroyImmediate(corridorMaterial);Object.DestroyImmediate(cameraObject);}
            AssetDatabase.Refresh();
        }
        static string ShortName(WorldLandmark l)
        {
            if(l.kind==PlannedKind.Lake)return l.id.ToUpperInvariant()+" ("+Mathf.RoundToInt(l.waterLevel)+"m)";
            if(l.kind==PlannedKind.Hut)return l.id.ToUpperInvariant()+" site";
            if(l.kind==PlannedKind.Summit)return l.id.ToUpperInvariant()+" ("+Mathf.RoundToInt(l.position.y)+"m)";
            return l.name;
        }
        static void Ground(Camera c,ExpandedWorld w,Vector2 p,Vector3 look)
        {c.transform.position=new Vector3(p.x,w.Height(new Vector3(p.x,0,p.y))+1.75f,p.y);c.transform.LookAt(look);}
        static Vector2 LakeOverlook(ExpandedWorld w,WorldLandmark lake)
        {
            Vector2 best=Vector2.zero;float score=float.NegativeInfinity;
            for(int i=0;i<48;i++)
            {
                float a=i*Mathf.PI*2/48;Vector2 p=new Vector2(lake.position.x+Mathf.Cos(a)*lake.lakeRadii.x*1.4f,lake.position.z+Mathf.Sin(a)*lake.lakeRadii.y*1.4f);
                float h=w.Height(new Vector3(p.x,0,p.y));float value=-Mathf.Abs(h-(lake.waterLevel+24));
                if(value>score){score=value;best=p;}
            }
            return best;
        }
        static Vector2 NorthernVantage(ExpandedWorld w)
        {
            var targets=new[]{w.landmarks.Find(l=>l.id=="summit-e"),w.landmarks.Find(l=>l.id=="summit-f"),w.landmarks.Find(l=>l.id=="summit-h")};
            Vector2 best=new Vector2(2400,2900);float bestScore=float.NegativeInfinity;
            for(int z=2200;z<=3320;z+=80)for(int x=1000;x<=3000;x+=80)
            {
                float h=w.Height(new Vector3(x,0,z));if(h<180||h>500)continue;
                float dx=(w.Height(new Vector3(x+4,0,z))-w.Height(new Vector3(x-4,0,z)))/8;
                float dz=(w.Height(new Vector3(x,0,z+4))-w.Height(new Vector3(x,0,z-4)))/8;
                if(Mathf.Atan(Mathf.Sqrt(dx*dx+dz*dz))*Mathf.Rad2Deg>27)continue;
                Vector3 eye=new Vector3(x,h+1.75f,z);int visible=0;bool crownVisible=false;
                for(int k=0;k<targets.Length;k++)
                {
                    Vector3 target=targets[k].position+Vector3.up*3;int steps=Mathf.CeilToInt(Vector3.Distance(eye,target)/15);bool clear=true;
                    for(int j=2;j<steps-1;j++){Vector3 p=Vector3.Lerp(eye,target,j/(float)steps);if(w.Height(p)>p.y-.25f){clear=false;break;}}
                    if(clear){visible++;if(k==1)crownVisible=true;}
                }
                if(visible==0)continue;
                float distance=Vector3.Distance(eye,targets[1].position);
                float score=visible*1000+(crownVisible?500:0)-Mathf.Abs(distance-1150)*.1f-Mathf.Abs(h-330)*.2f;
                if(score>bestScore){bestScore=score;best=new Vector2(x,z);}
            }
            return best;
        }
        static void Label(Transform parent,string value,float x,float z,float size)
        {
            for(int pass=0;pass<2;pass++)
            {
                var go=new GameObject("Capture label"){hideFlags=HideFlags.HideAndDontSave};go.transform.SetParent(parent);go.transform.position=new Vector3(x+(pass==0?2:0),1800,z-(pass==0?2:0));go.transform.rotation=Quaternion.Euler(90,0,0);
                var text=go.AddComponent<TextMesh>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.text=value;text.fontSize=64;text.characterSize=size;text.anchor=TextAnchor.MiddleCenter;text.color=pass==0?Color.black:new Color(1,.97f,.83f);var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=text.font.material;renderer.sortingOrder=pass;
            }
        }
        static void Save(Camera c,string path,int w,int h)
        {
            var previous=RenderTexture.active;var rt=new RenderTexture(w,h,24);var image=new Texture2D(w,h,TextureFormat.RGB24,false);
            try{c.targetTexture=rt;c.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,w,h),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
            finally{c.targetTexture=null;RenderTexture.active=previous;Object.DestroyImmediate(rt);Object.DestroyImmediate(image);}
        }
    }
}

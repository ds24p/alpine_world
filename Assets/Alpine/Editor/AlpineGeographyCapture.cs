using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
namespace Alpine.Editor
{
    public static class AlpineGeographyCapture
    {
        [MenuItem("Alpine/Phase A/Capture Geography Overview")]
        public static void Capture()
        {
            var g=Object.FindFirstObjectByType<AlpineGeography>();
            if(!g)throw new System.InvalidOperationException("Open a Phase A geography scene first.");
            string folder=Path.GetDirectoryName(SceneManager.GetActiveScene().path);
            var holder=new GameObject("Temporary overview annotations"){hideFlags=HideFlags.HideAndDontSave};
            var cameraObject=new GameObject("Temporary capture camera"){hideFlags=HideFlags.HideAndDontSave};
            var c=cameraObject.AddComponent<Camera>();
            bool fog=RenderSettings.fog;
            try
            {
                c.CopyFrom(Camera.main);c.transform.position=Camera.main.transform.position;c.transform.rotation=Camera.main.transform.rotation;
                Save(c,folder+"/Oblique.png",1500,1000);
                float size=g.terrain.terrainData.size.x;
                c.orthographic=true;c.orthographicSize=size*.54f;c.transform.position=new Vector3(size*.5f,3000,size*.5f);c.transform.rotation=Quaternion.Euler(90,0,0);
                RenderSettings.fog=false;
                foreach(var l in g.landmarks)Label(holder.transform,l.displayName,l.position.x,l.position.z+30);
                Label(holder.transform,"NORTH (+Z)",size*.07f,size*.97f);
                Label(holder.transform,"2 x 2 km | blue = basin floors, no water",size*.34f,size*.025f);
                Save(c,folder+"/Overview.png",1500,1500);
            }
            finally{RenderSettings.fog=fog;Object.DestroyImmediate(cameraObject);Object.DestroyImmediate(holder);}
            AssetDatabase.Refresh();
        }
        static void Label(Transform parent,string label,float x,float z)
        {
            for(int pass=0;pass<2;pass++)
            {
                var go=new GameObject(label){hideFlags=HideFlags.HideAndDontSave};go.transform.SetParent(parent);go.transform.position=new Vector3(x+(pass==0?2:0),1100,z-(pass==0?2:0));go.transform.rotation=Quaternion.Euler(90,0,0);
                var text=go.AddComponent<TextMesh>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=64;text.characterSize=4.4f;text.anchor=TextAnchor.MiddleCenter;text.color=pass==0?Color.black:new Color(1,.97f,.83f);text.text=label;
                var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=text.font.material;renderer.sortingOrder=pass;
            }
        }
        static void Save(Camera c,string path,int w,int h)
        {
            var previous=RenderTexture.active;var rt=new RenderTexture(w,h,24);var texture=new Texture2D(w,h,TextureFormat.RGB24,false);
            try{c.targetTexture=rt;c.Render();RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,w,h),0,0);texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());}
            finally{c.targetTexture=null;RenderTexture.active=previous;Object.DestroyImmediate(rt);Object.DestroyImmediate(texture);}
        }
    }
}

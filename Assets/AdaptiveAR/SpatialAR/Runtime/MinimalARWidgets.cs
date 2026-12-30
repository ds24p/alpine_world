using UnityEngine;
using UnityEngine.UI;
namespace AdaptiveAR.Spatial
{
    public static class MinimalARWidgets
    {
        public static Color TrailSurface(float alpha) => new Color(.035f, .075f, .145f, alpha);
        public static Color EnvironmentSurface(float alpha) => new Color(.035f, .105f, .072f, alpha);
        public static Color WeatherSurface(float alpha) => new Color(.075f, .08f, .085f, alpha);

        static Sprite rounded;static Font font;
        static Material annotationOverlay;

        internal static Material AnnotationOverlay
        {
            get
            {
                if (annotationOverlay) return annotationOverlay;
                var shader = Resources.Load<Shader>("SpatialAnnotationOverlay");
                if (!shader || !shader.isSupported) return null;
                annotationOverlay = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                return annotationOverlay;
            }
        }

        internal static void ApplyAnnotationOverlay(RectTransform panel)
        {
            var material = AnnotationOverlay;
            if (!material) return;
            foreach (var graphic in panel.GetComponentsInChildren<Graphic>(true)) graphic.material = material;
        }
        public static Sprite Rounded
        {
            get
            {
                if(rounded)return rounded;int size=64;var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){name="Runtime rounded AR panel",hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp};var pixels=new Color[size*size];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++){Vector2 q=new Vector2(Mathf.Max(Mathf.Abs(x-31.5f)-21.5f,0),Mathf.Max(Mathf.Abs(y-31.5f)-21.5f,0));float alpha=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(9,10,q.magnitude));pixels[y*size+x]=new Color(1,1,1,alpha);}
                tex.SetPixels(pixels);tex.Apply();rounded=Sprite.Create(tex,new Rect(0,0,size,size),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(12,12,12,12));rounded.hideFlags=HideFlags.HideAndDontSave;return rounded;
            }
        }
        public static RectTransform Rect(string name,Transform parent,Vector2 size,Vector2 position)
        {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.sizeDelta=size;r.anchoredPosition=position;return r;}
        public static RectTransform Panel(string name,Transform parent,Vector2 size,Color color,out Image background)
        {
            var r=Rect(name,parent,size,Vector2.zero);var canvas=r.gameObject.AddComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.overrideSorting=false;
            background=r.gameObject.AddComponent<Image>();background.sprite=Rounded;background.type=Image.Type.Sliced;background.color=color;background.raycastTarget=false;return r;
        }
        public static Text Text(string name,Transform parent,Vector2 size,Vector2 position,int fontSize,Color color,TextAnchor anchor=TextAnchor.MiddleLeft)
        {
            if(!font)font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");var r=Rect(name,parent,size,position);var t=r.gameObject.AddComponent<Text>();t.font=font;t.fontSize=fontSize;t.color=color;t.alignment=anchor;t.raycastTarget=false;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;return t;
        }
    }
    public sealed class SpatialRouteLabel
    {
        public bool eligible;
        public RouteAnnotationData data;public Vector3 anchor,surface,tangent;public bool resolved,visible;
        public GameObject root;public RectTransform panel;public Image background;public Text hint;public CanvasGroup group;public DirectionArrowGraphic bearing;
        public LineRenderer arrow,leader;public float layoutLift;
        public Text title,secondary;public bool poseInitialized;public Vector3 layoutOffset,desiredLayoutOffset;
        public string suppressionReason;
        public int placementSlot;
        public float lastOccluded;
        public bool usingRequiredOverlay;
        public float worldPlacementClearSince;
        public readonly Vector3[] arrowPositions=new Vector3[5];
        public void SetTarget(bool target,float opacity)
        {background.color=MinimalARWidgets.TrailSurface(Mathf.Clamp01(Mathf.Max(.72f,opacity)+(target ? .10f : 0)));hint.text="";}
    }
}

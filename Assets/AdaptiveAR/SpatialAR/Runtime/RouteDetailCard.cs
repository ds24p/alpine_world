using UnityEngine;
using UnityEngine.UI;

namespace AdaptiveAR.Spatial
{
    public sealed class RouteDetailCard : MonoBehaviour
    {
        public Camera viewer;
        public Color accent=new Color(.5f,.86f,.81f,1);
        [Range(.05f,.6f)]public float opacity=.28f;
        public Vector3 cameraOffset=new Vector3(.3f,-.1f,1.8f);
        public float widthMetres=.6f;
        public float desiredPixelWidth=280,maximumViewportWidthFraction=.34f,maximumViewportHeightFraction=.28f;
        public float maximumWorldWidth=1.1f,minimumReadingDistance=.75f;
        public bool IsOpen=>opened;
        public RectTransform Panel => panel;
        public bool IsVisible=>panel&&panel.gameObject.activeSelf;
        public RouteAnnotationData Selected {get;private set;}
        public Vector3 WorldPosition=>panel?panel.position:Vector3.zero;
        public Quaternion WorldRotation=>panel?panel.rotation:Quaternion.identity;
        public int RecenterCount {get;private set;}
        public string DisplayedText=>title?title.text+"\n"+body.text+"\n"+foot.text:"";
        public DestinationNavigation navigation;
        public string EnvironmentId{get;private set;}public InformationCategory EnvironmentCategory{get;private set;}
        string[] environmentRows;int environmentPage;public int EnvironmentPageCount=>environmentRows==null?0:Mathf.CeilToInt(environmentRows.Length/5f);
        bool opened;
        RectTransform panel;
        Text title,body,foot;
        Image background;
        readonly Vector3[] corners=new Vector3[4];
        void Awake(){Prepare();}
        void Prepare()
        {
            if(panel||!viewer)return;
            panel=MinimalARWidgets.Panel("Spatial route details",transform,new Vector2(500,244),new Color(.025f,.075f,.08f,opacity),out background);
            title=MinimalARWidgets.Text("Destination",panel,new Vector2(456,54),new Vector2(0,83),36,new Color(.96f,.99f,.98f));
            title.resizeTextForBestFit=true;title.resizeTextMinSize=30;title.resizeTextMaxSize=36;
            body=MinimalARWidgets.Text("Available route metadata",panel,new Vector2(456,112),new Vector2(0,-1),26,new Color(.91f,.96f,.95f));
            foot=MinimalARWidgets.Text("Inspect and close hint",panel,new Vector2(456,28),new Vector2(0,-93),22,accent);
            foreach(var text in new[]{title,body,foot}){var shadow=text.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(.01f,.025f,.03f,.7f);shadow.effectDistance=new Vector2(1,-1.2f);}
            panel.gameObject.SetActive(false);
        }
        public void Open(RouteAnnotationData data)
        {
            if(opened)Close();
            Prepare();if(!panel)return;
            EnvironmentId=null;
            body.fontSize=26;body.rectTransform.sizeDelta=new Vector2(456,112);body.rectTransform.anchoredPosition=new Vector2(0,-1);
            Prepare();if(!panel)return;
            Selected=data;title.text=data.title;
            // Metrics and scope are unchanged; presentation only.
            body.text=data.difficulty+" route\n"+(data.distanceMeters/1000).ToString("F2")+" km   ·   "+(navigation&&!data.requiresReview?navigation.EstimatedMovingTime(data.distanceMeters):"—")+"\n+"+data.ascentMeters.ToString("F0")+" m ascent\n"+(data.requiresReview?"Route unavailable":"Moving estimate excludes stops");
            foot.fontSize=19;foot.rectTransform.sizeDelta=new Vector2(456,54);foot.rectTransform.anchoredPosition=new Vector2(0,-90);
            foot.text=navigation&&navigation.Started?"R · Follow this route   V · Compare routes\nE · Bring card here    Esc · Close":"E · Bring here     Esc · Close";
            background.color=MinimalARWidgets.TrailSurface(Mathf.Max(.78f,opacity));
            opened=true;Recenter();
            if(navigation)navigation.log.RecordOnDemand("ROUTE_DETAIL_OPEN",data.edgeId,InformationCategory.Navigation.ToString(),data.provenance);
        }
        public void ShowMessage(string heading,string content,string controls)
        {Prepare();if(!panel)return;EnvironmentId=null;Selected=null;background.color=MinimalARWidgets.TrailSurface(Mathf.Max(.78f,opacity));body.fontSize=22;body.rectTransform.sizeDelta=new Vector2(456,134);body.rectTransform.anchoredPosition=new Vector2(0,-5);title.text=heading;body.text=content;foot.text=controls;opened=true;Recenter();}
        public void OpenEnvironment(string id,InformationCategory category,string heading,string content,string provenance)
        {if(opened)Close();ShowMessage(heading,content,"E · Bring card here    Esc · Close");EnvironmentId=id;EnvironmentCategory=category;background.color=category==InformationCategory.Weather?MinimalARWidgets.WeatherSurface(Mathf.Max(.78f,opacity)):MinimalARWidgets.EnvironmentSurface(Mathf.Max(.78f,opacity));body.fontSize=22;body.rectTransform.sizeDelta=new Vector2(456,134);body.rectTransform.anchoredPosition=new Vector2(0,-5);environmentRows=content.Split('\n');environmentPage=0;PageEnvironment(0);if(navigation)navigation.GetComponent<UnifiedInformationPresenter>()?.RefreshPresentation();if(navigation)navigation.log.RecordOnDemand("ENVIRONMENT_DETAIL_OPEN",id,category.ToString(),provenance);}
        public void PageEnvironment(int delta){if(EnvironmentId==null||EnvironmentPageCount==0)return;environmentPage=Mathf.Clamp(environmentPage+delta,0,EnvironmentPageCount-1);int start=environmentPage*5,count=Mathf.Min(5,environmentRows.Length-start);body.text=string.Join("\n",environmentRows,start,count);foot.text=EnvironmentPageCount>1?"← / → · More ("+(environmentPage+1)+"/"+EnvironmentPageCount+")\nE · Bring here   Esc · Close":"E · Bring here    Esc · Close";if(delta!=0&&navigation)navigation.log.RecordOnDemand("ENVIRONMENT_DETAIL_PAGE",EnvironmentId,EnvironmentCategory.ToString(),null);}
        public void Recenter()
        {
            if(!opened||!panel||!viewer)return;
            panel.gameObject.SetActive(true);
            panel.position=viewer.transform.TransformPoint(cameraOffset);
            Vector3 flat=Vector3.ProjectOnPlane(panel.position-viewer.transform.position,Vector3.up);
            panel.rotation=Quaternion.LookRotation(flat,Vector3.up);
            float maxWidth=Mathf.Min(viewer.pixelWidth*maximumViewportWidthFraction,viewer.pixelHeight*maximumViewportHeightFraction*500/244f);
            float pixels=Mathf.Min(desiredPixelWidth,maxWidth);
            float depth=Mathf.Max(.2f,Vector3.Dot(panel.position-viewer.transform.position,viewer.transform.forward));
            float perPixel=2*depth*Mathf.Tan(viewer.fieldOfView*.5f*Mathf.Deg2Rad)/Mathf.Max(1,viewer.pixelHeight);
            panel.localScale=Vector3.one*Mathf.Clamp(pixels*perPixel,.4f,maximumWorldWidth)/500;
            // Correct the actual projected width once; pose and scale remain fixed until explicit E.
            float projected=ProjectedRect().width;
            if(projected>.1f)panel.localScale*=Mathf.Min(1,pixels/projected);
            RecenterCount++;
        }
        void LateUpdate()
        {
            if(!opened||!panel||!viewer)return;
            float distance=Vector3.Distance(panel.position,viewer.transform.position);
            float depth=Vector3.Dot(viewer.transform.forward,panel.position-viewer.transform.position);
            Rect r=ProjectedRect();
            // Hide a too-near/oversized slate without moving it. E can always bring it back.
            bool readable=distance>=minimumReadingDistance&&depth>.15f&&r.width<viewer.pixelWidth*.52f&&r.height<viewer.pixelHeight*.6f;
            panel.gameObject.SetActive(readable);
        }
        Rect ProjectedRect()
        {
            panel.GetWorldCorners(corners);Vector2 min=new Vector2(float.PositiveInfinity,float.PositiveInfinity),max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            for(int i=0;i<4;i++){Vector3 p=viewer.WorldToScreenPoint(corners[i]);min=Vector2.Min(min,p);max=Vector2.Max(max,p);}
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
        public void Close(){if(opened&&EnvironmentId!=null&&navigation)navigation.log.RecordOnDemand("ENVIRONMENT_DETAIL_CLOSE",EnvironmentId,EnvironmentCategory.ToString(),null);else if(opened&&Selected!=null&&navigation)navigation.log.RecordOnDemand("ROUTE_DETAIL_CLOSE",Selected.edgeId,InformationCategory.Navigation.ToString(),Selected.provenance);EnvironmentId=null;opened=false;if(panel)panel.gameObject.SetActive(false);Selected=null;}
        void OnDisable(){Close();}
        void OnDestroy(){if(panel)Destroy(panel.gameObject);}
    }
}


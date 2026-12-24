using UnityEngine;
using UnityEngine.UI;
namespace AdaptiveAR.Spatial
{
    // Five fixed columns keep the complete outlook under one fifth of the view width/height area.
    public sealed class WeatherOutlookView:MonoBehaviour
    {
        public UnifiedInformationPresenter information;
        public RectTransform Panel{get;private set;}public int VisibleHours{get;private set;}
        Text heading;readonly Text[] times=new Text[5],temperatures=new Text[5],conditions=new Text[5];readonly WeatherIconGraphic[] icons=new WeatherIconGraphic[5];
        void Start(){Build();}
        void Build(){bool complete=Panel&&heading;for(int i=0;i<5;i++)complete=complete&&times[i]&&temperatures[i]&&conditions[i]&&icons[i];if(complete)return;if(Panel){Panel.gameObject.SetActive(false);Destroy(Panel.gameObject);Panel=null;}Panel=MinimalARWidgets.Panel("Hourly weather outlook",information.viewer.transform,new Vector2(700,160),new Color(.025f,.075f,.08f,.52f),out _);heading=MinimalARWidgets.Text("Upcoming hours",Panel,new Vector2(670,30),new Vector2(0,61),25,Color.white);heading.text="Upcoming hours";
            for(int i=0;i<5;i++){float x=-275+i*137;times[i]=MinimalARWidgets.Text("Hour",Panel,new Vector2(130,34),new Vector2(x,30),24,Color.white,TextAnchor.MiddleCenter);var r=MinimalARWidgets.Rect("Weather icon",Panel,new Vector2(36,30),new Vector2(x,2));icons[i]=r.gameObject.AddComponent<WeatherIconGraphic>();icons[i].raycastTarget=false;temperatures[i]=MinimalARWidgets.Text("Temperature",Panel,new Vector2(130,34),new Vector2(x,-28),24,Color.white,TextAnchor.MiddleCenter);conditions[i]=MinimalARWidgets.Text("Condition",Panel,new Vector2(135,25),new Vector2(x,-58),18,Color.white,TextAnchor.MiddleCenter);}}
        public void Refresh(){if(!information)return;Build();var nav=information.navigation;var data=information.weather;bool demand=data&&nav.details.IsOpen&&nav.details.EnvironmentId=="weather:"+data.scenarioId;bool calm=information.ContextNow()=="CALM_WALKING"||information.ContextNow()=="OFF_TRAIL"||information.ContextNow()=="ARRIVAL";VisibleHours=!data||data.upcomingHours==null||!nav.Started||nav.ModalOpen?0:demand?5:!calm||nav.details.IsOpen?0:information.density.Level==4?2:information.density.Level==5?5:0;VisibleHours=Mathf.Min(VisibleHours,data&&data.upcomingHours!=null?data.upcomingHours.Length:0);Panel.gameObject.SetActive(VisibleHours>0);if(VisibleHours==0)return;
            Panel.sizeDelta=new Vector2(VisibleHours==2?300:700,160);heading.rectTransform.sizeDelta=new Vector2(Panel.rect.width-30,30);for(int i=0;i<5;i++){bool show=i<VisibleHours;times[i].gameObject.SetActive(show);temperatures[i].gameObject.SetActive(show);conditions[i].gameObject.SetActive(show);icons[i].gameObject.SetActive(show);if(!show)continue;var h=data.upcomingHours[i];float x=(i-(VisibleHours-1)*.5f)*137;times[i].rectTransform.anchoredPosition=new Vector2(x,30);temperatures[i].rectTransform.anchoredPosition=new Vector2(x,-28);conditions[i].rectTransform.anchoredPosition=new Vector2(x,-58);icons[i].rectTransform.anchoredPosition=new Vector2(x,2);times[i].text="+"+h.hoursAhead+" h";temperatures[i].text=h.temperatureCelsius.ToString("F0")+" °C";conditions[i].text=WeatherScenarioData.ConditionName(h.condition);icons[i].Condition=h.condition;}
            var cam=information.viewer;Panel.position=cam.ViewportToWorldPoint(new Vector3(.77f,demand ? .63f : .69f,1.5f));Panel.rotation=cam.transform.rotation;float pixel=2*1.5f*Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f)/cam.pixelHeight;Panel.localScale=Vector3.one*pixel*Mathf.Min(.65f,cam.pixelWidth*.44f/Panel.rect.width);}
        void OnDestroy(){if(Panel)Destroy(Panel.gameObject);}
    }
}

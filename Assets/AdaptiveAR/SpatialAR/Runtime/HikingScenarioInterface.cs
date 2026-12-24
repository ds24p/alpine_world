using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
namespace AdaptiveAR.Spatial
{
    public sealed class HikingScenarioInterface:MonoBehaviour
    {
        public DestinationNavigation navigation;public InformationDensityController density;
        [SerializeField]bool developerDebugMode;
        public bool DebugEnabled{
            get{
                #if UNITY_EDITOR
                return developerDebugMode;
                #else
                return false;
                #endif
            }
        }
        public int SelectedMood{get;private set;}public int SelectedFatigue{get;private set;}
        public bool QuestionnaireVisible=>root&&root.activeSelf;
        public const string StudyDisclosure="Study simulation: weather and landmarks are not real-world observations.\nHeights are relative to this environment, not sea level.\nScroll = glasses-frame swipe · E = details · H = weather.";
        GameObject root,eventRoot;Text heading,destination,introduction;Button begin,postpone;readonly Button[] moodButtons=new Button[5],fatigueButtons=new Button[5];bool lastModal;
        readonly string[] moods={"Very negative","Negative","Neutral","Positive","Very positive"};readonly string[] fatigue={"Not tired","Slightly tired","Moderately tired","Very tired","Extremely tired"};
        readonly Color normal=new Color(.07f,.15f,.17f,.55f),selected=new Color(.12f,.4f,.42f,.92f);
        void Start(){Build();}
        void Build()
        {
            if(root)return;root=new GameObject("Hiking setup and check-in",typeof(RectTransform));root.transform.SetParent(transform,false);var canvas=root.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=30;var scaler=root.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(960,600);scaler.matchWidthOrHeight=.5f;root.AddComponent<GraphicRaycaster>();
            if(!FindFirstObjectByType<EventSystem>()){eventRoot=new GameObject("Hiking UI input",typeof(EventSystem),typeof(InputSystemUIInputModule));eventRoot.transform.SetParent(transform,false);}
            var panel=MinimalARWidgets.Rect("Quiet setup surface",root.transform,new Vector2(640,438),Vector2.zero);var image=panel.gameObject.AddComponent<Image>();image.sprite=MinimalARWidgets.Rounded;image.type=Image.Type.Sliced;image.color=new Color(.035f,.09f,.105f,.76f);
            introduction=MakeText(panel,StudyDisclosure,new Vector2(592,70),new Vector2(0,100),13);
            heading=MakeText(panel,"Before your hike",new Vector2(592,34),new Vector2(0,185),24);destination=MakeText(panel,"",new Vector2(592,28),new Vector2(0,153),17);
            MakeText(panel,"How are you feeling right now?",new Vector2(592,28),new Vector2(0,40),18);MakeText(panel,"How physically tired do you feel?",new Vector2(592,28),new Vector2(0,-51),18);
            for(int i=0;i<5;i++){int rating=i+1;moodButtons[i]=MakeButton(panel,rating+" · "+moods[i],new Vector2(112,46),new Vector2(-240+i*120,-3),()=>{SelectedMood=rating;UpdateControls();});fatigueButtons[i]=MakeButton(panel,rating+" · "+fatigue[i],new Vector2(112,46),new Vector2(-240+i*120,-94),()=>{SelectedFatigue=rating;UpdateControls();});}
            begin=MakeButton(panel,"Begin hike",new Vector2(250,36),new Vector2(0,-182),()=>navigation.SubmitRatings(SelectedMood,SelectedFatigue));postpone=MakeButton(panel,"Later",new Vector2(112,36),new Vector2(236,-182),()=>navigation.PostponeCheckIn());root.SetActive(false);
        }
        Text MakeText(Transform parent,string value,Vector2 size,Vector2 pos,int font){var t=MinimalARWidgets.Text(value,parent,size,pos,font,new Color(.96f,.99f,.98f));t.text=value;return t;}
        Button MakeButton(Transform parent,string value,Vector2 size,Vector2 pos,UnityEngine.Events.UnityAction action){var rect=MinimalARWidgets.Rect(value,parent,size,pos);var image=rect.gameObject.AddComponent<Image>();image.sprite=MinimalARWidgets.Rounded;image.type=Image.Type.Sliced;image.color=normal;var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;var colors=button.colors;colors.highlightedColor=new Color(.7f,1,1);colors.selectedColor=Color.white;colors.disabledColor=new Color(.5f,.5f,.5f,.6f);button.colors=colors;button.onClick.AddListener(action);var text=MakeText(rect,value,size-new Vector2(10,4),Vector2.zero,15);text.alignment=TextAnchor.MiddleCenter;return button;}
        void LateUpdate(){if(!root)Build();bool modal=navigation.ModalOpen;if(modal&&!lastModal){SelectedMood=SelectedFatigue=0;heading.text=navigation.Started?"A moment to check in":"Before your hike";destination.text="Walking to · "+navigation.DestinationName;introduction.text=(navigation.Started?"Please rate your current mood and physical fatigue.":StudyDisclosure)+"\n"+(density.mode==HikingExperimentMode.Automatic?"Information adjusts automatically; swipe correction is off.":density.mode==HikingExperimentMode.Manual?"Use the frame swipe to choose how much information you see.":"Information adjusts automatically; frame swipes let you correct it.");begin.GetComponentInChildren<Text>().text=navigation.Started?"Continue hike":"Begin hike";postpone.gameObject.SetActive(navigation.Started);UpdateControls();}root.SetActive(modal);lastModal=modal;}
        void UpdateControls(){if(!begin)return;begin.interactable=SelectedMood>0&&SelectedFatigue>0;for(int i=0;i<5;i++){moodButtons[i].GetComponent<Image>().color=SelectedMood==i+1?selected:normal;fatigueButtons[i].GetComponent<Image>().color=SelectedFatigue==i+1?selected:normal;}}
        public void SetRatings(int mood,int tired){SelectedMood=Mathf.Clamp(mood,1,5);SelectedFatigue=Mathf.Clamp(tired,1,5);UpdateControls();}
        public void ConfirmRatings(){if(SelectedMood>0&&SelectedFatigue>0)navigation.SubmitRatings(SelectedMood,SelectedFatigue);}
        void OnGUI(){
            #if UNITY_EDITOR
            if(DebugEnabled){GUI.Box(new Rect(12,12,370,142),"Developer diagnostics");GUI.Label(new Rect(22,36,350,112),"Density "+density.Level+" · "+navigation.ContextName+"\nOverride "+density.OverrideActive+" · Mood "+navigation.Mood+" · Fatigue "+navigation.Fatigue+"\n"+density.Feedback+"\nRoute "+navigation.RecommendedEdgeId);}
            #endif
        }
        void OnDestroy(){if(root)Destroy(root);if(eventRoot)Destroy(eventRoot);}
    }
}


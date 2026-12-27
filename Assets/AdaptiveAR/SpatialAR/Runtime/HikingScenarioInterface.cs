using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using System.Collections.Generic;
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
        public int SelectedFatigue{get;private set;}
        public bool QuestionnaireVisible=>root&&root.activeSelf;
        public const string StudyDisclosure="Study simulation: weather and landmarks are not real-world observations.\nHeights are relative to this environment, not sea level.\nAim with the center of your view. Press E for details or H for weather.";
        const string HudInstructions="Hold Left Alt for the HUD cursor and click weather to inspect it.";
        const string DensityInstructions="Aim at an Environment or Trail annotation and scroll the mouse wheel.\nAs a fallback, hold Z (Environment) or X (Trail) while scrolling. With Left Alt, scroll over the navigation HUD.";
        GameObject root,eventRoot;Text heading,destination,introduction,fatigueQuestion;Button begin,postpone;readonly Button[] fatigueButtons=new Button[5];bool lastModal,lastStarted;
        RectTransform setupPanel;
        readonly Button[] hikeButtons = new Button[3];
        List<DestinationNavigation.HikeOption> hikeOptions;
        int selectedHike = -1;
        HikingExperimentMode? selectedMode;
        readonly Button[] modeButtons = new Button[2];
        Text modePrompt;
        readonly string[] fatigue={"Not fatigued","Slightly fatigued","Moderately fatigued","Very fatigued","Extremely fatigued"};
        readonly Color normal=new Color(.07f,.15f,.17f,.55f),selected=new Color(.12f,.4f,.42f,.92f);
        void Start(){Build();}
        void Build()
        {
            if(root)return;root=new GameObject("Hiking setup and check-in",typeof(RectTransform));root.transform.SetParent(transform,false);var canvas=root.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=30;var scaler=root.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(960,600);scaler.matchWidthOrHeight=.5f;root.AddComponent<GraphicRaycaster>();
            if(!FindFirstObjectByType<EventSystem>()){eventRoot=new GameObject("Hiking UI input",typeof(EventSystem),typeof(InputSystemUIInputModule));eventRoot.transform.SetParent(transform,false);}
            var panel=MinimalARWidgets.Rect("Quiet setup surface",root.transform,new Vector2(640,332),Vector2.zero);var image=panel.gameObject.AddComponent<Image>();image.sprite=MinimalARWidgets.Rounded;image.type=Image.Type.Sliced;image.color=new Color(.035f,.09f,.105f,.76f);
            setupPanel = panel;
            introduction=MakeText(panel,StudyDisclosure,new Vector2(592,108),new Vector2(0,44),13);
            introduction.alignment=TextAnchor.LowerLeft;
            heading=MakeText(panel,"Before your hike",new Vector2(592,34),new Vector2(0,137),24);destination=MakeText(panel,"",new Vector2(592,28),new Vector2(0,105),17);
            fatigueQuestion=MakeText(panel,"How physically fatigued do you feel?",new Vector2(592,28),new Vector2(0,-22),18);
            modePrompt = MakeText(panel, "Choose an adaptation mode", new Vector2(592, 22), new Vector2(0, -26), 16);
            modeButtons[0] = MakeButton(panel, "Automatic", new Vector2(288, 33), new Vector2(-152, -54),
                () => SetModeSelection(HikingExperimentMode.Automatic));
            modeButtons[1] = MakeButton(panel, "Adaptive", new Vector2(288, 33), new Vector2(152, -54),
                () => SetModeSelection(HikingExperimentMode.Adaptive));
            for (int i = 0; i < hikeButtons.Length; i++)
            {
                int index = i;
                hikeButtons[i] = MakeButton(panel, "Hike option", new Vector2(192, 72), new Vector2((i - 1) * 200, 22),
                    () => SetHikeSelection(index));
                hikeButtons[i].GetComponentInChildren<Text>().fontSize = 14;
            }
            for(int i=0;i<5;i++){int rating=i+1;fatigueButtons[i]=MakeButton(panel,rating+" · "+fatigue[i],new Vector2(112,46),new Vector2(-240+i*120,-62),()=>{SelectedFatigue=rating;UpdateControls();});}
            begin=MakeButton(panel,"Begin hike",new Vector2(250,36),new Vector2(0,-121),ConfirmFatigue);postpone=MakeButton(panel,"Later",new Vector2(112,36),new Vector2(236,-121),()=>navigation.PostponeCheckIn());root.SetActive(false);
        }
        Text MakeText(Transform parent,string value,Vector2 size,Vector2 pos,int font){var t=MinimalARWidgets.Text(value,parent,size,pos,font,new Color(.96f,.99f,.98f));t.text=value;return t;}
        Button MakeButton(Transform parent,string value,Vector2 size,Vector2 pos,UnityEngine.Events.UnityAction action){var rect=MinimalARWidgets.Rect(value,parent,size,pos);var image=rect.gameObject.AddComponent<Image>();image.sprite=MinimalARWidgets.Rounded;image.type=Image.Type.Sliced;image.color=normal;var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;var colors=button.colors;colors.highlightedColor=new Color(.7f,1,1);colors.selectedColor=Color.white;colors.disabledColor=new Color(.5f,.5f,.5f,.6f);button.colors=colors;button.onClick.AddListener(action);var text=MakeText(rect,value,size-new Vector2(10,4),Vector2.zero,15);text.alignment=TextAnchor.MiddleCenter;return button;}
        void LateUpdate()
        {
            if (!root) Build();
            bool modal = navigation.ModalOpen;
            bool started = navigation.Started;
            if (modal && (!lastModal || lastStarted != started)) ConfigureQuestionnaire(started);
            root.SetActive(modal);
            lastModal = modal;
            lastStarted = started;
        }

        void ConfigureQuestionnaire(bool checkIn)
        {
            SelectedFatigue = 0;
            selectedHike = -1;
            selectedMode = null;
            modePrompt.gameObject.SetActive(!checkIn);
            foreach (var button in modeButtons) button.gameObject.SetActive(!checkIn);
            hikeOptions = checkIn ? null : navigation.GetHikeOptions();
            setupPanel.sizeDelta = new Vector2(640, checkIn ? 332 : 478);
            heading.rectTransform.anchoredPosition = new Vector2(0, checkIn ? 137 : 215);
            destination.rectTransform.anchoredPosition = new Vector2(0, checkIn ? 105 : 182);
            introduction.rectTransform.anchoredPosition = new Vector2(0, checkIn ? 44 : 120);
            fatigueQuestion.rectTransform.anchoredPosition = new Vector2(0, checkIn ? -22 : -83);
            heading.text = checkIn ? "A moment to check in" : "Before your hike";
            destination.text = checkIn ? "Walking to · " + navigation.DestinationName :
                hikeOptions.Count > 0 ? "Choose a hike · estimates exclude stops" : "No hikes available from this location";
            introduction.text = "Please rate your current physical fatigue.";

            for (int i = 0; i < hikeButtons.Length; i++)
            {
                bool available = !checkIn && i < hikeOptions.Count;
                hikeButtons[i].gameObject.SetActive(available);
                if (!available) continue;
                var hike = hikeOptions[i];
                hikeButtons[i].GetComponentInChildren<Text>().text =
                    $"{hike.Label} hike\n{hike.DestinationName}\n{hike.Distance / 1000f:0.00} km · {hike.MovingTime}";
            }

            for (int i = 0; i < fatigueButtons.Length; i++)
                ((RectTransform)fatigueButtons[i].transform).anchoredPosition = new Vector2(-240 + i * 120, checkIn ? -62 : -121);
            ((RectTransform)begin.transform).anchoredPosition = new Vector2(0, checkIn ? -121 : -177);
            begin.GetComponentInChildren<Text>().text = checkIn ? "Continue hike" : "Begin hike";
            postpone.gameObject.SetActive(checkIn);
            UpdateControls();
        }

        void UpdateControls()
        {
            if (!begin) return;
            if (!navigation.Started)
                introduction.text = StudyDisclosure + "\n" + HudInstructions + "\n" +
                    "Automatic follows context. Adaptive also learns from your corrections." +
                    (selectedMode == HikingExperimentMode.Adaptive ? "\n" + DensityInstructions : "");
            begin.interactable = SelectedFatigue > 0 && (navigation.Started || selectedHike >= 0 && selectedMode.HasValue);
            modeButtons[0].GetComponent<Image>().color = selectedMode == HikingExperimentMode.Automatic ? selected : normal;
            modeButtons[1].GetComponent<Image>().color = selectedMode == HikingExperimentMode.Adaptive ? selected : normal;
            for (int i = 0; i < hikeButtons.Length; i++)
                hikeButtons[i].GetComponent<Image>().color = i == selectedHike ? selected : normal;
            for (int i = 0; i < fatigueButtons.Length; i++)
                fatigueButtons[i].GetComponent<Image>().color = SelectedFatigue == i + 1 ? selected : normal;
        }
        public void SetFatigueSelection(int rating){SelectedFatigue=Mathf.Clamp(rating,1,5);UpdateControls();}
        public void SetHikeSelection(int index)
        {
            if (navigation.Started || hikeOptions == null || index < 0 || index >= hikeOptions.Count) return;
            selectedHike = index;
            UpdateControls();
        }
        public void SetModeSelection(HikingExperimentMode mode)
        {
            if (navigation.Started || (mode != HikingExperimentMode.Automatic && mode != HikingExperimentMode.Adaptive)) return;
            selectedMode = mode;
            UpdateControls();
        }

        public void ConfirmFatigue()
        {
            if (SelectedFatigue == 0) return;
            if (navigation.Started) navigation.SubmitFatigue(SelectedFatigue);
            else if (selectedHike >= 0 && selectedMode.HasValue)
            {
                var previous = density.mode;
                density.mode = selectedMode.Value;
                if (navigation.BeginSelectedHike(hikeOptions[selectedHike].DestinationId, SelectedFatigue))
                    navigation.log.Record("GAME_MODE_SELECTED", density.mode.ToString());
                else
                    density.mode = previous;
            }
        }
        void OnGUI(){
            #if UNITY_EDITOR
            if(DebugEnabled){GUI.Box(new Rect(12,12,370,142),"Developer diagnostics");GUI.Label(new Rect(22,36,350,112),"Density "+density.Applied.environment+"/"+density.Applied.trail+" · "+navigation.ContextName+"\nOverrides "+(density.OverrideRemaining(DensityCategory.Environment,Time.unscaledTime)>0)+"/"+(density.OverrideRemaining(DensityCategory.Trail,Time.unscaledTime)>0)+" · Fatigue "+(navigation.PerceivedFatigue?.ToString()??"Unset")+"\n"+navigation.CurrentContext.TrailContext+" · "+navigation.CurrentContext.PhysicalActivity+"\n"+density.Feedback+"\nRoute "+navigation.RecommendedEdgeId);}
            #endif
        }
        void OnDestroy(){if(root)Destroy(root);if(eventRoot)Destroy(eventRoot);}
    }
}


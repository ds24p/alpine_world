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
        public const string StudyDisclosure="Study simulation: weather and landmarks are not real-world observations.\nHeights are relative to this environment, not sea level.";
        const string HudInstructions="WASD to walk. Move the crosshair to an edge to turn. Hold either Ctrl for mouse-look.\nE for details, H for weather. Click either top panel for details. Hold Left Alt for the cursor.";
        const string DensityInstructions="Adaptive controls: point and scroll, or hold Z or X and scroll.";
        const string AutomaticDescription = "Information density automatically adjusts to your hiking context.";
        const string AdaptiveDescription = "Information density adjusts to your hiking context and learns from your manual adjustments.";
        GameObject root,eventRoot;Text heading,destination,introduction,fatigueQuestion;Button begin,postpone;readonly Button[] fatigueButtons=new Button[5];bool lastModal,lastStarted;
        RectTransform setupPanel;
        Text scaleLow, scaleHigh, selectionSummary;
        readonly Button[] hikeButtons = new Button[3];
        List<DestinationNavigation.HikeOption> hikeOptions;
        int selectedHike = -1;
        HikingExperimentMode? selectedMode;
        readonly Button[] modeButtons = new Button[2];
        Text modePrompt, setupTitle;
        readonly Text[] modeDescriptions = new Text[2];
        readonly Text[] fatigueCaptions = new Text[5];
        static readonly Color PanelColor = new Color(.035f, .09f, .105f, .96f);
        readonly string[] fatigue={"Not fatigued","Slightly fatigued","Moderately fatigued","Very fatigued","Extremely fatigued"};
        readonly Color normal=new Color(.07f,.15f,.17f,.55f),selected=new Color(.12f,.4f,.42f,.92f);
        void Start(){Build();}
        void Build()
        {
            if(root)return;root=new GameObject("Hiking setup and check-in",typeof(RectTransform));root.transform.SetParent(transform,false);var canvas=root.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=30;var scaler=root.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(960,600);scaler.matchWidthOrHeight=.5f;root.AddComponent<GraphicRaycaster>();
            if(!FindFirstObjectByType<EventSystem>()){eventRoot=new GameObject("Hiking UI input",typeof(EventSystem),typeof(InputSystemUIInputModule));eventRoot.transform.SetParent(transform,false);}
            var panel=MinimalARWidgets.Rect("Quiet setup surface",root.transform,new Vector2(640,332),Vector2.zero);var image=panel.gameObject.AddComponent<Image>();image.sprite=MinimalARWidgets.Rounded;image.type=Image.Type.Sliced;image.color=PanelColor;
            setupPanel = panel;
            setupTitle = MakeText(panel, "Before your hike", new Vector2(592, 30), new Vector2(0, 204), 23);
            introduction = MakeText(panel, StudyDisclosure + "\n" + HudInstructions + "\n" + DensityInstructions,
                new Vector2(592, 84), new Vector2(0, -172), 13);
            introduction.alignment = TextAnchor.UpperLeft;
            heading=MakeText(panel,"Before your hike",new Vector2(592,34),new Vector2(0,137),24);destination=MakeText(panel,"",new Vector2(592,28),new Vector2(0,105),17);
            fatigueQuestion=MakeText(panel,"How physically fatigued do you feel?",new Vector2(592,28),new Vector2(0,-22),18);
            modePrompt = MakeText(panel, "Choose an adaptation mode", new Vector2(592, 22), new Vector2(0, 73), 16);
            modeButtons[0] = MakeButton(panel, "Automatic", new Vector2(288, 33), new Vector2(-152, 44),
                () => SetModeSelection(HikingExperimentMode.Automatic));
            modeButtons[1] = MakeButton(panel, "Adaptive", new Vector2(288, 33), new Vector2(152, 44),
                () => SetModeSelection(HikingExperimentMode.Adaptive));
            for (int i = 0; i < hikeButtons.Length; i++)
            {
                int index = i;
                hikeButtons[i] = MakeButton(panel, "Hike option", new Vector2(192, 72), new Vector2((i - 1) * 200, 123),
                    () => SetHikeSelection(index));
                hikeButtons[i].GetComponentInChildren<Text>().fontSize = 14;
            }
            modeDescriptions[0] = MakeText(panel, AutomaticDescription, new Vector2(272, 44), new Vector2(-152, 2), 13);
            modeDescriptions[1] = MakeText(panel, AdaptiveDescription, new Vector2(272, 44), new Vector2(152, 2), 13);
            foreach (var description in modeDescriptions) description.alignment = TextAnchor.UpperLeft;

            for (int i = 0; i < fatigueButtons.Length; i++)
            {
                int rating = i + 1;
                float x = (i - 2) * 96;
                var button = MakeButton(panel, rating.ToString(), new Vector2(88, 46), new Vector2(x, -5),
                    () => SetFatigueSelection(rating));
                button.GetComponentInChildren<Text>().fontSize = 19;
                fatigueButtons[i] = button;
                fatigueCaptions[i] = MakeText(panel, fatigue[i], new Vector2(94, 30), new Vector2(x, -118), 13);
                fatigueCaptions[i].alignment = TextAnchor.UpperCenter;
            }
            scaleLow = MakeText(panel, "Not fatigued", new Vector2(220, 22), new Vector2(-126, -38), 14);
            scaleHigh = MakeText(panel, "Very fatigued", new Vector2(220, 22), new Vector2(126, -38), 14);
            scaleLow.alignment = TextAnchor.MiddleLeft;
            scaleHigh.alignment = TextAnchor.MiddleRight;
            selectionSummary = MakeText(panel, "", new Vector2(472, 22), new Vector2(0, -63), 13);
            begin=MakeButton(panel,"Begin hike",new Vector2(250,36),new Vector2(0,-121),ConfirmFatigue);
            postpone=MakeButton(panel,"Later",new Vector2(142,36),new Vector2(-165,-101),()=>navigation.PostponeCheckIn());
            root.SetActive(false);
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
            if (modal)
            {
                var bounds = ((RectTransform)root.transform).rect.size - new Vector2(24, 24);
                float fit = Mathf.Min(1f, bounds.x / setupPanel.rect.width, bounds.y / setupPanel.rect.height);
                setupPanel.localScale = Vector3.one * Mathf.Max(.1f, fit);
            }
            lastModal = modal;
            lastStarted = started;
        }

        void ConfigureQuestionnaire(bool checkIn)
        {
            SelectedFatigue = checkIn ? navigation.PerceivedFatigue ?? 0 : 0;
            selectedHike = -1;
            selectedMode = null;
            modePrompt.gameObject.SetActive(!checkIn);
            foreach (var button in modeButtons) button.gameObject.SetActive(!checkIn);
            hikeOptions = checkIn ? null : navigation.GetHikeOptions();
            setupPanel.sizeDelta = checkIn ? new Vector2(520, 262) : new Vector2(640, 536);
            setupTitle.gameObject.SetActive(!checkIn);
            foreach (var description in modeDescriptions) description.gameObject.SetActive(!checkIn);
            foreach (var caption in fatigueCaptions) caption.gameObject.SetActive(!checkIn);
            heading.rectTransform.sizeDelta = new Vector2(checkIn ? 472 : 592, 34);
            heading.rectTransform.anchoredPosition = new Vector2(0, checkIn ? 104 : 234);
            heading.fontSize = 13;
            heading.fontStyle = FontStyle.Bold;
            destination.rectTransform.sizeDelta = new Vector2(checkIn ? 472 : 592, 28);
            destination.rectTransform.anchoredPosition = new Vector2(0, checkIn ? 53 : 174);
            destination.fontSize = 14;
            introduction.gameObject.SetActive(!checkIn);

            fatigueQuestion.rectTransform.sizeDelta = new Vector2(checkIn ? 472 : 592, 30);
            fatigueQuestion.rectTransform.anchoredPosition = new Vector2(0, checkIn ? 79 : -38);
            fatigueQuestion.fontSize = checkIn ? 23 : 18;
            heading.text = checkIn ? "FATIGUE CHECK-IN" : "HIKE SETUP";
            scaleLow.gameObject.SetActive(checkIn);
            scaleHigh.gameObject.SetActive(checkIn);
            selectionSummary.gameObject.SetActive(checkIn);
            destination.text = checkIn ? "Walking to · " + navigation.DestinationName :
                hikeOptions.Count > 0 ? "Choose a hike · estimates exclude stops" : "No hikes available from this location";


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
            {
                var rect = (RectTransform)fatigueButtons[i].transform;
                rect.anchoredPosition = new Vector2((i - 2) * 96, checkIn ? -5 : -77);
            }
            ((RectTransform)begin.transform).anchoredPosition = new Vector2(checkIn ? 111 : 0, checkIn ? -101 : -240);
            begin.GetComponent<Image>().color = selected;
            begin.GetComponentInChildren<Text>().text = checkIn ? "Continue hike" : "Begin hike";
            postpone.gameObject.SetActive(checkIn);
            UpdateControls();
        }

        void UpdateControls()
        {
            if (!begin) return;

            if (navigation.Started)
                selectionSummary.text = $"Last confirmed: {navigation.PerceivedFatigue?.ToString() ?? "—"}/5    ·    Selected: {SelectedFatigue}/5";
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
            if (!navigation.ModalOpen || SelectedFatigue == 0) return;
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
            if(DebugEnabled){GUI.Box(new Rect(12,12,370,142),"Developer diagnostics");GUI.Label(new Rect(22,36,350,112),"Information density "+density.AppliedDensity+" · "+navigation.ContextName+"\nOverride "+density.OverrideRemaining(DensityCategory.Trail,Time.unscaledTime).ToString("0.0")+" s"+" · Fatigue "+(navigation.PerceivedFatigue?.ToString()??"Unset")+"\n"+navigation.CurrentContext.TrailContext+" · "+navigation.CurrentContext.PhysicalActivity+"\n"+density.Feedback+"\nRoute "+navigation.RecommendedEdgeId);}
            #endif
        }
        void OnDestroy(){if(root)Destroy(root);if(eventRoot)Destroy(eventRoot);}
    }
}


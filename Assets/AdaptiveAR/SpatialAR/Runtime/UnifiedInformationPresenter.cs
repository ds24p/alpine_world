using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace AdaptiveAR.Spatial
{
    // Finalize presentation after route layout and before either gaze check.
    [DefaultExecutionOrder(75)]public sealed class UnifiedInformationPresenter:MonoBehaviour
    {
        public InformationDensityController density;public DestinationNavigation navigation;public SpatialAnnotationPresenter routes;public Camera viewer;
        public EnvironmentInformationSource[] sources;public WeatherScenarioData weather;
        public bool terrainOcclusion=true;
        [SerializeField, Min(0f)] float arrivalConfirmationSeconds = 6f;
        public float minimumDistance=6,labelTextPixels=15,maximumLabelWidthPixels=220;
        public IReadOnlyList<InformationExposure> Exposures=>exposures;
        public string PresentationContext{get;private set;}
        readonly List<InformationExposure> exposures=new List<InformationExposure>();readonly List<Rect> occupied=new List<Rect>();readonly List<Item> items=new List<Item>();readonly Vector3[] corners=new Vector3[4];
        readonly List<RectTransform> protectedPanels = new List<RectTransform>();
        Text weatherText,walkingText,safetyText,gestureText;RectTransform weatherPanel,walkingPanel,safetyPanel,gesturePanel;float nextExposureLog;string fingerprint;
        public sealed class EnvironmentTarget{public NatureLandmarkData data;public RectTransform panel;public Text hint;public Image background;}
        readonly List<EnvironmentTarget> targets=new List<EnvironmentTarget>();public IReadOnlyList<EnvironmentTarget> EnvironmentTargets=>targets;
        sealed class Item{public NatureLandmarkData data;public RectTransform panel,leader,anchorMarker;public Text text;public InformationExposure exposure;public float relevance;public int placementSlot;public float lastOccluded=float.NegativeInfinity;public float blockedAt=float.NegativeInfinity,reserveUntil;}
        const float SummitOverlapRecovery = .16f;
        const float SummitOverlapReservation = .24f;
        static Sprite summitMarker, nearbyMarker;
        const float OcclusionRevealDelay = .12f;
        const float VisibleRelevanceBonus = 12f; // Equivalent to three degrees in the heading score.
        ARInputRouter input;
        Rect lastStatusBounds;
        void Start(){input=GetComponent<ARInputRouter>();Rebuild();}
        public void Rebuild()
        {
            foreach(var item in items)if(item.panel)Destroy(item.panel.gameObject);items.Clear();targets.Clear();
            if(sources!=null)foreach(var source in sources){if(!source)continue;source.Refresh();foreach(var d in source.Landmarks){var panel=Make(d.name,transform,out var text);panel.pivot=new Vector2(.5f,0);var hint=MinimalARWidgets.Text("Inspect landmark",panel,new Vector2(436,26),new Vector2(0,-93),22,new Color(.5f,.86f,.81f),TextAnchor.MiddleRight);MinimalARWidgets.ApplyAnnotationOverlay(panel);targets.Add(new EnvironmentTarget{data=d,panel=panel,hint=hint,background=panel.GetComponent<Image>()});items.Add(new Item{data=d,panel=panel,text=text});}}
            if(!gesturePanel){gesturePanel=Make("Temple gesture confirmation",viewer.transform,out gestureText);gesturePanel.sizeDelta=new Vector2(460,52);gestureText.rectTransform.sizeDelta=new Vector2(436,46);gestureText.alignment=TextAnchor.MiddleCenter;}
            if(!weatherPanel){weatherPanel=Make("Weather study conditions",viewer.transform,out weatherText);walkingPanel=Make("Walking guidance",viewer.transform,out walkingText);safetyPanel=Make("Scenario warning",viewer.transform,out safetyText);}
        }
        RectTransform Make(string name,Transform parent,out Text text)
        {
            var panel=MinimalARWidgets.Panel(name,parent,new Vector2(460,220),new Color(.025f,.075f,.08f,.10f),out var background);background.raycastTarget=false;
            text=MinimalARWidgets.Text("Information",panel,new Vector2(436,208),Vector2.zero,30,new Color(.96f,.99f,.98f),TextAnchor.UpperLeft);var shadow=text.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(.01f,.025f,.03f,.85f);shadow.effectDistance=new Vector2(1,-1);panel.gameObject.SetActive(false);return panel;
        }
        public string ContextNow()=>!navigation.Started?"PRE_HIKE":navigation.ModalOpen?"CHECK_IN":navigation.OffTrail?"OFF_TRAIL":navigation.Completed?"ARRIVAL":navigation.ComparisonOpen?"ROUTE_COMPARISON":navigation.context.Current!=null?"JUNCTION_DECISION":navigation.CurrentContext.TrailContext==TrailContext.Junction?"JUNCTION_APPROACH":"CALM_WALKING";
        float nextRefresh; int lastLevel; string lastContext; Rect lastViewport;
        void LateUpdate()
        {
            string context = ContextNow();
            bool viewportChanged = lastViewport != viewer.pixelRect;
            lastViewport = viewer.pixelRect;
            Rect statusBounds = StatusBounds();
            bool statusBoundsChanged = statusBounds != lastStatusBounds;
            lastStatusBounds = statusBounds;
            bool walkingVisibilityChanged = walkingPanel &&
                walkingPanel.gameObject.activeSelf != ShouldShowWalkingGuidance(context);
            if (!viewportChanged && !statusBoundsChanged && Time.unscaledTime < nextRefresh && lastLevel == density.AppliedDensity && lastContext == context &&
                !walkingVisibilityChanged && ReprojectVisibleSummits()) return;
            lastLevel = density.AppliedDensity;
            lastContext = context;
            nextRefresh = Time.unscaledTime + .08f;
            RefreshPresentation();
        }

        bool ShouldShowWalkingGuidance(string context)
        {
            if (!navigation.Started || navigation.ModalOpen) return false;
            bool decision = context == "JUNCTION_DECISION" || context == "ROUTE_COMPARISON";
            return !decision || Time.unscaledTime < navigation.NoticeUntil || !navigation.ComparisonOpen &&
                !routes.Labels.Any(label => label.visible && routes.IsEssential(label));
        }

        Rect StatusBounds() => input && input.TryGetStatusPanelBounds(out var bounds) ? bounds : default;

        internal bool OverlapsProtectedPanel(Rect bounds)
        {
            var status = StatusBounds();
            if (status.width > 0 && status.Overlaps(bounds)) return true;
            foreach (var panel in protectedPanels)
                if (panel && panel != walkingPanel && panel.gameObject.activeInHierarchy && routes.ScreenRect(panel).Overlaps(bounds))
                    return true;
            return false;
        }

        void ReserveStatusPanel()
        {
            var bounds = StatusBounds();
            if (bounds.width > 0) occupied.Add(bounds);
        }

        void ReservePanel(RectTransform panel)
        {
            protectedPanels.Add(panel);
            occupied.Add(ScreenRect(panel));
        }

        bool ReprojectVisibleSummits()
        {
            if (!viewer || !items.Any(IsVisibleSummit)) return true;

            occupied.Clear();
            ReserveStatusPanel();
            foreach (var panel in protectedPanels)
                if (panel && panel.gameObject.activeInHierarchy) occupied.Add(ScreenRect(panel));
            foreach (var label in routes.Labels)
                if (label.visible && label.root.activeSelf) occupied.Add(routes.ScreenRect(label.panel));
            foreach (var item in items)
                if (item.data.informationCategory != InformationCategory.Peak && item.panel.gameObject.activeSelf)
                    occupied.Add(ScreenRect(item.panel));

            // Keep the accepted slot and follow the distant anchor before targeting and rendering this frame.
            foreach (var item in items)
            {
                if (!IsVisibleSummit(item)) continue;
                if (!AnchorInView(item.data.position)) return false;
                Vector3 anchor = viewer.WorldToScreenPoint(item.data.position + Vector3.up * 8);
                Rect initial = PrepareEnvironmentProjection(item.panel, anchor, SummitPanelDepth);
                if (PlaceEnvironmentSlot(item, true, anchor, SummitPanelDepth, initial, item.placementSlot, out Rect bounds)
                    != InformationDisposition.Visible) return false;
                occupied.Add(bounds);
            }
            return true;
        }

        static bool IsVisibleSummit(Item item) =>
            item.data.informationCategory == InformationCategory.Peak && item.panel.gameObject.activeSelf;

        public void RefreshPresentation()
        {
            if(!walkingPanel||!viewer)return;exposures.Clear();occupied.Clear();protectedPanels.Clear();RefreshTrailCorridors();PresentationContext=ContextNow();bool setup=!navigation.Started||navigation.ModalOpen;
            ReserveStatusPanel();
            int level = density.AppliedDensity;
            int environmentLevel = density.AppliedDensity;
            int environmentBudget = density.BudgetFor(DensityCategory.Environment);

            foreach (var label in routes.Labels)
            {
                if (!label.root.activeSelf) continue;
                if (label.visible) occupied.Add(routes.ScreenRect(label.panel));
                var hidden = Enum.TryParse(label.suppressionReason, out InformationDisposition parsed) ? parsed : InformationDisposition.OutsideView;
                var fields = new List<string> { "direction", "destinationOrBranch" };
                if (level >= 2) fields.Add("distance");
                if (level >= 3) fields.Add("estimatedMovingTime");
                if (level >= 4) { fields.Add("difficulty"); fields.Add("ascent"); }
                if (level >= 5 && !string.IsNullOrWhiteSpace(label.data.contextDescription)) fields.Add("junctionsAhead");
                var exposure = Add("route:" + label.data.edgeId, InformationCategory.Navigation, true,
                    label.visible ? InformationDisposition.Visible : hidden,
                    label.visible ? "Rendered route label" : label.suppressionReason,
                    label.title.text + "\n" + label.secondary.text, fields.ToArray());
                exposure.densityCategory = DensityCategory.Trail.ToString();
                exposure.exposureRole = routes.IsEssential(label) ? "EssentialNavigation" : "Optional";
                exposure.eligible = label.eligible;
            }

            if (navigation.details.IsOpen)
            {
                Add(navigation.details.EnvironmentId ?? "route-details",
                    navigation.details.EnvironmentId == null ? InformationCategory.Navigation : navigation.details.EnvironmentCategory,
                    true, navigation.details.IsVisible ? InformationDisposition.Visible : InformationDisposition.OutsideView,
                    "On-demand detail or route comparison", navigation.details.DisplayedText, new[] { "details" }).exposureRole = "OnDemand";
                if (navigation.details.IsVisible) ReservePanel(navigation.details.Panel);
            }
            Vector3 direction = navigation.RecommendedWalkingDirection;
            Vector3 branchDirection = Vector3.zero;
            bool decisionAhead = navigation.DistanceToNextJunction <= navigation.junctionApproachEnterMeters &&
                navigation.TryGetJunctionDirection(out branchDirection);
            if (direction.sqrMagnitude <= .0001f && decisionAhead) direction = branchDirection;
            string bearing = direction.sqrMagnitude > .0001f
                ? UnifiedInformationRules.RelativeArrow(viewer.transform, direction) + " " : "";
            string walk = bearing + navigation.DestinationName;
            if (decisionAhead) walk += "\n" + JunctionLabel("At fork") + " " + UnifiedInformationRules.RelativeArrow(viewer.transform, branchDirection) +
                " · " + navigation.DistanceToNextJunction.ToString("F0") + " m";
            if(level>=2&&navigation.HasRemainingMetrics)walk+="\n"+(navigation.RemainingMeters/1000).ToString("F2")+" km remaining";
            if(level>=3&&navigation.HasRemainingMetrics)walk+=" · "+navigation.EstimatedMovingTime(navigation.RemainingMeters);
            if(level>=4&&navigation.HasRemainingMetrics)walk+="\n"+new[]{"Easy","Moderate","Difficult"}[Mathf.Clamp(navigation.RemainingDifficulty,0,2)]+" · +"+navigation.RemainingAscent.ToString("F0")+" m ahead";
            if (level >= 5 && !decisionAhead && navigation.NextJunctionId != null)
                walk += "\n" + JunctionLabel("Next junction") + " in " + navigation.DistanceToNextJunction.ToString("F0") + " m";
            bool completed = navigation.Completed;
            bool confirmArrival = completed && Time.unscaledTime - navigation.ArrivalConfirmedAt < arrivalConfirmationSeconds;
            if (completed) walk = confirmArrival ? "Destination reached!\n" + navigation.DestinationName :
                "Hike complete · " + navigation.DestinationName;
            else if(navigation.OffTrail)walk=navigation.DestinationName+(navigation.TrailState.OnUnvalidatedPath?
                "\nRoute paused · unvalidated path":"\nRoute paused · return to the marked path");
            else if(navigation.RouteUnavailable)walk=navigation.DestinationName+"\nNo route here · return to a connected trail";
            else if(navigation.OffPlannedRoute)walk=navigation.DestinationName+"\nChecking trail connection…";
            else if(!navigation.HasRemainingMetrics)walk=navigation.DestinationName+"\nReturn to a completed trail";
            else if(Time.unscaledTime<navigation.NoticeUntil && navigation.Notice.StartsWith("Route updated"))
                walk=navigation.Notice+"\n"+walk;
            bool showWalk = ShouldShowWalkingGuidance(PresentationContext);
            walkingPanel.gameObject.SetActive(showWalk);
            if (showWalk)
            {
                string content = Hierarchy(walk);
                if (completed)
                    content = confirmArrival
                        ? "<b><size=38>✓  Destination reached!</size></b>\n<size=30>" + navigation.DestinationName + "</size>"
                        : "<size=27><b>✓  Hike complete</b> · " + navigation.DestinationName + "</size>";
                LayoutHudPanel(walkingPanel, walkingText, content, false);
            }
            Add("walking-guidance",InformationCategory.Navigation,true,showWalk?InformationDisposition.Visible:setup?InformationDisposition.Setup:InformationDisposition.Context,"Junction labels take precedence over walking status",walk,new[]{"destination",!completed&&level>=2&&navigation.HasRemainingMetrics?"remainingDistance":"",!completed&&level>=3&&navigation.HasRemainingMetrics?"remainingMovingTime":"",!completed&&level>=4&&navigation.HasRemainingMetrics?"remainingDifficulty":"",!completed&&level>=4&&navigation.HasRemainingMetrics?"remainingAscent":"",level>=5&&navigation.NextJunctionId!=null?"nextJunctionDistance":""}).exposureRole = "EssentialNavigation";if(showWalk)ReservePanel(walkingPanel);
            string weatherValue = WeatherHudText(level, out var weatherFields);
            bool weatherAvailable = WeatherHudText(5, out _).Length > 0;
            bool showWeather = !setup && weatherValue.Length > 0;
            weatherPanel.GetComponent<Image>().color=MinimalARWidgets.WeatherSurface(.76f);
            walkingPanel.GetComponent<Image>().color = completed ? new Color(.035f, .24f, .12f, .94f) : MinimalARWidgets.TrailSurface(.76f);
            weatherPanel.gameObject.SetActive(showWeather);
            if (showWeather) LayoutHudPanel(weatherPanel, weatherText, Hierarchy(weatherValue), true);
            Add("weather:"+(weather?weather.scenarioId:"unconfigured"),InformationCategory.Weather,weatherAvailable,!weatherAvailable?InformationDisposition.MissingMetadata:setup?InformationDisposition.Setup:weatherValue.Length==0?InformationDisposition.MissingMetadata:InformationDisposition.Visible,!weatherAvailable?"No configured study weather":"Simulated conditions and authored outlook",weatherValue,weatherFields);if(showWeather)ReservePanel(weatherPanel);
            var weatherExposure=exposures.Last(e=>e.id.StartsWith("weather:"));weatherExposure.provenance=weather?"Simulated study weather scenario "+weather.scenarioId:"Unconfigured study weather";weatherExposure.availableFields=weather?new[]{weather.temperatureAvailable?"temperatureCelsius":null,weather.conditionAvailable&&!string.IsNullOrWhiteSpace(weather.condition)?"condition":null,weather.windAvailable?"windKilometresPerHour":null,weather.visibilityAvailable?"visibilityKilometres":null,weather.windDirectionAvailable&&!string.IsNullOrWhiteSpace(weather.windDirection)?"windDirection":null,!string.IsNullOrWhiteSpace(weather.additionalInformation)?"additionalInformation":null,weather.upcomingHours?.Length>0?"nextHourTemperature":null,weather.upcomingHours?.Length>1?"secondHourOutlook":null}.Where(f=>f!=null).ToArray():Array.Empty<string>();weatherExposure.unavailableFields=new[]{"temperatureCelsius","condition","windKilometresPerHour","visibilityKilometres","windDirection","additionalInformation"}.Except(weatherExposure.availableFields).ToArray();
            AddMissingWeatherFields();
            var outlook=GetComponent<WeatherOutlookView>();if(outlook){outlook.Refresh();bool visible=outlook.VisibleHours>0;Add("weather-outlook",InformationCategory.Weather,weather&&weather.upcomingHours!=null,visible?InformationDisposition.Visible:InformationDisposition.Context,"Authored simulated study outlook",visible?weather.OutlookText(outlook.VisibleHours):"",visible?new[]{"hour","condition","temperatureCelsius","upcomingHours:"+outlook.VisibleHours}:Array.Empty<string>());if(visible)ReservePanel(outlook.Panel);}
            bool warning=weather&&!string.IsNullOrWhiteSpace(weather.safetyWarning);safetyText.text=warning?weather.safetyWarning:"";safetyPanel.gameObject.SetActive(warning&&!setup);Personal(safetyPanel,new Vector2(.5f,.72f));if(warning)Add("scenario-warning",InformationCategory.Safety,true,setup?InformationDisposition.Setup:InformationDisposition.Visible,"Safety bypasses optional density reduction",safetyText.text,new[]{"safetyWarning"}).exposureRole = "Safety";
            if(warning&&!setup)ReservePanel(safetyPanel);
            if (navigation.TrailState && navigation.TrailState.WarningDisplayed)
            {
                ReservePanel(navigation.TrailState.WarningPanel);
                Add("off-trail-warning", InformationCategory.Safety, true, InformationDisposition.Visible,
                    "Corridor departure", navigation.TrailState.WarningText,
                    navigation.TrailState.ReturnGuidanceAvailable ? new[] { "warning", "returnBearing" } : new[] { "warning" }).exposureRole = "Safety";
            }

            foreach (var item in items)
            {
                Vector3 delta = item.data.position - viewer.transform.position;
                item.relevance = Vector3.Angle(viewer.transform.forward, delta) * 4 + delta.magnitude * .02f - item.data.priority;
                if (item.panel.gameObject.activeSelf || item.reserveUntil > Time.unscaledTime) item.relevance -= VisibleRelevanceBonus;
            }
            items.Sort((a,b) => {
                int compare = a.relevance.CompareTo(b.relevance);
                return compare != 0 ? compare : string.CompareOrdinal(a.data.id,b.data.id);
            });

            int rendered = 0;
            foreach (var item in items)
            {
                var d = item.data;
                bool peak = d.informationCategory == InformationCategory.Peak;
                float distance = Vector3.Distance(viewer.transform.position, d.position);
                var disposition = EnvironmentEligibility(d, peak, distance, setup);
                if (disposition == InformationDisposition.Occluded) item.lastOccluded = Time.unscaledTime;
                if (disposition == InformationDisposition.Visible && Time.unscaledTime - item.lastOccluded < OcclusionRevealDelay)
                    disposition = InformationDisposition.Occluded;
                bool eligible = disposition == InformationDisposition.Visible;
                string reason = disposition.ToString();
                string content = UnifiedInformationRules.LandmarkText(d, environmentLevel, distance, out var fields);
                if (eligible && rendered >= environmentBudget)
                {
                    disposition = InformationDisposition.Capacity;
                    reason = "Combined Environment annotation budget";
                }
                else if (eligible)
                {
                    item.text.text = Hierarchy(content);
                    disposition = PlaceEnvironment(item, peak);
                    if (peak)
                    {
                        float now = Time.unscaledTime;
                        if (disposition == InformationDisposition.Overlap)
                        {
                            item.blockedAt = now;
                            if (item.panel.gameObject.activeSelf) item.reserveUntil = now + SummitOverlapReservation;
                        }
                        else if (disposition == InformationDisposition.Visible && now - item.blockedAt < SummitOverlapRecovery)
                            disposition = InformationDisposition.Overlap;
                        else item.reserveUntil = 0f;
                        // Keep a budget slot briefly while the summit is hidden, so a lower-priority
                        // label doesn't flash in and out when a junction panel momentarily blocks it.
                        if (disposition == InformationDisposition.Overlap && now < item.reserveUntil) rendered++;
                    }
                    reason = disposition == InformationDisposition.Visible ? "Readable environment annotation" :
                        "No readable placement: " + disposition;
                    if (disposition == InformationDisposition.Visible)
                    {
                        occupied.Add(ScreenRect(item.panel));
                        rendered++;
                    }
                }
                item.panel.gameObject.SetActive(disposition == InformationDisposition.Visible);
                if (!eligible || disposition == InformationDisposition.Capacity) item.reserveUntil = 0f;
                if (setup) { item.placementSlot = 0; item.lastOccluded = item.blockedAt = float.NegativeInfinity; }
                var exposure = Add(d.id, d.informationCategory, d.available, disposition, reason, content, fields);
                item.exposure = exposure;
                exposure.densityCategory = DensityCategory.Environment.ToString();
                exposure.exposureRole = "Optional";
                exposure.eligible = eligible;
                exposure.simulated = d.simulated;
                exposure.provenance = d.provenance;
                UnifiedInformationRules.LandmarkText(d, 5, distance, out exposure.availableFields);
            }

            bool showAdjustment = !setup && !navigation.ComparisonOpen && !navigation.details.IsOpen &&
                density.AllowsManualDensity && Time.unscaledTime < density.ParticipantFeedbackUntil;
            gesturePanel.gameObject.SetActive(showAdjustment);
            if (showAdjustment)
            {
                gestureText.text = density.ParticipantFeedback;
                gesturePanel.GetComponent<Image>().color = MinimalARWidgets.WeatherSurface(.92f);
                Personal(gesturePanel, new Vector2(.5f,.18f));
                var status = StatusBounds();
                var feedback = ScreenRect(gesturePanel);
                if (status.Overlaps(feedback))
                {
                    float y = (status.yMax + 8f + feedback.height * .5f - viewer.pixelRect.yMin) / viewer.pixelHeight;
                    Personal(gesturePanel, new Vector2(.5f, y));
                }
            }
            if(Time.unscaledTime>=nextExposureLog&&navigation.log.SessionId!=null){nextExposureLog=Time.unscaledTime+.5f;string next=PresentationContext+"|"+environmentLevel+"|"+level+"|"+string.Join(";",exposures.Select(e=>e.id+":"+e.disposition+":"+string.Join(",",e.fields)));if(next!=fingerprint){fingerprint=next;navigation.log.Record("INFORMATION_PRESENTATION_CHANGED");}}
        }
        void AddMissingWeatherFields(){if(!weather)return;foreach(var field in new[]{Tuple.Create("temperature",weather.temperatureAvailable),Tuple.Create("condition",weather.conditionAvailable&&!string.IsNullOrWhiteSpace(weather.condition)),Tuple.Create("wind",weather.windAvailable),Tuple.Create("visibility",weather.visibilityAvailable)})if(!field.Item2)Add("weather-field:"+field.Item1,InformationCategory.Weather,false,InformationDisposition.MissingMetadata,"Not supplied by study scenario","",Array.Empty<string>());}
        public bool PeakOccluded(Vector3 summit)
        {
            // Test the actual summit surface with a small height/end tolerance, not the floating label.
            // The final 2 m belong to the summit itself; foreground geometry still blocks discovery.
            return routes.TerrainOccludes(summit + Vector3.up * .8f, 2f, Physics.DefaultRaycastLayers);
        }
        InformationDisposition EnvironmentEligibility(NatureLandmarkData data, bool peak, float distance, bool setup)
        {
            if (!data.available || string.IsNullOrWhiteSpace(data.name) && string.IsNullOrWhiteSpace(data.commonName))
                return InformationDisposition.MissingMetadata;
            if (setup) return InformationDisposition.Setup;
            if (!peak && (distance < minimumDistance || distance > data.maximumDistance)) return InformationDisposition.Distance;
            if (!AnchorInView(data.position)) return InformationDisposition.OutsideView;
            return peak ? (PeakOccluded(data.position) ? InformationDisposition.Occluded : InformationDisposition.Visible) :
                terrainOcclusion && routes.TerrainOccludes(data.position + Vector3.up, .5f, Physics.DefaultRaycastLayers) ? InformationDisposition.Occluded : InformationDisposition.Visible;
        }

        bool AnchorInView(Vector3 position)
        {
            Vector3 viewport = viewer.WorldToViewportPoint(position);
            return viewport.z > 0 && viewport.x >= 0 && viewport.x <= 1 && viewport.y >= 0 && viewport.y <= 1;
        }

        const float SummitPanelDepth = 2f;

        static readonly Vector2[] landmarkOffsets = {
            Vector2.zero, Vector2.up, Vector2.left, Vector2.right,
            Vector2.up + Vector2.left, Vector2.up + Vector2.right, Vector2.up * 2
        };

        InformationDisposition PlaceEnvironment(Item item, bool peak)
        {
            RectTransform panel = item.panel;
            Vector3 anchor = viewer.WorldToScreenPoint(item.data.position + Vector3.up * (peak ? 8 : 3));
            float depth = peak ? SummitPanelDepth : anchor.z;
            if (depth <= .1f) return InformationDisposition.OutsideView;
            float bodyHeight = Mathf.Max(0, item.text.cachedTextGeneratorForLayout.GetPreferredHeight(
                item.text.text, item.text.GetGenerationSettings(new Vector2(436, 0))));
            panel.sizeDelta = new Vector2(460, Mathf.Max(62, bodyHeight + 20));
            item.text.rectTransform.sizeDelta = new Vector2(436, panel.sizeDelta.y - 12);
            item.text.rectTransform.anchoredPosition = Vector2.zero;
            Rect initial = PrepareEnvironmentProjection(panel, anchor, depth);
            var rejected = InformationDisposition.Overlap;
            for (int attempt = -1; attempt < landmarkOffsets.Length; attempt++)
            {
                if (attempt == item.placementSlot) continue;
                int slot = attempt < 0 ? item.placementSlot : attempt;
                var result = PlaceEnvironmentSlot(item, peak, anchor, depth, initial, slot, out _);
                if (result == InformationDisposition.Visible) return result;
                if (result == InformationDisposition.Occluded) rejected = result;
            }
            return rejected;
        }

        Rect PrepareEnvironmentProjection(RectTransform panel, Vector3 anchor, float depth)
        {
            panel.SetPositionAndRotation(viewer.ScreenToWorldPoint(new Vector3(anchor.x, anchor.y, depth)), viewer.transform.rotation);
            Size(panel);
            return ScreenRect(panel);
        }

        InformationDisposition PlaceEnvironmentSlot(Item item, bool peak, Vector3 anchor, float depth, Rect initial, int slot, out Rect bounds)
        {
            Vector2 offset = landmarkOffsets[slot];
            float x = Mathf.Clamp(anchor.x + offset.x * (initial.width * .6f + 6), initial.width * .5f + 2, viewer.pixelWidth - initial.width * .5f - 2);
            float y = Mathf.Clamp(anchor.y + offset.y * (initial.height + 5), 2, Mathf.Max(2, viewer.pixelHeight - initial.height - 2));
            var panel = item.panel;
            panel.position = viewer.ScreenToWorldPoint(new Vector3(x, y, depth));
            bounds = ScreenRect(panel);
            if (bounds.xMin < 2 || bounds.xMax > viewer.pixelWidth - 2 ||
                bounds.yMin < 2 || bounds.yMax > viewer.pixelHeight - 2 ||
                routes.OverlapsProjectedSign(bounds) || TrailOverlap(bounds) > 0) return InformationDisposition.Overlap;
            foreach (var reserved in occupied)
                if (reserved.Overlaps(bounds)) return InformationDisposition.Overlap;
            if (terrainOcclusion && routes.PanelOccluded(panel, routes.placement.surfaceMask))
                return InformationDisposition.Occluded;

            UpdateLandmarkAnchor(item, bounds, depth, peak);
            item.placementSlot = slot;
            return InformationDisposition.Visible;
        }

        void UpdateLandmarkAnchor(Item item, Rect bounds, float depth, bool peak)
        {
            var panel = item.panel;
            if (!item.leader)
            {
                item.leader = MinimalARWidgets.Rect("Landmark association", panel, Vector2.one, Vector2.zero);
                item.leader.anchorMin = item.leader.anchorMax = panel.pivot;
                var image = item.leader.gameObject.AddComponent<Image>();
                image.color = new Color(.9f,.9f,.88f,.28f);
                image.raycastTarget = false;
                image.material = MinimalARWidgets.AnnotationOverlay;
                item.leader.SetAsFirstSibling();

                item.anchorMarker = MinimalARWidgets.Rect("Landmark anchor", panel, Vector2.one, Vector2.zero);
                item.anchorMarker.anchorMin = item.anchorMarker.anchorMax = panel.pivot;
                var markerImage = item.anchorMarker.gameObject.AddComponent<Image>();
                markerImage.sprite = GetAnchorSprite(peak);
                markerImage.raycastTarget = false;
                markerImage.material = MinimalARWidgets.AnnotationOverlay;
                item.anchorMarker.SetSiblingIndex(1);
            }

            Vector3 projected = viewer.WorldToScreenPoint(item.data.position);
            Vector2 point = projected;
            Vector2 edge = new Vector2(Mathf.Clamp(point.x, bounds.xMin, bounds.xMax),
                Mathf.Clamp(point.y, bounds.yMin, bounds.yMax));
            Vector2 gap = edge - point;
            bool showMarker = gap.magnitude >= 6f;
            item.anchorMarker.gameObject.SetActive(showMarker);
            item.leader.gameObject.SetActive(showMarker && gap.magnitude > 24f);
            if (!showMarker) return;

            float unitsPerPixel = panel.rect.width / Mathf.Max(1f, bounds.width);
            Vector2 source = panel.InverseTransformPoint(viewer.ScreenToWorldPoint(new Vector3(point.x, point.y, depth)));
            item.anchorMarker.anchoredPosition = source;
            item.anchorMarker.sizeDelta = Vector2.one * (peak ? 8f : 11f) * unitsPerPixel;
            if (!item.leader.gameObject.activeSelf) return;

            Vector2 start = point + gap.normalized * (peak ? 5f : 7f);
            Vector2 startLocal = panel.InverseTransformPoint(viewer.ScreenToWorldPoint(new Vector3(start.x, start.y, depth)));
            Vector2 endLocal = panel.InverseTransformPoint(viewer.ScreenToWorldPoint(new Vector3(edge.x, edge.y, depth)));
            Vector2 line = endLocal - startLocal;
            item.leader.anchoredPosition = (startLocal + endLocal) * .5f;
            item.leader.sizeDelta = new Vector2(line.magnitude, unitsPerPixel);
            item.leader.localRotation = Quaternion.Euler(0,0,Mathf.Atan2(line.y,line.x)*Mathf.Rad2Deg);
        }

        static Sprite GetAnchorSprite(bool peak)
        {
            var cached = peak ? summitMarker : nearbyMarker;
            if (cached) return cached;

            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float radius = new Vector2(x - 15.5f, y - 15.5f).magnitude;
                float shape = peak ? radius : Mathf.Abs(radius - 10f);
                float light = 1f - Mathf.InverseLerp(peak ? 7f : 1.5f, peak ? 9f : 2.8f, shape);
                float alpha = 1f - Mathf.InverseLerp(peak ? 10f : 4f, peak ? 13f : 5.5f, shape);
                var shade = Color.Lerp(new Color(.1f,.1f,.1f), new Color(.94f,.94f,.91f), light);
                shade.a = alpha * .85f;
                texture.SetPixel(x, y, shade);
            }
            texture.Apply();
            cached = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f,.5f));
            cached.hideFlags = HideFlags.HideAndDontSave;
            if (peak) summitMarker = cached;
            else nearbyMarker = cached;
            return cached;
        }

        string WeatherHudText(int level, out string[] fields)
        {
            var rows = new List<string>();
            var shown = new List<string>();
            if (weather)
            {
                string temperature = weather.temperatureAvailable ? weather.temperatureCelsius.ToString("F0") + " °C" : "";
                string condition = weather.conditionAvailable ? weather.condition : "";
                if (!string.IsNullOrWhiteSpace(condition)) shown.Add("condition");
                if (temperature.Length > 0) shown.Add("temperatureCelsius");
                if (shown.Count > 0) rows.Add(string.Join(" · ", new[] { temperature, condition }.Where(s => !string.IsNullOrWhiteSpace(s))));
                var hours = weather.upcomingHours;
                if (level >= 2 && hours != null && hours.Length > 0)
                {
                    var hour = hours[0];
                    rows.Add($"+{hour.hoursAhead} h · {hour.temperatureCelsius:F0} °C");
                    shown.Add("nextHourTemperature");
                }
                if (level >= 3 && weather.windAvailable)
                {
                    string wind = $"Wind {weather.windKilometresPerHour:F0} km/h";
                    shown.Add("windKilometresPerHour");
                    if (weather.windDirectionAvailable && !string.IsNullOrWhiteSpace(weather.windDirection))
                    {
                        wind += " · " + weather.windDirection;
                        shown.Add("windDirection");
                    }
                    rows.Add(wind);
                }
                if (level >= 4 && weather.visibilityAvailable)
                {
                    rows.Add($"Visibility {weather.visibilityKilometres:F0} km");
                    shown.Add("visibilityKilometres");
                }
                if (level >= 5 && hours != null && hours.Length > 1)
                {
                    var hour = hours[1];
                    rows.Add($"+{hour.hoursAhead} h · {hour.temperatureCelsius:F0} °C · {WeatherScenarioData.ConditionName(hour.condition)}");
                    shown.Add("secondHourOutlook");
                }
            }
            fields = shown.ToArray();
            return string.Join("\n", rows);
        }

        void LayoutHudPanel(RectTransform panel, Text text, string content, bool right)
        {
            const float width = 460f;
            const float padding = 12f;
            panel.pivot = new Vector2(right ? 1f : 0f, 1f);
            var textRect = text.rectTransform;
            textRect.anchorMin = textRect.anchorMax = new Vector2(0f, 1f);
            textRect.pivot = new Vector2(0f, 1f);
            textRect.anchoredPosition = new Vector2(padding, -padding);
            float textWidth = width - 2f * padding;
            textRect.sizeDelta = new Vector2(textWidth, 0f);
            text.text = content;
            float textHeight = Mathf.Ceil(text.preferredHeight);
            textRect.sizeDelta = new Vector2(textWidth, textHeight);
            panel.sizeDelta = new Vector2(width, textHeight + 2f * padding);
            Personal(panel, new Vector2(right ? .96f : .04f, .96f));
        }

        string JunctionLabel(string fallback)
        {
            string id = navigation.NextJunctionId;
            if (id != null && navigation.Router.nodes.TryGetValue(id, out var junction) &&
                !string.IsNullOrWhiteSpace(junction.name) && junction.name != "Trail junction" && junction.name != "Trail connection")
                return junction.name;
            return fallback;
        }

        public bool InspectNavigation()
        {
            if (!navigation.Started) return false;
            var rows = new List<string>();
            var direction = navigation.RecommendedWalkingDirection;
            if (navigation.TryGetJunctionDirection(out var branch) &&
                navigation.DistanceToNextJunction <= navigation.junctionApproachEnterMeters)
                rows.Add(JunctionLabel("At fork") + " " + UnifiedInformationRules.RelativeArrow(viewer.transform, branch));
            else if (direction.sqrMagnitude > .0001f)
                rows.Add("Follow trail " + UnifiedInformationRules.RelativeArrow(viewer.transform, direction));
            if (navigation.HasRemainingMetrics && !navigation.Completed)
            {
                rows.Add($"{navigation.RemainingMeters / 1000:F2} km remaining");
                rows.Add(navigation.EstimatedMovingTime(navigation.RemainingMeters));
                rows.Add(new[] { "Easy", "Moderate", "Difficult" }[Mathf.Clamp(navigation.RemainingDifficulty, 0, 2)] +
                    $" · +{navigation.RemainingAscent:F0} m ahead");
                if (navigation.NextJunctionId != null) rows.Add($"{JunctionLabel("Next junction")} in {navigation.DistanceToNextJunction:F0} m");
            }
            else if (navigation.Completed) rows.Add("Arrived");
            else if (navigation.OffTrail) rows.Add(navigation.TrailState.OnUnvalidatedPath ?
                "Route paused · unvalidated path" : "Route paused · return to the marked path");
            else if (navigation.RouteUnavailable) rows.Add("No route here · return to a connected trail");
            else if (navigation.OffPlannedRoute) rows.Add("Checking trail connection…");
            else rows.Add("Return to a completed trail");
            navigation.details.OpenEnvironment("navigation-hud", InformationCategory.Navigation, navigation.DestinationName,
                string.Join("\n", rows), "Validated trail graph and current route");
            return true;
        }

        internal enum HudPanel { None, Navigation, Weather }
        Outline navigationHover, weatherHover;

        internal HudPanel HudPanelAt(Vector2 screenPosition)
        {
            if (!navigation.Completed && ContainsPointer(walkingPanel, screenPosition)) return HudPanel.Navigation;
            if (ContainsPointer(weatherPanel, screenPosition)) return HudPanel.Weather;
            return HudPanel.None;
        }

        bool ContainsPointer(RectTransform panel, Vector2 screenPosition) =>
            panel && panel.gameObject.activeInHierarchy && viewer &&
            RectTransformUtility.RectangleContainsScreenPoint(panel, screenPosition, viewer);

        internal void ShowHudHover(HudPanel target)
        {
            SetHudOutline(walkingPanel, ref navigationHover, target == HudPanel.Navigation);
            SetHudOutline(weatherPanel, ref weatherHover, target == HudPanel.Weather);
        }

        static void SetHudOutline(RectTransform panel, ref Outline outline, bool hovered)
        {
            if (hovered && !outline)
            {
                outline = panel.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(.55f, .9f, .86f, .65f);
                outline.effectDistance = new Vector2(3f, -3f);
                outline.useGraphicAlpha = false;
            }
            if (outline) outline.enabled = hovered;
        }

        // Protect the visible, nearby completed corridors, including branches outside the selected route.
        // Screen rectangles conservatively cover short projected cross-sections; no terrain data is changed.
        public readonly List<Rect> ProjectedTrailCorridors=new List<Rect>();
        public void RefreshTrailCorridors()
        {
            ProjectedTrailCorridors.Clear();if(navigation.Router==null)return;
            foreach(var edge in navigation.Router.edges.Values){if(!edge.usable)continue;
                for(int i=1;i<edge.points.Count;i++){
                    Vector3 a=edge.points[i-1],b=edge.points[i];if(Vector3.Distance(viewer.transform.position,(a+b)*.5f)>100)continue;
                    Vector3 side=Vector3.Cross(Vector3.up,(b-a).normalized)*Mathf.Max(1,edge.walkingWidth*.5f);
                    Vector3[] world={a-side,a+side,b-side,b+side};Vector2 lo=Vector2.one*float.PositiveInfinity,hi=Vector2.one*float.NegativeInfinity;bool valid=true;
                    foreach(var q in world){var p=viewer.WorldToScreenPoint(q+Vector3.up*.12f);if(p.z<.3f){valid=false;break;}lo=Vector2.Min(lo,p);hi=Vector2.Max(hi,p);}
                    if(valid&&hi.x>0&&lo.x<viewer.pixelWidth&&hi.y>0&&lo.y<viewer.pixelHeight)ProjectedTrailCorridors.Add(Rect.MinMaxRect(Mathf.Max(0,lo.x-10),Mathf.Max(0,lo.y-10),Mathf.Min(viewer.pixelWidth,hi.x+10),Mathf.Min(viewer.pixelHeight,hi.y+10)));
                }
            }
        }
        float TrailOverlap(Rect label){float area=0;foreach(var r in ProjectedTrailCorridors)area+=Mathf.Max(0,Mathf.Min(label.xMax,r.xMax)-Mathf.Max(label.xMin,r.xMin))*Mathf.Max(0,Mathf.Min(label.yMax,r.yMax)-Mathf.Max(label.yMin,r.yMin));return area;}
        void Personal(RectTransform panel,Vector2 viewport){float depth=1.5f;panel.position=viewer.ViewportToWorldPoint(new Vector3(viewport.x,viewport.y,depth));panel.rotation=viewer.transform.rotation;Size(panel);}
        void Size(RectTransform panel){float depth=Mathf.Max(.1f,Vector3.Dot(panel.position-viewer.transform.position,viewer.transform.forward));float perPixel=2*depth*Mathf.Tan(viewer.fieldOfView*.5f*Mathf.Deg2Rad)/Mathf.Max(1,viewer.pixelHeight);panel.localScale=Vector3.one*perPixel*labelTextPixels/30;Rect rect=ScreenRect(panel);float max=Mathf.Min(maximumLabelWidthPixels,viewer.pixelWidth*.28f);if(rect.width>max)panel.localScale*=max/rect.width;}
        public Rect ScreenRect(RectTransform panel){panel.GetWorldCorners(corners);Vector2 min=Vector2.one*float.PositiveInfinity,max=Vector2.one*float.NegativeInfinity;for(int i=0;i<4;i++){Vector3 p=viewer.WorldToScreenPoint(corners[i]);min=Vector2.Min(min,p);max=Vector2.Max(max,p);}return Rect.MinMaxRect(min.x,min.y,max.x,max.y);}
        InformationExposure Add(string id,InformationCategory category,bool available,InformationDisposition disposition,string reason,string text,string[] fields){var e=new InformationExposure{id=id,category=category.ToString(),available=available,disposition=disposition.ToString(),reason=reason,text=disposition==InformationDisposition.Visible?text:null,fields=disposition==InformationDisposition.Visible?fields.Where(f=>!string.IsNullOrEmpty(f)).ToArray():Array.Empty<string>(),availableFields=fields.Where(f=>!string.IsNullOrEmpty(f)).ToArray(),unavailableFields=Array.Empty<string>(),simulated=true};exposures.Add(e);return e;}
        public PresentedInformationSnapshot CaptureSnapshot(){var visible=exposures.Where(e=>e.disposition=="Visible").ToArray();return new PresentedInformationSnapshot{selectedDensity=density.AppliedDensity,levels=density.Applied,
            environmentBudget=density.BudgetFor(DensityCategory.Environment),trailBudget=density.BudgetFor(DensityCategory.Trail),
            environmentEligible=exposures.Count(e=>e.densityCategory=="Environment"&&e.eligible),
            environmentRendered=visible.Count(e=>e.densityCategory=="Environment"&&e.exposureRole=="Optional"),
            trailEligible=exposures.Count(e=>e.densityCategory=="Trail"&&e.exposureRole=="Optional"&&e.eligible),
            trailRendered=visible.Count(e=>e.densityCategory=="Trail"&&e.exposureRole=="Optional"),context=PresentationContext,visibleCategories=visible.Select(e=>e.category).Distinct().ToArray(),counts=Enum.GetNames(typeof(InformationCategory)).Select(c=>new CategoryExposureCount{category=c,visible=visible.Count(e=>e.category==c)}).ToArray(),annotations=exposures.ToArray()};}
        public Rect[] ActiveWorldRectangles()=>items.Where(i=>i.panel.gameObject.activeSelf).Select(i=>ScreenRect(i.panel)).ToArray();
        static string Hierarchy(string text){if(string.IsNullOrEmpty(text))return "";int split=text.IndexOf('\n');string head=split<0?text:text.Substring(0,split),body=split<0?"":text.Substring(split+1);return "<b><size=34>"+head+"</size></b>"+(body.Length>0?"\n<size=26>"+body+"</size>":"");}
        public bool InspectLandmark(string id)
        {
            var item = items.Find(i=>i.data.id==id);
            if (item == null || !item.data.available) return false;
            var data = item.data;
            float distance = Vector3.Distance(viewer.transform.position, data.position);
            var lines = UnifiedInformationRules.LandmarkText(data, 5, distance, out var fields).Split('\n').Skip(1).ToList();
            string bearing = UnifiedInformationRules.Bearing(viewer.transform.position, data.position);
            lines.Add(fields.Contains("distance") ? bearing : (distance/1000).ToString("F2") + " km away · " + bearing);
            if (navigation.Router.nodes.ContainsKey(data.id) && navigation.NearestEdgeId != null &&
                navigation.Router.Find(navigation.Router.edges[navigation.NearestEdgeId].from,data.id)!=null)
                lines.Add("Connected by hiking trails");
            string title = string.IsNullOrWhiteSpace(data.commonName) ? data.name : data.commonName;
            navigation.details.OpenEnvironment(data.id, data.informationCategory, title, string.Join("\n", lines),
                data.provenance + "; simulated geographic data; heights relative to simulation origin; bearing uses +Z north; distance is straight-line");
            return true;
        }
        public bool InspectWeather(){if(!weather)return false;string text=UnifiedInformationRules.WeatherText(weather,5,out _)+"\n"+weather.OutlookText();if(string.IsNullOrEmpty(text))return false;navigation.details.OpenEnvironment("weather:"+weather.scenarioId,InformationCategory.Weather,"Weather",text,"Simulated study conditions: "+weather.scenarioId);return true;}
        public Vector3? VisibleLandmarkPanelPosition(InformationCategory category){var item=items.FirstOrDefault(i=>i.panel.gameObject.activeSelf&&i.data.informationCategory==category);return item==null?(Vector3?)null:item.panel.position+item.panel.up*item.panel.rect.height*item.panel.localScale.x*.5f;}
    }
}





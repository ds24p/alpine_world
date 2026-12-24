using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace AdaptiveAR.Spatial
{
    [DefaultExecutionOrder(220)]public sealed class UnifiedInformationPresenter:MonoBehaviour
    {
        public InformationDensityController density;public DestinationNavigation navigation;public SpatialAnnotationPresenter routes;public Camera viewer;
        public EnvironmentInformationSource[] sources;public WeatherScenarioData weather;
        public bool terrainOcclusion=true;public int maximumWorldAnnotations=7,maximumPeakAnnotations=6,maximumNatureAnnotations=4;
        public float approachSuppressionDistance=45,minimumDistance=6,labelTextPixels=15,maximumLabelWidthPixels=220;
        public IReadOnlyList<InformationExposure> Exposures=>exposures;
        public string PresentationContext{get;private set;}
        int essentialRectangles;readonly List<InformationExposure> exposures=new List<InformationExposure>();readonly List<Rect> occupied=new List<Rect>();readonly List<Item> items=new List<Item>();readonly Vector3[] corners=new Vector3[4];readonly RaycastHit[] hits=new RaycastHit[16];
        Text weatherText,walkingText,safetyText,gestureText;RectTransform weatherPanel,walkingPanel,safetyPanel,gesturePanel;float nextExposureLog;string fingerprint;
        public sealed class EnvironmentTarget{public NatureLandmarkData data;public RectTransform panel;public Text hint;public Image background;}
        readonly List<EnvironmentTarget> targets=new List<EnvironmentTarget>();public IReadOnlyList<EnvironmentTarget> EnvironmentTargets=>targets;
        sealed class Item{public NatureLandmarkData data;public RectTransform panel,leader;public Text text;public InformationExposure exposure;public float relevance;}
        void Start(){Rebuild();}
        public void Rebuild()
        {
            foreach(var item in items)if(item.panel)Destroy(item.panel.gameObject);items.Clear();targets.Clear();
            if(sources!=null)foreach(var source in sources){if(!source)continue;source.Refresh();foreach(var d in source.Landmarks){var panel=Make(d.name,transform,out var text);panel.pivot=new Vector2(.5f,0);var hint=MinimalARWidgets.Text("Inspect landmark",panel,new Vector2(436,26),new Vector2(0,-93),22,new Color(.5f,.86f,.81f),TextAnchor.MiddleRight);targets.Add(new EnvironmentTarget{data=d,panel=panel,hint=hint,background=panel.GetComponent<Image>()});items.Add(new Item{data=d,panel=panel,text=text});}}
            if(!gesturePanel){gesturePanel=Make("Temple gesture confirmation",viewer.transform,out gestureText);gesturePanel.sizeDelta=new Vector2(460,52);gestureText.rectTransform.sizeDelta=new Vector2(436,46);gestureText.alignment=TextAnchor.MiddleCenter;}
            if(!weatherPanel){weatherPanel=Make("Weather study conditions",viewer.transform,out weatherText);walkingPanel=Make("Walking guidance",viewer.transform,out walkingText);safetyPanel=Make("Scenario warning",viewer.transform,out safetyText);}
        }
        RectTransform Make(string name,Transform parent,out Text text)
        {
            var panel=MinimalARWidgets.Panel(name,parent,new Vector2(460,220),new Color(.025f,.075f,.08f,.10f),out var background);background.raycastTarget=false;
            text=MinimalARWidgets.Text("Information",panel,new Vector2(436,208),Vector2.zero,30,new Color(.96f,.99f,.98f),TextAnchor.UpperLeft);var shadow=text.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(.01f,.025f,.03f,.85f);shadow.effectDistance=new Vector2(1,-1);panel.gameObject.SetActive(false);return panel;
        }
        public string ContextNow()=>!navigation.Started?"PRE_HIKE":navigation.ModalOpen?"CHECK_IN":navigation.OffTrail?"OFF_TRAIL":navigation.Completed?"ARRIVAL":navigation.ComparisonOpen?"ROUTE_COMPARISON":navigation.context.Current!=null?"JUNCTION_DECISION":navigation.DistanceToNextJunction<=approachSuppressionDistance?"JUNCTION_APPROACH":"CALM_WALKING";
        float nextRefresh;int lastLevel=-1;string lastContext;
        void LateUpdate(){string context=ContextNow();if(Time.unscaledTime>=nextRefresh||lastLevel!=density.Level||lastContext!=context){lastLevel=density.Level;lastContext=context;nextRefresh=Time.unscaledTime+.08f;RefreshPresentation();}}
        public void RefreshPresentation()
        {
            if(!walkingPanel||!viewer)return;exposures.Clear();occupied.Clear();RefreshTrailCorridors();PresentationContext=ContextNow();bool setup=!navigation.Started||navigation.ModalOpen;bool decision=PresentationContext=="JUNCTION_DECISION"||PresentationContext=="ROUTE_COMPARISON";bool approach=PresentationContext=="JUNCTION_APPROACH";int level=density.Level;
            foreach(var label in routes.Labels)if(label.root.activeSelf){if(label.visible)occupied.Add(routes.ScreenRect(label.panel));InformationDisposition hidden=Enum.TryParse(label.suppressionReason,out InformationDisposition parsed)?parsed:InformationDisposition.OutsideView;Add("route:"+label.data.edgeId,InformationCategory.Navigation,true,label.visible?InformationDisposition.Visible:hidden,label.visible?"Rendered route label":label.suppressionReason,label.title.text+"\n"+label.secondary.text,new[]{"direction",level>=2?"name":"essentialCue",level>=3?"routeMetrics":""});}
            if(navigation.details.IsOpen)Add(navigation.details.EnvironmentId??"route-details",navigation.details.EnvironmentId==null?InformationCategory.Navigation:navigation.details.EnvironmentCategory,true,navigation.details.IsVisible?InformationDisposition.Visible:InformationDisposition.OutsideView,"World-stable route card",navigation.details.DisplayedText,new[]{"routeDetails"});
            string walk=UnifiedInformationRules.RelativeArrow(viewer.transform,navigation.RecommendedWalkingDirection)+" "+navigation.DestinationName;
            if(level>=2&&navigation.HasRemainingMetrics)walk+="\n"+(navigation.RemainingMeters/1000).ToString("F2")+" km remaining";
            if(level>=3&&navigation.HasRemainingMetrics)walk+=" · "+navigation.RemainingWalkingMinutes+" min";
            if(level>=4&&navigation.HasRemainingMetrics)walk+="\n"+new[]{"Easy","Moderate","Difficult"}[Mathf.Clamp(navigation.RemainingDifficulty,0,2)]+" · +"+navigation.RemainingAscent.ToString("F0")+" m ahead";
            if(level>=5&&navigation.NextJunctionId!=null)walk+="\nNext junction in "+navigation.DistanceToNextJunction.ToString("F0")+" m";
            if(navigation.Completed)walk="Arrived · "+navigation.DestinationName;
            else if(navigation.OffTrail)walk=navigation.DestinationName+"\nRoute paused · return to the marked path";
            else if(navigation.OffPlannedRoute)walk=navigation.DestinationName+"\nDifferent trail · choose a route at the next junction";
            walkingText.text=Hierarchy(walk);bool showWalk=!setup&&!decision;walkingPanel.gameObject.SetActive(showWalk);Personal(walkingPanel,new Vector2(.19f,.86f));
            Add("walking-guidance",InformationCategory.Navigation,true,showWalk?InformationDisposition.Visible:setup?InformationDisposition.Setup:InformationDisposition.Context,"Junction labels take precedence over walking status",walk,new[]{"destination",level>=2&&navigation.HasRemainingMetrics?"remainingDistance":"",level>=3&&navigation.HasRemainingMetrics?"remainingWalkingMinutes":"",level>=4&&navigation.HasRemainingMetrics?"remainingDifficulty":"",level>=4&&navigation.HasRemainingMetrics?"remainingAscent":"",level>=5&&navigation.NextJunctionId!=null?"nextJunctionDistance":""});if(showWalk)occupied.Add(ScreenRect(walkingPanel));
            string weatherValue=UnifiedInformationRules.WeatherText(weather,level,out var weatherFields);weatherText.text=Hierarchy(weatherValue)+(weatherValue.Length>0?"\n<size=22>H · Weather details</size>":"");bool weatherAvailable=weather&&(weather.temperatureAvailable||weather.conditionAvailable||weather.windAvailable||weather.visibilityAvailable);bool showWeather=!setup&&!decision&&!approach&&weatherValue.Length>0;
            weatherPanel.gameObject.SetActive(showWeather);Personal(weatherPanel,new Vector2(.81f,.86f));
            Add("weather:"+(weather?weather.scenarioId:"unconfigured"),InformationCategory.Weather,weatherAvailable,!weatherAvailable?InformationDisposition.MissingMetadata:setup?InformationDisposition.Setup:level==1?InformationDisposition.Density:decision||approach?InformationDisposition.Context:weatherValue.Length==0?InformationDisposition.MissingMetadata:InformationDisposition.Visible,!weatherAvailable?"No configured study weather":decision||approach?"Navigation priority":"Shared density field rules",weatherValue,weatherFields);if(showWeather)occupied.Add(ScreenRect(weatherPanel));
            var weatherExposure=exposures.Last(e=>e.id.StartsWith("weather:"));weatherExposure.provenance=weather?"Simulated study weather scenario "+weather.scenarioId:"Unconfigured study weather";weatherExposure.availableFields=weather?new[]{weather.temperatureAvailable?"temperatureCelsius":null,weather.conditionAvailable&&!string.IsNullOrWhiteSpace(weather.condition)?"condition":null,weather.windAvailable?"windKilometresPerHour":null,weather.visibilityAvailable?"visibilityKilometres":null,weather.windDirectionAvailable&&!string.IsNullOrWhiteSpace(weather.windDirection)?"windDirection":null,!string.IsNullOrWhiteSpace(weather.additionalInformation)?"additionalInformation":null}.Where(f=>f!=null).ToArray():Array.Empty<string>();weatherExposure.unavailableFields=new[]{"temperatureCelsius","condition","windKilometresPerHour","visibilityKilometres","windDirection","additionalInformation"}.Except(weatherExposure.availableFields).ToArray();
            AddMissingWeatherFields(level);
            var outlook=GetComponent<WeatherOutlookView>();if(outlook){outlook.Refresh();bool visible=outlook.VisibleHours>0;Add("weather-outlook",InformationCategory.Weather,weather&&weather.upcomingHours!=null,visible?InformationDisposition.Visible:InformationDisposition.Density,"Authored simulated study outlook",visible?weather.OutlookText(outlook.VisibleHours):"",visible?new[]{"hour","condition","temperatureCelsius","upcomingHours:"+outlook.VisibleHours}:Array.Empty<string>());if(visible)occupied.Add(ScreenRect(outlook.Panel));}
            bool warning=weather&&!string.IsNullOrWhiteSpace(weather.safetyWarning);safetyText.text=warning?weather.safetyWarning:"";safetyPanel.gameObject.SetActive(warning&&!setup);Personal(safetyPanel,new Vector2(.5f,.72f));if(warning)Add("scenario-warning",InformationCategory.Safety,true,setup?InformationDisposition.Setup:InformationDisposition.Visible,"Safety bypasses optional density reduction",safetyText.text,new[]{"safetyWarning"});
            if(warning&&!setup)occupied.Add(ScreenRect(safetyPanel));
            if(navigation.TrailState&&navigation.TrailState.WarningDisplayed)occupied.Add(ScreenRect(navigation.TrailState.WarningPanel));essentialRectangles=occupied.Count;foreach(var item in items){item.panel.gameObject.SetActive(false);item.relevance=Vector3.Angle(viewer.transform.forward,item.data.position-viewer.transform.position)*4+Vector3.Distance(viewer.transform.position,item.data.position)*.02f-item.data.priority;}
            // Stable ID ordering for peaks prevents relevance-order swapping during free look.
            items.Sort((a,b)=>{bool ap=a.data.informationCategory==InformationCategory.Peak,bp=b.data.informationCategory==InformationCategory.Peak;if(ap!=bp)return ap?-1:1;if(ap)return string.CompareOrdinal(a.data.id,b.data.id);int compare=a.relevance.CompareTo(b.relevance);return compare!=0?compare:string.CompareOrdinal(a.data.id,b.data.id);});int total=0,nature=0;
            foreach(var item in items)
            {
                var d=item.data;bool peak=d.informationCategory==InformationCategory.Peak;float distance=Vector3.Distance(viewer.transform.position,d.position);InformationDisposition disposition=InformationDisposition.Visible;string reason="Relevant visible procedural feature";
                if(!d.available||string.IsNullOrWhiteSpace(d.name)){disposition=InformationDisposition.MissingMetadata;reason="Missing name or feature metadata";}
                else if(setup){disposition=InformationDisposition.Setup;reason="Questionnaire owns attention";}
                else if(level==1||peak&&level<3){disposition=InformationDisposition.Density;reason=peak?"Ambient peaks begin at Level 3":"Optional information hidden at Level 1";}
                else if(decision||approach||navigation.details.IsOpen){disposition=InformationDisposition.Context;reason="Navigation decision/detail priority";}
                else if(!peak&&(distance<minimumDistance||distance>d.maximumDistance)){disposition=InformationDisposition.Distance;reason="Outside relevance distance";}
                else{Vector3 vp=viewer.WorldToViewportPoint(d.position);float margin=peak?0:.025f;if(vp.z<=0||vp.x<margin||vp.x>1-margin||vp.y<(peak?0:.03f)||vp.y>(peak?1:.94f)){disposition=InformationDisposition.OutsideView;reason="Feature outside camera view";}else if(peak?PeakOccluded(d.position):terrainOcclusion&&Occluded(d.position)){disposition=InformationDisposition.Occluded;reason=peak?"Summit hidden by intervening terrain/geometry":"Feature hidden by terrain";}}
                int limit=Mathf.Min(maximumNatureAnnotations,UnifiedInformationRules.NatureLimit(level));
                if(!peak&&disposition==InformationDisposition.Visible&&(total>=maximumWorldAnnotations||nature>=limit||level==2&&total>=1)){disposition=InformationDisposition.Capacity;reason="Category/shared simultaneous annotation budget";}
                string text=UnifiedInformationRules.LandmarkText(d,level,distance,out var fields);item.text.text=Hierarchy(text);
                if(disposition==InformationDisposition.Visible)
                {
                    item.panel.position=d.position+Vector3.up*(peak?8:3);item.panel.rotation=Quaternion.LookRotation((item.panel.position-viewer.transform.position).normalized,Vector3.up);Size(item.panel);
                    if(peak){bool condensed=LayoutPeak(item);if(condensed){text=d.name;fields=new[]{"name"};}occupied.Add(ScreenRect(item.panel));item.panel.gameObject.SetActive(true);reason=condensed?"Crowded view: condensed name; E retains complete summit details":"Geometrically visible summit; no peak count/distance cap";}
                    else{Rect rect=ScreenRect(item.panel);if(rect.xMin<2||rect.xMax>viewer.pixelWidth-2||rect.yMin<2||rect.yMax>viewer.pixelHeight-2||occupied.Any(r=>r.Overlaps(rect))){disposition=InformationDisposition.Overlap;reason="Screen bounds or higher-priority annotation overlap";}
                    else{occupied.Add(rect);item.panel.gameObject.SetActive(true);total++;nature++;}}
                }
                item.exposure=Add(d.id,d.informationCategory,d.available,disposition,reason,text,fields);item.exposure.simulated=d.simulated;item.exposure.provenance=d.provenance;
                item.exposure.availableFields=new[]{!string.IsNullOrWhiteSpace(d.name)?"name":null,!string.IsNullOrWhiteSpace(d.region)?"region":null,"distance",d.hasElevation?"relativeSimulationElevation":null,!peak&&!string.IsNullOrWhiteSpace(d.category)?"category":null,!peak&&!string.IsNullOrWhiteSpace(d.briefDescription)?"briefDescription":null,!peak&&!string.IsNullOrWhiteSpace(d.description)?"description":null}.Where(f=>f!=null).ToArray();item.exposure.unavailableFields=(peak?new[]{"name","relativeSimulationElevation"}:new[]{"name","category","briefDescription","description"}).Except(item.exposure.availableFields).ToArray();
            }
            gestureText.text=density.ParticipantFeedback;gesturePanel.gameObject.SetActive(!setup&&Time.unscaledTime<density.ParticipantFeedbackUntil);Personal(gesturePanel,new Vector2(.5f,.18f));
            if(Time.unscaledTime>=nextExposureLog&&navigation.log.SessionId!=null){nextExposureLog=Time.unscaledTime+.5f;string next=PresentationContext+"|"+level+"|"+string.Join(";",exposures.Select(e=>e.id+":"+e.disposition+":"+string.Join(",",e.fields)));if(next!=fingerprint){fingerprint=next;navigation.log.Record("INFORMATION_PRESENTATION_CHANGED");}}
        }
        void AddMissingWeatherFields(int level){if(!weather)return;foreach(var field in new[]{Tuple.Create("temperature",weather.temperatureAvailable),Tuple.Create("condition",weather.conditionAvailable&&!string.IsNullOrWhiteSpace(weather.condition)),Tuple.Create("wind",weather.windAvailable),Tuple.Create("visibility",weather.visibilityAvailable)})if(!field.Item2)Add("weather-field:"+field.Item1,InformationCategory.Weather,false,InformationDisposition.MissingMetadata,"Not supplied by study scenario","",Array.Empty<string>());}
        bool Occluded(Vector3 p){Vector3 delta=p+Vector3.up-viewer.transform.position;int count=Physics.RaycastNonAlloc(viewer.transform.position,delta.normalized,hits,delta.magnitude-.5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);for(int i=0;i<count;i++)if(hits[i].collider is TerrainCollider)return true;return false;}
        public bool PeakOccluded(Vector3 summit)
        {
            // Test the actual summit surface with a small height/end tolerance, not the floating label.
            // The final 2 m belong to the summit itself; foreground geometry still blocks discovery.
            Vector3 delta=summit+Vector3.up*.8f-viewer.transform.position;
            return Physics.Raycast(viewer.transform.position,delta.normalized,Mathf.Max(0,delta.magnitude-2),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }
        bool LayoutPeak(Item item,bool condensed=false)
        {
            // Optical AR labels live on a near annotation plane, projected from the real world anchor.
            // Eligibility raycasts, rather than a displaced panel's depth, determine summit occlusion.
            var panel=item.panel;Vector3 projected=viewer.WorldToScreenPoint(panel.position);panel.position=viewer.ScreenToWorldPoint(new Vector3(projected.x,projected.y,2));panel.rotation=viewer.transform.rotation;panel.sizeDelta=new Vector2(460,condensed||density.Level==3?78:190);item.text.rectTransform.sizeDelta=new Vector2(436,panel.sizeDelta.y-12);if(condensed)item.text.text=Hierarchy(item.data.name);var target=targets.Find(t=>t.panel==panel);target.hint.rectTransform.anchoredPosition=new Vector2(0,-panel.sizeDelta.y*.5f+12);
            Size(panel);Rect initial=ScreenRect(panel);Vector3 anchor=viewer.WorldToScreenPoint(item.data.position);float width=initial.width,height=initial.height;float depth=Vector3.Dot(panel.position-viewer.transform.position,viewer.transform.forward);
            Vector2 desired=new Vector2(Mathf.Clamp(anchor.x,2+width*.5f,viewer.pixelWidth-2-width*.5f),Mathf.Clamp(anchor.y+12,2,viewer.pixelHeight-height-2));Vector2 best=desired;float bestCost=float.PositiveInfinity;
            // Search only above and near the actual summit. Never scatter cards onto a distant screen grid.
            // Crowding uses a named compact badge plus the existing E detail interaction, never a peak cap.
            desired.y=Mathf.Clamp(anchor.y+18,2,viewer.pixelHeight-height-2);
            var candidates=new List<Vector2>{desired};for(int row=0;row<5;row++)foreach(int col in new[]{0,-1,1,-2,2})candidates.Add(new Vector2(Mathf.Clamp(desired.x+col*width*.55f,width*.5f+2,viewer.pixelWidth-width*.5f-2),Mathf.Clamp(desired.y+row*(height+7),2,viewer.pixelHeight-height-2)));
            foreach(Vector2 p in candidates){var rect=new Rect(p.x-width*.5f,p.y,width,height);float overlap=0;foreach(var r in occupied){float x=Mathf.Max(0,Mathf.Min(rect.xMax,r.xMax)-Mathf.Max(rect.xMin,r.xMin));float y=Mathf.Max(0,Mathf.Min(rect.yMax,r.yMax)-Mathf.Max(rect.yMin,r.yMin));overlap+=x*y;}float trail=TrailOverlap(rect);float essential=0;for(int n=0;n<essentialRectangles;n++){var r=occupied[n];essential+=Mathf.Max(0,Mathf.Min(rect.xMax,r.xMax)-Mathf.Max(rect.xMin,r.xMin))*Mathf.Max(0,Mathf.Min(rect.yMax,r.yMax)-Mathf.Max(rect.yMin,r.yMin));}float cost=essential*1e12f+trail*1e9f+overlap*1e6f+(p-desired).sqrMagnitude;if(cost<bestCost){bestCost=cost;best=p;}}
            var chosen=new Rect(best.x-width*.5f,best.y,width,height);if(!condensed&&density.Level>3&&(TrailOverlap(chosen)>0||occupied.Any(r=>r.Overlaps(chosen))))return LayoutPeak(item,true);
            panel.position=viewer.ScreenToWorldPoint(new Vector3(best.x,best.y,depth));
            target.background.color=new Color(.025f,.075f,.08f,.66f);
            target.hint.text=condensed&&density.Level>3?"E · Full summit details":"E · Summit details";
            if(!item.leader){item.leader=MinimalARWidgets.Rect("Summit association",panel,Vector2.one,Vector2.zero);item.leader.anchorMin=item.leader.anchorMax=panel.pivot;var image=item.leader.gameObject.AddComponent<Image>();image.color=new Color(.65f,.92f,.86f,.55f);image.raycastTarget=false;item.leader.SetAsFirstSibling();}
            Vector3 source=panel.InverseTransformPoint(viewer.ScreenToWorldPoint(new Vector3(anchor.x,anchor.y,depth)));Vector2 end=new Vector2(0,0),start=new Vector2(source.x,source.y),line=end-start;item.leader.anchoredPosition=(start+end)*.5f;item.leader.sizeDelta=new Vector2(line.magnitude,2);item.leader.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(line.y,line.x)*Mathf.Rad2Deg);item.leader.gameObject.SetActive(line.magnitude>8);return condensed;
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
        public PresentedInformationSnapshot CaptureSnapshot(){var visible=exposures.Where(e=>e.disposition=="Visible").ToArray();return new PresentedInformationSnapshot{selectedDensity=density.Level,context=PresentationContext,visibleCategories=visible.Select(e=>e.category).Distinct().ToArray(),counts=Enum.GetNames(typeof(InformationCategory)).Select(c=>new CategoryExposureCount{category=c,visible=visible.Count(e=>e.category==c)}).ToArray(),annotations=exposures.ToArray()};}
        public Rect[] ActiveWorldRectangles()=>items.Where(i=>i.panel.gameObject.activeSelf).Select(i=>ScreenRect(i.panel)).ToArray();
        static string Hierarchy(string text){if(string.IsNullOrEmpty(text))return "";int split=text.IndexOf('\n');string head=split<0?text:text.Substring(0,split),body=split<0?"":text.Substring(split+1);return "<b><size=34>"+head+"</size></b>"+(body.Length>0?"\n<size=26>"+body+"</size>":"");}
        public bool InspectLandmark(string id)
        {
            var item=items.Find(i=>i.data.id==id);if(item==null||!item.data.available)return false;var d=item.data;float distance=Vector3.Distance(viewer.transform.position,d.position);var lines=new List<string>();
            if(!string.IsNullOrWhiteSpace(d.category))lines.Add(d.category);
            if(d.hasElevation)lines.Add((d.informationCategory==InformationCategory.Peak?"Summit height: ":"Height: ")+d.relativeElevation.ToString("F0")+" m");
            lines.Add((distance/1000).ToString("F2")+" km away · "+UnifiedInformationRules.Bearing(viewer.transform.position,d.position));
            if(!string.IsNullOrWhiteSpace(d.region))lines.Add(d.region);
            string description=!string.IsNullOrWhiteSpace(d.description)?d.description:d.briefDescription;if(!string.IsNullOrWhiteSpace(description))lines.Add(description);
            if(navigation.Router.nodes.ContainsKey(d.id)&&navigation.NearestEdgeId!=null&&navigation.Router.Find(navigation.Router.edges[navigation.NearestEdgeId].from,d.id)!=null)lines.Add("Connected by hiking trails");
            navigation.details.OpenEnvironment(d.id,d.informationCategory,d.name,string.Join("\n",lines),d.provenance+"; simulated geographic data; heights relative to simulation origin; bearing uses +Z north; distance is straight-line");return true;
        }
        public bool InspectWeather(){if(!weather)return false;string text=UnifiedInformationRules.WeatherText(weather,5,out _)+"\n"+weather.OutlookText();if(string.IsNullOrEmpty(text))return false;navigation.details.OpenEnvironment("weather:"+weather.scenarioId,InformationCategory.Weather,"Weather",text,"Simulated study conditions: "+weather.scenarioId);return true;}
        public Vector3? VisibleLandmarkPanelPosition(InformationCategory category){var item=items.FirstOrDefault(i=>i.panel.gameObject.activeSelf&&i.data.informationCategory==category);return item==null?(Vector3?)null:item.panel.position+item.panel.up*item.panel.rect.height*item.panel.localScale.x*.5f;}
    }
}





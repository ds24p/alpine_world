using System;
using System.Collections.Generic;
using System.Linq;
using AdaptiveAR.Exploration;
using UnityEngine;
using UnityEngine.InputSystem;
namespace AdaptiveAR.Spatial
{
    public enum TrailContext { NonJunction, Junction }

    public readonly struct AdaptiveContextSnapshot : IEquatable<AdaptiveContextSnapshot>
    {
        public TrailContext TrailContext { get; }
        public PhysicalActivity PhysicalActivity { get; }
        public int? PerceivedFatigue { get; }

        public AdaptiveContextSnapshot(TrailContext trailContext, PhysicalActivity physicalActivity, int? perceivedFatigue)
        {
            TrailContext = trailContext;
            PhysicalActivity = physicalActivity;
            PerceivedFatigue = perceivedFatigue;
        }

        public bool Equals(AdaptiveContextSnapshot other) => TrailContext == other.TrailContext &&
            PhysicalActivity == other.PhysicalActivity && PerceivedFatigue == other.PerceivedFatigue;
        public override bool Equals(object obj) => obj is AdaptiveContextSnapshot other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(TrailContext, PhysicalActivity, PerceivedFatigue);
    }

    [DefaultExecutionOrder(20)]public sealed class DestinationNavigation:MonoBehaviour
    {
        public HikingRoutingSource source;public JunctionContextDetector context;public HikingFirstPersonController motor;public RouteDetailCard details;public HikingResearchLog log;
        public string scenarioId="woodland-hut-01",destinationId="hut-d";
        public float projectionInterval=.35f,routeLateralTolerance=6,arrivalRadius=8,checkInRadius=9,checkInCooldownSeconds=90,junctionExclusionMeters=50;
        public Vector3 checkInPosition;public bool checkInEnabled=true;
        public bool routeAssistanceEnabled=true;public float minimumAlternativeSavingMeters=25;public int maximumCheckInPrompts=2;
        public bool Started{get;private set;}public bool Completed{get;private set;}public bool ModalOpen{get;private set;}public bool ComparisonOpen{get;private set;}
        public int? PerceivedFatigue{get;private set;}public HikingRoute PlannedRoute{get;private set;}public HikingRoute ShorterAlternative{get;private set;}
        HikingRouter router;public HikingRouter Router{get{if(router==null&&source)router=new HikingRouter(source);return router;}private set{router=value;}}public string DestinationName=>Router!=null&&Router.nodes.TryGetValue(destinationId,out var n)?n.name:"Destination unavailable";
        public string NearestEdgeId{get;private set;}public float RemainingMeters{get;private set;}public float DistanceToNextJunction{get;private set;}=float.PositiveInfinity;
        public string NextJunctionId{get;private set;}public string RecommendedEdgeId{get;private set;}public string ContextName=>!Started?"PRE_HIKE":OffTrail?"OFF_TRAIL":Completed?"DESTINATION_REACHED":ComparisonOpen?"ROUTE_COMPARISON":context.Current!=null?"ROUTE_DECISION":CurrentContext.TrailContext==TrailContext.Junction?"JUNCTION_APPROACH":"CALM_TRAIL";
        public string Notice{get;private set;}public float NoticeUntil{get;private set;}
        public bool OffPlannedRoute=>lastDeviation!=null;
        public OffTrailMonitor TrailState=>GetComponent<OffTrailMonitor>();
        public bool OffTrail=>TrailState&&TrailState.IsOffTrail;
        public float RemainingAscent{get;private set;}public int RemainingDifficulty{get;private set;}public bool HasRemainingMetrics=>Started&&!OffTrail&&!OffPlannedRoute&&PlannedRoute!=null;
        public int RemainingWalkingMinutes=>Mathf.CeilToInt(60*(RemainingMeters/5000f+RemainingAscent/600f));public Vector3 RecommendedWalkingDirection{get;private set;}
        public static float PartialAscent(HikingRouteEdge edge,float arc,bool forward)
        {float gain=0,run=0;for(int i=1;i<edge.points.Count;i++){float length=Vector3.Distance(edge.points[i-1],edge.points[i]);float fraction=length<.0001f?0:forward?Mathf.Clamp01((run+length-arc)/length):Mathf.Clamp01((arc-run)/length);gain+=Mathf.Max(0,(edge.points[i].y-edge.points[i-1].y)*(forward?1:-1))*fraction;run+=length;}return gain;}
        public event Action RouteChanged;
        [Min(0f)] public float junctionApproachEnterMeters = 35f;
        [Min(0f)] public float junctionApproachExitMeters = 45f;
        public AdaptiveContextSnapshot CurrentContext => new AdaptiveContextSnapshot(trailContext, motor.Activity, PerceivedFatigue);
        public string LastTrailContextTransition { get; private set; } = "Non-junction (initial)";
        public float LastTrailContextTransitionTime { get; private set; }
        TrailContext trailContext;
        bool approachingJunction;

        public string CheckInState{get;private set;}="Waiting";
        float nextProjection,nextCheckIn;string lastNearest,lastChoice,lastDeviation;bool wasCardOpen;int checkInPrompts;
        readonly HashSet<string> challenged=new HashSet<string>();
        static readonly (string label, string destination)[] hikeChoices =
        {
            ("Short", "hut-d"), ("Medium", "lake-f"), ("Long", "summit-e")
        };
        public readonly struct HikeOption
        {
            public readonly string Label, DestinationId, DestinationName;
            public readonly float Distance;
            public readonly string MovingTime;

            public HikeOption(string label, HikingRouteNode destination, float distance, string movingTime)
            {
                Label = label;
                DestinationId = destination.id;
                DestinationName = destination.name;
                Distance = distance;
                MovingTime = movingTime;
            }
        }

        string defaultScenarioId, defaultDestinationId;
        void Awake(){Router=new HikingRouter(source);defaultScenarioId=scenarioId;defaultDestinationId=destinationId;}
        void Start(){log.Begin();log.Record("STUDY_DISCLOSURE",HikingScenarioInterface.StudyDisclosure);OpenQuestionnaire(false);context.Entered+=Entered;context.Exited+=Exited;}
        void OnDestroy(){context.Entered-=Entered;context.Exited-=Exited;}
        void Entered(){EvaluateProgress();log.Record("JUNCTION_ENTER");RouteChanged?.Invoke();}
        void Exited(){ComparisonOpen=false;ShorterAlternative=null;EvaluateProgress();log.Record("JUNCTION_EXIT");RouteChanged?.Invoke();}
        public void OpenQuestionnaire(bool checkIn)
        {if(checkIn&&!CanCheckIn())return;ModalOpen=true;if(checkIn){CheckInState="Open";checkInPrompts++;log.Record("CHECK_IN_PROMPT");}details.Close();motor.enabled=false;motor.ReleaseCursor();}
        public bool SubmitFatigue(int fatigue)
        {
            if(fatigue<1||fatigue>5)return false;
            if(!Started&&!PlanFromPosition())return false;
            bool initial=!Started;PerceivedFatigue=fatigue;Started=true;ModalOpen=false;UpdateTrailContext();if(!initial)CheckInState="Submitted";log.Record(initial?"INITIAL_SELF_REPORT":"UPDATED_SELF_REPORT","Explicit perceived fatigue self-report");motor.enabled=true;motor.CaptureCursor();GetComponent<InformationDensityController>()?.TickPolicy();RouteChanged?.Invoke();return true;
        }
        public List<HikeOption> GetHikeOptions()
            => GetHikeOptions(motor.transform.position);

        public List<HikeOption> GetHikeOptions(Vector3 position)
        {
            var options = new List<HikeOption>(hikeChoices.Length);
            ProjectNearest(position,out var edge, out float arc, out float lateral);
            if (edge == null || lateral > routeLateralTolerance) return options;
            foreach (var choice in hikeChoices)
            {
                if (!Router.nodes.TryGetValue(choice.destination, out var node) || !node.destination) continue;
                if (FindInitialRoute(edge, arc, node.id, out _, out float distance) == null) continue;
                options.Add(new HikeOption(choice.label, node, distance, EstimatedMovingTime(distance)));
            }
            return options;
        }

        public string EstimatedMovingTime(float distance)
        {
            float baseSpeed = Mathf.Max(.1f, motor.walkingSpeed);
            float multiplier = Mathf.Max(1f, motor.maximumMovementMultiplier);
            float startOverhead = baseSpeed / (2f * Mathf.Max(.1f, motor.acceleration));
            float rampOverhead = (motor.movementAccelerationDelay + motor.movementRampDuration * .5f) * (1f - 1f / multiplier);
            float baseMinutes = (distance / baseSpeed + startOverhead) / 60f;
            float fastMinutes = Mathf.Min(baseMinutes, (distance / (baseSpeed * multiplier) + startOverhead + rampOverhead) / 60f);
            if (baseMinutes < .1f) return "<0.1 min moving";
            string slow = baseMinutes.ToString("0.#"), fast = fastMinutes.ToString("0.#");
            return fast == slow ? $"~{slow} min moving" : $"~{fast}–{slow} min moving";
        }

        public bool BeginSelectedHike(string selectedDestinationId, int fatigue)
        {
            if (Started || !ModalOpen || fatigue < 1 || fatigue > 5) return false;
            var options = GetHikeOptions();
            int index = options.FindIndex(option => option.DestinationId == selectedDestinationId);
            if (index < 0) return false;
            string priorScenario = scenarioId, priorDestination = destinationId;
            var selected = options[index];
            scenarioId = "hike-" + selected.Label.ToLowerInvariant();
            destinationId = selected.DestinationId;
            if (!SubmitFatigue(fatigue))
            {
                scenarioId = priorScenario;
                destinationId = priorDestination;
                return false;
            }
            log.Record("HIKE_SELECTED", selected.Label + " hike");
            return true;
        }
        public void PostponeCheckIn(){if(!Started||!ModalOpen)return;ModalOpen=false;CheckInState="Postponed";nextCheckIn=Time.unscaledTime+checkInCooldownSeconds;log.Record("CHECK_IN_POSTPONED");motor.enabled=true;motor.CaptureCursor();}
        public bool CanCheckIn()=>Started&&!Completed&&!ModalOpen&&context.Current==null&&DistanceToNextJunction>junctionExclusionMeters&&!details.IsOpen&&!ComparisonOpen&&Time.unscaledTime>=nextCheckIn&&Router.nodes.Values.Where(n=>n.kind=="Junction").All(n=>Vector3.Distance(n.position,motor.transform.position)>junctionExclusionMeters);
        public void EvaluateCheckIn(){if(!checkInEnabled||CheckInState=="Submitted"||checkInPrompts>=maximumCheckInPrompts)return;if(Vector3.Distance(checkInPosition,motor.transform.position)<=checkInRadius&&CanCheckIn())OpenQuestionnaire(true);}
        bool PlanFromPosition()
        {
            ProjectNearest(out var edge,out float arc,out float lateral);if(edge==null||lateral>routeLateralTolerance){Notify("Stand on a completed trail before starting.");return false;}
            var route=FindInitialRoute(edge,arc,destinationId,out bool forward,out _);
            if(route==null){Notify("No completed route to this destination.");return false;}
            PlannedRoute=route;PlannedRoute.nodes.Insert(0,forward?edge.from:edge.to);PlannedRoute.edges.Insert(0,edge.id);Router.Measure(PlannedRoute);log.Record("ROUTE_PLANNED","Start projected onto real trail",edge.id);EvaluateProgress();return true;
        }
        HikingRoute FindInitialRoute(HikingRouteEdge edge, float arc, string target, out bool forward, out float distance)
        {
            var from = Router.Find(edge.from, target);
            var to = Router.Find(edge.to, target);
            float edgeLength = edge.Length;
            float viaFrom = from == null ? float.PositiveInfinity : from.distance + arc;
            float viaTo = to == null ? float.PositiveInfinity : to.distance + edgeLength - arc;
            forward = viaTo <= viaFrom;
            distance = Mathf.Min(viaFrom, viaTo);
            return forward ? to : from;
        }
        void ProjectNearest(out HikingRouteEdge best,out float arc,out float lateral)
            => ProjectNearest(motor.transform.position,out best,out arc,out lateral);
        void ProjectNearest(Vector3 position,out HikingRouteEdge best,out float arc,out float lateral)
        {best=null;arc=0;lateral=float.PositiveInfinity;foreach(var e in Router.edges.Values){if(!e.usable)continue;float p=TrailPolyline.Project(e.points,position,out float separation);if(separation<lateral){best=e;arc=p;lateral=separation;}}}
        void Update()
        {
            if(!Started||ModalOpen)return;if(Time.unscaledTime>=nextProjection){nextProjection=Time.unscaledTime+projectionInterval;EvaluateProgress();EvaluateCheckIn();}
            if(wasCardOpen!=details.IsOpen){log.Record(details.EnvironmentId!=null?"ON_DEMAND_PRESENTATION_OPEN":details.IsOpen?"DETAIL_CARD_OPEN":"DETAIL_CARD_CLOSE",null,details.Selected?.edgeId);wasCardOpen=details.IsOpen;}
        }
        public void EvaluateProgress()
        {
            EvaluateRouteProgress();
            UpdateTrailContext();
        }

        void UpdateTrailContext()
        {
            float approachLimit = approachingJunction
                ? Mathf.Max(junctionApproachEnterMeters, junctionApproachExitMeters)
                : junctionApproachEnterMeters;
            approachingJunction = Started && !OffTrail && !Completed && DistanceToNextJunction <= approachLimit;
            bool activeJunction = Started && context.Current != null;
            var next = approachingJunction || activeJunction ? TrailContext.Junction : TrailContext.NonJunction;
            if (trailContext == next) return;
            trailContext = next;
            LastTrailContextTransition = next == TrailContext.NonJunction ? "Non-junction" :
                activeJunction ? "Junction (active decision)" : "Junction (route approach)";
            LastTrailContextTransitionTime = Time.unscaledTime;
        }

        void EvaluateRouteProgress()
        {
            if(OffTrail){DistanceToNextJunction=float.PositiveInfinity;NextJunctionId=null;RecommendedEdgeId=null;return;}
            if(PlannedRoute==null)return;ProjectNearest(out var e,out float arc,out float lateral);if(e==null)return;NearestEdgeId=e.id;
            int index=PlannedRoute.edges.IndexOf(e.id);bool onRoute=index>=0&&lateral<=routeLateralTolerance;
            if(!onRoute){DistanceToNextJunction=float.PositiveInfinity;NextJunctionId=null;RecommendedEdgeId=null;if(context.Current!=null){int ji=PlannedRoute.nodes.IndexOf(context.Current.id);if(ji>=0&&ji<PlannedRoute.edges.Count)RecommendedEdgeId=PlannedRoute.edges[ji];}if(lastDeviation!=e.id){log.Record("ROUTE_DEVIATION","Plan retained; user remains free to walk",e.id);lastDeviation=e.id;Notify("Off planned route · choose a branch to replan at a junction.");}return;}lastDeviation=null;
            bool forward=PlannedRoute.nodes[index]==e.from;float remaining=forward?e.Length-arc:arc;RemainingMeters=remaining;for(int i=index+1;i<PlannedRoute.edges.Count;i++)RemainingMeters+=Router.edges[PlannedRoute.edges[i]].Length;
            RemainingAscent=PartialAscent(e,arc,forward);RemainingDifficulty=e.difficulty;for(int i=index+1;i<PlannedRoute.edges.Count;i++){var nextEdge=Router.edges[PlannedRoute.edges[i]];RemainingAscent+=nextEdge.Ascent(PlannedRoute.nodes[i]);RemainingDifficulty=Mathf.Max(RemainingDifficulty,nextEdge.difficulty);}RecommendedWalkingDirection=TrailPolyline.Sample(e.points,Mathf.Clamp(arc+(forward?8:-8),0,e.Length),out _)-motor.transform.position;
            DistanceToNextJunction=float.PositiveInfinity;NextJunctionId=null;RecommendedEdgeId=null;float ahead=remaining;
            for(int i=index+1;i<PlannedRoute.nodes.Count;i++){string id=PlannedRoute.nodes[i];if(Router.nodes[id].kind=="Junction"&&i<PlannedRoute.edges.Count){NextJunctionId=id;DistanceToNextJunction=ahead;RecommendedEdgeId=PlannedRoute.edges[i];break;}if(i<PlannedRoute.edges.Count)ahead+=Router.edges[PlannedRoute.edges[i]].Length;}
            if(context.Current!=null){int ji=PlannedRoute.nodes.IndexOf(context.Current.id);if(ji>=0&&ji<PlannedRoute.edges.Count)RecommendedEdgeId=PlannedRoute.edges[ji];}
            if(lastNearest!=e.id){if(lastNearest!=null&&context.Current!=null&&e.id!=context.IncomingEdgeId&&arc>6&&e.Length-arc>6){log.Record("ROUTE_CHOICE","Observed physical branch entry",e.id);OfferAlternative(e.id);}lastNearest=e.id;}
            if(!Completed&&RemainingMeters<arrivalRadius&&Vector3.Distance(motor.transform.position,Router.nodes[destinationId].position)<arrivalRadius+2){Completed=true;log.Record("NAVIGATION_TASK_COMPLETE");Notify("Destination reached · "+DestinationName);}
        }
        public RouteAnnotationData Describe(RouteAnnotationData branch)
        {
            if(!Started||context.Current==null)return branch;var route=Router.Via(context.Current.id,branch.edgeId,destinationId);if(route==null)return branch;
            int decisions=route.nodes.Skip(1).Count(id=>Router.nodes[id].kind=="Junction");
            return new RouteAnnotationData{edgeId=branch.edgeId,destinationId=destinationId,title=DestinationName,difficulty=((AlpineDifficulty)route.difficulty).ToString(),provenance="Read-only completed graph route via "+branch.edgeId,metricScope="To selected destination",outwardPolyline=branch.outwardPolyline,hasDestinationMetrics=true,distanceMeters=route.distance,ascentMeters=route.ascent,walkingMinutes=route.Minutes,requiresReview=false,semanticTags=branch.semanticTags,contextDescription=decisions+" junctions ahead"};
        }
        enum AlpineDifficulty{Easy,Moderate,Difficult}
        public bool ChooseBranch(string edge)
        {
            if(context.Current==null)return false;var route=Router.Via(context.Current.id,edge,destinationId);if(!Router.Validate(route)){Notify("No completed route to the destination via this branch.");return false;}
            PlannedRoute=route;RecommendedEdgeId=edge;lastChoice=edge;ComparisonOpen=false;log.Record("ROUTE_CHOICE","Explicit route plan confirmation",edge);OfferAlternative(edge);RouteChanged?.Invoke();return true;
        }
        public void OfferAlternative(string edge,bool explicitlyRequested=false)
        {
            if(!routeAssistanceEnabled||context.Current==null||ModalOpen)return;var routes=Router.Alternatives(context.Current.id,context.IncomingEdgeId,destinationId);var chosen=routes.Find(r=>r.edges[0]==edge);if(chosen==null||routes.Count<2)return;
            var shorter=routes[0];if(chosen.distance-shorter.distance<minimumAlternativeSavingMeters)return;string key=context.Current.id+"|"+edge+"|"+destinationId;if(!challenged.Add(key)&&!explicitlyRequested)return;
            ShorterAlternative=shorter;ComparisonOpen=true;log.Record("ROUTE_ALTERNATIVE_SUGGESTION","Shorter by "+(chosen.distance-shorter.distance).ToString("F1")+" m; not a safety claim",edge);
            details.ShowMessage("A shorter route is available", "Your route: "+(chosen.distance/1000).ToString("F2")+" km · "+EstimatedMovingTime(chosen.distance)+"\nShorter route: "+(shorter.distance/1000).ToString("F2")+" km · "+EstimatedMovingTime(shorter.distance)+"\nStops excluded. Shorter does not necessarily mean safer.","1 · Keep my route   2 · View shorter route");
        }
        public void RequestComparison(){if(context.Current==null||PlannedRoute==null)return;int i=PlannedRoute.nodes.IndexOf(context.Current.id);if(i>=0&&i<PlannedRoute.edges.Count)OfferAlternative(PlannedRoute.edges[i],true);}
        public void ContinueSelected(){if(!ComparisonOpen)return;log.Record("ROUTE_ALTERNATIVE_REJECTED","Continue selected route",lastChoice);ComparisonOpen=false;ShorterAlternative=null;details.Close();}
        public void ViewAlternative(){if(!ComparisonOpen||ShorterAlternative==null)return;var r=ShorterAlternative;log.Record("ROUTE_ALTERNATIVE_VIEWED");details.ShowMessage(DestinationName,"Shorter: "+(r.distance/1000).ToString("F2")+" km · "+EstimatedMovingTime(r.distance)+"\nDifficulty: "+((AlpineDifficulty)r.difficulty)+"\n+"+r.ascent.ToString("F0")+" m ascent · stops excluded","1 · Keep my route   3 · Confirm shorter route");}
        public void AcceptAlternative(){if(!ComparisonOpen||ShorterAlternative==null)return;PlannedRoute=ShorterAlternative;RecommendedEdgeId=PlannedRoute.edges[0];log.Record("ROUTE_ALTERNATIVE_ACCEPTED","Explicit user confirmation",PlannedRoute.edges[0]);ComparisonOpen=false;ShorterAlternative=null;details.Close();RouteChanged?.Invoke();}
        public void DetailRecentered(){log.Record("DETAIL_CARD_RECENTER");}
        public void Notify(string message){Notice=message;NoticeUntil=Time.unscaledTime+4;}
        #if UNITY_EDITOR
        public void ResetForDeveloper(){log.DeveloperEventScope=true;log.Record("DEVELOPER_RESET");Started=Completed=ComparisonOpen=false;ModalOpen=false;PerceivedFatigue=null;PlannedRoute=null;scenarioId=defaultScenarioId;destinationId=defaultDestinationId;DistanceToNextJunction=float.PositiveInfinity;UpdateTrailContext();ShorterAlternative=null;CheckInState="Waiting";checkInPrompts=0;nextCheckIn=0;challenged.Clear();lastNearest=lastChoice=lastDeviation=null;details.Close();OpenQuestionnaire(false);}
        public void SetDeveloperRoute(HikingRoute route){if(!Router.Validate(route))throw new InvalidOperationException("Invalid developer path");PlannedRoute=route;Completed=false;ShorterAlternative=null;ComparisonOpen=false;details.Close();RouteChanged?.Invoke();}
        #endif
    }
}


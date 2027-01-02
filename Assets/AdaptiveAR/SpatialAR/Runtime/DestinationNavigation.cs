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
        public float projectionInterval=.35f,routeLateralTolerance=6,arrivalRadius=8;
        [Min(.01f)] public float periodicCheckInSeconds = 90f;
        [Min(.01f)] public float laterCheckInSeconds = 30f;
        public Vector3 checkInPosition;public bool checkInEnabled=true;
        public bool routeAssistanceEnabled=true;public float minimumAlternativeSavingMeters=25;
        public bool Started{get;private set;}public bool Completed{get;private set;}public bool ModalOpen{get;private set;}public bool ComparisonOpen{get;private set;}
        public int? PerceivedFatigue{get;private set;}public HikingRoute PlannedRoute{get;private set;}public HikingRoute ShorterAlternative{get;private set;}
        HikingRouter router;public HikingRouter Router{get{if(router==null&&source)router=new HikingRouter(source);return router;}private set{router=value;}}public string DestinationName=>Router!=null&&Router.nodes.TryGetValue(destinationId,out var n)?n.name:"Destination unavailable";
        public string NearestEdgeId{get;private set;}public float RemainingMeters{get;private set;}public float DistanceToNextJunction{get;private set;}=float.PositiveInfinity;
        public string NextJunctionIncomingEdgeId { get; private set; }
        public string NextJunctionId{get;private set;}public string RecommendedEdgeId{get;private set;}public string ContextName=>!Started?"PRE_HIKE":OffTrail?"OFF_TRAIL":Completed?"DESTINATION_REACHED":ComparisonOpen?"ROUTE_COMPARISON":context.Current!=null?"ROUTE_DECISION":CurrentContext.TrailContext==TrailContext.Junction?"JUNCTION_APPROACH":"CALM_TRAIL";
        public float ArrivalConfirmedAt { get; private set; } = float.NegativeInfinity;
        public string Notice{get;private set;}public float NoticeUntil{get;private set;}
        public bool OffPlannedRoute => deviationSince.HasValue || lastDeviation != null;
        public bool RouteUnavailable { get; private set; }
        [Min(0)] public float deviationConfirmationSeconds = 1.05f;
        [Min(0)] public float branchCommitDistance = 6f;
        const float MatchSwitchMargin = .30f;
        float? deviationSince;
        string matchedEdgeId;
        public OffTrailMonitor TrailState=>GetComponent<OffTrailMonitor>();
        public bool OffTrail=>TrailState&&TrailState.IsOffTrail;
        public float RemainingAscent{get;private set;}public int RemainingDifficulty{get;private set;}public bool HasRemainingMetrics=>Started&&!OffTrail&&!OffPlannedRoute&&NearestEdgeId!=null&&PlannedRoute!=null;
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
        float nextProjection;
        float checkInRemaining;
        bool checkInPending;
        bool skipCheckInTick;
        bool initialQuestionnaireLogged;
        string checkInBlock;
        string lastChoice,lastDeviation;bool wasCardOpen;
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
        {
            if (ModalOpen || (checkIn && !CanCheckIn())) return;
            ModalOpen = true;
            if (checkIn)
            {
                checkInPending = false;
                CheckInState = "Open";
            }
            details.Close();
            motor.enabled = false;
            motor.ReleaseCursor();
            if (checkIn) log.Record("CHECK_IN_PROMPT");
            else if (!initialQuestionnaireLogged)
            {
                initialQuestionnaireLogged = true;
                log.Record("INITIAL_QUESTIONNAIRE_DISPLAYED");
            }
        }
        public bool SubmitFatigue(int fatigue)
        {
            if(fatigue<1||fatigue>5)return false;
            if(!Started&&!PlanFromPosition())return false;
            bool initial = !Started;
            int? previousFatigue = PerceivedFatigue;
            PerceivedFatigue = fatigue;
            Started = true;
            ModalOpen = false;
            UpdateTrailContext();
            ResetCheckInClock(periodicCheckInSeconds, initial ? "Waiting" : "Submitted");
            log.Record(initial ? "INITIAL_SELF_REPORT" : "UPDATED_SELF_REPORT",
                "Explicit perceived fatigue self-report", previousFatigue: previousFatigue);
            motor.enabled = true;
            if (Application.isFocused) motor.CaptureCursor();
            GetComponent<InformationDensityController>()?.TickPolicy();
            RouteChanged?.Invoke();
            return true;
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
                if (Router.FindFromTrail(edge, arc, node.id, out float distance) == null) continue;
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
        public void PostponeCheckIn()
        {
            if (!Started || !ModalOpen) return;
            ModalOpen = false;
            ResetCheckInClock(laterCheckInSeconds, "Postponed");
            log.Record("CHECK_IN_POSTPONED", previousFatigue: PerceivedFatigue);
            motor.enabled = true;
            if (Application.isFocused) motor.CaptureCursor();
        }

        void ResetCheckInClock(float seconds, string state)
        {
            checkInRemaining = Mathf.Max(.01f, seconds);
            checkInPending = false;
            checkInBlock = null;
            skipCheckInTick = true;
            CheckInState = state;
        }

        string CheckInBlockReason(bool focused, bool paused)
        {
            if (!focused) return "Application unfocused";
            if (paused) return "Gameplay paused";
            if (ModalOpen || ComparisonOpen || details.IsOpen) return "Blocking modal";
            var trail = TrailState;
            if (OffPlannedRoute || RouteUnavailable || trail &&
                (trail.WarningDisplayed || trail.IsOffTrail || trail.OnUnvalidatedPath)) return "Safety or route recovery";
            if (context.Current != null || approachingJunction) return "Junction decision or approach";
            return null;
        }

        public bool CanCheckIn() => Started && !Completed && log.SessionActive &&
            CheckInBlockReason(Application.isFocused, Time.timeScale <= 0f) == null;

        void OnApplicationFocus(bool focused) => skipCheckInTick = true;
        void OnApplicationPause(bool paused) => skipCheckInTick = true;

        // The countdown is real time during gameplay, including standing and decisions.
        // A pending prompt is retained once, independently of how long it is blocked.
        internal void TickCheckIn(float seconds, bool focused, bool paused)
        {
            if (!Started || Completed || !checkInEnabled || !log.SessionActive) return;
            bool modal = ModalOpen || ComparisonOpen || details.IsOpen;
            if (!checkInPending)
            {
                bool shouldCount = !skipCheckInTick && focused && !paused && !modal;
                skipCheckInTick = !focused || paused || modal;
                if (!shouldCount) return;
                checkInRemaining = Mathf.Max(0f, checkInRemaining - seconds);
                if (checkInRemaining > 0f) return;
                checkInPending = true;
                CheckInState = "Pending";
                log.Record("CHECK_IN_SCHEDULED");
            }

            var blocker = CheckInBlockReason(focused, paused);
            if (blocker == null) OpenQuestionnaire(true);
            else if (blocker != checkInBlock)
            {
                checkInBlock = blocker;
                log.Record("CHECK_IN_DEFERRED", blocker);
            }
        }

        // Development fixture can request an immediate eligibility evaluation without adding elapsed time.
        public void EvaluateCheckIn() => TickCheckIn(0f, Application.isFocused, Time.timeScale <= 0f);
        bool PlanFromPosition()
        {
            ProjectNearest(out var edge,out float arc,out float lateral);if(edge==null||lateral>routeLateralTolerance){Notify("Stand on a completed trail before starting.");return false;}
            var route = Router.FindFromTrail(edge, arc, destinationId, out _);
            if (!Router.Validate(route)) { Notify("No completed route to this destination."); return false; }
            PlannedRoute = route;
            log.Record("ROUTE_PLANNED", "Start projected onto completed trail", edge.id);
            EvaluateProgress();
            return true;
        }

        void ProjectNearest(out HikingRouteEdge best,out float arc,out float lateral)
            => ProjectNearest(motor.transform.position,out best,out arc,out lateral);
        void ProjectNearest(Vector3 position,out HikingRouteEdge best,out float arc,out float lateral)
        {best=null;arc=0;lateral=float.PositiveInfinity;foreach(var e in Router.edges.Values){if(!e.usable)continue;float p=TrailPolyline.Project(e.points,position,out float separation);if(separation<lateral){best=e;arc=p;lateral=separation;}}}
        void Update()
        {
            if (!Started) return;
            if (!ModalOpen && Time.unscaledTime >= nextProjection)
            {
                nextProjection = Time.unscaledTime + projectionInterval;
                EvaluateProgress();
            }
            TickCheckIn(Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime), Application.isFocused,
                Time.timeScale <= 0f);
            if (ModalOpen) return;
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

        bool TryMatchTrail(out HikingRouteEdge match, out float arc)
        {
            match = null;
            arc = 0;
            float best = float.PositiveInfinity;
            HikingRouteEdge previous = null;
            float previousDistance = float.PositiveInfinity, previousArc = 0;
            Vector3 position = motor.transform.position;
            foreach (var edge in Router.edges.Values)
            {
                if (!edge.usable || edge.points.Count < 2) continue;
                float horizontal = TrailMovementConstraint.Project(edge, position, out var point, out _, out _);
                if (horizontal > Mathf.Max(.35f, edge.walkingWidth * .5f) + .15f ||
                    Mathf.Abs(point.y - position.y) >= 2f) continue;
                if (edge.id == matchedEdgeId)
                {
                    previous = edge;
                    previousDistance = horizontal;
                    previousArc = TrailPolyline.Project(edge.points, position, out _);
                }
                if (horizontal >= best) continue;
                best = horizontal;
                match = edge;
                arc = TrailPolyline.Project(edge.points, position, out _);
            }
            if (previous != null && previousDistance <= best + MatchSwitchMargin)
            {
                match = previous;
                arc = previousArc;
            }
            matchedEdgeId = match?.id;
            return match != null;
        }

        void ClearDecision()
        {
            NextJunctionId = NextJunctionIncomingEdgeId = RecommendedEdgeId = null;
            DistanceToNextJunction = float.PositiveInfinity;
            RecommendedWalkingDirection = Vector3.zero;
        }

        bool TryRecalculate(HikingRouteEdge edge, float arc)
        {
            if (lastDeviation == edge.id) return false;
            float now = Time.unscaledTime;
            deviationSince ??= now;
            // Do not commit at shared endpoints. Short links use a proportion of their actual length.
            float commit = Mathf.Min(branchCommitDistance, edge.Length * .25f);
            if (now - deviationSince.Value < deviationConfirmationSeconds ||
                Mathf.Min(arc, edge.Length - arc) < commit) return false;

            lastDeviation = edge.id;
            log.Record("ROUTE_DEVIATION", "Confirmed departure onto a completed trail", edge.id);
            var route = Router.FindFromTrail(edge, arc, destinationId, out _);
            RouteUnavailable = !Router.Validate(route);
            if (RouteUnavailable)
            {
                Notify("No route here · return to a connected trail");
                log.Record("ROUTE_RECALCULATION_UNAVAILABLE", "Destination unreachable from matched trail", edge.id);
                return false;
            }

            PlannedRoute = route;
            ComparisonOpen = false;
            ShorterAlternative = null;
            details.Close();
            deviationSince = null;
            lastDeviation = null;
            return true;
        }

        void EvaluateRouteProgress()
        {
            ClearDecision();
            if (OffTrail || (TrailState && TrailState.OnUnvalidatedPath) || Completed || PlannedRoute == null ||
                !TryMatchTrail(out var edge, out float arc))
            {
                deviationSince = null;
                NearestEdgeId = null;
                return;
            }

            NearestEdgeId = edge.id;
            int index = PlannedRoute.edges.IndexOf(edge.id);
            bool recalculated = index < 0 && Started && TryRecalculate(edge, arc);
            if (recalculated) index = 0;
            if (index < 0) return;
            lastDeviation = null;
            deviationSince = null;
            RouteUnavailable = false;

            bool forward = PlannedRoute.nodes[index] == edge.from;
            float remaining = forward ? edge.Length - arc : arc;
            RemainingMeters = remaining;
            RemainingAscent = PartialAscent(edge, arc, forward);
            RemainingDifficulty = edge.difficulty;
            for (int i = index + 1; i < PlannedRoute.edges.Count; i++)
            {
                var next = Router.edges[PlannedRoute.edges[i]];
                RemainingMeters += next.Length;
                RemainingAscent += next.Ascent(PlannedRoute.nodes[i]);
                RemainingDifficulty = Mathf.Max(RemainingDifficulty, next.difficulty);
            }

            RecommendedWalkingDirection = TrailPolyline.Sample(edge.points,
                Mathf.Clamp(arc + (forward ? 8f : -8f), 0f, edge.Length), out _) - motor.transform.position;
            if (Router.TryGetNextDecision(PlannedRoute, index, remaining, out var junction, out var outgoing, out float distance))
            {
                NextJunctionId = junction;
                RecommendedEdgeId = outgoing;
                DistanceToNextJunction = distance;
                int decisionIndex = PlannedRoute.nodes.IndexOf(junction);
                NextJunctionIncomingEdgeId = PlannedRoute.edges[decisionIndex - 1];
            }

            if (recalculated)
            {
                bool turnBack = Vector3.Dot(motor.transform.forward, RecommendedWalkingDirection.normalized) < -.5f;
                Notify(turnBack ? "Route updated · turn back on this trail" : "Route updated");
                log.Record("ROUTE_RECALCULATED", "Replanned from the matched completed trail", edge.id);
                RouteChanged?.Invoke();
            }
            if (RemainingMeters < arrivalRadius &&
                Vector3.Distance(motor.transform.position, Router.nodes[destinationId].position) < arrivalRadius + 2f)
            {
                Completed = true;
                ArrivalConfirmedAt = Time.unscaledTime;
                checkInPending = false;
                checkInBlock = null;
                checkInRemaining = 0f;
                ComparisonOpen = false;
                ShorterAlternative = null;
                if (details.IsOpen && details.EnvironmentId == null) details.Close();
                RecommendedWalkingDirection = Vector3.zero;
                CheckInState = "Ended";
                ClearDecision();
                log.Record("NAVIGATION_TASK_COMPLETE");
                Notify("Destination reached · " + DestinationName);
            }
        }

        public bool TryGetJunctionDirection(out Vector3 direction)
        {
            direction = Vector3.zero;
            if (NextJunctionId == null || RecommendedEdgeId == null ||
                !Router.edges.TryGetValue(RecommendedEdgeId, out var edge)) return false;
            bool forward = edge.from == NextJunctionId;
            float length = edge.Length;
            Vector3 start = TrailPolyline.Sample(edge.points, forward ? 0f : length, out _);
            Vector3 ahead = TrailPolyline.Sample(edge.points, forward ? Mathf.Min(6f, length) : Mathf.Max(0f, length - 6f), out _);
            direction = ahead - start;
            return direction.sqrMagnitude > .0001f;
        }

        public RouteAnnotationData Describe(RouteAnnotationData branch)
        {
            if(!Started||Completed||context.Current==null)return branch;var route=Router.Via(context.Current.id,branch.edgeId,destinationId);if(route==null)return branch;
            int decisions=route.nodes.Skip(1).Count(Router.IsDecisionJunction);
            return new RouteAnnotationData{edgeId=branch.edgeId,destinationId=destinationId,title=DestinationName,difficulty=((AlpineDifficulty)route.difficulty).ToString(),provenance="Read-only completed graph route via "+branch.edgeId,metricScope="To selected destination",outwardPolyline=branch.outwardPolyline,hasDestinationMetrics=true,distanceMeters=route.distance,ascentMeters=route.ascent,walkingMinutes=route.Minutes,requiresReview=false,semanticTags=branch.semanticTags,contextDescription=decisions+" junctions ahead"};
        }
        enum AlpineDifficulty{Easy,Moderate,Difficult}
        public bool ChooseBranch(string edge)
        {
            if(Completed||context.Current==null)return false;var route=Router.Via(context.Current.id,edge,destinationId);if(!Router.Validate(route)){Notify("No completed route to the destination via this branch.");return false;}
            PlannedRoute=route;deviationSince=null;lastDeviation=null;RouteUnavailable=false;RecommendedEdgeId=edge;lastChoice=edge;ComparisonOpen=false;log.Record("ROUTE_CHOICE","Explicit route plan confirmation",edge);OfferAlternative(edge);RouteChanged?.Invoke();return true;
        }
        public void OfferAlternative(string edge,bool explicitlyRequested=false)
        {
            if(Completed||!routeAssistanceEnabled||context.Current==null||ModalOpen)return;var routes=Router.Alternatives(context.Current.id,context.IncomingEdgeId,destinationId);var chosen=routes.Find(r=>r.edges[0]==edge);if(chosen==null||routes.Count<2)return;
            var shorter=routes[0];if(chosen.distance-shorter.distance<minimumAlternativeSavingMeters)return;string key=context.Current.id+"|"+edge+"|"+destinationId;if(!challenged.Add(key)&&!explicitlyRequested)return;
            ShorterAlternative=shorter;ComparisonOpen=true;log.Record("ROUTE_ALTERNATIVE_SUGGESTION","Shorter by "+(chosen.distance-shorter.distance).ToString("F1")+" m; not a safety claim",edge);
            details.ShowMessage("A shorter route is available", "Your route: "+(chosen.distance/1000).ToString("F2")+" km · "+EstimatedMovingTime(chosen.distance)+"\nShorter route: "+(shorter.distance/1000).ToString("F2")+" km · "+EstimatedMovingTime(shorter.distance)+"\nStops excluded. Shorter does not necessarily mean safer.","1 · Keep my route   2 · View shorter route");
        }
        public void RequestComparison(){if(context.Current==null||PlannedRoute==null)return;int i=PlannedRoute.nodes.IndexOf(context.Current.id);if(i>=0&&i<PlannedRoute.edges.Count)OfferAlternative(PlannedRoute.edges[i],true);}
        public void ContinueSelected(){if(!ComparisonOpen)return;log.Record("ROUTE_ALTERNATIVE_REJECTED","Continue selected route",lastChoice);ComparisonOpen=false;ShorterAlternative=null;details.Close();}
        public void ViewAlternative(){if(!ComparisonOpen||ShorterAlternative==null)return;var r=ShorterAlternative;log.Record("ROUTE_ALTERNATIVE_VIEWED");details.ShowMessage(DestinationName,"Shorter: "+(r.distance/1000).ToString("F2")+" km · "+EstimatedMovingTime(r.distance)+"\nDifficulty: "+((AlpineDifficulty)r.difficulty)+"\n+"+r.ascent.ToString("F0")+" m ascent · stops excluded","1 · Keep my route   3 · Confirm shorter route");}
        public void AcceptAlternative(){if(!ComparisonOpen||ShorterAlternative==null)return;PlannedRoute=ShorterAlternative;deviationSince=null;lastDeviation=null;RouteUnavailable=false;RecommendedEdgeId=PlannedRoute.edges[0];log.Record("ROUTE_ALTERNATIVE_ACCEPTED","Explicit user confirmation",PlannedRoute.edges[0]);ComparisonOpen=false;ShorterAlternative=null;details.Close();RouteChanged?.Invoke();}
        public void DetailRecentered(){log.Record("DETAIL_CARD_RECENTER");}
        public void Notify(string message){Notice=message;NoticeUntil=Time.unscaledTime+4;}
        #if UNITY_EDITOR
        public void ResetForDeveloper(){log.DeveloperEventScope=true;log.Record("DEVELOPER_RESET");Started=Completed=ComparisonOpen=false;ModalOpen=false;PerceivedFatigue=null;PlannedRoute=null;scenarioId=defaultScenarioId;destinationId=defaultDestinationId;DistanceToNextJunction=float.PositiveInfinity;UpdateTrailContext();ShorterAlternative=null;ResetCheckInClock(periodicCheckInSeconds,"Waiting");challenged.Clear();lastChoice=lastDeviation=matchedEdgeId=null;deviationSince=null;RouteUnavailable=false;ClearDecision();details.Close();OpenQuestionnaire(false);}
        public void SetDeveloperRoute(HikingRoute route){if(!Router.Validate(route))throw new InvalidOperationException("Invalid developer path");PlannedRoute=route;Completed=false;ShorterAlternative=null;ComparisonOpen=false;deviationSince=null;lastDeviation=matchedEdgeId=null;RouteUnavailable=false;details.Close();EvaluateProgress();RouteChanged?.Invoke();}
        #endif
    }
}


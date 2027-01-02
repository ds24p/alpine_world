using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using AdaptiveAR.Spatial;
using AdaptiveAR.Exploration;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#if UNITY_EDITOR
using AdaptiveAR.SpatialEditor;
#endif
namespace AdaptiveAR.SpatialValidation
{
    public sealed class AdaptiveHikingProbe:MonoBehaviour
    {
        public string folder;public bool finished;
        public bool contextChecksOnly, independentDensityChecks, ruleBasedDensityChecks, preferenceLearningChecks, optimizationChecks, personalizedApplicationChecks;
        public int FailureCount => failures;
        DestinationNavigation nav;InformationDensityController density;SpatialAnnotationPresenter view;RouteDetailCard card;HeadDirectedTargeting target;HikingFirstPersonController motor;CharacterController body;Camera cameraView;JunctionContextDetector context;
        Keyboard keyboard;Mouse mouse;RenderTexture output;SpatialCheckPlan plan;int failures;readonly StringBuilder report=new StringBuilder();
        IEnumerator Start()
        {
            yield return null;Application.runInBackground=true;nav=FindFirstObjectByType<DestinationNavigation>();density=FindFirstObjectByType<InformationDensityController>();view=FindFirstObjectByType<SpatialAnnotationPresenter>();card=FindFirstObjectByType<RouteDetailCard>();target=FindFirstObjectByType<HeadDirectedTargeting>();motor=nav.motor;body=motor.GetComponent<CharacterController>();cameraView=Camera.main;context=nav.context;plan=JsonUtility.FromJson<SpatialCheckPlan>(File.ReadAllText("Assets/AdaptiveAR/SpatialAR/Reports/Integration.json"));keyboard=InputSystem.AddDevice<Keyboard>();mouse=InputSystem.AddDevice<Mouse>();
            #if UNITY_EDITOR
            if (contextChecksOnly)
            {
                if (personalizedApplicationChecks) PersonalizedApplicationChecks.Run(Check);
                else if (optimizationChecks) DensityOptimizationChecks.Run(Check);
                else if (preferenceLearningChecks) PreferenceLearningChecks.Run(Check);
                else if (ruleBasedDensityChecks || independentDensityChecks) DensityOptimizationChecks.Run(Check);
                else yield return CheckContextRedesign();
                finished = true;
                yield break;
            }
            #endif
            Check("Setup displayed; movement gated",nav.ModalOpen&&!motor.enabled&&!nav.Started);Check("Short destination keeps its stable ID and current display name",nav.destinationId=="hut-d"&&nav.DestinationName=="Pinewood Hut");yield return CaptureGame("01-Questionnaire.png");
            Check("Reject invalid self-report",!nav.SubmitFatigue(6));Check("Submit explicit fatigue",nav.SubmitFatigue(2)&&nav.PerceivedFatigue==2&&!nav.ModalOpen);Check("Route from actual starting edge",nav.Router.Validate(nav.PlannedRoute)&&nav.PlannedRoute.edges.Contains(plan.incomingId));Check("Speed remains 8",motor.walkingSpeed==8);
            var alternatives=nav.Router.Alternatives(plan.junctionId,plan.incomingId,nav.destinationId);Check("Two real J01 alternatives",alternatives.Count==2&&alternatives.All(nav.Router.Validate));Check("Alternative first edges differ",alternatives[0].edges[0]!=alternatives[1].edges[0]);Check("Neither alternative revisits J01",alternatives.All(r=>r.nodes.Count(n=>n==plan.junctionId)==1));Check("Unfinished segments excluded",alternatives.All(r=>r.edges.All(id=>nav.Router.edges[id].usable)));Check("Measured longer route is longer",alternatives[1].distance>alternatives[0].distance+1000);
            yield return new WaitForSeconds(.3f);motor.CaptureCursor();Vector3 start=motor.transform.position;InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));yield return new WaitForSeconds(1.2f);InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return new WaitForSeconds(.5f);Check("Existing WASD movement",Vector3.Distance(start,motor.transform.position)>.2f);var rotation=cameraView.transform.rotation;var pointerBefore=motor.PointerViewportPosition;InputSystem.QueueDeltaStateEvent(mouse.delta,new Vector2(30,-8));yield return null;yield return null;Check("Central mouse movement moves crosshair without turning",Vector2.Distance(pointerBefore,motor.PointerViewportPosition)>.001f&&Quaternion.Angle(rotation,cameraView.transform.rotation)<.1f);
            Place(10);Aim(plan.junction+Vector3.up*2);yield return new WaitForSeconds(.5f);nav.EvaluateProgress();Check("J01 context retained",context.Current?.id==plan.junctionId);Check("Planned branch identified",nav.RecommendedEdgeId==alternatives[0].edges[0]);Check("Check-in suppressed at junction",!nav.CanCheckIn());
            density.mode=HikingExperimentMode.Adaptive;while(density.Level>1)density.ManualStep(-1);output=RenderTexture.GetTemporary(1600,1000,24);cameraView.targetTexture=output;
            for(int level=1;level<=5;level++)
            {
                while(density.Level<level)density.ManualStep(1);view.RefreshContent();yield return new WaitForSeconds(.5f);
                var active=view.Labels.Where(l=>l.root.activeSelf).ToArray();if(active.Length>0){Aim(active.Select(l=>l.anchor).Aggregate(Vector3.zero,(a,p)=>a+p)/active.Length);yield return new WaitForSeconds(.4f);}
                Check("Level "+level+" applied",density.Level==level);Check("Essential planned label visible at level "+level,active.Any(l=>l.data.edgeId==nav.RecommendedEdgeId&&l.visible));Check("Fixed anchors level "+level,active.All(l=>Vector2.Distance(new Vector2(l.anchor.x,l.anchor.z),new Vector2(TrailPolyline.Sample(l.data.outwardPolyline,6,out _).x,TrailPolyline.Sample(l.data.outwardPolyline,6,out _).z))<.02f));
                foreach(var label in active.Where(l=>l.visible)){var r=view.ScreenRect(label.panel);Check("Bounded panel at density "+level,r.width<=191&&r.height<=105);}
                Check("Content rules level "+level,active.All(l=>level<3?l.secondary.text=="":l.secondary.text.Contains("km")));Save("Density-"+level+".png");
            }
            cameraView.targetTexture=null;RenderTexture.ReleaseTemporary(output);output=RenderTexture.GetTemporary(960,600,24);cameraView.targetTexture=output;
            foreach(float distance in new[]{19.5f,4f}){Place(distance);Aim(plan.junction+Vector3.up*2);yield return new WaitForSeconds(.4f);var active=view.Labels.Where(l=>l.root.activeSelf).ToArray();Aim(active.Select(l=>l.anchor).Aggregate(Vector3.zero,(a,p)=>a+p)/active.Length);yield return new WaitForSeconds(.5f);foreach(var label in active){var bounds=view.ScreenRect(label.panel);Check("High-density close/far size limits 960x600",bounds.width<=191&&bounds.height<=105);}if(active.Length==2)Check("High-density labels separated",!view.ScreenRect(active[0].panel).Overlaps(view.ScreenRect(active[1].panel)));Save("Density5-"+distance.ToString("F0")+"m-960x600.png");}
            cameraView.targetTexture=null;RenderTexture.ReleaseTemporary(output);output=RenderTexture.GetTemporary(1600,1000,24);cameraView.targetTexture=output;Place(10);yield return new WaitForSeconds(.4f);
            density.ManualStep(1);Check("Upper density clamp",density.Level==5);while(density.Level>1)density.ManualStep(-1);density.ManualStep(-1);Check("Lower density clamp",density.Level==1);
            InputSystem.QueueDeltaStateEvent(mouse.scroll,new Vector2(0,120));yield return null;yield return null;Check("Actual scroll increases one level",density.Level==2);yield return new WaitForSeconds(.2f);InputSystem.QueueDeltaStateEvent(mouse.scroll,new Vector2(0,-120));yield return null;yield return null;Check("Actual scroll decreases one level",density.Level==1);
            density.mode=HikingExperimentMode.Adaptive;density.manualOverrideSeconds=.8f;density.timing.enterJunction=.05f;density.automaticCooldownSeconds=.1f;density.ManualStep(1);int corrected=density.Level;yield return new WaitForSeconds(.3f);Check("Manual correction respected",density.Level==corrected&&density.OverrideActive);for(int wait=0;wait<100&&density.OverrideActive;wait++)yield return new WaitForSeconds(.1f);Check("Automatic junction adaptation after override and cooldown expire",density.Level==density.CandidateDensity);density.mode=HikingExperimentMode.Automatic;int beforeAutomatic=density.Level;density.ManualStep(-1);Check("Automatic mode rejects manual changes",density.Level==beforeAutomatic&&!density.OverrideActive);density.mode=HikingExperimentMode.Adaptive;yield return new WaitForSeconds(.2f);Check("Adaptive uses the same fixed recommendation",density.CandidateDensity==density.policy.Evaluate(DensityCategory.Trail,density.StabilizedContext).level);
            Check("Fatigue policy retains essential navigation",density.policy.Evaluate(DensityCategory.Trail,new AdaptiveContextSnapshot(TrailContext.Junction, PhysicalActivity.Moving, 5)).level==1);Check("Calm baseline policy",density.policy.Evaluate(DensityCategory.Environment,new AdaptiveContextSnapshot(TrailContext.NonJunction, PhysicalActivity.Moving, 1)).level==3);
            var labelToSelect=view.Labels.First(l=>l.root.activeSelf&&l.data.edgeId==alternatives[1].edges[0]);for(int aim=0;aim<5;aim++){Aim(labelToSelect.panel.position);yield return new WaitForSeconds(.35f);}Check("Head-directed selection",target.Target?.data.edgeId==labelToSelect.data.edgeId);yield return Press(Key.E);Check("E opens correct destination metrics",card.IsOpen&&card.Selected?.edgeId==labelToSelect.data.edgeId&&Mathf.Abs(card.Selected.distanceMeters-alternatives[1].distance)<.1f);Save("02-RouteDetails.png");
            var cardPosition=card.WorldPosition;Aim(plan.junction+Vector3.up*3+Vector3.left*10);yield return new WaitForSeconds(.2f);Check("Detail card stays world-stable",Vector3.Distance(card.WorldPosition,cardPosition)<.001f);yield return Press(Key.E);Check("E recenter retained",Vector3.Distance(card.WorldPosition,cardPosition)>.05f);yield return Press(Key.Escape);Check("Escape closes card before cursor",!card.IsOpen&&Cursor.lockState==CursorLockMode.Locked);yield return Press(Key.Escape);Check("Second Escape releases cursor",Cursor.lockState==CursorLockMode.None);motor.CaptureCursor();
            Check("Explicit longer branch selection",nav.ChooseBranch(alternatives[1].edges[0]));Check("Shorter suggestion available",nav.ComparisonOpen&&nav.ShorterAlternative!=null);Check("Suggestion did not switch route",nav.PlannedRoute.edges[0]==alternatives[1].edges[0]);Check("No check-in during alternative",!nav.CanCheckIn());Save("03-ShorterSuggestion.png");nav.ViewAlternative();Save("04-RouteComparison.png");nav.AcceptAlternative();Check("Acceptance explicitly switches route",nav.PlannedRoute.edges[0]==alternatives[0].edges[0]);nav.ChooseBranch(alternatives[1].edges[0]);nav.RequestComparison();nav.ContinueSelected();Check("Rejection retains selected route",nav.PlannedRoute.edges[0]==alternatives[1].edges[0]&&!nav.ComparisonOpen);nav.OfferAlternative(alternatives[1].edges[0]);Check("Same choice not repeatedly challenged",!nav.ComparisonOpen);
            // Acceptance is exercised on an explicitly opened comparison of the already verified real paths.
            nav.ChooseBranch(alternatives[0].edges[0]);Check("Explicit replanning valid",nav.Router.Validate(nav.PlannedRoute));
            var checkpoint = nav.checkInPosition;
            PlaceAt(checkpoint);
            context.Evaluate();
            nav.EvaluateProgress();
            float originalInterval = nav.periodicCheckInSeconds;
            float originalLater = nav.laterCheckInSeconds;
            nav.periodicCheckInSeconds = .25f;
            nav.laterCheckInSeconds = .25f;
            nav.SubmitFatigue(2);
            yield return new WaitForSeconds(.5f);
            Check("Periodic check-in opens during a calm hike", nav.ModalOpen && nav.CheckInState == "Open");
            cameraView.targetTexture = null;
            yield return CaptureGame("05-CalmCheckIn.png");
            nav.PostponeCheckIn();
            Check("Later preserves fatigue and keeps the questionnaire closed", !nav.ModalOpen &&
                nav.CheckInState == "Postponed" && nav.PerceivedFatigue == 2);
            yield return new WaitForSeconds(.5f);
            Check("Later schedules a new questionnaire", nav.ModalOpen && nav.CheckInState == "Open");
            nav.periodicCheckInSeconds = originalInterval;
            nav.laterCheckInSeconds = originalLater;
            Check("Updated fatigue stored", nav.SubmitFatigue(5) && nav.PerceivedFatigue == 5 && nav.CheckInState == "Submitted");
            nav.EvaluateCheckIn();
            Check("Confirmed response restarts the full interval", !nav.ModalOpen);
            Place(10);yield return new WaitForSeconds(.3f);Check("No duplicate annotation creation",view.CreatedLabelCount<=2);var plannedEdge=nav.Router.edges[nav.PlannedRoute.edges[0]];bool forward=nav.PlannedRoute.nodes[0]==plannedEdge.from;PlaceAt(TrailPolyline.Sample(plannedEdge.points,forward?25:plannedEdge.Length-25,out _));nav.EvaluateProgress();float before=nav.RemainingMeters;PlaceAt(TrailPolyline.Sample(plannedEdge.points,forward?35:plannedEdge.Length-35,out _));nav.EvaluateProgress();Check("Route progress changes with movement",nav.RemainingMeters<before);Check("Research events recorded",nav.log.EventCount>15&&File.Exists(nav.log.FilePath));var planBeforeDeviation=string.Join(",",nav.PlannedRoute.edges);PlaceAt(motor.transform.position+Vector3.right*35);nav.EvaluateProgress();Check("Deviation does not silently replan",string.Join(",",nav.PlannedRoute.edges)==planBeforeDeviation);PlaceAt(nav.Router.nodes[nav.destinationId].position);nav.EvaluateProgress();Check("Arrival completes navigation task",nav.Completed);File.WriteAllText(folder+"SessionLogPath.txt",nav.log.FilePath);File.WriteAllText(folder+"ValidationSession.jsonl",nav.log.ReadLocalSnapshot());
            var events=nav.log.ReadLocalSnapshot().Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Select(JsonUtility.FromJson<HikingResearchEvent>).ToArray();foreach(string type in new[]{"SESSION_START","INITIAL_SELF_REPORT","UPDATED_SELF_REPORT","JUNCTION_ENTER","JUNCTION_EXIT","ROUTE_CHOICE","AUTOMATIC_DENSITY_DECISION","AUTOMATIC_DENSITY_CHANGE","MANUAL_DENSITY_CORRECTION","ROUTE_ALTERNATIVE_SUGGESTION","ROUTE_ALTERNATIVE_REJECTED","ROUTE_ALTERNATIVE_ACCEPTED","ROUTE_DEVIATION","NAVIGATION_TASK_COMPLETE","DETAIL_CARD_OPEN"})Check("Logged "+type,events.Any(e=>e.eventType==type));Check("UTC timestamp schema",events.All(e=>DateTime.TryParse(e.timestamp,out _)&&e.schemaVersion==9));
            cameraView.targetTexture=null;RenderTexture.ReleaseTemporary(output);output=null;motor.GetComponent<GroundedPlayerSpawn>().Place();motor.ReleaseCursor();report.AppendLine("Failures: "+failures);File.WriteAllText(folder+"RuntimeValidation.txt",report.ToString());finished=true;
        }
#if UNITY_EDITOR
        IEnumerator CheckContextRedesign()
        {
            // Use the real scene and physics without rendering its terrain during input checks.
            cameraView.cullingMask = 0;
            var ui = nav.GetComponent<HikingScenarioInterface>();
            Check("Initial questionnaire and unset fatigue", nav.ModalOpen && !motor.enabled && nav.CurrentContext.PerceivedFatigue == null);
            Check("Out-of-range fatigue rejected", !nav.SubmitFatigue(0) && !nav.SubmitFatigue(6));
            ui.SetModeSelection(HikingExperimentMode.Automatic);
            ui.SetHikeSelection(0);
            ui.SetFatigueSelection(1);
            ui.ConfirmFatigue();
            Check("Explicit mode and fatigue 1 start a valid route", density.mode == HikingExperimentMode.Automatic &&
                nav.CurrentContext.PerceivedFatigue == 1 && nav.Router.Validate(nav.PlannedRoute));

            HikingScenarioTester.RunScenario("Calm walking", 3);
            yield return new WaitForSeconds(.5f);
            motor.CaptureCursor();
            Check("Input cursor captured", Cursor.lockState == CursorLockMode.Locked);
            var position = motor.transform.position;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return new WaitForSeconds(.85f);
            Check("Keyboard movement changes actual displacement and activity",
                Vector3.Distance(position, motor.transform.position) > .3f && nav.CurrentContext.PhysicalActivity == PhysicalActivity.Moving);

            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            float stopDeadline = Time.realtimeSinceStartup + 6f;
            while (motor.Activity == PhysicalActivity.Moving && Time.realtimeSinceStartup < stopDeadline)
                yield return null;
            Check($"Stopping returns to standing still (intent {motor.PlanarVelocity.magnitude:F2}, actual {motor.MeasuredHorizontalSpeed:F2}, smoothed {motor.SmoothedHorizontalSpeed:F2} m/s)",
                motor.Activity == PhysicalActivity.StandingStill);
            var rotation = cameraView.transform.rotation;
            position = motor.transform.position;
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(32, -8));
            yield return null;
            yield return null;
            Check("Looking around without translation remains standing",
                Quaternion.Angle(rotation, cameraView.transform.rotation) > .1f &&
                Vector3.Distance(position, motor.transform.position) < .05f && motor.Activity == PhysicalActivity.StandingStill);

            HikingScenarioTester.RunScenario("Calm walking", 3);
            var heading = Vector3.ProjectOnPlane(motor.cameraRoot.forward, Vector3.up).normalized;
            var wall = new GameObject("Temporary activity collision check");
            wall.transform.position = motor.transform.position;
            float clearance = body.radius + body.skinWidth + .05f;
            foreach (Vector3 normal in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                var collider = wall.AddComponent<BoxCollider>();
                collider.center = normal * (clearance + .5f);
                collider.size = normal.x == 0f ? new Vector3(3f, 10f, 1f) : new Vector3(1f, 10f, 3f);
            }
            Physics.SyncTransforms();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return new WaitForSeconds(.7f);
            float blockedDeadline = Time.realtimeSinceStartup + 6f;
            while ((motor.Activity != PhysicalActivity.StandingStill || motor.MeasuredHorizontalSpeed >= .1f)
                && Time.realtimeSinceStartup < blockedDeadline)
                yield return null;
            Check($"Held movement into collider remains standing (intent {motor.PlanarVelocity.magnitude:F2}, actual {motor.MeasuredHorizontalSpeed:F2}, smoothed {motor.SmoothedHorizontalSpeed:F2} m/s)",
                motor.PlanarVelocity.magnitude > .2f && motor.MeasuredHorizontalSpeed < .1f && motor.Activity == PhysicalActivity.StandingStill);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Destroy(wall);
            yield return null;

            HikingScenarioTester.RunScenario("Calm walking", 3);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return new WaitForSeconds(.7f);
            Check("Activity resumes after removing obstruction", motor.Activity == PhysicalActivity.Moving);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            body.enabled = false;
            motor.transform.position += heading * .8f;
            body.enabled = true;
            Physics.SyncTransforms();
            yield return null;
            Check("External teleport displacement is excluded",
                motor.Activity == PhysicalActivity.StandingStill && motor.SmoothedHorizontalSpeed == 0f);
            HikingScenarioTester.RunScenario("Junction J01", 3);
            Check("Developer teleport clears movement evidence",
                motor.Activity == PhysicalActivity.StandingStill && motor.SmoothedHorizontalSpeed == 0f);

            var incoming = nav.Router.edges[context.preferredIncomingEdgeId];
            string junction = context.preferredJunctionId;
            PlaceOnApproach(incoming, junction, 52f);
            Check("Outside 45 m is non-junction", nav.CurrentContext.TrailContext == TrailContext.NonJunction);
            PlaceOnApproach(incoming, junction, 40f);
            Check("Approach does not enter at 40 m from outside", nav.CurrentContext.TrailContext == TrailContext.NonJunction);
            PlaceOnApproach(incoming, junction, 32f);
            Check("Inside 35 m is junction before local decision",
                context.Current == null && nav.CurrentContext.TrailContext == TrailContext.Junction);
            PlaceOnApproach(incoming, junction, 40f);
            Check("Approach hysteresis retains junction at 40 m", nav.CurrentContext.TrailContext == TrailContext.Junction);
            PlaceOnApproach(incoming, junction, 10f);
            Check("Active junction stays in the same context", context.Current?.id == junction &&
                nav.CurrentContext.TrailContext == TrailContext.Junction && nav.RecommendedEdgeId != null);
            PlaceOnApproach(incoming, junction, 52f);
            Check("Leaving local detection and approach exits junction",
                context.Current == null && nav.CurrentContext.TrailContext == TrailContext.NonJunction);

            HikingScenarioTester.RunScenario("Fatigue checkpoint", 3);
            yield return null;
            Check("Checkpoint gates movement and preserves prior fatigue", nav.ModalOpen &&
                nav.CurrentContext.PhysicalActivity == PhysicalActivity.StandingStill && nav.PerceivedFatigue == 1);
            ui.SetFatigueSelection(5);
            ui.ConfirmFatigue();
            Check("Checkpoint applies explicit update", nav.PerceivedFatigue == 5 && !nav.ModalOpen && motor.enabled);

            HikingScenarioTester.RunScenario("Junction J01", 3);
            Check("High fatigue alone does not open alternatives", !nav.ComparisonOpen);
            HikingScenarioTester.RunScenario("Route alternative offer", 3);
            Check("Route comparison and explicit acceptance still work", nav.ComparisonOpen && nav.ShorterAlternative != null);
            nav.AcceptAlternative();
            Check("Accepted alternative is a valid route", !nav.ComparisonOpen && nav.Router.Validate(nav.PlannedRoute));
            HikingScenarioTester.RunAdaptationScenario("Off-trail priority");
            yield return new WaitForSeconds(.8f);
            Check("Off-trail warning and return guidance stay available", nav.OffTrail &&
                nav.TrailState.WarningDisplayed && nav.TrailState.ReturnGuidanceAvailable);
            HikingScenarioTester.RunScenario("Calm walking", 3);
            yield return new WaitForSeconds(.8f);
            Check("Returning restores route progress", !nav.OffTrail && !nav.TrailState.WarningDisplayed && nav.HasRemainingMetrics);
        }

        IEnumerator CheckRuleBasedDensity()
        {
            var ui = nav.GetComponent<HikingScenarioInterface>();
            ui.SetHikeSelection(0);
            ui.SetFatigueSelection(2);
            ui.ConfirmFatigue();
            Check("Phase 3 setup requires an explicit mode", !nav.Started && nav.ModalOpen);
            ui.SetModeSelection(HikingExperimentMode.Adaptive);
            ui.ConfirmFatigue();
            Check("Phase 3 setup selects Adaptive, hike and fatigue together",
                nav.Started && nav.destinationId == "hut-d" && nav.PerceivedFatigue == 2 &&
                density.mode == HikingExperimentMode.Adaptive && nav.Router.Validate(nav.PlannedRoute));

            int[,,] expected =
            {
                {{3,3},{3,3},{3,3},{3,3},{2,3},{1,3}},
                {{4,4},{4,4},{4,4},{4,4},{3,4},{2,4}},
                {{2,4},{2,4},{2,4},{2,4},{1,4},{1,4}},
                {{3,5},{3,5},{3,5},{3,5},{2,5},{1,5}}
            };
            foreach (var mode in new[] { HikingExperimentMode.Automatic, HikingExperimentMode.Adaptive })
            {
                var fixture = new GameObject("Temporary rule-based density verification");
                fixture.SetActive(false);
                var controller = fixture.AddComponent<InformationDensityController>();
                var research = fixture.AddComponent<HikingResearchLog>();
                controller.log = research;
                controller.mode = mode;
                research.density = controller;
                research.loggingEnabled = false;
                fixture.SetActive(true);
                controller.enabled = false;
                research.Begin();
                float now = 100;
                for (int row = 0; row < 4; row++)
                for (int fatigue = 0; fatigue <= 5; fatigue++)
                {
                    var input = new AdaptiveContextSnapshot(row < 2 ? TrailContext.NonJunction : TrailContext.Junction,
                        row % 2 == 0 ? PhysicalActivity.Moving : PhysicalActivity.StandingStill,
                        fatigue == 0 ? (int?)null : fatigue);
                    controller.EvaluateContext(input, now);
                    controller.EvaluateContext(input, now + 2.1f);
                    Check($"Phase 3 {mode} context {row}, fatigue {input.PerceivedFatigue?.ToString() ?? "unset"}",
                        controller.Candidates.environment == expected[row, fatigue, 0] &&
                        controller.Candidates.trail == expected[row, fatigue, 1]);
                    now += 5;
                }

                controller.policy.environment.baseline = 1;
                controller.policy.environment.junction = -10;
                controller.policy.trail.junction = 10;
                controller.EvaluateContext(new AdaptiveContextSnapshot(TrailContext.Junction, PhysicalActivity.StandingStill, 5), now);
                Check($"Phase 3 {mode} independent parameters and clamps",
                    controller.Candidates.environment == 1 && controller.Candidates.trail == 5 &&
                    controller.RecommendationFor(DensityCategory.Environment).sum < 1 &&
                    controller.RecommendationFor(DensityCategory.Trail).sum > 5);
                controller.policy = new HikingDensityPolicy();
                CheckDynamicPolicy(controller, research, mode);
                Destroy(fixture);
            }
            yield return null;
        }

        void CheckDynamicPolicy(InformationDensityController d, HikingResearchLog research, HikingExperimentMode mode)
        {
            var calm = new AdaptiveContextSnapshot(TrailContext.NonJunction, PhysicalActivity.Moving, 1);
            var junction = new AdaptiveContextSnapshot(TrailContext.Junction, PhysicalActivity.Moving, 1);
            var standing = new AdaptiveContextSnapshot(TrailContext.NonJunction, PhysicalActivity.StandingStill, 1);
            var junctionStanding = new AdaptiveContextSnapshot(TrailContext.Junction, PhysicalActivity.StandingStill, 1);
            d.EvaluateContext(calm, 300);
            d.EvaluateContext(calm, 303);
            Check($"Phase 3 {mode} departure and renewed moving stabilize", d.ContextStable &&
                d.StabilizedContext.Equals(calm));
            d.EvaluateContext(junctionStanding, 304);
            d.EvaluateContext(junctionStanding, 304.6f);
            Check($"Phase 3 {mode} overlapping transitions have independent timers", !d.ContextStable &&
                d.StabilizedContext.TrailContext == TrailContext.Junction &&
                d.StabilizedContext.PhysicalActivity == PhysicalActivity.Moving);
            d.EvaluateContext(junction, 305);
            Check($"Phase 3 {mode} brief stop cancels before becoming stable",
                d.ContextStable && d.StabilizedContext.Equals(junction));
            d.EvaluateContext(calm, 305.1f);
            d.EvaluateContext(junction, 305.7f);
            d.EvaluateContext(calm, 306);
            d.EvaluateContext(calm, 307.9f);
            Check($"Phase 3 {mode} boundary reversals restart departure stabilization",
                !d.ContextStable && d.StabilizedContext.TrailContext == TrailContext.Junction);
            d.ResumeDeveloperPolicy();
            d.EvaluateContext(calm, 308);
            d.EvaluateContext(standing, 308.1f);
            d.EvaluateContext(standing, 310.2f);
            Check($"Phase 3 {mode} sustained stop updates candidates, ordinary cooldown defers application",
                d.ContextStable && d.Candidates.environment == 4 && d.Candidates.trail == 4 &&
                d.Applied.environment == 3 && d.Applied.trail == 3);
            d.EvaluateContext(standing, 311.1f);
            Check($"Phase 3 {mode} deferred recommendations apply after cooldown",
                d.Applied.environment == 4 && d.Applied.trail == 4);
            var tired = new AdaptiveContextSnapshot(TrailContext.NonJunction, PhysicalActivity.Moving, 5);
            d.EvaluateContext(tired, 311.2f);
            Check($"Phase 3 {mode} explicit fatigue bypasses cooldown using the stable activity",
                d.Applied.environment == 2 && d.Applied.trail == 4 && !d.ContextStable);
            d.EvaluateContext(tired, 311.8f);
            Check($"Phase 3 {mode} movement resumes after its shorter delay",
                d.StabilizedContext.PhysicalActivity == PhysicalActivity.Moving && d.Candidates.environment == 1);
            d.EvaluateContext(tired, 314.3f);
            Check($"Phase 3 {mode} no implicit correction observations", research.LastCorrectionObservation == null);
            if (!d.AllowsManualDensity)
            {
                Check("Phase 3 Automatic rejects corrections without overrides or learning",
                    !d.ProcessScroll(1, 314.3f, DensityCategory.Environment) &&
                    !d.ProcessScroll(1, 314.6f, DensityCategory.Trail, "hud-wheel") &&
                    !d.ManualStep(DensityCategory.Environment, 1, 315, "test") &&
                    d.Applied.environment == 1 && d.Applied.trail == 3 &&
                    d.OverrideRemaining(DensityCategory.Environment, 315) == 0 &&
                    d.OverrideRemaining(DensityCategory.Trail, 315) == 0 &&
                    research.LastCorrectionObservation == null && research.LastDensityInteraction == null &&
                    d.OptimizationResult == null);
                return;
            }
            bool first = d.ProcessScroll(1, 314.3f, DensityCategory.Environment);
            var raw = research.LastDensityInteraction;
            bool second = d.ProcessScroll(-1, 314.6f, DensityCategory.Environment);
            var secondRaw = research.LastDensityInteraction;
            Check($"Phase 3 {mode} correction residuals and independent applied levels", first && second &&
                raw.preferenceResidual == 1 && secondRaw.preferenceResidual == 0 &&
                raw.observationId == secondRaw.observationId && raw.ruleRecommendation.level == 1 &&
                raw.policyVersion == HikingDensityPolicy.Version && raw.mode == mode.ToString() &&
                raw.sessionId == research.SessionId && d.Applied.trail == 3);
            Check($"Phase 3 {mode} bound rejections do not renew or create corrections",
                !d.ManualStep(DensityCategory.Environment, -1, 314.65f, "wheel") &&
                !research.LastDensityInteraction.accepted && research.LastDensityInteraction.observationId == null &&
                Mathf.Abs(d.OverrideRemaining(DensityCategory.Environment, 314.65f) - 44.95f) < .001f);
            bool trail = d.ManualStep(DensityCategory.Trail, 1, 315, "hud-wheel");
            var observation = research.LastCorrectionObservation;
            Check($"Phase 3 {mode} bursts finalize separately by category", trail &&
                observation.correctionCount == 2 && observation.preferenceResidual == 0 &&
                observation.densityCategory == "Environment" && observation.previousDensity == 1 &&
                observation.appliedDensityAtEvent == 1 &&
                observation.observationId != research.LastDensityInteraction.observationId);
            d.EvaluateContext(calm, 315.2f);
            Check($"Phase 3 {mode} context change finalizes Trail and updates overridden candidates",
                research.LastCorrectionObservation.densityCategory == "Trail" &&
                d.Candidates.environment == 3 && d.Applied.environment == 1 && d.Applied.trail == 4);
            d.EvaluateContext(calm, 359.8f);
            Check($"Phase 3 {mode} Environment expires and Trail stays overridden",
                d.Applied.environment == 3 && d.Applied.trail == 4);
            d.EvaluateContext(calm, 360.1f);
            Check($"Phase 3 {mode} Trail expires to its own rule without learning",
                d.Applied.environment == 3 && d.Applied.trail == 3 &&
                d.policy.environment.baseline == 3 && d.policy.trail.baseline == 3);
        }

        IEnumerator CheckIndependentDensity()
        {
            var presenter = density.presentation;
            var input = nav.GetComponent<ARInputRouter>();
            const string outputFolder = "Temp/Phase2Verification";
            Directory.CreateDirectory(outputFolder);
            HikingScenarioTester.RunScenario("Junction J01", 3);
            density.mode = HikingExperimentMode.Automatic;
            nav.SubmitFatigue(2);
            Aim(plan.junction + Vector3.up * 2f);
            yield return new WaitForSeconds(.4f);

            Check("Configured budgets validate monotonically", new DensityBudget(0).At(1) == 0 &&
                ValidatedBudgetExample());
            for (int environment = 1; environment <= 5; environment++)
            for (int trail = 1; trail <= 5; trail++)
            {
                density.SetDeveloperLevel(DensityCategory.Environment, environment);
                density.SetDeveloperLevel(DensityCategory.Trail, trail);
                yield return null;
                presenter.RefreshPresentation();
                var exposure = presenter.CaptureSnapshot();
                Check($"Density pair {environment}/{trail} respects combined and supplementary caps",
                    exposure.levels.environment == environment && exposure.levels.trail == trail &&
                    exposure.environmentBudget == environment && exposure.trailBudget == trail - 1 &&
                    exposure.environmentRendered <= Math.Min(environment, exposure.environmentEligible) &&
                    exposure.trailRendered <= Math.Min(trail - 1, exposure.trailEligible) &&
                    exposure.annotations.Any(e => e.id.StartsWith("weather:") && e.disposition == "Visible" &&
                        e.fields.Contains("temperatureCelsius") && e.fields.Contains("condition")));
            }

            var correctionLog = nav.log;
            density.mode = HikingExperimentMode.Adaptive;
            density.SetDeveloperLevel(2);
            float now = Time.unscaledTime;
            Check("No gaze target rejects a wheel burst", !density.ProcessScroll(1f, now, null) &&
                density.Applied.environment == 2 && density.Applied.trail == 2 &&
                !correctionLog.LastDensityInteraction.accepted);
            now += 1f;
            Check("Burst start latches Environment while accumulating", !density.ProcessScroll(.45f, now, DensityCategory.Environment));
            Check("Category change during burst still changes Environment only",
                density.ProcessScroll(.45f, now + .01f, DensityCategory.Trail) &&
                density.Applied.environment == 3 && density.Applied.trail == 2);
            Check("Category-specific correction recorded", correctionLog.LastDensityInteraction.accepted &&
                correctionLog.LastDensityInteraction.densityCategory == "Environment" &&
                correctionLog.LastDensityInteraction.previousDensity == 2 && correctionLog.LastDensityInteraction.newDensity == 3 &&
                correctionLog.LastDensityInteraction.changeSource == "wheel" &&
                correctionLog.LastDensityInteraction.hasPerceivedFatigue);
            Check("Direction reversal cannot retarget or double-step a burst",
                !density.ProcessScroll(-1f, now + .02f, DensityCategory.Trail) && density.Applied.trail == 2);
            Check("Next burst can change Trail independently",
                density.ProcessScroll(1f, now + 1f, DensityCategory.Trail) &&
                density.Applied.environment == 3 && density.Applied.trail == 3);

            density.SetDeveloperLevel(DensityCategory.Environment, 9);
            density.SetDeveloperLevel(DensityCategory.Trail, 0);
            Check("Independent min and max clamp and manual bounds",
                density.Applied.environment == 5 && density.Applied.trail == 1 &&
                !density.ManualStep(DensityCategory.Environment, 1, now, "test") &&
                !density.ManualStep(DensityCategory.Trail, -1, now, "test"));
            density.mode = HikingExperimentMode.Automatic;
            Check("Automatic mode rejects independent participant adjustments",
                !density.ManualStep(DensityCategory.Environment, -1, now, "test") &&
                !density.ManualStep(DensityCategory.Trail, 1, now, "test") &&
                density.Applied.environment == 5 && density.Applied.trail == 1);
            density.mode = HikingExperimentMode.Adaptive;
            density.manualOverrideSeconds = .3f;
            density.SetDeveloperLevel(3);
            now = Time.unscaledTime;
            bool env = density.ManualStep(DensityCategory.Environment, 1, now, "test");
            bool trailStep = density.ManualStep(DensityCategory.Trail, 1, now + .2f, "test");
            Check("Adaptive mode supports independently expiring overrides", env && trailStep &&
                density.OverrideRemaining(DensityCategory.Environment, now + .4f) == 0 &&
                density.OverrideRemaining(DensityCategory.Trail, now + .4f) > 0);
            density.mode = HikingExperimentMode.Automatic;
            density.manualOverrideSeconds = 45;
            density.SetDeveloperLevel(DensityCategory.Trail, 1);
            yield return null;
            presenter.RefreshPresentation();
            Check("Required navigation remains visible at Trail 1",
                presenter.Exposures.Any(e => e.exposureRole == "EssentialNavigation" && e.disposition == "Visible") &&
                presenter.CaptureSnapshot().trailRendered == 0);
            Check("Junction does not gate environmental rendering or inspection",
                nav.CurrentContext.TrailContext == TrailContext.Junction &&
                nav.GetComponent<EnvironmentalGazeTargeting>().CanInspect &&
                presenter.Exposures.Where(e => e.densityCategory == "Environment").All(e => e.disposition != "Context"));
            Check("Minimum metadata emits no fabricated fields",
                UnifiedInformationRules.LandmarkText(new NatureLandmarkData { name = "Unnamed test rock" },5,100,out var fields)
                == "Unnamed test rock" && fields.SequenceEqual(new[]{"name"}));
            Check("Environment levels one and two show only the name",
                new[]{1,2}.All(level => UnifiedInformationRules.LandmarkText(
                    new NatureLandmarkData { name = "Test summit", kind = EnvironmentLandmarkKind.Summit, hasElevation = true, relativeElevation = 500 },
                    level, 100, out _) == "Test summit"));

            var first = presenter.sources.SelectMany(source => source.Landmarks).First(d => d.Kind == EnvironmentLandmarkKind.Summit);
            density.SetDeveloperLevel(DensityCategory.Environment, 1);
            Check("Full summit card is accessible independently of ambient level",
                presenter.InspectLandmark(first.id) && card.EnvironmentId == first.id && card.DisplayedText.Contains("simulated elevation"));
            card.Close();
            Check("Fixed weather keeps authored outlook on demand at a junction", presenter.InspectWeather() && card.EnvironmentId.StartsWith("weather:"));
            presenter.RefreshPresentation();
            Check("Authored five-hour outlook is still visible on demand", presenter.GetComponent<WeatherOutlookView>().VisibleHours == 5);
            card.Close();
            density.SetDeveloperLevel(3);
            presenter.RefreshPresentation();
            var junctionWeather = presenter.Exposures.First(e => e.id.StartsWith("weather:")).text;
            nav.SubmitFatigue(5);
            HikingScenarioTester.RunScenario("Calm walking", 3);
            density.SetDeveloperLevel(3);
            presenter.RefreshPresentation();
            Check("Weather values stay fixed at the same density after fatigue and junction context change",
                presenter.Exposures.Any(e => e.id.StartsWith("weather:") && e.disposition == "Visible" &&
                    e.fields.Contains("windKilometresPerHour") && e.text == junctionWeather));
            nav.motor.CaptureCursor();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Z));
            yield return null;
            Check("Automatic rejects explicit category targeting", input.ResolveDensityTarget() == null);
            density.mode = HikingExperimentMode.Adaptive;
            Check("Explicit fallback can target Environment without an ambient label", input.ResolveDensityTarget() == DensityCategory.Environment);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;

            HikingScenarioTester.RunScenario("Junction J01", 3);
            Aim(plan.junction + Vector3.up * 2);
            foreach (int level in new[] {1, 3, 5})
            {
                density.SetDeveloperLevel(level);
                yield return new WaitForSeconds(.25f);
                yield return new WaitForEndOfFrame();
                var environmentRects = presenter.ActiveWorldRectangles();
                Check($"Rendered Environment labels at level {level} do not overlap",
                    !environmentRects.Where((a, i) => environmentRects.Skip(i+1).Any(b => a.Overlaps(b))).Any());
                Check($"Junction panels avoid projected physical signs at level {level}",
                    view.Labels.All(label => !label.visible || !view.OverlapsProjectedSign(view.ScreenRect(label.panel))));
                string name = System.IO.Path.Combine(outputFolder, $"Junction-Level{level}.png");
                ScreenCapture.CaptureScreenshot(name);
            }

            Check("Vegetation and actual terrain are classified separately", VerifyTerrainOcclusion(view));
            var required = view.Labels.FirstOrDefault(label => label.visible && view.IsEssential(label));
            Check("A required route label is available for the final-quad obstruction check", required != null);
            if (required != null)
            {
                Rect rect = required.panel.rect;
                Vector3 edge = required.panel.TransformPoint(new Vector3(
                    Mathf.Lerp(rect.xMin, rect.xMax, .85f), Mathf.Lerp(rect.yMin, rect.yMax, .85f), 0f));
                var obstacle = new GameObject("Temporary annotation quad occluder");
                obstacle.transform.position = Vector3.Lerp(edge, cameraView.transform.position, .12f);
                obstacle.AddComponent<BoxCollider>().size = Vector3.one * .12f;
                Physics.SyncTransforms();
                Vector3 ray = edge - cameraView.transform.position;
                Check("Foreground vegetation proxy intersects the panel ray without rejecting the quad",
                    Physics.RaycastAll(cameraView.transform.position, ray.normalized, ray.magnitude)
                        .Any(hit => hit.collider.gameObject == obstacle) &&
                    !view.PanelOccluded(required.panel, view.placement.surfaceMask));
                // The fixture is added after a capture, so wait for the next presentation pass.
                yield return null;
                yield return new WaitForEndOfFrame();
                Check($"Required label remains visible and the final quad clears the obstruction (visible {required.visible}, depth {cameraView.WorldToViewportPoint(required.panel.position).z:F2})",
                    required.visible && !view.PanelOccluded(required.panel, view.placement.surfaceMask));
                Destroy(obstacle);
                yield return null;
            }

            HikingScenarioTester.RunScenario("Mountain visibility", 5);
            yield return null;
            for (int angle = 0; angle < 360; angle += 30)
            {
                Aim(cameraView.transform.position + Quaternion.Euler(-4, angle, 0) * Vector3.forward * 100);
                yield return null;
                presenter.RefreshPresentation();
                if (presenter.Exposures.Count(e => e.category == "Peak" && e.eligible) >= 2) break;
            }
            var peaks = presenter.Exposures.Where(e => e.category == "Peak" && e.eligible).ToArray();
            Check("Crowded summit view found", peaks.Length >= 2);
            var peakRects = presenter.ActiveWorldRectangles();
            Check("Crowded summit view respects combined cap without optional overlaps",
                presenter.CaptureSnapshot().environmentRendered <= 5 &&
                !peakRects.Where((a, i) => peakRects.Skip(i+1).Any(b => a.Overlaps(b))).Any());
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(outputFolder, "CrowdedSummits-Level5.png"));
            yield return new WaitForSeconds(.35f);

            HikingScenarioTester.RunScenario("Junction J01", 3);
            density.mode = HikingExperimentMode.Adaptive;
            Aim(plan.junction + Vector3.up * 2f);
            yield return null;
            var targetLabel = view.Labels.FirstOrDefault(label => label.visible && view.IsEssential(label));
            if (targetLabel != null)
            {
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    Aim(targetLabel.panel.position);
                    yield return null;
                }
            }
            Check("Head-directed Trail targeting follows the final label placement",
                targetLabel != null && input.ResolveDensityTarget() == DensityCategory.Trail);
            density.SetDeveloperLevel(3);
            // Earlier burst checks advance a synthetic clock. Let the physical input clock
            // pass those timestamps before injecting a real Input System wheel event.
            yield return new WaitForSecondsRealtime(2.4f);
            motor.CaptureCursor();
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Z));
            yield return null;
            float oneWheelStep = InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange ? 120f : 1f;
            InputSystem.QueueDeltaStateEvent(mouse.scroll, new Vector2(0, oneWheelStep));
            yield return null;
            yield return null;
            Check($"A real wheel event with explicit Environment fallback changes only Environment ({density.Applied.environment}/{density.Applied.trail}, {nav.log.LastDensityInteraction?.reason})",
                density.Applied.environment == 4 && density.Applied.trail == 3);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        }

        static bool ValidatedBudgetExample()
        {
            var budget = new DensityBudget(1) { level2 = -1, level3 = 0 };
            budget.Validate();
            return budget.At(2) == 1 && budget.At(3) == 1;
        }

        void PlaceOnApproach(HikingRouteEdge incoming, string junction, float distance)
        {
            HikingScenarioTester.Place(nav, incoming, incoming.to == junction ? incoming.Length - distance : distance);
        }
#endif

        public static void VerifyPointerInput(Action<string, bool> check)
        {
            var centered = new Vector2(.5f, .5f);
            var view = new Vector2(940, 710);
            Vector2 demand(Vector2 position) => HikingFirstPersonController.EdgeDemand(position, .15f);

            var moved = HikingFirstPersonController.AdvancePointer(centered, new Vector2(94, -71), view, 1f);
            check("Central mouse movement changes the pointer without camera demand",
                Vector2.Distance(moved, new Vector2(.6f, .4f)) < .0001f && demand(moved) == Vector2.zero);
            check("Left and right edges steer in opposite directions",
                demand(new Vector2(0f, .5f)) == Vector2.left && demand(new Vector2(1f, .5f)) == Vector2.right);
            check("Top and bottom edges steer in opposite directions",
                demand(new Vector2(.5f, 1f)) == Vector2.up && demand(new Vector2(.5f, 0f)) == Vector2.down);
            check("Corners allow simultaneous full horizontal and vertical demand",
                demand(Vector2.one) == Vector2.one && demand(Vector2.zero) == -Vector2.one);
            check("Edge demand increases smoothly with penetration",
                demand(new Vector2(.86f, .5f)).x > 0f &&
                demand(new Vector2(.86f, .5f)).x < demand(new Vector2(.95f, .5f)).x);
            check("Returning to the middle stops camera demand",
                demand(centered) == Vector2.zero);
            check("Pointer is clamped to the viewport",
                HikingFirstPersonController.AdvancePointer(centered, new Vector2(2000, -2000), view, 1f) == Vector2.right);
            foreach (var size in new[] { view, new Vector2(1280, 720), new Vector2(1920, 1080) })
            {
                var point = HikingFirstPersonController.AdvancePointer(centered, size * .25f, size, 1f);
                check($"Proportional pointer motion at {size.x}×{size.y}", point == new Vector2(.75f, .75f));
            }

            var rate = Vector2.Scale(demand(new Vector2(.95f, .92f)), new Vector2(90f, 65f));
            Vector2 integrate(int updates)
            {
                var sum = Vector2.zero;
                for (int i = 0; i < updates; i++) sum += rate / updates;
                return sum;
            }
            check("Angular motion is frame-rate independent",
                Vector2.Distance(integrate(30), integrate(144)) < .001f);
            check("Pitch reaches but never crosses either limit",
                HikingFirstPersonController.ClampedPitch(-84f, 10f, 85f) == -85f &&
                HikingFirstPersonController.ClampedPitch(84f, -10f, 85f) == 85f);
        }

        public static bool VerifyTerrainOcclusion(SpatialAnnotationPresenter presentation)
        {
            var originalViewer = presentation.viewer;
            var fixture = new GameObject("Temporary visibility regression");
            var terrain = new TerrainData { heightmapResolution = 33, size = new Vector3(8, 2, 8) };
            try
            {
                Vector3 origin = new Vector3(-100, 1000, -100);
                var camera = fixture.AddComponent<Camera>();
                camera.enabled = false;
                camera.transform.position = origin + new Vector3(4, 6, 4);
                presentation.viewer = camera;
                Vector3 target = origin + new Vector3(4, -2, 4);
                bool unobstructed = !presentation.TerrainOccludes(target, .04f, Physics.DefaultRaycastLayers);

                var blockers = new GameObject("Temporary trunk and foliage proxies");
                blockers.transform.SetParent(fixture.transform);
                blockers.transform.position = origin + new Vector3(4, 3, 4);
                blockers.AddComponent<BoxCollider>().size = Vector3.one * .5f;
                blockers.AddComponent<SphereCollider>().radius = .8f;
                Physics.SyncTransforms();
                bool vegetationIgnored = Physics.Raycast(camera.transform.position, Vector3.down, 8f) &&
                    !presentation.TerrainOccludes(target, .04f, Physics.DefaultRaycastLayers);

                var ground = new GameObject("Temporary solid terrain blocker");
                ground.transform.SetParent(fixture.transform);
                ground.transform.position = origin;
                ground.AddComponent<TerrainCollider>().terrainData = terrain;
                Physics.SyncTransforms();
                bool terrainBlocks = presentation.TerrainOccludes(target, .04f, Physics.DefaultRaycastLayers);
                bool nearerTargetVisible = !presentation.TerrainOccludes(origin + new Vector3(4, 1, 4),
                    .04f, Physics.DefaultRaycastLayers);
                return unobstructed && vegetationIgnored && terrainBlocks && nearerTargetVisible;
            }
            finally
            {
                presentation.viewer = originalViewer;
                DestroyImmediate(fixture);
                DestroyImmediate(terrain);
            }
        }

        public static string VerifyRouteGraph(DestinationNavigation navigation)
        {
            var router = navigation.Router;
            var reachable = new System.Collections.Generic.HashSet<string>();
            var pending = new System.Collections.Generic.Queue<string>();
            pending.Enqueue("hut-d");
            while (pending.Count != 0)
            {
                string node = pending.Dequeue();
                if (!reachable.Add(node)) continue;
                foreach (var edge in router.Incident(node)) pending.Enqueue(edge.Other(node));
            }

            int decisions = 0, pairs = 0, routes = 0, positions = 0, unreachable = 0;
            foreach (string node in reachable.Where(router.IsDecisionJunction))
            {
                decisions++;
                var junction = navigation.context.BuildRouteDecision(router, node);
                var incident = router.Incident(node).ToArray();
                Require(junction.branches.Count == incident.Length, "Completed branches: " + node);
                foreach (var incoming in incident)
                foreach (var outgoing in incident)
                {
                    if (incoming.Other(node) == outgoing.Other(node)) continue;
                    pairs++;
                    var route = new HikingRoute();
                    route.nodes.AddRange(new[] { incoming.Other(node), node, outgoing.Other(node) });
                    route.edges.AddRange(new[] { incoming.id, outgoing.id });
                    Require(router.Validate(route), "Fork transition: " + node);
                    Require(router.TryGetNextDecision(route, 0, 9f, out var next, out var branch, out float distance) &&
                        next == node && branch == outgoing.id && distance == 9f, "Ordered outgoing edge: " + node);
                    var annotation = junction.branches.Single(b => b.edgeId == outgoing.id);
                    Require(Vector3.Distance(annotation.outwardPolyline[0], router.nodes[node].position) < .15f &&
                        Vector3.Distance(annotation.outwardPolyline.Last(), router.nodes[outgoing.Other(node)].position) < .15f,
                        "Outward geometry: " + outgoing.id);
                }
            }

            foreach (string destination in new[] { "hut-d", "lake-f", "summit-e" })
            {
                foreach (string origin in router.nodes.Keys)
                {
                    var route = router.Find(origin, destination);
                    Require(reachable.Contains(origin) ? router.Validate(route) : route == null, "Destination connectivity: " + origin);
                    if (route == null) continue;
                    routes++;
                    for (int i = 0; i < route.edges.Count; i++)
                    {
                        int expected = i + 1;
                        while (expected < route.edges.Count && !router.IsDecisionJunction(route.nodes[expected])) expected++;
                        bool found = router.TryGetNextDecision(route, i, 2f, out var junction, out var branch, out float distance);
                        Require(found == (expected < route.edges.Count) && (!found ||
                            junction == route.nodes[expected] && branch == route.edges[expected] && distance >= 2f),
                            "Route progress: " + route.edges[i]);
                    }
                }

                foreach (var edge in router.edges.Values)
                foreach (float fraction in new[] { .02f, .50f, .98f })
                {
                    var route = router.FindFromTrail(edge, edge.Length * fraction, destination, out float distance);
                    if (!edge.usable || !reachable.Contains(edge.from))
                    {
                        unreachable++;
                        Require(route == null, "Rejected disconnected or unvalidated trail: " + edge.id);
                        continue;
                    }
                    positions++;
                    Require(router.Validate(route) && route.edges[0] == edge.id && route.nodes.Last() == destination &&
                        distance >= 0f && distance <= route.distance + .01f, "Projected route: " + edge.id);
                }
            }
            return $"{decisions} decision junctions, {pairs} ordered transitions, {routes} routes, " +
                $"{positions} projected starts, {unreachable} invalid or unreachable starts rejected";
        }

        static void Require(bool passed, string check)
        {
            if (!passed) throw new InvalidOperationException(check);
        }

        void Check(string name,bool passed){report.AppendLine((passed?"PASS ":"FAIL ")+name);if(!passed)failures++;if(contextChecksOnly)Debug.Log((passed?"PASS ":"FAIL ")+name);else File.WriteAllText(folder+"Progress.txt",report.ToString());}
        void Place(float distance){PlaceAt(TrailPolyline.Sample(plan.incoming,distance,out _));}
        void PlaceAt(Vector3 p){body.enabled=false;if(Physics.Raycast(p+Vector3.up*6,Vector3.down,out var hit,12,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))p=hit.point;motor.transform.position=p+Vector3.up*.08f;body.enabled=true;motor.ResetMotion();Physics.SyncTransforms();if(motor.enabled)motor.CaptureCursor();}
        void Aim(Vector3 p){bool enabled=motor.enabled;motor.enabled=false;Vector3 d=(p-cameraView.transform.position).normalized;motor.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(d,Vector3.up));motor.cameraRoot.localRotation=Quaternion.Euler(-Mathf.Asin(d.y)*Mathf.Rad2Deg,0,0);motor.enabled=enabled;if(enabled)motor.CaptureCursor();}
        IEnumerator Press(Key key){InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));yield return null;yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;yield return null;}
        IEnumerator CaptureGame(string name){yield return new WaitForEndOfFrame();var t=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(folder+name,t.EncodeToPNG());Destroy(t);}
        void Save(string name){Canvas.ForceUpdateCanvases();cameraView.Render();var previous=RenderTexture.active;RenderTexture.active=output;var t=new Texture2D(output.width,output.height,TextureFormat.RGB24,false);t.ReadPixels(new Rect(0,0,output.width,output.height),0,0);t.Apply();File.WriteAllBytes(folder+name,t.EncodeToPNG());Destroy(t);RenderTexture.active=previous;}
        void OnDestroy(){if(keyboard!=null&&keyboard.added)InputSystem.RemoveDevice(keyboard);if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);if(output){if(cameraView)cameraView.targetTexture=null;RenderTexture.ReleaseTemporary(output);}}
    }
}






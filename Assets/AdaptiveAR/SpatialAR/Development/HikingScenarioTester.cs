#if UNITY_EDITOR
using System;
using System.Linq;
using AdaptiveAR.Spatial;
using AdaptiveAR.Exploration;
using UnityEditor;
using UnityEngine;
namespace AdaptiveAR.SpatialEditor
{
    public sealed class HikingScenarioTester:EditorWindow
    {
        string status="Enter Play Mode, then select a real trail scenario.";int level=3,reportFatigue=2;Vector2 scroll;
        void OnInspectorUpdate(){Repaint();}
        [MenuItem("Adaptive AR/Developer Scenario Tester")]
        public static void Open(){var window=GetWindow<HikingScenarioTester>("AR Scenario Tester");window.minSize=new Vector2(430,650);window.Show();window.Focus();}
        [MenuItem("Window/Adaptive AR/Scenario Tester")]
        static void OpenFromWindow(){Open();}
        void OnGUI()
        {
            GUILayout.Label("Adaptive AR · Scenario Tester",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(EditorApplication.isPlaying?"PLAY MODE · Actions below affect this development session only. Restart Play for participant research.":"Play Mode is required. This is an Editor window, not an in-game participant panel.",MessageType.Info);
            if(!EditorApplication.isPlaying){if(GUILayout.Button("Enter Play Mode",GUILayout.Height(30)))EditorApplication.isPlaying=true;}
            scroll=GUILayout.BeginScrollView(scroll);
            var nav=UnityEngine.Object.FindFirstObjectByType<DestinationNavigation>();var density=nav?nav.GetComponent<InformationDensityController>():null;
            GUI.enabled=EditorApplication.isPlaying&&density;
            if (density && EditorApplication.isPlaying)
            {
                var mode = (HikingExperimentMode)EditorGUILayout.EnumPopup("Game mode", density.mode);
                if (mode != density.mode)
                {
                    nav.log.DeveloperEventScope = true;
                    density.mode = mode;
                    nav.log.Record("DEVELOPER_MODE_SELECTION", mode.ToString());
                }
                foreach (var category in InformationDensityController.Categories)
                {
                    int current = density.LevelFor(category);
                    int next = EditorGUILayout.IntSlider("Active " + category, current, 1, 5);
                    if (next != current)
                    {
                        nav.log.DeveloperEventScope = true;
                        density.SetDeveloperLevel(category, next);
                    }
                }
            }
            else level=EditorGUILayout.IntSlider("Scenario density",level,1,5);
            if(density&&EditorApplication.isPlaying){DrawAdaptationInspector(nav,density);reportFatigue=EditorGUILayout.IntSlider("Fatigue (1 none; 5 extreme)",reportFatigue,1,5);if(GUILayout.Button("Submit development check-in")){nav.log.DeveloperEventScope=true;nav.SubmitFatigue(reportFatigue);density.TickPolicy();}foreach(string demo in new[]{"Low fatigue","High fatigue","Junction priority","Off-trail priority"})if(GUILayout.Button("Adaptation · "+demo))RunAdaptationScenario(demo);}
            if(GUILayout.Button("Reset to questionnaire",GUILayout.Height(28)))RunScenario("Initial questionnaire",level);
            foreach(string scenario in new[]{"Calm walking","Junction J01","Longer route selection","Route alternative offer","Fatigue checkpoint","Route deviation","Destination arrival","Mountain visibility","Nature visibility","Weather visibility","Peak detail card","Nature detail card","Weather detail card","Automatic adaptation","Adaptive correction and override"})if(GUILayout.Button(scenario,GUILayout.Height(27)))try{RunScenario(scenario,level);status="Prepared: "+scenario;}catch(Exception e){status=e.Message;}GUILayout.EndScrollView();GUI.enabled=true;GUILayout.Label(status,EditorStyles.wordWrappedLabel);
        }
        public static void SetDensity(InformationDensityController density,int level){density.log.DeveloperEventScope=true;density.SetDeveloperLevel(level);}
        public static void DrawAdaptationInspector(DestinationNavigation nav, InformationDensityController density)
        {
            GUILayout.Label("Adaptation inspector · development only", EditorStyles.boldLabel);
            var context = nav.CurrentContext;
            EditorGUILayout.LabelField("Trail context", context.TrailContext == TrailContext.Junction ? "Junction" : "Non-junction");
            EditorGUILayout.LabelField("Junction measurements", $"Route {nav.DistanceToNextJunction:F1} m · active {nav.context.Current?.id ?? "none"} · local arc {(nav.context.Current != null ? nav.context.TrailDistance.ToString("F1") + " m" : "—")}");
            EditorGUILayout.LabelField("Last trail transition", $"{nav.LastTrailContextTransition} · {nav.LastTrailContextTransitionTime:F1} s");
            EditorGUILayout.LabelField("Physical activity", context.PhysicalActivity == AdaptiveAR.Exploration.PhysicalActivity.Moving ? "Moving" : "Standing still");
            EditorGUILayout.LabelField("Horizontal speed", $"{nav.motor.MeasuredHorizontalSpeed:F2} m/s · smoothed {nav.motor.SmoothedHorizontalSpeed:F2} m/s");
            EditorGUILayout.LabelField("Last activity transition", $"{nav.motor.LastActivityTransition} · {nav.motor.LastActivityTransitionTime:F1} s");
            EditorGUILayout.LabelField("Perceived fatigue", context.PerceivedFatigue?.ToString() ?? "Unset");
            var stable = density.StabilizedContext;
            EditorGUILayout.LabelField("Stabilized adaptation", $"{stable.TrailContext} · {stable.PhysicalActivity} · fatigue {stable.PerceivedFatigue?.ToString() ?? "Unset"}");
            EditorGUILayout.LabelField("Detection vs. adaptation", density.ContextStable ? "Stable" : "Transition pending");
            EditorGUILayout.LabelField("Policy", $"{HikingDensityPolicy.Version} · {density.policy.configurationId}");
            EditorGUILayout.LabelField("Navigation context", density.NavigationContext);
            EditorGUILayout.LabelField("Head-directed category", density.SelectedCategory?.ToString() ?? "None");
            foreach (var category in InformationDensityController.Categories)
                EditorGUILayout.LabelField(category + " candidate / applied",
                    $"{density.Candidates.For(category)} / {density.Applied.For(category)} · budget {density.BudgetFor(category)} · override {density.OverrideRemaining(category, Time.unscaledTime):F1} s");
            var snapshot = density.presentation.CaptureSnapshot();
            EditorGUILayout.LabelField("Environment eligible / rendered", $"{snapshot.environmentEligible} / {snapshot.environmentRendered}");
            EditorGUILayout.LabelField("Supplementary Trail eligible / rendered", $"{snapshot.trailEligible} / {snapshot.trailRendered}");
            foreach (var item in snapshot.annotations)
            {
                if (item.densityCategory == null) continue;
                string result = item.disposition == "Visible" ? string.Join(", ", item.fields) : item.reason;
                EditorGUILayout.LabelField(item.id, result);
            }
            EditorGUILayout.HelpBox(density.DecisionExplanation, MessageType.None);
        }
        public static void RunAdaptationScenario(string name){var nav=UnityEngine.Object.FindFirstObjectByType<DestinationNavigation>();var d=nav.GetComponent<InformationDensityController>();d.mode=HikingExperimentMode.Automatic;RunScenario("Calm walking",3);nav.SubmitFatigue(name=="High fatigue"?5:1);if(name=="Junction priority")RunScenario("Junction J01",3);if(name=="Off-trail priority"){var e=nav.Router.edges[nav.NearestEdgeId];TrailMovementConstraint.Project(e,nav.motor.transform.position,out _,out var tangent,out _);var body=nav.motor.GetComponent<CharacterController>();for(int i=0;i<100;i++)body.Move(Vector3.Cross(Vector3.up,tangent)*.12f+Vector3.down*.12f);}d.ResumeDeveloperPolicy();nav.log.Record("DEVELOPER_ADAPTATION_SCENARIO",name);}
        public static void Place(DestinationNavigation nav,HikingRouteEdge edge,float arc)
        {
            if(edge==null||!edge.usable)throw new InvalidOperationException("Tester requires completed edge");Vector3 p=TrailPolyline.Sample(edge.points,Mathf.Clamp(arc,0,edge.Length),out Vector3 tangent);var body=nav.motor.GetComponent<CharacterController>();bool running=nav.motor.enabled;nav.motor.enabled=false;body.enabled=false;Physics.SyncTransforms();
            try{if(!Physics.Raycast(p+Vector3.up*6,Vector3.down,out var hit,12,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||!(hit.collider is TerrainCollider))throw new InvalidOperationException("No terrain under scenario");p=hit.point+Vector3.up*.08f;if(Physics.CheckCapsule(p+Vector3.up*body.radius,p+Vector3.up*(body.height-body.radius),body.radius-body.skinWidth,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))throw new InvalidOperationException("Scenario capsule is obstructed");nav.motor.transform.SetPositionAndRotation(p,Quaternion.LookRotation(Vector3.ProjectOnPlane(tangent,Vector3.up)));nav.motor.cameraRoot.localRotation=Quaternion.identity;}
            finally{body.enabled=true;nav.motor.enabled=running;nav.motor.ResetMotion();}
            var constraint=nav.motor.GetComponent<TrailMovementConstraint>();if(constraint&&!constraint.Rebind(p,body.radius))throw new InvalidOperationException("Outside a completed corridor");nav.context.Evaluate();nav.EvaluateProgress();if(running)nav.motor.CaptureCursor();
        }
        public static void RunScenario(string name,int level=3)
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter Play Mode first");var nav=UnityEngine.Object.FindFirstObjectByType<DestinationNavigation>();var density=nav.GetComponent<InformationDensityController>();nav.log.DeveloperEventScope=true;nav.log.Record("DEVELOPER_SCENARIO",name);nav.checkInEnabled=false;
            string requested=name;if(name=="Peak detail card")name="Mountain visibility";if(name=="Nature detail card")name="Nature visibility";if(name=="Weather detail card")name="Weather visibility";if(name=="Longer route selection"||name=="Route alternative offer")name="Longer route / alternative offer";if(name=="Automatic adaptation"||name=="Adaptive correction and override"){RunScenario("Junction J01",3);density.mode=name=="Automatic adaptation"?HikingExperimentMode.Automatic:HikingExperimentMode.Adaptive;nav.log.Record("DEVELOPER_MODE_SELECTION",density.mode.ToString());if(name=="Adaptive correction and override")density.ManualStep(density.Level<5?1:-1);else density.ResumeDeveloperPolicy();return;}
            var incoming=nav.Router.edges[nav.context.preferredIncomingEdgeId];string junction=nav.context.preferredJunctionId;
            if(name=="Initial questionnaire"){Place(nav,incoming,incoming.to==junction?incoming.Length-22:22);nav.ResetForDeveloper();return;}
            if(!nav.Started){Place(nav,incoming,incoming.to==junction?incoming.Length-22:22);nav.SubmitFatigue(2);}else if(nav.ModalOpen)nav.PostponeCheckIn();
            SetDensity(density,level);nav.SetDeveloperRoute(nav.Router.Find(incoming.from==junction?incoming.to:incoming.from,nav.destinationId));
            if(name=="Junction J01"||name=="Longer route / alternative offer"){Place(nav,incoming,incoming.to==junction?incoming.Length-10:10);nav.context.Evaluate();if(name.StartsWith("Longer")){var routes=nav.Router.Alternatives(junction,incoming.id,nav.destinationId);if(routes.Count<2)throw new InvalidOperationException("No real alternative");nav.ChooseBranch(routes.Last().edges[0]);if(requested=="Longer route selection")nav.ContinueSelected();else nav.RequestComparison();}return;}
            if(name=="Destination arrival"){var route=nav.PlannedRoute;var last=nav.Router.edges[route.edges.Last()];Place(nav,last,last.to==nav.destinationId?last.Length:0);nav.EvaluateProgress();return;}
            if(name=="Route deviation"){var alternative=nav.Router.Alternatives(junction,incoming.id,nav.destinationId).Last();var edge=nav.Router.edges[alternative.edges[0]];Place(nav,edge,edge.from==junction?20:edge.Length-20);return;}
            var calm=nav.Router.edges.Values.Where(e=>e.usable).Select(e=>new{edge=e,arc=TrailPolyline.Project(e.points,nav.checkInPosition,out float lateral),distance=lateral}).OrderBy(e=>e.distance).First();Place(nav,calm.edge,calm.arc);
            if(name=="Fatigue checkpoint"){nav.checkInEnabled=true;nav.OpenQuestionnaire(true);}
            if(name=="Mountain visibility"||name=="Nature visibility"){var source=nav.GetComponent<UnifiedInformationPresenter>().sources[0];var feature=source.Landmarks.Where(l=>name.StartsWith("Mountain")?l.informationCategory==InformationCategory.Peak:l.category=="Lake").OrderBy(l=>Vector3.Distance(l.position,nav.motor.transform.position)).First();if(name=="Nature visibility"){var incident=nav.Router.Incident(feature.id).FirstOrDefault();if(incident!=null)Place(nav,incident,incident.from==feature.id?Mathf.Min(25,incident.Length*.3f):Mathf.Max(0,incident.Length-25));}Aim(nav,feature.position+Vector3.up);if(requested.Contains("detail card"))nav.GetComponent<UnifiedInformationPresenter>().InspectLandmark(feature.id);}
            if(requested=="Weather detail card")nav.GetComponent<UnifiedInformationPresenter>().InspectWeather();
        }
        public static void Aim(DestinationNavigation nav,Vector3 target){bool running=nav.motor.enabled;nav.motor.enabled=false;var camera=Camera.main;Vector3 d=(target-camera.transform.position).normalized;nav.motor.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(d,Vector3.up));nav.motor.cameraRoot.localRotation=Quaternion.Euler(-Mathf.Asin(d.y)*Mathf.Rad2Deg,0,0);nav.motor.enabled=running;if(running)nav.motor.CaptureCursor();}
    }
}

#endif


#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using AdaptiveAR.Spatial;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace AdaptiveAR.SpatialEditor
{
 public sealed class DensityVisibilityCorrectionProbe:MonoBehaviour
 {
  const string Root="Assets/AdaptiveAR/SpatialAR/Reports/Milestone2D1/";DestinationNavigation nav;InformationDensityController density;UnifiedInformationPresenter info;Camera cam;StringBuilder report=new StringBuilder();int failures,checks;RenderTexture output;
  IEnumerator Start()
  {
   nav=FindFirstObjectByType<DestinationNavigation>();density=nav.GetComponent<InformationDensityController>();info=density.presentation;cam=Camera.main;nav.log.DeveloperEventScope=true;if(!nav.Started)nav.SubmitFatigue(2);nav.details.Close();density.mode=HikingExperimentMode.Automatic;
   Check("Normalized gesture threshold serialized",Mathf.Abs(density.gestureThreshold-.8f)<.001f);Check("Walking speed and corridor preserved",nav.motor.walkingSpeed==8&&nav.motor.horizontalMovementConstraint!=null);
   density.SetDeveloperLevel(2);float now=Time.unscaledTime;Check("Small wheel deltas accumulate",!density.ProcessScroll(.2f,now)&&!density.ProcessScroll(.2f,now+.01f)&&!density.ProcessScroll(.2f,now+.02f)&&density.ProcessScroll(.2f,now+.03f)&&density.Level==3);Check("Same burst cannot skip levels",!density.ProcessScroll(4,now+.04f)&&density.Level==3);Check("Manual confirmation duration",Mathf.Abs(density.ParticipantFeedbackUntil-Time.unscaledTime-1.5f)<.1f);yield return new WaitForSeconds(.4f);density.SetDeveloperLevel(5);Check("Upper density bound",!density.ProcessScroll(1,Time.unscaledTime)&&density.Level==5);yield return new WaitForSeconds(.3f);density.SetDeveloperLevel(1);Check("Lower density bound",!density.ProcessScroll(-1,Time.unscaledTime)&&density.Level==1);
   var desired=new[]{new Vector3(1500,0,700),new Vector3(800,0,1800),new Vector3(2800,0,2400)};int index=0;
   foreach(var target in desired)
   {
    var edge=nav.Router.edges.Values.Where(e=>e.usable&&e.points.Count>1).OrderBy(e=>{Vector3 p=TrailPolyline.Sample(e.points,e.Length*.5f,out _);return new Vector2(p.x-target.x,p.z-target.z).sqrMagnitude;}).First();HikingScenarioTester.Place(nav,edge,edge.Length*.5f);nav.details.Close();density.SetDeveloperLevel(3);yield return new WaitForSeconds(.3f);
    int best=-1;Quaternion bestRotation=cam.transform.rotation;for(int yaw=0;yaw<360;yaw+=15){HikingScenarioTester.Aim(nav,cam.transform.position+Quaternion.Euler(-5,yaw,0)*Vector3.forward*100);int n=Eligible().Count;if(n>best){best=n;bestRotation=cam.transform.rotation;}}
    HikingScenarioTester.Aim(nav,cam.transform.position+bestRotation*Vector3.forward*100);yield return new WaitForSeconds(.3f);info.RefreshPresentation();index++;var eligible=Eligible();var shown=Visible();report.AppendLine("Position "+index+" "+nav.motor.transform.position+" edge="+edge.id+" context="+info.ContextNow()+" eligible="+string.Join(",",eligible)+" visible="+string.Join(",",shown));
    Check("All eligible summits at trail position "+index,eligible.Count>0&&eligible.OrderBy(s=>s).SequenceEqual(shown.OrderBy(s=>s)));Save("TrailPosition"+index+"-Level3.png");
    if(index!=1)continue;
    foreach(int level in new[]{2,3,4,5}){density.SetDeveloperLevel(level);yield return new WaitForSeconds(.15f);info.RefreshPresentation();var peaks=info.Exposures.Where(e=>e.category=="Peak"&&e.disposition=="Visible").ToArray();Check("Environment budget and level " + level, info.CaptureSnapshot().environmentRendered <= level && info.CaptureSnapshot().levels.environment == level);Save("SamePosition-Level"+level+".png");}
    Check("Combined budget limits peaks and other landmarks", info.CaptureSnapshot().environmentRendered <= density.BudgetFor(DensityCategory.Environment));
    var data=info.sources[0].Landmarks.First(d=>eligible.Contains(d.id));float range=data.maximumDistance;data.maximumDistance=1;info.RefreshPresentation();Check("Distant eligible peak ignores proximity cutoff",Visible().Contains(data.id));data.maximumDistance=range;
    Vector3 direction=data.position+Vector3.up*.8f-cam.transform.position;var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);blocker.name="Temporary occlusion validation";blocker.transform.position=cam.transform.position+direction.normalized*25;blocker.transform.localScale=Vector3.one*15;Physics.SyncTransforms();info.RefreshPresentation();Check("Intervening scene geometry hides summit",info.Exposures.Any(e=>e.id==data.id&&e.disposition=="Occluded"));Destroy(blocker);yield return null;Physics.SyncTransforms();info.RefreshPresentation();Check("Summit returns after occluder removed",Visible().Contains(data.id));
    var before=Visible();Quaternion facing=cam.transform.rotation;HikingScenarioTester.Aim(nav,cam.transform.position-facing*Vector3.forward*100);yield return new WaitForSeconds(.2f);info.RefreshPresentation();Check("Free look continuously reevaluates summits",!Visible().OrderBy(s=>s).SequenceEqual(before.OrderBy(s=>s)));HikingScenarioTester.Aim(nav,cam.transform.position+facing*Vector3.forward*100);yield return new WaitForSeconds(.2f);info.RefreshPresentation();
    var gaze=nav.GetComponent<EnvironmentalGazeTargeting>();var panel=info.EnvironmentTargets.First(t=>t.data.id==data.id);UnityEditor.EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor")).Focus();for(int i=0;i<5;i++){HikingScenarioTester.Aim(nav,panel.panel.position+panel.panel.up*panel.panel.rect.height*panel.panel.localScale.x*.5f);yield return new WaitForSeconds(.15f);}Check("Offset peak label retains gaze targeting",gaze.Target?.data.id==data.id);var keyboard=InputSystem.AddDevice<Keyboard>();InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E));yield return null;yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;Check("E opens peak detail card",nav.details.EnvironmentId==data.id);nav.details.Close();InputSystem.RemoveDevice(keyboard);
   }
   HikingScenarioTester.RunScenario("Junction J01",3);yield return new WaitForSeconds(.2f);info.RefreshPresentation();Check("Junction priority retained",info.ContextNow()=="JUNCTION_DECISION"&&info.Exposures.Where(e=>e.category=="Peak"||e.category=="Nature").All(e=>e.disposition!="Context"));HikingScenarioTester.RunScenario("Calm walking",3);density.mode=HikingExperimentMode.Automatic;HikingScenarioTester.Aim(nav,cam.transform.position+Vector3.forward*100+Vector3.up*10);yield return new WaitForSeconds(.2f);info.RefreshPresentation();Check("Environmental discovery restored after junction",Visible().Count>0);Check("Weather configuration unchanged",info.weather.temperatureCelsius==12&&info.weather.windKilometresPerHour==8&&info.weather.visibilityKilometres==12);Check("Weather/nature density rules unchanged",density.BudgetFor(DensityCategory.Environment)==3);
   HikingScenarioTester.RunScenario("Route alternative offer",4);Check("Route alternatives remain graph valid",nav.ComparisonOpen&&nav.Router.Validate(nav.ShorterAlternative));nav.ContinueSelected();HikingScenarioTester.RunScenario("Fatigue checkpoint",3);Check("Check-in retained",nav.ModalOpen);nav.PostponeCheckIn();HikingScenarioTester.RunScenario("Initial questionnaire",2);Check("Pre-hike questionnaire retained",nav.ModalOpen&&!nav.Started);nav.SubmitFatigue(2);HikingScenarioTester.RunScenario("Calm walking",3);density.mode=HikingExperimentMode.Automatic;HikingScenarioTester.Aim(nav,cam.transform.position+Vector3.forward*100+Vector3.up*10);
   report.AppendLine("Assertions: "+checks+"; failures: "+failures);File.WriteAllText(Root+"RuntimeValidation.txt",report.ToString());File.WriteAllText("Temp/Milestone2D1/ValidationDone.txt",failures.ToString());Destroy(gameObject);
  }
  List<string> Eligible(){return info.sources.SelectMany(s=>s.Landmarks).Where(d=>d.informationCategory==InformationCategory.Peak&&d.available&&!string.IsNullOrWhiteSpace(d.name)).Where(d=>{Vector3 p=cam.WorldToViewportPoint(d.position);if(p.z<=0||p.x<0||p.x>1||p.y<0||p.y>1)return false;Vector3 v=d.position+Vector3.up*.8f-cam.transform.position;return !Physics.RaycastAll(cam.transform.position,v.normalized,Mathf.Max(0,v.magnitude-2),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore).Any();}).Select(d=>d.id).ToList();}
  List<string> Visible()=>info.Exposures.Where(e=>e.category=="Peak"&&e.disposition=="Visible").Select(e=>e.id).ToList();
  void Check(string name,bool ok){checks++;if(!ok)failures++;report.AppendLine((ok?"PASS ":"FAIL ")+name);File.WriteAllText(Root+"Progress.txt",report.ToString());}
  void Save(string name){var old=cam.targetTexture;output=RenderTexture.GetTemporary(1600,1000,24);cam.targetTexture=output;info.RefreshPresentation();Canvas.ForceUpdateCanvases();cam.Render();var active=RenderTexture.active;RenderTexture.active=output;var texture=new Texture2D(1600,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1600,1000),0,0);texture.Apply();File.WriteAllBytes(Root+name,texture.EncodeToPNG());Destroy(texture);RenderTexture.active=active;cam.targetTexture=old;RenderTexture.ReleaseTemporary(output);output=null;info.RefreshPresentation();}
 }
}
#endif

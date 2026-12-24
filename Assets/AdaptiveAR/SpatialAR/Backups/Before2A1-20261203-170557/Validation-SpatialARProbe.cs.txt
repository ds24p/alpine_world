using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AdaptiveAR.Exploration;
using AdaptiveAR.Spatial;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace AdaptiveAR.SpatialValidation
{
    [Serializable]public class SpatialCheckPlan{public string junctionId,incomingId;public Vector3 spawn,tangent,junction;public float arcDistance,yaw,walkingSpeed;public List<Vector3> incoming;public string[] outgoing;}
    public sealed class SpatialARProbe:MonoBehaviour
    {
        public SpatialCheckPlan plan;public string folder;public bool finished;
        HikingFirstPersonController motor;CharacterController body;JunctionContextDetector detector;SpatialAnnotationPresenter view;HeadDirectedTargeting target;ARInputRouter router;RouteDetailCard card;Camera viewCamera;
        Keyboard keyboard;Mouse mouse;readonly StringBuilder log=new StringBuilder();int failures;
        IEnumerator Start()
        {
            Application.runInBackground=true;motor=FindFirstObjectByType<HikingFirstPersonController>();body=motor.GetComponent<CharacterController>();detector=FindFirstObjectByType<JunctionContextDetector>();view=FindFirstObjectByType<SpatialAnnotationPresenter>();target=FindFirstObjectByType<HeadDirectedTargeting>();router=FindFirstObjectByType<ARInputRouter>();card=FindFirstObjectByType<RouteDetailCard>();viewCamera=Camera.main;
            keyboard=InputSystem.AddDevice<Keyboard>();mouse=InputSystem.AddDevice<Mouse>();yield return null;yield return null;
            int contextUpdates=0;detector.Updated+=()=>contextUpdates++;
            Check("Current walking speed preserved",motor.walkingSpeed==plan.walkingSpeed);Check("Spawn 15–25m along incoming trail",plan.arcDistance>=15&&plan.arcDistance<=25);Check("Spawn uses correct incoming edge",motor.GetComponent<GroundedPlayerSpawn>().spawnPoint.trailId==plan.incomingId);Check("No context at initial 22m approach",detector.Current==null);
            yield return Capture("01-ApproachingJunction.png");
            motor.CaptureCursor();yield return null;Quaternion lookBefore=viewCamera.transform.rotation;InputSystem.QueueDeltaStateEvent(mouse.delta,new Vector2(30,-15));yield return null;yield return null;Check("Mouse look remains functional",Quaternion.Angle(lookBefore,viewCamera.transform.rotation)>.1f);Aim(plan.junction+Vector3.up*1.7f);
            Vector3 start=motor.transform.position;InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));float deadline=Time.realtimeSinceStartup+8;
            while(TrailPolyline.Project(plan.incoming,motor.transform.position,out _)>17.5f&&Time.realtimeSinceStartup<deadline)yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return new WaitForSeconds(.9f);
            Check("Actual WASD approach moves player",Vector3.Distance(start,motor.transform.position)>2);
            Vector3 beforeDrop=motor.transform.position;body.enabled=false;motor.transform.position+=Vector3.up*3;body.enabled=true;motor.ResetMotion();motor.ReleaseCursor();float fallTime=0,fallEnd=Time.realtimeSinceStartup+8;
            while(fallTime<2&&Time.realtimeSinceStartup<fallEnd){yield return null;fallTime+=Mathf.Min(Time.deltaTime,.05f);}
            Check("Gravity and terrain collision work with AR enabled and cursor released",motor.Grounded&&Mathf.Abs(motor.transform.position.y-beforeDrop.y)<.2f);motor.CaptureCursor();
            Check("Selected real junction activates",detector.Current?.id==plan.junctionId);Check("Incoming direction excluded",detector.IncomingEdgeId==plan.incomingId);Check("Only one activation on approach",detector.EnterCount==1);
            Check("Activation obeys configured network-distance threshold",detector.LastEnterDistance<=detector.activationDistance+.02f&&detector.LastEnterDistance>=detector.activationDistance-plan.walkingSpeed*detector.pollInterval-.6f);log.AppendLine("  Measured activation arc distance: "+detector.LastEnterDistance.ToString("F3")+" m (configured "+detector.activationDistance+" m)");Check("Active context update events fire",contextUpdates>0);
            Check("Existing junction semantic context exposed read-only",detector.Current!=null&&detector.Current.semanticTags.Contains("ROUTE_DECISION")&&detector.Current.semanticContextIds.Length>0);
            Check("All actual outgoing branches represented",view.Labels.Count(l=>l.root.activeSelf)==plan.outgoing.Length&&plan.outgoing.All(id=>view.Labels.Any(l=>l.root.activeSelf&&l.data.edgeId==id)));
            Aim(plan.junction+Vector3.up*2);yield return new WaitForSeconds(.3f);yield return Capture("02-LabelsAboveBranches.png");
            foreach(var label in view.Labels.Where(l=>l.root.activeSelf))
            {
                Vector3 p=TrailPolyline.Sample(label.data.outwardPolyline,view.placement.anchorDistance,out Vector3 tangent);
                Check("Polyline anchor "+label.data.edgeId,new Vector2(label.anchor.x-p.x,label.anchor.z-p.z).magnitude<.01f);
                Check("Resolved surface + configured vertical offset "+label.data.edgeId,label.resolved&&Mathf.Abs(label.anchor.y-label.surface.y-view.placement.heightAboveSurface)<.005f);
                Check("Readable bearing glyph present "+label.data.edgeId,label.bearing.GetComponentsInChildren<UnityEngine.UI.Image>().Length==3);
                Check("Arrow is above trail, never ground-projected "+label.data.edgeId,label.arrow.positionCount>=2&&label.arrow.GetPosition(0).y>label.surface.y+1.5f);
                if(label.arrow.positionCount>=2){Vector3 a=label.arrow.GetPosition(1)-label.arrow.GetPosition(0);a.y=tangent.y=0;Check("Arrow follows actual outgoing tangent "+label.data.edgeId,Vector3.Dot(a.normalized,tangent.normalized)>.999f);}
                log.AppendLine("  "+label.data.edgeId+" | "+label.data.title+" | anchor "+label.anchor+" | "+label.data.provenance);
            }
            var anchors=view.Labels.Select(l=>l.anchor).ToArray();InputSystem.QueueDeltaStateEvent(mouse.delta,new Vector2(100,20));yield return null;yield return null;Check("World anchors stable during head rotation",view.Labels.Select((l,i)=>Vector3.Distance(l.anchor,anchors[i])<.0001f).All(x=>x));
            var selectable=view.Labels.FirstOrDefault(l=>l.root.activeSelf);if(selectable!=null)
            {
                Aim(selectable.panel.position);yield return new WaitForSeconds(.3f);Check("Head-directed targeting identifies the correct edge",target.Target?.data.edgeId==selectable.data.edgeId);Check("Target receives E-details hint",selectable.hint.text.Contains("Details"));yield return Capture("03-TargetedLabel.png");
                yield return Press(Key.E);Check("E opens only the targeted route card",card.IsOpen&&card.Selected?.edgeId==selectable.data.edgeId);yield return Capture("04-RouteDetails.png");
                Check("Card mode suppresses spatial targeting",target.Target==null);
                yield return Press(Key.Escape);Check("Escape closes details first",!card.IsOpen);Check("Closing details does not release cursor",Cursor.lockState==CursorLockMode.Locked);
                yield return Press(Key.Escape);Check("Escape without card releases cursor",Cursor.lockState==CursorLockMode.None);motor.CaptureCursor();
            }
            else Check("A spatial label can be targeted",false);
            int entered=detector.EnterCount,created=view.CreatedLabelCount;
            for(int i=0;i<6;i++){Place(i%2==0?20.2f:19.8f);yield return new WaitForSeconds(.12f);}Check("Activation hysteresis prevents duplicate enter events",detector.EnterCount==entered);
            Place(35);yield return new WaitForSeconds(.2f);Check("Leaving junction exits context",detector.Current==null);Check("Exit hides all spatial labels",view.Labels.All(l=>!l.root.activeSelf));
            Place(17);yield return new WaitForSeconds(.2f);Check("Re-entry produces one new context",detector.Current?.id==plan.junctionId&&detector.EnterCount==entered+1);Check("Label pool reused without duplicate instances",view.CreatedLabelCount==created);
            Aim(plan.junction+Vector3.up*2);yield return new WaitForSeconds(.3f);
            var off=new List<float>();var on=new List<float>();view.enabled=false;for(int i=0;i<25;i++)yield return null;for(int i=0;i<120;i++){yield return null;off.Add(Time.unscaledDeltaTime*1000);}view.enabled=true;for(int i=0;i<25;i++)yield return null;for(int i=0;i<120;i++){yield return null;on.Add(Time.unscaledDeltaTime*1000);}
            log.AppendLine("Editor steady view, same pose/resolution, 120 frames each: AR hidden mean "+off.Average().ToString("F3")+" ms; AR visible mean "+on.Average().ToString("F3")+" ms. Includes editor/frame-pacing overhead; not a standalone benchmark.");log.AppendLine("Viewport "+viewCamera.pixelWidth+"x"+viewCamera.pixelHeight+"; GPU "+SystemInfo.graphicsDeviceName+"; label objects ever created "+created);
            InputSystem.RemoveDevice(keyboard);keyboard=null;InputSystem.RemoveDevice(mouse);mouse=null;motor.GetComponent<GroundedPlayerSpawn>().Place();motor.ReleaseCursor();log.AppendLine("Failures: "+failures);File.WriteAllText(folder+"/RuntimeValidation.txt",log.ToString());finished=true;
        }
        void Check(string name,bool pass){log.AppendLine((pass?"PASS ":"FAIL ")+name);if(!pass)failures++;File.WriteAllText(folder+"/Progress.txt",log.ToString());}
        IEnumerator Press(Key key){InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));yield return null;yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;yield return null;}
        void Aim(Vector3 position)
        {
            motor.enabled=false;Vector3 direction=(position-viewCamera.transform.position).normalized;Vector3 flat=Vector3.ProjectOnPlane(direction,Vector3.up);motor.transform.rotation=Quaternion.LookRotation(flat);motor.cameraRoot.localRotation=Quaternion.Euler(-Mathf.Asin(direction.y)*Mathf.Rad2Deg,0,0);motor.enabled=true;motor.CaptureCursor();
        }
        void Place(float distance)
        {
            Vector3 p=TrailPolyline.Sample(plan.incoming,distance,out _);body.enabled=false;if(Physics.Raycast(p+Vector3.up*6,Vector3.down,out var hit,12,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))p=hit.point;motor.transform.position=p+Vector3.up*.08f;body.enabled=true;motor.ResetMotion();Physics.SyncTransforms();
        }
        IEnumerator Capture(string filename)
        {
            File.WriteAllText(folder+"/Stage.txt","Capturing "+filename);var rt=RenderTexture.GetTemporary(1600,1000,24);var prior=viewCamera.targetTexture;viewCamera.targetTexture=rt;yield return new WaitForSeconds(.35f);yield return new WaitForEndOfFrame();var active=RenderTexture.active;viewCamera.Render();RenderTexture.active=rt;var tex=new Texture2D(1600,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1600,1000),0,0);tex.Apply();File.WriteAllBytes(folder+"/"+filename,tex.EncodeToPNG());Destroy(tex);RenderTexture.active=active;viewCamera.targetTexture=prior;RenderTexture.ReleaseTemporary(rt);
        }
        void OnDestroy(){if(keyboard!=null&&keyboard.added)InputSystem.RemoveDevice(keyboard);if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);}
    }
}


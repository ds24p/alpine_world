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
    public sealed class ImmersiveRefinementProbe:MonoBehaviour
    {
        public SpatialCheckPlan plan;public string folder;public bool finished;
        HikingFirstPersonController motor;CharacterController body;Camera viewer;JunctionContextDetector detector;SpatialAnnotationPresenter view;HeadDirectedTargeting target;RouteDetailCard card;
        Keyboard keyboard;Mouse mouse;RenderTexture output;readonly StringBuilder log=new StringBuilder();readonly StringBuilder sizes=new StringBuilder("resolution,distance,edge,width_px,height_px,text_px,visible\n");int failures;
        IEnumerator Start()
        {
            Application.runInBackground=true;motor=FindFirstObjectByType<HikingFirstPersonController>();body=motor.GetComponent<CharacterController>();viewer=Camera.main;detector=FindFirstObjectByType<JunctionContextDetector>();view=FindFirstObjectByType<SpatialAnnotationPresenter>();target=FindFirstObjectByType<HeadDirectedTargeting>();card=FindFirstObjectByType<RouteDetailCard>();keyboard=InputSystem.AddDevice<Keyboard>();mouse=InputSystem.AddDevice<Mouse>();yield return null;
            Check("Walking speed remains 8 m/s",motor.walkingSpeed==8);Check("Same J01 configuration",detector.preferredJunctionId==plan.junctionId&&detector.preferredIncomingEdgeId==plan.incomingId);
            motor.CaptureCursor();Vector3 initial=motor.transform.position;InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));yield return new WaitForSeconds(.4f);InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return new WaitForSeconds(.9f);Check("Actual WASD still moves",Vector3.Distance(initial,motor.transform.position)>.2f);
            Quaternion look=viewer.transform.rotation;InputSystem.QueueDeltaStateEvent(mouse.delta,new Vector2(30,-10));yield return null;yield return null;Check("Mouse look remains functional",Quaternion.Angle(look,viewer.transform.rotation)>.1f);
            Vector3 floor=motor.transform.position;body.enabled=false;motor.transform.position+=Vector3.up*3;body.enabled=true;motor.ResetMotion();motor.ReleaseCursor();yield return new WaitForSeconds(2);Check("Gravity/collision remain functional while cursor released",motor.Grounded&&Mathf.Abs(motor.transform.position.y-floor.y)<.2f);motor.CaptureCursor();
            foreach(var resolution in new[]{new Vector2Int(1600,1000),new Vector2Int(960,600)})
            {
                SetResolution(resolution.x,resolution.y);Place(35);yield return new WaitForSeconds(.2f);int enters=detector.EnterCount;
                foreach(float distance in new[]{19.5f,10f,4f})
                {
                    Place(distance);Aim(plan.junction+Vector3.up*2);yield return new WaitForSeconds(.2f);
                    var visibleRoutes=view.Labels.Where(l=>l.root.activeSelf).ToArray();if(visibleRoutes.Length>0){Vector3 center=Vector3.zero;foreach(var label in visibleRoutes)center+=label.anchor;Aim(center/visibleRoutes.Length+Vector3.up*.18f);}yield return new WaitForSeconds(.3f);
                    Check("J01 active at "+distance+" m "+resolution,detector.Current?.id==plan.junctionId);Check("Both real outgoing edges retained",view.Labels.Count(l=>l.root.activeSelf)==plan.outgoing.Length&&plan.outgoing.All(id=>view.Labels.Any(l=>l.root.activeSelf&&l.data.edgeId==id)));
                    var active=view.Labels.Where(l=>l.root.activeSelf).ToArray();float smallest=float.PositiveInfinity,largest=0;
                    foreach(var label in active)
                    {
                        Rect rect=view.ScreenRect(label.panel);float textPixels=rect.height/label.panel.rect.height*label.title.fontSize;smallest=Mathf.Min(smallest,textPixels);largest=Mathf.Max(largest,textPixels);
                        sizes.AppendLine(resolution.x+"x"+resolution.y+","+distance.ToString(System.Globalization.CultureInfo.InvariantCulture)+","+label.data.edgeId+","+rect.width.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+","+rect.height.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+","+textPixels.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+","+label.visible);
                        Check("Projected label bounds "+label.data.edgeId,rect.width<=Mathf.Min(view.maximumPixelWidth,viewer.pixelWidth*view.maximumViewportWidthFraction)+1&&rect.height<=view.maximumPixelHeight+1);
                        Check("Visible label "+label.data.edgeId,label.visible);
                        Check("No technical naming in ordinary label",!label.title.text.Contains("Branch ")&&!label.title.text.Contains("Trail A")&&!label.title.text.Contains("Trail B")&&!label.title.text.Contains("trail-")&&label.panel.Find("Branch identifier")==null);
                        Check("Actual destination name retained",label.title.text==label.data.title);
                        Check("Yaw-only upright billboard",Vector3.Dot(label.panel.up,Vector3.up)>.999f);
                        Vector3 sampled=TrailPolyline.Sample(label.data.outwardPolyline,view.placement.anchorDistance,out Vector3 tangent);Check("World branch anchor preserved",new Vector2(sampled.x-label.anchor.x,sampled.z-label.anchor.z).magnitude<.01f&&Mathf.Abs(label.anchor.y-label.surface.y-2)<.01f);
                        Vector3 arrow=label.arrow.GetPosition(1)-label.arrow.GetPosition(0);arrow.y=tangent.y=0;Check("Above-trail arrow keeps actual heading",label.arrow.GetPosition(0).y>label.surface.y+1.5f&&Vector3.Dot(arrow.normalized,tangent.normalized)>.999f);
                    }
                    Check("Comparable text prominence",largest/smallest<1.2f);
                    if(active.Length==2)Check("Both label rectangles remain separated",!view.ScreenRect(active[0].panel).Overlaps(view.ScreenRect(active[1].panel)));
                    Save(((int)Mathf.Round(distance)).ToString("00")+"m-"+resolution.x+"x"+resolution.y+".png");
                    var anchors=active.Select(l=>l.anchor).ToArray();Aim(plan.junction+Vector3.right*5+Vector3.up*3);yield return new WaitForSeconds(.15f);
                    Check("Anchors stay fixed through head rotation",active.Select((l,i)=>Vector3.Distance(l.anchor,anchors[i])<.0001f).All(p=>p));
                    foreach(var label in active){Rect rect=view.ScreenRect(label.panel);if(label.visible)Check("Rotated-view size clamp",rect.width<=Mathf.Min(view.maximumPixelWidth,viewer.pixelWidth*view.maximumViewportWidthFraction)+1&&rect.height<=view.maximumPixelHeight+1);}
                }
                Check("No duplicate context activation while approaching",detector.EnterCount==enters+1);
            }
            SetResolution(1600,1000);Place(10);Aim(plan.junction+Vector3.up*2);yield return new WaitForSeconds(.3f);
            var chosen=view.Labels.First(l=>l.root.activeSelf);Aim(chosen.panel.position);yield return new WaitForSeconds(.25f);Check("Gaze selects correct branch",target.Target?.data.edgeId==chosen.data.edgeId);Check("Subtle E hint visible",chosen.hint.text.Contains("Details"));Save("Targeted.png");
            yield return Press(Key.E);Check("E opens correct route metadata",card.IsOpen&&card.Selected?.edgeId==chosen.data.edgeId);yield return new WaitForSeconds(.2f);Save("SpatialDetails.png");
            Vector3 cardPosition=card.WorldPosition;Quaternion cardRotation=card.WorldRotation;float metricDistance=card.Selected.distanceMeters;int metricTime=card.Selected.walkingMinutes;
            Aim(plan.junction+Vector3.left*15+Vector3.up*3);yield return new WaitForSeconds(.2f);Check("Card pose stays world-stable through head turn",Vector3.Distance(card.WorldPosition,cardPosition)<.0001f&&Quaternion.Angle(card.WorldRotation,cardRotation)<.001f);
            Vector3 moved=motor.transform.position+motor.transform.right*.5f;body.enabled=false;motor.transform.position=moved;body.enabled=true;Physics.SyncTransforms();yield return null;Check("Card does not follow walking",Vector3.Distance(card.WorldPosition,cardPosition)<.0001f);
            int recentered=card.RecenterCount;yield return Press(Key.E);Check("E explicitly brings card back",card.RecenterCount==recentered+1&&Vector3.Distance(card.WorldPosition,cardPosition)>.1f&&card.IsOpen);Check("Recenter preserves all selected metrics",card.Selected.edgeId==chosen.data.edgeId&&card.Selected.distanceMeters==metricDistance&&card.Selected.walkingMinutes==metricTime);yield return new WaitForSeconds(.2f);Save("RecenteredDetails.png");
            yield return Press(Key.Escape);Check("Escape closes card without releasing cursor",!card.IsOpen&&Cursor.lockState==CursorLockMode.Locked);yield return Press(Key.Escape);Check("Next Escape releases cursor",Cursor.lockState==CursorLockMode.None);motor.CaptureCursor();
            int created=view.CreatedLabelCount;Place(35);yield return new WaitForSeconds(.2f);Check("Context exit hides labels",detector.Current==null&&view.Labels.All(l=>!l.root.activeSelf));Place(19);yield return new WaitForSeconds(.2f);int count=detector.EnterCount;for(int i=0;i<4;i++){Place(i%2==0?20.2f:19.8f);yield return new WaitForSeconds(.12f);}Check("Hysteresis and pooling preserved",detector.EnterCount==count&&view.CreatedLabelCount==created);
            viewer.targetTexture=null;RenderTexture.ReleaseTemporary(output);output=null;InputSystem.RemoveDevice(keyboard);keyboard=null;InputSystem.RemoveDevice(mouse);mouse=null;motor.GetComponent<GroundedPlayerSpawn>().Place();motor.ReleaseCursor();File.WriteAllText(folder+"/ProjectedSizes.csv",sizes.ToString());log.AppendLine("Failures: "+failures);File.WriteAllText(folder+"/RuntimeValidation.txt",log.ToString());finished=true;
        }
        void Check(string name,bool passed){log.AppendLine((passed?"PASS ":"FAIL ")+name);if(!passed)failures++;File.WriteAllText(folder+"/Progress.txt",log.ToString());}
        void SetResolution(int width,int height){viewer.targetTexture=null;if(output)RenderTexture.ReleaseTemporary(output);output=RenderTexture.GetTemporary(width,height,24);viewer.targetTexture=output;}
        void Place(float distance){Vector3 p=TrailPolyline.Sample(plan.incoming,distance,out _);body.enabled=false;if(Physics.Raycast(p+Vector3.up*6,Vector3.down,out var hit,12,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))p=hit.point;motor.transform.position=p+Vector3.up*.08f;body.enabled=true;motor.ResetMotion();Physics.SyncTransforms();motor.CaptureCursor();}
        void Aim(Vector3 position){motor.enabled=false;Vector3 direction=(position-viewer.transform.position).normalized;motor.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(direction,Vector3.up));motor.cameraRoot.localRotation=Quaternion.Euler(-Mathf.Asin(direction.y)*Mathf.Rad2Deg,0,0);motor.enabled=true;motor.CaptureCursor();}
        IEnumerator Press(Key key){InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));yield return null;yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;yield return null;}
        void Save(string filename){Canvas.ForceUpdateCanvases();viewer.Render();var active=RenderTexture.active;RenderTexture.active=output;var texture=new Texture2D(output.width,output.height,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,output.width,output.height),0,0);texture.Apply();File.WriteAllBytes(folder+"/"+filename,texture.EncodeToPNG());Destroy(texture);RenderTexture.active=active;}
        void OnDestroy(){if(keyboard!=null&&keyboard.added)InputSystem.RemoveDevice(keyboard);if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);if(output){if(viewer)viewer.targetTexture=null;RenderTexture.ReleaseTemporary(output);}}
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace Alpine.PhaseB
{
    // Added only by the explicit editor test command, never saved into generated scenes.
    public class HikingRuntimeProbe:MonoBehaviour
    {
        public string reportPath;public bool finished;
        IEnumerator Start()
        {
            Application.runInBackground=true;
            var n=FindFirstObjectByType<HikingNetwork>();var player=FindFirstObjectByType<AlpineFirstPersonController>();var cc=player.GetComponent<CharacterController>();var report=new System.Text.StringBuilder();int inputFailures=0,blockers=0;float gap=0;long moves=0;var kb=InputSystem.AddDevice<Keyboard>();var mouse=InputSystem.AddDevice<Mouse>();Vector3 origin=player.transform.position;
            yield return null;
            foreach(var key in new[]{Key.W,Key.A,Key.S,Key.D})
            {
                cc.enabled=false;player.transform.position=origin;cc.enabled=true;Vector3 before=player.transform.position;InputSystem.QueueStateEvent(kb,new KeyboardState(key));for(int i=0;i<12;i++)yield return null;InputSystem.QueueStateEvent(kb,new KeyboardState());yield return null;if(Vector3.Distance(before,player.transform.position)<.03f)inputFailures++;
            }
            Quaternion rotation=player.view.rotation;InputSystem.QueueDeltaStateEvent(mouse.delta,new Vector2(24,-10));yield return null;yield return null;if(Quaternion.Angle(rotation,player.view.rotation)<.1f)inputFailures++;
            InputSystem.QueueStateEvent(kb,new KeyboardState(Key.Escape));yield return null;yield return null;if(Cursor.lockState!=CursorLockMode.None)inputFailures++;InputSystem.QueueStateEvent(kb,new KeyboardState());InputSystem.RemoveDevice(kb);InputSystem.RemoveDevice(mouse);player.enabled=false;
            var clock=System.Diagnostics.Stopwatch.StartNew();double last=0;var failed=new HashSet<string>();
            int completedEdges=0;foreach(var e in n.graph.edges)
            {
                var s=n.segments.Find(x=>x.id==e.id);
                foreach(bool reverse in new[]{false,true})foreach(float lane in new[]{0f,-1f,1f})
                {
                    var points=reverse?e.points.AsEnumerable().Reverse().ToList():e.points;Vector3 direction=points[1]-points[0];Vector3 side=Vector3.Cross(Vector3.up,direction).normalized;float offset=lane*Mathf.Max(0,s.walkingWidth*.5f-cc.radius-.15f);Vector3 start=points[0]+side*offset;start.y=n.world.Height(start)+.035f;
                    cc.enabled=false;player.transform.position=start;cc.enabled=true;Physics.SyncTransforms();
                    for(int i=1;i<points.Count;i++)
                    {
                        direction=points[i]-points[i-1];side=Vector3.Cross(Vector3.up,direction).normalized;Vector3 target=points[i]+side*offset;target.y=n.world.Height(target)+.03f;
                        int sub=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(player.transform.position,target)/.2f));sub=Mathf.Min(sub,30);
                        for(int j=0;j<sub;j++){Vector3 move=target-player.transform.position;move.y=0;move=Vector3.ClampMagnitude(move,.2f);cc.Move(move+Vector3.down*.08f);moves++;}
                        float error=new Vector2(target.x-player.transform.position.x,target.z-player.transform.position.z).magnitude;if(error>.28f){blockers++;failed.Add(e.id);}
                        gap=Mathf.Max(gap,Mathf.Abs(player.transform.position.y-n.world.Height(player.transform.position)));
                        if(clock.Elapsed.TotalMilliseconds-last>12){yield return null;last=clock.Elapsed.TotalMilliseconds;}
                    }
                }
                File.WriteAllText(reportPath+".progress",(++completedEdges)+"/"+n.graph.edges.Count+" edges; moves "+moves+"; blockers "+blockers);
            }
            report.AppendLine("Synthetic W/A/S/D, mouse look, Escape failures: "+inputFailures);report.AppendLine("CharacterController traversal: both directions, center and two lateral lanes; 0.2m Move substeps");report.AppendLine("Moves: "+moves+"; positional blockers: "+blockers+"; max feet/terrain gap m: "+gap.ToString("F3"));report.AppendLine("Failed edges: "+string.Join(",",failed));
            cc.enabled=false;player.transform.position=origin;cc.enabled=true;player.enabled=true;Cursor.lockState=CursorLockMode.None;QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
            for(int i=0;i<60;i++)yield return null;var frames=new List<float>();for(int i=0;i<300;i++){yield return null;frames.Add(Time.unscaledDeltaTime*1000);}frames.Sort();report.AppendLine("Editor Play-mode steady view: 300 frames, warmup60, uncapped, VSync0; viewport "+Screen.width+"x"+Screen.height);report.AppendLine("Frame mean ms "+frames.Average().ToString("F2")+"; p50 "+frames[150].ToString("F2")+"; p95 "+frames[285].ToString("F2")+"; mean FPS "+(1000/frames.Average()).ToString("F1"));report.AppendLine("Device: "+SystemInfo.graphicsDeviceName+"; CPU: "+SystemInfo.processorType+"; RAM MB: "+SystemInfo.systemMemorySize);report.AppendLine("Editor measurements include editor overhead; no standalone benchmark claim.");File.WriteAllText(reportPath,report.ToString());finished=true;
        }
    }
}

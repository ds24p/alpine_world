using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AdaptiveAR.Exploration;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace AdaptiveAR.Validation
{
    [Serializable] public class WalkingCheck { public string name; public List<Vector3> points = new List<Vector3>(); }
    [Serializable] public class WalkingChecks { public List<WalkingCheck> cases = new List<WalkingCheck>(); }

    /// <summary>Explicit, temporary Play-mode diagnostic. Never part of the authored player rig.</summary>
    public sealed class HikingMovementProbe : MonoBehaviour
    {
        public WalkingChecks plan;
        public string reportPath;
        public bool finished;
        readonly StringBuilder report = new StringBuilder();
        Keyboard keyboard; Mouse mouse; HikingFirstPersonController motor; CharacterController body;
        GroundedPlayerSpawn spawn; int failures;

        IEnumerator Start()
        {
            Application.runInBackground = true;
            motor = FindFirstObjectByType<HikingFirstPersonController>(); body = motor.GetComponent<CharacterController>();
            spawn = motor.GetComponent<GroundedPlayerSpawn>();
            keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
            yield return null;
            Check("Validated collision spawn", spawn.Succeeded);
            Check("One enabled portable player", FindObjectsByType<HikingFirstPersonController>(FindObjectsSortMode.None).Length == 1);
            Check("One active gameplay camera", Array.FindAll(FindObjectsByType<Camera>(FindObjectsSortMode.None), c => c.enabled && c.gameObject.activeInHierarchy && c.cameraType == CameraType.Game).Length == 1);
            Check("Standing eye height 1.7m", Mathf.Abs(Camera.main.transform.position.y - motor.transform.position.y - 1.7f) < .001f);
            Vector3 start = motor.transform.position; Quaternion yaw = motor.transform.rotation;

            foreach (var key in new[] { Key.W, Key.A, Key.S, Key.D })
            {
                Place(start, yaw); motor.CaptureCursor(); InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                float held = 0, timeout = Time.realtimeSinceStartup + 10;
                while (held < .65f && Time.realtimeSinceStartup < timeout) { yield return null; held += Mathf.Min(Time.deltaTime,.05f); }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                Vector3 delta = motor.transform.position - start; delta.y = 0;
                Vector3 expected = key == Key.W ? yaw * Vector3.forward : key == Key.S ? yaw * Vector3.back : key == Key.A ? yaw * Vector3.left : yaw * Vector3.right;
                Check("Input " + key + " moves in expected horizontal direction", Vector3.Dot(delta, expected) > .15f);
            }
            Place(start, yaw); motor.CaptureCursor();
            Quaternion before = motor.cameraRoot.rotation;
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(30, -15)); yield return null; yield return null;
            Check("Synthetic mouse look changes yaw/pitch", Quaternion.Angle(before, motor.cameraRoot.rotation) > .5f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape)); yield return null; yield return null;
            Check("Escape releases cursor", Cursor.lockState == CursorLockMode.None);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());

            Place(start + Vector3.up * 3, yaw); motor.ReleaseCursor(); float high = motor.transform.position.y;
            float falling = 0, fallDeadline = Time.realtimeSinceStartup + 10;
            while (falling < 2 && Time.realtimeSinceStartup < fallDeadline) { yield return null; falling += Mathf.Min(Time.deltaTime,.05f); }
            Check("Gravity remains active with released cursor", high - motor.transform.position.y > 2.7f);
            Check("Terrain catches falling capsule without penetration", GroundGap(out float groundGap) && groundGap > -.08f && groundGap < .15f && motor.Grounded);
            report.AppendLine("Fall-test feet clearance m: " + groundGap.ToString("F4"));

            foreach (var route in plan.cases)
            foreach (bool reverse in new[] { false, true })
            {
                File.WriteAllText(reportPath + ".progress", route.name + (reverse ? " reverse" : " forward"));
                var points = new List<Vector3>(route.points); if (reverse) points.Reverse();
                Vector3 first = points[0];
                body.enabled = false;
                bool surfaceFound = Physics.Raycast(first + Vector3.up * 6, Vector3.down, out var hit, 12, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                body.enabled = true;
                if (!surfaceFound) { Check(route.name + " surface", false); continue; }
                Vector3 direction = points[1] - first; direction.y = 0;
                Place(hit.point + Vector3.up * .08f, Quaternion.LookRotation(direction)); motor.CaptureCursor();
                float deadline = Time.realtimeSinceStartup + 25; bool okay = true; float maximumGap = 0, maximumSlope = 0;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                for (int i = 1; i < points.Count; i++)
                {
                    while (new Vector2(points[i].x - motor.transform.position.x, points[i].z - motor.transform.position.z).magnitude > .18f)
                    {
                        if (Time.realtimeSinceStartup > deadline) { okay = false; break; }
                        direction = points[i] - motor.transform.position; direction.y = 0;
                        motor.transform.rotation = Quaternion.LookRotation(direction);
                        yield return null;
                        if (!GroundGap(out float gap) || gap < -.1f || gap > .35f) okay = false;
                        maximumGap = Mathf.Max(maximumGap, Mathf.Abs(gap));
                        maximumSlope = Mathf.Max(maximumSlope, Vector3.Angle(motor.GroundNormal, Vector3.up));
                    }
                    if (Time.realtimeSinceStartup > deadline) break;
                }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                Check(route.name + (reverse ? " reverse" : " forward"), okay && Time.realtimeSinceStartup <= deadline);
                report.AppendLine("  Max feet gap " + maximumGap.ToString("F3") + " m; observed ground normal angle " + maximumSlope.ToString("F2") + " deg");
            }
            InputSystem.RemoveDevice(keyboard); keyboard = null; InputSystem.RemoveDevice(mouse); mouse = null;
            spawn.Place(); motor.ReleaseCursor();
            report.AppendLine("Failures: " + failures);
            report.AppendLine("All movement checks use Input System events and the actual controller Update/CharacterController collision, without changing terrain or adding collision geometry.");
            File.WriteAllText(reportPath, report.ToString()); finished = true;
        }
        void Check(string name, bool pass) { report.AppendLine((pass ? "PASS " : "FAIL ") + name); if (!pass) failures++; }
        void Place(Vector3 feet, Quaternion rotation) { body.enabled = false; motor.transform.SetPositionAndRotation(feet, rotation); body.enabled = true; motor.ResetMotion(); Physics.SyncTransforms(); }
        bool GroundGap(out float gap)
        {
            Vector3 feet = motor.transform.position;
            if (Physics.Raycast(feet + Vector3.up * .2f, Vector3.down, out var hit, 5, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !(hit.collider is CharacterController)) { gap = feet.y - hit.point.y; return true; }
            gap = float.PositiveInfinity; return false;
        }
        void OnDestroy() { if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard); if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse); }
    }
}

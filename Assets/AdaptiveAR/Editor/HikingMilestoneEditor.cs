using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Alpine;
using Alpine.Expansion;
using AdaptiveAR.Exploration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AdaptiveAR.EditorTools
{
    [InitializeOnLoad]
    public static class HikingMilestoneEditor
    {
        const string Root = "Assets/AdaptiveAR/Reports/";
        public const string Version = "M3";
        static double next;
        static HikingMilestoneEditor() { EditorApplication.update += Poll; }
        static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 1;
            if (!File.Exists(Root + "Enable.flag") || !File.Exists(Root + "Request.txt")) return;
            string text = File.ReadAllText(Root + "Request.txt").Trim();
            if (SessionState.GetString("HikingMilestoneJob", "") == text) return;
            var parts = text.Split('|'); if (parts.Length < 2 || parts[1] != Version) return;
            SessionState.SetString("HikingMilestoneJob", text);
            try
            {
                switch (parts[0])
                {
                    case "inspect": Inspect(); break;
                    case "integrate": Integrate(); break;
                    case "test": HikingMovementValidation.Start(); break;
                    case "verify": VerifyPreservation(); break;
                    case "finish": HikingMilestoneReview.Finish(); break;
                    default: throw new InvalidOperationException("Unknown milestone action");
                }
                File.WriteAllText(Root + "Status.txt", "DONE " + text);
            }
            catch (Exception e) { File.WriteAllText(Root + "Failure.txt", e.ToString()); Debug.LogException(e); }
        }
        public static T[] InScene<T>() where T : Component => SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        [MenuItem("Adaptive AR/Milestone 1/Inspect Active Scene")]
        public static void Inspect()
        {
            Directory.CreateDirectory(Root);
            var scene = SceneManager.GetActiveScene();
            var b = new StringBuilder();
            b.AppendLine("Active scene: " + scene.path + "; unsaved edits=" + scene.isDirty);
            b.AppendLine("Unity " + Application.unityVersion + "; Input System " + typeof(InputSystem).Assembly.GetName().Version);
            b.AppendLine("Render pipeline: " + UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.GetType().FullName);
            var terrain = InScene<Terrain>();
            foreach (var t in terrain) b.AppendLine("Terrain " + t.name + " at " + t.transform.position + "; size " + t.terrainData.size + "; heightmap " + t.terrainData.heightmapResolution + "; collider=" + (t.GetComponent<TerrainCollider>()?.terrainData == t.terrainData) + "; data=" + AssetDatabase.GetAssetPath(t.terrainData));
            b.AppendLine("Terrain tile count: " + terrain.Length + "; maximum shared height mismatch m: " + SeamError(terrain));
            foreach (var g in InScene<TrailGraph>()) b.AppendLine("TrailGraph: " + g.nodes.Count + " nodes; " + g.edges.Count + " edges; " + g.edges.Sum(e => e.points.Count) + " stored world-space path points; " + g.nodes.Count(n => n.kind == TrailNodeKind.Junction) + " junction nodes.");
            foreach (var c in InScene<Camera>()) b.AppendLine("Camera " + Hierarchy(c.transform) + "; enabled=" + c.enabled + "; active=" + c.gameObject.activeInHierarchy + "; tag=" + c.tag);
            foreach (var c in InScene<MonoBehaviour>().Where(c => c && (c.GetType().Name.Contains("Controller") || c.GetType().Name.Contains("Spawn")))) b.AppendLine("Controller/spawn " + c.GetType().FullName + " on " + Hierarchy(c.transform) + "; enabled=" + c.enabled);
            foreach (var c in InScene<CharacterController>()) b.AppendLine("Capsule " + Hierarchy(c.transform) + "; radius=" + c.radius + "; height=" + c.height + "; slope=" + c.slopeLimit + "; step=" + c.stepOffset + "; skin=" + c.skinWidth);
            b.AppendLine("Trail inspection: TrailGraph stores stable node/edge IDs and world-space polylines. TiledTrailCarver modifies Terrain heights and paints dirt/gravel alphamaps; TerrainCollider is the walking surface. No new graph is needed. Phase B HikingNetwork also stores semantic contexts, boards, difficulty and unresolved route reviews.");
            b.AppendLine("Generation sources inspected: Expansion/Editor/ExpandedHeightfield.cs, ExpandedWorldBuilder.cs; PhaseB/Editor/HikingRoutePlanner.cs, TiledTrailCarver.cs, PhaseBBuilder.cs. No generator is invoked by this milestone.");
            File.WriteAllText(Root + "Inspection.txt", b.ToString());
            File.WriteAllText(Root + "SelectedScene.txt", scene.path);
            Debug.Log(b.ToString());
        }

        [MenuItem("Adaptive AR/Milestone 1/Integrate Into Inspected Scene")]
        public static void Integrate()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before scene integration.");
            var scene = SceneManager.GetActiveScene();
            if (!File.Exists(Root + "SelectedScene.txt") || File.ReadAllText(Root + "SelectedScene.txt") != scene.path) throw new InvalidOperationException("Inspect this active scene before integration.");
            if (InScene<Terrain>().Length == 0) throw new InvalidOperationException("No inspected Alpine Terrain in active scene.");
            Directory.CreateDirectory("Assets/AdaptiveAR/Backups");
            string backup = "Assets/AdaptiveAR/Backups/" + Path.GetFileNameWithoutExtension(scene.path) + "-BeforeController-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + ".unity";
            EditorSceneManager.SaveScene(scene, backup, true);
            SaveBaseline();
            var legacy = InScene<AlpineFirstPersonController>();
            var motor = InScene<HikingFirstPersonController>().FirstOrDefault();
            GameObject player = motor ? motor.gameObject : legacy.FirstOrDefault()?.gameObject;
            if (!player) player = new GameObject("Player");
            player.name = "Player";
            foreach (var old in legacy) { Undo.RecordObject(old, "Disable previous player input"); old.enabled = false; }
            var body = player.GetComponent<CharacterController>() ?? Undo.AddComponent<CharacterController>(player);
            Undo.RecordObject(body, "Configure hiking capsule");
            body.height = 1.8f; body.radius = .32f; body.center = new Vector3(0, .9f, 0);
            body.slopeLimit = 38; body.stepOffset = .25f; body.skinWidth = .035f; body.minMoveDistance = 0;
            body.enabled = true;
            var camera = player.GetComponentInChildren<Camera>(true) ?? InScene<Camera>().FirstOrDefault();
            if (!camera) camera = new GameObject("MainCamera").AddComponent<Camera>();
            var cameraRoot = player.transform.Find("CameraRoot");
            if (!cameraRoot) { cameraRoot = new GameObject("CameraRoot").transform; cameraRoot.SetParent(player.transform, false); }
            cameraRoot.localPosition = Vector3.up * 1.7f; cameraRoot.localRotation = Quaternion.identity;
            camera.transform.SetParent(cameraRoot, false); camera.transform.localPosition = Vector3.zero; camera.transform.localRotation = Quaternion.identity;
            camera.name = "MainCamera"; camera.tag = "MainCamera"; camera.enabled = true; camera.gameObject.SetActive(true); camera.nearClipPlane = .07f;
            foreach (var other in InScene<Camera>().Where(c => c != camera)) other.enabled = false;
            foreach (var listener in InScene<AudioListener>()) listener.enabled = listener.gameObject == camera.gameObject;
            if (!camera.GetComponent<AudioListener>()) camera.gameObject.AddComponent<AudioListener>();
            motor = motor ? motor : Undo.AddComponent<HikingFirstPersonController>(player);
            motor.inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            motor.cameraRoot = cameraRoot; motor.walkingSpeed = 2; motor.mouseSensitivity = .1f; motor.enabled = true;
            var marker = InScene<HikingSpawnPoint>().FirstOrDefault();
            if (!marker) marker = new GameObject("Hiking Spawn").AddComponent<HikingSpawnPoint>();
            Physics.SyncTransforms();
            var pose = SelectSpawn(body, out string trailId);
            marker.transform.SetPositionAndRotation(pose.position, pose.rotation);
            marker.trailId = trailId; marker.sourceDescription = "Existing stored trail polyline, confirmed against TerrainCollider and capsule clearance; selected in editor.";
            var spawn = player.GetComponent<GroundedPlayerSpawn>() ?? Undo.AddComponent<GroundedPlayerSpawn>(player);
            spawn.spawnPoint = marker;
            body.enabled = false; player.transform.SetPositionAndRotation(pose.position, pose.rotation); body.enabled = true;
            EditorUtility.SetDirty(motor); EditorUtility.SetDirty(spawn); EditorUtility.SetDirty(marker);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            VerifyPreservation();
            File.WriteAllText(Root + "Integration.txt", "Scene: " + scene.path + "\nBackup: " + backup + "\nPlayer / CameraRoot / MainCamera\nFeet spawn: " + pose.position.ToString("F4") + "\nYaw: " + pose.rotation.eulerAngles.y + "\nExisting trail ID: " + trailId + "\nCapsule: h1.8 radius.32 centerY.9 slope38 step.25 skin.035; eye1.7m\nGameplay cameras: " + InScene<Camera>().Count(c => c.enabled && c.gameObject.activeInHierarchy) + "\nEnabled legacy controllers: " + legacy.Count(c => c.enabled));
            Selection.activeGameObject = player;
        }

        static Pose SelectSpawn(CharacterController body, out string trailId)
        {
            bool wasEnabled = body.enabled; body.enabled = false;
            try
            {
                foreach (var graph in InScene<TrailGraph>())
                foreach (var edge in graph.edges.Where(e => e.difficulty == TrailDifficulty.Easy && e.points.Count > 20).OrderBy(e => e.points[0].z))
                for (int i = 15; i < Mathf.Min(edge.points.Count - 3, 150); i += 8)
                {
                    Vector3 p = edge.points[i];
                    if (!Physics.Raycast(p + Vector3.up * 8, Vector3.down, out var hit, 16, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || !(hit.collider is TerrainCollider) || Vector3.Angle(hit.normal, Vector3.up) > 25) continue;
                    bool wet = InScene<ExpandedWorld>().Any(w => w.landmarks.Any(l => l.kind == PlannedKind.Lake && Vector2.Distance(new Vector2(p.x,p.z), new Vector2(l.position.x,l.position.z)) < Mathf.Max(l.lakeRadii.x,l.lakeRadii.y) * 2 && hit.point.y < l.waterLevel + 1));
                    if (wet) continue;
                    Vector3 feet = hit.point + Vector3.up * .08f;
                    if (Physics.CheckCapsule(feet + Vector3.up * body.radius, feet + Vector3.up * (body.height - body.radius), body.radius - body.skinWidth, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 forward = edge.points[i + 3] - p; forward.y = 0;
                    trailId = edge.id; return new Pose(feet, Quaternion.LookRotation(forward.normalized, Vector3.up));
                }
            }
            finally { body.enabled = wasEnabled; }
            throw new InvalidOperationException("No safe stored-trail spawn found. Scene integration stopped; no terrain was changed.");
        }

        [Serializable] class FileEntry { public string path, hash; }
        [Serializable] class Baseline { public string scene, trails, geography; public List<FileEntry> files = new List<FileEntry>(); }
        [Serializable] class GraphData { public List<TrailNode> nodes; public List<TrailEdge> edges; }
        [Serializable] class GeographyData { public List<WorldLandmark> landmarks; public List<FeasibilityCorridor> corridors; public List<PlannedDrainage> drainage; }
        static string Hash(byte[] bytes) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", ""); }
        static string FileHash(string path) { using (var h = SHA256.Create()) using (var f = File.OpenRead(path)) return BitConverter.ToString(h.ComputeHash(f)).Replace("-", ""); }
        static string TrailHash() => Hash(Encoding.UTF8.GetBytes(string.Join("\n", InScene<TrailGraph>().Select(g => JsonUtility.ToJson(new GraphData { nodes=g.nodes, edges=g.edges })))));
        static string GeographyHash() => Hash(Encoding.UTF8.GetBytes(string.Join("\n", InScene<ExpandedWorld>().Select(w => JsonUtility.ToJson(new GeographyData { landmarks=w.landmarks, corridors=w.corridors, drainage=w.drainage })))));
        static void SaveBaseline()
        {
            var b = new Baseline { scene=SceneManager.GetActiveScene().path, trails=TrailHash(), geography=GeographyHash() };
            var paths = InScene<Terrain>().SelectMany(t => AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(t.terrainData), true)).Where(File.Exists).Concat(AssetDatabase.FindAssets("t:Scene").Select(AssetDatabase.GUIDToAssetPath).Where(p => p != b.scene && !p.StartsWith("Assets/AdaptiveAR/"))).Concat(new[]{"Packages/manifest.json","ProjectSettings/ProjectSettings.asset","ProjectSettings/GraphicsSettings.asset","Assets/InputSystem_Actions.inputactions"}).Distinct();
            foreach (string path in paths) b.files.Add(new FileEntry { path=path, hash=FileHash(path) });
            File.WriteAllText(Root + "PreservationBaseline.json", JsonUtility.ToJson(b,true));
        }
        [MenuItem("Adaptive AR/Milestone 1/Verify Environment Preservation")]
        public static void VerifyPreservation()
        {
            var b=JsonUtility.FromJson<Baseline>(File.ReadAllText(Root+"PreservationBaseline.json"));
            var changed=b.files.Where(f=>!File.Exists(f.path)||FileHash(f.path)!=f.hash).Select(f=>f.path).ToList();
            File.WriteAllText(Root+"Preservation.txt", "Scene: "+b.scene+"\nFile fingerprints checked: "+b.files.Count+"\nChanged terrain/dependency/config/unrelated-scene files: "+changed.Count+"\n"+string.Join("\n",changed)+"\nTrail nodes, edges, IDs, control points identical: "+(b.trails==TrailHash())+"\nLake/landmark/corridor/drainage data identical: "+(b.geography==GeographyHash())+"\nShared Terrain height mismatch m: "+SeamError(InScene<Terrain>()));
        }
        static float SeamError(Terrain[] terrains)
        {
            float max=0;foreach(var t in terrains)foreach(bool east in new[]{true,false})
            {
                var other=terrains.FirstOrDefault(a=>a!=t&&Vector3.Distance(a.transform.position,t.transform.position+(east?Vector3.right*t.terrainData.size.x:Vector3.forward*t.terrainData.size.z))<.01f);if(!other)continue;
                int r=t.terrainData.heightmapResolution;var a=t.terrainData.GetHeights(east?r-1:0,east?0:r-1,east?1:r,east?r:1);var b=other.terrainData.GetHeights(0,0,east?1:r,east?r:1);for(int i=0;i<r;i++)max=Mathf.Max(max,Mathf.Abs((east?a[i,0]:a[0,i])-(east?b[i,0]:b[0,i]))*t.terrainData.size.y);
            }return max;
        }
        static string Hierarchy(Transform t) => t.parent ? Hierarchy(t.parent)+"/"+t.name : t.name;
    }
}

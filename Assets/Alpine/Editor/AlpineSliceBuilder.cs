using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Alpine.Editor
{
    public static class AlpineSliceBuilder
    {
        public const string Output = "Assets/Alpine/Generated";
        [MenuItem("Alpine/Generate Vertical Slice")]
        public static void Generate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode before generating.");
            if (SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("Save the active scene before generating.");
            Directory.CreateDirectory(Output); AssetDatabase.Refresh();
            var settings = AssetDatabase.LoadAssetAtPath<AlpineWorldSettings>("Assets/Alpine/SliceSettings.asset");
            if (settings == null) { settings = ScriptableObject.CreateInstance<AlpineWorldSettings>(); AssetDatabase.CreateAsset(settings, "Assets/Alpine/SliceSettings.asset"); }
            if (settings.trailWidth <= 0 || settings.shoulder <= 0 || settings.worldSize < 500) throw new InvalidOperationException("Invalid world parameters.");
            // Fresh generation folders preserve older generated scenes and asset references.
            string folder = AssetDatabase.GenerateUniqueAssetPath(Output + "/Slice");
            AssetDatabase.CreateFolder(Output, Path.GetFileName(folder));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Alpine Vertical Slice");
            var graph = root.AddComponent<TrailGraph>(); TrailNetworkGenerator.Build(graph, settings);
            const int resolution = 1025; float terrainHeight = settings.relief * 2 + 100;
            var data = new TerrainData { heightmapResolution = resolution, size = new Vector3(settings.worldSize, terrainHeight, settings.worldSize), alphamapResolution = 512, baseMapResolution = 512 };
            var heights = new float[resolution, resolution];
            for (int z = 0; z < resolution; z++) for (int x = 0; x < resolution; x++)
                heights[z, x] = TrailNetworkGenerator.Height(x * settings.worldSize / (resolution - 1), z * settings.worldSize / (resolution - 1), settings) / terrainHeight;
            data.SetHeights(0, 0, TrailTerrainCarver.Carve(heights, graph, settings, terrainHeight));
            data.terrainLayers = new[] { Layer(folder, "Meadow", new Color(.28f, .39f, .16f), settings.seed), Layer(folder, "Rock", new Color(.42f, .43f, .42f), settings.seed + 1), Layer(folder, "Gravel", new Color(.52f, .40f, .25f), settings.seed + 2) };
            AssetDatabase.CreateAsset(data, folder + "/Terrain.asset");
            var terrain = Terrain.CreateTerrainGameObject(data).GetComponent<Terrain>(); terrain.name = "Alpine Terrain";
            terrain.transform.SetParent(root.transform); terrain.heightmapPixelError = 2;
            terrain.materialTemplate = Material(folder, "Terrain", "Universal Render Pipeline/Terrain/Lit", Color.white);
            TrailTerrainCarver.Paint(data, graph, settings);
            foreach (var n in graph.nodes) n.position = Ground(terrain, n.position);
            foreach (var e in graph.edges) for (int i = 0; i < e.points.Count; i++) e.points[i] = Ground(terrain, e.points[i]);
            var wood = Material(folder, "Wood", "Universal Render Pipeline/Lit", new Color(.28f, .13f, .055f));
            var board = Material(folder, "Sign", "Universal Render Pipeline/Lit", new Color(.95f, .72f, .16f));
            var green = Material(folder, "EasyMarker", "Universal Render Pipeline/Lit", new Color(.1f, .65f, .19f));
            var textMaterial = new Material(Shader.Find("Alpine/WorldText")); AssetDatabase.CreateAsset(textMaterial, folder + "/WorldText.mat");
            foreach (var n in graph.nodes) if (n.kind == TrailNodeKind.Junction) Signpost(graph, terrain, n, root.transform, wood, board, textMaterial, settings);
            Markers(graph, terrain, root.transform, wood, green);
            var hut = graph.Node("hut-a"); Vector3 hp = hut.position + new Vector3(0, 0, 9);
            hp = Ground(terrain, hp);
            Box("Hut A walls", root.transform, hp + Vector3.up * 2, new Vector3(7, 4, 5), wood);
            Box("Hut A roof", root.transform, hp + Vector3.up * 4.1f, new Vector3(8, .4f, 6), board);
            var player = new GameObject("Hiker"); player.transform.SetParent(root.transform);
            player.transform.position = graph.Node("start").position + Vector3.up * .15f;
            var body = player.AddComponent<CharacterController>(); body.height = 1.8f; body.radius = .3f; body.center = Vector3.up * .9f; body.slopeLimit = 40; body.stepOffset = .3f;
            var cameraObject = new GameObject("Main Camera"); cameraObject.tag = "MainCamera"; cameraObject.transform.SetParent(player.transform, false); cameraObject.transform.localPosition = Vector3.up * 1.65f;
            var camera = cameraObject.AddComponent<Camera>(); camera.nearClipPlane = .05f; camera.farClipPlane = 1800; cameraObject.AddComponent<AudioListener>();
            var controller = player.AddComponent<AlpineFirstPersonController>(); controller.view = cameraObject.transform; controller.walkingSpeed = settings.walkingSpeed;
            controller.inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            var sun = new GameObject("Directional Light").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.4f; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(45, -30, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .64f, .72f);
            RenderSettings.fog = true; RenderSettings.fogColor = new Color(.65f, .75f, .82f); RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 600; RenderSettings.fogEndDistance = 1600;
            Physics.SyncTransforms();
            string report = AlpineTrailValidator.Validate(graph, terrain, settings);
            File.WriteAllText(folder + "/Validation.txt", report);
            EditorUtility.SetDirty(data); AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, folder + "/AlpineVerticalSlice.unity");
            Selection.activeGameObject = root;
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.LookAt(new Vector3(500, 30, 270), Quaternion.Euler(60, 0, 0), 430);
            Debug.Log(report + "\nSaved: " + folder);
        }
        static Vector3 Ground(Terrain t, Vector3 p) { p.y = t.SampleHeight(p) + t.transform.position.y; return p; }
        static TerrainLayer Layer(string folder, string name, Color color, int seed)
        {
            var texture = new Texture2D(32, 32, TextureFormat.RGB24, true); var rng = new System.Random(seed);
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) texture.SetPixel(x, y, color * (.85f + (float)rng.NextDouble() * .3f));
            texture.Apply(); File.WriteAllBytes(folder + "/" + name + ".png", texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(folder + "/" + name + ".png");
            var layer = new TerrainLayer { diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + name + ".png"), tileSize = new Vector2(5, 5) };
            AssetDatabase.CreateAsset(layer, folder + "/" + name + ".terrainlayer"); return layer;
        }
        static Material Material(string folder, string name, string shader, Color color)
        {
            var found = Shader.Find(shader); if (found == null) throw new InvalidOperationException("Missing shader: " + shader);
            var mat = new Material(found) { color = color }; AssetDatabase.CreateAsset(mat, folder + "/" + name + ".mat"); return mat;
        }
        static GameObject Box(string name, Transform parent, Vector3 p, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(parent); go.transform.position = p; go.transform.localScale = scale; go.GetComponent<Renderer>().sharedMaterial = mat; return go;
        }
        static void Signpost(TrailGraph graph, Terrain terrain, TrailNode node, Transform parent, Material wood, Material board, Material textMaterial, AlpineWorldSettings s)
        {
            Vector3 site = Ground(terrain, node.position + Vector3.right * (s.trailWidth * .5f + 1.5f));
            var post = new GameObject("Signpost " + node.id); post.transform.SetParent(parent); post.transform.position = site;
            Box("Post", post.transform, site + Vector3.up * 1.5f, new Vector3(.16f, 3, .16f), wood);
            int row = 0;
            foreach (var destination in graph.nodes)
            {
                if (!destination.IsDestination || destination.id == node.id) continue;
                float distance, ascent; Vector3 direction;
                if (!graph.Route(node.id, destination.id, out distance, out ascent, out direction)) continue;
                var pivot = new GameObject("To " + destination.displayName); pivot.transform.SetParent(post.transform);
                pivot.transform.position = site + Vector3.up * (2.6f - row++ * .45f);
                // Local +X is the arrow direction; local -Z is the front text face.
                pivot.transform.rotation = Quaternion.LookRotation(Vector3.Cross(direction, Vector3.up), Vector3.up);
                var provenance = pivot.AddComponent<HikingSignpost>(); provenance.junctionId = node.id; provenance.destinationId = destination.id;
                provenance.distanceMeters = distance; provenance.ascentMeters = ascent; provenance.routeDirection = direction;
                var plank = Box("Board", pivot.transform, pivot.transform.position, new Vector3(2.8f, .36f, .08f), board); plank.transform.localRotation = Quaternion.identity; plank.transform.localPosition = Vector3.right * 1.5f;
                var tip = Box("Arrow tip", pivot.transform, pivot.transform.position, new Vector3(.25f, .25f, .08f), board); tip.transform.localPosition = Vector3.right * 2.9f; tip.transform.localRotation = Quaternion.Euler(0, 0, 45);
                string label = destination.displayName + "  " + (distance / 1000).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " km  " + TrailGraph.WalkingMinutes(distance, ascent) + " min";
                for (int face = 0; face < 2; face++)
                {
                    var textGo = new GameObject("Route label"); textGo.transform.SetParent(pivot.transform, false);
                    textGo.transform.localPosition = new Vector3(1.5f, 0, face == 0 ? -.051f : .051f); textGo.transform.localRotation = Quaternion.Euler(0, face == 0 ? 0 : 180, 0);
                    var text = textGo.AddComponent<TextMesh>(); text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.text = label; text.fontSize = 64; text.characterSize = .026f; text.anchor = TextAnchor.MiddleCenter; text.color = Color.black;
                    textGo.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
                    var worldText = textGo.AddComponent<WorldText>(); worldText.template = textMaterial; worldText.Refresh();
                }
            }
        }
        static void Markers(TrailGraph graph, Terrain terrain, Transform parent, Material wood, Material color)
        {
            foreach (var e in graph.edges)
            {
                float carried = 0;
                for (int i = 1; i < e.points.Count; i++)
                {
                    carried += Vector3.Distance(e.points[i - 1], e.points[i]); if (carried < 55 || i > e.points.Count - 12 || i < 12) continue;
                    carried = 0; Vector3 tangent = (e.points[i] - e.points[i - 1]).normalized;
                    Vector3 p = Ground(terrain, e.points[i] + Vector3.Cross(Vector3.up, tangent) * 3.2f);
                    Box("Trail marker " + e.id, parent, p + Vector3.up * .55f, new Vector3(.12f, 1.1f, .12f), wood);
                    Box("Easy painted band", parent, p + Vector3.up * .9f, new Vector3(.14f, .15f, .14f), color);
                }
            }
        }
    }
}

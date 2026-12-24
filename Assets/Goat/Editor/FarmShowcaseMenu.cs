using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RealisticFarmAnimals.GoatDemo.Editor
{
    public static class FarmShowcaseMenu
    {
        [MenuItem("Tools/Realistic Farm Animals Goat Demo/Open demo scene")]
        public static void Current()
        {
            var active = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            var type = active ? active.GetType().Name : "";
            string pipeline = type.Contains("HDRender") ? "HDRP" : type.Contains("Universal") ? "URP" : "Built-in";
            string sceneName = "GoatDemo_" + pipeline;

            // Find the scene by name so the menu keeps working if the package folder is moved.
            string path = null;
            foreach (var guid in AssetDatabase.FindAssets(sceneName + " t:Scene"))
            {
                var candidate = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(candidate) == sceneName) { path = candidate; break; }
            }
            if (path == null)
            {
                Debug.LogWarning("Realistic Farm Animals Goat Demo: scene '" + sceneName + "' was not found in the project.");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(path);
        }
    }
}

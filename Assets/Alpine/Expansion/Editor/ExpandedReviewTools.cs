using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace Alpine.Expansion.Editor
{
    public static class ExpandedReviewTools
    {
        [MenuItem("Alpine/Expansion/Recompute Planning Only %&r")]
        public static void Replan()
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var w=Object.FindFirstObjectByType<ExpandedWorld>();if(!w)throw new System.InvalidOperationException("Open expanded scene first.");
            string folder=Path.GetDirectoryName(SceneManager.GetActiveScene().path);var f=new ExpandedHeightfield(w.recipe);f.Generate();
            ExpandedWorldAnalysis.Prominence(f);var planner=new ExpandedCorridorPlanner(f);planner.Build();w.landmarks=f.landmarks;w.corridors=planner.corridors;w.drainage=ExpandedWorldAnalysis.Drainage(f);
            float mismatch=0;foreach(var tile in w.tiles){int n=tile.terrain.terrainData.heightmapResolution;var stored=tile.terrain.terrainData.GetHeights(0,0,n,n);for(int z=0;z<n;z++)for(int x=0;x<n;x++)mismatch=Mathf.Max(mismatch,Mathf.Abs(stored[z,x]*w.recipe.terrainHeight-f.heights[tile.z*(n-1)+z,tile.x*(n-1)+x]));}
            if(mismatch>.1f)throw new System.InvalidOperationException("Recipe no longer matches saved terrain: "+mismatch);
            string report=ExpandedWorldAnalysis.Validate(w,f)+"\nSaved terrain vs regenerated field max difference: "+mismatch+" m\nPlanning refresh including field regeneration and validation: "+timer.Elapsed.TotalSeconds.ToString("F2")+" seconds\n";
            File.WriteAllText(folder+"/PlanningRevalidation.txt",report);string previous=File.ReadAllText(folder+"/Validation.txt");int tail=previous.IndexOf("\nDeterminism:");File.WriteAllText(folder+"/Validation.txt",report+(tail>=0?previous.Substring(tail):""));ExpandedWorldBuilder.WriteData(w,f,folder);
            EditorUtility.SetDirty(w);EditorUtility.SetDirty(w.recipe);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.Refresh();Debug.Log(report);
        }
        [MenuItem("Alpine/Expansion/Diagnose Summit Approaches")]
        public static void Diagnose()
        {
            var world=Object.FindFirstObjectByType<ExpandedWorld>();var settings=Object.Instantiate(world.recipe);
            var report=new System.Text.StringBuilder();
            foreach(float limit in new[]{55f,65f,85f})
            {
                settings.maximumPlanningTerrainSlope=limit;var f=new ExpandedHeightfield(settings);f.Generate();var planner=new ExpandedCorridorPlanner(f);planner.Build();
                report.AppendLine("Cross-slope bound "+limit);
                foreach(var l in f.landmarks)if(l.kind==PlannedKind.Summit)report.AppendLine(l.id+" reachable="+l.reachable+" nearest="+l.approachDistance+"m; summit slope="+f.Slope(l.position.x,l.position.z));
            }
            Object.DestroyImmediate(settings);File.WriteAllText("Assets/Alpine/Expansion/FeasibilityDiagnostics.txt",report.ToString());Debug.Log(report.ToString());
        }
        [MenuItem("Alpine/Expansion/Validate Active World and Preserved References %&v")]
        public static void Validate()
        {
            var world=Object.FindFirstObjectByType<ExpandedWorld>();if(!world)throw new System.InvalidOperationException("Open the expanded world scene first.");
            string folder=Path.GetDirectoryName(SceneManager.GetActiveScene().path);
            var field=new ExpandedHeightfield(world.recipe);field.Generate();field.landmarks=world.landmarks;
            string report=ExpandedWorldAnalysis.Validate(world,field);
            var old=EditorSceneManager.OpenScene("Assets/Alpine/Generated/Geography/PhaseA 1/AlpineGeography.unity",OpenSceneMode.Additive);
            try
            {
                AlpineGeography geography=null;foreach(var root in old.GetRootGameObjects()){geography=root.GetComponentInChildren<AlpineGeography>();if(geography)break;}
                report+="\nPreserved 2km reference:\n"+Alpine.Editor.AlpineGeographyBuilder.Validate(geography);
            }
            finally{EditorSceneManager.CloseScene(old,true);}
            old=EditorSceneManager.OpenScene("Assets/Alpine/Generated/Slice 3/AlpineVerticalSlice.unity",OpenSceneMode.Additive);
            try
            {
                TrailGraph graph=null;Terrain terrain=null;foreach(var root in old.GetRootGameObjects()){if(!graph)graph=root.GetComponentInChildren<TrailGraph>();if(!terrain)terrain=root.GetComponentInChildren<Terrain>();}
                report+="\nPreserved vertical slice:\n"+Alpine.Editor.AlpineTrailValidator.Validate(graph,terrain,AssetDatabase.LoadAssetAtPath<AlpineWorldSettings>("Assets/Alpine/SliceSettings.asset"));
            }
            finally{EditorSceneManager.CloseScene(old,true);}
            File.WriteAllText(folder+"/ReferenceValidation.txt",report);Debug.Log(report);
        }
    }
}

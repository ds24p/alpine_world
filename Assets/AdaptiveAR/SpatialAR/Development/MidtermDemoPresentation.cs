#if UNITY_EDITOR
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using AdaptiveAR.Spatial;
namespace AdaptiveAR.SpatialEditor {
 // Presentation-only treatment, created in Play Mode by the explicit Midterm Demo command.
 // No scene assets, layout rules, eligibility, exposure semantics or adaptation policy change.
 [DefaultExecutionOrder(500)]public sealed class MidtermDemoPresentation:MonoBehaviour {
  public UnifiedInformationPresenter information;
  internal const string DiagnosticsFolder = "AlpineMidtermDemo";
  public static void WriteDiagnostic(string name, string text)
  {
      string directory = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Temp", DiagnosticsFolder));
      System.IO.Directory.CreateDirectory(directory);
      System.IO.File.WriteAllText(System.IO.Path.Combine(directory, name), text);
  }
  public void AddExistingRock(){var cam=information.viewer;var scenery=FindFirstObjectByType<TrailSceneryRenderer>();var p=scenery.data.placements.Where(p=>scenery.data.prototypes[p.prototype].category==SceneryCategory.Rock).Where(p=>{var v=cam.WorldToViewportPoint(p.position);float d=Vector3.Distance(cam.transform.position,p.position);return v.z>0&&v.x>.58f&&v.x<.9f&&v.y>.15f&&v.y<.8f&&d>12&&d<80;}).OrderBy(p=>Vector3.Distance(cam.transform.position,p.position)).FirstOrDefault();if(p==null)return;var proto=scenery.data.prototypes[p.prototype];var source=gameObject.AddComponent<AuthoredNatureLandmarks>();source.landmarks.Add(new NatureLandmarkData{id="midterm-trailside-rock",name="Trailside rock",category="Rock formation",position=p.position+Vector3.up*(proto.bottom+proto.height*.5f)*p.scale,maximumDistance=100,priority=80,briefDescription="Beside the woodland trail",description="A rock formation beside the woodland trail.",provenance="Midterm demo: existing baked scenery at "+p.position+"; source "+proto.source,informationCategory=InformationCategory.Nature,simulated=true});information.sources=information.sources.Concat(new[]{source}).ToArray();information.Rebuild();information.navigation.log.Record("MIDTERM_DEMO_NATURE_ANCHOR",source.landmarks[0].provenance);WriteDiagnostic("NatureAnchor.txt",source.landmarks[0].provenance);}
  void LateUpdate(){if(!information)return;foreach(var t in information.EnvironmentTargets){var c=t.background.color;c.a=.86f;t.background.color=c;}foreach(var image in information.viewer.GetComponentsInChildren<Image>(true)){if(image.name=="Weather study conditions"||image.name=="Walking guidance"||image.name=="Hourly weather outlook"){var c=image.color;c.a=.86f;image.color=c;}}
   // Lift only the non-recommended branch card clear of this demo junction's physical sign.
   // Keep its existing branch anchor and a short association leader; do not change eligibility.
   if(information.navigation.context.Current?.id=="merge-64255")foreach(var label in information.routes.Labels){if(!label.visible||label.data.edgeId==information.navigation.RecommendedEdgeId)continue;Vector3 old=label.panel.position;label.panel.position+=Vector3.up*.7f;Rect r=information.routes.ScreenRect(label.panel);if(r.yMax>information.viewer.pixelHeight-8){label.panel.position=old;continue;}label.leader.enabled=true;label.leader.positionCount=2;label.leader.SetPosition(0,label.anchor);label.leader.SetPosition(1,label.panel.position);}
  }
 }
}
#endif

using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using AdaptiveAR.Spatial;
namespace AdaptiveAR.SpatialEditor {
 public static class HDRPStudyFinalReview {
  [MenuItem("Tools/HDRP Feasibility/Use evaluated Physical Sky")]
  public static void Physical(){if(EditorApplication.isPlaying)throw new Exception("Stop Play Mode before changing saved sky");Select("PhysicalSky");}
  [MenuItem("Tools/HDRP Feasibility/Use evaluated Alps Field HDRI")]
  public static void Hdri(){if(EditorApplication.isPlaying)throw new Exception("Stop Play Mode before changing saved sky");Select("HDRISky");}
  static void Select(string name){var v=GameObject.Find("HDRP feasibility environment")?.GetComponent<Volume>();if(!v||v.gameObject.scene!=UnityEngine.SceneManagement.SceneManager.GetActiveScene())throw new InvalidOperationException("Open the HDRP AlpineHikingWorld scene first.");v.sharedProfile=AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/HDRPStudy/"+name+".asset");EditorUtility.SetDirty(v);EditorSceneManager.MarkSceneDirty(v.gameObject.scene);EditorSceneManager.SaveScene(v.gameObject.scene);}
  [MenuItem("Tools/HDRP Feasibility/Write technical audit")]
  public static void Audit(){
   var s=new StringBuilder("Final isolated HDRP technical audit\nUTC="+DateTime.UtcNow.ToString("o")+"\nScene="+UnityEngine.SceneManagement.SceneManager.GetActiveScene().path+"\nPlaying="+EditorApplication.isPlaying+" paused="+EditorApplication.isPaused+"\n");
   var objects=UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include,FindObjectsSortMode.None);s.AppendLine("Missing scene scripts="+objects.Sum(g=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g)));
   var renderers=UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None);s.AppendLine("Missing scene renderer material slots="+renderers.Sum(r=>r.sharedMaterials.Count(m=>!m)));
   var scenery=UnityEngine.Object.FindFirstObjectByType<TrailSceneryRenderer>();
   var mats=renderers.SelectMany(r=>r.sharedMaterials).Concat(scenery.data.prototypes.SelectMany(p=>p.near.Concat(p.medium).Concat(p.far)).SelectMany(p=>p.materials)).Append(UnityEngine.Object.FindFirstObjectByType<SpatialAnnotationPresenter>().lineMaterial).Where(m=>m).Distinct().ToArray();
   s.AppendLine("Active/baked/runtime-line materials checked="+mats.Length);foreach(var m in mats)s.AppendLine("MATERIAL "+m.name+" shader="+m.shader?.name+" supported="+(m.shader&&m.shader.isSupported)+" compileErrors="+(m.shader&&ShaderUtil.ShaderHasError(m.shader)));
   s.AppendLine("Scene/baked unsupported or failed materials="+mats.Count(m=>!m.shader||!m.shader.isSupported||ShaderUtil.ShaderHasError(m.shader)||m.shader.name=="Hidden/InternalErrorShader"));
   foreach(string guid in AssetDatabase.FindAssets("t:Shader",new[]{"Assets"})){var p=AssetDatabase.GUIDToAssetPath(guid);var shader=AssetDatabase.LoadAssetAtPath<Shader>(p);if(shader&&ShaderUtil.ShaderHasError(shader))s.AppendLine("OTHER IMPORTED SHADER ERROR "+p+"\n"+string.Join("\n",ShaderUtil.GetShaderMessages(shader).Select(e=>e.message)));}
   var v=GameObject.Find("HDRP feasibility environment").GetComponent<Volume>();s.AppendLine("Saved sky profile="+AssetDatabase.GetAssetPath(v.sharedProfile));foreach(var c in v.sharedProfile.components)s.AppendLine("VOLUME "+c.GetType().Name+" active="+c.active);
   var cam=Camera.main;var hd=cam.GetComponent<HDAdditionalCameraData>();s.AppendLine("Camera FOV="+cam.fieldOfView+" near="+cam.nearClipPlane+" far="+cam.farClipPlane+" AA="+hd.antialiasing+" dynamicResolution="+hd.allowDynamicResolution+" customLOD="+hd.renderingPathCustomFrameSettings.lodBias);
   var light=RenderSettings.sun.GetComponent<HDAdditionalLightData>();s.AppendLine("Sun lux="+RenderSettings.sun.intensity+" kelvin="+RenderSettings.sun.colorTemperature);var so=new SerializedObject(light);var shadow=so.FindProperty("m_ShadowResolution");if(shadow!=null)s.AppendLine("Shadow override="+shadow.FindPropertyRelative("m_Override").intValue+" useOverride="+shadow.FindPropertyRelative("m_UseOverride").boolValue);
   s.AppendLine("Saved optional trail constraint enabled="+UnityEngine.Object.FindFirstObjectByType<TrailMovementConstraint>().constraintEnabled);
   MidtermDemoPresentation.WriteDiagnostic("FinalTechnicalAudit.txt",s.ToString());
  }
 }
}

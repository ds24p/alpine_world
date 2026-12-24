using System.IO;
using System.Linq;
using Alpine;
using AdaptiveAR.Validation;
using UnityEditor;
using UnityEngine;

namespace AdaptiveAR.EditorTools
{
    [InitializeOnLoad]
    public static class HikingMovementValidation
    {
        const string Output = "Assets/AdaptiveAR/Reports/RuntimeValidation.txt";
        static HikingMovementValidation() { EditorApplication.playModeStateChanged += Changed; EditorApplication.update += Poll; }
        [MenuItem("Adaptive AR/Milestone 1/Run Play Mode Movement Checks")]
        public static void Start()
        {
            if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Exit Play mode before starting checks.");
            var plan = new WalkingChecks();
            var graph = HikingMilestoneEditor.InScene<TrailGraph>().FirstOrDefault();
            if (graph)
            {
                foreach (TrailDifficulty d in System.Enum.GetValues(typeof(TrailDifficulty)))
                {
                    var e = graph.edges.Where(e => e.difficulty == d && e.points.Count > 30).OrderByDescending(e => e.Length).FirstOrDefault();
                    if (e == null) continue;
                    int best = 15; float grade = 0;
                    for (int i = 15; i < e.points.Count - 16; i++) { Vector3 delta = e.points[i] - e.points[i-1]; float g = Mathf.Abs(delta.y) / Mathf.Max(.01f, new Vector2(delta.x,delta.z).magnitude); if (g > grade) { grade = g; best = i; } }
                    Add(plan, "Existing " + d + " trail " + e.id, e, Mathf.Max(0,best-5), 14);
                }
                bool found = false;
                foreach (var e in graph.edges.Where(e => e.points.Count > 30))
                {
                    for (int i=10;i<e.points.Count-12;i++)if(Mathf.FloorToInt(e.points[i-1].x/1000)!=Mathf.FloorToInt(e.points[i].x/1000)||Mathf.FloorToInt(e.points[i-1].z/1000)!=Mathf.FloorToInt(e.points[i].z/1000)) { Add(plan,"Existing trail across Terrain boundary "+e.id,e,i-7,16); found=true;break; }
                    if(found)break;
                }
            }
            File.WriteAllText("Assets/AdaptiveAR/Reports/WalkingCases.json", JsonUtility.ToJson(plan,true));
            SessionState.SetString("AdaptiveARWalkingPlan", JsonUtility.ToJson(plan));
            EditorApplication.isPlaying = true;
        }
        static void Add(WalkingChecks plan,string name,TrailEdge edge,int start,int count)
        { plan.cases.Add(new WalkingCheck {name=name,points=edge.points.Skip(start).Take(count).ToList()}); }
        static void Changed(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                string plan=SessionState.GetString("AdaptiveARWalkingPlan","");if(plan.Length==0)return;
                var probe=new GameObject("Temporary hiking movement verification").AddComponent<HikingMovementProbe>();probe.plan=JsonUtility.FromJson<WalkingChecks>(plan);probe.reportPath=Output;
            }
            if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("AdaptiveARVerifyAfterPlay",false))
            {SessionState.SetBool("AdaptiveARVerifyAfterPlay",false);EditorApplication.delayCall+=HikingMilestoneEditor.VerifyPreservation;}
        }
        static void Poll()
        {
            if(!EditorApplication.isPlaying)return;var probe=Object.FindFirstObjectByType<HikingMovementProbe>();if(!probe||!probe.finished)return;
            SessionState.SetString("AdaptiveARWalkingPlan","");SessionState.SetBool("AdaptiveARVerifyAfterPlay",true);EditorApplication.isPlaying=false;
        }
    }
}

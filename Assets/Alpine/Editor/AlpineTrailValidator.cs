using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEditor;

namespace Alpine.Editor
{
    public static class AlpineTrailValidator
    {
        [MenuItem("Alpine/Validate Active Trail Network")]
        public static void ValidateActive()
        {
            var graph = Object.FindFirstObjectByType<TrailGraph>(); var terrain = Object.FindFirstObjectByType<Terrain>();
            var settings = AssetDatabase.LoadAssetAtPath<AlpineWorldSettings>("Assets/Alpine/SliceSettings.asset");
            if (!graph || !terrain || !settings) { Debug.LogError("Missing graph, terrain, or SliceSettings."); return; }
            Debug.Log(Validate(graph, terrain, settings));
        }
        public static string Validate(TrailGraph graph, Terrain terrain, AlpineWorldSettings settings)
        {
            var errors = new List<string>(); var ids = new HashSet<string>();
            float maxGrade = 0, maxMismatch = 0;
            foreach (var n in graph.nodes) if (string.IsNullOrEmpty(n.id) || !ids.Add(n.id)) errors.Add("Invalid/duplicate node ID: " + n.id);
            if (errors.Count > 0) return "FAIL\n" + string.Join("\n", errors);
            foreach (var n in graph.nodes)
            {
                float d, a; Vector3 dir;
                if (!graph.Route("start", n.id, out d, out a, out dir)) errors.Add("Unreachable node: " + n.id);
                int degree = graph.edges.FindAll(e => e.from == n.id || e.to == n.id).Count;
                if (n.kind == TrailNodeKind.Junction && degree < 3) errors.Add("Junction has fewer than three branches: " + n.id);
            }
            foreach (var e in graph.edges)
            {
                if (graph.Node(e.from) == null || graph.Node(e.to) == null || e.points.Count < 2) { errors.Add("Missing trail segment/endpoints: " + e.id); continue; }
                if (Vector3.Distance(e.points[0], graph.Node(e.from).position) > .15f || Vector3.Distance(e.points[e.points.Count - 1], graph.Node(e.to).position) > .15f) errors.Add("Disconnected endpoints: " + e.id);
                for (int i = 1; i < e.points.Count; i++)
                {
                    Vector3 a = e.points[i - 1], b = e.points[i];
                    if (Vector3.Distance(a, b) > 3) errors.Add("Missing samples: " + e.id);
                    // Check at 0.5 m intervals, including across terrain cell boundaries.
                    int steps = Mathf.CeilToInt(Vector3.Distance(a, b) / .5f);
                    Vector3 last = a;
                    for (int k = 0; k <= steps; k++)
                    {
                        Vector3 p = Vector3.Lerp(a, b, k / (float)Mathf.Max(1, steps));
                        float h = terrain.SampleHeight(p) + terrain.transform.position.y;
                        maxMismatch = Mathf.Max(maxMismatch, Mathf.Abs(h - p.y));
                        Vector3 grounded = new Vector3(p.x, h, p.z);
                        if (k > 0) maxGrade = Mathf.Max(maxGrade, Mathf.Atan2(Mathf.Abs(grounded.y - last.y), Vector2.Distance(new Vector2(p.x, p.z), new Vector2(last.x, last.z))) * Mathf.Rad2Deg);
                        last = grounded;
                    }
                }
            }
            if (maxGrade > settings.maxGradeDegrees) errors.Add("Excessive trail grade.");
            if (maxMismatch > .15f) errors.Add("Trail does not match terrain height.");
            var alpha = terrain.terrainData.GetAlphamaps(0, 0, terrain.terrainData.alphamapWidth, terrain.terrainData.alphamapHeight);
            foreach (var e in graph.edges) foreach (var p in e.points)
            {
                int x = Mathf.Clamp(Mathf.RoundToInt(p.x / terrain.terrainData.size.x * (alpha.GetLength(1) - 1)), 0, alpha.GetLength(1) - 1);
                int z = Mathf.Clamp(Mathf.RoundToInt(p.z / terrain.terrainData.size.z * (alpha.GetLength(0) - 1)), 0, alpha.GetLength(0) - 1);
                if (alpha.GetLength(2) < 3 || alpha[z, x, 2] < .2f) { errors.Add("Missing gravel paint: " + e.id); break; }
                RaycastHit hit;
                var collider = terrain.GetComponent<TerrainCollider>();
                if (collider == null || !collider.enabled || !collider.Raycast(new Ray(p + Vector3.up * 3, Vector3.down), out hit, 4)) { errors.Add("Missing Terrain collision: " + e.id); break; }
            }
            var signs = Object.FindObjectsByType<HikingSignpost>(FindObjectsSortMode.None);
            foreach (var node in graph.nodes) if (node.kind == TrailNodeKind.Junction)
            foreach (var destination in graph.nodes) if (destination.IsDestination && node.id != destination.id)
            {
                var sign = System.Array.Find(signs, s => s.junctionId == node.id && s.destinationId == destination.id);
                float d, a; Vector3 direction;
                if (!graph.Route(node.id, destination.id, out d, out a, out direction) || sign == null) { errors.Add("Missing sign destination: " + node.id + " -> " + destination.id); continue; }
                if (Mathf.Abs(sign.distanceMeters - d) > .1f || Mathf.Abs(sign.ascentMeters - a) > .1f || Vector3.Angle(sign.transform.right, direction) > 1) errors.Add("Incorrect sign metrics/direction: " + destination.id);
            }
            var report = new StringBuilder(errors.Count == 0 ? "PASS" : "FAIL");
            report.AppendFormat(" | Nodes: {0}; edges: {1}; signs: {2}; max grade: {3:F2} deg; max terrain mismatch: {4:F3} m", graph.nodes.Count, graph.edges.Count, signs.Length, maxGrade, maxMismatch);
            foreach (string error in errors) report.AppendLine().Append(error);
            return report.ToString();
        }
    }
}

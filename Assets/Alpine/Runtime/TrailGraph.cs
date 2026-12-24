using System;
using System.Collections.Generic;
using UnityEngine;

namespace Alpine
{
    public enum TrailNodeKind { Start, Junction, Hut, Lake, Summit, Waypoint }
    public enum TrailDifficulty { Easy, Moderate, Difficult }

    [Serializable] public class TrailNode
    {
        public string id, displayName;
        public TrailNodeKind kind;
        public Vector3 position;
        public bool IsDestination => kind == TrailNodeKind.Hut || kind == TrailNodeKind.Lake || kind == TrailNodeKind.Summit || kind == TrailNodeKind.Start;
    }

    [Serializable] public class TrailEdge
    {
        public string id, from, to;
        public TrailDifficulty difficulty;
        public List<Vector3> points = new List<Vector3>();
        public float Length { get { float d = 0; for (int i = 1; i < points.Count; i++) d += Vector3.Distance(points[i - 1], points[i]); return d; } }
        public float Ascent(bool reverse)
        {
            float gain = 0;
            for (int i = 1; i < points.Count; i++) gain += Mathf.Max(0, (points[i].y - points[i - 1].y) * (reverse ? -1 : 1));
            return gain;
        }
    }

    public class TrailGraph : MonoBehaviour
    {
        public List<TrailNode> nodes = new List<TrailNode>();
        public List<TrailEdge> edges = new List<TrailEdge>();
        public bool drawGizmos = true, drawControlPoints;
        public TrailNode Node(string id) => nodes.Find(n => n.id == id);

        // Dijkstra by measured 3D route length. Ascent and initial heading follow that same route.
        public bool Route(string from, string to, out float distance, out float ascent, out Vector3 direction)
        {
            distance = ascent = 0; direction = Vector3.zero;
            if (Node(from) == null || Node(to) == null) return false;
            var costs = new Dictionary<string, float>();
            var previous = new Dictionary<string, TrailEdge>();
            var open = new HashSet<string>();
            foreach (var n in nodes) { costs[n.id] = float.PositiveInfinity; open.Add(n.id); }
            costs[from] = 0;
            while (open.Count > 0)
            {
                string current = null; float best = float.PositiveInfinity;
                foreach (var id in open) if (costs[id] < best) { current = id; best = costs[id]; }
                if (current == null) break;
                open.Remove(current);
                if (current == to) break;
                foreach (var e in edges)
                {
                    if (e.points.Count < 2) continue;
                    string next = e.from == current ? e.to : e.to == current ? e.from : null;
                    if (next == null || !open.Contains(next)) continue;
                    float candidate = best + e.Length;
                    if (candidate < costs[next]) { costs[next] = candidate; previous[next] = e; }
                }
            }
            if (float.IsInfinity(costs[to])) return false;
            distance = costs[to];
            string step = to;
            while (step != from)
            {
                var e = previous[step]; bool reverse = e.from == step;
                ascent += e.Ascent(reverse);
                string parent = reverse ? e.to : e.from;
                if (parent == from)
                    direction = reverse ? e.points[e.points.Count - 2] - e.points[e.points.Count - 1] : e.points[1] - e.points[0];
                step = parent;
            }
            direction.y = 0; direction.Normalize(); return true;
        }

        // Naismith-style approximation: 5 km/h plus one hour per 600 m ascent; no descent penalty.
        public static int WalkingMinutes(float meters, float ascent) => Mathf.CeilToInt(60 * (meters / 5000f + ascent / 600f));
        void OnDrawGizmos()
        {
            if (!drawGizmos) return;
            foreach (var n in nodes) { Gizmos.color = Color.cyan; Gizmos.DrawSphere(n.position + Vector3.up, 2); }
            foreach (var e in edges)
            {
                Gizmos.color = e.difficulty == TrailDifficulty.Easy ? Color.green : e.difficulty == TrailDifficulty.Moderate ? Color.yellow : Color.red;
                for (int i = 1; i < e.points.Count; i++) Gizmos.DrawLine(e.points[i - 1] + Vector3.up * .2f, e.points[i] + Vector3.up * .2f);
                if (drawControlPoints) foreach (var p in e.points) Gizmos.DrawSphere(p, .3f);
            }
        }
    }
}

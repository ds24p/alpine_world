using System.Collections.Generic;
using UnityEngine;

namespace Alpine.Editor
{
    public static class TrailNetworkGenerator
    {
        public static float Height(float x, float z, AlpineWorldSettings s)
        {
            float u = x / s.worldSize, v = z / s.worldSize;
            float ridge = Mathf.Pow(Mathf.Abs(u - .5f) * 2, 3) * (.55f + .45f * Mathf.PerlinNoise(u * 5 + s.seed * .01f, v * 5));
            float north = Mathf.Pow(Mathf.Clamp01((v - .6f) / .4f), 2) * .7f;
            return 15 + 35 * v + s.relief * (ridge + north) + 3 * Mathf.PerlinNoise(u * 12 + s.seed * .017f, v * 12);
        }

        public static void Build(TrailGraph graph, AlpineWorldSettings s)
        {
            AddNode(graph, s, "start", "Start / Valley", TrailNodeKind.Start, .50f, .12f);
            AddNode(graph, s, "j1", "J1", TrailNodeKind.Junction, .49f, .23f);
            AddNode(graph, s, "j2", "J2", TrailNodeKind.Junction, .38f, .33f);
            AddNode(graph, s, "hut-a", "Hut A", TrailNodeKind.Hut, .69f, .26f);
            Connect(graph, s, "start", "j1", -.012f);
            Connect(graph, s, "start", "j2", -.035f);
            Connect(graph, s, "j1", "j2", .018f);
            Connect(graph, s, "j1", "hut-a", -.02f);
            Connect(graph, s, "j2", "hut-a", .09f);
        }
        static void AddNode(TrailGraph g, AlpineWorldSettings s, string id, string name, TrailNodeKind kind, float x, float z)
        {
            x *= s.worldSize; z *= s.worldSize;
            g.nodes.Add(new TrailNode { id = id, displayName = name, kind = kind, position = new Vector3(x, Height(x, z, s), z) });
        }
        static void Connect(TrailGraph g, AlpineWorldSettings s, string a, string b, float bend)
        {
            var e = new TrailEdge { id = a + "--" + b, from = a, to = b, difficulty = TrailDifficulty.Easy };
            Vector3 start = g.Node(a).position, end = g.Node(b).position;
            Vector3 side = Vector3.Cross(Vector3.up, (end - start).normalized);
            int steps = Mathf.CeilToInt(Vector3.Distance(start, end) / 2);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector3 p = Vector3.Lerp(start, end, t) + side * (Mathf.Sin(t * Mathf.PI) * bend * s.worldSize);
                p.y = Height(p.x, p.z, s); e.points.Add(p);
            }
            g.edges.Add(e);
        }
    }

    public static class TrailTerrainCarver
    {
        // Rasterize segment corridors, averaging overlapping profiles before applying a smooth shoulder.
        // Shared node heights and one union pass prevent order-dependent junction cracks.
        public static float[,] Carve(float[,] heights, TrailGraph graph, AlpineWorldSettings s, float terrainHeight)
        {
            int n = heights.GetLength(0);
            float cell = s.worldSize / (n - 1);
            var sum = new float[n, n]; var weights = new float[n, n]; var influence = new float[n, n];
            float half = s.trailWidth * .5f, radius = half + s.shoulder;
            foreach (var e in graph.edges)
            for (int i = 1; i < e.points.Count; i++)
            {
                Vector3 a = e.points[i - 1], b = e.points[i];
                int minX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - radius) / cell));
                int maxX = Mathf.Min(n - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + radius) / cell));
                int minZ = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, b.z) - radius) / cell));
                int maxZ = Mathf.Min(n - 1, Mathf.CeilToInt((Mathf.Max(a.z, b.z) + radius) / cell));
                for (int z = minZ; z <= maxZ; z++) for (int x = minX; x <= maxX; x++)
                {
                    float t; float d = Distance(x * cell, z * cell, a, b, out t);
                    if (d > radius) continue;
                    float w = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(half, radius, d));
                    float profile = Mathf.Lerp(a.y, b.y, t) / terrainHeight;
                    sum[z, x] += profile * w; weights[z, x] += w; influence[z, x] = Mathf.Max(influence[z, x], w);
                }
            }
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
                if (weights[z, x] > 0) heights[z, x] = Mathf.Lerp(heights[z, x], sum[z, x] / weights[z, x], influence[z, x]);
            return heights;
        }
        public static float Distance(float x, float z, Vector3 a, Vector3 b, out float t)
        {
            Vector2 ab = new Vector2(b.x - a.x, b.z - a.z);
            t = Mathf.Clamp01(Vector2.Dot(new Vector2(x - a.x, z - a.z), ab) / Mathf.Max(.0001f, ab.sqrMagnitude));
            return Vector2.Distance(new Vector2(x, z), new Vector2(a.x, a.z) + ab * t);
        }
        public static void Paint(TerrainData data, TrailGraph graph, AlpineWorldSettings s)
        {
            int n = data.alphamapResolution;
            float cell = s.worldSize / (n - 1);
            var path = new float[n, n];
            float radius = s.trailWidth * .5f + 1;
            foreach (var e in graph.edges) for (int i = 1; i < e.points.Count; i++)
            {
                Vector3 a = e.points[i - 1], b = e.points[i];
                int minX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - radius) / cell)), maxX = Mathf.Min(n - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + radius) / cell));
                int minZ = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, b.z) - radius) / cell)), maxZ = Mathf.Min(n - 1, Mathf.CeilToInt((Mathf.Max(a.z, b.z) + radius) / cell));
                for (int z = minZ; z <= maxZ; z++) for (int x = minX; x <= maxX; x++)
                {
                    float t; float d = Distance(x * cell, z * cell, a, b, out t);
                    path[z, x] = Mathf.Max(path[z, x], 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(s.trailWidth * .35f, radius, d)));
                }
            }
            var alpha = new float[n, n, 3];
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
            {
                float rock = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(22, 42, data.GetSteepness(x / (float)(n - 1), z / (float)(n - 1))));
                alpha[z, x, 0] = (1 - path[z, x]) * (1 - rock);
                alpha[z, x, 1] = (1 - path[z, x]) * rock;
                alpha[z, x, 2] = path[z, x];
            }
            data.SetAlphamaps(0, 0, alpha);
        }
    }
}

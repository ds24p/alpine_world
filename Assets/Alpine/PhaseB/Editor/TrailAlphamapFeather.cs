using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Alpine.PhaseB.Editor
{
    /// <summary>Feathers only the existing mixed dirt/gravel shoulder on the control map.</summary>
    public static class TrailAlphamapFeather
    {
        const float Blend = .60f;
        const float MaximumWeightChange = .14f;

        public static TerrainData[] Apply(IEnumerable<Terrain> terrains)
        {
            var tiles = terrains.ToArray();
            if (tiles.Length == 0) return Array.Empty<TerrainData>();

            var first = tiles[0].terrainData;
            int width = first.alphamapWidth, height = first.alphamapHeight;
            var size = new Vector2(first.size.x, first.size.z);
            var origin = new Vector2(tiles.Min(t => t.transform.position.x), tiles.Min(t => t.transform.position.z));
            var sources = new Dictionary<Vector2Int, float[,]>();
            var coordinates = new Vector2Int[tiles.Length];
            var basinLayers = new int[tiles.Length];
            var assets = new HashSet<TerrainData>();

            // Read all masks before adjusting any tile. The two sides of a boundary use the same source samples.
            for (int i = 0; i < tiles.Length; i++)
            {
                var terrain = tiles[i];
                var data = terrain.terrainData;
                var layers = data.terrainLayers;
                var position = terrain.transform.position;
                var tile = new Vector2((position.x - origin.x) / size.x, (position.z - origin.y) / size.y);
                var index = Vector2Int.RoundToInt(tile);
                if (width < 3 || height < 3 || !assets.Add(data) ||
                    data.alphamapWidth != width || data.alphamapHeight != height ||
                    data.size.x != size.x || data.size.z != size.y ||
                    (tile - (Vector2)index).sqrMagnitude > .000001f ||
                    layers.Length < 3 || layers[^2] != first.terrainLayers[^2] || layers[^1] != first.terrainLayers[^1] ||
                    !layers[^2] || !layers[^1] || layers[^2] == layers[^1])
                    throw new InvalidOperationException("Trail feathering requires distinct terrain assets on one aligned control-map grid with shared dirt and gravel layers.");

                coordinates[i] = index;
                basinLayers[i] = Array.FindIndex(layers, layer => layer && layer.diffuseTexture &&
                    layer.diffuseTexture.name.IndexOf("Basin floor", StringComparison.OrdinalIgnoreCase) >= 0);
                var alpha = data.GetAlphamaps(0, 0, width, height);
                var mask = new float[height, width];
                int dirt = layers.Length - 2;
                for (int z = 0; z < height; z++)
                for (int x = 0; x < width; x++)
                    mask[z, x] = alpha[z, x, dirt] + alpha[z, x, dirt + 1];

                sources.Add(index, mask);
            }

            var changedAssets = new List<TerrainData>();
            for (int i = 0; i < tiles.Length; i++)
            {
                var terrain = tiles[i];
                var data = terrain.terrainData;
                var coord = coordinates[i];
                var mask = sources[coord];
                sources.TryGetValue(coord + Vector2Int.left, out var left);
                sources.TryGetValue(coord + Vector2Int.right, out var right);
                sources.TryGetValue(coord + Vector2Int.down, out var bottom);
                sources.TryGetValue(coord + Vector2Int.up, out var top);
                var alpha = data.GetAlphamaps(0, 0, width, height);
                int dirt = data.alphamapLayers - 2;
                int basin = basinLayers[i];
                bool changed = false;

                for (int z = 0; z < height; z++)
                for (int x = 0; x < width; x++)
                {
                    float current = mask[z, x];
                    if (current <= 0f || current >= .94f || basin >= 0 && basin < dirt && alpha[z, x, basin] > 0f)
                        continue;

                    // Adjacent tiles share the border sample, so take the next sample into that tile.
                    float west = x > 0 ? mask[z, x - 1] : left != null ? left[z, width - 2] : current;
                    float east = x < width - 1 ? mask[z, x + 1] : right != null ? right[z, 1] : current;
                    float south = z > 0 ? mask[z - 1, x] : bottom != null ? bottom[height - 2, x] : current;
                    float north = z < height - 1 ? mask[z + 1, x] : top != null ? top[1, x] : current;
                    float mean = (west + east + south + north) * .25f;
                    float coreProtection = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.70f, .94f, current));
                    float delta = Mathf.Clamp((mean - current) * Blend * coreProtection,
                        -MaximumWeightChange, MaximumWeightChange);
                    // Do not widen the painted footprint or move samples across the trail-majority contour.
                    float target = current < .5f
                        ? Mathf.Clamp(current + delta, Mathf.Min(current, 2f / 255f), 126f / 255f)
                        : Mathf.Clamp(current + delta, 129f / 255f, .94f);
                    if (Mathf.Abs(target - current) < .5f / 255f) continue;

                    float background = 0f;
                    for (int layer = 0; layer < dirt; layer++) background += alpha[z, x, layer];
                    if (background <= 0f) continue;

                    float trailScale = target / current;
                    float backgroundScale = (1f - target) / background;
                    for (int layer = 0; layer < dirt; layer++) alpha[z, x, layer] *= backgroundScale;
                    alpha[z, x, dirt] *= trailScale;
                    alpha[z, x, dirt + 1] *= trailScale;
                    changed = true;
                }

                if (!changed) continue;
                data.SetAlphamaps(0, 0, alpha);
                terrain.Flush();
                changedAssets.Add(data);
            }
            return changedAssets.ToArray();
        }
    }
}


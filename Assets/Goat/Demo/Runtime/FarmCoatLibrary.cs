using System;
using System.Collections.Generic;
using UnityEngine;

namespace RealisticFarmAnimals.GoatDemo
{
    public sealed class FarmCoatLibrary : ScriptableObject
    {
        [Serializable]
        public struct MaterialPair
        {
            public Material original;
            public Material alternate;
            public int variant;
        }

        [Serializable]
        public struct Coat
        {
            public string animal;
            public string displayName;
        }

        public MaterialPair[] materials = Array.Empty<MaterialPair>();
        public Coat[] coats = Array.Empty<Coat>();

        public int GetVariantCount(GameObject model)
        {
            if (!model)
                return 0;
            int count = 0;
            foreach (var coat in coats)
                if (coat.animal == model.name)
                    count++;
            return count;
        }

        public string GetDisplayName(GameObject model) => GetDisplayName(model, 1);

        public string GetDisplayName(GameObject model, int variantIndex)
        {
            if (!model)
                return null;
            if (variantIndex == 0)
                return "Original";
            foreach (var coat in coats)
                if (coat.animal == model.name && --variantIndex == 0)
                    return coat.displayName;
            return null;
        }

        public void Apply(GameObject model, bool alternate) => Apply(model, alternate ? 1 : 0);

        public void Apply(GameObject model, int variantIndex)
        {
            if (!model)
                return;
            var lookup = new Dictionary<Material, Material>();
            foreach (var pair in materials)
                if (pair.original && pair.alternate && Mathf.Max(1, pair.variant) == variantIndex)
                    lookup[pair.original] = pair.alternate;

            foreach (var pair in materials)
            {
                if (!pair.original || !pair.alternate)
                    continue;
                lookup[pair.alternate] = lookup.TryGetValue(pair.original, out var replacement)
                    ? replacement : pair.original;
            }

            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var slots = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] && lookup.TryGetValue(slots[i], out var replacement) && replacement != slots[i])
                    {
                        slots[i] = replacement;
                        changed = true;
                    }
                }
                if (changed)
                    renderer.sharedMaterials = slots;
            }
        }
    }
}

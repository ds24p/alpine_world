using UnityEngine;

namespace Alpine
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class TarnSurfaceRipples : MonoBehaviour
    {
        static readonly int BaseMapTransform = Shader.PropertyToID("_BaseColorMap_ST");

        [SerializeField] Vector2 drift = new Vector2(.025f, .013f);

        MeshRenderer surface;
        MaterialPropertyBlock properties;
        Vector2 tiling;
        Vector2 offset;

        void OnEnable()
        {
            surface = GetComponent<MeshRenderer>();
            properties = new MaterialPropertyBlock();
            tiling = surface.sharedMaterial.GetTextureScale("_BaseColorMap");
            offset = surface.sharedMaterial.GetTextureOffset("_BaseColorMap");
        }

        void LateUpdate()
        {
            if (!surface.isVisible) return;

            surface.GetPropertyBlock(properties);
            properties.SetVector(BaseMapTransform, new Vector4(tiling.x, tiling.y,
                Mathf.Repeat(offset.x + Time.time * drift.x, 1f),
                Mathf.Repeat(offset.y + Time.time * drift.y, 1f)));
            surface.SetPropertyBlock(properties);
        }

        void OnDisable()
        {
            if (!surface) return;

            surface.GetPropertyBlock(properties);
            properties.SetVector(BaseMapTransform, new Vector4(tiling.x, tiling.y, offset.x, offset.y));
            surface.SetPropertyBlock(properties);
        }
    }
}


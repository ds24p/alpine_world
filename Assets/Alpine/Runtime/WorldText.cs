using UnityEngine;
namespace Alpine
{
    // A depth-tested world-space font material prevents the far-side label showing through its board.
    [ExecuteAlways, RequireComponent(typeof(TextMesh))]
    public class WorldText : MonoBehaviour
    {
        public Material template;
        Material instance;
        TextMesh text;
        void OnEnable()
        {
            text = GetComponent<TextMesh>();
            Font.textureRebuilt += Rebuild;
            Refresh();
        }
        public void Refresh()
        {
            if (template == null || text == null || text.font == null) return;
            if (instance == null) instance = new Material(template) { hideFlags = HideFlags.HideAndDontSave };
            text.font.RequestCharactersInTexture(text.text, text.fontSize, text.fontStyle);
            instance.mainTexture = text.font.material.mainTexture;
            GetComponent<MeshRenderer>().sharedMaterial = instance;
        }
        void Rebuild(Font font) { if (text != null && font == text.font) Refresh(); }
        void OnDisable()
        {
            Font.textureRebuilt -= Rebuild;
            if (instance != null) { if (Application.isPlaying) Destroy(instance); else DestroyImmediate(instance); }
        }
    }
}

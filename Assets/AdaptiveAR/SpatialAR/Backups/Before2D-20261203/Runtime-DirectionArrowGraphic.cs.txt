using UnityEngine;
using UnityEngine.UI;
namespace AdaptiveAR.Spatial
{
    /// <summary>A compact three-stroke arrow oriented from the real trail bearing.</summary>
    public sealed class DirectionArrowGraphic:MonoBehaviour
    {
        public Color color=Color.white;
        public bool raycastTarget;
        Image[] strokes;
        Vector2 lastDirection;Color lastColor;
        void Awake()
        {
            strokes=new[]{Stroke("Shaft",new Vector2(2.5f,28),new Vector2(0,-1),0),Stroke("Arrow left",new Vector2(2.5f,12),new Vector2(-4,10.5f),-45),Stroke("Arrow right",new Vector2(2.5f,12),new Vector2(4,10.5f),45)};
        }
        Image Stroke(string name,Vector2 size,Vector2 position,float angle)
        {var r=MinimalARWidgets.Rect(name,transform,size,position);r.localRotation=Quaternion.Euler(0,0,angle);var image=r.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;return image;}
        public void SetDirection(Vector2 direction)
        {if(direction.sqrMagnitude<.0001f)direction=Vector2.up;direction.Normalize();if((direction-lastDirection).sqrMagnitude>.00002f){transform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(-direction.x,direction.y)*Mathf.Rad2Deg);lastDirection=direction;}if(color!=lastColor){foreach(var stroke in strokes)stroke.color=color;lastColor=color;}}
    }
}

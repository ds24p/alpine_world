using UnityEngine;
using UnityEngine.UI;
namespace AdaptiveAR.Spatial
{
    public sealed class WeatherIconGraphic:MonoBehaviour
    {
        StudyWeatherCondition condition;public bool raycastTarget;GameObject sun,cloud,rain;public RectTransform rectTransform=>GetComponent<RectTransform>();
        public StudyWeatherCondition Condition{get=>condition;set{condition=value;Build();sun.SetActive(value==StudyWeatherCondition.Sunny||value==StudyWeatherCondition.PartlyCloudy);cloud.SetActive(value!=StudyWeatherCondition.Sunny);rain.SetActive(value==StudyWeatherCondition.Rainy);}}
        void Build(){if(sun)return;sun=Group("Sun");cloud=Group("Cloud");rain=Group("Rain");var yellow=new Color(1,.83f,.3f);Shape(sun.transform,"Sun disc",new Vector2(-7,5),new Vector2(13,13),yellow,true);for(int i=0;i<8;i++){float a=i*45*Mathf.Deg2Rad;Shape(sun.transform,"Ray",new Vector2(-7,5)+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*10,new Vector2(4,1.5f),yellow,false,i*45);}var grey=new Color(.83f,.9f,.96f);Shape(cloud.transform,"Cloud left",new Vector2(-6,0),new Vector2(13,13),grey,true);Shape(cloud.transform,"Cloud top",new Vector2(2,4),new Vector2(17,17),grey,true);Shape(cloud.transform,"Cloud right",new Vector2(10,0),new Vector2(13,13),grey,true);Shape(cloud.transform,"Cloud base",new Vector2(2,-3),new Vector2(20,7),grey,true);for(int i=0;i<3;i++)Shape(rain.transform,"Rain drop",new Vector2(-7+i*7,-11),new Vector2(2,7),new Color(.36f,.72f,1),false,-30);}
        GameObject Group(string name)=>MinimalARWidgets.Rect(name,transform,new Vector2(36,30),Vector2.zero).gameObject;
        static void Shape(Transform parent,string name,Vector2 position,Vector2 size,Color color,bool rounded,float angle=0){var r=MinimalARWidgets.Rect(name,parent,size,position);r.localRotation=Quaternion.Euler(0,0,angle);var image=r.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;if(rounded){image.sprite=MinimalARWidgets.Rounded;image.type=Image.Type.Simple;}}
    }
}
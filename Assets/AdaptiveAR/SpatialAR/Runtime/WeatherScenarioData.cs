using UnityEngine;
namespace AdaptiveAR.Spatial
{
    public enum StudyWeatherCondition{Sunny,PartlyCloudy,Cloudy,Rainy}
    [System.Serializable]public struct StudyWeatherHour{public int hoursAhead;public float temperatureCelsius;public StudyWeatherCondition condition;}
    [CreateAssetMenu(menuName="Adaptive AR/Simulated Weather Scenario")]
    public sealed class WeatherScenarioData:ScriptableObject
    {
        public string scenarioId="alpine-clear-study-01";
        public bool temperatureAvailable=true,conditionAvailable=true,windAvailable=true,visibilityAvailable=true;
        public float temperatureCelsius=12,windKilometresPerHour=8,visibilityKilometres=12;
        public string condition="Clear";
        public bool windDirectionAvailable;
        public string windDirection,additionalInformation;
        [Tooltip("Optional authored study warning. Empty means unavailable, not suppressed.")]
        public string safetyWarning;
        [Tooltip("Explicitly authored simulated study data, never a live forecast.")]
        public StudyWeatherHour[] upcomingHours;
        public static StudyWeatherHour[] AuthoredOutlook()=>new[]{new StudyWeatherHour{hoursAhead=1,temperatureCelsius=13,condition=StudyWeatherCondition.Sunny},new StudyWeatherHour{hoursAhead=2,temperatureCelsius=14,condition=StudyWeatherCondition.PartlyCloudy},new StudyWeatherHour{hoursAhead=3,temperatureCelsius=13,condition=StudyWeatherCondition.Cloudy},new StudyWeatherHour{hoursAhead=4,temperatureCelsius=11,condition=StudyWeatherCondition.Rainy},new StudyWeatherHour{hoursAhead=5,temperatureCelsius=10,condition=StudyWeatherCondition.Rainy}};
        public static string ConditionName(StudyWeatherCondition c)=>c==StudyWeatherCondition.PartlyCloudy?"Partly cloudy":c.ToString();
        public string OutlookText(int count=5){if(upcomingHours==null)return "";string result="Upcoming hours";for(int i=0;i<Mathf.Min(count,upcomingHours.Length);i++){var h=upcomingHours[i];result+="\n+"+h.hoursAhead+" h · "+h.temperatureCelsius.ToString("F0")+" °C · "+ConditionName(h.condition);}return result;}
    }
}


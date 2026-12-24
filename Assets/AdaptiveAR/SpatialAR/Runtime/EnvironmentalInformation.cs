using System;
using System.Collections.Generic;
using UnityEngine;
namespace AdaptiveAR.Spatial
{
    public enum InformationCategory{Navigation,Weather,Peak,Nature,Environment,Safety}
    [Serializable]public sealed class NatureLandmarkData
    {
        public string id,name,category,briefDescription,description,provenance,region;
        public Vector3 position;public InformationCategory informationCategory=InformationCategory.Nature;
        public bool available=true,simulated=true,hasElevation;public float relativeElevation;
        public int priority=50;public float maximumDistance=1800;
    }
    public abstract class EnvironmentInformationSource:MonoBehaviour
    {public abstract IReadOnlyList<NatureLandmarkData> Landmarks{get;}public abstract void Refresh();}
    public enum InformationDisposition{Visible,MissingMetadata,Density,Context,Distance,OutsideView,Occluded,Capacity,Overlap,Setup}
    [Serializable]public sealed class InformationExposure
    {
        public string id,category,disposition,reason,text,provenance;public string[] fields,availableFields,unavailableFields;public bool available,simulated;
    }
    [Serializable]public sealed class CategoryExposureCount{public string category;public int visible;}
    [Serializable]public sealed class PresentedInformationSnapshot
    {public string context;public int selectedDensity;public string[] visibleCategories;public CategoryExposureCount[] counts;public InformationExposure[] annotations;}
    /// <summary>Pure category/content rules. Availability and visibility/occlusion are evaluated elsewhere.</summary>
    public static class UnifiedInformationRules
    {
        // Peaks use geometric eligibility, not an annotation-count budget, from Level 3.
        public static int PeakLimit(int level)=>level<3?0:int.MaxValue;
        public static int NatureLimit(int level)=>level<=1?0:level==2?1:level==3?1:level==4?2:4;
        public static string LandmarkText(NatureLandmarkData d,int level,float distance,out string[] fields)
        {
            var f=new List<string>{"name"};string text=d.name;
            if(level>=4){if(d.informationCategory==InformationCategory.Peak&&d.hasElevation){text+="\n"+d.relativeElevation.ToString("F0")+" m";f.Add("relativeSimulationElevation");}else if(!string.IsNullOrEmpty(d.category)){text+="\n"+d.category;f.Add("category");}}
            if(level>=(d.informationCategory==InformationCategory.Peak?4:3)){text+="\n"+(distance/1000).ToString("F2")+" km away";f.Add("distance");}
            if(d.informationCategory!=InformationCategory.Peak&&level>=4){string description=level>=5&&!string.IsNullOrEmpty(d.description)?d.description:d.briefDescription;if(!string.IsNullOrEmpty(description)){text+="\n"+description;f.Add(level>=5?"description":"briefDescription");}}
            if(level>=5&&!string.IsNullOrWhiteSpace(d.region)){text+="\n"+d.region;f.Add("region");}
            fields=f.ToArray();return text;
        }
        public static string WeatherText(WeatherScenarioData data,int level,out string[] fields)
        {
            var f=new List<string>();string text="";if(!data||level<2){fields=f.ToArray();return text;}
            if(data.temperatureAvailable){text=data.temperatureCelsius.ToString("F0")+" °C";f.Add("temperatureCelsius");}
            if(level>=3&&data.conditionAvailable&&!string.IsNullOrWhiteSpace(data.condition)){text+=(text.Length>0?"\n":"")+data.condition;f.Add("condition");}
            if(level>=4&&data.windAvailable){text+="\nWind "+data.windKilometresPerHour.ToString("F0")+" km/h";f.Add("windKilometresPerHour");}
            if(level>=5&&data.visibilityAvailable){text+=" · Visibility "+data.visibilityKilometres.ToString("F0")+" km";f.Add("visibilityKilometres");}
            if(level>=5&&data.windDirectionAvailable&&!string.IsNullOrWhiteSpace(data.windDirection)){text+="\nWind from "+data.windDirection;f.Add("windDirection");}
            if(level>=5&&!string.IsNullOrWhiteSpace(data.additionalInformation)){text+="\n"+data.additionalInformation;f.Add("additionalInformation");}
            fields=f.ToArray();return text;
        }
        public static string Bearing(Vector3 from,Vector3 to){Vector3 d=to-from;float degrees=Mathf.Repeat(Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,360);string[] names={"N","NE","E","SE","S","SW","W","NW"};return names[Mathf.RoundToInt(degrees/45)%8]+" · "+degrees.ToString("F0")+"°";}
        public static string RelativeArrow(Transform viewer,Vector3 direction){float angle=Vector3.SignedAngle(Vector3.ProjectOnPlane(viewer.forward,Vector3.up),Vector3.ProjectOnPlane(direction,Vector3.up),Vector3.up);string[] arrows={"↑","↗","→","↘","↓","↙","←","↖"};return arrows[Mathf.RoundToInt(Mathf.Repeat(angle,360)/45)%8];}
    }
}



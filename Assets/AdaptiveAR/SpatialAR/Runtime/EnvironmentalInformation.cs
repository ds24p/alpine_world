using System;
using System.Collections.Generic;
using UnityEngine;
namespace AdaptiveAR.Spatial
{
    public enum InformationCategory{Navigation,Weather,Peak,Nature,Environment,Safety}
    public enum EnvironmentLandmarkKind { Other, Summit, Lake, Viewpoint, Vegetation, Geology }
    [Serializable]public sealed class NatureLandmarkData
    {
        public string id,name,category,briefDescription,description,provenance,region;
        public EnvironmentLandmarkKind kind;
        public string commonName, scientificName, habitat, characteristics;
        public bool hasProminence, hasWaterLevel, hasBasinDimensions, hasDepth;
        public float prominence, waterLevel, depth;
        public Vector2 basinDimensions;
        public EnvironmentLandmarkKind Kind => kind != EnvironmentLandmarkKind.Other ? kind :
            category == "Vegetation" ? EnvironmentLandmarkKind.Vegetation :
            category == "Rock formation" ? EnvironmentLandmarkKind.Geology : EnvironmentLandmarkKind.Other;
        public Vector3 position;public InformationCategory informationCategory=InformationCategory.Nature;
        public bool available=true,simulated=true,hasElevation;public float relativeElevation;
        public int priority=50;public float maximumDistance=1800;
    }
    public abstract class EnvironmentInformationSource:MonoBehaviour
    {public abstract IReadOnlyList<NatureLandmarkData> Landmarks{get;}public abstract void Refresh();}
    public enum InformationDisposition{Visible,MissingMetadata,Density,Context,Distance,OutsideView,Occluded,Capacity,Overlap,Setup}
    [Serializable]public sealed class InformationExposure
    {
        public string id,category,disposition,reason,text,provenance;public string[] fields,availableFields,unavailableFields;public bool available,simulated,eligible; public string densityCategory, exposureRole;
    }
    [Serializable]public sealed class CategoryExposureCount{public string category;public int visible;}
    [Serializable]public sealed class PresentedInformationSnapshot
    {public string context; [NonSerialized] public DensityLevels levels; public int environmentBudget, trailBudget, environmentEligible, environmentRendered, trailEligible, trailRendered; public int selectedDensity;public string[] visibleCategories;public CategoryExposureCount[] counts;public InformationExposure[] annotations;}
    /// <summary>Pure category/content rules. Availability and visibility/occlusion are evaluated elsewhere.</summary>
    public static class UnifiedInformationRules
    {
        public static string LandmarkText(NatureLandmarkData d, int level, float distance, out string[] fields)
        {
            var labels = new List<string>();
            var values = new List<string>();
            void Add(string field, string value)
            {
                if (string.IsNullOrWhiteSpace(value)) return;
                labels.Add(field);
                values.Add(value);
            }

            Add("name", string.IsNullOrWhiteSpace(d.commonName) ? d.name : d.commonName);
            if (level >= 3)
            {
                if (d.Kind == EnvironmentLandmarkKind.Summit || d.Kind == EnvironmentLandmarkKind.Viewpoint)
                    Add("distance", (distance / 1000).ToString("F2") + " km away");
                else
                    Add("category", d.category);
                if (d.Kind == EnvironmentLandmarkKind.Vegetation) Add("scientificName", d.scientificName);
            }
            if (level >= 4)
            {
                if (d.Kind == EnvironmentLandmarkKind.Summit && d.hasElevation)
                    Add("relativeSimulationElevation", d.relativeElevation.ToString("F0") + " m · simulated elevation");
                if (d.Kind == EnvironmentLandmarkKind.Lake && d.hasWaterLevel)
                    Add("simulationWaterLevel", d.waterLevel.ToString("F0") + " m · simulated water level");
                if (d.Kind == EnvironmentLandmarkKind.Lake && d.hasBasinDimensions)
                    Add("simulationBasinDimensions", $"{d.basinDimensions.x:F0} × {d.basinDimensions.y:F0} m · simulated basin");
                Add("region", d.region);
                Add("briefDescription", d.briefDescription);
            }
            if (level >= 5)
            {
                if (d.hasProminence) Add("simulationProminence", d.prominence.ToString("F0") + " m · simulated prominence");
                if (d.hasDepth) Add("simulationDepth", d.depth.ToString("F0") + " m · simulated depth");
                if (d.description != d.briefDescription) Add("description", d.description);
                Add("habitat", d.habitat);
                Add("characteristics", d.characteristics);
            }
            fields = labels.ToArray();
            return string.Join("\n", values);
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



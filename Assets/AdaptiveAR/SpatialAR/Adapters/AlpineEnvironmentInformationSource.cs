using System.Collections.Generic;
using Alpine.Expansion;
using AdaptiveAR.Spatial;
namespace AdaptiveAR.AlpineAdapter
{
    public sealed class AlpineEnvironmentInformationSource:EnvironmentInformationSource
    {
        public ExpandedWorld world;readonly List<NatureLandmarkData> snapshot=new List<NatureLandmarkData>();
        public override IReadOnlyList<NatureLandmarkData> Landmarks{get{if(snapshot.Count==0)Refresh();return snapshot;}}
        public override void Refresh()
        {
            snapshot.Clear();if(!world)return;
            foreach(var l in world.landmarks)
            {
                bool peak=l.kind==PlannedKind.Summit,lake=l.kind==PlannedKind.Lake,view=l.kind==PlannedKind.Viewpoint;
                // Planned waterfall/wildlife markers are not evidence of rendered waterfalls or species.
                if(!peak&&!lake&&!view)continue;
                float height=world.Height(l.position);snapshot.Add(new NatureLandmarkData{id=l.id,name=l.name,region=l.region,position=new UnityEngine.Vector3(l.position.x,lake?l.waterLevel:height,l.position.z),informationCategory=peak?InformationCategory.Peak:InformationCategory.Nature,category=peak?"Summit":lake?"Lake":"Viewpoint",kind=peak?EnvironmentLandmarkKind.Summit:lake?EnvironmentLandmarkKind.Lake:EnvironmentLandmarkKind.Viewpoint,hasProminence=peak&&l.prominence>0,prominence=l.prominence,hasWaterLevel=lake,waterLevel=l.waterLevel,hasBasinDimensions=lake&&l.lakeRadii.x>0&&l.lakeRadii.y>0,basinDimensions=l.lakeRadii*2,hasDepth=lake&&l.depth>0,depth=l.depth,hasElevation=peak||lake,relativeElevation=lake?l.waterLevel:height,priority=peak?60:lake?65:45,maximumDistance=peak?5500:lake?2200:900,provenance="Existing ExpandedWorld landmark "+l.id+"; terrain height relative to simulation origin",simulated=true});
            }
        }
    }
}


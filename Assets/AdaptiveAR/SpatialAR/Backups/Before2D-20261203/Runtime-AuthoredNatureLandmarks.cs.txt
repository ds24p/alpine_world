using System.Collections.Generic;
using UnityEngine;
namespace AdaptiveAR.Spatial
{
    public sealed class AuthoredNatureLandmarks:EnvironmentInformationSource
    {
        [Tooltip("Explicitly authored simulated study features. Associate each with a verified world feature; no texture/species inference.")]
        public List<NatureLandmarkData> landmarks=new List<NatureLandmarkData>();
        public override IReadOnlyList<NatureLandmarkData> Landmarks=>landmarks;public override void Refresh(){}
    }
}


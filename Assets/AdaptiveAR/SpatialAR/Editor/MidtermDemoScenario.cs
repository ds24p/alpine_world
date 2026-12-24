using UnityEngine;
namespace AdaptiveAR.SpatialEditor {
 public sealed class MidtermDemoScenario:ScriptableObject {
  public string scenePath="Assets/Alpine/PhaseB/Generated/Full-20261203-133013/AlpineHikingWorld.unity";
  public string junctionId,incomingEdgeId,destinationId;
  public float startDistanceFromJunction=100;
  public float pitchDegrees=0;
  public int initialDensity=2;
  public Vector3 startPosition,startLookTarget;
  public string[] routeEdges;
  [TextArea]public string instructions;
 }
}

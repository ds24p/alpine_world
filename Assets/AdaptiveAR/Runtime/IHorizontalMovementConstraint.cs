using UnityEngine;
namespace AdaptiveAR.Exploration
{
    public interface IHorizontalMovementConstraint { Vector3 Constrain(Vector3 position,Vector3 displacement,float capsuleRadius); }
}

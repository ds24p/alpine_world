using System;
using System.Collections.Generic;
using UnityEngine;
namespace Alpine
{
    [Serializable] public class GeneratedLandmark
    {
        public string id, displayName;
        public GeographyKind kind;
        public Vector3 position;
        public Vector2 basinRadii;
        public float plannedWaterHeight, altitude;
    }
    public class AlpineGeography : MonoBehaviour
    {
        public AlpineGeographySettings recipe;
        public Terrain terrain;
        public int generatedSeed;
        public float altitudeDatum;
        public List<GeneratedLandmark> landmarks = new List<GeneratedLandmark>();
        public bool showLandmarks = true;
        void OnDrawGizmos()
        {
            if (!showLandmarks) return;
            foreach (var l in landmarks)
            {
                Gizmos.color = l.kind == GeographyKind.LakeBasin ? Color.cyan : l.kind == GeographyKind.Summit ? Color.white : Color.yellow;
                Gizmos.DrawWireSphere(l.position + Vector3.up * 5, l.kind == GeographyKind.HutSite ? 12 : 7);
                if (l.kind == GeographyKind.LakeBasin)
                {
                    Vector3 last = Vector3.zero;
                    for (int i = 0; i <= 64; i++)
                    {
                        float a = i * Mathf.PI * 2 / 64;
                        Vector3 p = new Vector3(l.position.x + Mathf.Cos(a) * l.basinRadii.x, l.plannedWaterHeight, l.position.z + Mathf.Sin(a) * l.basinRadii.y);
                        if (i > 0) Gizmos.DrawLine(last, p); last = p;
                    }
                }
                #if UNITY_EDITOR
                UnityEditor.Handles.Label(l.position + Vector3.up * 22, l.displayName);
                #endif
            }
        }
    }
}

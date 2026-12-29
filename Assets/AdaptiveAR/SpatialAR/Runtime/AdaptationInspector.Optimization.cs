using UnityEngine;
using UnityEngine.UI;

namespace AdaptiveAR.Spatial
{
    internal sealed partial class AdaptationInspector
    {
        sealed class OptimizationSection
        {
            readonly InformationDensityController density;
            readonly Text summary, exposure;
            readonly Text[] ranking = new Text[5];

            internal RectTransform Root { get; }

            internal OptimizationSection(RectTransform parent, InformationDensityController density)
            {
                this.density = density;
                Root = Box(parent, "Optimization page", 0f, 1f, 0f, 219f);
                Heading(Root, "Density candidate ranking", 0f);
                summary = Label(Root, "", 26f, 22f, 12, Ink);
                for (int i = 0; i < ranking.Length; i++)
                    ranking[i] = Label(Root, "", 52f + i * 22f, 21f, 12, Secondary);
                exposure = Label(Root, "", 171f, 39f, 12, Secondary);
            }

            internal float Refresh(bool adaptive)
            {
                var result = density.OptimizationResult;
                summary.text = !adaptive ? $"Automatic Mode · Q {density.RuleDensity}" :
                    result == null ? "Awaiting optimization" :
                    $"Q {result.RuleLevel}  ·  T {result.Target:0.###}  ·  D* {result.SelectedLevel}";
                for (int i = 0; i < ranking.Length; i++)
                {
                    bool visible = result != null && i < result.Ranking.Count;
                    ranking[i].enabled = visible;
                    if (!visible) continue;
                    var candidate = result.Ranking[i];
                    ranking[i].color = i == 0 ? EnvironmentAccent : Secondary;
                    ranking[i].text = $"{(i == 0 ? "✓ " : "   ")}{candidate.Level}/5  ·  R {candidate.Relevance:0.000}  ·  P {candidate.Preference:0.000}  ·  U {candidate.Utility:0.000}";
                }
                var snapshot = density.presentation ? density.presentation.CaptureSnapshot() : null;
                exposure.text = snapshot == null ? "" :
                    $"Visible / eligible\nEnvironment {snapshot.environmentRendered}/{snapshot.environmentEligible}  ·  Trail optional {snapshot.trailRendered}/{snapshot.trailEligible}";
                return 219f;
            }
        }
    }
}

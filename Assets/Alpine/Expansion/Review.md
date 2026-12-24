# Expanded world review

Open `Assets/Alpine/Expansion/Generated/World4km 4/ExpandedAlpineWorld.unity`. This is the final reviewed output. Earlier `World4km` folders are development iterations and retain their original diagnostic reports.

The expanded scene is left open in Unity in Edit Mode. The original validated slice, 2 km reference, their generators, and all other pre-existing Alpine files remain unchanged. All 232 files in the preservation manifest match their original SHA-256 hashes. Both original scene validators passed again.

## Geography

The 16 km² world uses sixteen 1 km Terrain tiles with independent TerrainData. The heritage region is retained at its original meter scale within the central portion, with new surrounding geography and revised slopes in this expanded copy. Its original scene remains an exact reference.

| Region | Character and planned destinations |
|---|---|
| South | Broad meandering entrance valley, woodland-potential ground, meadows, long Lake D and Hut D |
| Central heritage district | Familiar Lakes A–C, hut sites A–C and named summit destinations A–C |
| West | Branching schist ridge system, Western Schist Peak, Northwest Horn, saddle crossings and viewpoints |
| East | Limestone ridge/spurs, irregular Lake E, Hut E and eastern pass |
| North | Northern Crown, northeast top, higher rocky ground, small Lake F tarn and Hut F refuge site |

Coordinates are meters east/north from the southwest corner; +Z is north. Representative lake centers and planned surface heights are:

| Lake | East / north | Planned surface, local Y | Approx. enclosed footprint |
|---|---|---:|---:|
| A | 1660 / 1680 | 104 m | 2.55 ha |
| B | 2420 / 2020 | 137 m | 3.22 ha |
| C | 1940 / 2540 | 161 m | 3.64 ha |
| D | 650 / 820 | 148 m | 5.69 ha |
| E | 3410 / 1800 | 196 m | 5.27 ha |
| F | 3050 / 3400 | 355 m | 0.96 ha |

Their depths range from 13 to 24 m. Blue is diagnostic basin-floor coloring, not a rendered water surface. Woodland areas are ecological placement potential; no vegetation was spawned. Exact positions and measurements for all 78 records are in `Generated/World4km 4/Landmarks.csv`.

## Final checks

| Check | Result |
|---|---|
| Footprint | 4000 × 4000 m, 16 tiles, ~1.953 m height spacing |
| Physical height range | 65.07–699.74 m; ~634.7 m relief |
| Tile edges | 12,312 shared samples, zero height mismatch |
| Material weights | Zero shared-edge weight difference |
| Reproducibility | Zero differing samples out of 4,198,401 |
| Basins | All six enclosed at their planned water levels |
| Hut sites | All six center slopes 0°; 20 m footprints below 1° |
| Summit destinations | Eight actual local maxima; approximate prominence 50.3–141.6 m; subsidiary tops included |
| Planning inventory | 24 junction candidates, 10 viewpoints, 16 encounter areas, 4 passes, 3 cascade candidates |
| Connectivity | All non-cascade destinations reachable by the planning search |
| Corridors | 64 proposals, 270 tile crossings, no water intersections, max longitudinal grade 25.77° |
| Saved terrain vs regeneration | Maximum difference approximately 0.000053 m |
| Preservation | Original 2 km and slice validators PASS; 232 existing Alpine files unchanged |

The corridor search uses broad editable valley attractors plus actual terrain constraints. Proposals share winding valley routes and include pass-to-region alternatives and zigzag summit approaches. Longest current approach is approximately 4.67 km. These are feasibility centerlines, not finished trails. Underlying ground along some proposals reaches approximately 53°; full-width benching, retaining works, safe switchbacks and controller traversal are not established for this new world.

The edge report also records a large adjacent-cell slope change at sharp terrain crests. This curvature diagnostic is separate from height/material seam equality. Crest shading and the overall landform style remain appropriate subjects for visual review; the numerical PASS does not certify photorealism.

Six downhill drainage candidates and three cascade sites are planned. Traces currently terminate in local catchment depressions rather than establishing complete flowing streams. Discharge, lake outlets and hydrological conditioning remain future work.

The complete reports are `Generated/World4km 4/Validation.txt`, `PlanningRevalidation.txt`, and `ReferenceValidation.txt`. The preservation manifest is `PreservationBaseline.json`. The original slice still reports 6.68° maximum trail grade and 0.014 m mismatch; the original 2 km reference still reports its original 49.7–626.8 m range.

## Performance and extension

The recorded full generation/save/validation run took approximately **64 s**, followed by approximately **35 s** for an independent repeated heightfield. The later planning-only refresh, including regenerating the analysis field and checks, took approximately **58 s**. Recorded observed-stage totals were **936.6 MiB managed** and **1803.3 MiB Unity allocated**, against baselines of 754.9 and 449.9 MiB respectively. These are editor stage samples, not a continuous peak, GPU measurement, runtime frame-rate test or streaming budget.

The sixteen TerrainData files total approximately 19.1 MiB on disk. Terrain neighbor links, instanced terrain rendering, LOD settings, stable tile coordinates/bounds, world-space landmark IDs, culling-distance metadata and the original environment-palette type are in place. All tiles remain loaded. Imported PBR TerrainLayers and vegetation/rock/hut prefabs can be assigned later; no complex streaming system or population was implemented.

See `README.md` for the architecture and generator controls. The source heightfield, material weights, landmarks, feasibility corridors and asset palette are separate systems.

## Rendered views

Overview:

![World overview](<Generated/World4km 4/Overview.png>)

Feasibility and planning locations; gold lines are annotations, not carved trails:

![Planning overview](<Generated/World4km 4/PlanningLocations.png>)

Southern valley, camera at human eye height:

![Southern valley](<Generated/World4km 4/SouthernValley.png>)

Near the southern valley lake, looking across its empty basin:

![Valley lake basin](<Generated/World4km 4/ValleyLake.png>)

Ground-level northern mountain view:

![Northern mountains](<Generated/World4km 4/NorthernMountains.png>)

High tarn basin:

![High tarn](<Generated/World4km 4/HighTarn.png>)

These use neutral terrain diagnostic layers. Final PBR appearance, vegetation, rock assets and buildings are intentionally deferred. No complete hiking network, wildlife or adaptive AR interface has been generated. Work stops here for geography review.

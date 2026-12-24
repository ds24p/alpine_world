# Phase A — full-world geography

Review scene: `Assets/Alpine/Generated/Geography/PhaseA 1/AlpineGeography.unity`.

This scene contains a 2,000 × 2,000 m Unity Terrain, an overview camera, sunlight, and geography metadata. It contains no trees, rocks, hut models, water meshes, trails, signposts, or player controller. The validated vertical slice remains separate and unchanged.

## Generate and review

- **Alpine > Phase A > Generate 2km Geography** generates a fresh numbered output folder and opens the new scene. Save the current scene and stop Play Mode first.
- **Alpine > Phase A > Validate Active Geography** checks height bounds, summit placement, hut-site center slope, and basin enclosure.
- **Alpine > Phase A > Capture Geography Overview** writes `Overview.png` and `Oblique.png` beside the scene. Labels are temporary capture annotations, not saved environmental objects. The overview is north-up; Unity +X is east, +Z is north.
- The Scene view shows named landmark gizmos. Select the terrain and use normal Unity Scene-view navigation to inspect the shape. Play Mode displays the fixed overview camera; walking exploration is deferred.

Edit `Assets/Alpine/GeographySettings.asset` to change seed, relief scale, thermal passes, talus angle, landmark locations, basin dimensions/depths, and surface-layer assignments, then regenerate. Supported heightmap resolutions are 513, 1025, and 2049; this Phase A recipe is fixed to 2 km. Each output stores a `GeographyRecipe.asset` snapshot so later authoring changes do not alter that scene's recipe. The broad ridge spines are currently explicit in `AlpineGeographyHeightfield.cs`, preserving a consistent watershed layout across seeds.

## Landmarks

Coordinates are meters east/north from the southwest corner. Heights are physical Terrain elevations; an optional 1,420 m altitude datum is separate metadata. Named alpine altitudes from the concept image have not been forced onto this compressed landscape.

| Landmark | East | North | Placement |
|---|---:|---:|---|
| Valley entrance | 1000 | 160 | Broad, low southern entrance |
| Lake A | 660 | 680 | Lower western valley beneath Summit A |
| Lake B | 1420 | 1020 | Eastern basin below the northeast mountain system |
| Lake C | 940 | 1540 | Upper northern cirque, between the northern ridges |
| Summit A | 285 | 703 | Western mountain; Terrain Y about 485 m |
| Summit B | 1695 | 1615 | Northeastern mountain; Terrain Y about 556 m |
| Summit C | 453 | 1719 | Northwestern high point; Terrain Y about 627 m |
| Hut A site | 1360 | 500 | Sheltered southeastern foothill shelf |
| Hut B site | 600 | 1040 | Western shelf north of Lake A |
| Hut C site | 1520 | 1340 | Eastern shelf north of Lake B |

The full measured positions, terrain elevations, altitude metadata, and planned water levels are in `Landmarks.csv` beside the scene. Hut sites reserve a 15 m radius level center with a smooth transition out to 48 m; no building footprints or access trails are promised yet.

## Terrain construction

The heightfield combines connected western, eastern, and northern ridge spines with tributary spurs, smooth ridge unions, three mountain masses, a broad valley floor, domain warping, and multiple noise scales. The seed changes detail without shuffling the landmark relationships. An erosion-inspired incision field and deterministic thermal relaxation soften steep local transitions. These are landform approximations, not a physically simulated watershed or geological reconstruction.

Three irregular elliptical depressions are constrained after thermal relaxation. Their lower floors, shoreline rims, and outer blends provide enclosed basins at stored planned water levels. Hut-site shelves are also imposed after relaxation. Summit metadata is snapped to actual nearby local high points after terrain generation. Native Terrain height quantization is reflected in the measured landmark heights.

The 1025-square heightmap has about 1.953 m horizontal sample spacing. Final physical height range is **49.7–626.8 m**, approximately **577 m relief**. The edge of the 2 km review area remains a finite terrain boundary; distant mountain scenery and boundary treatment are future work.

## Materials and future assets

The current flat colors are explicitly diagnostic: meadow, soil, scree, exposed bedrock, and blue basin floor. Gray is exposed-rock preview, not snow. Blue is colored terrain below a planned water level, not a rendered water surface. Final PBR textures are intentionally not fabricated in Phase A.

`AlpineGeographySettings` exposes replaceable meadow/soil/scree/bedrock `TerrainLayer` references. Assign real URP-compatible layers with albedo, normal and suitable material maps, then regenerate. Null slots use labeled preview layers. Surface weights already use elevation and slope. The fifth layer is reserved for basin-floor diagnostics; later material authoring can replace that layer as well.

`AlpineEnvironmentPalette` provides optional prefab arrays for conifers, shrubs, meadow plants, rocks, and huts. Phase A never instantiates them. `AlpineGeography` stores stable landmark IDs, semantic kinds, positions, basin radii, and water levels independently of visible models. Future placement and trail systems should consume these IDs and constraints rather than derive landmarks from meshes. Imported source assets should live outside `Generated`; generated TerrainData, recipe snapshots, scene, and reports stay inside it.

## Verification

Live Unity 6000.3.3f1 checks passed:

- Correct 2000 × 2000 m footprint, finite unclipped heights, 10 landmark records, three summits on local maxima, and TerrainCollider present.
- Four-neighbor flood checks at the planned lake levels found three enclosed basins: A approximately **22,137 m²**, B **27,988 m²**, C **32,448 m²**. Center depths are **18 m**, **18 m**, and **24 m**. This proves local enclosure at these levels, not drainage routing or accessibility.
- All three hut-site centers measured **0.00°** slope.
- Two independent heightfield generations had **0 differences in 1,050,625 samples**. Incrementing the seed changed a sampled base height by approximately 3.55 m. Cross-platform bit identity is not guaranteed.
- The preserved vertical slice still passes its original validator: 4 nodes, 5 edges, 4 sign boards, maximum trail grade **6.68°**, mismatch **0.014 m**. SHA-256 hashes for its Terrain asset, scene, slice builder, and trail generator match the pre-work values.
- Generated overview and oblique screenshots were visually inspected. No placeholder population was introduced. The final geography scene is left open in Edit Mode.

The new terrain has no trail network, so hiking reachability, controller traversal, full-width trail safety, and sign distances are not validation claims for Phase A. Review the geography before continuing.

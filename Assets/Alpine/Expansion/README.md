# Expanded alpine geography — 4 × 4 km

Reviewed scene: `Assets/Alpine/Expansion/Generated/World4km 4/ExpandedAlpineWorld.unity`. See `Review.md` for the final measurements and rendered views.

The current hiking study uses the canonical Phase B scene described in the [Alpine README](../README.md#place-names-in-the-current-study). The recipe used by that scene carries the current labels. The expansion review and its screenshots retain their original labels.

This system is separate from the validated hiking slice and the 2 km Phase A generator. Its scope is terrain morphology, planned destinations, ecological regions, drainage candidates and feasibility corridors. It does not create trees, rock objects, buildings, animals, water surfaces, signs, a player controller, or a completed hiking network.

## Editor workflow

Use **Alpine > Expansion > Generate 4km Tiled Geography**. Save your current scene and stop Play Mode first. Every run creates a fresh numbered folder under `Assets/Alpine/Expansion/Generated` and opens its scene. `LastGeneration.txt` records the latest output. Output folders from unsuccessful development iterations retain their FAIL reports; use the final reviewed folder identified in the review report.

`ExpandedRecipe.asset` is the authoring recipe. It exposes seed, tile resolution, terrain height range, erosion passes, corridor constraints, PBR layers, existing environment palette, landmark records, and ridge polylines. The default is 4 × 4 tiles of 1000 m with 513 height samples per tile. 1025 samples per tile is optional and substantially more expensive. Each output saves its recipe snapshot. The snapshots reference the preserved 2 km TerrainData, so keep those original source assets immutable.

Use **Capture Review Views** to render a labeled north-up overview, planning-location map, oblique overview, and ground-level southern-valley, valley-lake, northern-mountain and high-tarn views. Labels exist only during capture. Ground cameras sit 1.75 m above Terrain. Blue shows basin floors; there are no water planes. Gray shows exposed rock/scree potential, not snow. Current flat preview colors deliberately show landforms without fabricated final materials.

Use **Validate Active World and Preserved References** to regenerate the recipe's heightfield for analysis, validate the open tiles/planning records, and run the original validators on both preserved scenes without saving them. The expensive diagnostic menu tests summit approach constraints and writes a separate diagnostic report; it never relaxes the authoring recipe automatically.

**Recompute Planning Only** updates landmarks/corridors and reports without changing TerrainData. It checks that the recipe still matches the saved tiles before saving planning changes. If the heightfield algorithm or terrain parameters have changed, generate a new world instead.

## Architecture

- `ExpandedWorldSettings`: configurable geography, ridge and landmark definitions, source references and asset integration slots.
- `ExpandedHeightfield`: deterministic world-space terrain, erosion-inspired detail, thermal relaxation, inherited geography blending, six basin constraints and reserved hut shelves.
- `ExpandedCorridorPlanner`: grade-constrained searches and regional alternatives across the entire world. Planning paths are serialized point sequences and optional gizmos, not carved trails or rendered trail meshes.
- `ExpandedWorldAnalysis`: shared-edge, basin, prominence, location and approach checks.
- `ExpandedWorldBuilder`: Unity-native creation of separate TerrainData assets, neighbor links, material weights, metadata, reports and scene.
- `ExpandedWorld` and `ExpandedTerrainTile`: runtime-readable stable landmark IDs, world coordinates, tile coordinates/bounds, planned corridors and tile-independent height lookup.

A 2049 × 2049 master grid covers 4000 m at approximately 1.953125 m spacing. Erosion and constraints operate globally before splitting; tiles never independently invent edge samples. Each tile extracts a 513-square window, including the shared boundary row/column. Neighbors are explicitly assigned and auto-connection uses a separate grouping ID. Terrain weights use global heights, slopes and world-space noise, and cloned TerrainLayers have world-aligned texture offsets.

The central 2 km reference is translated by (1000, 1000), not stretched. Its geography blends through an oval footprint with protected mountain anchors, avoiding an obvious square island embedded in the new terrain. Thermal and basin refinements affect the expanded copy only. A–C landmark relationships remain, while surrounding western, northern and eastern mountains and southern foothills are newly composed.

## Geography and future asset integration

Regions comprise southern woodland-potential valleys and meadows, the heritage lake/cirque district, western schist ridges, northern high country, and eastern limestone/lake terrain. Region names are planning descriptors, not geological survey claims. Named ridge spines branch and merge through smooth unions, asymmetric peak fields, warped contours and multiple detail scales. Saddles are broad landform depressions rather than pre-carved hiking paths. Thermal relaxation and incision approximate erosion; this is not a physical geological or climate simulation.

A slope-limited erosion envelope removes inaccessible steep rings in the expanded copy before final lake and hut constraints. Bounded regional weathering then breaks up the resulting planar faces. This lowering operation is not mass-conserving thermal erosion; the preceding thermal pass is a separate process. The prior worlds are not subjected to either new operation. Their geography is retained as a compositional reference, not copied bit-for-bit into the expanded terrain.

Six lakes have different dimensions, orientations, irregular shoreline profiles, depths and elevations. The new southern ribbon lake reserves woodland surroundings; the eastern basin sits beneath the limestone ridge; the northern tarn is smaller and higher. Basins are enclosed at stored planned levels. No outlets, water simulation or hydrological balance are claimed.

Six downhill drainage traces and up to three steep cascade candidates are metadata. Traces can end in local depressions; they do not establish perennial streams. A later hydrology pass should resolve discharge, outlets, sink filling/breaching and waterfall assets before water rendering.

The existing `AlpineEnvironmentPalette` architecture is reused without modification. Imported prefabs remain outside generated output. Woodland-floor, meadow, soil, scree and bedrock TerrainLayer slots accept real URP-compatible PBR materials. The sixth layer is basin-floor diagnostics. Vegetation can later consume terrain weights plus slope/altitude constraints; palette prefabs should supply suitable LODGroups. Tile bounds and vegetation-distance/wildlife-radius metadata provide future activation and culling hooks. All sixteen tiles are currently loaded; no streaming manager is implemented.

## Feasibility interpretation

The planning grid is 7.8125 m. Edges include diagonal and oblique choices and are sampled between grid nodes, rejecting water and excessive longitudinal grade. Costs favor shorter, gentler routes and penalize steep underlying ground. Searches from the entrance and additional pass origins produce winding approaches and regional alternatives. Junctions and viewpoints can move within a bounded neighborhood to usable planning cells. Hut positions remain on their reserved shelves; lake approaches terminate on shore, not at the lake center; summit approaches must reach the summit neighborhood.

Four editable valley-guide polylines act as broad cost attractors, encouraging proposals to share winding valley corridors instead of forming a fan of straight shortest paths across open ground. These are not trail control points: searches can leave the guide zones, and sampled grade/water constraints still govern every accepted edge. The terrain is never carved by this planner.

Longitudinal path grade and underlying terrain slope are different measurements. A centerline can traverse a steep flank at an acceptable grade while still requiring substantial bench cutting. Planning results do not validate trail width, earthworks, retaining structures, human locomotion, sharp-turn geometry, or switchback spacing. Those belong to the next trail-design phase, which has not been implemented.

Summit prominence is estimated on a 513-square analysis grid by descending-height component merges (key saddle to higher terrain). The world's highest summit uses the finite domain's minimum as its base. These are terrain-analysis measurements, not authoritative real-world prominence figures.

The default named-top prominence threshold is 40 m and is configurable. Some hiking destinations are subsidiary tops rather than independent major mountains; each actual measurement is exported instead of presenting all eight as equally prominent. Markers are checked against local height maxima after erosion. Corridor edge tests and saved samples use approximately 1 m spacing with a small safety margin beneath the longitudinal grade setting.

## Output records

Each output contains its scene, sixteen independent TerrainData assets, recipe snapshot, surface-layer assets, `Landmarks.csv`, `Planning.json`, validation report, and review images. Planning JSON contains full world-space samples for corridor and drainage consumers. Tile-independent IDs and coordinates allow later trail segments to cross multiple tiles without duplicating landmark ownership.

Generation reports measure elapsed stages and observed managed/Unity allocated memory at stage boundaries. These are not continuous peak measurements or GPU residency budgets. Existing editor caches and previously generated assets can affect totals. Global generation deliberately favors seam correctness and determinism; independently regenerated streaming tiles would require a halo-aware erosion strategy or a cached master heightfield.

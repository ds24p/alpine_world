# Alpine hiking prototype — vertical slice

Validated in Unity 6000.3.3f1 with the existing URP 17.3.0 and Input System 1.17.0 configuration. No packages were added. The reference image is treated as conceptual layout data.

## Run

Open `Assets/Alpine/Generated/Slice 3/AlpineVerticalSlice.unity` and press Play. Click the Game view to focus it. WASD/arrow keys move, mouse looks, Escape releases the cursor, and a left click captures it again. Default walking speed is 3 m/s. Gravity and a CharacterController use the TerrainCollider.

Use **Alpine > Generate Vertical Slice** to generate another scene. Save the current scene first and leave Play Mode. Adjust `Assets/Alpine/SliceSettings.asset` for seed, world size, relief, trail width, shoulder blend, validation grade limit, and walking speed. Changing settings requires regeneration. Generation creates a fresh numbered output folder and opens its scene; it never overwrites previous generated assets. The sample scene and build settings remain as supplied.

Use **Alpine > Validate Active Trail Network** to validate the open scene. The generated folder also contains the generation-time `Validation.txt`. Terrain, terrain layers, procedural textures, materials, and scene files are generated through Unity APIs. Source and settings live outside `Generated`.

## Current Adaptive AR hiking study

The current study uses the canonical `Assets/Alpine/PhaseB/Generated/Full-20261203-133013/AlpineHikingWorld.unity` scene in Unity 6000.7.0f1 with HDRP 17.7.0. The vertical-slice workflow above describes the earlier terrain prototype.

The study uses one Information Density level from 1 to 5. Environment uses a budget of 1–5 optional labels. Trail uses a budget of 0–4 supplementary labels. Both presenters read the same level for detail. Essential route and destination guidance, arrival, and safety warnings are handled independently of optional density.

- Automatic applies the stabilized context rule and ignores correction gestures.
- Adaptive uses the same rule as a baseline, groups explicit wheel corrections within 0.65 seconds, and stores one session-local stream of selected density minus the contextual recommendation. A correction starts or renews the shared 12-second maximum override. A stabilized context change can end it earlier. Raw fluctuations leave it in place. Automatic applications have a 3-second cooldown.
- The rule is `Q = clamp(3 + J + A + F, 1, 5)`. Junction contributes −1, standing contributes +1, and fatigue 4 and 5 contribute −1 and −2. Moving, non-junction, and fatigue 1–3 are neutral. Unset fatigue is neutral in the rule and remains distinguishable from a rating.
- The canonical scene's Information Density Controller stores the production calibration as `phase5g3-c-production`. Similarity weights are 0.15 Trail Context, 0.70 Physical Activity, and 0.15 Perceived Fatigue. Similarity exponent 2 supplies squared observation weights. The weighted residual is regularized with λ = 0.25 and added to Q to obtain the clamped target T. The optimizer scores five levels with 0.10 contextual relevance and 0.90 preference alignment, using squared distance divided by 16 for both terms.
- To correct density in Adaptive Mode, move the crosshair over a visible annotation, Navigation panel, or Weather panel and scroll, or hold either Z or X while scrolling. Move the crosshair toward a screen edge to turn the camera. Point at either HUD panel and click or press E for details. Hold Left Alt to use the panels or scroll the Inspector with the system cursor. F7 opens the inspector with rules, observations, ranked candidates, application history, and separate Environment and Trail exposure counts. The editor's F8 demo shortcut opens a fresh demo session.
- Confirm an initial fatigue rating before starting. Periodic fatigue check-ins become due every 90 seconds of active hike time, including standing and moving. Questionnaires, other blocking views, pauses, and loss of focus stop the countdown. A due check-in waits for junction decisions and safety or route recovery to clear. **Later** keeps the last confirmed rating and starts a 30-second countdown. **Continue hike** confirms the selected rating and starts a new 90-second countdown.
- The current validation entry points are **Adaptive AR → Run Phase 4A–B Checks**, **Run Phase 4C Checks**, and **Run Phase 4D Checks**. They exercise residuals, the unified rule matrix and optimizer, and the shared correction/application flow, respectively.

### Place names in the current study

The short, medium, and long routes end at **Pinewood Hut**, **Silver Tarn**, and **Adlerhorn**. The F8 demo starts near a trail junction and offers Pinewood Hut or Pinewood Lookout. The names describe a fictional Alpine region. Peaks use German-inspired names, while lakes, huts, and viewpoints use English names. These labels carry no claim of real-world geography or of a rendered hut, shelter, or wildlife asset at the named site.

The canonical scene uses the same display names in the world landmark metadata, routing graph, and both faces of each trail sign. Route and research records retain their original node, edge, and landmark IDs. The current names below can be used to interpret earlier recordings and reports.

| Stable ID | Earlier display name | Current display name |
| --- | --- | --- |
| `lake-a` | Lake A — heritage valley | Willow Lake |
| `lake-b` | Lake B — heritage east | Mirror Lake |
| `lake-c` | Lake C — heritage cirque | Raven Tarn |
| `lake-d` | Lake D — woodland ribbon | Ribbon Lake |
| `lake-e` | Lake E — eastern lake district | Eastvale Lake |
| `lake-f` | Lake F — high tarn | Silver Tarn |
| `hut-a` | Hut A site | Meadow Hut |
| `hut-b` | Hut B site | Larch Hut |
| `hut-c` | Hut C site | Stonepath Hut |
| `hut-d` | Woodland hut site | Pinewood Hut |
| `hut-e` | East valley hut site | Eastvale Hut |
| `hut-f` | Northern refuge site | High Ridge Refuge |
| `summit-d` | Western Schist Peak | Schieferhorn |
| `summit-e` | Northwest Horn | Adlerhorn |
| `summit-f` | Northern Crown | Nordkronspitze |
| `summit-g` | Eastern Limestone Peak | Kalksteinspitze |
| `junction-01` | J01 | Pinewood Crossing |
| `view-01` | Viewpoint 1 | Lower Ridge Lookout |
| `view-02` | Viewpoint 2 | Vale Lookout |
| `view-03` | Viewpoint 3 | Stone Ridge Lookout |
| `view-04` | Viewpoint 4 | Crown Ridge Lookout |
| `view-05` | Viewpoint 5 | West Ridge Lookout |
| `view-06` | Viewpoint 6 | North Ridge Lookout |
| `view-07` | Viewpoint 7 | Tarn Ridge Lookout |
| `view-08` | Viewpoint 8 | East Ridge Lookout |
| `view-09` | Viewpoint 9 | Eagle's Rest |
| `view-10` | Viewpoint 10 | Pinewood Lookout |

Other numbered junctions and generated merge nodes use **Trail junction** at decision points and **Trail connection** at waypoints. These are shared descriptions rather than proper names. Kesselgratspitze, Falkenschartenhorn, Silberkammspitze, and Nebelgratspitze keep their existing names. Numbered encounter areas and cascade candidates remain planning records and are excluded from participant landmarks.

The former Hut D reference points to the same `hut-d` object as Woodland hut site, so its current name is Pinewood Hut. There is no Lake G or second Hut D in the canonical scene. Use the table above when updating external demo slides, narration, or route handouts that describe the current scene. Keep archived screenshots, recorded sessions, and evaluation reports under their original names.

### Arrival and destination landmarks

Pinewood Hut has a closed timber shelter, Silver Tarn has a lakeside bench, and Adlerhorn has a summit cross. Their name signs mark the existing destinations. The validated trail and arrival points control hike completion.

On arrival, the green confirmation shows **Destination reached!** and the destination name for six seconds by default. A compact **Hike complete** status then remains. Route guidance and fatigue prompts stop. Movement, viewing, landmark details, weather, and the F7 inspector remain available. Arrival records one completion event and the existing research session stays open until it ends normally or F8 starts a fresh session.

### Silver Tarn water surface

Silver Tarn (`lake-f`) uses a bounded, visual-only HDRP/Lit mesh at the existing simulated water level, Unity Y = 355.3945. The mesh follows the connected basin footprint sampled from the unchanged terrain. Its 139 × 99 m bounds include a short fringe under the shoreline so the terrain defines the visible edge. The bench and arrival marker sit about 9 m above the surface.

The surface uses the existing water normal texture with a 6 m repeat, 0.12 normal strength, and slow UV drift. It receives the existing HDRP sky reflections, lighting and fog. The opaque material does not use a planar reflection, refraction, underwater rendering or shallow-water simulation. The canonical HDRP asset still has its Water System disabled.

The surface has no collider. The existing Silver Tarn landmark, annotation anchor, bench, sign, approach, and arrival behavior are unchanged. The other lake landmarks still use their existing terrain basins and metadata.

### Distant horizon

The former blue band beyond the playable terrain came from the visual atmosphere skirt against the flat lower part of the sky. The canonical scene now uses that same renderer with a terrain-edge blend, two distant ridge layers, and a muted gradient. The skirt is decorative mesh geometry outside the playable tiles. It has no collider and casts no shadows.

The horizon uses the existing HDRP material, physically based sky, and fog profile. The camera far clip is 6 km and the fog mean free path is 12 km. The horizon change preserved the lake basins, shorelines, and Environment annotations. The distant ridges carry no landmark annotation or hiking destination.

The backdrop is deliberately low detail. Its silhouettes are intended for views from the playable world and can look simplified when inspected from an editor fly-through. The distant shapes have no geographic or survey significance.

### Vegetation rendering and antialiasing

The canonical HDRP scene uses SMAA High with the PC quality preset at full render scale. The Phase 5G.12B comparisons used the same camera paths and controller inputs before and after the vegetation changes. The established TAA comparison softened foliage edges but smeared Navigation and Weather text during camera rotation. Those camera-attached world-space canvases enter HDRP's temporal history. The Adaptation Status Panel uses a Screen Space Overlay canvas and stays sharp. Keeping SMAA High preserves the readability of both the spatial and screen-facing interfaces.

The `Pine_A_Color` texture uses mipmaps, trilinear filtering and alpha coverage preservation. Its coverage reference is 0.337, matching the active HDRP/Lit material cutoff. Texture resolution, compression and the other foliage import settings retain their existing values.

Baked tree batches retain the current mesh inside a 2 m band on either side of the nominal 55 m and 160 m LOD boundaries. This reduces repeated swaps when the camera moves near either threshold. Each batch still renders one LOD. Single transitions remain visible in some lighting and views, and thin foliage can still shimmer in motion. The renderer uses the existing meshes and placements.

### Trail surface blending

The canonical scene uses two 1024 × 1024 control textures per 1 km terrain tile. The original dirt/gravel transition was 0.60 m wide against a control-map sample spacing of about 0.98 m. That spacing and the contrast with neighboring terrain made oblique trail edges visibly stepped.

Phase B now feathers the existing mixed dirt/gravel shoulder after painting. The pass samples four adjacent control texels, applies 60% of the difference from their mean, and caps the adjustment to 0.14. Core protection tapers the adjustment between trail weights of 0.70 and 0.94. Samples without trail paint, strong cores, and basin-floor samples are protected. The pass preserves the dirt-to-gravel ratio and the relative weights of the background layers, subject to control-texture quantization. It reads through shared tile boundaries and guards the 50% trail-weight threshold against rounding in the two trail channels.

The canonical migration updated the alphamaps of 15 tiles. All 16 heightmaps, route corridors, route distances, destinations and scenery placements were preserved. The control-map resolution and material palette remain the same. Fine stair-stepping can still show at grazing angles. Painted unvalidated paths remain subject to the existing warnings and route eligibility rules.

### Calibration and evaluation periods

- **Historical two-channel evaluation** used independent Environment and Trail density levels. The Phase 5G.1 audit and earlier reports preserve their original conditions.
- **Unified baseline, Phase 5G.2** used the shared level, similarity weights 0.40/0.30/0.30, λ = 1, objective weights 0.30/0.70, and a 45-second timer-only override.
- **Calibrated unified, Phase 5G.3** uses the serialized production settings above. Both unified phases use research schema 9. Use the learning and optimization configuration IDs to distinguish calibration runs and production exposure from baseline sessions.

Calibration swept 64 combinations with the production estimator and optimizer, compared 8-, 12-, 15-, and 20-second timer-only and scoped overrides in controller simulations, and tested selected candidates against matched Automatic sessions using injected Unity Input System events. Candidate C recalled the tested opposing one-level preferences after one finalized group per activity, with less transfer to the opposite activity than candidate B. A 12-second timer provides a stationary inspection window while scoped expiry allows recall after stabilization.

Engineering limits remain. Reversing three consistent groups took eleven opposing groups in the simulated reversal test. An isolated two-level correction could shift the recommendation by one and retain that shift after two neutral groups. Transfer remains strong across fatigue ratings. Exact boundary matches were less frequent than one-level opposing matches in the sweep. Sustained rapid context transitions can increase automatic switching even with stabilization and cooldown. These are engineering calibration results; participant perception and acceptance require a human-subject evaluation.

## Implemented scope

- One 1,000 × 1,000 m Terrain, 1,025-square heightmap, 512-square alphamap, central valley, side ridges, and northern high ground.
- Start / Valley, two junctions with three incident branches each, and Hut A. Five bidirectional edges form two connected loops: Start–J1–J2–Start and J1–J2–Hut A–J1.
- Seeded terrain and smooth route corridors. A 4 m trail surface and 6 m shoulder blend are defaults. Trails are Terrain height edits and gravel splat paint, with no floating path meshes.
- Two procedural signposts with two destination boards each. Boards point along the first segment of their computed shortest route. Labels use depth-tested, double-sided world text with Unity's built-in font and a small URP shader; TMP essentials are unnecessary.
- Sparse green bands on posts about every 55 m. The graph stores Easy/Moderate/Difficult categories; this slice exercises Easy routes only.
- Optional node/edge/control-point gizmos on TrailGraph.

Hut A is a primitive placeholder building offset from the route endpoint. Lakes, forests, wildlife, summits, and adaptive AR behavior are deferred.

## Architecture and geometry

`TrailNode` has a stable ID, display name, semantic kind, and position. `TrailEdge` holds endpoint IDs, difficulty, and an ordered list of world-space path samples. `TrailGraph` stores them in the scene and supplies Dijkstra shortest routes by measured 3D distance. This keeps landmark identity independent of visual geometry and gives future semantic event systems stable references.

`TrailNetworkGenerator` currently implements a small explicit landmark layout and smooth sinusoidal route corridors, sampled at approximately 2 m. Routes sample seeded terrain profiles in a deliberately gentle valley. This is a bounded vertical-slice approach: it does not yet search for traversable paths around arbitrary steep terrain. Changing parameters can produce invalid grades; validation reports these rather than claiming to repair them.

`TrailTerrainCarver` rasterizes each segment's corridor. It averages overlapping path profiles, combines influence using the strongest corridor weight, and blends into surrounding terrain with smooth shoulders. Shared endpoint elevations and a union pass avoid order-dependent junction gaps. After carving, node and edge samples are projected onto the final Terrain. Painting occurs after Terrain asset creation to preserve the alphamaps through Unity's initial asset save.

`HikingSignpost` records source/destination IDs, measured distance, ascent, and initial route direction on each board. The builder creates the geometry and labels. Route distance uses the final sampled surface. Walking time is a Naismith-style approximation:

`minutes = ceil(60 × (distance_m / 5000 + positive_ascent_m / 600))`

It assumes 5 km/h plus one hour per 600 m ascent, with no descent, weather, rest, or difficulty penalty. Reverse-route ascent is computed separately. It is a prototype estimate, not a route safety assessment. Sign distances are rounded to 0.01 km; time rounds up to a minute.

`AlpineFirstPersonController` clones the project's action asset at runtime and enables Player/Move and Player/Look. It does not alter the authored input asset. `WorldText` binds the built-in dynamic font atlas to a depth-tested material and refreshes it when the atlas rebuilds.

## Validation evidence

Checks were performed in the live Unity Editor, including scene reload and Play Mode:

- Connectivity and destination reachability; endpoint continuity and missing segments; meaningful junction degree; sub-meter terrain-height and grade sampling; gravel coverage; TerrainCollider raycasts; sign destination presence, route metrics, and arrow alignment.
- Final report: **PASS**, 4 nodes, 5 edges, 4 destination boards, maximum centerline grade **6.68°**, maximum interpolated path-to-terrain mismatch **0.014 m**.
- CharacterController traversal across every edge: **5,783 movement steps**, maximum feet gap **0.0823 m**, maximum waypoint error **0.00043 m**. The configured controller skin width is 0.08 m. This exercised collision movement along the centerlines; it is not a full-width locomotion or human usability test.
- Synthetic runtime Input System events: W resolved to `(0,1)` and moved the controller; mouse input changed yaw by 2.4°; Escape set cursor lock to None. Tests explicitly used the runtime input update because the Editor was unfocused.
- Two independent generations had **zero differing height samples out of 1,050,625**. Start–Hut A shortest distance was approximately **320.895 m**, identical in reverse; positive ascent was approximately **11.349 m** outward and **0.028 m** in reverse.
- Temporarily removing a segment's samples triggered the missing-segment failure, then restoration passed. Overview and sign images were rendered and inspected; reverse-side text bleed was corrected. No Unity console errors or warnings remained at completion.

Repeatability is established within this Unity version/platform. Cross-version floating-point or Terrain serialization identity is not promised. Manually explore the scene to assess walking speed, sign placement, and visual readability for the research study.

## Canonical 4 km mountain refinement

The canonical `Full-20261203-133013/AlpineHikingWorld` scene uses the shared HDRP terrain palette in `LandscapeMaterials`. Scree and bedrock use a 20 m repeat and normal strengths of 0.38 and 0.46 respectively. These settings reduce the scale and shading contrast of stretched features with stock TerrainLit. The grass, soil, basin and trail layers retain their approved paint and textures.

A local height correction removes an abrupt rise in the two outermost north-edge height samples. The correction affects columns 722–1024 on tile `[2,3]` and columns 0–591 on tile `[3,3]`, at heightmap rows 1023–1024. The overlap uses the same world coordinates on both tiles. It corrects 1,438 samples. The maximum lowering is 114.30 m and is confined to the boundary spike. All alphamaps, interior height samples, shared-edge heights and route profiles were verified against the previous terrain.

The visual-only mountain ranges use a mipmapped color atlas baked from world-space rock and cliff texture samples. The HDRP Lit runtime material uses one base-color texture. The mesh retains its three ridges and 10,944 triangles. The edge of the backdrop apron follows the corrected terrain rim, and duplicate UV seam vertices preserve the original surface continuity. Existing fog remains in use.

## Canonical lake surfaces

The canonical scene has six authored lake basins. Silver Tarn retains its original water surface and provides the shared HDRP Lit material and ripple component for Willow Lake, Mirror Lake, Raven Tarn, Ribbon Lake and Eastvale Lake. Each of the five surfaces is a separate mesh fitted to its connected basin at the authored water level. A narrow mesh overlap beneath the dry bank lets the terrain define the visible edge. All five use the same six-metre UV repeat as Silver Tarn.

The five meshes are stored in the canonical scene's `LakeSurfaces` folder. The surface objects have no colliders. Their installation preserves terrain heights, alphamaps, routes, scenery and existing lake annotation anchors.

## Next phases

1. Review the slice in Unity. Keep this small scene as a regression fixture.
2. Introduce authored landmark-layout data for seven junctions, three lakes, three huts, three summits, and viewpoints. Preserve the map's southern start, southeastern Hut A, western Lake A/Hut B/Summit A, northern Lake C/Summit C, and eastern Lake B/Hut C/Summit B relationships. Make the intended adjacency explicit rather than inferring crossings from artwork.
3. Replace valley-only corridors with grade-constrained grid search using horizontal length, slope, obstacle/basin masks, and bounded earthworks as costs. Add switchbacks where needed. Smooth candidates, resample, validate curvature and grade, then carve. Reject unreachable requests with an actionable report.
4. Flatten destination platforms; carve three accessible basins with shoreline exclusion masks; keep summit trails above water and within walking constraints. Validate all destinations and multiple loops before adding forest/meadow/high-rock dressing and difficulty-specific markers.
5. Add semantic area IDs and event sources for wildlife and adaptive AR, keeping study logic separate from world generation and navigation.

The artwork's 1,420–2,842 m labels represent 1,422 m of relief across roughly 1 km. Preserve these as named alpine altitude metadata if needed, separately from compressed physical terrain elevations. Literal relief requires substantial route length and switchbacks; it should be a deliberate later design choice.

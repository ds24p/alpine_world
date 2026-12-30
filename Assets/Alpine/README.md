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
- The current validation entry points are **Adaptive AR → Run Phase 4A–B Checks**, **Run Phase 4C Checks**, and **Run Phase 4D Checks**. They exercise residuals, the unified rule matrix and optimizer, and the shared correction/application flow, respectively.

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

## Next phases

1. Review the slice in Unity. Keep this small scene as a regression fixture.
2. Introduce authored landmark-layout data for seven junctions, three lakes, three huts, three summits, and viewpoints. Preserve the map's southern start, southeastern Hut A, western Lake A/Hut B/Summit A, northern Lake C/Summit C, and eastern Lake B/Hut C/Summit B relationships. Make the intended adjacency explicit rather than inferring crossings from artwork.
3. Replace valley-only corridors with grade-constrained grid search using horizontal length, slope, obstacle/basin masks, and bounded earthworks as costs. Add switchbacks where needed. Smooth candidates, resample, validate curvature and grade, then carve. Reject unreachable requests with an actionable report.
4. Flatten destination platforms; carve three accessible basins with shoreline exclusion masks; keep summit trails above water and within walking constraints. Validate all destinations and multiple loops before adding forest/meadow/high-rock dressing and difficulty-specific markers.
5. Add semantic area IDs and event sources for wildlife and adaptive AR, keeping study logic separate from world generation and navigation.

The artwork's 1,420–2,842 m labels represent 1,422 m of relief across roughly 1 km. Preserve these as named alpine altitude metadata if needed, separately from compressed physical terrain elevations. Literal relief requires substantial route length and switchbacks; it should be a deliberate later design choice.

# Milestone 2D — Information enrichment and interaction

## Open and review

Open `Assets/Alpine/PhaseB/Generated/Full-20261203-133013/AlpineHikingWorld.unity` and press Play. Complete the pre-hike ratings and begin. The introduction explains once that weather/landmarks are study simulations and heights are relative to the environment, not sea level.

- WASD moves along existing completed trail corridors; mouse look remains free. Walking speed remains 8 m/s.
- Scroll simulates a swipe on a glasses-frame touchpad. Small deltas accumulate; a burst changes one density level. The five-dot confirmation lasts 1.5 seconds after accepted manual changes. Automatic changes do not flash it.
- In calm walking, center your view on a visible peak or nature label. The highlight and **E · Details** hint indicate selection. Press E to open a world-stable card; E brings it back into view. Arrow keys page longer content. Escape closes the card before releasing the cursor.
- H opens available weather details. This shortcut is disclosed in the introduction and weather annotation.
- Near junctions, route interaction has priority and environmental targeting is suppressed. Environmental information returns afterward without changing the selected density.

## Content and provenance

The single existing InformationDensityController still controls all categories. Annotation footprints stay fixed; higher levels reveal fields and relevant annotations rather than enlarging panels. Navigation uses the remaining actual route polyline, directional elevation gain, maximum remaining difficulty and route direction. Walking time uses the existing approximation: ceil(60 × (distance metres / 5000 + ascent metres / 600)) minutes.

The existing procedural landmark names, positions, regions, peak heights and lake dimensions are reused. Lake dimensions describe the configured basin, not surveyed shoreline measurements. Label distance and card bearing are straight-line values; navigation distance follows the graph. The north reference is world +Z. Unavailable descriptions and optional wind direction/notes are omitted. No species, observations, forecast or geographical facts were invented.

Participant labels omit repeated implementation qualifiers. The pre-hike disclosure, source metadata and local JSONL logs retain simulation provenance. On-demand events include target ID, category, provenance, access type and a presentation snapshot; density changes retain the selected mode/source/context and actual visible/suppressed annotations. Developer actions are explicitly identified.

## Developer Scenario Tester

The tester already existed as an editor-only floating EditorWindow. It is now easier to find and focus:

1. Open **Adaptive AR → Developer Scenario Tester**, or **Window → Adaptive AR → Scenario Tester**.
2. Before Play it explains that Play is required and provides an Enter Play button. Scenario actions are disabled.
3. During Play choose the experimental mode and density. Current context and density are shown. Ordinary scenario buttons preserve the mode.
4. Use **Reset to questionnaire** to review setup, **Calm walking** for ambient content, **Mountain/Nature visibility** for actual landmarks, and the detail-card buttons for direct card review.
5. **Junction J01**, **Longer route selection**, **Route alternative offer**, **Mood/fatigue checkpoint**, **Route deviation**, and **Destination arrival** exercise existing navigation states. Viewing an alternative does not switch routes.
6. **Automatic adaptation** deliberately selects Automatic; **Manual correction and override** deliberately selects UserCorrectableAutomatic. Automatic ignores participant scroll; Manual accepts it; UserCorrectableAutomatic preserves the existing timed override policy.
7. Click back into Game view to capture the cursor. Restart Play after developer testing before collecting participant research data. Tester sessions are marked as developer-triggered.

## Validation evidence

Final clean Unity Editor Play-mode run (`test-06`): **60 assertions passed, 0 failures**. Session termination was logged. Preservation verification: **126/126 tracked environment assets unchanged**; all 16 Terrain and TerrainCollider components, source graph/network, lighting, camera, CharacterController, spawn and movement settings unchanged. Serialized walking speed is **8 m/s**. The first run exposed an unstable synthetic lake-targeting setup; a later run was interrupted by developer-window interaction and failed synthetic movement input. The final run was executed without concurrent UI interaction. A screenshot review also found a transient duplicate lake label/card, corrected by refreshing presentation immediately on opening the card.

`RuntimeValidation.txt` contains the executed Unity Play-mode assertions. `ValidationSession.jsonl` is the exported test session; `SessionEnd.txt` checks clean session termination. `Preservation.json` contains read-only component comparisons and SHA-256 checks for 126 environment assets. `InitialTargetingResults.txt` retains the first failing run; the subsequent clean run corrected the test's Game-view focus/aim setup. Screenshots are actual Unity captures, not mockups.

The probe exercises synthetic WASD/mouse input, terrain grounding, remaining-route metrics, all five shared levels, metadata omission, peak/nature gaze and E, world-stable cards, Escape priority, scroll burst handling, feedback expiry, automatic/manual override behavior, route priority, real alternatives, reset/check-ins and research events.

This is Editor Play-mode validation with synthetic input and representative views. A standalone player build, every trail traversal, and a participant usability study have not been performed in this milestone. Pre-existing incomplete Phase B segments remain excluded by the existing routing system.

## Screenshots

- [Pre-hike questionnaire](Questionnaire.png)
- [Calm L1](Calm-Level1.png), [L3](Calm-Level3.png), [L5](Calm-Level5.png)
- [Peak label](Peak-Label.png), [peak details](Peak-Details.png)
- [Nature label](Nature-Label.png), [nature details](Nature-Details.png)
- [Weather L2](Weather-Level2.png), [weather L5](Weather-Level5.png)
- [Manual density feedback](Manual-Density-Feedback.png)
- [Route alternative](Route-Alternative.png)
- [Developer Scenario Tester](DeveloperScenarioTester.png)

## Preservation

The active scene was backed up at `Assets/AdaptiveAR/Backups/AlpineHikingWorld-Before2D.unity`; source and scene text snapshots are in `Assets/AdaptiveAR/SpatialAR/Backups/Before2D-20261203/`. No world generation, TerrainData, source graph, render pipeline, movement-controller source or packages were changed. Scene integration adds environmental targeting and wires it to the existing shared input router. No adaptation algorithm, XR dependency or machine-learning system was introduced.

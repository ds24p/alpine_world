# Milestone 2D.1 — Density scroll and global summit discovery

## Root cause and changes

The installed Input System uses `UniformAcrossAllPlatforms`: a normal wheel notch reaches `Mouse.current.scroll.y` as **+1 or −1**. The previous recognizer required **80**, assuming native Windows ±120 units. An actual Windows wheel test reached the controller with focus true and cursor locked but left density at 2. See `BaselineScroll.jsonl`. This was a unit mismatch, not a missing binding or input-router conflict. The controller reads the Input System mouse directly; the ARInputRouter handles the other AR actions.

The active development session was also in Automatic mode, where manual correction is intentionally rejected. That policy remains. The tester previously held a separate slider value (observed slider 5 while active density was 3), which made the state misleading.

Changes:

- `InformationDensityController`: threshold **0.8 normalized wheel ticks**; explicitly converts legacy native Windows units if that Input System mode is used. Small deltas accumulate, one gesture is accepted per burst, quiet gap remains 0.22 s, cooldown 0.15 s, and bounds remain 1–5. The existing 45 s override policy and 1.5 s five-dot feedback remain. Accepted manual changes immediately refresh shared presentation. Raw input, accepted gestures, pending accumulation and rejection reasons are recorded through the existing JSONL logger.
- `HikingScenarioTester`: slider reads the active level every repaint, scenario buttons use that current value, and the window continuously repaints. Automatic mode explains why participant scroll is rejected. No scenario silently changes modes beyond the two explicitly named adaptation-mode scenarios.
- `UnifiedInformationPresenter` / `UnifiedInformationRules`: peak eligibility and layout revised below; other content rules remain.
- Active scene: only the serialized gesture threshold is changed. Its previous value would otherwise override the corrected source default.

## Updated peak density policy

| Density | Ambient peaks |
|---|---|
| 1–2 | None |
| 3 | Every eligible identified summit in view, name-only |
| 4 | Same eligible summits, names, available relative heights and distances |
| 5 | Same eligible summits, plus available region metadata |

Eligibility uses configured summit anchors, current camera projection, and a geometry raycast. There is **no peak distance cutoff, viewpoint requirement, or count cap**. The legacy peak cap and total world cap no longer remove eligible summit names. Nature retains its category budget. Setup, junction approach/decision and open detail cards temporarily suppress ambient information as before; they do not overwrite density.

The ray ends 2 m before the summit, with a 0.8 m surface offset, to avoid rejecting the summit because of its own terrain. Intervening terrain and other collider geometry occlude it. Labels are continuously refreshed during walking/free look. A stable-ID layout searches deterministic positions around the projected anchors and available screen space. Leader lines preserve summit association. The optical AR annotation plane keeps displaced text readable in front of foreground terrain; the actual summit visibility ray controls eligibility. E targeting and the existing on-demand card are retained.

## Executed validation

`RuntimeValidation.txt` records the Unity Play-mode assertions and exact real trail positions/edge IDs. It covers all eligible peaks from three positions, rotation, no old cap, no proximity cutoff, a temporary foreground collider, restoration after removal, E gaze selection, progressive fields, navigation priority/restoration, route alternatives, questionnaire and check-in preservation. Temporary test objects/data changes are not saved.

Native Windows wheel input is exercised through the Unity Game View, separately from unit-level gesture tests. `export-NativeWheel.jsonl` contains the first corrected session. In that session:

| Mode | Observed input | Result |
|---|---|---|
| Manual | +1, −1 | 2 → 3 → 2 |
| UserCorrectableAutomatic | +1, −1 | 2 → 3 → 2, override active |
| Automatic | +1 | Rejected, stayed at 2 |
| Manual after closing tester and returning to Game | −1 | 3 → 2; peak count became 0 |

Closing an editor window releases Unity's gameplay cursor. Click Game View to recapture it before scrolling. An attempted wheel event while cursor=None was correctly rejected and logged; this does not permanently disable input.

`Preservation.json` compares the scene and 126 environment asset hashes. Backups are under `Assets/AdaptiveAR/SpatialAR/Backups/Before2D1/`. No environment regeneration, TerrainData, graph/network, controller, walking speed, camera, source environmental data or packages are changed.

## Screenshots

Same camera position and orientation:

- [Level 2](SamePosition-Level2.png)
- [Level 3](SamePosition-Level3.png)
- [Level 4](SamePosition-Level4.png)
- [Level 5](SamePosition-Level5.png)

Different existing trails at Level 3:

- [Position 1](TrailPosition1-Level3.png)
- [Position 2](TrailPosition2-Level3.png)
- [Position 3](TrailPosition3-Level3.png)

## Review controls and limitations

Open the existing AlpineHikingWorld scene and press Play. Complete setup. In **Adaptive AR → Developer Scenario Tester**, choose Manual or User Correctable Automatic to exercise scroll; Automatic intentionally rejects it. Close the tester, click Game View, then wheel up/down. The tester's Active density and header should agree with the controller and rendered content when reopened.

Visibility is based on the configured eight simulated summit anchors and collider geometry, not image recognition. Unmodeled non-collider geometry cannot occlude labels. Extremely small viewports or a future much larger summit dataset may require more sophisticated layout: the fallback minimizes overlap while retaining every eligible label rather than silently dropping names. A standalone player build and full-world participant usability study are not validated here.

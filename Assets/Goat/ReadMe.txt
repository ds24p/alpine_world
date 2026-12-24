Realistic Farm Animals - Goat Demo (Black & White coat)
=======================================================

Free sample of the Realistic Farm Animals pack: one fully rigged and animated goat
with the black & white (spotted) coat, baked shell fur and the full animation set.

Open a scene that matches your render pipeline:
  Demo/Scenes/GoatDemo_Built-in.unity
  Demo/Scenes/GoatDemo_URP.unity
  Demo/Scenes/GoatDemo_HDRP.unity
or use  Tools > Realistic Farm Animals Goat Demo > Open demo scene.
Press Play: pick animations with the on-screen buttons, switch HD / Mobile and LOD.

Prefabs (drag into any scene):
  Prefabs/<pipeline>/HD/Goat_Black_White.prefab      - HD body + baked shell fur, LODs
  Prefabs/<pipeline>/Mobile/Goat_Black_White.prefab  - lightweight mobile version
Animations: Animals/Goat/Animations (Animator Controller: Goat.controller).

This demo uses its own asset GUIDs, script namespace and shader names, so it can be
imported into the same project as the full Realistic Farm Animals pack.
The full pack adds 11 more animals (cow, bull, sheep, ram, lamb, goat buck, pigs,
chickens) and extra coat variants.

Editable source FBX (rig and source animation takes): Animals/Goat/Meshes/Source/Goat.fbx.
Standalone Mesh assets use Unity Y-up for upright previews. Mesh objects in the source
FBX and supplied prefabs use local rotation (0,0,0) and local scale (1,1,1).
The authored skeleton, skinning, animation clips and fur appearance are preserved.
Use the supplied prefabs for the finished appearance and native .anim clips for playback.

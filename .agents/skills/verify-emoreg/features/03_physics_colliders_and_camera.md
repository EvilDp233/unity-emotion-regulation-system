# 03 — 3-Layer Physics, World Colliders & Anti-Clipping Camera

Sylva Realm implements a complete three-layer zero-stress physics stack: Layer 1 accurate trunk/rock/pier colliders, inertial third-person locomotion, Dusk Lake shallow wading with buoyant deep-water shore pushback (never drowning), Sylva Glide with helical updrafts, and SphereCast anti-clipping camera; Layer 2 GPU real-time foliage parting and 360-degree magic shockwave grass ripples; and Layer 3 damped pendulum hanging lanterns, wave-synchronized floating lake lanterns, and secondary cloak spring sway — all while keeping the OS mouse cursor unlocked and visible at all times.

## Sub-features

- `layer1-colliders` attaches trunk-only `CapsuleCollider`s to trees (`>50`, ~433) and `MeshCollider`/`BoxCollider`s to rocks, cliffs, piers, shrines, and lantern posts (`>30`, ~129) via idempotent `WorldColliderAuditor` with `0` missing scripts removed.
- `layer1-locomotion-water-glide` provides smooth inertia, `>42°` gentle slope slide, `0.14s` coyote/jump buffer, Dusk Lake wading drag (`0.72x`) + ripple rings + `>0.95m` shoreward buoyancy (strictly gated off in legacy scenes `01..04`), and Sylva Glide (`-2.8 m/s²`) + 2 helical `UpdraftZone` columns.
- `layer1-camera-cursor` drives right-drag Yaw/Pitch (`-10°..+58°`), scroll zoom (`3.2m..8.5m`), `0.28m` non-alloc `SphereCast` anti-clipping ignoring Player/Foliage/Water triggers, terrain/lake surface clamping, and unconditionally enforces `Cursor.lockState = None; Cursor.visible = true`.
- `layer2-gpu-foliage` synchronizes `_EmoPlayerPos`, `_EmoPlayerVel`, `_EmoPulse0`, `_EmoPulse1`, `_EmoPulseParams`, and `_EmoAerialHazeColor` via `FoliageInteractionBridge` to `EmoReg_StylizedFoliageURP` & `EmoReg_StylizedTreeCanopyURP`.
- `layer3-secondary-physics` animates `14` `SwayingLanternPhysics` (`LanternPivot` pendulum), `12` `LakeFloatingLantern` (CPU `Hash21`/`ValueNoise` mirror of `EmoReg_StylizedWater.shader`), `SecondarySpringSway` (`CloakBone01..03`), and `HeroAnimatorDriver` (`Hero_EmoReg.controller` Humanoid BlendTree).

## How to get to it (user POV)

- Play `05_OpenWorld_SylvaRealm` via `00_Bootstrap_Menu`: walk through waist-high grass (Layer 2 parting), wade into West Dusk Lake shallows (ripples + floating lanterns), press `4` / jump in air over Dawn Valley or Firefly Gorge updraft helixes (Sylva Glide), bump hanging lanterns or cast `3 清风` (pendulum + wave impulse), and right-drag / scroll camera near trees and cliffs.
- Run automated collider, entity count, and physics component checks via `verify_emoreg.ps1`.

## Driving it with verify_emoreg.ps1

Preconditions:

- `verify_emoreg.ps1 -Action doctor -RunId <id>` reports `status=PASS`.
- No `Unity.exe` process is running on `EmoRegUnity`.

- **Drive automated collider & physics audit.** Run `powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action drive -RunId "f03_check"`. Exit code is `0` and `emoreguni_validation_report.txt` confirms:
  - Open world core components present (`Terrain`, `OpenWorldAtmosphere`, `FoliageInteractionBridge`, `ThirdPersonMotor`, `HeroAnimatorDriver`, `OrbitCameraController`);
  - Layer 3 entities present (`挂灯=14`, `湖面浮力水灯=12`, `上升气流区=2`);
  - `WorldColliderAuditor` passes (`treeColliders > 50`, `rockAndPropColliders > 30`, `missingRemoved=0`).
- **Verify cursor redline & zero combat invariants statically.** Run:
  ```powershell
  Select-String -Path "E:\Uni-Emo-Reg_Sys\EmoRegUnity\Assets\_Project\Scripts\**\*.cs" -Pattern "CursorLockMode\.Locked|Cursor\.visible\s*=\s*false"
  ```
  Command produces zero output (`0` matches).
- **Inspect real Layer 1/2/3 visual physics screenshots.** Run `verify_emoreg.ps1 -Action evidence -RunId "f03_check"` and open with `read_file`:
  - `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M2\M2_01_gpu_grass_parting.png` (visible parted trail in waist-high grass around hero);
  - `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M2\M2_02_dusk_lake_wading_ripples.png` (soft feathered concentric wading ripples + floating lotus lanterns);
  - `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M2\M2_04_zephyr_bloom_grass_wave.png` (360-degree grass wave + luminous crest);
  - `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M2\M2_05_sylva_glide_updraft.png` (glide pose + cyan-gold wings + rising helical updraft ribbons);
  - `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M2\M2_07_lantern_sway_and_secondary_physics.png` (displaced hanging lantern `LanternPivot` + grounded trunk + hero pose).
- **Clean up scratch.** Run `powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action cleanup -RunId "f03_check"`.

## Gotchas

- `ThirdPersonMotor` gates Dusk Lake wading on `enableOpenWorldPhysics && Terrain.activeTerrain != null` plus the West lake XZ bounds (`x: 25..156, z: 130..270`). If `useGlobalWaterLevel` were accidentally enabled, legacy flat scenes (`y = 0 < 12.6m`) would wade permanently.
- `WorldColliderAuditor` MUST attach only trunk `CapsuleCollider`s to trees and leave canopies/foliage on `FoliageNoCollide`/`Ignore Raycast`, otherwise `OrbitCameraController`'s `0.28m` `SphereCast` bounces violently off leaves.
- `FoliageInteractionBridge.ApplyPreviewState(...)` locks shader globals for offline capture; any capture script must call `ClearPreviewState()` afterward so live PlayMode tracking resumes.

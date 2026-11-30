# Implementation Plan: Isolated Rifle Aim, Fire, and Reload Pilot

**Branch**: `002-rifle-aim-fire-reload` | **Date**: 2026-11-30 | **Spec**: [spec.md](spec.md)

## Summary

Add a small upper-body rifle action state machine to the copied pilot Animator Controller, drive it from mouse and keyboard input, and verify state/clip playback with a deterministic Editor capture. Keep all changes inside the isolated pilot and retain live user review as a separate acceptance gate.

## Technical Context

**Language/Version**: C# in Unity `6000.3.29f1`

**Primary Dependencies**: Unity Animator, existing Kevin Iglesias character, rifle clips, and `Shoots Upper Body` AvatarMask

**Storage**: Animator Controller asset generated inside the isolated Unity project; capture evidence is CSV/video output outside source control

**Testing**: `MotionPilotInputChecks` plus Unity Editor scripted capture and Windows standalone build

**Target Platform**: Windows desktop pilot

**Project Type**: Isolated Unity animation prototype

**Performance Goals**: Capture at 30 fps; no gameplay or performance target is asserted

**Constraints**: Do not edit the production game; preserve asset attribution; do not treat automated evidence as subjective acceptance

**Scale/Scope**: One armed character, one rifle, aim/fire/reload transitions, and two existing turn candidates

## Design Decisions

- Reuse the existing author-provided upper-body mask and rifle animation clips; do not introduce new assets or runtime packages.
- Add `Lowered`, `Aiming`, `Shooting`, and `Reloading` states to a new layer on the copied controller.
- Use a bool for held aim and triggers for shot and reload. Reject fire until the aiming state is stable; return shot and reload to aiming.
- Keep projectiles, ammunition, hit detection, muzzle effects, first-person aiming, grenades, and production integration out of scope.
- Record combat-layer state and source clip alongside movement evidence; keep the recording explicitly scripted.

## Project Structure

```text
Assets/MotionPilot/
├── MotionPilotPlayback.cs
├── MotionPilotHud.cs
├── MotionPilotRecorder.cs
└── Editor/MotionPilotBuilder.cs
Tools/
├── CaptureOverlay.ffscript
├── RunPilot.ps1
└── MotionPilotInputChecks/
specs/002-rifle-aim-fire-reload/
├── spec.md
├── plan.md
├── quickstart.md
└── tasks.md
```

**Structure Decision**: Extend only the isolated `MotionPilot` scene and its Editor-generated duplicate controller. Keep capture and build scripts in the pilot project and do not touch production gameplay sources.

## Constitution Check

- **Isolated Validation First**: Pass; all runtime/controller changes are in the separate pilot project.
- **Evidence Must Be Labeled Honestly**: Pass; automated input and render capture are explicitly not human acceptance.
- **Preserve Asset Provenance**: Pass; use the existing licensed animation package and update its source note.
- **Compare Like With Like**: Pass; both candidates receive the same rifle sequence, model, and cameras.
- **Keep Each Experiment Narrow**: Pass; this slice covers only rifle animation, with gameplay and grenades excluded.

## Validation

Run `dotnet run --project Tools/MotionPilotInputChecks/MotionPilotInputChecks.csproj`, then build the 40-second scripted Editor capture and Windows standalone pilot using `Tools/RunPilot.ps1`. Check CSV state/clip evidence and full frame counts. Finally, leave naturalness and input feel for live user review.

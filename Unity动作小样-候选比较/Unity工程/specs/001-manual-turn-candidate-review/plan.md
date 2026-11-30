# Implementation Plan: Manual Turn-Candidate Review

**Repository**: Parent Git repository, unborn `master`; no feature branch | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/001-manual-turn-candidate-review/spec.md`

## Summary

Extend the isolated live-keyboard motion pilot so the user can select and compare fixed-rate in-place turning and the existing hybrid turn behavior in one review build. Keep the actor, rifle, non-turn locomotion, scene, camera layout, and test controls shared; label candidate-specific turn clips/handling; retain automated checks as supporting evidence only.

## Technical Context

**Language/Version**: C# with Unity 6000.3.29f1  
**Primary Dependencies**: Existing Unity project packages and Kevin Iglesias source assets already present in the isolated project  
**Storage**: None; review outcome is written by the user in the supplied review notes  
**Testing**: Existing deterministic Editor capture/recorder plus standalone live-keyboard checklist  
**Target Platform**: Local Windows desktop  
**Project Type**: Isolated Unity desktop prototype  
**Performance Goals**: Input response and turn rate remain frame-time based; the pilot remains interactively playable  
**Constraints**: Do not edit the production game; do not alter original licensed source assets; maintain source/license attribution; do not claim automated capture is human play  
**Scale/Scope**: One scene, one armed character, two turn candidates, one manual review sequence

## Constitution Check

- **Isolated validation**: Pass. Work only in the Spec Kit prototype; no production files or assets are part of the implementation.
- **Evidence labeling**: Pass. Scripted capture remains labeled as scripted; live acceptance is a separate manual step.
- **Asset provenance**: Pass with implementation gate. Copy only required derived turn clips and retain source/license notes.
- **Like-for-like comparison**: Pass with documentation. Share character, rifle, non-turn movement, scene, camera, inputs, and review sequence; disclose turn clips and turn handling as candidate-specific.
- **Narrow scope**: Pass. No combat, AI, level, Azure, Unreal, or Steam release work.

## Project Structure

### Documentation (this feature)

```text
specs/001-manual-turn-candidate-review/
├── spec.md
├── research.md
├── plan.md
├── quickstart.md
├── tasks.md
└── checklists/requirements.md
```

### Source Code

```text
Assets/MotionPilot/
├── MotionPilotInput.cs
├── MotionPilotPlayback.cs
├── MotionPilotTurnRootMotion.cs
├── MotionPilotHud.cs
├── MotionPilotRecorder.cs
├── PilotLocomotion.controller
├── [locally derived turn clips]
└── Editor/
    └── MotionPilotBuilder.cs
```

**Structure Decision**: Extend only the existing `Assets/MotionPilot` isolated prototype. Do not copy changes into `Shanhe.Unity` or any production scene.

## Design

1. Add an explicit turn-candidate setting with two modes: fixed-rate in-place and hybrid.
2. Keep the existing movement keys and speeds unchanged. Select a candidate with a non-conflicting review key; switching modes resets the subject to the same start position and heading and clears current movement input.
3. Use separate Animator states for the original same-author in-place clips at 90°/s and the corrected hybrid clips. In hybrid mode, retain transition-time input rotation and animation-root rotation. Both modes turn at 120°/s while moving.
4. Ensure turning while walking/running preserves the existing movement behavior. The candidate difference applies to stationary turns; document this limitation on the HUD/quickstart.
5. Extend the HUD to show the selected candidate, experimental controls, movement state, and focus state.
6. Extend the deterministic Editor capture to exercise each mode and verify state transitions and visible character/weapon. Do not treat capture output as manual acceptance.
7. Build a standalone review copy from the isolated project and provide a short live-input acceptance checklist.
8. For the next diagnostic capture, apply identical input sequences containing an immediate stationary-turn-to-walk change for both candidates. Record Animator transition metadata and foot-joint trajectories for comparison; treat them only as motion diagnostics, not ground-contact or human-quality evidence.

## Data and Interfaces

No persisted application data, external API, or public interface is introduced. Candidate mode and review-run labels are transient. The user records accept/reject/defer in the quickstart review notes.

## Validation Gates

- The Editor recorder passes the scripted walk/run/backward/turn/stop path for both modes.
- The scripted evidence shows a direct turn-to-walk Animator transition for each candidate and records the first transition frames for separate inspection.
- Verify each candidate's correct left/right turn state and clip, fixed candidate stationary rate, moving rate, input reversal, switching/reset, and HUD labels. Automated inputs are not live keyboard validation.
- Standalone build opens, candidate selection works, and the HUD accurately identifies the active mode.
- Manual review confirms key release stops translation, opposing inputs cancel, loss of focus neutralizes input, and focus regain does not resume a stale held key.
- User independently evaluates the two candidates' naturalness, weapon pose, and responsiveness; until then, neither candidate is approved for production integration.

## Template/Workflow Note

The PowerShell template resolver and setup scripts could not be run because script execution is disabled. This plan follows the inspected core Spec Kit templates and existing project conventions; no execution-policy changes were made.

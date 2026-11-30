# Tasks: Isolated Rifle Aim, Fire, and Reload Pilot

**Input**: Design documents from `specs/002-rifle-aim-fire-reload/`

**Prerequisites**: `plan.md` and `spec.md`

## Phase 1: Setup

- [x] T001 Record the isolated pilot scope and acceptance boundaries in `specs/002-rifle-aim-fire-reload/spec.md`
- [x] T002 Document the Animator approach and validation paths in `specs/002-rifle-aim-fire-reload/plan.md`

## Phase 2: User Story 1 - Review a rifle action chain (P1)

**Independent Test**: Build the pilot and verify aiming, one shot, reload, aimed movement, and lowering via both state evidence and live controls.

- [x] T003 [US1] Add the copied-controller upper-body combat layer and rifle animation transitions in `Assets/MotionPilot/Editor/MotionPilotBuilder.cs`
- [x] T004 [US1] Add combat input, state feedback, and aim-release handling in `Assets/MotionPilot/MotionPilotPlayback.cs`
- [x] T005 [US1] Show combat controls, state, and prototype scope in `Assets/MotionPilot/MotionPilotHud.cs`
- [x] T006 [US1] Record combat states/clips and scripted action sequences for both candidates in `Assets/MotionPilot/MotionPilotRecorder.cs`
- [x] T007 [US1] Extend focused input-driver checks for combat input in `Tools/MotionPilotInputChecks/`
- [x] T008 [P] [US1] Document source clips and licensing in `ASSET_SOURCE.txt`
- [x] T009 [P] [US1] Add controls and evidence boundaries to `Tools/RunPilot.ps1` and `Tools/CaptureOverlay.ffscript`
- [x] T010 [US1] Run input checks and the Unity scripted capture; inspect the emitted CSV/video from `Tools/RunPilot.ps1`
- [x] T011 [US1] Build the standalone pilot and write its control guide from `Assets/MotionPilot/Editor/MotionPilotBuilder.cs`
- [ ] T012 [US1] Complete a separate live-play review using `specs/002-rifle-aim-fire-reload/quickstart.md`

## Dependencies & Execution Order

- T001-T002 establish the feature documents.
- T003-T009 implement one integrated slice; the Animator layer and input driver must be present before capture verification.
- T010 and T011 depend on the implementation tasks.
- T012 depends on a working standalone build; automated success cannot replace this review.

## Implementation Strategy

Complete the isolated action state machine first, then validate behavior with the automated checks and scripted capture. Build a standalone pilot for human review; do not integrate into the production game until the user accepts the motion.

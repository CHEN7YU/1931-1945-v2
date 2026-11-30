# Tasks: Manual Turn-Candidate Review

**Input**: Design documents from `specs/001-manual-turn-candidate-review/`

**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `quickstart.md`

**Tests**: Use the existing deterministic Editor recorder for automated behavior checks and the quickstart for user-only live review; no new test framework is required.

## Phase 1: Setup

**Purpose**: Preserve a known isolated baseline and required asset provenance.

- [x] T001 Record the existing live controls, animator behavior, and asset provenance in `specs/001-manual-turn-candidate-review/research.md` and `ASSET_SOURCE.txt`

## Phase 2: Foundational

**Purpose**: Add the candidate-specific turn assets and mode state required by both user stories.

- [x] T002 Copy the licensed left/right turn FBX sources and metadata into `Assets/Kevin Iglesias/Human Animations/Animations/Male/Movement/Turn/`; generate the corrected local clips with `Assets/MotionPilot/Editor/ProxyTurnClipBuilder.cs` and document them in `ASSET_SOURCE.txt`
- [x] T003 Add the hybrid turn states to the isolated pilot controller in `Assets/MotionPilot/Editor/MotionPilotBuilder.cs`
- [x] T004 Add explicit turn-candidate state, selection, common reset position, and focus-safe input handling in `Assets/MotionPilot/MotionPilotPlayback.cs`

## Phase 3: User Story 1 - Play and Compare Turn Candidates (Priority: P1)

**Goal**: Let the user switch between the two turn candidates and play both with the same controls and setup.

**Independent Test**: Select each candidate in the standalone build, repeat the quickstart sequence, and verify switching resets the same start position and heading.

- [x] T005 [US1] Restore the original animated in-place candidate (90°/s stationary) alongside the hybrid stationary-turn behavior in `Assets/MotionPilot/MotionPilotPlayback.cs`, `MotionPilotInput.cs`, and `Editor/MotionPilotBuilder.cs`. The previous combined build used an unanimated fixed-rate baseline instead.
- [x] T006 [US1] Wire the hybrid turn handler and candidate state into the generated scene in `Assets/MotionPilot/Editor/MotionPilotBuilder.cs`
- [x] T007 [US1] Extend deterministic checks for both candidates' left/right clips, stationary and moving rates, switching, reversal, and stop in `Assets/MotionPilot/MotionPilotRecorder.cs`. A separate CSV check verifies all sampled fixed stationary and both moving-turn rates at 30 Hz; this is not live input acceptance.

## Phase 4: User Story 2 - Know What the Prototype Is Showing (Priority: P2)

**Goal**: Make candidate, controls, movement, and focus status obvious during live review.

**Independent Test**: Change candidates and input states, release keys, and move focus away and back; confirm the HUD matches the actual behavior.

- [x] T008 [US2] Display candidate selection, experimental controls, movement state including left/right turns, and focus state in `Assets/MotionPilot/MotionPilotHud.cs`
- [x] T009 [US2] Correct candidate-specific turn clip descriptions and manual review instructions in `ASSET_SOURCE.txt`, `PLAY_PILOT.txt`, and the new build's instructions

## Phase 5: Polish and Validation

**Purpose**: Build and verify the isolated review deliverable.

- [x] T010 Build the corrected standalone review program into a new directory using `Assets/MotionPilot/Editor/MotionPilotBuilder.cs`; preserve the old build. A headless startup smoke test ran, but graphical live interaction remains T012.
- [x] T011 Run the corrected scripted Editor capture and verify both candidate states, full-body/side framing proxies, and accurate evidence labels; these checks do not establish visual quality or foot contact.
- [ ] T012 Run the live-keyboard acceptance sequence in `specs/001-manual-turn-candidate-review/quickstart.md` and record user decisions; do not integrate a candidate into production without explicit acceptance
- [ ] T013 Review third-party asset and generated-output inclusion before any future commit or publication; Git initialization alone does not grant redistribution rights.
- [x] T014 Capture the same direct stationary-turn-to-forward-walk transition for both candidates; record Animator transition state and foot-joint positions as diagnostics, not as proof of contact or naturalness. At 30 Hz, both candidates show the same transition-state samples and nearly identical root-relative foot-joint deltas; no transition tuning is justified by this evidence.

## Dependencies and Execution Order

- T001 precedes asset and code changes.
- T002 precedes T003 and T006 because the hybrid controller states reference those clips.
- T003 and T004 precede T005; T005 precedes T006.
- T007 and T008 depend on the corresponding candidate/playback behavior being present.
- T010 depends on T002-T009. T011 depends on T007-T009 and can run before or after T010. T012 depends on the corrected T010 and remains a user-operated acceptance gate. T013 is required before any future commit or publication.
- T014 reuses the isolated scene and same-character controls; its scripted capture does not replace T012.
- User Story 2 shares the candidate state introduced for User Story 1; it is not independently implementable before the foundational mode exists.

## Parallel Opportunities

- T002 asset provenance work and T004 playback mode/input work can proceed in parallel after T001 because they touch different files.
- T007 recorder updates and T008 HUD updates can proceed in parallel after T004-T006.
- Build and live review are sequential: live review uses the verified standalone build.

## MVP

Complete T001-T008, then build and validate one candidate-selector standalone prototype (T010-T011). Stop before production integration. User review (T012) determines whether either turning candidate advances.

## Format Validation

All tasks use checkboxes, sequential IDs, story labels for story-phase tasks, and concrete file paths.

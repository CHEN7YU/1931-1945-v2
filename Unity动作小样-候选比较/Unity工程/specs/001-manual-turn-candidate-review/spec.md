# Feature Specification: Manual Turn-Candidate Review

**Repository**: Parent workspace initialized with Git; `master` is unborn, with no commits or feature branch.

**Created**: 2026-11-29

**Status**: Draft

**Input**: User-approved next step: use Spec Kit to advance the isolated Unity motion prototype, keeping production integration behind user review.

## User Scenarios & Testing

### User Story 1 - Play and Compare Turn Candidates (Priority: P1)

As the player reviewing the motion prototype, I can select and manually play each turn candidate with the same armed character and movement controls, so I can judge the behavior rather than relying on scripted footage.

**Why this priority**: Live control and direct comparison are the next evidence needed before deciding whether either turning approach is worth further development.

**Independent Test**: Launch the isolated prototype, identify the active candidate, play the same short movement sequence with each candidate using a physical keyboard, and record a user decision for each.

**Acceptance Scenarios**:

1. **Given** the prototype is at its start state, **When** the user chooses either available turn candidate, **Then** the prototype identifies that candidate and presents the same character, weapon, scene, and movement controls.
2. **Given** a candidate is selected, **When** the user walks, runs, moves backward, turns, releases keys, and rapidly reverses turn direction, **Then** the character responds to live keyboard input and returns to idle movement when movement keys are released.
3. **Given** the user switches candidates, **When** the next comparison begins, **Then** the character returns to the same start position and heading before the movement sequence.
4. **Given** the user has played both candidates, **When** they record their review, **Then** each candidate can be marked accepted, rejected, or deferred without treating automated measurements as a substitute for that judgment.

### User Story 2 - Know What the Prototype Is Showing (Priority: P2)

As a reviewer, I can see the active candidate, experimental controls, movement state, and focus state, so I can distinguish expected behavior from an input or focus problem.

**Why this priority**: Clear state feedback makes manual review repeatable and prevents the experimental key mapping from being mistaken for the production design.

**Independent Test**: Verify the on-screen instructions and status while changing movement/turn inputs, releasing them, and moving focus away from and back to the prototype.

**Acceptance Scenarios**:

1. **Given** the prototype is running, **When** the user views the screen, **Then** the active turn candidate and experimental key mapping are visible.
2. **Given** the prototype loses focus, **When** the user presses or holds movement keys outside it, **Then** the character does not move; after focus returns, movement follows current in-prototype key state rather than a stale input.
3. **Given** the user is watching a recorded segment, **When** that segment uses scripted input, **Then** it is explicitly labeled as automated playback and not represented as live keyboard play.

## Edge Cases

- Opposing forward/backward or left/right inputs cancel rather than favoring one direction.
- Releasing movement keys while turning leaves the character able to turn but does not translate it.
- Losing window focus produces neutral movement and turn input; regaining focus does not resume a stale held state.
- Attempting to select an unavailable or invalid candidate produces a visible error or prevents that selection; it must not silently display one candidate while running another.
- Exiting the standalone prototype does not modify the source project or production game.

## Requirements

### Functional Requirements

- **FR-001**: The prototype MUST offer separately identifiable in-place and hybrid turn candidates for manual review.
- **FR-001a**: Candidate 1 MUST use the same-author in-place left/right turn animations with 90°/s stationary rotation. Candidate 2 MUST retain its corrected root-motion turn clips and hybrid rotation. Both use 120°/s turning while translating.
- **FR-002**: Candidate comparisons MUST use the same character, weapon, non-turn locomotion, scene, viewing setup, movement input behavior, and test sequence. Candidate-specific turn handling and turn animation clips MUST be identified rather than presented as identical.
- **FR-003**: The prototype MUST support forward/backward movement, walking/running, left/right turning, and return to idle movement using the currently documented experimental controls: W/Up and S/Down for movement, Shift for running, and A/D or Left/Right for turning.
- **FR-004**: Opposing inputs on the same axis MUST cancel, and releasing movement input MUST stop translation.
- **FR-005**: The prototype MUST neutralize movement and turning while it is not focused and MUST visibly indicate its focus state.
- **FR-006**: The prototype MUST visibly identify the active candidate, movement state, and experimental controls.
- **FR-007**: Switching to the other candidate MUST place the character at the same documented start position and heading before review.
- **FR-008**: Scripted playback and live keyboard operation MUST be distinguishable in any displayed or delivered review evidence.
- **FR-009**: The prototype MUST remain isolated from the production game; no candidate is integrated into the production controller or assets until the user explicitly accepts it.
- **FR-010**: Asset sources and relevant license restrictions MUST remain documented with the prototype.

### Key Entities

- **Turn Candidate**: One explicitly labeled turning behavior, including its movement setup and review outcome.
- **Review Run**: A manually played or scripted movement sequence, labeled by input source and candidate.

## Success Criteria

### Measurable Outcomes

- **SC-001**: A reviewer can identify the selected candidate and experimental key mapping from the running prototype without consulting external notes.
- **SC-002**: For both candidates, one continuous manual run can exercise walk, run, backward movement, turn, turn reversal, key release, and focus loss in the same scene.
- **SC-003**: On release of movement keys or loss of focus, no new translation input is applied; opposing keys produce a neutral axis.
- **SC-004**: The user can record an explicit accepted, rejected, or deferred decision for each candidate based on live play; no automated metric is presented as proof of naturalness or final approval.
- **SC-005**: Completion leaves production-game files and assets unchanged.

## Assumptions

- The in-place and hybrid prototypes already exist as isolated local candidates and may need a small review harness to make them directly comparable.
- This prototype's A/D turning and W/S translation are experimental controls. They do not redefine the production game's WASD movement scheme, speeds, or final control design.
- The existing same-source character, rifle, and licensed animation assets remain the review source; any derived asset changes stay in isolated copies.
- Final judgment of naturalness, foot sliding, rifle pose, and responsiveness belongs to the user after live play.

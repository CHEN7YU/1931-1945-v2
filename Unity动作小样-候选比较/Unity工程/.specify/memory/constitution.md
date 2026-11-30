# Shanhe Motion Prototype Constitution

## Core Principles

### I. Isolated Validation First
New animation and control experiments stay in an isolated prototype. Do not change the production game, its characters, controller, or levels until the user has reviewed and explicitly accepted the relevant behavior.

### II. Evidence Must Be Labeled Honestly
Distinguish live keyboard play, scripted playback, automated input checks, and visual inspection. Automated measurements can establish input/state behavior but cannot establish natural motion, believable weapon pose, foot contact, or user acceptance.

### III. Preserve Asset Provenance
Record asset sources and applicable license limits. Keep source assets unchanged; make and label derived changes separately. Do not redistribute licensed source assets as standalone packs or public source content.

### IV. Compare Like With Like
When comparing motion candidates, hold the character, weapon, environment, movement inputs, and viewing conditions constant except for the behavior under evaluation. Record any unavoidable differences.

### V. Keep Each Experiment Narrow
Validate one short, observable movement slice at a time. Do not introduce unrelated combat, AI, level, or engine work into a motion experiment.

## Development Constraints

- Work locally in Unity; Azure virtual machines and Unreal Engine are outside this prototype's scope.
- The prototype's experimental controls are not automatically the production game's controls or movement speeds.
- Prefer repeatable checks for input and state transitions, then keep user visual judgment as a separate acceptance gate.

## Workflow and Governance

- Write a feature specification before implementing a new prototype capability.
- Plans and tasks must preserve the isolation, evidence, and licensing principles above.
- A successful build or automated replay is not approval to integrate a candidate into the production game.
- Amend these principles only when the user explicitly changes the project's direction.

**Version**: 1.0.0 | **Ratified**: 2026-11-29 | **Last Amended**: 2026-11-29
